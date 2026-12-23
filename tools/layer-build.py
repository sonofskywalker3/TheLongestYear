# /// script
# requires-python = ">=3.11"
# dependencies = ["json5"]
# ///
"""Build or refresh a supported mod's lexicon layer with no hand steps.

Usage:  uv run tools/layer-build.py <UniqueID> [--skip-pierre] [--keep-saves] [--fresh-ids] [--only <pass>]
        uv run tools/layer-build.py <UniqueID A> <UniqueID B> [the same options]

With two ids it builds the COMBINATION of two supported mods (tools/layer_pair.py): both enabled
together, `<A>+<B>.ids.json` and `<A>+<B>.answers.json` written for every variant either mod has
(the Mixed Seeds pool pass when either fills that pool; only the pool variants when the pair loads
Item Extensions anyway), checked after a restart, and compared with the committed file. Each mod needs its own layer first; `<A>+<B>.inputs.json` is read when it exists.

What it does, in order (docs/lexicon-layers.md, "Adding a supported mod"):
  1. Finds the mod and every mod it requires in the Mods folder (a leading dot marks a disabled
     folder), enables exactly those, and disables every other mod that is not on ALWAYS_ON.
  2. Session 1: a new farm, `tly_lexicon ids <UniqueID>`.
  3. Session 2: the same farm with the ids in force: `tly_lexicon gaps`, and when the layer has an
     inputs file, `tly_lexicon write <UniqueID>`.
  4. The Pierre year-2 variant of the same (unless --skip-pierre).
  5. Session 3: a restart, then `tly_lexicon status` and `tly_lexicon diff` as the check. When a
     fresh build still differs, or availability was built at load (a stale inputs stamp, the first
     write after a rule change that moves catch rates), steps 3 to 5 run again (up to MAX_ROUNDS),
     and the report says not to commit answers whose check never came out clean.
  6. Copies the ids and answers files into src/TheLongestYear/assets/lexicon/layers/.
     Steps 1 to 6 are one pass. A layer whose back door needs an upgrade (Keep Minecarts) gets a
     pass on a farm that owns it, and a layer that fills the Mixed Seeds pool gets one with Item
     Extensions installed, so every variant the answers file holds is written.
  7. Lists the answers that moved against the committed answers file (tools/lexicon-moves.py).
  8. Scans the mod's own files for content that depends on OTHER mods being installed, sorted by
     whether it touches data the lexicon reads (tools/layer_combinations.py).
  9. Puts the Mods folder back, deletes the farms it made (and Farm Type Manager's files for
     them), and writes test-output/layer-build/<UniqueID>/report.md: what was written, what could
     not be placed, and the questions a person has to answer.

To hold a game open for `tly_obtain`, `tly_itemmodel` or a walk, use tools/layer-session.py.

It drives the game through the debug bridge only (docs/HEADLESS_DRIVING.md): no mouse, no keyboard,
the window starts minimized. It refuses to start while the game is running.
"""
from __future__ import annotations

import argparse
import logging
import os
import re
import shutil
import subprocess
import sys
import time
from dataclasses import dataclass, field
from pathlib import Path

import json5

sys.path.insert(0, str(Path(__file__).resolve().parent))
import layer_combinations  # noqa: E402
import layer_pair  # noqa: E402  (a sibling file; the path line above finds it however this file is loaded)
import routeless  # noqa: E402

GAME_DIR = Path(os.environ.get("TLY_GAME_DIR", r"C:\Program Files (x86)\Steam\steamapps\common\Stardew Valley"))
MODS_DIR = GAME_DIR / "Mods"
TLY_MOD_DIR = MODS_DIR / "TheLongestYear"
SMAPI_EXE = GAME_DIR / "StardewModdingAPI.exe"
BRIDGE_FILE = TLY_MOD_DIR / "tly_commands.txt"
DEPLOYED_LAYERS = TLY_MOD_DIR / "assets" / "lexicon" / "layers"
SAVES_DIR = Path(os.environ["APPDATA"]) / "StardewValley" / "Saves"
LOG_FILE = Path(os.environ["APPDATA"]) / "StardewValley" / "ErrorLogs" / "SMAPI-latest.txt"
REPO = Path(__file__).resolve().parent.parent
REPO_LAYERS = REPO / "src" / "TheLongestYear" / "assets" / "lexicon" / "layers"
OUT_ROOT = REPO / "test-output" / "layer-build"

ALWAYS_ON = frozenset({"ConsoleCommands", "ContentPatcher", "SaveBackup", "TheLongestYear", "GenericModConfigMenu"})
GAME_PROCESSES = ("StardewModdingAPI", "Stardew Valley")
DISABLED_PREFIX = "."
PIERRE_UPGRADE = "pierre_year2_seeds"
UPGRADE_JP = 20000
VARIANT_JOINER = "+"
MIXED_SEED_POOL = "mixed_seed_pool"
ITEM_EXTENSIONS_ID = "mistyspring.ItemExtensions"
SAVE_PREFIX = "standard_"
LAUNCH_TIMEOUT = 420
LOAD_TIMEOUT = 420
COMMAND_TIMEOUT = 180
SLEEP_TIMEOUT = 150
POLL_SECONDS = 1.5
SETTLE_SECONDS = 4
READY_PATTERN = r"Debug bridge: 'pause when window is inactive'"
RUN_READY_PATTERN = r"Run \d+ ready"
RESULT = r"The Longest Year\] "          # a command's own output, not the bridge's echo of it
HUB_OPEN_PATTERN = r"Opened planning hub"
MAX_FOCUS_PICKS = 6
MAX_ROUNDS = 3
MAX_ID_CHANGES = 40
PREVIOUS_LOG_SUFFIX = ".layer-build-previous"
LOG_RELEASE_SECONDS = 30   # how long a just-closed game may keep its log open
FARM_TYPE_MANAGER = "FarmTypeManager"
FTM_SAVE_SUFFIXES = (".json", "_SaveData.save")
FTM_PACK_SAVE_SUFFIX = "_SaveData.save"
MOVES_SCRIPT = Path(__file__).resolve().parent / "lexicon-moves.py"
MAX_PATCHES_SHOWN = 14
MAX_TEST_FARM_AGE_SECONDS = 12 * 3600
WRITE_DONE_PATTERN = (r"tly_lexicon write [^:]+: (wrote variant|no obtainability inputs|no save loaded|"
                      r"\S+ has no active layer|the existing .* could not be read|no '[^']+' variant)")
AVAILABILITY_STATUS = r"tly_lexicon status: availability keys present"
COMPUTED_THIS_SESSION = "computed this session:"
NONE_LISTED = "none"
UPDATE_PATTERN = re.compile(r"ALERT SMAPI\]\s+(.+?) (\S+): https?://\S+ \(you have ([^)]+)\)")

log = logging.getLogger("layer-build")


class LayerBuildError(RuntimeError):
    """A step that must succeed did not."""


@dataclass(frozen=True)
class ModFolder:
    top: str            # the top-level folder name under Mods, without the disabled prefix
    unique_id: str
    version: str
    requires: tuple[str, ...]
    path: Path


@dataclass
class Report:
    unique_id: str
    lines: list[str] = field(default_factory=list)
    questions: list[str] = field(default_factory=list)

    def add(self, text: str) -> None:
        log.info(text)
        self.lines.append(text)

    def ask(self, text: str) -> None:
        log.warning("QUESTION: %s", text)
        self.questions.append(text)


def top_folders() -> dict[str, Path]:
    """Every folder under Mods, keyed by its name without the disabled prefix."""
    return {p.name.removeprefix(DISABLED_PREFIX): p for p in MODS_DIR.iterdir() if p.is_dir()}


def read_manifests() -> list[ModFolder]:
    mods: list[ModFolder] = []
    for top, folder in top_folders().items():
        for manifest in folder.rglob("manifest.json"):
            try:
                data = json5.loads(manifest.read_text(encoding="utf-8-sig"))
            except ValueError as error:
                log.warning("Could not read %s (%s); skipped.", manifest, error)
                continue
            requires = [d.get("UniqueID", "") for d in data.get("Dependencies") or [] if d.get("IsRequired", True)]
            pack_for = (data.get("ContentPackFor") or {}).get("UniqueID")
            if pack_for:
                requires.append(pack_for)
            mods.append(ModFolder(top, str(data.get("UniqueID", "")), str(data.get("Version", "")),
                                  tuple(r for r in requires if r), manifest.parent))
    return mods


def resolve(unique_ids: list[str], mods: list[ModFolder], report: Report) -> set[str]:
    """The top-level folders needed for these mods and everything they require."""
    by_id = {m.unique_id.lower(): m for m in mods}
    needed: set[str] = set()
    queue = [u.lower() for u in unique_ids]
    seen: set[str] = set()
    while queue:
        uid = queue.pop()
        if uid in seen:
            continue
        seen.add(uid)
        mod = by_id.get(uid)
        if mod is None:
            if uid in {u.lower() for u in unique_ids}:
                raise LayerBuildError(f"No installed mod has the UniqueID {uid}.")
            report.ask(f"A required mod is not in the Mods folder: {uid}. Install it, or confirm it is not needed.")
            continue
        needed.add(mod.top)
        # Everything shipped in the same top-level folder loads with it, so its requirements count too.
        for sibling in (m for m in mods if m.top == mod.top):
            queue.extend(r.lower() for r in sibling.requires)
    return needed


def set_enabled(enabled: set[str], renamed: dict[str, str]) -> None:
    """Enables exactly these folders plus ALWAYS_ON. Each folder's old name goes into `renamed`
    BEFORE it is renamed, so a failure part way leaves a full record of what to put back."""
    for top, path in top_folders().items():
        want = top if (top in enabled or top in ALWAYS_ON) else DISABLED_PREFIX + top
        if path.name != want:
            renamed.setdefault(top, path.name)
            path.rename(path.with_name(want))


def restore_folders(renamed: dict[str, str]) -> None:
    """Puts every renamed folder back. One that cannot be renamed (a locked file) is logged with
    the name it should have, and the rest are still restored."""
    folders = top_folders()
    for top, was in renamed.items():
        path = folders.get(top)
        if path is None or path.name == was:
            continue
        try:
            path.rename(path.with_name(was))
        except OSError as error:
            log.error("Could not rename %s back to %s (%s). Rename it by hand.", path, was, error)


def game_running() -> bool:
    out = subprocess.run(["tasklist"], capture_output=True, text=True, check=False).stdout.lower()
    return any(name.lower() in out for name in GAME_PROCESSES)


def powershell(command: str) -> None:
    subprocess.run(["pwsh", "-NoProfile", "-Command", command], check=False, capture_output=True)


def launch() -> None:
    """Starts the game and waits for the bridge. The previous run's log is moved aside first, so
    the ready line can only come from this process."""
    BRIDGE_FILE.unlink(missing_ok=True)
    if LOG_FILE.exists():
        move_log_aside()
    # TLY_UNATTENDED is read by UnfocusedCursorGuard: this game never moves the mouse.
    powershell(f"$env:TLY_UNATTENDED='1'; Start-Process -FilePath '{SMAPI_EXE}' -WindowStyle Minimized")
    time.sleep(SETTLE_SECONDS)
    wait_log(READY_PATTERN, 0, LAUNCH_TIMEOUT)


def move_log_aside() -> None:
    """Moves the last run's log aside. A game that has just exited can hold the file for a moment
    longer, so a refused move is tried again until LOG_RELEASE_SECONDS have passed."""
    deadline = time.monotonic() + LOG_RELEASE_SECONDS
    while True:
        try:
            LOG_FILE.replace(LOG_FILE.with_name(LOG_FILE.name + PREVIOUS_LOG_SUFFIX))
            return
        except PermissionError:
            if time.monotonic() >= deadline:
                raise
            time.sleep(POLL_SECONDS)


def restore_farm(fresh_farm: Path, save: str) -> None:
    """Puts the farm back as it was made. A game that has just exited can hold a file in the save for a
    moment longer, which leaves the old folder half-deleted; the delete is tried again until it is gone
    or LOG_RELEASE_SECONDS have passed (2026-12-04: the copy failed on a folder still there)."""
    target = SAVES_DIR / save
    deadline = time.monotonic() + LOG_RELEASE_SECONDS
    shutil.rmtree(target, ignore_errors=True)
    while target.exists():
        if time.monotonic() >= deadline:
            raise LayerBuildError(f"{save} could not be removed {LOG_RELEASE_SECONDS} s after the game closed.")
        time.sleep(POLL_SECONDS)
        shutil.rmtree(target, ignore_errors=True)
    shutil.copytree(fresh_farm, target)


def close_game() -> None:
    """Stops the game and waits until it is gone, asking again on every poll: one Stop-Process has
    been seen to leave the game running (2026-11-25), and the next launch then failed on its log."""
    stop = ("Get-Process -Name " + ",".join(f"'{n}'" for n in GAME_PROCESSES)
            + " -ErrorAction SilentlyContinue | Stop-Process -Force")
    deadline = time.monotonic() + COMMAND_TIMEOUT
    while game_running():
        if time.monotonic() >= deadline:
            raise LayerBuildError(f"The game was still running {COMMAND_TIMEOUT} s after it was told to stop.")
        powershell(stop)
        time.sleep(POLL_SECONDS)


def log_lines() -> list[str]:
    if not LOG_FILE.exists():
        return []
    return LOG_FILE.read_text(encoding="utf-8", errors="replace").splitlines()


def wait_log(pattern: str, from_line: int, timeout: int) -> str:
    """The first log line at or after from_line that matches; raises on timeout."""
    regex = re.compile(pattern)
    deadline = time.monotonic() + timeout
    while time.monotonic() < deadline:
        for line in log_lines()[from_line:]:
            if regex.search(line):
                return line
        time.sleep(POLL_SECONDS)
    raise LayerBuildError(f"Timed out after {timeout} s waiting for the log line /{pattern}/.")


def send(*commands: str) -> int:
    """Queues debug commands; returns the log length before they run, for wait_log."""
    mark = len(log_lines())
    existing = BRIDGE_FILE.read_text(encoding="utf-8").splitlines() if BRIDGE_FILE.exists() else []
    BRIDGE_FILE.write_text("\n".join([*existing, *commands]) + "\n", encoding="utf-8")
    return mark


def run(command: str, done_pattern: str, timeout: int = COMMAND_TIMEOUT) -> str:
    return wait_log(done_pattern, send(command), timeout)


def new_saves(before: set[str]) -> list[str]:
    return sorted(p.name for p in SAVES_DIR.iterdir() if p.is_dir() and p.name not in before
                  and p.name.startswith(SAVE_PREFIX))


def copy_back(name: str, report: Report) -> bool:
    source = DEPLOYED_LAYERS / name
    if not source.exists():
        return False
    REPO_LAYERS.mkdir(parents=True, exist_ok=True)
    shutil.copy2(source, REPO_LAYERS / name)
    report.add(f"Copied {name} into the repository ({source.stat().st_size:,} bytes).")
    return True


def write_variant(unique_id: str, has_inputs: bool, label: str, report: Report) -> bool:
    """With a farm loaded and the mod's ids in force: gaps, and the answers when there is an inputs
    file. True when the answers for this variant were written."""
    gaps_name = f"lexicon-gaps-{label}.md"
    report.add(run(f"tly_lexicon gaps {gaps_name}", RESULT + r"tly_lexicon gaps").split("] ", 1)[-1])
    gaps = TLY_MOD_DIR / gaps_name
    if gaps.exists():
        shutil.copy2(gaps, OUT_ROOT / unique_id / gaps_name)
        gaps.unlink()
    if not has_inputs:
        return False
    # The command can warn before it builds; only its last line (written, or why not) ends the wait.
    line = run(f"tly_lexicon write {unique_id}", RESULT + WRITE_DONE_PATTERN, LOAD_TIMEOUT)
    report.add(f"[{label}] " + line.split("] ", 1)[-1])
    if f"wrote variant '{label}'" in line:
        return True
    report.ask(f"`tly_lexicon write {unique_id}` did not write the {label} variant: {line.split('] ', 1)[-1]}")
    return False


def own_upgrade(save: str, upgrade: str, report: Report) -> bool:
    """Buys an upgrade, sleeps so it is saved, and reloads the farm. False when the night did not save."""
    save_file = SAVES_DIR / save / save
    stamp = save_file.stat().st_mtime if save_file.exists() else 0.0
    mark = send(f"tly_addjp {UPGRADE_JP}", f"tly_buyupgrade {upgrade}")
    # A new farm opens its focus card picks one after another, then the weekly screen; a pick
    # still open stops the night. Each pick needs its own tick, so they are sent one at a time.
    # A farm past its first night has none, and the picks sent then do nothing.
    hub = re.compile(HUB_OPEN_PATTERN)
    for _ in range(MAX_FOCUS_PICKS):
        if any(hub.search(line) for line in log_lines()[mark:]):
            break
        send("tly_focus card 0")
        time.sleep(SETTLE_SECONDS)
    send("tly_sleep")
    deadline = time.monotonic() + SLEEP_TIMEOUT
    while time.monotonic() < deadline:
        if save_file.exists() and save_file.stat().st_mtime > stamp:
            break
        time.sleep(POLL_SECONDS)
    else:
        report.ask(f"The farm did not save after `tly_sleep`, so nothing was written for a farm that owns `{upgrade}`. "
                   "Write it by hand (docs/lexicon-layers.md, step 5).")
        return False
    time.sleep(SETTLE_SECONDS)
    send("tly_totitle")
    time.sleep(SETTLE_SECONDS * 2)
    run(f"tly_loadsave {save}", RUN_READY_PATTERN, LOAD_TIMEOUT)
    return True


@dataclass(frozen=True)
class Pass:
    """One farm's worth of variants: the mods installed beside the layer's own, and the upgrade the
    farm owns before anything is written. Each pass writes its stem and the stem with Pierre's line."""
    name: str                      # the suffix the variants carry: "", "keep_minecarts", "mixed_seed_pool"
    extra_mods: tuple[str, ...] = ()
    upgrade: str | None = None

    def variant(self, pierre: bool) -> str:
        stem = PIERRE_UPGRADE if pierre else "base"
        return stem + (VARIANT_JOINER + self.name if self.name else "")


def passes_for(unique_id: str) -> list[Pass]:
    """The plain pass, one per upgrade a back door of the layer needs, and the Mixed Seeds pool pass
    when the layer fills that pool (docs/lexicon-layers.md, MapBackDoors and "The Mixed Seeds pool")."""
    passes = [Pass("")]
    inputs_path = REPO_LAYERS / f"{unique_id}.inputs.json"
    if not inputs_path.exists():
        return passes
    inputs = json5.loads(inputs_path.read_text(encoding="utf-8-sig"))
    doors = sorted({d["WhenUpgrade"] for d in inputs.get("MapBackDoors") or [] if d.get("WhenUpgrade")})
    passes += [Pass(upgrade, upgrade=upgrade) for upgrade in doors]
    if inputs.get("FillsMixedSeedPool"):
        passes.append(Pass(MIXED_SEED_POOL, extra_mods=(ITEM_EXTENSIONS_ID,)))
    return passes


def delete_farm(save: str) -> None:
    """Removes a farm this run made, and the per-save files Farm Type Manager wrote for it (its own and its content packs').
    Refuses a folder older than a test farm can be: a wrong name here once deleted real saves."""
    folder = SAVES_DIR / save
    if folder.exists() and time.time() - folder.stat().st_ctime > MAX_TEST_FARM_AGE_SECONDS:
        raise LayerBuildError(f"{save} was made more than {MAX_TEST_FARM_AGE_SECONDS // 3600} hours ago, "
                              "so it is not a farm this run made. Not deleted.")
    shutil.rmtree(folder, ignore_errors=True)
    ftm = top_folders().get(FARM_TYPE_MANAGER)
    for suffix in FTM_SAVE_SUFFIXES if ftm else ():
        (ftm / "data" / (save + suffix)).unlink(missing_ok=True)
    # Farm Type Manager also keeps a file per save inside each of its content packs.
    for pack_file in MODS_DIR.glob(f"*/**/data/{save}{FTM_PACK_SAVE_SUFFIX}"):
        pack_file.unlink(missing_ok=True)


def report_moves(unique_id: str, report: Report) -> None:
    """The answers that differ from the committed answers file: what this run's rules or inputs changed."""
    result = subprocess.run([sys.executable, str(MOVES_SCRIPT), unique_id], capture_output=True, text=True,
                            encoding="utf-8", errors="replace", check=False)
    lines = [line for line in (result.stdout + result.stderr).splitlines() if line.strip()]
    if result.returncode != 0 or not lines:
        report.ask(f"`lexicon-moves.py {unique_id}` did not run ({' '.join(lines)[:300]}). Run it by hand.")
        return
    report.add("Against the committed answers file: " + lines[0])
    for line in lines[1:-1]:
        report.add(line)
    if any(line.lstrip().startswith("- ") for line in lines[1:]):
        report.ask("Answers moved against the committed file (listed above; the full list is in test-output/lexicon-moves.md). "
                   "Each is either meant, and named in the commit, or a regression to fix. After a rule change run "
                   "`uv run tools/lexicon-moves.py` over vanilla and every layer once they are all regenerated.")


def scan_supported_mods(unique_id: str, own_tops: set[str], mods: list[ModFolder], report: Report) -> None:
    """The other way round: what each installed mod that already has a layer does only when THIS
    mod is installed. Both are supported, so a player may run them together."""
    target_ids = {m.unique_id.lower() for m in mods if m.top in own_tops}
    supported = {p.name.split(".inputs.json")[0].lower() for p in REPO_LAYERS.glob("*.inputs.json")}
    folders = top_folders()
    for layer_mod in (m for m in mods if m.unique_id.lower() in supported and m.top not in own_tops):
        layer_ids = {m.unique_id.lower() for m in mods if m.top == layer_mod.top}
        if not layer_combinations.mentions(folders[layer_mod.top], target_ids):
            continue
        for other in layer_combinations.scan([folders[layer_mod.top]], layer_ids):
            if other.unique_id.lower() not in target_ids:
                continue
            places = other.data_patches + other.loose_lines
            shown = "\n".join(f"      - {p}" for p in places[:MAX_PATCHES_SHOWN])
            report.ask(
                f"The supported mod **{layer_mod.unique_id}** has content that depends on this one: "
                f"{len(other.data_patches)} patch(es) to data the lexicon reads, {len(other.loose_lines)} line(s) elsewhere, "
                f"{other.other_patches} patch(es) to other things. Sort it as a combination (docs/lexicon-layers.md, 'Combinations').\n{shown}")


def scan_combinations(unique_id: str, mods: list[ModFolder], report: Report) -> None:
    """Lists what the mod's own files do only beside another mod, sorted by whether it can matter."""
    own_tops = {m.top for m in mods if m.unique_id.lower() == unique_id.lower()}
    # Content conditional on a mod this one requires is always on: not a combination.
    required_tops = resolve([unique_id], mods, Report(unique_id))
    own_ids = {m.unique_id.lower() for m in mods if m.top in own_tops | required_tops}
    others = layer_combinations.scan([top_folders()[top] for top in sorted(own_tops)], own_ids)
    scan_supported_mods(unique_id, own_tops, mods, report)
    if not others:
        report.add("No content in the mod's files depends on another mod being installed.")
        return
    supported = {p.name.split(".inputs.json")[0].lower() for p in REPO_LAYERS.glob("*.inputs.json")}
    quiet = [m for m in others if not m.data_patches and not m.loose_lines]
    if quiet:
        report.add(f"{len(quiet)} other mod(s) are named only by patches to things the lexicon does not read "
                   "(dialogue, schedules, events, portraits): " + ", ".join(m.unique_id for m in quiet) + ".")
    for other in (m for m in others if m.data_patches):
        kind = "a supported mod" if other.unique_id.lower() in supported else "a mod with no layer"
        shown = "\n".join(f"      - {p}" for p in other.data_patches[:MAX_PATCHES_SHOWN])
        more = len(other.data_patches) - MAX_PATCHES_SHOWN
        report.ask(
            f"Combination content with **{other.unique_id}** ({kind}): {len(other.data_patches)} patch(es) to data the "
            f"lexicon reads, {other.other_patches} to other things. Sort each: no effect on an answer, removes or "
            "closes something (a rule for when that mod is installed), or adds something (ignored unless you want "
            f"it supported).\n{shown}" + (f"\n      - ... and {more} more" if more > 0 else ""))
    loose = [m for m in others if m.loose_lines and not m.data_patches]
    if loose:
        shown = "\n".join(f"      - **{m.unique_id}** ({len(m.loose_lines)} line(s)): `{m.loose_lines[0]}`" for m in loose)
        report.ask(f"{len(loose)} other mod(s) are named outside a patch's own condition, so they could not be sorted. "
                   f"Read each line:\n{shown}")


def computed_availability(status_line: str) -> list[str]:
    """The availability keys `tly_lexicon status` says were built this session instead of served
    (its line `availability keys present: ...; computed this session: <keys or none>.`)."""
    keys = status_line.rsplit(COMPUTED_THIS_SESSION, 1)[-1].strip().rstrip(".")
    return [] if keys == NONE_LISTED else [k.strip() for k in keys.split(",") if k.strip()]


def check_layer(unique_id: str, report: Report) -> bool:
    """A restart with the files in place must serve the layer, with nothing different and no
    availability answer built at load. True when it does.

    `tly_lexicon diff` ignores the availability answers' inputs stamp, so it cannot see a stamp
    written before the catch rates moved: the first write after a rule change that moves catch rates
    stores availability stamped with the old rates, and every load then builds availability. Such a
    check is not clean, so the caller writes again from answers that carry the new rates."""
    mark = send("tly_lexicon status")
    status = wait_log(RESULT + r"tly_lexicon status: origin", mark, COMMAND_TIMEOUT)
    report.add(status.split("] ", 1)[-1])
    if "origin: shipped" not in status:
        report.ask("After a restart the answers are not served as shipped (see the status line above). "
                   "Check the layer's version, its variants and the log.")
    availability = wait_log(RESULT + AVAILABILITY_STATUS, mark, COMMAND_TIMEOUT)
    report.add(availability.split("] ", 1)[-1])
    stale = computed_availability(availability)
    if stale:
        report.add(f"Availability {', '.join(stale)} was built at load, not served: the stored inputs stamp is stale.")
    diff = run("tly_lexicon diff", RESULT + r"tly_lexicon diff", LOAD_TIMEOUT)
    report.add(diff.split("] ", 1)[-1])
    return "origin: shipped" in status and not stale and " 0 difference(s)" in diff


def stored_variants(unique_id: str) -> list[str]:
    """The save variants the repository's answers file holds."""
    path = REPO_LAYERS / f"{unique_id}.answers.json"
    if not path.exists():
        return []
    return sorted((json5.loads(path.read_text(encoding="utf-8")).get("Deltas") or {}).keys())


def report_updates(report: Report) -> None:
    """SMAPI lists the installed mods that have a newer version; each is a question, once."""
    always_on = {name.lower() for name in ALWAYS_ON}
    for line in log_lines():
        match = UPDATE_PATTERN.search(line)
        if not match or match.group(1).replace(" ", "").lower() in always_on:
            continue
        question = (f"SMAPI says a newer version is out: {match.group(1)} {match.group(2)} (installed {match.group(3)}). "
                    "The layer answers for the installed version only; update the mod and run this again.")
        if question not in report.questions:
            report.ask(question)


def read_ids(path: Path) -> set[str] | None:
    return set(json5.loads(path.read_text(encoding="utf-8-sig"))) if path.exists() else None


def report_id_changes(before: set[str] | None, after: set[str] | None, report: Report) -> None:
    """What the installed version adds and drops against the ids the repository held: the exact
    list of data entries a mod update changed. Only meaningful with --fresh-ids (the file only grows otherwise)."""
    if before is None or after is None:
        return
    added, removed = sorted(after - before), sorted(before - after)
    if not added and not removed:
        report.add("The mod's data entries are the same as the ids file in the repository held.")
        return
    lines = [f"  - gone: `{i}`" for i in removed[:MAX_ID_CHANGES]] + [f"  - new: `{i}`" for i in added[:MAX_ID_CHANGES]]
    more = max(0, len(removed) - MAX_ID_CHANGES) + max(0, len(added) - MAX_ID_CHANGES)
    report.ask(f"The mod's data entries changed against the ids file in the repository: {len(removed)} gone, {len(added)} new. "
               "Check that each hand-written route and ruling in the inputs file still matches.\n"
               + "\n".join(lines) + (f"\n  - ... and {more} more" if more else ""))


def save_log(out: Path, name: str) -> None:
    if LOG_FILE.exists():
        shutil.copy2(LOG_FILE, out / f"SMAPI-{name}.txt")


def run_pass(unique_id: str, layer_pass: Pass, mods: list[ModFolder], has_inputs: bool, skip_pierre: bool,
             keep_saves: bool, report: Report, written: list[str], mod_ids: list[str] | None = None) -> None:
    """One farm: its mods enabled, the ids, then the two variants written and checked until they agree.
    `unique_id` names the layer; `mod_ids` are the mods to enable when that is not one mod (a combination)."""
    out = OUT_ROOT / unique_id
    tag = layer_pass.name or "plain"
    needed = resolve([*(mod_ids or [unique_id]), *layer_pass.extra_mods], mods, report)
    # Everything in an enabled folder loads, and whatever it adds is written into this layer's ids.
    loaded = sorted(m.unique_id for m in mods if m.top in needed and m.top not in ALWAYS_ON)
    report.add(f"Pass {tag}: enabling {', '.join(sorted(needed))} (mods: {', '.join(loaded)}).")
    saves_before = {p.name for p in SAVES_DIR.iterdir() if p.is_dir()}
    renamed: dict[str, str] = {}
    save: str | None = None
    try:
        set_enabled(needed, renamed)
        launch()
        run("tly_newgame standard skipintro layerbuild", RUN_READY_PATTERN, LOAD_TIMEOUT)
        report.add(run(f"tly_lexicon ids {unique_id}", r"tly_lexicon ids:").split("] ", 1)[-1])
        made = new_saves(saves_before)
        if len(made) != 1:
            # Not exactly the one farm this run made: something else touched the saves, so none is ours to use.
            raise LayerBuildError(f"Expected one new farm in the saves folder and found {len(made)} ({', '.join(made) or 'none'}).")
        save = made[0]
        save_log(out, f"{tag}-1-ids")
        report_updates(report)
        close_game()
        # The farm as it was made, before any night: every round starts from it.
        fresh_farm = out / "farm"
        shutil.rmtree(fresh_farm, ignore_errors=True)
        shutil.copytree(SAVES_DIR / save, fresh_farm)

        # The answers a write stores read some facts (the catch rates) from the answers the load was
        # served, so a layer written over an out-of-date one can take a second round to agree with
        # a fresh build. Rounds stop at the first clean check.
        for round_number in range(1, MAX_ROUNDS + 1):
            restore_farm(fresh_farm, save)
            launch()
            run(f"tly_loadsave {save}", RUN_READY_PATTERN, LOAD_TIMEOUT)
            ready = layer_pass.upgrade is None or own_upgrade(save, layer_pass.upgrade, report)
            wrote_all = ready
            if ready:
                wrote = write_variant(unique_id, has_inputs, layer_pass.variant(pierre=False), report)
                wrote_all = wrote
                if wrote:
                    written.append(layer_pass.variant(pierre=False))
                if not skip_pierre and own_upgrade(save, PIERRE_UPGRADE, report):
                    report.add(run(f"tly_lexicon ids {unique_id}", r"tly_lexicon ids:").split("] ", 1)[-1])
                    wrote = write_variant(unique_id, has_inputs, layer_pass.variant(pierre=True), report)
                    wrote_all = wrote_all and wrote
                    if wrote:
                        written.append(layer_pass.variant(pierre=True))
            errors = sum(1 for line in log_lines() if " ERROR " in line)
            save_log(out, f"{tag}-2-write-round{round_number}")
            if errors:
                report.ask(f"The SMAPI log holds {errors} ERROR line(s); it is saved beside this report as "
                           f"SMAPI-{tag}-2-write-round{round_number}.txt.")
            close_game()

            copy_back(f"{unique_id}.ids.json", report)
            # A variant that was not written leaves the answers file as it was: it is not copied back.
            if not (wrote_all and has_inputs and copy_back(f"{unique_id}.answers.json", report)):
                break
            launch()
            run(f"tly_loadsave {save}", RUN_READY_PATTERN, LOAD_TIMEOUT)
            clean = check_layer(unique_id, report)
            save_log(out, f"{tag}-3-check-round{round_number}")
            close_game()
            if not skip_pierre:
                # The farm now owns Pierre's line, so that check read the Pierre variant only. The base
                # variant is checked on the farm as it was made (with the pass's upgrade bought again).
                restore_farm(fresh_farm, save)
                launch()
                run(f"tly_loadsave {save}", RUN_READY_PATTERN, LOAD_TIMEOUT)
                if layer_pass.upgrade is None or own_upgrade(save, layer_pass.upgrade, report):
                    clean = check_layer(unique_id, report) and clean
                else:
                    clean = False
                save_log(out, f"{tag}-3-check-base-round{round_number}")
                close_game()
            if clean:
                break
            if round_number == MAX_ROUNDS:
                report.ask(f"Pass {tag}: after {MAX_ROUNDS} rounds the check is still not clean: a fresh build differs "
                           "from the answers written, or availability was built at load (see the last status and diff "
                           "lines above and lexicon-diff.md in the mod folder). Do not commit these answers as they are.")
            else:
                report.add(f"Pass {tag}, round {round_number}: the check is not clean (a difference, or availability "
                           "built at load); writing again from the answers this round wrote.")
        shutil.rmtree(fresh_farm, ignore_errors=True)
    finally:
        try:
            close_game()
        finally:
            restore_folders(renamed)
            # Only the farm this pass made and named, never "whatever is new".
            if save is not None and not keep_saves:
                delete_farm(save)


def build(unique_id: str, skip_pierre: bool, keep_saves: bool, fresh_ids: bool, only: str | None) -> Report:
    report = Report(unique_id)
    out = OUT_ROOT / unique_id
    out.mkdir(parents=True, exist_ok=True)
    if game_running():
        raise LayerBuildError("The game is running. Close it first; this script starts and stops it.")
    mods = read_manifests()
    target = next((m for m in mods if m.unique_id.lower() == unique_id.lower()), None)
    if target is None:
        raise LayerBuildError(f"No installed mod has the UniqueID {unique_id}.")
    report.add(f"{unique_id} {target.version}.")
    has_inputs = (REPO_LAYERS / f"{unique_id}.inputs.json").exists()
    if has_inputs:
        shutil.copy2(REPO_LAYERS / f"{unique_id}.inputs.json", DEPLOYED_LAYERS / f"{unique_id}.inputs.json")
        checked = re.search(r'"CheckedVersion"\s*:\s*"([^"]*)"', (REPO_LAYERS / f"{unique_id}.inputs.json").read_text(encoding="utf-8"))
        if checked and checked.group(1) != target.version:
            report.ask(f"The inputs file was checked against {checked.group(1)} and {target.version} is installed. "
                       "Read the gaps report for what the update changed, then set CheckedVersion.")
    else:
        report.ask("There is no inputs file yet, so only the ids and the gaps report were written. "
                   "Read lexicon-gaps-base.md, write the inputs file, and run this again.")
    # The answers file is added to variant by variant, so the one in the repository is the base to
    # write onto. The ids file only grows too; --fresh-ids starts it over.
    if (REPO_LAYERS / f"{unique_id}.answers.json").exists():
        shutil.copy2(REPO_LAYERS / f"{unique_id}.answers.json", DEPLOYED_LAYERS / f"{unique_id}.answers.json")
    if fresh_ids:
        (DEPLOYED_LAYERS / f"{unique_id}.ids.json").unlink(missing_ok=True)
    elif (REPO_LAYERS / f"{unique_id}.ids.json").exists():
        shutil.copy2(REPO_LAYERS / f"{unique_id}.ids.json", DEPLOYED_LAYERS / f"{unique_id}.ids.json")

    ids_before = read_ids(REPO_LAYERS / f"{unique_id}.ids.json")
    written: list[str] = []
    for layer_pass in passes_for(unique_id):
        if only is not None and (layer_pass.name or "plain") != only:
            continue
        run_pass(unique_id, layer_pass, mods, has_inputs, skip_pierre, keep_saves, report, written)
    for variant in stored_variants(unique_id):
        if has_inputs and variant not in written:
            report.ask(f"The answers file holds the variant `{variant}`, which this run did not write again "
                       "(docs/lexicon-layers.md says how each variant is written).")
    report_id_changes(ids_before, read_ids(REPO_LAYERS / f"{unique_id}.ids.json"), report)
    if written:
        report_moves(unique_id, report)
    scan_combinations(unique_id, mods, report)
    return report


def write_report(report: Report) -> Path:
    path = OUT_ROOT / report.unique_id / "report.md"
    body = [f"# Layer build: {report.unique_id}", "", "## What ran", ""]
    body += [f"- {line}" for line in report.lines]
    body += ["", f"## Questions ({len(report.questions)})", ""]
    body += [f"{n}. {q}" for n, q in enumerate(report.questions, start=1)] or ["None."]
    path.write_text("\n".join(body) + "\n", encoding="utf-8")
    return path


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("unique_id", nargs="+", help="the mod's manifest UniqueID; two ids build their combination")
    parser.add_argument("--skip-pierre", action="store_true", help="write the base variant only")
    parser.add_argument("--keep-saves", action="store_true", help="leave the farm this run made")
    parser.add_argument("--fresh-ids", action="store_true", help="start the ids file over instead of adding to it")
    parser.add_argument("--only", help="run one pass only: plain, an upgrade id (keep_minecarts) or mixed_seed_pool")
    args = parser.parse_args()
    logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s %(message)s", datefmt="%H:%M:%S")
    try:
        if len(args.unique_id) == 1:
            report = build(args.unique_id[0], args.skip_pierre, args.keep_saves, args.fresh_ids, args.only)
        else:
            report = layer_pair.build_pair(sys.modules[__name__], args.unique_id, args.skip_pierre, args.keep_saves,
                                           args.fresh_ids, args.only)
    except LayerBuildError as error:
        log.error("%s", error)
        return 1
    for items in routeless.scan(report.unique_id).values():
        report.ask("The answers date these with no route to them, so a board could ask for what nobody can have: "
                   f"{', '.join(items)}. Give each a route, or list it in NotYearOne (tools/routeless.py says why this happens).")
    log.info("Report: %s (%d question(s)).", write_report(report), len(report.questions))
    return 0


if __name__ == "__main__":
    sys.exit(main())
