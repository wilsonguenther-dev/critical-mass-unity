#!/usr/bin/env python3
"""walls_report.py DIR [DIR...] : the lines of walls.sh as one table, a column per class, seat and arm. Standard library only."""
import glob, math, sys

NAMES = ("seed cls enemies seat arm winner a c mine falls kos_won kos_lost built_me raised_me built_friends raised_friends built_enemy raised_enemy "
         "blown aged held_low meet_low worst_low held_tall meet_tall worst_tall own_low own_tall me_low me_tall over_low over_t_low away_low over_tall over_t_tall away_tall long_low long_tall stuck_me stuck stuck_wall fools shut").split()
TEXT = {"cls", "enemies", "seat", "arm", "winner"}


def read(dirs):
    rows = {}
    for d in dirs:
        for f in sorted(glob.glob(d + "/part-*.tsv")):
            for line in open(f, encoding="utf-8"):
                v = line.rstrip("\n").split("\t")
                if line.endswith("\n") and len(v) == len(NAMES):
                    r = {k: x if k in TEXT else float(x) for k, x in zip(NAMES, v)}
                    rows[(r["cls"], r["seat"], r["arm"], r["seed"])] = r
    return list(rows.values())


def won(r):
    return 1.0 if r["winner"] == "Azure" else 0.0 if r["winner"] == "Crimson" else 0.5


def main(dirs):
    groups = {}
    for r in read(dirs):
        groups.setdefault((r["cls"], r["seat"], r["arm"]), []).append(r)
    keys = list(groups)
    lines = [("matches", lambda g: f"{len(g)}"),
             ("player's side wins %", lambda g: f"{100 * sum(map(won, g)) / len(g):.1f} +-{196 * math.sqrt(max(1e-9, sum(map(won, g)) / len(g) * (1 - sum(map(won, g)) / len(g))) / len(g)):.0f}")]
    for name, k in (("points, his side", "a"), ("points, the other side", "c"), ("his knock-outs", "mine"), ("his falls", "falls"),
                    ("walls by him", "built_me"), ("raised by him", "raised_me"), ("walls by his friends", "built_friends"), ("raised by them", "raised_friends"),
                    ("walls by the enemy", "built_enemy"), ("raised by the enemy", "raised_enemy"), ("squares broken by blows", "blown"), ("squares gone by time", "aged"),
                    ("seconds at their own side's short wall", "own_low"), ("... tall wall", "own_tall"), ("seconds he is at his own short wall", "me_low"), ("... tall wall", "me_tall"), ("stuck over 3 s", "stuck"), ("... within 2 of a wall", "stuck_wall"), ("... and that is him", "stuck_me"),
                    ("3 s at a wall without a blow", "fools"), ("shut in (looked every 5 s)", "shut")):
        lines.append((name + " a match", lambda g, k=k: f"{sum(r[k] for r in g) / len(g):.2f}"))
    for name, s in (("short", "low"), ("tall", "tall")):
        lines.append((f"meetings with the other side's {name} wall a match", lambda g, s=s: f"{sum(r['meet_' + s] for r in g) / len(g):.2f}"))
        lines.append((f"seconds held by one, {name}", lambda g, s=s: f"{sum(r['held_' + s] for r in g) / max(1, sum(r['meet_' + s] for r in g)):.2f}"))
        lines.append((f"enemies who come to a {name} wall a match", lambda g, s=s: f"{sum(r['over_' + s] + r['away_' + s] for r in g) / len(g):.2f}"))
        lines.append((f"... and get past it, %", lambda g, s=s: f"{100 * sum(r['over_' + s] for r in g) / max(1, sum(r['over_' + s] + r['away_' + s] for r in g)):.0f}"))
        lines.append((f"... after seconds", lambda g, s=s: f"{sum(r['over_t_' + s] for r in g) / max(1, sum(r['over_' + s] for r in g)):.2f}"))
        lines.append((f"... and are still there after 3 s, %", lambda g, s=s: f"{100 * sum(r['long_' + s] for r in g) / max(1, sum(r['over_' + s] + r['away_' + s] for r in g)):.0f}"))
        lines.append((f"longest, {name}", lambda g, s=s: f"{max(r['worst_' + s] for r in g):.1f}"))
    print("| | " + " | ".join(" ".join(k) for k in keys) + " |")
    print("|---" * (len(keys) + 1) + "|")
    for name, f in lines:
        print(f"| {name} | " + " | ".join(f(groups[k]) for k in keys) + " |")
    # the same seeds, arm against the first arm
    for (cls, seat) in dict.fromkeys((k[0], k[1]) for k in keys):
        arms = [k[2] for k in keys if k[:2] == (cls, seat)]
        base = {r["seed"]: r for r in groups[(cls, seat, arms[0])]}
        for arm in arms[1:]:
            d = [won(r) - won(base[r["seed"]]) for r in groups[(cls, seat, arm)] if r["seed"] in base]
            m = sum(d) / len(d)
            e = 1.96 * math.sqrt(sum((x - m) ** 2 for x in d) / max(1, len(d) - 1) / len(d))
            print(f"{cls} {seat}: {arm} less {arms[0]}, same seeds: {100 * m:+.1f} +- {100 * e:.1f} points of win share, {len(d)} pairs")


main(sys.argv[1:])
