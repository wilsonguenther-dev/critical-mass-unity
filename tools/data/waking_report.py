#!/usr/bin/env python3
"""The table of tools/data/waking.sh: python3 tools/data/waking_report.py OUT"""
import glob, sys
C = "seed enemy rule winner azure crimson side lead turns turnsAfter hits kills kos kosWaking hurt12 hurtAll hp firstBlow earlyBlow earlyHit growBlow growKo blowsCalm grows".split()
rows = [dict(zip(C, l.rstrip("\n").split("\t"))) for f in sorted(glob.glob(sys.argv[1] + "/part-*.tsv")) for l in open(f)]
def mean(r, k): return sum(float(x[k]) for x in r) / len(r)
cells = sorted({(r["enemy"], r["rule"]) for r in rows}, key=lambda c: (c[0], c[1] != "off", c[1]))
base = {}
for e, rule in cells:
    r = [x for x in rows if x["enemy"] == e and x["rule"] == rule]
    won = {x["seed"]: x["winner"] for x in r}
    if rule == "off": base[e] = won
    same = sum(won[s] == base[e].get(s) for s in won) if e in base else 0
    kaiju = [x for x in r if x["side"] in ("Azure", "Crimson")]
    share = sum(x["winner"] == x["side"] for x in kaiju)
    print(f"{e:7} rule {rule:4} n {len(r)}: Azure {sum(x['winner'] == 'Azure' for x in r)} Crimson {sum(x['winner'] == 'Crimson' for x in r)} (same winner as off {same}) | its side wins {share}/{len(kaiju)}"
          f" | points {mean(r,'azure'):.1f}:{mean(r,'crimson'):.1f} | lead changes {mean(r,'turns'):.2f}, after the hatch {mean(r,'turnsAfter'):.2f}"
          f" | its hits {mean(r,'hits'):.1f}, knock-outs {mean(r,'kills'):.2f} | it goes down {mean(r,'kos'):.2f}, in its first 12 s {sum(float(x['kosWaking']) > 0 for x in r)} of {len(r)}"
          f" | takes in 12 s {mean(r,'hurt12'):.0f} of {mean(r,'hp'):.0f}, all match {mean(r,'hurtAll'):.0f}"
          f" | first blow at {sorted(float(x['firstBlow']) for x in r)[len(r)//2]:.1f} s (median) | picture: blow on the way {sum(x['earlyBlow']=='1' for x in r)}, hit or down on the way {sum(x['earlyHit']=='1' for x in r)},"
          f" blow while growing {sum(x['growBlow']=='1' for x in r)}, down while growing {sum(x['growKo']=='1' for x in r)}")
    for s in ("Azure", "Crimson", "Berserk", "Neutral"):
        q = [x for x in r if x["side"] == s]
        if q: print(f"          {s:8} n {len(q):3}: Azure wins {sum(x['winner'] == 'Azure' for x in q):3}, hits {mean(q,'hits'):.1f}, down in 12 s {sum(float(x['kosWaking']) > 0 for x in q)}")
