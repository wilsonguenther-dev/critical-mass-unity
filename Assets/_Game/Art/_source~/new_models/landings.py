"""How the game engine plays our clips between two frames, and hands that land softly enough for it.
The engine keeps one key a frame and runs a smooth curve through the keys. A fist that falls 1.4 m in one frame and stops dead on
the ground is carried on by that curve: a quarter of a frame later it is 7 cm IN the ground, although every frame by itself is right.
  played()         the lowest skin point at any moment, with the engine's curves and its key reduction (ArtImportPostprocessor)
  soft_landings()  finds such a landing (or a take-off, the same thing backwards) and holds the arm back a few hundredths of its
                   fall on that one frame, so that the curve reaches the ground and not the inside of it. Nothing else moves: same
                   length, same frame, and a clip without such a landing stays as the artist made it."""
import numpy as np
from mathutils import Matrix
HANDS, KEEP = ('Hand_L', 'Hand_R', 'Fist_L', 'Fist_R'), .1       # KEEP: the key reduction of the kaiju's clips, degrees and percent

class Curves:
    """Armature-space pose matrices, one a frame, as the engine's curves: bone in its parent, turn and place."""
    def __init__(s, poses, parent, end=None, keep=0):
        s.parent, s.order = parent, []
        def add(n):
            if parent[n] and parent[n] not in s.order: add(parent[n])
            if n not in s.order: s.order.append(n)
        for n in poses: add(n)
        n = len(poses[s.order[0]]); s.t = np.arange(n, dtype=float); s.own = {}
        for b in s.order:
            L = poses[b] if not parent[b] else np.linalg.inv(poses[parent[b]]) @ poses[b]
            q = np.array([Matrix(m.tolist()).to_quaternion() for m in L])
            for k in range(1, n):
                if q[k] @ q[k - 1] < 0: q[k] = -q[k]
            s.own[b] = [q, L[:, :3, 3].copy()]
        if end is not None and end > s.t[-1] + 1e-6:             # a clip that ends on a half frame holds its last pose
            s.t = np.append(s.t, end); s.own = {b: [np.vstack([x, x[-1:]]) for x in v] for b, v in s.own.items()}
        s.last, s.keep = s.t[-1], keep; s.fit()
    def fit(s, bones=None):
        if bones is None: s.curve = {}
        for b in bones or s.order:
            s.curve[b] = []
            for turn, V in zip((True, False), s.own[b]):
                d = np.diff(V, axis=0) / np.diff(s.t)[:, None]; m = np.vstack([d[:1], (d[1:] + d[:-1]) / 2, d[-1:]])
                k = s.fewer(turn, V, m) if s.keep else np.arange(len(V)); s.curve[b].append((s.t[k], V[k], m[k]))
    def fewer(s, turn, V, m):
        """The keys left: each stretch is as long as its curve stays within `keep` of every key left out."""
        out, a, n = [0], 0, len(V)
        while a < n - 1:
            b = a + 1
            while b + 1 < n:
                X = hermite(s.t[a], V[a], m[a], s.t[b + 1], V[b + 1], m[b + 1], s.t[a + 1:b + 1]); Y = V[a + 1:b + 1]
                if turn: ok = (np.abs((X * Y).sum(1)) / np.linalg.norm(X, axis=1) >= np.cos(np.radians(s.keep) / 2)).all()
                else: ok = (np.linalg.norm(X - Y, axis=1) <= s.keep / 100 * np.linalg.norm(Y, axis=1) + 1e-9).all()
                if not ok: break
                b += 1
            out.append(b); a = b
        return np.array(out)
    def at(s, f):
        """{bone: matrix} at frame f, any fraction."""
        M = {}
        for b in s.order:
            (q, x) = (value(*c, f) for c in s.curve[b]); w, i, j, k = q / np.linalg.norm(q); L = np.eye(4); L[:3, 3] = x
            L[:3, :3] = [[1 - 2 * (j * j + k * k), 2 * (i * j - k * w), 2 * (i * k + j * w)], [2 * (i * j + k * w), 1 - 2 * (i * i + k * k), 2 * (j * k - i * w)], [2 * (i * k - j * w), 2 * (j * k + i * w), 1 - 2 * (i * i + j * j)]]
            M[b] = M[s.parent[b]] @ L if s.parent[b] else L
        return M

def hermite(t0, v0, m0, t1, v1, m1, t):
    h = t1 - t0; u = np.atleast_1d((t - t0) / h)[:, None]; u2, u3 = u * u, u * u * u
    return (2 * u3 - 3 * u2 + 1) * v0 + (u3 - 2 * u2 + u) * h * m0 + (3 * u2 - 2 * u3) * v1 + (u3 - u2) * h * m1

def value(T, V, m, t):
    k = min(max(int(np.searchsorted(T, t, 'right')) - 1, 0), len(T) - 1)
    return V[k] if k == len(T) - 1 else hermite(T[k], V[k], m[k], T[k + 1], V[k + 1], m[k + 1], t)[0]

class Body:
    """The skin: weights() and rest() of common.py. `only`: just the points that hang mostly on these bones."""
    def __init__(s, w, R, only=None):
        names, W, V = w; rows = np.ones(len(V), bool) if only is None else W[:, [names.index(b) for b in only if b in names]].sum(1) > .5
        s.names = [n for i, n in enumerate(names) if W[rows, i].any()]; s.W = W[rows][:, [names.index(n) for n in s.names]]
        H = np.c_[V[rows], np.ones(rows.sum())]; s.H = [H @ np.linalg.inv(R[n]).T for n in s.names]
    def low(s, M):
        """(height of the lowest point, the bone it hangs on)"""
        z = sum(s.W[:, i] * (s.H[i] @ M[n][2]) for i, n in enumerate(s.names)); k = int(z.argmin()); return float(z[k]), s.names[int(s.W[k].argmax())]

def played(poses, parent, w, R, end=None, keep=KEEP, step=.25):
    """Millimetres: the lowest point at any moment (with its frame and bone), and the lowest and highest at 13 moments, as the game's test looks."""
    c, b = Curves(poses, parent, end, keep), Body(w, R); z = [(*b.low(c.at(f)), float(f)) for f in np.arange(0, c.last + 1e-6, step)]; lo = min(z)
    t = [b.low(c.at(c.last * k / 12))[0] for k in range(13)]; whole = min(x for x in z if x[2] % 1 == 0)
    return dict(low=round(1000 * lo[0], 1), frame=lo[2], bone=lo[1], whole=round(1000 * whole[0], 1), test=[round(1000 * min(t), 1), round(1000 * max(t), 1)])

def soft_landings(name, poses, parent, w, R, end=None, deepest=.015, high=.05):
    """Changes `poses`; returns what it did: [hand, frame, share of the fall, mm above the ground on that frame, mm under it before and after]."""
    c, done = Curves(poses, parent, end), []; n = len(next(iter(poses.values())))
    for h in HANDS:
        if h not in parent: continue
        arm, body = [h, parent[h], parent[parent[h]], parent[parent[parent[h]]]], Body(w, R, [h]); z = lambda f: body.low(c.at(f))[0]
        under = lambda k: min(z(k + u / 8) for u in range(1, 8))
        Z = [z(k) for k in range(n)]; k = 1
        while k < n - 2:
            before = under(k)
            if before < min(Z[k], Z[k + 1], 0) - deepest:
                down, up = Z[k - 1] - Z[k], Z[k + 2] - Z[k + 1]; at, came = (k, k - 1) if down >= up else (k + 1, k + 2)
                if max(down, up) < high: k += 1; continue
                was = {b: [v[at].copy() for v in c.own[b]] for b in arm}; a, b_ = 0., .3
                def hold(g):
                    for b in arm:
                        for V, v in zip(c.own[b], was[b]): V[at] = v + (V[came] - v) * g
                        c.own[b][0][at] /= np.linalg.norm(c.own[b][0][at])
                    c.fit(arm); return under(k)
                assert hold(b_) >= -deepest, (name, h, at, 'a landing this cannot soften')
                for _ in range(12):
                    g = (a + b_) / 2
                    if hold(g) >= -deepest: b_ = g
                    else: a = g
                after = hold(b_); done.append([h, at, round(b_, 3), round(1000 * z(at), 1), round(1000 * before, 1), round(1000 * after, 1)]); Z[at] = z(at)
            k += 1
    if done:
        for k in sorted({d[1] for d in done}):
            M = c.at(k)
            for b in poses: poses[b][k] = M[b]
    return done
