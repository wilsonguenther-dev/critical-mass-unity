"""The Healer's leaf wings: how they move in the clips that come from an older fighter, and how they stay on the distance models.
Her own clips (idle, run, attack, hit, carry, mend) have wing keys from the kit. So have the five falls and heavy
hits, which the kit made whole (healer_falls_v3.blend: she is lifted where she rolls over her wings). Everything else is made here, with the kit's own four angles:
sw = swept back, ra = tips raised, to = top leaf opened upwards, lo = low leaf opened downwards, in degrees from the drawing."""
import bpy, bmesh
import numpy as np

NAMES = ('Wing', 'WingTop', 'WingLow')                                      # WingTop and WingLow hang on Wing and turn about the same point
FOLD, RUN, WIDE = (50, -4, -27, -32), (34, -7, -12, -14), (-11, 2, -3, 14)
AMP, LATE = (3.2, 1.8, 1.6, 1.8), (0, 0, .12, .18)                         # the breath of the idle, and how much later each leaf follows

def wave(n, beats, base, amp=AMP, late=LATE):
    t = np.arange(n) / max(1, n - 1); return np.stack([b + a * np.sin(2 * np.pi * (beats * t - p)) for b, a, p in zip(base, amp, late)], 1)
REST = tuple(wave(120, 1, (0, 0, 0, 0))[0])                                  # where every one-shot starts and ends: the first frame of the idle

def keys(n, *K):
    """Eased from key to key; a key is (share of the clip, pose)."""
    t = np.arange(n) / max(1, n - 1); out = np.zeros((n, 4)); K = sorted(K)
    for (a, p), (b, q) in zip(K, K[1:]):
        on = (t >= a) & (t <= b); s = np.clip((t[on] - a) / (b - a), 0, 1); s = (s * s * (3 - 2 * s))[:, None]; out[on] = np.array(p) * (1 - s) + np.array(q) * s
    return out

def pose_of(name, n):
    mid = lambda a, k: tuple(k * x for x in a)
    if name in ('Walk', 'WalkBack', 'StrafeL', 'StrafeR'): return wave(n, 2, mid(RUN, .5), (2.6, 2.6, 1.8, 1.8), (.30, .20, .34, .40))     # half as far back as in the run, one small beat a step
    if name == 'JumpStart': return keys(n, (0, REST), (.45, (24, -9, -9, -9)), (1, WIDE))
    if name == 'JumpAir': return wave(n, 1, WIDE, (4, 3, 2, 2), (0, 0, 0, 0))
    if name == 'JumpLand': return keys(n, (0, WIDE), (.35, (17, -9, -7, -7)), (.65, (-4, 4, 3, 2)), (1, REST))
    if name == 'Cheer': return keys(n, (0, REST), (.12, (22, -6, -12, -12)), (.28, WIDE), (.42, (10, -5, -6, 2)), (.56, WIDE), (.70, (10, -5, -6, 2)), (.84, WIDE), (1, REST))
    if name in ('UseItem', 'Cast', 'Throw'): return keys(n, (0, REST), (.25, (-9, 9, 5, 2)), (.45, (17, -9, -7, -7)), (.65, (-4, 4, 3, 2)), (1, REST))
    if name == 'PickUp': return keys(n, (0, REST), (.45, mid(FOLD, .7)), (1, REST))
    if name in ('Gather', 'SitIdle'): return wave(n, 1, mid(FOLD, .7 if name == 'Gather' else .45), (2.5, 1.8, 1.4, 1.4), (0, 0, 0, 0))
    if name == 'SitDown': return keys(n, (0, REST), (.5, mid(FOLD, .8)), (1, mid(FOLD, .45)))
    raise KeyError(name)

def about(ax, deg):
    a = np.asarray(ax, float); a = a / np.linalg.norm(a); t = np.radians(np.asarray(deg, float))[..., None, None]; K = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]])
    return np.eye(3) + np.sin(t) * K + (1 - np.cos(t)) * (K @ K)

def turns(Q, sweep=.29):
    """Frames x 4 angles to {bone: frames x 3 x 3}, each a turn about the hinge in the model's own axes, against its parent bone."""
    n = (-sweep, 1, 0); L = dict(Wing=about((0, 0, 1), Q[:, 0]) @ about((0, 1, 0), -Q[:, 1]), WingTop=about(n, -Q[:, 2]), WingLow=about(n, Q[:, 3])); m = np.diag([-1., 1, 1])
    return {**{b + '.L': r for b, r in L.items()}, **{b + '.R': m @ r @ m for b, r in L.items()}}

def pose(P, R, PAR, name, pair=None):
    """Writes the six wing bones of clip `name` into P (parents first); or of a pair of angle tables, left and right."""
    n = len(P['hips']); T = turns(pose_of(name, n)) if pair is None else {b: v for s, Q in zip(('.L', '.R'), pair) for b, v in turns(Q).items() if b.endswith(s)}
    for s in ('.L', '.R'):
        for b in NAMES:
            b += s; h = R[b][:3, 3]; A = np.tile(np.eye(4), (n, 1, 1)); A[:, :3, :3] = T[b]; A[:, :3, 3] = h - np.einsum('kij,j->ki', T[b], h)
            P[b][:] = P[PAR[b]] @ np.linalg.inv(R[PAR[b]]) @ A @ R[b]

def split(ob):
    """Takes the leaves off `ob` and gives them back as a mesh of their own: simplifying the body, or wrapping it in one skin for
    the shadow, would eat a leaf that is a few millimetres thick."""
    leaves = ob.copy(); leaves.data = ob.data.copy(); leaves.name = leaves.data.name = 'leaves'; bpy.context.scene.collection.objects.link(leaves)
    g = {ob.vertex_groups[b + s].index for b in NAMES for s in ('.L', '.R')}; mine = [any(x.group in g and x.weight > .5 for x in v.groups) for v in ob.data.vertices]
    for o, keep in ((ob, False), (leaves, True)):
        bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[v for v in bm.verts if mine[v.index] != keep], context='VERTS')
        if keep: bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-5)       # closed again, so that simplifying does not tear it
        bm.to_mesh(o.data); bm.free()
    assert len(leaves.data.polygons) and len(ob.data.polygons); return leaves
