#!/usr/bin/env python3
"""last_act_report.py FOLDER : what each rule of last-act.sh did, match by match against "off" on the same seed.

ahead = the side ahead on the hill clock with a minute left. Its share of the last minute's points, 50 = even: a rule that hands the
match to whoever leads pushes that up. The plus-minus is the 95 in 100 range of the mean difference (bootstrap over seeds)."""
import glob, random, sys
NAMES = 'seed enemy rule winner az cr a60 c60 side60 down60 turns late koA koC byKaiju kaijuKos lateKaijuKos ups upLate hits side'.split()
NUM = set('az cr a60 c60 turns late koA koC byKaiju kaijuKos lateKaijuKos ups upLate hits'.split())


def read(folder):
    rows = []
    for f in sorted(glob.glob(folder + '/part-*.tsv')):
        for line in open(f):
            v = line.rstrip('\n').split('\t')
            if len(v) == len(NAMES):
                rows.append({n: float(x) if n in NUM else x for n, x in zip(NAMES, v)})
    return rows


def ahead(r):
    return 'Azure' if r['a60'] > r['c60'] else 'Crimson' if r['c60'] > r['a60'] else None


def share(r):
    """Points of the side ahead minus the other's in the last minute."""
    d = (r['az'] - r['a60']) - (r['cr'] - r['c60'])
    return d if ahead(r) == 'Azure' else -d


def mean(v):
    return sum(v) / len(v) if v else float('nan')


def spread(v, n=2000):
    rnd = random.Random(1)
    m = sorted(mean([rnd.choice(v) for _ in v]) for _ in range(n)) if v else [0, 0]
    return m[int(.025 * len(m))], m[int(.975 * len(m)) - 1]


def main():
    rows = read(sys.argv[1])
    for enemy in sorted({r['enemy'] for r in rows}):
        base = {r['seed']: r for r in rows if r['enemy'] == enemy and r['rule'] == 'off'}
        rules = []
        for r in rows:
            if r['enemy'] == enemy and r['rule'] not in rules:
                rules.append(r['rule'])
        print(f'\n== computer enemies {enemy}: {len(base)} seeds')
        for rule in rules:
            m = {r['seed']: r for r in rows if r['enemy'] == enemy and r['rule'] == rule}
            both = [s for s in base if s in m]
            R = [m[s] for s in both]
            B = [base[s] for s in both]
            hit = [(b, r) for b, r in zip(B, R) if any(b[k] != r[k] for k in ('az', 'cr', 'upLate', 'koA', 'koC'))]
            flips = [(b, r) for b, r in zip(B, R) if b['winner'] != r['winner']]
            print(f"\n{rule}: Azure won {mean([r['winner'] == 'Azure' for r in R]):.0%}, the side ahead at 1:00 won {mean([r['winner'] == ahead(r) for r in R]):.1%}"
                  f" | other winner than off: {len(flips)} (now the side that was ahead {sum(r['winner'] == ahead(r) for _, r in flips)}, the side behind {sum(r['winner'] != ahead(r) for _, r in flips)})")
            print(f"  kaiju on its feet in the last minute {mean([r['upLate'] for r in R]):.0f} s; never up in it {mean([r['upLate'] < 1 for r in R]):.0%}; under 15 s {mean([r['upLate'] < 15 for r in R]):.0%}; knocked out in it {mean([r['lateKaijuKos'] for r in R]):.2f}")
            print(f"  lead changes in the last minute: {sum(r['late'] for r in R):.0f} in all, in {sum(r['late'] > 0 for r in R)} matches; fighters knocked out {mean([r['koA'] + r['koC'] for r in R]):.1f} (by the kaiju {mean([r['byKaiju'] for r in R]):.1f}); hits {mean([r['hits'] for r in R]):.0f}")
            print(f"  last minute, points of the side ahead minus the other's: {mean([share(r) for r in R]):+.1f}")
            if rule == 'off':
                continue
            for name, pick in (('all matches it touched', lambda b: True), ('the kaiju was of the side ahead', lambda b: b['side60'] == ahead(b)),
                               ('of the side behind', lambda b: b['side60'] in ('Azure', 'Crimson') and b['side60'] != ahead(b)), ('wild or nobody\'s', lambda b: b['side60'] not in ('Azure', 'Crimson'))):
                d = [share(r) - share(b) for b, r in hit if ahead(b) and pick(b)]
                if d:
                    lo, hi = spread(d)
                    print(f"  {name}: {len(d)}; the side ahead gets {mean(d):+.1f} points more than without the rule ({lo:+.1f} to {hi:+.1f})")
            close = [(b, r) for b, r in zip(B, R) if abs(b['a60'] - b['c60']) <= 45]
            print(f"  close at 1:00 (45 or less): {len(close)}; the side ahead won {mean([b['winner'] == ahead(b) for b, _ in close]):.0%} without, {mean([r['winner'] == ahead(r) for _, r in close]):.0%} with")


if __name__ == '__main__':
    main()
