"""Rebuilds the lookup lists for filter authors, docs/items.tsv, docs/mods.tsv and docs/other-mods.tsv, from Data.tsv. Run after make_data.py:

    python tools/make_docs.py
"""
import collections, pathlib

UNSEEN = {"HiddenItem", "Microtransaction", "InstanceLocalItem", "ArchnemesisMod", "HeistObjective"}      # never in a stash
ROOT = pathlib.Path(__file__).resolve().parent.parent
rows = collections.defaultdict(list)
for line in (ROOT / "Data.tsv").read_text(encoding="utf8").splitlines():
    kind, *fields = line.split("\t")
    rows[kind].append(fields)

pools = {number: types.split(",") for number, types in rows["P"]}
on = collections.defaultdict(set)              # mod type -> item classes it can roll on
rows["B"] = [b for b in rows["B"] if b[2] not in UNSEEN and not b[2].endswith("_OLD") and "DNT" not in b[1] and b[1]]
for path, name, cls, cls_name, pool in rows["B"]:
    for mod in pools.get(pool, ()):
        on[mod].add(cls)
rolls = collections.defaultdict(list)          # mod type -> (slot, [(min, max) of each number]) of each tier
for _, mod, slot, *numbers in rows["M"]:
    rolls[mod].append((slot, [tuple(map(float, n.split(":")[2:])) for n in numbers]))


def ranges(mod, text):
    tiers = [r for s, r in rolls[mod] if s != "O"] or [r for _, r in rolls[mod]]      # as GameData.RangesOf
    out = []
    for i in range(min(text.count("#"), max(map(len, tiers), default=0))):
        seen = [t[i] for t in tiers if len(t) > i]
        out.append(f"{min(s[0] for s in seen):.6g} to {max(s[1] for s in seen):.6g}")
    return "; ".join(out)


def write(name, head, lines):
    text = "\n".join("\t".join(l) for l in [head, *lines]) + "\n"
    (ROOT / "docs" / name).write_text(text, encoding="utf8", newline="\n")
    print(name, len(lines), "lines,", len(text) // 1024, "KB")


write("items.tsv", ("id", "name", "class", "class name"), sorted(((p, n, c, cn) for p, n, c, cn, _ in rows["B"]), key=lambda r: (r[2], r[1], r[0])))
SLOT = {"P": "prefix", "S": "suffix", "C": "corrupted", "O": "other"}
mods = [(m, SLOT[s], t, ranges(m, t), ",".join(sorted(on[m]))) for m, s, t in rows["T"]]
write("mods.tsv", ("mod", "slot", "text", "numbers", "rolls on"), sorted((m for m in mods if m[4]), key=lambda r: (r[4], r[1], r[2], r[0])))
write("other-mods.tsv", ("mod", "slot", "text", "numbers"), sorted((m[:4] for m in mods if not m[4]), key=lambda r: (r[2], r[0])))
