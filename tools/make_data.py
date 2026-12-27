"""Rebuilds Data.tsv from RePoE's export of the game's data. Run after a game patch:

    python tools/make_data.py

Lines (tab separated):
    T  type, P|S|C|O (prefix, suffix, corrupted, other), text with # for each rolled number
    M  mod id, type, P|S|C|O, then "stat:scale:min:max" for each # (stat = index in the item's values)
    B  base item id, name, item class id, class name, pool number
    P  pool number, types that can roll there (comma separated)
"""
import collections, json, pathlib, re, subprocess

SOURCE = "https://repoe-fork.github.io/poe2/"
GEAR = {"item", "misc", "area"}
EXTRA = {"desecrated", "conquerors"}
DOMAINS = GEAR | EXTRA | {"tablet", "flask"}
GEN = {"prefix": "P", "suffix": "S", "corrupted": "C"}
SCALES = [1, -1, 1 / 60, -1 / 60, 1 / 100, -1 / 100, 1 / 10, -1 / 10, 1 / 1000, -1 / 1000]
NUMBER = re.compile(r"\((-?[\d.]+)-(-?[\d.]+)\)|(?<![\w.])-?\d+(?:\.\d+)?")


def load(name):
    # curl comes with Windows; Python's own client can fail on a broken certificate in the Windows store.
    return json.loads(subprocess.run(["curl", "-sSf", "--compressed", SOURCE + name + ".min.json"], check=True, capture_output=True).stdout)


def parse(mod):
    """The mod's text with # for the numbers that come from its stats, and where those come from."""
    text = re.sub(r"\[([^\]|]*\|)?([^\]]*)\]", r"\2", mod["text"]).replace("\t", " ")
    stats = list(enumerate(mod["stats"]))
    rolls = []

    def number(match):
        low, high = (float(match[1]), float(match[2])) if match[1] else (float(match[0]),) * 2
        for entry in stats:
            index, stat = entry
            if stat["min"] == 0 == stat["max"]:
                continue
            for scale in SCALES:
                tolerance = 0.011 if abs(scale) < 1 else 0.0001
                if abs(stat["min"] * scale - low) <= tolerance and abs(stat["max"] * scale - high) <= tolerance:
                    stats.remove(entry)
                    rolls.append(f"{index}:{scale:.6g}:{min(low, high):g}:{max(low, high):g}")
                    return "#"
        return match[0]

    return NUMBER.sub(number, text).replace("\r", "").replace("\n", " / "), rolls


def rolls_on(mod, tags):
    return next((w["weight"] > 0 for w in mod["spawn_weights"] if w["tag"] in tags), False)


def main():
    mods, bases, classes = load("mods"), load("base_items"), load("item_classes")
    mods = {k: v for k, v in mods.items() if v["domain"] in DOMAINS and v.get("text")}
    texts, rows, gens = collections.defaultdict(collections.Counter), [], {}
    for key, mod in mods.items():
        gen = GEN.get(mod["generation_type"], "O")
        text, rolls = parse(mod)
        rollable = gen != "O" and any(w["weight"] for w in mod["spawn_weights"])
        # What can roll decides a type's text; a unique's odd variant doesn't.
        texts[mod["type"]][text] += 1000 if rollable else 1
        if gen != "O" or mod["type"] not in gens:
            gens[mod["type"]] = gen if gens.get(mod["type"], "O") in "OC" else gens[mod["type"]]
        rows.append("\t".join(["M", key, mod["type"], gen, *rolls]))

    lines = [f"T\t{t}\t{gens[t]}\t{max(c, key=lambda x: (c[x], '#' in x, x))}" for t, c in sorted(texts.items())]
    lines += sorted(rows)
    pools, base_lines = {}, []
    for path, base in sorted(bases.items()):
        if base["release_state"] not in ("released", "unique_only") or not base["name"]:
            continue
        allowed = {base["domain"]} | (EXTRA if base["domain"] in GEAR else set())
        tags = set(base["tags"])
        pool = ()
        if base["domain"] in DOMAINS:
            pool = tuple(sorted({m["type"] for m in mods.values() if m["domain"] in allowed and m["generation_type"] in GEN and rolls_on(m, tags)}))
        number = pools.setdefault(pool, len(pools))
        kind = base["item_class"]
        base_lines.append(f"B\t{path}\t{base['name']}\t{kind}\t{classes.get(kind, {}).get('name') or kind}\t{number}")

    lines += [f"P\t{n}\t{','.join(p)}" for p, n in pools.items()] + base_lines
    out = pathlib.Path(__file__).parent.parent / "Data.tsv"
    out.write_text("\n".join(lines) + "\n", encoding="utf-8", newline="\n")
    print(f"{len(texts)} types, {len(rows)} mods, {len(pools)} pools, {len(base_lines)} bases, {out.stat().st_size // 1024} KB")


main()
