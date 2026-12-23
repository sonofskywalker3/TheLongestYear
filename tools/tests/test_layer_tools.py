"""Unit tests for the layer tools' pure parts (no game, no Mods folder).

Run: uv run --with pytest --with json5 pytest tools/tests -q
"""
from __future__ import annotations

import importlib.util
import sys
from pathlib import Path

import pytest

TOOLS = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(TOOLS))

import layer_combinations  # noqa: E402
import layer_pair  # noqa: E402

_spec = importlib.util.spec_from_file_location("layer_build_under_test", TOOLS / "layer-build.py")
lb = importlib.util.module_from_spec(_spec)
sys.modules[_spec.name] = lb
_spec.loader.exec_module(lb)

POOL = "mixed_seed_pool"
FILLER = "Cornucopia.MoreCrops"
NEEDS_FRAMEWORK = "skellady.SBVCP"


def mod(top: str, unique_id: str, requires: tuple[str, ...] = ()) -> object:
    return lb.ModFolder(top, unique_id, "1.0.0", requires, Path(top))


MODS = [
    mod("Cornucopia", FILLER),
    mod("Sunberry", NEEDS_FRAMEWORK, (lb.ITEM_EXTENSIONS_ID,)),
    mod("ItemExtensions", lb.ITEM_EXTENSIONS_ID),
    mod("EastScarp", "Lemurkat.EastScarp"),
    mod("DeepWoods", "maxmakesmods.deepwoodsmod"),
]


@pytest.fixture
def layer_passes(monkeypatch: pytest.MonkeyPatch) -> dict[str, list]:
    """Each layer's own passes, as passes_for would read them from its inputs file."""
    table: dict[str, list] = {
        FILLER: [lb.Pass(""), lb.Pass(POOL, extra_mods=(lb.ITEM_EXTENSIONS_ID,))],
        NEEDS_FRAMEWORK: [lb.Pass("")],
        "Lemurkat.EastScarp": [lb.Pass("")],
        "maxmakesmods.deepwoodsmod": [lb.Pass(""), lb.Pass("keep_minecarts", upgrade="keep_minecarts")],
    }
    monkeypatch.setattr(lb, "passes_for", lambda layer: table.get(layer, [lb.Pass("")]))
    return table


@pytest.mark.parametrize(
    ("ids", "expected"),
    [
        # Sunberry requires Item Extensions, so a game with Cornucopia beside it always holds the pool.
        ([FILLER, NEEDS_FRAMEWORK], [POOL]),
        # East Scarp does not load the framework: the plain pass stays and the pool pass is added.
        ([FILLER, "Lemurkat.EastScarp"], ["", POOL]),
        # No mod fills the pool: nothing changes, even with the framework loaded.
        ([NEEDS_FRAMEWORK, "Lemurkat.EastScarp"], [""]),
    ],
)
def test_pair_passes_follow_the_pool(layer_passes: dict, ids: list[str], expected: list[str]) -> None:
    passes = layer_pair.passes_for_pair(lb, layer_pair.pair_name(ids), ids, MODS)
    assert [p.name for p in passes] == expected


def test_pool_always_on_joins_a_door_pass_in_ordinal_order(layer_passes: dict) -> None:
    layer_passes[NEEDS_FRAMEWORK] = [lb.Pass(""), lb.Pass("keep_minecarts", upgrade="keep_minecarts")]
    ids = [FILLER, NEEDS_FRAMEWORK]
    passes = layer_pair.passes_for_pair(lb, layer_pair.pair_name(ids), ids, MODS)
    door = next(p for p in passes if p.upgrade == "keep_minecarts")
    # AnswerSet.VariantName sorts the suffixes ordinally after the stem.
    assert door.variant(pierre=False) == "base+keep_minecarts+mixed_seed_pool"
    assert lb.ITEM_EXTENSIONS_ID in door.extra_mods


@pytest.mark.parametrize(
    ("line", "expected"),
    [
        ("[The Longest Year] tly_lexicon status: availability keys present: Easy|kitchen, Normal|no_kitchen; "
         "computed this session: none.", []),
        ("[The Longest Year] tly_lexicon status: availability keys present: Normal|no_kitchen; "
         "computed this session: Normal|no_kitchen, Easy|no_kitchen.", ["Normal|no_kitchen", "Easy|no_kitchen"]),
    ],
)
def test_status_line_names_availability_built_at_load(line: str, expected: list[str]) -> None:
    assert lb.computed_availability(line) == expected


def test_trigger_action_token_is_listed_beside_sorted_patches(tmp_path: Path) -> None:
    (tmp_path / "content.json").write_text(
        '{"Changes": [{"Action": "EditData", "Target": "Data/Objects", "When": {"HasMod |contains=Other.Mod": true}},'
        ' {"Action": "Include", "FromFile": "data/forage.json"}]}', encoding="utf-8")
    (tmp_path / "data").mkdir()
    (tmp_path / "data" / "forage.json").write_text(
        '{"Changes": [{"Action": "EditData", "Target": "Data/TriggerActions", "Entries": {"A": {"Actions": [\n'
        '"If RANDOM 0.2, {{HasMod |contains=Other.Mod}} ## spacechase0.SpaceCore_TriggerSpawnGroup G Custom_Map"\n'
        ']}}}]}', encoding="utf-8")
    found = {m.unique_id: m for m in layer_combinations.scan([tmp_path], {"own.mod"})}
    other = found["Other.Mod"]
    assert len(other.data_patches) == 1
    assert other.data_patch_mods == [("other.mod",)]
    assert [line.split(":")[0] for line in other.loose_lines] == ["data/forage.json"]


def test_a_pair_that_loads_a_third_supported_mod_is_named(monkeypatch: pytest.MonkeyPatch, tmp_path: Path) -> None:
    for layer in (FILLER, NEEDS_FRAMEWORK, "Lemurkat.EastScarp", "DN.SnS"):
        (tmp_path / f"{layer}.inputs.json").write_text("{}", encoding="utf-8")
    monkeypatch.setattr(lb, "REPO_LAYERS", tmp_path)
    mods = [*MODS, mod("SwordAndSorcery", "DN.SnS", ("Lemurkat.EastScarp",))]
    assert layer_pair.supported_brought_along(lb, ["DN.SnS", NEEDS_FRAMEWORK], mods) == ["Lemurkat.EastScarp"]
    assert layer_pair.supported_brought_along(lb, ["DN.SnS", "Lemurkat.EastScarp"], mods) == []


def test_restore_farm_waits_for_a_save_the_game_still_holds(monkeypatch: pytest.MonkeyPatch, tmp_path: Path) -> None:
    saves, fresh = tmp_path / "Saves", tmp_path / "farm"
    (saves / "f_1").mkdir(parents=True)
    (saves / "f_1" / "old.txt").write_text("old")
    fresh.mkdir()
    (fresh / "new.txt").write_text("new")
    monkeypatch.setattr(lb, "SAVES_DIR", saves)
    real_rmtree, refusals = lb.shutil.rmtree, [2]

    def held_rmtree(path: Path, ignore_errors: bool = False) -> None:
        if refusals[0]:
            refusals[0] -= 1
            return
        real_rmtree(path, ignore_errors=ignore_errors)

    monkeypatch.setattr(lb.shutil, "rmtree", held_rmtree)
    monkeypatch.setattr(lb.time, "sleep", lambda _s: None)
    monkeypatch.setattr(lb.time, "monotonic", lambda: 0.0)
    lb.restore_farm(fresh, "f_1")
    assert sorted(p.name for p in (saves / "f_1").iterdir()) == ["new.txt"]


def test_an_item_dated_without_a_route_is_found():
    import routeless

    vanilla = {"base": {"Obtain": {}, "Availability": {}}}

    def layer(routes, dated, gone=()):
        table = {"EffortDerived": {i: {"EarliestWeek": w} for i, w in dated.items()}}
        return {"Deltas": {"base": {"Obtain": routes, "Availability": {"Normal": table}}}, "Removals": {"base": {"Obtain": list(gone)}}}

    answers = {"A": layer({"x": [1], "y": [1], "z": [1]}, {"x": 3, "y": None, "z": 3}), "B": layer({}, {"x": 3, "z": 3}),
               "A+B": layer({"x": []}, {"x": 3, "y": 3}, gone=["y", "z"])}
    assert routeless.dated_without_route(("A",), answers, vanilla) == set()
    # x lost its route, y had it removed; z has no route either, but the pair's own table no longer dates it.
    assert routeless.dated_without_route(routeless.layer_names("A+B"), answers, vanilla) == {"x", "y"}
