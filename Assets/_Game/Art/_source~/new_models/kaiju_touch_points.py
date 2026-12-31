"""Where a kaiju touches the ground: python3 kaiju_touch_points.py GLB grown|young
Prints the table of LimbPlanter.cs: for each hand and foot the bones of its limb, where its last joint stands in the first frame of
Idle, and up to eight points of its skin that are the lowest one at some moment of a walk. (left, up, forward), units, the model's own size.
A short leg has its thigh close to the ground: then also up to four low points of the thigh, which must not go under it."""
import os, sys
import numpy as np
src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'measure_kaiju_adult.py')).read().split('SOLE = {')[0]; exec(compile(src, 'measure', 'exec'))
GROWN = len(sys.argv) < 3 or sys.argv[2] == 'grown'
LEG = ('Thigh', 'Shin', 'Foot', 'Toes' if GROWN else 'Toe'); ARM = ('Arm', 'Forearm', 'Fist') if GROWN else ('UArm', 'FArm', 'Hand')
CLIPS_USED = [c for c in ('Idle', 'Walk', 'Run', 'TurnLeft', 'TurnRight', 'WakeWalk', 'WakeWalkHalf', 'CorruptWalkHalf', 'CorruptWalk') if c in CLIPS]
NAMES = [N[j]['name'] for j in JOINTS]
def points(M, idx):
    B = np.array([M[n] for n in JOINTS]) @ IBM; return np.einsum('ik,ikab,ib->ia', WE[idx], B[JO[idx]], P[idx])[:, :3]
FIRST = mix([('Idle', 0, 1)]); HEIGHT = points(FIRST, np.arange(len(P)))[:, 1].max()
def limb(chain, side):
    ends = [b + '.' + side for b in chain[2:]]; own = [k for k, n in enumerate(NAMES) if n in ends]; idx = np.where((WE * np.isin(JO, own)).sum(1) > .6)[0]; hits = {}
    for c in CLIPS_USED:
        for k in range(60):
            y = points(mix([(c, k / 60 * CLIPS[c].len, 1)]), idx)[:, 1]
            if y.min() < .006 * HEIGHT:
                for q in np.where(y < y.min() + .0008 * HEIGHT)[0]: hits[q] = hits.get(q, 0) + 1
    base = points(FIRST, idx); cand = sorted(hits, key=lambda q: -hits[q]); pick = [cand[0]]
    while len(pick) < min(8, len(cand)): pick.append(max(cand, key=lambda q: min(np.linalg.norm(base[q] - base[p]) for p in pick)))
    out = []
    for q in pick:
        j = JO[idx[q]][np.argmax(WE[idx[q]])]; out.append((ends.index(NAMES[j]) if NAMES[j] in ends else 0, base[q]))
    return [b + '.' + side for b in chain], FIRST[ID[ends[0]]][:3, 3], out
def thigh(name):
    idx = np.where(np.array(NAMES)[JO[np.arange(len(P)), WE.argmax(1)]] == name)[0]; hits = {}; least = 9.
    for c in ('Walk', 'Idle'):
        for k in range(40):
            y = points(mix([(c, k / 40 * CLIPS[c].len, 1)]), idx)[:, 1]; least = min(least, y.min())
            for q in np.where(y < y.min() + .002)[0]: hits[q] = hits.get(q, 0) + 1
    if least > .05 * HEIGHT: return []
    base = points(FIRST, idx); cand = sorted(hits, key=lambda q: -hits[q]); pick = [cand[0]]
    while len(pick) < min(4, len(cand)): pick.append(max(cand, key=lambda q: min(np.linalg.norm(base[q] - base[p]) for p in pick)))
    return [base[q] for q in pick]
LIMBS = [limb(LEG, 'L'), limb(LEG, 'R'), limb(ARM, 'L'), limb(ARM, 'R')]
if __name__ == '__main__':
    f = lambda v: ', '.join('%.3ff' % (x + 0.0) for x in v); u = lambda n: '"' + n.replace('.', '_') + '"'
    for chain, joint, marks in LIMBS:
        toe = u(chain[3]) if len(chain) > 3 else 'null'
        print(f'                new Limb({", ".join(u(c) for c in chain[:3])}, {toe}, new Vector3({f(joint)}),')
        low = thigh(chain[0]) if chain[0].startswith('Thigh') else []
        print('                    ' + ', '.join(f'new Vector4({f(p)}, {t}f)' for t, p in marks) + ')' + (' { Thigh = new[] { ' + ', '.join(f'new Vector3({f(p)})' for p in low) + ' } }' if low else '') + ',')
