"""The young kaiju's mouth, closed: in the kit's head the big eye socket cuts through the side of the mouth, one tunnel each side, and with the jaw open one
looks through it at the back of the eye and at a cheek plate. This adds a thin wall a hair (about 1 cm) behind the mouth's own on each side, so that it
is seen only where the other is missing, with a near-black back towards the eye socket, and draws the cheek plates' buried points out of the mouth, also out of the wedge that opens under it with the jaw. No other point of the face moves.
The mouth's form is the one the kit's head is carved with, in head units: half width 10.9, half height 4, middle line bent up at the corners."""
import bpy, numpy as np
MW, UNIT = 10.9, .021845
HEAD = {'YoungKaijuHatchling': ((0, -42, 63.5), 1.0, .86), 'YoungKaijuJuvenile': ((0, -61, 108.5), 1.16, 1.0)}   # middle, size, length of the muzzle
BACK, BEHIND = -2.5, .45
def smax(a, b, k): h = np.clip(.5 + .5 * (a - b) / k, 0, 1); return b * (1 - h) + a * h + k * h * (1 - h)
def smin(a, b, k): return -smax(-a, -b, k)
def zmid(x): return -9.6 + 6 * np.clip(np.abs(x) / MW, 0, 1.25) ** 2
def hollow(q):
    """Below 0 inside the mouth."""
    x = np.abs(q[..., 0]); hh = 4 * np.sqrt(np.clip(1 - (x / MW) ** 2, 1e-4, 1)); c = np.maximum((np.abs(q[..., 2] - zmid(x)) - hh) * .85, x - MW); return smax(c, q[..., 1] - BACK, 1.5)
def flesh(q, m):
    """Below 0 inside the head, as if it had neither mouth nor eyes."""
    a = np.stack([np.abs(q[..., 0]), q[..., 1], q[..., 2]], -1)
    def e(c, r): r = np.array(r, float); p = (a - c) / r; k0 = np.linalg.norm(p, axis=-1); k1 = np.linalg.norm(p / r, axis=-1); return k0 * (k0 - 1) / np.maximum(k1, 1e-9)
    d = e((0, 3, 2.5), (17.6, 16, 14)); d = smin(d, e((0, -11 * m, -2.6), (13.8, 13 * m, 8.2)), 5); d = smin(d, e((0, -8.6 * m, -9.6), (12.6, 13.4 * m, 7)), 3.5); return smin(d, e((10.5, -3, -5.5), (7.6, 9, 8)), 3.5)
def in_mouth(q, m, low):
    """Buried in the head and in the mouth, or, for a plate below its corners, in the wedge the jaw opens there (the plates hang on the head and do not go down with the jaw)."""
    x = np.abs(q[..., 0]); return (flesh(q, m) < 0) & ((hollow(q) < (1.5 if low else .9)) | low & ((x < MW + .8) & (q[..., 1] < -1) & (q[..., 2] < zmid(x))))
def pieces(me):
    up = list(range(len(me.vertices)))
    def root(i):
        while up[i] != i: up[i] = up[up[i]]; i = up[i]
        return i
    for e in me.edges: up[root(e.vertices[0])] = root(e.vertices[1])
    return np.array([root(i) for i in range(len(up))])
def near(P, Q, n=4, power=2):
    """The n nearest of Q to each of P, and their shares."""
    d = np.linalg.norm(P[:, None] - Q[None], axis=-1); i = np.argsort(d, 1)[:, :n]; w = 1 / np.maximum(np.take_along_axis(d, i, 1), .05) ** power; return i, w / w.sum(1, keepdims=True)
def close_mouth(ob, name, picture):
    """`picture` is the body's own, first row lowest: the new walls take their colours from the mouth in it. Returns the triangles added."""
    (C, HS, m), me = HEAD[name], ob.data; C = np.array(C, float); keys = me.shape_keys; M = np.array(ob.matrix_world); assert abs(M - np.eye(4)).max() < 1e-5
    co = np.array([v.co[:] for v in me.vertices]); q = (co / UNIT - C) / HS; part = pieces(me); h, fl = hollow(q), flesh(q, m); wall = (abs(h) < 1.3) & (fl < -.3)
    ids, n = np.unique(part[wall], return_counts=True); head = ids[n.argmax()]; wall &= part == head; rim = np.where(wall)[0]
    # 1. points of other pieces that stand in the mouth though most of their piece does not (the tongue and the teeth belong there)
    moved = 0
    far = 0.
    for p in np.unique(part[(h < .9) & (fl < 0)]):
        k = part == p; low = bool(q[k][:, 2].mean() < zmid(MW)); inn = k & in_mouth(q, m, low)
        if p == head or (k & (h < .9) & (fl < 0)).sum() > .2 * k.sum(): continue
        for i in np.where(inn)[0]:
            v = q[i].copy(); mid = q[k & (h > 2)].mean(0)
            for _ in range(60):
                if not in_mouth(v, m, low): break
                v += (mid - v) * .05
            for l in [me.vertices] + ([b.data for b in keys.key_blocks] if keys else []): l[i].co = l[i].co + type(l[i].co)(((v - q[i]) * HS * UNIT).tolist())
            moved += 1; far = max(far, np.linalg.norm(v - q[i]) * HS * UNIT)
    # 2. the walls: round the corner of the mouth from its roof to its floor, from the lips to the back, a hair behind the surface
    turn = np.radians(np.linspace(72, -72, 13)); rows = 7; V, F = [], []
    for s in (1, -1):
        base = len(V)
        for t in turn:
            d = np.array([np.cos(t), 0, np.sin(t)])
            def at(y, r):                       # out from the mouth's middle line until the surface is BEHIND away
                lo, hi = 0., 1.6
                for _ in range(40):
                    k = (lo + hi) / 2; x = (MW) * d[0] * k; p = np.array([x, y, zmid(x) + 4 * d[2] * k]); lo, hi = (k, hi) if hollow(p) < BEHIND else (lo, k)
                x = MW * d[0] * lo * r; return np.array([x, y, zmid(x) + 4 * d[2] * lo * r])
            ys = np.linspace(-24, -3, 85); deep = np.array([flesh(at(y, 1), m) for y in ys]); front = ys[np.argmax(deep < -1.3)]   # never out through the lips
            for y in np.linspace(front, BACK - 1.2, rows - 1): V.append(at(y, 1) * (s, 1, 1))
            lo, hi = BACK - 1.2, 2.
            mid = at(BACK - 1.2, .72)
            for _ in range(40): y = (lo + hi) / 2; lo, hi = (y, hi) if hollow(np.array([mid[0], y, mid[2]])) < BEHIND else (lo, y)
            V.append(np.array([mid[0], lo, mid[2]]) * (s, 1, 1))
        for i in range(len(turn) - 1):
            for j in range(rows - 1):
                a, b, c, e = base + i * rows + j, base + i * rows + j + 1, base + (i + 1) * rows + j + 1, base + (i + 1) * rows + j
                F += [(a, b, c), (a, c, e)] if s > 0 else [(a, c, b), (a, e, c)]
    V = np.array(V); mid = np.array([0, -8, -8.])
    flip = lambda f: np.cross(V[f[1]] - V[f[0]], V[f[2]] - V[f[0]]) @ (np.array([0, V[f[0]][1], zmid(0.)]) - V[f[0]]) < 0
    F = [f[::-1] if flip(f) else f for f in F]
    # only what the head's own wall does not cover, and one ring more: the rest would be points for nothing
    from mathutils.bvhtree import BVHTree
    hf = [list(p.vertices) for p in me.polygons if part[p.vertices[0]] == head]; tree = BVHTree.FromPolygons([x.tolist() for x in q], hf); eye = np.array([0, -14., -9.6])
    bare = []
    for v in V:
        d = eye * (1, 0, 0) + (v[0] * .2, max(v[1], -12) - 2, zmid(0.)) - v; L = np.linalg.norm(d); hit = tree.ray_cast(v.tolist(), (d / L).tolist(), 2.2); bare.append(hit[0] is None)
    bare = np.array(bare); print('mouth: points of the new wall with nothing before them', int(bare.sum()), 'of', len(V))
    for _ in range(3):
        g = bare.copy()
        for f in F:
            if bare[list(f)].any(): g[list(f)] = True
        bare = g
    F = [f for f in F if bare[list(f)].all()]; use = sorted({i for f in F for i in f}); new = {o: i for i, o in enumerate(use)}; V = V[use]; F = [tuple(new[i] for i in f) for f in F]; nv, nf = len(V), len(F)
    out = V - np.stack([np.zeros(nv), V[:, 1], zmid(V[:, 0])], 1); out /= np.linalg.norm(out, axis=1, keepdims=True)
    V = np.concatenate([V, V + .4 * out]); F += [tuple(i + nv for i in f[::-1]) for f in F]      # and its back, 1 cm away: points in one place would share one outline direction
    # 3. bones and the worried face as the wall beside it has them
    ix, w = (np.concatenate([a, a]) for a in near(V[:nv] * (1, 1, 3), q[rim] * (1, 1, 3), 6));      # front and back alike, and the roof not after the floor, or they would fold through each other
    bones = [{g.group: g.weight for g in v.groups} for v in me.vertices]; n0 = len(me.vertices)
    nm = bpy.data.meshes.new('walls'); nm.from_pydata((V * HS + C).dot(UNIT).tolist(), [], F); nm.uv_layers.new(name=me.uv_layers[0].name); nm.shade_smooth()
    o = bpy.data.objects.new('walls', nm); bpy.context.scene.collection.objects.link(o)
    for g in ob.vertex_groups: o.vertex_groups.new(name=g.name)
    for i in range(len(V)):
        b = {}
        for k, x in zip(ix[i], w[i]):
            for g, y in bones[rim[k]].items(): b[g] = b.get(g, 0) + x * y
        for g, y in b.items(): o.vertex_groups[g].add([i], y, 'REPLACE')
    # 4. colours: of the mouth's own wall there, found again inside one patch of the picture, so that nothing else can come between two corners
    res = picture.shape[0]; uv = me.uv_layers[0].uv; loops = {}; tone = {}
    for p in me.polygons:
        if wall[list(p.vertices)].all() and h[list(p.vertices)].max() < 1.3:
            for l in p.loop_indices: tone.setdefault(me.loops[l].vertex_index, []).append(uv[l].vector[:])
    px = lambda u: picture[np.clip((np.asarray(u)[..., 1] * res).astype(int), 0, res - 1), np.clip((np.asarray(u)[..., 0] * res).astype(int), 0, res - 1)]
    known = [i for i in rim if i in tone]; col = np.array([np.median([px(u) for u in tone[i]], 0) for i in known]); jx, jw = near(V, q[known], 6); want = (col[jx] * jw[..., None]).sum(1)
    best = None
    for p in me.polygons:
        if len(p.vertices) < 3 or not wall[list(p.vertices)].all(): continue
        T = np.array([uv[l].vector[:] for l in p.loop_indices][:3]); g = np.array([(a, b, 1 - a - b) for a in np.linspace(.12, .76, 9) for b in np.linspace(.12, .76, 9) if a + b < .89]) @ T; c = px(g); d = np.linalg.norm(want[:, None] - c[None], axis=-1); e = d.min(1).mean()
        if best is None or e < best[0]: best = e, g[d.argmin(1)], d.min(1).max()
    dark = best[1][np.argmin(px(best[1]).sum(1))]      # the back: the throat's near-black, which is right from either side
    for l in nm.loops: nm.uv_layers[0].uv[l.index].vector = (best[1][l.vertex_index] if l.vertex_index < nv else dark).tolist()
    print('mouth: colour off by %.3f, at most %.3f of 1' % (best[0], best[2]), 'colours', want.min(0).round(2), want.max(0).round(2))
    for a in me.attributes:                     # crystal and eye marks: the walls are neither
        if a.domain == 'FACE' and a.data_type == 'BOOLEAN' and a.name not in nm.attributes and not a.name.startswith('.') and a.name != 'sharp_face': nm.attributes.new(a.name, 'BOOLEAN', 'FACE')
    off = {k.name: (np.array([k.data[i].co[:] for i in rim]) - np.array([keys.key_blocks[0].data[i].co[:] for i in rim])) for k in keys.key_blocks[1:]} if keys else {}
    with bpy.context.temp_override(object=ob, active_object=ob, selected_objects=[ob, o], selected_editable_objects=[ob, o]): bpy.ops.object.join()
    for k, d in off.items():
        for i in range(len(V)): b = ob.data.shape_keys.key_blocks; b[k].data[n0 + i].co = b[0].data[n0 + i].co + type(b[0].data[0].co)((d[ix[i]] * w[i][:, None]).sum(0).tolist())
    print('mouth:', len(F), 'triangles and', len(V), 'points added, points drawn out of it', moved, 'by %.3f m at most' % far); return len(F)
