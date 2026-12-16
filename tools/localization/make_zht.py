#!/usr/bin/env python3
"""Generate Traditional Chinese (zht) tables from the existing zhs tables.

Uses OpenCC s2twp for character/phrase conversion, then applies a small
terminology correction map so status/keyword names match the official
StS2 zh-TW localization.  Key order follows the English source.
"""
from __future__ import annotations

import json
import os
import sys
from collections import OrderedDict

# opencc-python-reimplemented installs to the user site on this machine.
try:
    import opencc  # type: ignore
except ModuleNotFoundError:
    import site

    site.addsitedir(site.getusersitepackages())
    import opencc  # type: ignore

from make_chunks import TABLES

# Applied after OpenCC.  Longest / most specific first.
REPLACEMENTS = [
    ("[gold]污染[/gold]", "[gold]污穢[/gold]"),
    ("[gold]汙染[/gold]", "[gold]污穢[/gold]"),
    ("*污染*", "*污穢*"),
    ("*汙染*", "*污穢*"),
    ("傾心·污染", "傾心·污穢"),
    ("傾心·汙染", "傾心·污穢"),
    ("*煙霧瀰漫*", "*煙霧瀰漫*"),
    ("煙霧瀰漫", "煙霧瀰漫"),
    ("災厄", "惡兆"),
    ("覆甲", "鍍甲"),
    ("硬化外殼", "硬殼"),
    ("難以殺滅", "難以殺死"),
    ("緊纏", "緊勒"),
    ("無實體", "無形"),
    ("瓦解", "崩解"),
    ("*尖叫*", "*尖嘯*"),
    ("技巧", "妙計"),
    ("調香", "調香"),
]


def load(path: str):
    with open(path, encoding="utf-8") as fh:
        return json.load(fh, object_pairs_hook=OrderedDict)


def write(path: str, obj) -> None:
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as fh:
        json.dump(obj, fh, ensure_ascii=False, indent=2)
        fh.write("\n")


def main() -> int:
    src = os.path.join("StS2Mod", "localization", "eng")
    zhs = os.path.join("StS2Mod", "localization", "zhs")
    out = os.path.join("StS2Mod", "localization", "zht")
    cc = opencc.OpenCC("s2twp")

    for table in TABLES:
        eng = load(os.path.join(src, table + ".json"))
        zh = load(os.path.join(zhs, table + ".json"))
        result = OrderedDict()
        for key, eng_value in eng.items():
            value = zh.get(key, eng_value)
            if not isinstance(value, str):
                result[key] = value
                continue
            if key.endswith("-attack"):
                result[key] = value
                continue
            converted = cc.convert(value)
            for old, new in REPLACEMENTS:
                converted = converted.replace(old, new)
            result[key] = converted
        write(os.path.join(out, table + ".json"), result)
    print("zht written to", out)
    return 0


if __name__ == "__main__":
    sys.exit(main())
