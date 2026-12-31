"""The new Miner for the game: blender -b --factory-startup -P build_miner.py -- KIT_OUT_DIR SCRATCH_DIR ASSETS_GAME_DIR
In: miner_v4.blend (skeleton and clips), miner_match_v4.glb (the 4,398 triangle mesh). Out: Art/MinerNew/MinerNew.fbx and a report.
Bones and clips get the names the game's animator asks for. Clips the new set does not have are the old Miner's, moved to the
new skeleton (rotations carried over in world space, hips scaled, feet put on the floor)."""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
KIT, OUT, GAME = sys.argv[sys.argv.index('--') + 1:][:3]
FPS = 60
SIDE = {'.L': '.l', '.R': '.r'}
RENAME = {'Hips': 'hips', 'Spine': 'spine', 'Chest': 'chest', 'Neck': 'neck', 'Head': 'head'}
for a, b in SIDE.items():
    RENAME.update({'UpperArm' + a: 'upperarm' + b, 'LowerArm' + a: 'lowerarm' + b, 'Hand' + a: 'hand' + b, 'Tool' + a: 'handslot' + b,
                   'UpperLeg' + a: 'upperleg' + b, 'LowerLeg' + a: 'lowerleg' + b, 'Foot' + a: 'foot' + b, 'Toe' + a: 'toes' + b})
DROP = [n + s for n in ('Eye', 'LidUp', 'LidLow') for s in SIDE]           # the match mesh has a painted face
OWN = {'Idle': 'Idle', 'IdleLook': 'IdleLook', 'Run': 'Run', 'Carry': 'Carry', 'Hit': 'Hit', 'Attack2HChop': 'Chop'}   # game name: kit name
LOCO = ['Walk', 'WalkBack', 'StrafeL', 'StrafeR']
AIR = ['JumpStart', 'JumpAir', 'JumpLand']
FROM_OLD = LOCO + AIR + ['KnockDown', 'GetUp', 'HitHeavy', 'Death', 'DeathB', 'Cheer', 'UseItem', 'Cast', 'Throw', 'PickUp', 'Gather', 'SitDown', 'SitIdle']
RUN_PLANT = 0.2031                                                          # clip_facts.json: where every run has its left foot planted

bpy.ops.wm.open_mainfile(filepath=KIT + '/miner_v4.blend')
sc = bpy.context.scene; sc.render.fps = FPS; sc.render.fps_base = 1
arm = bpy.data.objects['MinerRig']; kit_acts = {a.name: a for a in bpy.data.actions}
for o in [o for o in bpy.data.objects if o.type == 'MESH']: bpy.data.objects.remove(o)
had = set(bpy.data.objects)
bpy.ops.import_scene.gltf(filepath=KIT + '/miner_match_v4.glb', disable_bone_shape=True)
sc.render.fps = FPS
new = [o for o in bpy.data.objects if o not in had]; garm = [o for o in new if o.type == 'ARMATURE'][0]
d = max((garm.matrix_world @ garm.data.bones[b.name].head_local - arm.matrix_world @ b.head_local).length for b in arm.data.bones if b.name in garm.data.bones)
log('glb joints against blend joints, mm', round(d * 1000, 3)); assert d < .0005
body, tool = [next(o for o in new if o.type == 'MESH' and o.name.startswith(n)) for n in ('Miner', 'PickHammer')]
for o in (body, tool):
    m = o.matrix_world.copy(); o.parent = None; o.matrix_world = m
    for x in list(o.modifiers): o.modifiers.remove(x)
for o in new:
    if o not in (body, tool): bpy.data.objects.remove(o)
for a in list(bpy.data.actions):
    if a not in kit_acts.values(): bpy.data.actions.remove(a)
assert arm.matrix_world == Matrix.Identity(4)
for o in (body, tool):
    used = {o.vertex_groups[g.group].name for v in o.data.vertices for g in v.groups if g.weight > 1e-4}
    assert not used & set(DROP), used & set(DROP)

# ---- the kit's own clips, as armature-space poses under the game's names
R0 = rest(arm); own = {}
for game, kit in OWN.items():
    fr = kit_acts[kit].frame_range; own[game] = sample(arm, kit_acts[kit], list(range(int(fr[0]), int(fr[1]) + 1)))
ren = lambda P: {RENAME.get(n, n): v for n, v in P.items() if n not in DROP}
own = {g: ren(P) for g, P in own.items()}; R = ren(R0)
arm.animation_data.action = None
bpy.ops.object.select_all(action='DESELECT'); arm.hide_set(False); arm.select_set(True); bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='EDIT')
for n in DROP: arm.data.edit_bones.remove(arm.data.edit_bones[n])
free_bones(arm)
bpy.ops.object.mode_set(mode='OBJECT')
for b in arm.data.bones: b.name = RENAME.get(b.name, b.name)
for o in (body, tool):
    for g in o.vertex_groups: g.name = RENAME.get(g.name, g.name)
arm.name = arm.data.name = 'Rig'
for c in arm.pose.bones:
    for k in list(c.constraints): c.constraints.remove(k)
PAR = {b.name: b.parent.name if b.parent else None for b in arm.data.bones}; ORDER = [b.name for b in arm.data.bones]
assert all(PAR[n] is None or ORDER.index(PAR[n]) < ORDER.index(n) for n in ORDER)

# ---- one mesh per detail level
bpy.ops.object.select_all(action='DESELECT'); body.select_set(True); tool.select_set(True); bpy.context.view_layer.objects.active = body
lodt, lodb = copy_mesh(tool, 't1', 150), copy_mesh(body, 'b1', 1330)
sht, shb = copy_mesh(tool, 't2', 90), shell(body, 'b2', 690, .03)
def join(a, b, name, deg):
    bpy.ops.object.select_all(action='DESELECT'); a.select_set(True); b.select_set(True); bpy.context.view_layer.objects.active = a
    bpy.ops.object.join(); a.name = a.data.name = name; finish_mesh(a, arm, deg); return a
lod0, lod1, shadow = join(body, tool, 'MinerNew_LOD0', None), join(lodb, lodt, 'MinerNew_LOD1', 55), join(shb, sht, 'MinerNew_Shadow', 60)

# ---- the texture: light painted in, and the team cloth (shirt and scarf, not the trousers) marked in the alpha at 128
imgs = {('glow' if 'emit' in i.name else 'base'): pixels(i) for i in bpy.data.images if i.size[0] == 1024}; assert set(imgs) == {'base', 'glow'}
base, glow = imgs['base'], imgs['glow']; alpha = np.zeros(base.shape[:2]); names_, W_, _ = weights(lod0)
UPPER = [i for i, n in enumerate(names_) if n in ('spine', 'chest', 'neck') or n.startswith(('Shoulder.', 'upperarm', 'ArmHalf'))]
r_, g_, b_ = base[..., 0], base[..., 1], base[..., 2]; navy = (b_ > r_ + .04) & (b_ > g_ + .015) & (base.max(2) < .60)
for _, vs, y, x in tri_pixels(lod0, 1024, 2):
    if W_[list(vs)][:, UPPER].sum(1).mean() > .5 and navy[y, x].mean() > .35: alpha[y[navy[y, x]], x[navy[y, x]]] = 128
# The cloth is painted in the blue the other fighters wear (ArtMapping.MinerAzure, #3E78C6), folds kept: the shader swaps it by brightness.
AZURE = np.array([0x3E, 0x78, 0xC6]) / 255; k_ = np.clip(base.max(2, keepdims=True) / .40, 0, 1.25); base = np.where(alpha[..., None] > 0, np.clip(AZURE * k_, 0, 1), base)
save_png(GAME + '/Art/MinerNew/Resources/MinerNew/MinerNew_Base.png', glow_added(base, glow), alpha)
cloth = base[alpha > 0]; log('team cloth pixels', len(cloth), 'colour 50 and 95 percent', (np.percentile(cloth, 50, 0) * 255).round(), (np.percentile(cloth, 95, 0) * 255).round())
log('glowing polygons', [mark_glow(o, glow, .25) for o in (lod0, lod1, shadow)])
for o in (lod0, lod1, shadow):
    o.data.materials.clear(); o.data.materials.append(bpy.data.materials.get('MinerNew') or bpy.data.materials.new('MinerNew'))
W = weights(lod0); V = W[2]
boots = np.array([sum(W[1][i, j] for j, n in enumerate(W[0]) if n[:4] in ('foot', 'toes')) > .5 for i in range(len(V))])
toolv = np.array([W[1][i, W[0].index('handslot.r')] > .9 for i in range(len(V))])
log('mesh', {o.name: tris(o) for o in (lod0, lod1, shadow)}, 'boot points', int(boots.sum()), 'tool points', int(toolv.sum()))

# ---- the old Miner's clips on the new skeleton
had = set(bpy.data.objects); oa = set(bpy.data.actions)
bpy.ops.import_scene.fbx(filepath=GAME + '/Art/Miner/Miner.fbx', use_anim=False); old = [o for o in bpy.data.objects if o not in had and o.type == 'ARMATURE'][0]
had = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=GAME + '/Art/Miner/Miner_Clips.fbx', use_anim=True)
clipa = [o for o in bpy.data.objects if o not in had and o.type == 'ARMATURE'][0]; OLD_FPS = sc.render.fps / sc.render.fps_base; sc.render.fps = FPS; sc.render.fps_base = 1
old_acts = {a.name.split('|')[-1]: a for a in bpy.data.actions if a not in oa}
RO = rest(old)                                                             # the clip file's own rest is a walking pose: never use it
log('old clips at', OLD_FPS, 'frames a second:', {n: round((a.frame_range[1] - a.frame_range[0]) / OLD_FPS, 3) for n, a in sorted(old_acts.items())})
log('old hips', RO['hips'][:3, 3].round(3), 'new hips', R['hips'][:3, 3].round(3), 'old toe', RO['toes.l'][:3, 3].round(3), 'new toe', R['toes.l'][:3, 3].round(3))
ratio = (R['upperleg.l'][2, 3] - R['toes.l'][2, 3]) / (RO['upperleg.l'][2, 3] - RO['toes.l'][2, 3]); log('leg ratio', round(ratio, 3))
rot = lambda M: Matrix(M[:3, :3].tolist()).to_quaternion()
LIMB = {}
for s in ('.l', '.r'):
    for a, b in (('upperarm', 'lowerarm'), ('lowerarm', 'hand'), ('upperleg', 'lowerleg'), ('lowerleg', 'foot')):
        dn, do = [Vector((X[b + s][:3, 3] - X[a + s][:3, 3]).tolist()).normalized() for X in (R, RO)]
        LIMB[a + s] = dn.rotation_difference(do)
    LIMB['hand' + s] = LIMB['lowerarm' + s]
hold = {n: np.linalg.inv(own['Idle'][PAR[n]][0]) @ own['Idle'][n][0] for n in ORDER if n.startswith(('handslot', 'Index', 'Middle', 'Thumb'))}
def moved(name):
    """Old clip to new poses. D[b] = turn of bone b from its rest, in the fighter's own space."""
    a = old_acts[name]; fr = a.frame_range; n = int(round((fr[1] - fr[0]) / OLD_FPS * FPS)) + 1
    S = sample(clipa, a, [min(fr[1], fr[0] + k * OLD_FPS / FPS) for k in range(n)]); out = {b: np.zeros((n, 4, 4)) for b in ORDER}; lift = np.zeros(n)
    for k in range(n):
        D = {b: rot(S[b][k]) @ rot(RO[b]).inverted() for b in S}
        for b in LIMB: D[b] = D[b] @ LIMB[b]
        D['neck'] = D['chest'].slerp(D['head'], .5)
        for b in ORDER:
            p = PAR[b]
            if b == 'root': M = R[b].copy()
            elif b in hold: M = out[p][k] @ hold[b]
            else:
                if b in D: q = D[b]
                elif b.startswith('ShoulderPad'): q = D['chest'].slerp(D['upperarm.l'], .7)
                elif b.startswith('ArmHalf'): q = D['chest'].slerp(D['upperarm' + b[-2:].lower()], .5)
                elif b.startswith('LegHalf'): q = D['hips'].slerp(D['upperleg' + b[-2:].lower()], .5)
                elif b.startswith('Shoulder') or b == 'Pack': q = D['chest']
                elif b in ('Helmet', 'BeardTip'): q = D['head']
                else: q = D['hips']                                        # pouches
                q = q.copy(); D.setdefault(b, q)
                M = np.eye(4); M[:3, :3] = np.array((q @ rot(R[b])).to_matrix())
                if b == 'hips': M[:3, 3] = R[b][:3, 3] + ratio * (S[b][k][:3, 3] - RO[b][:3, 3])
                else: M[:3, 3] = (out[p][k] @ np.linalg.inv(R[p]) @ R[b])[:3, 3]
            out[b][k] = M
        lift[k] = max(0, min(S[t][k][2, 3] - RO[t][2, 3] for t in ('toes.l', 'toes.r', 'foot.l', 'foot.r')))
    low = np.array([skin(W, out, R, k) for k in range(n)]); up = np.zeros(n)
    for k in range(n):
        want = ratio * lift[k] if name in LOCO + AIR else 0
        z = low[k][boots, 2].min() if name in LOCO + AIR else low[k][~toolv, 2].min()
        up[k] = want - z
    if name in LOCO: up[:] = -np.sort(low[:, boots, 2].min(1))[max(1, n // 10)]          # one height for a stride: no bobbing added
    for b in ORDER:
        if b != 'root': out[b][:, 2, 3] += up
    out['_up'] = up
    return out
poses = dict(own); rep = {'moved': {}}
for n in FROM_OLD:
    P = moved(n); up = P.pop('_up'); poses[n] = P; rep['moved'][n] = dict(frames=len(up), lifted_mm=[round(1000 * up.min(), 1), round(1000 * up.max(), 1)])

# ---- planted feet: ground speed, and the left foot planted at the same moment of the cycle as in every other run
def stride(P):
    n = len(P['hips']) - 1; r = {}
    for s in '.l', '.r':
        idx = np.array([W[1][i, W[0].index('toes' + s)] > .5 for i in range(len(V))])
        T = np.array([skin((W[0], W[1][idx], V[idx]), P, R, k) for k in range(n)]); c = T.mean(1); low = T[:, :, 2].min(1)
        down = low < low.min() + .02
        if down.mean() < .12: down = low < low.min() + .06                 # a strafe leaps: count the whole touch
        v = np.roll(c, -1, 0) - c; on = down & np.roll(down, -1)
        ang = np.exp(2j * np.pi * np.arange(n) / n)[down].sum(); plant = (np.angle(ang) / (2 * np.pi)) % 1
        sp = v[on][:, :2].sum(0) / max(1, on.sum()) * FPS
        r[s] = dict(speed=float(np.linalg.norm(sp)), dir=[round(float(x), 2) for x in sp], plant=float(plant), share=round(float(down.mean()), 3), lift=float(low.max() - low.min()))
    return r
n = len(poses['Run']['hips']) - 1; st = stride(poses['Run']); shift = int(round((st['.l']['plant'] - RUN_PLANT) * n)) % n
poses['Run'] = {b: M[(np.arange(n + 1) + shift) % n] for b, M in poses['Run'].items()}
rep['run_shift_frames'] = shift; rep['stride'] = {}
for c in ['Run'] + LOCO:
    s = stride(poses[c]); rep['stride'][c] = dict(seconds=round((len(poses[c]['hips']) - 1) / FPS, 4), speed=round((s['.l']['speed'] + s['.r']['speed']) / 2, 4), left_plant=round(s['.l']['plant'], 4), right_plant=round(s['.r']['plant'], 4), lift=round(max(s['.l']['lift'], s['.r']['lift']), 3), dir=s['.l']['dir'], share=s['.l']['share'])

# ---- where the chop hits: the pick's head furthest forward (Blender -Y) and low
P = poses['Attack2HChop']; tip = []
rest_tool = V[toolv]; hand = R['handslot.r'][:3, 3]; far = np.linalg.norm(rest_tool - hand, axis=1); headv = np.where(toolv)[0][far > far.max() * .75]
for k in range(len(P['hips'])): tip.append(skin((W[0], W[1][headv], V[headv]), P, R, k).mean(0))
tip = np.array(tip); sp = np.linalg.norm(np.diff(tip, axis=0), axis=1) * FPS
rep['chop'] = dict(head_highest_s=round(float(tip[:, 2].argmax() / FPS), 3), head_furthest_forward_s=round(float((-tip[:, 1]).argmax() / FPS), 3), fastest_s=round(float((sp.argmax() + .5) / FPS), 3),
                   head_at_hit=tip[21].round(3).tolist(), head_path=[[round(k / FPS, 3)] + tip[k].round(2).tolist() for k in range(0, len(tip), 3)])
rep['lowest_mm'] = {}
for c, P in poses.items():
    z = [skin(W, P, R, k) for k in range(0, len(P['hips']), 3)]
    rep['lowest_mm'][c] = dict(body=[round(1000 * f(a[~toolv, 2].min() for a in z), 1) for f in (min, max)], tool=round(1000 * min(a[toolv, 2].min() for a in z), 1))
for o in (old, clipa): bpy.data.objects.remove(o)
for o in [o for o in bpy.data.objects if o not in (arm, lod0, lod1, shadow)]: bpy.data.objects.remove(o)
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
clips = {c: write_action(arm, c, P) for c, P in sorted(poses.items())}
rep['written_mm'] = written(arm, clips, poses, W, R); log('written clips against wanted, mm', rep['written_mm']); assert rep['written_mm'] < .5
bpy.ops.wm.save_as_mainfile(filepath=OUT + '/miner_game.blend', compress=True)
path = GAME + '/Art/MinerNew/MinerNew.fbx'; export(path, arm, [lod0, lod1, shadow], clips)
rep['round_trip'] = round_trip(path, FPS, poses, W, R, ['MinerNew_LOD0', 'MinerNew_LOD1', 'MinerNew_Shadow']); rep['bytes'] = os.path.getsize(path)
json.dump(rep, open(os.path.dirname(os.path.abspath(__file__)) + '/miner_report.json', 'w'), indent=1, default=float)
log(json.dumps({k: rep[k] for k in rep if k != 'round_trip'}, default=float)); log(json.dumps(rep['round_trip'], default=float))
assert rep['round_trip']['worst_mm'] < 3, 'round trip'
log('DONE')
