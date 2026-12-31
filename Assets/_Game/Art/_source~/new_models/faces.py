"""The moving face and the parts that swing, for build_fighter.py. Everything about a character's look comes from the kit's own files."""
import bpy, os, sys, types, math
import numpy as np
from mathutils import Matrix, Vector, kdtree
from common import *

EXPRESSIONS = {'effort': 'Effort', 'hurt': 'Hurt', 'cheer': 'Happy'}          # the game's shape: the kit's expression
NOINK = 'noink'

def kit_data(KIT, WHO):
    """The character's data file, read the way the kit reads it (shared/load.py), without starting any of its jobs."""
    f = f'{KIT}/characters/{WHO}/character.py'; g = {'L': lambda a, b: a, 'P': lambda *a, **k: None}
    for n in ('dab', 'stroke', 'chip', 'stitch'): g[n] = lambda *a, **k: None
    exec(compile(open(f).read(), f, 'exec'), g); return g

def tree(P):
    t = kdtree.KDTree(len(P))
    for i, p in enumerate(P): t.insert(p, i)
    t.balance(); return t

def points(ob): return [ob.matrix_world @ v.co for v in ob.data.vertices]

def face_points(face, hero):
    """Trees of the moving face's points and of the rest of the hero, and which face points carry no ink outline (the kit marks
    lids, lashes, brows, eyes and the rim of the eye socket)."""
    a = face.data.attributes[NOINK]; off = np.array([float(d.value) > .5 for d in a.data])
    log('moving face:', len(off), 'points,', int(off.sum()), 'without ink'); assert 0 < off.sum() < len(off)
    return dict(face=tree(points(face)), hero=tree(points(hero)), off=off)

def live_face(face, KIT, WHO, target):
    """A copy of the face mesh with three shapes: whole expressions added up from the kit's parts, simplified together with them."""
    o = face.copy(); o.data = face.data.copy(); o.name = 'live'; bpy.context.scene.collection.objects.link(o)
    m = o.matrix_world.copy(); o.parent = None; o.matrix_world = m
    for x in list(o.modifiers): o.modifiers.remove(x)
    kb = o.data.shape_keys.key_blocks; n = len(o.data.vertices); get = lambda k: np.array([d.co for d in kb[k].data])
    base = get('Basis'); want = {}; data = kit_data(KIT, WHO)['EXPRESSIONS']
    for game, kit in EXPRESSIONS.items():
        d = np.zeros((n, 3))
        for k, v in data[kit].items():
            for name in ([k + '_L', k + '_R'] if k == 'brow_up' else [] if k == 'lids' else [k]): d += v * (get(name) - base)
        want[game] = d
    if o.data.shape_keys.animation_data: o.data.shape_keys.animation_data_clear()
    o.shape_key_clear()
    before = tris(o)
    if before > target:
        # One simplification for all: the shapes travel along as numbers on the points, so an edge that goes, goes in every shape.
        for game, d in want.items(): o.data.attributes.new(game, 'FLOAT_VECTOR', 'POINT').data.foreach_set('vector', d.ravel())
        g = o.vertex_groups.new(name='_keep'); move = np.max([np.linalg.norm(d, axis=1) for d in want.values()], axis=0); a = np.array([float(x.value) for x in o.data.attributes[NOINK].data])
        for i in range(n): g.add([i], float(min(1, .15 + move[i] / .012 + .5 * a[i])), 'REPLACE')           # what moves, and the eyes, keep their detail
        md = o.modifiers.new('dec', 'DECIMATE'); md.ratio = target / before; md.vertex_group = '_keep'; md.invert_vertex_group = True; md.vertex_group_factor = 3; md.use_collapse_triangulate = True
        with bpy.context.temp_override(object=o, active_object=o, selected_objects=[o]): bpy.ops.object.modifier_apply(modifier='dec')
        o.vertex_groups.remove(o.vertex_groups['_keep']); k = len(o.data.vertices)
        for game in want:
            b = np.empty(k * 3); o.data.attributes[game].data.foreach_get('vector', b); want[game] = b.reshape(-1, 3)
        for game in want: o.data.attributes.remove(o.data.attributes[game])
    P = np.array([v.co for v in o.data.vertices]); o.shape_key_add(name='Basis', from_mix=False)
    for game, d in want.items():
        s = o.shape_key_add(name=game, from_mix=False); s.data.foreach_set('co', (P + d).ravel()); s.value = 0
    log('moving face', before, 'to', tris(o), 'triangles; furthest a point moves, mm', {g: round(float(np.linalg.norm(d, axis=1).max()) * 1000, 1) for g, d in want.items()}); return o

def parts_of(ob):
    """Loose parts of a mesh whose seams are split: points at one place count as one."""
    key = {}; P = points(ob); same = [key.setdefault(tuple(round(c * 1e5) for c in p), i) for i, p in enumerate(P)]; up = list(range(len(P)))
    def f(i):
        while up[i] != i: up[i] = up[up[i]]; i = up[i]
        return i
    for p in ob.data.polygons:
        v = [f(same[i]) for i in p.vertices]
        for x in v[1:]: up[f(x)] = f(v[0])
    return np.array([f(same[i]) for i in range(len(P))]), P

def without_face(ob, fp):
    """Takes the painted head, eyes, brows and beard out: every loose part that lies nearer to the moving face than to the rest."""
    import bmesh
    part, P = parts_of(ob); df = np.array([fp['face'].find(p)[2] for p in P]); dh = np.array([fp['hero'].find(p)[2] for p in P]); gone = set(); rows = []
    head = {g.index for g in ob.vertex_groups if g.name in ('head', 'Head') or g.name.startswith(('Beard', 'Stache'))}
    on = np.array([sum(g.weight for g in v.groups if g.group in head) for v in ob.data.vertices])
    for k in np.unique(part):
        i = part == k
        if on[i].mean() < .5: continue
        rows.append((int(i.sum()), round(1000 * float(np.median(df[i])), 1), round(1000 * float(np.median(dh[i])), 1)))
        if np.median(df[i]) < np.median(dh[i]): gone.add(k)
    before = tris(ob); bm = bmesh.new(); bm.from_mesh(ob.data); bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if part[v.index] in gone], context='VERTS'); bm.to_mesh(ob.data); bm.free()
    log('painted face out:', before, 'to', tris(ob), 'triangles; head parts (points, mm to face, mm to rest)', rows); return ob

def mark_ink(ob, fp, within=.012):
    """The kit's no-ink rule on the painted face: a point is unlined when the nearest point of the moving face is, and it lies on it."""
    v = []
    for p in points(ob): _, i, d = fp['face'].find(p); v.append(1. if fp['off'][i] and d < within and fp['hero'].find(p)[2] > d else 0.)
    a = ob.data.attributes.get(NOINK) or ob.data.attributes.new(NOINK, 'FLOAT', 'POINT'); a.data.foreach_set('value', v); log(ob.name, 'points without ink', int(sum(v)))

def swing(KIT, WHO, P, R, PAR, RENAME, loop, wind, floor=None):
    """Beard, hair, scarf, tabard, bags and shoulder armour of a clip that came from the old fighter, on the kit's own springs
    (shared/jiggle.py, unchanged). Writes the turned bones into P; returns the widest swing in degrees per bone."""
    g = kit_data(KIT, WHO); S = g['HEIGHT_M'] / 1106.; OLD = {v: k for k, v in RENAME.items()}
    mesh, rig = types.ModuleType('mesh'), types.ModuleType('rig'); mesh.S = S; mesh.C = {'JIGGLE': {k: {a: b for a, b in j.items() if a != 'jaw'} for k, j in g['JIGGLE'].items()}}
    about = lambda p, M: Matrix.Translation(p) @ M @ Matrix.Translation(-p)
    rig.euler = lambda r: Matrix.Rotation(math.radians(r[2]), 4, 'Z') @ Matrix.Rotation(math.radians(r[1]), 4, 'Y') @ Matrix.Rotation(math.radians(r[0]), 4, 'X'); rig.about = about
    sys.modules['mesh'], sys.modules['rig'] = mesh, rig; sys.modules.pop('jiggle', None); keep = sys.path[:], sys.dont_write_bytecode; sys.path.insert(0, KIT + '/shared'); sys.dont_write_bytecode = True
    try: import jiggle
    finally: sys.path[:], sys.dont_write_bytecode = keep
    kit = lambda n: OLD.get(n, n); px = np.diag([1 / S, 1 / S, 1 / S, 1.]); m_ = np.diag([S, S, S, 1.]); n = len(P['hips'])
    D = {kit(b): px @ (P[b] @ np.linalg.inv(R[b])) @ m_ for b in R}                                                  # each bone's move from rest, in the kit's pixels
    class Solver: par = {kit(b): kit(p) if p else None for b, p in PAR.items()}; head = {kit(b): R[b][:3, 3] / S for b in R}; solve = staticmethod(lambda F: {b: D[b][F['i']] for b in D})
    F = [{'i': i} for i in range(n)]; out = jiggle.run(Solver, F, loop, flow=np.full(n, float(wind)))
    if floor:
        W, body = floor; k_ = [b for b in R if kit(b) in mesh.C['JIGGLE']]; T = {b: P[b].copy() for b in k_}; turn(P, R, PAR, F, k_, kit, jiggle, Solver, px, m_, np.ones(n)); low = np.array([skin(W, P, R, i)[body, 2].min() for i in range(n)])
        for b in k_: P[b][:] = T[b]
        free = (low > -.012).astype(float); free = np.array([free[max(0, i - 8):i + 9].min() for i in range(n)]); share = np.array([free[max(0, i - 6):i + 7].mean() for i in range(n)])
    else: share = np.ones(n)
    turn(P, R, PAR, F, [b for b in R if kit(b) in mesh.C['JIGGLE']], kit, jiggle, Solver, px, m_, share)
    return out

def turn(P, R, PAR, F, names, kit, jiggle, Solver, px, m_, share):
    hangs = {k for k, j in jiggle.C['JIGGLE'].items() if j.get('hang')}      # a pendulum hangs down on the ground too
    for b in names:                                                           # parents first: R is in skeleton order
        k = kit(b); par = PAR[b]
        for i in range(len(F)):
            T = P[par][i] @ np.linalg.inv(R[par]); A = m_ @ jiggle.local(Solver.head[k], np.array(F[i]['jig'][k]) * (1 if k in hangs else share[i])) @ px; P[b][i] = T @ A @ R[b]

def ink_off(ob, col):
    """Vertex code 3: lit and painted like the rest, no ink outline (CMToonCommon.hlsl, CMToonOutlineMask)."""
    a = ob.data.attributes.get(NOINK)
    if not a: return
    off = [float(d.value) > .5 for d in a.data]; n = 0
    for p in ob.data.polygons:
        if sum(off[v] for v in p.vertices) * 2 > len(p.vertices):
            n += 1
            for l in p.loop_indices: col.data[l].color_srgb = (1, 1, 1, 3 / 8)
    ob.data.attributes.remove(ob.data.attributes[NOINK]); log(ob.name, 'polygons without ink', n, 'of', len(ob.data.polygons))

def shape_points(ob):
    kb = ob.data.shape_keys.key_blocks; b = np.array([ob.matrix_world @ d.co for d in kb[0].data]); return b, {k.name: np.array([ob.matrix_world @ d.co for d in k.data]) - b for k in kb[1:]}

def shape_check(name, want):
    """After the round trip: every point of every shape against the points that went in, in mm."""
    b, w = want; b2, g = shape_points(bpy.data.objects[name]); assert set(g) == set(w), (set(g), set(w)); worst = float(np.abs(b - b2).max())
    for k in w: worst = max(worst, float(np.abs(w[k] - g[k]).max()))
    return round(1000 * worst, 3)
