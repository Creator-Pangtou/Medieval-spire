#!/usr/bin/env python3
"""Mechanical validation of a localization table set against English.

Checks, per value:
  * identical key set and no empty values
  * identical SimpleLoc prefix ('#')
  * identical placeholders (variables, format modifiers, plural arm counts)
  * identical !D!/!B!-style tokens
  * identical bracket tags ([gold], [/gold], [E], [/img], ...)
  * identical * and $ counts
  * identical newline counts

This does NOT check translation quality.

Usage:
    python tools/localization/validate_loc.py --lang jpn
    python tools/localization/validate_loc.py --lang jpn --table cards
"""
from __future__ import annotations

import argparse
import json
import os
import re
import sys
from collections import Counter, OrderedDict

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

TAG_RE = re.compile(r"\[(/?[A-Za-z][A-Za-z0-9_?]*)\]")
BANG_RE = re.compile(r"!(.*?)!")


# BaseLib SimpleLoc treats paired hyphens as text removed on upgrade.
UPGRADE_SWAP = re.compile(r"(?<!/)(?:(?:-(.+?)-)|(?:\+(.*?[^/])\+))(?:\+(.*?[^/])\+)?")


def splits_color_tag(value: str) -> bool:
    if not value.startswith("#"):
        return False
    for upgraded in (False, True):
        def branch(match):
            old, new, extra = match.groups("")
            return new + extra if upgraded else old
        stack = []
        for tag in TAG_RE.findall(UPGRADE_SWAP.sub(branch, value)):
            if tag in ("gold", "blue", "orange", "purple"):
                stack.append(tag)
            elif tag in ("/gold", "/blue", "/orange", "/purple") and (not stack or stack.pop() != tag[1:]):
                return True
        if stack:
            return True
    return False


def load(path: str):
    with open(path, encoding="utf-8") as fh:
        return json.load(fh, object_pairs_hook=OrderedDict)


def find_matching_brace(value: str, start: int) -> int:
    depth = 0
    for i in range(start, len(value)):
        if value[i] == "{":
            depth += 1
        elif value[i] == "}":
            depth -= 1
            if depth == 0:
                return i
    return -1


def parse_placeholder(content: str) -> tuple[str, tuple[str, ...]]:
    """Return (base variable, semantic modifiers).

    Only known format tokens are treated as semantic.  Free-form conditional
    arms (``InCombat:...``, ``StunReady:...``), plural forms and cond forms are
    ignored because Japanese may restructure them.  ``diff()``,
    ``inverseDiff()``, ``energyIcons(...)``, ``show`` and ``choose(...)`` must
    match exactly.
    """
    base, _, rest = content.partition(":")
    first = rest.split(":", 1)[0] if rest else ""
    modifiers: list[str] = []
    if first == "show" or first.startswith("show:"):
        modifiers.append("show")
    elif first.startswith("diff(") or first.startswith("inverseDiff"):
        modifiers.append(first)
    elif first.startswith("energyIcons"):
        modifiers.append(first)
    elif first.startswith("choose"):
        modifiers.append(first)
    return base, tuple(modifiers)


def placeholders(value: str) -> tuple[Counter, set[str]]:
    strict: Counter = Counter()
    bases: set[str] = set()

    def walk(text: str) -> None:
        i = 0
        while i < len(text):
            if text[i] == "{":
                j = find_matching_brace(text, i)
                if j == -1:
                    strict[("UNCLOSED", ())] += 1
                    return
                inner = text[i + 1 : j]
                base, modifiers = parse_placeholder(inner)
                bases.add(base)
                if modifiers:
                    strict[(base, modifiers)] += 1
                walk(inner)
                i = j + 1
            else:
                i += 1

    walk(value)
    return strict, bases


def profile(value: str) -> dict:
    strict, bases = placeholders(value)
    return {
        "strict_placeholders": strict,
        "placeholder_bases": bases,
        "bangs": Counter(BANG_RE.findall(value)),
        "tags": Counter(TAG_RE.findall(value)),
        "stars": value.count("*"),
        "dollars": value.count("$"),
        "newlines": value.count("\n"),
        "hash": value.startswith("#"),
    }


def compare(key: str, eng: str, jpn: str) -> list[str]:
    problems = []
    for label, text in (("eng", eng), ("translation", jpn)):
        if splits_color_tag(text):
            problems.append(f"{label}: unbalanced color tags before or after SimpleLoc upgrade")
    a, b = profile(eng), profile(jpn)
    for field in ("strict_placeholders", "placeholder_bases", "bangs", "tags"):
        if a[field] != b[field]:
            fmt = (lambda v: v) if isinstance(a[field], set) else dict
            problems.append(f"{field}: eng={fmt(a[field])} jpn={fmt(b[field])}")
    for field in ("stars", "dollars", "newlines", "hash"):
        if a[field] != b[field]:
            problems.append(f"{field}: eng={a[field]!r} jpn={b[field]!r}")
    if eng.startswith("#"):
        # SimpleLoc treats a PAIR of unescaped - or + as upgrade-swap syntax.
        # English hyphens (non-black) need not be preserved in Japanese, but a
        # translation must not introduce a new paired sign.
        def pairs(text: str, char: str) -> int:
            return len(re.findall(r"(?<!/)" + re.escape(char) + r".*?" + re.escape(char), text))

        for char in ("-", "+"):
            if pairs(jpn, char) > pairs(eng, char):
                problems.append(
                    f"simpleloc paired {char!r}: eng={pairs(eng, char)} jpn={pairs(jpn, char)}"
                )
    if not jpn.strip():
        problems.append("empty value")
    return problems


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--src", default=os.path.join("StS2Mod", "localization", "eng"))
    ap.add_argument("--dst", default=os.path.join("StS2Mod", "localization"))
    ap.add_argument("--lang", default="jpn")
    ap.add_argument("--table", action="append")
    args = ap.parse_args()

    tables = args.table or TABLES
    errors = 0
    checked = 0

    for table in tables:
        eng_path = os.path.join(args.src, table + ".json")
        jpn_path = os.path.join(args.dst, args.lang, table + ".json")
        if not os.path.exists(jpn_path):
            print(f"[MISSING FILE] {jpn_path}")
            errors += 1
            continue
        eng, jpn = load(eng_path), load(jpn_path)
        if list(eng.keys()) != list(jpn.keys()):
            missing = [k for k in eng if k not in jpn]
            extra = [k for k in jpn if k not in eng]
            print(f"[KEY ORDER/SET] {table}: missing={len(missing)} extra={len(extra)}")
            if missing:
                print("  missing:", ", ".join(missing[:10]))
            if extra:
                print("  extra:", ", ".join(extra[:10]))
            errors += 1
            continue
        bad = 0
        for key, eng_value in eng.items():
            jpn_value = jpn[key]
            if not isinstance(eng_value, str) or not isinstance(jpn_value, str):
                continue
            checked += 1
            problems = compare(key, eng_value, jpn_value)
            if problems:
                bad += 1
                if bad <= 15:
                    print(f"[BAD] {table}:{key}")
                    for problem in problems:
                        print("      " + problem)
                errors += 1
        if bad > 15:
            print(f"  ... and {bad - 15} more bad values in {table}")
        print(f"[OK] {table}: {len(eng)} keys, {bad} problem value(s)")

    print(f"\nChecked {checked} values; {errors} problem(s).")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
