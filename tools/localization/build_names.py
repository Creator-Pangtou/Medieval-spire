#!/usr/bin/env python3
"""Build build/loc-<lang>/names.<lang>.json from translated title chunks.

This lets description chunks start before the whole table set is merged.
"""
from __future__ import annotations

import argparse
import glob
import json
import os
import sys
from collections import OrderedDict

TABLES = ["cards", "powers", "relics", "spices", "characters", "card_keywords", "potions"]
TITLE_SUFFIXES = (".title", ".shortTitle", ".titleObject")


def load(path: str, pairs=False):
    with open(path, encoding="utf-8") as fh:
        return json.load(fh, object_pairs_hook=OrderedDict) if pairs else json.load(fh)


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--lang", default="jpn")
    ap.add_argument("--translated", default=None)
    ap.add_argument("--out", default=None)
    args = ap.parse_args()
    lang = args.lang
    translated = args.translated or os.path.join("build", f"loc-{lang}", "translated")
    out = args.out or os.path.join("build", f"loc-{lang}", f"names.{lang}.json")

    mapping: dict[str, str] = {}
    for path in sorted(glob.glob(os.path.join(translated, f"titles.*.{lang}.json"))):
        for source, target in load(path).items():
            if isinstance(target, str) and target.strip():
                mapping.setdefault(source, target)

    names = OrderedDict()
    missing = 0
    for table in TABLES:
        eng = load(os.path.join("StS2Mod", "localization", "eng", table + ".json"), pairs=True)
        for key, source in eng.items():
            if not key.endswith(TITLE_SUFFIXES) or not isinstance(source, str):
                continue
            target = mapping.get(source, "")
            if not target:
                missing += 1
            names[source] = target

    with open(out, "w", encoding="utf-8", newline="\n") as fh:
        json.dump(names, fh, ensure_ascii=False, indent=2)
        fh.write("\n")
    print(f"wrote {out}: {len(names)} names, {missing} missing")
    return 1 if missing else 0


if __name__ == "__main__":
    sys.exit(main())
