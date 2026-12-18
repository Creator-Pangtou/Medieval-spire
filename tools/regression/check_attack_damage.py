"""Audit every attack description, including attacks that upgrade only cost or hit count."""
import json
import re
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
# The two option cards receive the parent aura's already calculated PreviewValue.
OPTIONS = {"NOVICE_AURA_ATTACK": "Retribution", "ADVANCED_AURA_ATTACK": "AdvancedAura"}
# No fixed attack value exists before the roll / draw.
LATE = {"NINE_SIDED_DIE": "roll", "DIVINE_FURY": "damage"}
TYPES = re.compile(r"\bbase\([^;{}]*?CardType\.(\w+)")
TOKEN = {"Damage": "{Damage:diff()}", "CalculatedDamage": "{CalculatedDamage:diff()}"}


def code(path):
    return re.sub(r"/\*[\s\S]*?\*/|//[^\n]*", "", path.read_text(encoding="utf-8-sig"))


def audit(root):
    tables = {p.parent.name: json.loads(p.read_bytes())
              for p in (root / "StS2Mod/localization").glob("*/cards.json")}
    if not {"eng", "esp", "fra", "jpn", "kor", "ptb", "zhs", "zht"} <= tables.keys():
        raise ValueError("Missing cards.json language table")
    errors = []
    counts = Counter()
    for path in sorted((root / "StS2ModCode").rglob("*.cs")):
        source = code(path)
        kind = TYPES.search(source)
        if not kind or kind[1] != "Attack":
            continue
        name = re.sub(r"([a-z0-9])([A-Z])", r"\1_\2", path.stem).upper()
        key = "STS2MOD-" + name + ".description"
        if name in LATE:
            counts["resolved on play"] += 1
            if not re.search(r"\bAttack\(\s*" + LATE[name] + r"\s*,", source):
                errors.append(f"{name}: review on-play damage exception")
            for lang, table in tables.items():
                if not table.get(key):
                    errors.append(f"{lang}: missing {key}")
            continue
        if name in OPTIONS:
            counts["aura choices"] += 1
            parent = code(path.with_name(OPTIONS[name] + ".cs"))
            if "attackOption.DynamicVars.Damage.BaseValue = DynamicVars.Damage.PreviewValue" not in parent:
                errors.append(f"{name}: check aura preview transfer")
            expected = "{Damage}"
        else:
            var = "CalculatedDamage" if "CalculatedDamageVar" in source else "Damage"
            counts[var] += 1
            expected = TOKEN[var]
            if not re.search(r"\bnew\s+\w*DamageVar\s*\(", source):
                errors.append(f"{name}: missing damage variable, check attack source")
            if re.search(r"\bAttack\(\s*(?:\d+(?:\.\d+)?m?|DamagePerHit)\s*,", source):
                errors.append(f"{name}: use the damage variable for hit resolution")
        for lang, table in tables.items():
            text = table.get(key, "")
            if text.startswith("#"):
                text = text.replace("!D!", TOKEN["Damage"]).replace("!CD!", TOKEN["CalculatedDamage"])
            if expected not in text:
                errors.append(f"{lang}/{name}: expected {expected}")
            if name == "RHAPSODY" and "{CalculatedHits:diff()}" not in text:
                errors.append(f"{lang}/{name}: missing live hit count")
    if not counts["Damage"] or not counts["CalculatedDamage"]:
        errors.append("No attack cards found for one or both damage variable types")
    print(f"{sum(counts.values())} attacks x {len(tables)} languages: {dict(counts)}")
    return errors


if __name__ == "__main__":
    problems = audit(ROOT)
    for problem in problems:
        print(problem)
    raise SystemExit(bool(problems))
