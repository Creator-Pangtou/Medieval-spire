#!/usr/bin/env python3
"""Merge translated chunks into StS2Mod/localization/<lang>/*.json.

Chunks are JSON objects whose keys are the original English strings and whose
values are translations.  After merging, table order and key order exactly
follow the English source tables.

Usage:
    python tools/localization/merge_chunks.py                  # jpn
    python tools/localization/merge_chunks.py --lang kor
    python tools/localization/merge_chunks.py --lang esp --check
"""
from __future__ import annotations

import argparse
import glob
import json
import os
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

MALE_JPN = {
    "pronounObject": "彼",
    "possessiveAdjective": "彼の",
    "pronounPossessive": "彼のもの",
    "pronounSubject": "彼",
}
FEMALE_JPN = {
    "pronounObject": "彼女",
    "possessiveAdjective": "彼女の",
    "pronounPossessive": "彼女のもの",
    "pronounSubject": "彼女",
}
MALE_KOR = {
    "pronounObject": "그를",
    "possessiveAdjective": "그의",
    "pronounPossessive": "그의 것",
    "pronounSubject": "그",
}
FEMALE_KOR = {
    "pronounObject": "그녀를",
    "possessiveAdjective": "그녀의",
    "pronounPossessive": "그녀의 것",
    "pronounSubject": "그녀",
}
MALE_ESP = {
    "pronounObject": "él",
    "possessiveAdjective": "su",
    "pronounPossessive": "su",
    "pronounSubject": "él",
}
FEMALE_ESP = {
    "pronounObject": "ella",
    "possessiveAdjective": "su",
    "pronounPossessive": "su",
    "pronounSubject": "ella",
}
MALE_PTB = {
    "pronounObject": "ele",
    "possessiveAdjective": "dele",
    "pronounPossessive": "seu",
    "pronounSubject": "ele",
}
FEMALE_PTB = {
    "pronounObject": "ela",
    "possessiveAdjective": "dela",
    "pronounPossessive": "sua",
    "pronounSubject": "ela",
}
MALE_FRA = {
    "pronounObject": "lui",
    "possessiveAdjective": "son/sa/ses",
    "pronounPossessive": "le sien/la sienne/les siens/les siennes",
    "pronounSubject": "il",
}
FEMALE_FRA = {
    "pronounObject": "elle",
    "possessiveAdjective": "son/sa/ses",
    "pronounPossessive": "le sien/la sienne/les siens/les siennes",
    "pronounSubject": "elle",
}

CHARACTERS_MALE = ["STS2MOD-PLAGUE_DOCTOR", "STS2MOD-BARD", "STS2MOD-THIEF", "STS2MOD-PALADIN"]
CHARACTERS_FEMALE = ["STS2MOD-SCHOLAR"]

LANG_CONFIG = {
    "jpn": {
        "male": MALE_JPN,
        "female": FEMALE_JPN,
        "overrides": {
            "cards:STS2MOD-SCHOLAR_REFINEMENT.title": "精進",
            "powers:STS2MOD-SCHOLAR_REFINEMENT_POWER.title": "精進",
            "characters:STS2MOD-PLAGUE_DOCTOR.cardsModifierTitle": "__ 疫病カード",
        },
    },
    "kor": {
        "male": MALE_KOR,
        "female": FEMALE_KOR,
        "overrides": {
            "cards:STS2MOD-SCHOLAR_REFINEMENT.title": "정진",
            "powers:STS2MOD-SCHOLAR_REFINEMENT_POWER.title": "정진",
        },
    },
    "esp": {
        "male": MALE_ESP,
        "female": FEMALE_ESP,
        "overrides": {
            "cards:STS2MOD-SCHOLAR_REFINEMENT.title": "Perfeccionamiento",
            "powers:STS2MOD-SCHOLAR_REFINEMENT_POWER.title": "Perfeccionamiento",
        },
    },
    "ptb": {
        "male": MALE_PTB,
        "female": FEMALE_PTB,
        "overrides": {
            "cards:STS2MOD-SCHOLAR_REFINEMENT.title": "Aperfeiçoamento",
            "powers:STS2MOD-SCHOLAR_REFINEMENT_POWER.title": "Aperfeiçoamento",
        },
    },
    "fra": {
        "male": MALE_FRA,
        "female": FEMALE_FRA,
        "overrides": {
            "cards:STS2MOD-SCHOLAR_REFINEMENT.title": "Perfectionnement",
            "powers:STS2MOD-SCHOLAR_REFINEMENT_POWER.title": "Perfectionnement",
        },
    },
}


def pronoun_override(key: str, config) -> str | None:
    for prefix in CHARACTERS_MALE:
        if key.startswith(prefix + "."):
            return config["male"].get(key[len(prefix) + 1 :])
    for prefix in CHARACTERS_FEMALE:
        if key.startswith(prefix + "."):
            return config["female"].get(key[len(prefix) + 1 :])
    return None


def load_json(path: str):
    with open(path, encoding="utf-8") as fh:
        return json.load(fh, object_pairs_hook=OrderedDict)


def load_translations(translated_dir: str, lang: str):
    mapping: dict[str, str] = {}
    origin: dict[str, str] = {}
    conflicts = []
    for path in sorted(glob.glob(os.path.join(translated_dir, f"*.{lang}.json"))):
        data = load_json(path)
        for source, target in data.items():
            if not isinstance(target, str) or not target.strip():
                continue
            if source in mapping and mapping[source] != target:
                conflicts.append((source, origin[source], os.path.basename(path)))
            if source not in mapping:
                mapping[source] = target
                origin[source] = os.path.basename(path)
    return mapping, conflicts


def write_json(path: str, obj) -> None:
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as fh:
        json.dump(obj, fh, ensure_ascii=False, indent=2)
        fh.write("\n")


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--lang", default="jpn")
    ap.add_argument("--src", default=os.path.join("StS2Mod", "localization", "eng"))
    ap.add_argument("--translated", default=None)
    ap.add_argument("--out", default=None)
    ap.add_argument("--check", action="store_true", help="report missing entries only")
    args = ap.parse_args()

    lang = args.lang
    if lang not in LANG_CONFIG:
        print(f"unsupported lang: {lang}")
        return 2
    config = LANG_CONFIG[lang]
    translated = args.translated or os.path.join("build", f"loc-{lang}", "translated")
    out_dir = args.out or os.path.join("StS2Mod", "localization", lang)

    mapping, conflicts = load_translations(translated, lang)
    if conflicts:
        print(f"CONFLICT: {len(conflicts)} identical English strings translated differently:")
        for source, first, second in conflicts[:20]:
            print(f"  {source!r} first in {first}, differs in {second}")
        return 2

    missing = []
    per_table = {}
    for table in TABLES:
        eng = load_json(os.path.join(args.src, table + ".json"))
        loc = OrderedDict()
        for key, source in eng.items():
            if not isinstance(source, str):
                loc[key] = source
                continue
            if key.endswith("-attack"):  # dialogue enum; keep verbatim
                loc[key] = source
                continue
            override = config["overrides"].get(f"{table}:{key}") or pronoun_override(key, config)
            if override is not None:
                loc[key] = override
                continue
            target = mapping.get(source, "")
            if not target:
                missing.append(f"{table}:{key}")
            loc[key] = target
        per_table[table] = loc

    if missing:
        print(f"MISSING: {len(missing)} keys have no translation")
        for item in missing[:40]:
            print("  " + item)
        if len(missing) > 40:
            print(f"  ... and {len(missing) - 40} more")
        if args.check:
            return 1
        print("Nothing written. Fill the missing values and re-run.")
        return 1

    if args.check:
        print(f"OK: all {sum(len(v) for v in per_table.values())} keys covered")
        return 0

    for table, loc in per_table.items():
        write_json(os.path.join(out_dir, table + ".json"), loc)

    names = OrderedDict()
    for table in TABLES:
        eng = load_json(os.path.join(args.src, table + ".json"))
        for key, source in eng.items():
            if key.endswith((".title", ".shortTitle", ".titleObject")) and isinstance(source, str):
                names[source] = mapping.get(source, "")
    write_json(os.path.join("build", f"loc-{lang}", f"names.{lang}.json"), names)

    print(f"Wrote {len(per_table)} tables to {out_dir} ({sum(len(v) for v in per_table.values())} keys)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
