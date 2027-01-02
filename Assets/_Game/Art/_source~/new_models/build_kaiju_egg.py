"""The painted kaiju's egg for the game:
  blender -b --factory-startup -P build_kaiju_egg.py -- EGG_MATCH_BLEND CORRUPT_PNG SCRATCH_DIR ASSETS_GAME_DIR FINE_NPZ
Out: Art/Kaiju/Egg/Kaiju_Egg_Painted.fbx, a report, and three pictures in Art/Kaiju/Egg/Resources/KaijuEgg (as build_kaiju_adult.py).
Base and Glow are 1024: FINE_NPZ is made by fine_kaiju_pictures.py with the stage egg and the old side 512 (build_kaiju_adult.py says where its PAINTER_DIR is).
The clips are the artist's own up to the moment a piece of shell lets go. The artist's pieces then land on one flat floor; in the game
the egg stands on the shrine's pedestal, 1.5 m over the ground, so from there on they fall again here, with the same push and spin,
on to the shrine as it is built (cm_shrine_core.fbx). The glowing heart's change of size is not in the clips: ShrineEgg.cs does it."""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
from mathutils.bvhtree import BVHTree
SRC, CORRUPT, OUT, GAME, FINE = sys.argv[sys.argv.index('--') + 1:][:5]; NAME = 'Kaiju_Egg_Painted'
LIFT = 1.54            # the egg's foot over the ground (EggStory.Lift + the placement's 1.45)
FACING = math.radians(-45)    # game yaw 45: the file's front (-Y here) looks at the match camera (EggStory.YawDeg)
QUARTER = Matrix.Rotation(math.radians(-90), 4, 'Z')   # the game turns the shrine's arch a quarter round the egg (ClearFloor.QuarterTurn)
G = 9.81 / 900; SUB = 4; REACH = .90   # metres a frame a frame; how far out the puddle and the rubble may lie (the pedestal ends at about 0.95)

# ---- the shrine under it, as heights over the egg's foot
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f'{GAME}/Art/Bases/cm_shrine_core.fbx'); bpy.context.view_layer.update()
o = [x for x in bpy.data.objects if x.type == 'MESH'][0]; tree = BVHTree.FromPolygons([QUARTER @ o.matrix_world @ v.co for v in o.data.vertices], [tuple(p.vertices) for p in o.data.polygons])
c, s = math.cos(FACING), math.sin(FACING); SPIN = np.array([[c, -s, 0], [s, c, 0], [0, 0, 1.]])
def drop(p):
    """Heights over the ground under points of the file's own frame."""
    r = []
    for q in p @ SPIN.T:
        d = tree.ray_cast(Vector((q[0], q[1], q[2] + LIFT + .1)), Vector((0, 0, -1))); r.append(max(0., d[0].z) if d[0] is not None else 0.)
    return np.array(r)
def into(p):
    """The deepest of these points inside the shrine or the ground: how far, and which way is out (the file's own frame)."""
    deep, way = 0., None
    for q in p @ SPIN.T + [0, 0, LIFT]:
        if -q[2] > deep: deep, way = -q[2], np.array([0, 0, 1.])
        near = tree.find_nearest(Vector(q), .3)
        if near[0] is not None:
            k = (near[0] - Vector(q)).dot(near[1])
            if k > deep and k > .8 * near[3]: deep, way = k, np.array(near[1])
    return deep, (None if way is None else way @ SPIN)
log('shrine heights over the ground', {r: round(float(np.median([drop(np.array([[r * math.cos(a), r * math.sin(a), .3]]))[0] for a in np.linspace(0, 6.28, 24)])), 2) for r in (.3, .8, 1.2, 2., 3., 4.)})

# ---- the artist's egg
bpy.ops.wm.open_mainfile(filepath=SRC); sc = bpy.context.scene; FPS = sc.render.fps
arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]; body = max((o for o in bpy.data.objects if o.type == 'MESH'), key=lambda o: len(o.vertex_groups))
assert arm.matrix_world == Matrix.Identity(4) and FPS == 30 and len(arm.data.bones) == 52
poses = {}
for n in ('Idle', 'Shake', 'Crack1', 'Crack2', 'Crack3', 'Burst'):
    fr = bpy.data.actions[n].frame_range; poses[n] = sample(arm, bpy.data.actions[n], list(range(int(fr[0]), int(fr[1]) + 1)))
arm.animation_data.action = None
for t in list(arm.animation_data.nla_tracks): arm.animation_data.nla_tracks.remove(t)
bpy.ops.object.select_all(action='DESELECT'); arm.hide_set(False); arm.select_set(True); bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='EDIT'); free_bones(arm); bpy.ops.object.mode_set(mode='OBJECT')
arm.name = arm.data.name = 'Rig'; R = rest(arm)
own = [n.image for m in body.data.materials if m and m.use_nodes for n in m.node_tree.nodes if n.type == 'TEX_IMAGE' and n.image]
base, glow = (pixels([i for i in own if k in i.name][0]) for k in ('base', 'glow'))
i = bpy.data.images.load(CORRUPT); i.colorspace_settings.name = 'Non-Color'; corrupt = pixels(i); assert base.shape == glow.shape == corrupt.shape == (512, 512, 3)
fine = np.load(FINE); assert fine['base'].shape == fine['glow'].shape == (1024, 1024, 3) and abs(fine['base'].reshape(512, 2, 512, 2, 3).mean((1, 3)) - base).mean() < .04, 'the fine picture is of another egg'
base, glow = fine['base'], fine['glow']
for m in list(body.modifiers):
    if m.type != 'ARMATURE': body.modifiers.remove(m)
# the puddle and the rubble stay on the pedestal: every loose part of them comes in as a whole
gi = {g.index: g.name for g in body.vertex_groups}; part = [gi[max(v.groups, key=lambda g: g.weight).group] for v in body.data.vertices]
up = list(range(len(part)))
def find(a):
    while up[a] != a: up[a] = up[up[a]]; a = up[a]
    return a
for e in body.data.edges: up[find(e.vertices[0])] = find(e.vertices[1])
loose = {}
for v in body.data.vertices:
    if part[v.index] == 'Root': loose.setdefault(find(v.index), []).append(v.index)
for ids in loose.values():
    P = np.array([body.data.vertices[k].co for k in ids]); mid = P[:, :2].mean(0); far = np.hypot(P[:, 0], P[:, 1]).max()
    if far <= REACH: continue
    if np.hypot(*mid) < .3: P[:, :2] *= REACH / far                                       # the puddle: smaller
    else: P[:, :2] -= mid * (1 - max(0, np.hypot(*mid) - (far - REACH)) / np.hypot(*mid))  # a stone: nearer
    for k, q in zip(ids, P): body.data.vertices[k].co = Vector(q)
log('parts of the nest', len(loose))
lod = copy_mesh(body, NAME); finish_mesh(lod, arm)
W = weights(lod); names, WE, V = W; own_ = np.array(names)[WE.argmax(1)]
col = lod.data.color_attributes['Col'].data
# the heart and the puddle shine by themselves (code 2) and have no ink line; half their light goes, because they are no longer shaded
lit = np.zeros((1024, 1024), bool); lp = {t.index: 0 for t in lod.data.polygons}
puddle = {k for ids in loose.values() if np.hypot(*np.mean([np.array(body.data.vertices[k].co)[:2] for k in ids], 0)) < .3 for k in ids}
for poly, vs, y, x in tri_pixels(lod, 1024):
    if own_[vs[0]] == 'Core' or vs[0] in puddle: lit[y, x] = True; lp[poly] = 1
for p in lod.data.polygons:
    if lp[p.index]:
        for l in p.loop_indices: col[l].color_srgb = (1, 1, 1, 2 / 8)
glow = np.where(lit[..., None], glow * .5, glow)
RES = f'{GAME}/Art/Kaiju/Egg/Resources/KaijuEgg/{NAME}'; none, full = np.zeros((1024, 1024)), lambda n: np.full((n, n), 255.); os.makedirs(os.path.dirname(RES), exist_ok=True)
save_png(RES + '_Base.png', base, none); save_png(RES + '_Glow.png', glow, full(1024)); save_png(RES + '_Corrupt.png', corrupt, full(512))

# ---- the pieces fall on to the shrine
LINE = [('Crack1', 45), ('Crack2', 45), ('Crack3', 45), ('Burst', 61)]; END = 135 + 81          # the burst gets 20 frames more: the way down is longer
def turned(axis, ang):
    x, y, z = axis; k = np.array([[0, -z, y], [z, 0, -x], [-y, x, 0]]); return np.eye(3) + math.sin(ang) * k + (1 - math.cos(ang)) * k @ k
def ease(u): u = min(1, max(0, u)); return u * u * (3 - 2 * u)
def fall(M, p, L, g0, yaw):
    """One piece from the frame it lets go: the artist's push and spin, turned by yaw. Its path, and how it lies in the end."""
    A, x = M[g0, :3, :3].copy(), p[g0].copy(); v = turned((0, 0, 1), yaw) @ (p[g0 + 1] - x); D = M[g0 + 1, :3, :3] @ A.T; ang = math.acos(np.clip((np.trace(D) - 1) / 2, -1, 1))
    ax = np.array([D[2, 1] - D[1, 2], D[0, 2] - D[2, 0], D[1, 0] - D[0, 1]]); ax = ax / (np.linalg.norm(ax) or 1)
    thin = np.linalg.svd(L - L.mean(0), full_matrices=False)[2][2]; path = []; hits = 0
    for f in range(g0, END):
        path.append((A.copy(), x.copy()))
        for _ in range(SUB):
            x = x + v / SUB; v = v - [0, 0, G / SUB]; A = turned(ax, ang / SUB) @ A
            if hits:                                               # it lies down flat
                n = A @ thin; n = n * (1 if n[2] >= 0 else -1); w = np.cross(n, [0, 0, 1]); a = math.asin(min(1, np.linalg.norm(w)))
                if a > 1e-4: A = turned(w / np.linalg.norm(w), a * .12) @ A
            for _ in range(3):
                d, out = into(L @ A.T + x)
                if out is None or f == g0 and d < .05: break
                x = x + out * d; k = v @ out
                if k < 0:
                    side = v - k * out; v = side * (.6 if out[2] > .6 else .9) - (.3 * k if k < -.03 and hits < 4 else 0) * out; ang *= .5; hits += out[2] > .6
    k0 = len(path) - 14; e = path[-1]                              # the last frames ease to a stop
    for k in range(k0, len(path)):
        u = ease((k - k0) / 12); path[k] = (path[k][0], path[k][1] * (1 - u) + e[1] * u)
        if k >= k0 + 12: path[k] = (e[0], e[1])
    q = L @ e[0].T + e[1]; return path, into(q)[0], float((q[:, 2] + LIFT - drop(q)).min())
new = {n: {b: M.copy() for b, M in poses[n].items()} for n in poses}; pad = 20
for b in new['Burst']: new['Burst'][b] = np.concatenate([new['Burst'][b], np.repeat(new['Burst'][b][-1:], pad, 0)])
rep = {'pieces': {}}; rest_at = {}; deep = air = 0; bent = {}
for b in poses['Burst']:
    if b in ('Root', 'Shell', 'Core'): continue
    M = np.concatenate([poses[n][b][:k] for n, k in LINE]); p = M[:, :3, 3]; acc = p[2:] - 2 * p[1:-1] + p[:-2]
    hit = [k for k in range(len(acc)) if np.linalg.norm(acc[k] - [0, 0, -.498 * .021845]) < 2e-4]; g0 = hit[0]
    if g0 > 141: rest_at[b] = p[-1]; continue                      # the foot of the shell: it only slumps where it stands
    L = (V[own_ == b] - R[b][:3, 3]) @ R[b][:3, :3]                # the piece in its own bone's frame
    for yaw in (0, 20, -20, 40, -40, 60, -60, 80, -80):                # the first way that does not leave it up on the arch
        path, under, over = fall(M, p, L, g0, math.radians(yaw)); e = path[-1]
        if e[1][2] < .5 and over < .05: break
    else: raise AssertionError(b)
    if yaw: bent[b] = yaw
    deep = max(deep, under); air = max(air, over); rest_at[b] = e[1]
    for f, (A_, x_) in enumerate(path, g0):
        n, k = ('Crack2', f - 45) if f <= 90 else ('Crack3', f - 90) if f <= 135 else ('Burst', f - 135)
        spots = [(n, k)] + ([('Crack3', 0)] if f == 90 else [('Burst', 0)] if f == 135 else [])
        for n, k in spots: new[n][b][k, :3, :3] = A_; new[n][b][k, :3, 3] = x_
# whatever let go in an earlier clip also has its later clips written above; check that no piece jumps where one clip hands over
jump = max(np.linalg.norm(new[a][b][-1][:3, 3] - new[n][b][0][:3, 3]) for a, n in (('Crack1', 'Crack2'), ('Crack2', 'Crack3'), ('Crack3', 'Burst')) for b in new['Burst'])
r = {b: float(np.hypot(*q[:2])) for b, q in rest_at.items()}
rep['pieces'] = dict(all=len(rest_at), turned_off_the_arch=bent, on_the_pedestal=sum(q[2] > -.4 for q in rest_at.values()), furthest_m=round(max(r.values()), 2), in_the_ground_mm=round(1000 * deep), over_the_ground_mm=round(1000 * air), jump_between_clips_mm=round(1000 * jump, 2),
                     stay=sorted(b for b, q in rest_at.items() if q[2] > -.4), heights_over_the_ground=sorted({round(float(q[2]) + LIFT, 1) for q in rest_at.values()}))
log(rep['pieces']); poses = new; assert jump < .02, jump

for o in (lod,): o.data.materials.clear(); o.data.materials.append(bpy.data.materials.get(NAME) or bpy.data.materials.new(NAME))
for o in [o for o in bpy.data.objects if o not in (arm, lod)]: bpy.data.objects.remove(o)
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
rep['triangles'], rep['points'], rep['bones'] = tris(lod), len(lod.data.vertices), len(arm.data.bones)
clips = {n: write_action(arm, n, P) for n, P in poses.items()}
rep['written_mm'] = written(arm, clips, poses, W, R); assert rep['written_mm'] < .5, rep
bpy.ops.wm.save_as_mainfile(filepath=f'{OUT}/{NAME}_game.blend', compress=True)
path = f'{GAME}/Art/Kaiju/Egg/{NAME}.fbx'; export(path, arm, [lod], clips)
rep['round_trip'] = round_trip(path, FPS, poses, W, R, [NAME]); rep['bytes'] = os.path.getsize(path)
json.dump(rep, open(f'{os.path.dirname(os.path.abspath(__file__))}/{NAME}_report.json', 'w'), indent=1, default=float); log(json.dumps(rep, default=float))
assert rep['round_trip']['worst_mm'] < 3, 'round trip'
log('DONE')
