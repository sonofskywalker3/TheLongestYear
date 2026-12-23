"""Items the shipped answers date (so a board can ask for them) although nothing hands them out.

Usage:  python tools/routeless.py        list them for every supported mod and pair; exit 1 when there are any

The week rules and the route list are two readings of the same data. A crop whose seed no shop sells keeps
its season arithmetic, because a mod may hand the seed out some other way, so the week rules cannot see
that a seed was taken off sale for good: Cornucopia stops selling six of its own crops and fruits when
Stardew Valley Expanded is installed, and boards asked for them (found 2026-12-23). layer-build.py runs
this after every build.
"""
from __future__ import annotations

import json
import logging
import sys
from pathlib import Path

LEXICON = Path(__file__).resolve().parent.parent / "src" / "TheLongestYear" / "assets" / "lexicon"
ANSWERS = ".answers.json"
INPUTS = ".inputs.json"
PAIR = "+"
BASE = "base"
# Layers that never run without another one: their own answers were written on top of it.
NEEDS = {"DN.SnS": ("Lemurkat.EastScarp",)}
# Dated on purpose: the player can have them, and only the route reader misses how.
KNOWN = {
    "(O)EastScarp_Void_Goat_Cheese_Aged": "a Cask rule with an output method (the layer's notes)",
    "(O)Lumisteria.MtVapius_ArtisanGoods_VendaceCaviar": "a Preserves Jar rule for one fish's roe",
    "(O)Lumisteria.MtVapius_BirchtreeSeeds": "shaken or chopped from the Birchtree",
    "(O)Lumisteria.MtVapius_BlackChanterelleTreeSeed": "tapped from its tree, and from the mod's cauldron",
}

log = logging.getLogger("routeless")


def read(path: Path) -> dict:
    return json.loads(path.read_text(encoding="utf-8-sig"))


def dated_without_route(names: tuple[str, ...], answers: dict[str, dict], vanilla: dict) -> set[str]:
    """Every item some variant of this set of layers gives a week and no route. Composed as LayerSet does:
    routes per item, a difficulty's week table replaced whole, then the layer's removals."""
    found: set[str] = set()
    variants = {*vanilla, *(v for name in names for v in answers[name]["Deltas"])}
    for variant in sorted(variants):
        stem = variant.split(PAIR)[0]
        routes = {**vanilla[BASE]["Obtain"], **vanilla[stem]["Obtain"]}    # the second is stored as a delta on the first
        tables = dict(vanilla[stem]["Availability"])
        for name in names:
            deltas, removals = answers[name]["Deltas"], answers[name].get("Removals") or {}
            key = variant if variant in deltas else stem
            if key not in deltas:
                break    # the mod serves no stored answers here either
            routes.update(deltas[key].get("Obtain") or {})
            tables.update(deltas[key].get("Availability") or {})
            for item in (removals.get(key) or {}).get("Obtain") or []:
                routes.pop(item, None)
        else:
            found |= {item for table in tables.values() for part in ("Derived", "EffortDerived")
                      for item, row in (table.get(part) or {}).items()
                      if (row or {}).get("EarliestWeek") is not None and not routes.get(item)}
    return found - KNOWN.keys()


def ruled_out(names: tuple[str, ...]) -> set[str]:
    """What the layers keep off the year-1 board by hand (NotYearOne): the week table still dates it, no pool offers it."""
    files = [LEXICON / "layers" / f"{name}{INPUTS}" for name in names]
    return {item for path in files if path.exists() for item in read(path).get("NotYearOne") or []}


def layer_names(name: str) -> tuple[str, ...]:
    """The layers a game with this mod or pair composes, in order."""
    mods = [need for mod in name.split(PAIR) for need in (*NEEDS.get(mod, ()), mod)]
    return tuple(dict.fromkeys(mods)) + ((name,) if PAIR in name else ())


def scan(only: str | None = None) -> dict[str, list[str]]:
    """Mod or pair to the items it dates with no route. A pair lists only what neither mod lists alone."""
    vanilla = read(LEXICON / "vanilla.json")["Variants"]
    wanted = {p.name.removesuffix(ANSWERS): p for p in (LEXICON / "layers").glob(f"*{ANSWERS}")}
    answers = {name: read(path) for name, path in wanted.items()
               if only is None or name in {n for part in (only, *only.split(PAIR)) for n in layer_names(part)}}
    result: dict[str, list[str]] = {}
    for name in sorted(answers, key=lambda n: (PAIR in n, n.lower())):
        if only is not None and name != only:
            continue
        items = dated_without_route(layer_names(name), answers, vanilla) - ruled_out(layer_names(name))
        if PAIR in name:
            for mod in name.split(PAIR):
                items -= dated_without_route(layer_names(mod), answers, vanilla)
        if items:
            result[name] = sorted(items)
    return result


def main() -> int:
    logging.basicConfig(level=logging.INFO, format="%(message)s")
    found = scan()
    for name, items in found.items():
        log.info("%s: %d item(s) dated with no route: %s", name, len(items), ", ".join(items))
    if not found:
        log.info("Every dated item has a route.")
    return 1 if found else 0


if __name__ == "__main__":
    sys.exit(main())
