#!/usr/bin/env python3
"""Cross-check two local recipe snapshots, then generate ball and passive TSVs."""

import argparse
import itertools
import json
import re
from collections import Counter
from pathlib import Path


# These 16 base passives never appear in a recipe. The evolution chart omits
# them, so their localized names come from https://dood.gg/zh/ball-x-pit/passives/.
NO_RECIPE = {
    "Archer's Effigy": "弓手雕塑",
    "Artificial Heart": "人造之心",
    "Bandage Roll": "绷带卷",
    "Cursed Elixir": "诅咒魔药",
    "Eye of the Beholder": "监视之眼",
    "Frozen Spike": "寒冰尖刺",
    "Gemspring": "宝石泉",
    "Ghostly Shield": "幽灵护盾",
    "Golden Bull": "黄金公牛",
    "Healer's Effigy": "治疗师雕塑",
    "Kiss of Death": "死亡之吻",
    "Lucky Coin": "幸运硬币",
    "Protective Charm": "护身符",
    "Stone Effigy": "岩石雕塑",
    "Traitor's Cowl": "叛徒兜帽",
    "Voodoo Doll": "巫毒人偶",
}


def check(condition, message):
    if not condition:
        raise ValueError(message)


def read_dood(path):
    html = path.read_text(encoding="utf-8")
    match = re.search(r'<script\b[^>]*\bid="bxpevo-data"[^>]*>(.*?)</script>', html, re.S)
    check(match, "Missing bxpevo-data in dood HTML")
    data = json.loads(match[1])
    balls = {name: item["n"] for name, item in data["balls"].items()
             if item["k"] in ("base", "evo", "s2")}
    base = set(data["base"])
    check(base == {k for k, v in data["balls"].items() if v["k"] == "base"},
          "Inconsistent dood base ball list")
    rows = [(recipe["r"], *parts) for recipe in data["recipes"]
            for parts in itertools.product(*recipe["m"])]
    passives = {name: item["n"] for name, item in data["balls"].items()
                if item["k"] in ("passive", "pevo")}
    passive_rows = [(recipe["r"], *recipe["m"]) for recipe in data["passives"]]
    check(set(passives) == {key for row in passive_rows for key in row},
          "Inconsistent dood passive list")
    passives.update(NO_RECIPE)
    return balls, base, rows, passives, passive_rows


def markdown_slot(slot):
    # Parentheses within Laser (Horizontal) and Laser (Vertical) belong to the name.
    aliases = {"Laser H": "Laser (Horizontal)", "Laser V": "Laser (Vertical)"}
    if slot.startswith("(") and slot.endswith(")"):
        slot = slot[1:-1]
    return [aliases.get(part, part) for part in slot.split(" or ")]


def read_mechanics(path):
    base, rows = set(), []
    passive_base, passive_rows, dlc = set(), [], set()
    section = ""
    for line in path.read_text(encoding="utf-8").splitlines():
        if line.startswith("#"):
            section = line
        elif line.startswith("| ") and not line.startswith(("| Ball |", "| Passive |")):
            fields = [col.strip() for col in line.strip("|").split("|")]
            if section.startswith("### 1.1 Base Balls"):
                base.add(fields[0])
            elif section.startswith("### 1.2 Evolved Balls"):
                slots = fields[2].replace("**", "").split(" + ")
                rows.extend((fields[0], *parts) for parts in
                            itertools.product(*(markdown_slot(s) for s in slots)))
            elif section.startswith(("### 2.1 Base Passives", "### 2.2 Evolved Passives")):
                name = fields[0]
                check(fields[-1] in ("base-game", "dlc-risen-ballbylon"),
                      f"Unexpected passive edition for {name}")
                if fields[-1] == "dlc-risen-ballbylon":
                    dlc.add(name)
                if section.startswith("### 2.1"):
                    passive_base.add(name)
                else:
                    # The Markdown gives the "Hilted Dagger" suffix only once.
                    recipe = fields[1].replace(" (**4-way**)", "")
                    parts = recipe.split(" + ")
                    if name == "Deadeye's Cross":
                        parts = [p if p.endswith(" Hilted Dagger") else p + " Hilted Dagger"
                                 for p in parts]
                    passive_rows.append((name, *parts))
    return base, rows, passive_base, passive_rows, dlc


def canonical(rows):
    # Ingredient order does not matter. Keep duplicates visible to the comparison.
    return Counter((result, *sorted(parts)) for result, *parts in rows)


def compare(label, dood, mechanics):
    check(dood == mechanics,
          f"{label} differ\nonly dood: {dood - mechanics}\nonly mechanics: {mechanics - dood}")


def validate(names, rows):
    check(all(name and name == name.strip() and not re.search(r"[\t\r\n]", name)
              for pair in names.items() for name in pair), "Invalid name")
    check(all(name in names for row in rows for name in row), "Unknown ingredient")
    check(len({tuple(sorted(row[1:])) for row in rows}) == len(rows),
          "Duplicate or conflicting ingredients")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("dood_html", type=Path)
    parser.add_argument("mechanics_md", type=Path)
    args = parser.parse_args()
    names, base, rows, passives, passive_rows = read_dood(args.dood_html)
    other_base, other_rows, passive_base, other_passive_rows, dlc = read_mechanics(args.mechanics_md)
    compare("Base balls", base, other_base)
    compare("Recipes", canonical(rows), canonical(other_rows))

    results = {row[0] for row in rows}
    check(len(base) == 25 and len(results) == 89 and len(names) == 114
          and set(names) == base | results, "Expected 25 base balls and 89 evolved balls")
    validate(names, rows)
    check(Counter(len(row) - 1 for row in rows) == {2: 116, 3: 1, 4: 1},
          "Expected 116 pairs, one triple, one quadruple")
    check({len(row) - 1: row[0] for row in rows if len(row) > 3}
          == {3: "Nosferatu", 4: "Elemental"}, "Unexpected multi-ball recipe")

    passive_results = {row[0] for row in passive_rows}
    compare("Base passives", set(passives) - passive_results, passive_base)
    compare("Passive recipes", canonical(passive_rows), canonical(other_passive_rows))
    validate(passives, passive_rows)
    check(len(passive_base) == 77 and len(passive_results) == 39 and len(passives) == 116,
          "Expected 77 base passives and 39 evolved passives")
    check(Counter(len(row) - 1 for row in passive_rows) == {2: 38, 4: 1}
          and [r[0] for r in passive_rows if len(r) == 5] == ["Deadeye's Cross"],
          "Expected 38 passive pairs and one quartet")
    check(len(dlc & passive_base) == 23 and len(dlc & passive_results) == 22
          and all((r in dlc) == bool(dlc.intersection(parts)) for r, *parts in passive_rows),
          "Unexpected DLC passive classification")

    dest = Path(__file__).resolve().parents[1] / "src"
    for filename, records in [("balls.tsv", names.items()), ("recipes.tsv", rows),
                              ("passives.tsv", passives.items()),
                              ("passive-recipes.tsv", passive_rows),
                              ("passive-dlc.tsv", [(k,) for k in dlc])]:
        path = dest / filename
        contents = "".join("\t".join(record) + "\n" for record in sorted(records)).encode("utf-8")
        if not path.exists() or path.read_bytes() != contents:
            path.write_bytes(contents)
    print("Sources match. 114 balls (25 base + 89 evolved), "
          "118 recipes (116 pairs, 1 triple, 1 quadruple).")
    print("116 passives (77 base + 39 evolved), 39 recipes (38 pairs, 1 quartet), "
          "45 DLC passives (23 base + 22 evolved).")


if __name__ == "__main__":
    main()
