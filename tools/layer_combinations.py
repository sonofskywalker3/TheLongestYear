# /// script
# requires-python = ">=3.11"
# dependencies = ["json5"]
# ///
"""What a mod's own files do only when ANOTHER mod is installed, sorted by whether it can matter.

Used by layer-build.py. Two readings of the same files:
  - Content Patcher patches whose `When` names HasMod, followed through Include files. Each is
    sorted by its Target: data the lexicon reads (objects, shops, locations, maps, ...) or not
    (dialogue, schedules, portraits, events).
  - Every line that says HasMod anywhere else (a token inside a value, another framework's file).
    These cannot be sorted by machine and are listed for a person.

Run on its own (`uv run tools/layer_combinations.py`) it audits every combination of the supported
mods installed in the Mods folder (the layers with an inputs file): for each pair, what either mod's
files do only beside the other, every patch naming two other supported mods (a triple), and whether
the pair has a combination file. It writes test-output/layer-combinations/audit.md. Content a mod
makes in C# code, with no data file, is not seen.
"""
from __future__ import annotations

import importlib.util
import logging
import re
import sys
from dataclasses import dataclass, field
from pathlib import Path

import json5

# Asset names the lexicon's inputs are built from. A patch to anything else changes no answer.
READ_TARGETS = (
    "data/objects", "data/bigcraftables", "data/shops", "data/locations", "data/fish", "data/crops",
    "data/fruittrees", "data/machines", "data/cookingrecipes", "data/craftingrecipes", "data/farmanimals",
    "data/buildings", "data/garbagecans", "data/fishponddata", "data/passivefestivals", "data/monsters",
    "data/wildtrees", "data/festivals/festivaldates", "data/monsterslayerquests", "data/bundles",
    "data/minecarts", "data/triggeractions", "data/weapons", "data/tools", "data/locationcontexts", "maps/",
)
MOD_ID_PATTERN = re.compile(r"[A-Za-z][\w\-]*(?:\.[\w\-]+)+")
NOT_MOD_ID_SUFFIXES = (".json", ".png", ".tmx", ".tbin", ".xnb", ".ogg", ".wav", ".txt")
HAS_MOD = "hasmod"
TOKEN_OPEN, TOKEN_CLOSE = "{{", "}}"
SCANNED_SUFFIXES = frozenset({".json"})
CONTENT_FILE = "content.json"
NEGATED_VALUES = frozenset({"false"})
MAX_DETAIL = 160
NEGATION = "!"

log = logging.getLogger("layer-build")


@dataclass
class OtherMod:
    """One other mod the files mention, and what they do when it is (or is not) installed."""
    unique_id: str
    data_patches: list[str] = field(default_factory=list)   # patches to data the lexicon reads
    other_patches: int = 0                                  # patches to anything else
    loose_lines: list[str] = field(default_factory=list)    # HasMod lines outside a patch's When
    # Every other mod each data patch's conditions name, in the order of data_patches, with NEGATION in
    # front of one that must NOT be installed: a patch naming two other mods depends on all three.
    data_patch_mods: list[tuple[str, ...]] = field(default_factory=list)


def is_mod_id(text: str, own_ids: set[str]) -> bool:
    return text.lower() not in own_ids and not text.lower().endswith(NOT_MOD_ID_SUFFIXES)


def when_mods(when: object, own_ids: set[str]) -> list[tuple[str, bool]]:
    """(mod id, negated) for every HasMod condition in a patch's When block."""
    found: list[tuple[str, bool]] = []
    if not isinstance(when, dict):
        return found
    for key, value in when.items():
        if HAS_MOD not in str(key).lower():
            continue
        negated = str(value).strip().lower() in NEGATED_VALUES
        found += [(i, negated) for i in MOD_ID_PATTERN.findall(f"{key} {value}") if is_mod_id(i, own_ids)]
    return found


def read_json(path: Path) -> dict | None:
    try:
        data = json5.loads(path.read_text(encoding="utf-8-sig", errors="replace"))
    except ValueError as error:
        log.warning("Could not read %s (%s); its patches are not sorted.", path, error)
        return None
    return data if isinstance(data, dict) else None


def describe(patch: dict, source: Path, pack: Path, negated: bool) -> str:
    keys = list((patch.get("Entries") or patch.get("MapProperties") or patch.get("Fields") or {}).keys())
    parts = [
        "UNLESS installed:" if negated else "WITH it:",
        str(patch.get("Action", "?")),
        str(patch.get("Target", ""))[:70],
        f"({source.relative_to(pack).as_posix()}",
        f"{str(patch.get('LogName', ''))[:50]})",
    ]
    if patch.get("FromFile"):
        parts.append(f"from {str(patch['FromFile'])[-50:]}")
    if keys:
        parts.append(f"keys {str(keys)[:90]}")
    return " ".join(p for p in parts if p)[:MAX_DETAIL * 2]


def walk_patches(changes: object, source: Path, pack: Path, inherited: list[tuple[str, bool]],
                 own_ids: set[str], found: dict[str, OtherMod], seen: set[Path]) -> None:
    for patch in changes if isinstance(changes, list) else []:
        if not isinstance(patch, dict):
            continue
        mods = when_mods(patch.get("When"), own_ids) + inherited
        if patch.get("Action") == "Include":
            for name in str(patch.get("FromFile", "")).split(","):
                include = pack / name.strip()
                # A file included twice under different conditions is read under each; one already
                # being read (a loop) is not.
                if not include.is_file() or include in seen:
                    continue
                data = read_json(include)
                if data is not None:
                    walk_patches(data.get("Changes"), include, pack, mods, own_ids, found, seen | {include})
            continue
        targets = [t.strip().lower() for t in str(patch.get("Target", "")).split(",")]
        reads = any(t.startswith(READ_TARGETS) for t in targets)
        for mod_id, negated in mods:
            entry = found.setdefault(mod_id.lower(), OtherMod(mod_id))
            if reads:
                entry.data_patches.append(describe(patch, source, pack, negated))
                entry.data_patch_mods.append(tuple(sorted({NEGATION * neg + m.lower() for m, neg in mods})))
            else:
                entry.other_patches += 1


def loose_lines(root: Path, own_ids: set[str], found: dict[str, OtherMod], sorted_ids: set[str]) -> None:
    """Every HasMod line in the folder naming a mod the patch walk did not sort, and every {{HasMod}}
    token inside a value (a trigger action's condition) whatever the walk found: a mod that also has
    sorted patches can still spawn things through such a line."""
    for path in sorted(root.rglob("*")):
        if path.suffix.lower() not in SCANNED_SUFFIXES or not path.is_file():
            continue
        lines = path.read_text(encoding="utf-8-sig", errors="replace").splitlines()
        for number, line in enumerate(lines, start=1):
            at = line.lower().find(HAS_MOD)
            if at < 0:
                continue
            tail = line[at:]
            token = line[:at].rstrip().endswith(TOKEN_OPEN)
            # A {{HasMod ...}} token ends at its braces; what follows on the line (an action such
            # as spacechase0.SpaceCore_TriggerSpawnGroup) names no mod.
            if token and TOKEN_CLOSE in tail:
                tail = tail[:tail.index(TOKEN_CLOSE)]
            if tail.rstrip().endswith(":") and number < len(lines):
                tail += " " + lines[number]
            for other in MOD_ID_PATTERN.findall(tail):
                if not is_mod_id(other, own_ids) or (other.lower() in sorted_ids and not token):
                    continue
                place = f"{path.relative_to(root).as_posix()}:{number}: {line.strip()[:MAX_DETAIL]}"
                entry = found.setdefault(other.lower(), OtherMod(other))
                if place not in entry.loose_lines:
                    entry.loose_lines.append(place)


def mentions(root: Path, mod_ids: set[str]) -> bool:
    """Whether any file in the folder names one of these mod ids at all: a cheap test before the
    full reading of a large mod."""
    needles = [i.lower().encode("utf-8") for i in mod_ids]
    for path in root.rglob("*"):
        if path.suffix.lower() in SCANNED_SUFFIXES and path.is_file():
            text = path.read_bytes().lower()
            if any(needle in text for needle in needles):
                return True
    return False


def scan(roots: list[Path], own_ids: set[str]) -> list[OtherMod]:
    """Every other mod the folders' files mention. `own_ids` (lower case) holds the mod's own ids
    and those of everything it requires: content conditional on a required mod is always on."""
    found: dict[str, OtherMod] = {}
    for root in roots:
        for content in sorted(root.rglob(CONTENT_FILE)):
            data = read_json(content)
            if data is not None:
                walk_patches(data.get("Changes"), content, content.parent, [], own_ids, found, {content})
    sorted_ids = set(found)
    for root in roots:
        loose_lines(root, own_ids, found, sorted_ids)
    return sorted(found.values(), key=lambda m: m.unique_id.lower())


AUDIT_OUT = Path(__file__).resolve().parent.parent / "test-output" / "layer-combinations" / "audit.md"
LAYER_BUILD = Path(__file__).resolve().parent / "layer-build.py"
PAIR_JOINER = "+"
MAX_SHOWN = 12


@dataclass
class PairFinding:
    """What the files of one supported mod (`owner`) do only beside another (`other`)."""
    owner: str
    other: str
    data_patches: list[str] = field(default_factory=list)
    loose_lines: list[str] = field(default_factory=list)
    other_patches: int = 0


def load_layer_build():
    """tools/layer-build.py, whose name cannot be imported the usual way."""
    spec = importlib.util.spec_from_file_location("layer_build", LAYER_BUILD)
    module = importlib.util.module_from_spec(spec)
    sys.modules["layer_build"] = module
    spec.loader.exec_module(module)
    return module


def supported_by_id(lb, mods) -> dict[str, str]:
    """Every installed manifest's id (lower case) that sits in a supported mod's folder, to that
    supported mod's UniqueID: a framework part shipped with a mod counts as that mod."""
    layer_ids = sorted(p.name.removesuffix(".inputs.json") for p in lb.REPO_LAYERS.glob("*.inputs.json")
                       if PAIR_JOINER not in p.name)
    owners: dict[str, str] = {}
    for layer_id in layer_ids:
        top = next((m.top for m in mods if m.unique_id.lower() == layer_id.lower()), None)
        for mod in (m for m in mods if top is not None and m.top == top):
            owners[mod.unique_id.lower()] = layer_id
    return owners


def audit() -> str:
    """The audit table as Markdown (see the module docstring)."""
    lb = load_layer_build()
    mods = lb.read_manifests()
    owners = supported_by_id(lb, mods)
    supported = sorted(set(owners.values()), key=str.lower)
    folders = lb.top_folders()
    findings: dict[tuple[str, str], list[PairFinding]] = {}
    triples: list[str] = []
    for owner in supported:
        tops = {m.top for m in mods if owners.get(m.unique_id.lower()) == owner}
        required = lb.resolve([owner], mods, lb.Report(owner))
        own_ids = {m.unique_id.lower() for m in mods if m.top in tops | required}
        for other in scan([folders[t] for t in sorted(tops)], own_ids):
            target = owners.get(other.unique_id.lower())
            if target is None or target == owner:
                continue
            key = tuple(sorted((owner, target), key=str.lower))
            finding = next((f for f in findings.setdefault(key, []) if f.owner == owner), None)
            if finding is None:
                finding = PairFinding(owner, target)
                findings[key].append(finding)
            finding.data_patches += other.data_patches
            finding.loose_lines += [line for line in other.loose_lines if line not in finding.loose_lines]
            finding.other_patches += other.other_patches
            for text, named in zip(other.data_patches, other.data_patch_mods):
                names = sorted({("without " if n.startswith(NEGATION) else "with ") + owners[n.lstrip(NEGATION)]
                                for n in named if n.lstrip(NEGATION) in owners and owners[n.lstrip(NEGATION)] != owner})
                line = f"{owner}, {' and '.join(names)}: {text}"
                # The same patch is met once under each mod its conditions name.
                if len(names) >= 2 and line not in triples:
                    triples.append(line)
    lines = ["# Combination audit", "",
             f"Supported mods installed: {len(supported)} ({', '.join(supported)}).",
             f"Pairs: {len(supported) * (len(supported) - 1) // 2}; with content in either mod's files that depends on "
             f"the other: {len(findings)}.", "",
             "| Pair | File exists | Data patches | Lines elsewhere | Other patches |", "| --- | --- | --- | --- | --- |"]
    for i, a in enumerate(supported):
        for b in supported[i + 1:]:
            key = tuple(sorted((a, b), key=str.lower))
            name = PAIR_JOINER.join(sorted((a, b)))
            exists = (lb.REPO_LAYERS / f"{name}.answers.json").exists()
            found = findings.get(key, [])
            lines.append(f"| {name} | {'yes' if exists else 'no'} | {sum(len(f.data_patches) for f in found)} | "
                         f"{sum(len(f.loose_lines) for f in found)} | {sum(f.other_patches for f in found)} |")
    lines += ["", f"## Patches naming two other supported mods ({len(triples)})", ""]
    lines += [f"- {t}" for t in triples] or ["None."]
    lines += ["", "## Detail", ""]
    for key in sorted(findings):
        for f in findings[key]:
            lines.append(f"### {f.owner} files, with {f.other}")
            lines.append("")
            lines += [f"- patch: {p}" for p in f.data_patches[:MAX_SHOWN]]
            lines += [f"- line: {p}" for p in f.loose_lines[:MAX_SHOWN]]
            more = max(0, len(f.data_patches) - MAX_SHOWN) + max(0, len(f.loose_lines) - MAX_SHOWN)
            if more:
                lines.append(f"- ... and {more} more")
            lines.append(f"- {f.other_patches} patch(es) to things the lexicon does not read")
            lines.append("")
    return "\n".join(lines) + "\n"


def main() -> int:
    logging.basicConfig(level=logging.WARNING, format="%(levelname)s %(message)s")
    text = audit()
    AUDIT_OUT.parent.mkdir(parents=True, exist_ok=True)
    AUDIT_OUT.write_text(text, encoding="utf-8")
    print(text)
    return 0


if __name__ == "__main__":
    sys.exit(main())
