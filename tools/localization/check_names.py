#!/usr/bin/env python3
"""Advisory check: names referenced in descriptions must match the title map.

For every non-title value, find capitalized card/power/relic/potion/herb/keyword
names in the English text and report cases where the Japanese text does not
contain the corresponding Japanese title.

Usage:
    python tools/localization/check_names.py --lang jpn
"""
from __future__ import annotations

import argparse
import json
import os
import re
import sys
from collections import OrderedDict

TABLES = [
    "cards",
    "powers",
    "relics",
    "spices",
    "characters",
    "card_keywords",
    "potions",
    "ancients",
    "rest_site_ui",
    "events",
    "settings_ui",
    "card_modifiers",
    "vow_ui",
    "aura_ui",
    "main_menu_ui",
]
NAME_TABLES = ["cards", "powers", "relics", "spices", "characters", "card_keywords", "potions"]

# Words that are ordinary English vocabulary as well as display names.
GENERIC = {
    "Gold", "Black", "Red", "Blue", "Green", "Purple", "Cyan", "Beige",
    "Empty", "Done", "Pray", "Continue", "Respond", "Any", "Block", "Energy",
    "Strength", "Dexterity", "Weak", "Vulnerable", "Frail", "Poison", "Doom",
    "Regen", "Plating", "Artifact", "Thorns", "Vigor", "Ritual", "Buffer",
    "Intangible", "Smoggy", "Shriek", "Flutter", "Tainted", "Shift", "Spread",
    "Stall", "Sprint", "Practice", "Preparation", "Purify", "Refine", "Endure",
    "Borrow", "Reuse", "Seek", "Ponder", "Waver", "Impact", "Progress",
    "Concentration", "Discipline", "Ambition", "Judgment", "Blessing", "Prayer",
    "Toll", "Hymn", "March", "Slide", "Climax", "Temper", "Faith", "Oracle",
    "Composition", "Ensemble", "Surge", "Recall", "Preparation", "Recovery",
}


def load(path: str):
    with open(path, encoding="utf-8") as fh:
        return json.load(fh, object_pairs_hook=OrderedDict)


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--src", default=os.path.join("StS2Mod", "localization", "eng"))
    ap.add_argument("--dst", default=os.path.join("StS2Mod", "localization"))
    ap.add_argument("--lang", default="jpn")
    args = ap.parse_args()

    names: dict[str, str] = {}
    for table in NAME_TABLES:
        eng = load(os.path.join(args.src, table + ".json"))
        jpn = load(os.path.join(args.dst, args.lang, table + ".json"))
        for key, value in eng.items():
            if not key.endswith((".title", ".shortTitle", ".titleObject")) or not isinstance(value, str):
                continue
            if value in GENERIC or len(value) < 4:
                continue
            target = jpn.get(key, "")
            if isinstance(target, str) and target:
                names[value] = target

    findings = 0
    for table in TABLES:
        eng = load(os.path.join(args.src, table + ".json"))
        jpn = load(os.path.join(args.dst, args.lang, table + ".json"))
        for key, source in eng.items():
            if key.endswith((".title", ".shortTitle", ".titleObject")):
                continue
            if not isinstance(source, str):
                continue
            target = jpn.get(key, "")
            for name, jname in names.items():
                if not re.search(r"(?<![A-Za-z])" + re.escape(name) + r"(?![A-Za-z])", source):
                    continue
                if jname.lower() not in target.lower():
                    findings += 1
                    print(f"{table}:{key}: references {name!r} but lacks {jname!r}")

    print(f"\n{findings} unresolved name reference(s).")
    return 0


if __name__ == "__main__":
    sys.exit(main())
