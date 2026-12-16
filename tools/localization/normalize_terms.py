#!/usr/bin/env python3
"""Apply mechanical terminology normalization to translated chunks.

Runs between translation and merge.  Only replaces known variants that would
otherwise produce inconsistent Japanese terms; it does not review language.

Usage:
    python tools/localization/normalize_terms.py
"""
from __future__ import annotations

import glob
import json
import os
import sys


REPLACEMENTS = [
    # non-black
    ("[gold]非黒[/gold]（ノン-ブラック）", "[gold]非黒[/gold]"),
    ("[gold]ノン-ブラック[/gold]", "[gold]非黒[/gold]"),
    ("ノン/-ブラック", "非黒"),
    ("ノン-ブラック", "非黒"),
    # non-minion
    ("[gold]ノン-ミニオン[/gold]", "[gold]ミニオン以外[/gold]"),
    ("[gold]ミニオン[/gold]以外", "[gold]ミニオン以外[/gold]"),
    ("ノン-ミニオン", "ミニオン以外"),
    # non-boss
    ("ノン-ボス戦", "ボス以外の戦闘"),
    ("ノン/-ボス", "ボス以外"),
    ("ノン-ボス", "ボス以外"),
    # non-Beat, buff-type
    ("ノン-ビート", "ビート以外"),
    ("バフ/-タイプ", "バフタイプ"),
    # Fatal
    ("[gold]とどめ[/gold]を刺した場合", "[gold]リーサル[/gold]なら"),
    ("[gold]致命[/gold]なら", "[gold]リーサル[/gold]なら"),
    ("[gold]とどめ[/gold]", "[gold]リーサル[/gold]"),
    ("[gold]致命[/gold]", "[gold]リーサル[/gold]"),
]


def main() -> int:
    changed = 0
    for path in sorted(glob.glob(os.path.join("build", "loc-jpn", "translated", "*.jpn.json"))):
        with open(path, encoding="utf-8") as fh:
            data = json.load(fh)
        hits = 0
        for key, value in list(data.items()):
            new = value
            for old, replacement in REPLACEMENTS:
                new = new.replace(old, replacement)
            if new != value:
                data[key] = new
                hits += 1
        if hits:
            with open(path, "w", encoding="utf-8", newline="\n") as fh:
                json.dump(data, fh, ensure_ascii=False, indent=2)
                fh.write("\n")
            print(f"{path}: {hits} value(s)")
            changed += hits
    print(f"normalized {changed} value(s)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
