"""Checks the grown kaiju's moves without Blender or Unity: python3 measure_kaiju_adult.py STORY_GLB
Plays the clips the way the game mixes them (KaijuGait.cs: same share of the stride, bones blended one by one) and prints
  - how far a planted foot slides on the ground, for every step of waking up and of corruption, at the kaiju's size;
  - when each foot lands in every walk, as a share of the loop (the numbers in KaijuGait.Contacts);
  - when the right fist is fastest in Slam and Swipe (the game's hit moment) and when the jaw opens in Roar."""
import json, struct, sys
import numpy as np

def load(path):
    b = open(path, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; j = json.loads(b[20:20 + n]); blob = b[28 + n:]
    T = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}; C = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}
    def acc(i):
        a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; t = T[a['componentType']]; c = C[a['type']]; o = v.get('byteOffset', 0) + a.get('byteOffset', 0)
        x = np.frombuffer(blob, t, a['count'] * c, o).reshape(a['count'], c)
        return x.astype(float) / np.iinfo(t).max if a.get('normalized') else x
    return j, acc

J, ACC = load(sys.argv[1]); N = J['nodes']; PAR = {c: i for i, x in enumerate(N) for c in x.get('children', [])}
SKIN = J['skins'][0]; JOINTS = SKIN['joints']; IBM = ACC(SKIN['inverseBindMatrices']).reshape(-1, 4, 4).transpose(0, 2, 1).astype(float)
ORDER = []
def walk(i):
    ORDER.append(i)
    for c in N[i].get('children', []): walk(c)
for r in J['scenes'][0]['nodes']: walk(r)
ID = {n.get('name'): i for i, n in enumerate(N)}

class Clip:
    def __init__(s, a):
        s.ch = {}; s.len = 0
        for c in a['channels']:
            m = a['samplers'][c['sampler']]; t = ACC(m['input'])[:, 0].astype(float); v = ACC(m['output']).astype(float); s.ch[(c['target']['node'], c['target']['path'])] = (t, v); s.len = max(s.len, t[-1])
    def at(s, t):
        out = {}
        for (n, p), (T, V) in s.ch.items():
            k = min(max(np.searchsorted(T, t, 'right') - 1, 0), len(T) - 1); k2 = min(k + 1, len(T) - 1); u = 0 if k == k2 else min(1, max(0, (t - T[k]) / (T[k2] - T[k])))
            a, b = V[k], V[k2]
            if p == 'rotation' and a @ b < 0: b = -b
            x = a + (b - a) * u; out[n, p] = x / np.linalg.norm(x) if p == 'rotation' else x
        return out
CLIPS = {a['name']: Clip(a) for a in J['animations']}

def mix(parts):
    """[(clip, seconds, weight)] to one world matrix a node, blended bone by bone as the engine's mixer does."""
    poses = [(CLIPS[c].at(t), w) for c, t, w in parts if w > 0]; tot = sum(w for _, w in poses); M = {}
    for i in ORDER:
        L = {}
        for p, d in (('translation', (0, 0, 0)), ('rotation', (0, 0, 0, 1)), ('scale', (1, 1, 1))):
            acc = None; ref = None
            for pose, w in poses:
                v = np.array(pose.get((i, p), N[i].get(p, d)), float)
                if p == 'rotation':
                    if ref is None: ref = v
                    elif ref @ v < 0: v = -v
                acc = v * w / tot if acc is None else acc + v * w / tot
            L[p] = acc / np.linalg.norm(acc) if p == 'rotation' else acc
        x, y, z, w = L['rotation']
        R = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
        m = np.eye(4); m[:3, :3] = R * L['scale']; m[:3, 3] = L['translation']; M[i] = M[PAR[i]] @ m if i in PAR else m
    return M

prim = J['meshes'][0]['primitives'][0]['attributes']; P = np.c_[ACC(prim['POSITION']).astype(float), np.ones(J['accessors'][prim['POSITION']]['count'])]; JO = ACC(prim['JOINTS_0']).astype(int); WE = ACC(prim['WEIGHTS_0']).astype(float); WE /= WE.sum(1, keepdims=True)
def sole(side):
    """The lowest points of one foot as built (up is +Y)."""
    own = [k for k, n in enumerate(JOINTS) if N[n]['name'] in ('Foot.' + side, 'Toes.' + side)]; on = (WE * np.isin(JO, own)).sum(1) > .9
    low = P[on, 1].min(); return np.where(on & (P[:, 1] < low + .03))[0]
SOLE = {s: sole(s) for s in 'LR'}
def points(M, idx):
    B = np.array([M[n] for n in JOINTS]) @ IBM; return np.einsum('ik,ikab,ib->ia', WE[idx], B[JO[idx]], P[idx])[:, :3]

WALKS = ['WakeWalk', 'WakeWalkHalf', 'Walk', 'CorruptWalkHalf', 'CorruptWalk']; SPEED = dict(zip(WALKS, (.9, 1.2, 1.5, 1.5, 1.5)))
def weights(awake, corrupt):
    w = dict.fromkeys(WALKS, 0.)
    def pair(a, b, u): w[a] += 1 - u; w[b] += u
    if awake < 1: pair(*(('WakeWalk', 'WakeWalkHalf', awake * 2) if awake < .5 else ('WakeWalkHalf', 'Walk', awake * 2 - 1)))
    else: pair(*(('Walk', 'CorruptWalkHalf', corrupt * 2) if corrupt < .5 else ('CorruptWalkHalf', 'CorruptWalk', corrupt * 2 - 1)))
    return w, 2 if awake < 1 else 3 if corrupt > 0 else 1

def slide(awake, corrupt, ground=2.99, fps=60, scale=1.0):
    w, rep = weights(awake, corrupt); r = {c: rep if c == 'Walk' else 1 for c in WALKS}
    metres = sum(w[c] * r[c] * CLIPS[c].len * SPEED[c] for c in WALKS) * scale; n = int(round(metres / ground * fps)); foot = {s: [] for s in 'LR'}
    for k in range(n + 1):
        share = k / n; M = mix([(c, (share * r[c] % 1) * CLIPS[c].len, w[c]) for c in WALKS])
        for s in 'LR':
            q = points(M, SOLE[s]) * scale; q[:, 2] += share * metres; foot[s].append(q)      # the body travels along +Z, the way the file faces
    # A foot is planted while its sole is within 1 cm of the ground; the first and last frame of that are the landing and the lift.
    # (The corrupted walk has one foot that hovers 2 to 3 cm up before it dares to step down: that is not standing.)
    worst, frame, stances = 0, [], 0
    for s in 'LR':
        q = np.array(foot[s][:-1]); low = q[:, :, 1].min(1); on = low < .01 * scale; q = np.r_[q, q + [0, 0, metres]]; on = np.r_[on, on]; k = int(np.argmin(on[:n])) if not on[:n].all() else 0; end = k + n
        while k < end:
            if not on[k]: k += 1; continue
            e = k
            while e < end and on[e]: e += 1
            a, b = k + 1, e - 1
            if b - a > 2:
                stances += 1; c = q[a:b][:, q[a:b][:, :, 1].mean(0).argsort()[:max(3, q.shape[1] // 4)]].mean(1)[:, [0, 2]]
                worst = max(worst, np.linalg.norm(c - c[0], axis=1).max(), np.linalg.norm(c - c[-1], axis=1).max()); frame += list(np.linalg.norm(np.diff(c, axis=0), axis=1))
            k = e
    return worst, np.mean(frame) if frame else 0, stances, ground / (metres / sum(w[c] * r[c] * CLIPS[c].len for c in WALKS))

if __name__ == '__main__':
    print('foot slide while planted, 2.99 m/s, 60 frames a second')
    for a, c in [(0, 0), (.125, 0), (.25, 0), (.375, 0), (.5, 0), (.625, 0), (.75, 0), (.875, 0), (1, 0), (1, .125), (1, .25), (1, .375), (1, .5), (1, .625), (1, .75), (1, .875), (1, 1)]:
        w, m, st, rate = slide(a, c); print(f'  awake {a:5.3f} corruption {c:5.3f}: worst {w * 100:5.1f} cm a step, {m * 1000:4.1f} mm a frame, {st} steps, clips at x{rate:.2f}')
    for c in WALKS:
        L = CLIPS[c].len; n = int(round(L * 60)); y = {s: np.array([points(mix([(c, k / n * L, 1)]), SOLE[s])[:, 1].min() for k in range(n)]) for s in 'LR'}; hit = []
        for f, s in enumerate('LR'):
            on = y[s] < .03; hit += [(round(k / n, 3), f) for k in range(n) if on[k] and not on[k - 1]]
        print('  landings', c, sorted(hit), 'lift', {s: round(float(v.max()), 2) for s, v in y.items()})
    for c in ('Slam', 'Swipe'):
        L = CLIPS[c].len; q = [mix([(c, L * k / 40, 1)])[ID['Fist.R']][:3, 3] for k in range(41)]; v = [np.linalg.norm(q[k] - q[k - 1]) for k in range(1, 41)]; k = int(np.argmax(v)) + 1
        print(f'  {c}: right fist fastest at {L * k / 40:.3f} s (frame {L * k / 40 * 30:.1f}), height then {q[k][1]:.2f}, lowest {min(x[1] for x in q):.2f} at {L * int(np.argmin([x[1] for x in q])) / 40:.3f} s')
    L = CLIPS['Roar'].len; jaw = []
    for k in range(int(L * 30) + 1):
        M = mix([('Roar', k / 30, 1)]); R = np.linalg.inv(M[ID['Head']][:3, :3]) @ M[ID['Jaw']][:3, :3]; jaw.append(R)
    d = [np.degrees(np.arccos(np.clip((np.trace(jaw[0].T @ R) - 1) / 2, -1, 1))) for R in jaw]; print('  Roar: jaw degrees every 3 frames', [round(float(x)) for x in d[::3]], 'half open at', round(next(k for k, x in enumerate(d) if x > max(d) / 2) / 30, 3), 's')
