#!/usr/bin/env python3
"""Split Medieval Spire English localization into deduplicated translation chunks.

The source of truth is StS2Mod/localization/eng/*.json.  Unique English strings
are emitted as JSON object keys, so identical English text always receives the
same Japanese translation when the chunks are merged.

Usage:
    python tools/localization/make_chunks.py
    python tools/localization/make_chunks.py --title-max 220 --value-chars 12000
"""
from __future__ import annotations

import argparse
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

# Keys whose value is a display name rather than a sentence.
TITLE_SUFFIXES = (
    ".title",
    ".shortTitle",
    ".titleObject",
    ".cardsModifierTitle",
    ".tray_title",
    ".collection_title",
    ".mod_title",
)


NON_TRANSLATABLE_KEY_SUFFIXES = (
    "-attack",  # BaseLib dialogue enum: must stay "Both"
)


def is_title_key(key: str) -> bool:
    return key.endswith(TITLE_SUFFIXES)


def is_translatable_key(key: str) -> bool:
    return not key.endswith(NON_TRANSLATABLE_KEY_SUFFIXES)


def load_table(src_dir: str, table: str) -> OrderedDict[str, str]:
    path = os.path.join(src_dir, table + ".json")
    with open(path, encoding="utf-8") as fh:
        data = json.load(fh, object_pairs_hook=OrderedDict)
    return OrderedDict((k, v) for k, v in data.items() if isinstance(v, str))


def title_context(table: str, key: str, table_data: OrderedDict[str, str]) -> str:
    """Best-effort one-line context for an ambiguous title."""
    if key.endswith(".title"):
        base = key[: -len(".title")]
        for suffix in (".description", ".effect", ".smartDescription"):
            if base + suffix in table_data:
                text = table_data[base + suffix]
                return text.replace("\n", " ")[:400]
    if key.endswith(".shortTitle"):
        base = key[: -len(".shortTitle")]
        return table_data.get(base + ".description", "").replace("\n", " ")[:400]
    if key.endswith(".titleObject"):
        base = key[: -len(".titleObject")]
        return table_data.get(base + ".description", "").replace("\n", " ")[:400]
    return ""


def collect(src_dir: str):
    """Return (titles, values) as ordered maps source -> metadata."""
    titles: OrderedDict[str, dict] = OrderedDict()
    values: OrderedDict[str, dict] = OrderedDict()
    for table in TABLES:
        data = load_table(src_dir, table)
        for key, text in data.items():
            if not is_translatable_key(key):
                continue
            # A few settings tooltips use a ".title" key for a full sentence.
            kind = "title" if is_title_key(key) and len(text) <= 60 else "value"
            bucket = titles if kind == "title" else values
            if text not in bucket:
                bucket[text] = {
                    "kind": kind,
                    "tables": [],
                    "keys": [],
                    "context": title_context(table, key, data) if kind == "title" else "",
                }
            meta = bucket[text]
            if table not in meta["tables"]:
                meta["tables"].append(table)
            meta["keys"].append(f"{table}:{key}")
    return titles, values


def split_by_entries(items, max_entries):
    chunks = []
    current = OrderedDict()
    for source, meta in items.items():
        current[source] = meta
        if len(current) >= max_entries:
            chunks.append(current)
            current = OrderedDict()
    if current:
        chunks.append(current)
    return chunks


def split_by_chars(items, max_chars):
    chunks = []
    current = OrderedDict()
    current_chars = 0
    for source, meta in items.items():
        if current and current_chars + len(source) > max_chars:
            chunks.append(current)
            current = OrderedDict()
            current_chars = 0
        current[source] = meta
        current_chars += len(source)
    if current:
        chunks.append(current)
    return chunks


def write_json(path: str, obj) -> None:
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as fh:
        json.dump(obj, fh, ensure_ascii=False, indent=2)
        fh.write("\n")


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--src", default=os.path.join("StS2Mod", "localization", "eng"))
    ap.add_argument("--out", default=os.path.join("build", "loc-jpn", "chunks"))
    ap.add_argument("--title-max", type=int, default=220)
    ap.add_argument("--value-chars", type=int, default=12000)
    args = ap.parse_args()

    titles, values = collect(args.src)
    title_chunks = split_by_entries(titles, args.title_max)
    value_chunks = split_by_chars(values, args.value_chars)

    manifest = {"titles": [], "values": []}

    def emit(prefix: str, chunks, group: str):
        for idx, chunk in enumerate(chunks, 1):
            name = f"{prefix}.{idx:02d}"
            write_json(
                os.path.join(args.out, name + ".eng.json"),
                OrderedDict((source, "") for source in chunk),
            )
            context = OrderedDict(
                (source, meta["context"]) for source, meta in chunk.items() if meta.get("context")
            )
            if context:
                write_json(os.path.join(args.out, name + ".context.json"), context)
            keys_map = OrderedDict(
                (source, meta["keys"][:4]) for source, meta in chunk.items()
            )
            write_json(os.path.join(args.out, name + ".keys.json"), keys_map)
            manifest[group].append(
                {
                    "name": name,
                    "entries": len(chunk),
                    "chars": sum(len(s) for s in chunk),
                    "tables": sorted({t for meta in chunk.values() for t in meta["tables"]}),
                    "sample_keys": [k for meta in list(chunk.values())[:3] for k in meta["keys"][:1]],
                }
            )

    emit("titles", title_chunks, "titles")
    emit("values", value_chunks, "values")

    write_json(os.path.join(args.out, "manifest.json"), manifest)
    print(
        f"titles: {len(titles)} unique -> {len(title_chunks)} chunks; "
        f"values: {len(values)} unique -> {len(value_chunks)} chunks"
    )
    return 0


if __name__ == "__main__":
    sys.exit(main())
