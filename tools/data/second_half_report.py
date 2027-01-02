#!/usr/bin/env python3
"""second_half_report.py DIR [DIR...] [--by seat|enemies] : the lines of second-half.sh as tables.

Worth = the same match with the kaiju for that side, less the same match with no kaiju at all, seen from that side.
Standard library only."""
import glob, math, sys

NAMES = ("seed cls enemies seat arm chosen fed_a fed_c hatch_a hatch_c a c winner time turns up kos first_ko hits_on state "
         "kos_a by_a down_a hill_a kite_a kos_c by_c down_c hill_c kite_c hunt_a hunt_c far").split() + [f"{p}_{k}" for p in ("stands", "lies") for k in ("a", "c", "hill_a", "hill_c", "alive_a", "alive_c", "by_a", "by_c", "s", "level")] + ["held", "first_fall"] + [f"{v}_{k}" for k in ("me", "all") for v in ("near", "near_falls", "blows", "again")]
TEXT = {"cls", "enemies", "seat", "arm", "chosen", "winner", "state"}


def read(dirs):
    rows = []
    for d in dirs:
        for f in sorted(glob.glob(d + "/part-*.tsv")):
            for line in open(f, encoding="utf-8"):
                v = line.rstrip("\n").split("\t")
                v += ["0"] * (len(NAMES) - len(v)) if len(v) >= 30 else []   # the first runs had fewer columns
                if line.endswith("\n") and len(v) == len(NAMES):
                    rows.append({k: x if k in TEXT else float(x) for k, x in zip(NAMES, v)})
    return rows


def mean(v):
    v = list(v)
    return sum(v) / len(v) if v else float("nan")


def error(v):
    """Half of a 95 % range of the mean."""
    v = list(v)
    if len(v) < 2:
        return float("nan")
    m = mean(v)
    return 1.96 * math.sqrt(sum((x - m) ** 2 for x in v) / (len(v) - 1) / len(v))


def won(r, side):
    return 1.0 if r["winner"] == side else 0.5 if r["winner"] not in ("Azure", "Crimson") else 0.0


def margin(r, side):
    """Points scored after the hatch, this side less the other."""
    m = (r["a"] - r["hatch_a"]) - (r["c"] - r["hatch_c"])
    return m if side == "Azure" else -m


def side_of(arm):
    first = arm.split("+")[0]
    return {"azure": "Azure", "crimson": "Crimson"}.get(first)


def kaiju_side(r):
    return side_of(r["arm"]) or (r["chosen"] if r["arm"].split("+")[0] == "own" and r["chosen"] in ("Azure", "Crimson") else None)


def worth(rows):
    none = {(r["enemies"], r["seat"], r["seed"]): r for r in rows if r["arm"].split("+")[0] == "none"}
    groups = {}
    for r in rows:
        s = side_of(r["arm"])
        base = none.get((r["enemies"], r["seat"], r["seed"]))
        if s and base:
            groups.setdefault((r["enemies"], r["seat"], r["arm"]), []).append((r, base, s))
    if not groups:
        return
    print("\nWhat the kaiju is worth: the same matches, with it and without any")
    print(f"{'enemies':10}{'seat':6}{'arm':44}{'n':>4} {'points':>14} {'wins without':>13}{'with':>6} {'enemy KOs +':>12}{'by kaiju':>9}{'enemy s down +':>15}"
          f"{'enemy on hill':>14}{'own on hill':>12}{'hunting it':>11}{'on hill':>8}{'its way off':>12}{'up s':>6}")
    for key in sorted(groups):
        g = groups[key]
        e = ("c" if g[0][2] == "Azure" else "a")
        own = ("a" if e == "c" else "c")
        pts = [margin(r, s) - margin(b, s) for r, b, s in g]
        d = lambda k: mean(r[k] - b[k] for r, b, _ in g)
        print(f"{key[0]:10}{key[1]:6}{key[2]:44}{len(g):4d} {mean(pts):+7.0f} ± {error(pts):<4.0f} {100*mean(won(b, s) for _, b, s in g):12.0f}%{100*mean(won(r, s) for r, _, s in g):5.0f}%"
              f" {d('kos_' + e):+12.1f}{mean(r['by_' + e] for r, _, _ in g):9.1f}{d('down_' + e):+15.0f}{d('hill_' + e):+14.0f}{d('hill_' + own):+12.0f}{mean(r['kite_' + e] for r, _, _ in g):11.0f}{mean(r['hunt_' + e] for r, _, _ in g):8.0f}{mean(r['far'] for r, _, _ in g):12.1f}{mean(r['up'] for r, _, _ in g):6.0f}")


def aims(rows):
    """What a second half should be: see docs/demo/SECOND-HALF.md."""
    groups = {}
    for r in rows:
        s = kaiju_side(r)
        if s:
            a = r["arm"]
            for w in ("azure", "crimson", "own"):
                a = a.replace(w, "kaiju", 1) if a.startswith(w) else a
            groups.setdefault((r["enemies"], r["seat"], a if not a.startswith("kaiju") or r["arm"][0] != "o" else "own" + a[5:]), []).append((r, s))
    print("\nThe second half, seen from the side WITH the kaiju (both sides in turn)")
    print(f"{'enemies':10}{'seat':6}{'arm':58}{'n':>5}{'wins all':>9}{'even':>6}{'behind':>8}{'ahead':>7} {'other, behind,':>15}{'2nd half':>10}{'lead turns':>11}{'walkover':>9}{'up s':>6}{'KOs':>5}")
    print(f"{'':79}{'':>5}{'':>9}{'<=10':>6}{'>10':>8}{'>10':>7} {'wins':>15}{'points':>10}")
    for key in sorted(groups):
        g = groups[key]
        lead = lambda r, s: (r["hatch_a"] - r["hatch_c"]) * (1 if s == "Azure" else -1)
        part = lambda test: [won(r, s) for r, s in g if test(lead(r, s))]
        pc = lambda v: f"{100 * mean(v):.0f}%" if v else "-"
        other = [1 - won(r, s) for r, s in g if lead(r, s) > 0]
        own = mean((r["a"] - r["hatch_a"]) if s == "Azure" else (r["c"] - r["hatch_c"]) for r, s in g)
        oth = mean((r["c"] - r["hatch_c"]) if s == "Azure" else (r["a"] - r["hatch_a"]) for r, s in g)
        walk = mean(1.0 if max(r["a"], r["c"]) > 3 * max(1, min(r["a"], r["c"])) else 0.0 for r, _ in g)
        print(f"{key[0]:10}{key[1]:6}{key[2]:58}{len(g):5d}{pc([won(r, s) for r, s in g]):>9}{pc(part(lambda x: abs(x) <= 10)):>6}{pc(part(lambda x: x < -10)):>8}{pc(part(lambda x: x > 10)):>7}"
              f" {pc(other):>15}{own:>6.0f}:{oth:<3.0f}{mean(r['turns'] for r, _ in g):11.2f}{100 * walk:8.1f}%{mean(r['up'] for r, _ in g):6.0f}{mean(r['kos'] for r, _ in g):5.1f}")


def shape(rows):
    """A minute while the kaiju stands and a minute while it lies, seen from its side."""
    groups = {}
    for r in rows:
        s = kaiju_side(r)
        if s and r["lies_s"] > 20:
            groups.setdefault((r["enemies"], r["seat"], r["arm"]), []).append((r, s))
    if not groups:
        return
    print("\nThe shape: points a minute, fighters on the hill and alive, and how many are at the kaiju but off the hill (its side : the other)")
    for key in sorted(groups):
        g = groups[key]
        out = []
        for p in ("stands", "lies"):
            sec = sum(r[p + "_s"] for r, _ in g)
            t = lambda k: [sum(r[f"{p}_{k}{e if s == 'Azure' else 'ca'['ac'.index(e)]}"] for r, s in g) / sec for e in "ac"]
            q, h, a, b = t(""), t("hill_"), t("alive_"), t("by_")
            out.append(f"{p:6} {q[0]*60:3.0f}:{q[1]*60:<3.0f} hill {h[0]:.2f}:{h[1]:.2f} alive {a[0]:.2f}:{a[1]:.2f} at it {b[0]:.2f}:{b[1]:.2f} enemies (0 Easy, 1 Normal, 2 Hard) {sum(r[p + '_level'] for r, _ in g) / sum(r[p + '_alive_c'] for r, _ in g) * 5:.2f}")
        print(f"{key[0]:10}{key[1]:6}{key[2]:34}{len(g):4d}  " + " | ".join(out))


if __name__ == "__main__":
    found = read([a for a in sys.argv[1:] if not a.startswith("--")])
    if not found:
        sys.exit("second_half_report: no lines there")
    print(f"{len(found)} matches")
    worth(found)
    aims(found)
    shape(found)
