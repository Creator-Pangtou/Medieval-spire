#!/usr/bin/env python3
"""Validate one translated chunk before merging.

Usage:
    python tools/localization/check_chunk.py --src build/loc-jpn/chunks/values.01.eng.json \
        --dst build/loc-jpn/translated/values.01.jpn.json
"""
from __future__ import annotations

import argparse
import json
import os
import sys

from validate_loc import compare, load


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--src", required=True)
    ap.add_argument("--dst", required=True)
    args = ap.parse_args()

    if not os.path.exists(args.dst):
        print(f"missing output: {args.dst}")
        return 1
    src, dst = load(args.src), load(args.dst)
    missing = [k for k in src if k not in dst]
    extra = [k for k in dst if k not in src]
    if missing:
        print(f"missing keys: {len(missing)}")
        for k in missing[:10]:
            print("  " + repr(k))
    if extra:
        print(f"extra keys: {len(extra)}")
        for k in extra[:10]:
            print("  " + repr(k))

    bad = 0
    unchanged = 0
    for key, eng_value in src.items():
        if key not in dst:
            continue
        jpn_value = dst[key]
        if not isinstance(jpn_value, str) or not jpn_value.strip():
            print(f"empty: {key!r}")
            bad += 1
            continue
        # Chunks store the English source in the key and "" in the value.
        source_text = eng_value if eng_value else key
        problems = compare(key, source_text, jpn_value)
        if problems:
            bad += 1
            if bad <= 25:
                print(f"BAD: {key!r}")
                for problem in problems:
                    print("     " + problem)
        if jpn_value == eng_value and any(ch.isalpha() for ch in eng_value):
            unchanged += 1
            if unchanged <= 25:
                print(f"UNCHANGED (check): {key!r}")

    print(f"\n{len(src)} source -> {len(dst)} translated; {len(missing)} missing, "
          f"{len(extra)} extra, {bad} structural problem(s), {unchanged} unchanged.")
    return 1 if (missing or extra or bad) else 0


if __name__ == "__main__":
    sys.exit(main())
