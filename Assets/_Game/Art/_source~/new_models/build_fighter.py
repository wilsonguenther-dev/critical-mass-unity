"""A new fighter for the game: blender -b --factory-startup -P build_fighter.py -- miner|warrior|farmer|demolitionist|builder|healer KIT_DIR SCRATCH_DIR ASSETS_GAME_DIR
In (KIT_DIR = the character kit, only read): the hero .blend (skeleton, clips, the moving face) and the match .glb.
Out: Art/<Name>New/<Name>New.fbx with five meshes on one skeleton, two pictures, and a report.
  _LOD0    the match body with its painted face          _LOD1, _Shadow   the same body, simpler
  _Near    _LOD0 without the painted face                _Face            the face that moves: eyes and lids on bones, three blend shapes
Bones and clips get the names the game's animator asks for. Clips the new set does not have are the old fighter's, moved to the
new skeleton (rotations carried over in world space, hips scaled, feet put on the floor), with beard, hair and cloth swung by the
kit's own springs."""
import sys, os, math, json; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
from faces import *
import wings, healer_swing
WHO, KIT, OUT, GAME = sys.argv[sys.argv.index('--') + 1:][:4]
CFG = {
 'miner': dict(name='Miner', tool='PickHammer', old='Art/Miner/Miner.fbx', old_clips='Art/Miner/Miner_Clips.fbx', attack='Attack2HChop', block=[], face_tris=4000,
               lod=dict(body1=1330, tool1=150, body2=690, tool2=90, voxel=.03), repaint='#3E78C6', strafe_arms=1.),
 'warrior': dict(name='Warrior', tool='CleaverAndShield', old='Art/Characters/Warrior.fbx', old_clips='Art/Characters/Warrior_Clips.fbx', attack='AttackSlice',
               block=['Block', 'Blocking', 'BlockHit'], lod=dict(body1=1260, tool1=220, body2=620, tool2=150, voxel=.03), repaint=None, strafe_arms=1.),
 # The old Farmer's legs were half as long: her walk hopped 16 cm on these. The old fighters all play one set of clips, so hers come from the
 # Warrior's file, whose legs are the right length. staff: clips in which the staff arm stays in her stance and the other one works.
 # her tank is lime on both teams and keeps its ink line: it is half her back, and the line is what says whose she is from above
 'farmer': dict(name='Farmer', tool='SeedStaff', old='Art/Characters/Warrior.fbx', old_clips='Art/Characters/Warrior_Clips.fbx', attack='Attack2HSlice', hit=.29,
               block=[], face_tris=3000, lod=dict(body1=1250, tool1=230, body2=620, tool2=160, voxel=.03), repaint=None, lined='Pack', cloth=1.2, strafe_arms=1., walk_carry=True,
               staff=['PickUp', 'Gather', 'UseItem']),
 # the kit calls her the Demolitionist, the game's class is Demolitions
 'demolitionist': dict(name='Demolitionist', game='Demolitions', tool='PryBar', old='Art/Demolitions/Demolitions.fbx', old_clips='Art/Demolitions/Demolitions_Clips.fbx', attack='Attack', hit=.24,
               block=[], face_tris=3200, lod=dict(body1=1390, tool1=90, body2=710, tool2=70, voxel=.03), repaint=None, cloth=1.4, walk_carry=True),
 # the stone in his mallet is lime on both teams; the cap band, cuffs, straps, apron edge, ladder ties and mallet wrap are the team's
 # his old strafe drops a foot 14 cm through the floor for a frame and his old jump starts 5 cm up: his clips come from the Warrior's file too
 'builder': dict(name='Builder', tool='Mallet', old='Art/Characters/Warrior.fbx', old_clips='Art/Characters/Warrior_Clips.fbx', attack='Attack', hit=.46,
               block=[], face_tris=3200, lod=dict(body1=1310, tool1=170, body2=670, tool2=110, voxel=.03), repaint=None, cloth=1.4, own_glow=True),
 # her lantern hangs from her LEFT fist on two bones of its own (hang): a pendulum, so it hangs straight down in every clip, and lies down where the ground is too close.
 # sweep: her attack is made in healer_swing.py, not taken from the kit, whose flick moved the lantern 0.2 m into the hit.
 # its cream light and the lime gems are the same on both teams. staff_arm: which arm keeps her stance in the staff clips. Mend: her own clip, for every heal
 # whole: clips the kit made for her from the older fighter's, body, cloth, lantern and wings, taken as they are
 # her leaf wings (six bones, wings.py) are kept apart on the distance models: from above they are what says who she is
 'healer': dict(name='Healer', tool='Lantern', old='Art/Characters/Warrior.fbx', old_clips='Art/Characters/Warrior_Clips.fbx', attack='Attack', hit=.19, sweep=True, more=['Mend'],
               block=[], face_tris=3200, lod=dict(body1=1310, tool1=150, body2=680, tool2=90, voxel=.03, wings1=120, wings2=84), repaint=None, cloth=1.2, own_glow=True, strafe_arms=1., lift=dict(StrafeL=38), wings=True, whole=('v3/healer_falls_v3.blend', ['KnockDown', 'GetUp', 'Death', 'DeathB', 'HitHeavy']), hang=['ToolRing', 'ToolLantern'],
               staff=['PickUp', 'Gather', 'UseItem', 'Cast', 'Throw'], staff_arm='.l')}[WHO]
CFG['version'] = json.load(open(os.path.dirname(os.path.abspath(__file__)) + '/versions.json'))[WHO]      # which of the kit's files: put_in.py sets it
LATER = WHO not in ('miner', 'warrior')                                       # those two stay as they were approved, to the byte
NAME, NEW, SRC = CFG['name'], CFG.get('game', CFG['name']) + 'New', f'{KIT}/characters/{WHO}/out'
FPS = 60
SIDE = {'.L': '.l', '.R': '.r'}
RENAME = {'Hips': 'hips', 'Spine': 'spine', 'Chest': 'chest', 'Neck': 'neck', 'Head': 'head'}
for a, b in SIDE.items():
    RENAME.update({'UpperArm' + a: 'upperarm' + b, 'LowerArm' + a: 'lowerarm' + b, 'Hand' + a: 'hand' + b, 'Tool' + a: 'handslot' + b,
                   'UpperLeg' + a: 'upperleg' + b, 'LowerLeg' + a: 'lowerleg' + b, 'Foot' + a: 'foot' + b, 'Toe' + a: 'toes' + b})
EYES = [n + s for n in ('Eye', 'LidUp', 'LidLow') for s in SIDE]           # only the moving face uses them; the game turns them, so every clip holds them still
OWN = {'Idle': 'Idle', 'IdleLook': 'IdleLook', 'Run': 'Run', 'RunBack': 'RunBack', 'Carry': 'Carry', 'Hit': 'Hit', CFG['attack']: 'Chop', **{c: c for c in CFG.get('more', [])}}   # game name: kit name
LOCO = ['Walk', 'WalkBack', 'StrafeL', 'StrafeR']
AIR = ['JumpStart', 'JumpAir', 'JumpLand']
FROM_OLD = LOCO + AIR + CFG['block'] + ['KnockDown', 'GetUp', 'HitHeavy', 'Death', 'DeathB', 'Cheer', 'UseItem', 'Cast', 'Throw', 'PickUp', 'Gather', 'SitDown', 'SitIdle']
RUN_PLANT = 0.2031                                                          # clip_facts.json: where every run has its left foot planted

bpy.ops.wm.open_mainfile(filepath=f'{SRC}/{WHO}_{CFG["version"]}.blend')
sc = bpy.context.scene; sc.render.fps = FPS; sc.render.fps_base = 1
arm = bpy.data.objects[NAME + 'Rig']; kit_acts = {a.name: a for a in bpy.data.actions}
face, hero = bpy.data.objects[NAME + 'Face'], bpy.data.objects[NAME]
face_part = face_points(face, hero)                                         # where the moving face is, and which of its points carry no ink
live = live_face(face, KIT, WHO, CFG.get('face_tris', 2900))                # simplified, with the three expressions as its only shapes
face_imgs = [pixels(next(i for i in bpy.data.images if i.name == f'{WHO}_face_{k}')) for k in ('base', 'emit')]
for o in [o for o in bpy.data.objects if o.type == 'MESH' and o != live]: bpy.data.objects.remove(o)
had = set(bpy.data.objects)
bpy.ops.import_scene.gltf(filepath=f'{SRC}/{WHO}_match_{CFG["version"]}.glb', disable_bone_shape=True)
sc.render.fps = FPS
new = [o for o in bpy.data.objects if o not in had]; garm = [o for o in new if o.type == 'ARMATURE'][0]
d = max((garm.matrix_world @ garm.data.bones[b.name].head_local - arm.matrix_world @ b.head_local).length for b in arm.data.bones if b.name in garm.data.bones)
log('glb joints against blend joints, mm', round(d * 1000, 3)); assert d < .0005
body, tool = [next(o for o in new if o.type == 'MESH' and o.name.startswith(n)) for n in (NAME, CFG['tool'])]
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
    assert not used & set(EYES), used & set(EYES)

# ---- the kit's own clips, as armature-space poses under the game's names
R0 = rest(arm); own = {}
for game, kit in OWN.items():
    fr = kit_acts[kit].frame_range; frames = list(range(int(fr[0]), int(fr[1]) + 1))
    own[game] = sample(arm, kit_acts[kit], frames)
given = {}
if 'whole' in CFG:
    with bpy.data.libraries.load(f'{KIT}/characters/{WHO}/{CFG["whole"][0]}') as (_, to): to.actions = list(CFG['whole'][1])
    for n, a in zip(CFG['whole'][1], to.actions):
        fr = a.frame_range; given[n] = sample(arm, a, list(range(int(fr[0]), int(fr[1]) + 1)))
    arm.animation_data.action = None
    for a in to.actions: bpy.data.actions.remove(a)
ren = lambda P: {RENAME.get(n, n): v for n, v in P.items()}
own, given = [{g: ren(P) for g, P in X.items()} for X in (own, given)]; R = ren(R0)
for P in [*own.values(), *given.values()]:
    for e in EYES: P[e] = P['head'] @ np.linalg.inv(R['head']) @ R[e]
arm.animation_data.action = None
bpy.ops.object.select_all(action='DESELECT'); arm.hide_set(False); arm.select_set(True); bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='EDIT')
free_bones(arm)
bpy.ops.object.mode_set(mode='OBJECT')
for b in arm.data.bones: b.name = RENAME.get(b.name, b.name)
for o in (body, tool, live):
    for g in o.vertex_groups: g.name = RENAME.get(g.name, g.name)
arm.name = arm.data.name = 'Rig'
for c in arm.pose.bones:
    for k in list(c.constraints): c.constraints.remove(k)
PAR = {b.name: b.parent.name if b.parent else None for b in arm.data.bones}; ORDER = [b.name for b in arm.data.bones]
assert all(PAR[n] is None or ORDER.index(PAR[n]) < ORDER.index(n) for n in ORDER)

# ---- one mesh per detail level
bpy.ops.object.select_all(action='DESELECT'); body.select_set(True); tool.select_set(True); bpy.context.view_layer.objects.active = body
L = CFG['lod']; WINGS = [b + s_ for b in wings.NAMES for s_ in ('.L', '.R')] if CFG.get('wings') else []; near = without_face(copy_mesh(body, 'n0'), face_part); mark_ink(body, face_part); mark_ink(near, face_part)
plain = copy_mesh(body, 'b'); leaf = wings.split(plain) if WINGS else None
lodt, lodb = copy_mesh(tool, 't1', L['tool1']), copy_mesh(plain, 'b1', L['body1'])
mark_ink(lodb, face_part, .03)
sht, shb = copy_mesh(tool, 't2', L['tool2']), shell(plain, 'b2', L['body2'], L['voxel'])
def join(a, name, deg, *b):
    bpy.ops.object.select_all(action='DESELECT'); [x.select_set(True) for x in (a, *b)]; bpy.context.view_layer.objects.active = a
    bpy.ops.object.join(); a.name = a.data.name = name; finish_mesh(a, arm, deg, face_part); return a
near = join(near, NEW + '_Near', None, copy_mesh(tool, 't0')); lf1, lf2 = [[copy_mesh(leaf, 'w', L[k])] if WINGS else [] for k in ('wings1', 'wings2')]
lod0, lod1, shadow = join(body, NEW + '_LOD0', None, tool), join(lodb, NEW + '_LOD1', 55, lodt, *lf1), join(shb, NEW + '_Shadow', 60, sht, *lf2)
for o in (plain, leaf):
    if o: bpy.data.objects.remove(o)
live.name = live.data.name = NEW + '_Face'; finish_mesh(live, arm, None, face_part)
MESHES = [lod0, lod1, shadow, near, live]

# ---- the texture: light painted in, and the team cloth (shirt and scarf, not the trousers) marked in the alpha at 128
imgs = {('glow' if 'emit' in i.name else 'base'): pixels(i) for i in bpy.data.images if i.size[0] == 1024}; assert set(imgs) == {'base', 'glow'}
base, glow = imgs['base'], imgs['glow']; alpha = np.zeros(base.shape[:2]); names_, W_, _ = weights(lod0)
if CFG['repaint']:                                                          # the Miner: navy shirt and scarf, not the trousers
    UPPER = [i for i, n in enumerate(names_) if n in ('spine', 'chest', 'neck') or n.startswith(('Shoulder.', 'upperarm', 'ArmHalf'))]
    r_, g_, b_ = base[..., 0], base[..., 1], base[..., 2]; navy = (b_ > r_ + .04) & (b_ > g_ + .015) & (base.max(2) < .60)
    for _, vs, y, x in tri_pixels(lod0, 1024, 2):
        if W_[list(vs)][:, UPPER].sum(1).mean() > .5 and navy[y, x].mean() > .35: alpha[y[navy[y, x]], x[navy[y, x]]] = 128
    # The cloth is painted in the blue the other fighters wear (ArtMapping.MinerAzure), folds kept: the shader swaps it by brightness.
    AZURE = np.array([int(CFG['repaint'][i:i + 2], 16) for i in (1, 3, 5)]) / 255; k_ = np.clip(base.max(2, keepdims=True) / .40, 0, 1.25); base = np.where(alpha[..., None] > 0, np.clip(AZURE * k_, 0, 1), base)
else:                                                                       # the Warrior: everything teal is the team's (scarf, tabard, stones); what glows is its light
    hi, lo = base.max(2), base.min(2); d_ = np.maximum(hi - lo, 1e-6); hue = np.where(hi == base[..., 2], 240 + 60 * (base[..., 0] - base[..., 1]) / d_, np.where(hi == base[..., 1], 120 + 60 * (base[..., 2] - base[..., 0]) / d_, 0))
    teal = (hue > 172) & (hue < 204) & ((hi - lo) / np.maximum(hi, 1e-6) > .33); alpha[teal] = 128; alpha[teal & (glow.max(2) > .12)] = 0 if CFG.get('own_glow') else 255      # own_glow: what glows on him is nobody's team colour
# cloth: how much brighter the team's cloth is painted, so its middle is as bright as the Warrior's and red reads as red
if CFG.get('cloth'): base = np.where(alpha[..., None] == 128, np.clip(base * CFG['cloth'], 0, 1), base)
save_png(f'{GAME}/Art/{NEW}/Resources/{NEW}/{NEW}_Base.png', glow_added(base, glow), alpha)
half = lambda a: a.reshape(a.shape[0] // 2, 2, a.shape[1] // 2, 2, 3).mean((1, 3))
face_img = glow_added(*face_imgs)
while face_img.shape[0] > 512: face_img = half(face_img)
save_png(f'{GAME}/Art/{NEW}/Resources/{NEW}/{NEW}_FaceBase.png', face_img, np.zeros(face_img.shape[:2]))
for v_ in (128, 255):
    c_ = base[alpha == v_]
    if len(c_): log('team pixels, code', v_, len(c_), 'colour 50 and 95 percent', (np.percentile(c_, 50, 0) * 255).round(), (np.percentile(c_, 95, 0) * 255).round())
log('glowing polygons', [mark_glow(o, glow, .25, [CFG['lined']] if CFG.get('lined') else WINGS) for o in (lod0, lod1, shadow, near)])
for o in MESHES:
    o.data.materials.clear(); o.data.materials.append(bpy.data.materials.get(NEW) or bpy.data.materials.new(NEW))
W = weights(lod0); V = W[2]
boots = np.array([sum(W[1][i, j] for j, n in enumerate(W[0]) if n[:4] in ('foot', 'toes')) > .5 for i in range(len(V))])
rightv, leftv = [np.array([W[1][i, W[0].index('handslot' + s)] > .9 for i in range(len(V))]) for s in ('.r', '.l')]
HANG = CFG.get('hang', []); hangv = np.array([sum(W[1][i, W[0].index(b)] for b in HANG) > .9 for i in range(len(V))]); toolv = rightv | leftv | hangv
wingv = np.array([sum(W[1][i, W[0].index(b)] for b in WINGS) > .9 for i in range(len(V))]) if WINGS else np.zeros(len(V), bool); bodyv = ~toolv & ~wingv      # what he stands and lies on
assert not HANG or hangv.any(), 'nothing hangs'
log('mesh', {o.name: tris(o) for o in MESHES}, 'boot points', int(boots.sum()), 'tool points', int(toolv.sum()))

# ---- the old fighter's clips on the new skeleton
had = set(bpy.data.objects); oa = set(bpy.data.actions)
bpy.ops.import_scene.fbx(filepath=GAME + '/' + CFG['old'], use_anim=False); old = [o for o in bpy.data.objects if o not in had and o.type == 'ARMATURE'][0]
had = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=GAME + '/' + CFG['old_clips'], use_anim=True)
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
n = len(own['Run']['hips']) - 1; st = stride(own['Run']); shift = int(round((st['.l']['plant'] - RUN_PLANT) * n)) % n
own['Run'] = {b: M[(np.arange(n + 1) + shift) % n] for b, M in own['Run'].items()}
back = int(round((stride(own['RunBack'])['.l']['plant'] - RUN_PLANT) * n)) % n; assert len(own['RunBack']['hips']) == n + 1      # the run backwards, its left foot down at the same moment
own['RunBack'] = {b: M[(np.arange(n + 1) + back) % n] for b, M in own['RunBack'].items()}
# ---- arms that hold things: the old fighter carried no shield on his forearm and no two-hand pick
UNDER = ('Shoulder', 'ArmHalf', 'upperarm', 'lowerarm', 'hand', 'Index', 'Middle', 'Thumb')   # ShoulderPad starts with Shoulder
ARMS = {s: [b for b in ORDER if b.startswith(UNDER) and b.lower().endswith(s)] for s in ('.l', '.r')}
PLANT_OF = {'Walk': .259, 'WalkBack': .734, 'StrafeL': .168, 'StrafeR': .237} if WHO in ('miner', 'warrior') else {}     # where these clips have the left foot planted (the report's left_plant); the others are measured as they are moved
def local_of(P, b, u, loop):
    """Bone b against its parent at frame u (a fraction) of clip P: (turn, place)."""
    n = len(P['hips']) - 1; u = u % n if loop else min(max(u, 0), n); i = int(u); f = u - i; q = []
    for k in (i, min(i + 1, n)): m = np.linalg.inv(P[PAR[b]][k]) @ P[b][k]; q.append((rot(m), m[:3, 3]))
    return q[0][0].slerp(q[1][0], f), q[0][1] * (1 - f) + q[1][1] * f
def pose_arms(out, k, sides, get):
    for s in sides:
        for b in ARMS[s]:
            q, t = get(b); m = np.eye(4); m[:3, :3] = np.array(q.to_matrix()); m[:3, 3] = t; out[b][k] = out[PAR[b]][k] @ m
def shield_front():
    """The left arm with the shield held up in front: upper arm forward and out, forearm across the chest, the shield's face the way he looks."""
    I = own['Idle']; C = V[leftv]; c = C.mean(0); ax = np.linalg.svd(C - c, full_matrices=False)[2][2]          # thin side of the round shield
    turn = lambda b: rot(I[b][0]) @ rot(R[b]).inverted(); nrm = turn('handslot.l') @ Vector(ax); mid = (I['handslot.l'][0] @ np.linalg.inv(R['handslot.l']) @ np.r_[c, 1])[:3]
    if nrm.dot(Vector(mid - I['lowerarm.l'][0][:3, 3])) < 0: nrm.negate()
    fd = lambda X, a, b: Vector(X[b][:3, 3] - X[a][:3, 3]).normalized(); f0 = fd({b: I[b][0] for b in I}, 'lowerarm.l', 'hand.l'); log('shield face against forearm, degrees', round(math.degrees(nrm.angle(f0)), 1), 'face in idle', [round(x, 2) for x in nrm])
    def frame(d, n): d = d.normalized(); n = (n - d * n.dot(d)).normalized(); return Matrix((d, n, d.cross(n))).transposed().to_quaternion()
    up_, fo_, face_ = Vector((.42, -.78, -.42)), Vector((-.90, -.30, .28)), Vector((0, -1, .10))
    D = {'Shoulder.L': Quaternion(), 'upperarm.l': fd(R, 'upperarm.l', 'lowerarm.l').rotation_difference(up_.normalized()), 'lowerarm.l': frame(fo_, face_) @ frame(f0, nrm).inverted() @ turn('lowerarm.l')}
    D['ArmHalf.L'] = Quaternion().slerp(D['upperarm.l'], .5); D['ShoulderPad.L'] = Quaternion().slerp(D['upperarm.l'], .35); L_ = {}
    for b in ARMS['.l']:
        if b in D: pq = D.get(PAR[b], Quaternion()) @ rot(R[PAR[b]]) if PAR[b] != 'chest' else rot(R['chest']); L_[b] = (pq.inverted() @ D[b] @ rot(R[b]), (np.linalg.inv(R[PAR[b]]) @ R[b])[:3, 3])
        else: L_[b] = local_of(I, b, 0, False)
    return L_
SHIELD = shield_front() if CFG['block'] else None
IDLE_ARMS = AIR + ['HitHeavy']                                              # both arms as he stands
SHIELD_ARM = ['Gather', 'PickUp', 'UseItem', 'Cast', 'Throw'] if CFG['block'] else []          # the shield stays at his side, the other arm works
def half(a, b, t=.5): return a[0].slerp(b[0], t), a[1] * (1 - t) + b[1] * t    # a walk swings half as far as the run
def middle(P, b):
    """Where bone b is on average in clip P, against its parent."""
    L = [local_of(P, b, k, True) for k in range(len(P['hips']) - 1)]; q = np.array([np.array(a[0]) * (1 if a[0].dot(L[0][0]) >= 0 else -1) for a in L]).mean(0)
    return Quaternion(q.tolist()).normalized(), np.mean([a[1] for a in L], 0)
# The side steps are runs: with strafe_arms=1 the arms do all of what they do in the run, not half of it. Half way between stance and run a long
# weapon stands in neither's place, and it went through the near leg (staff: 17 of 48 frames, pick: 12); in the run's own carry it touches nothing.
# walk_carry: her staff is carried in the walk where the run carries it, and swings half as far, for the same reason (36 of 63 frames).
REST = {b: middle(own['Run'], b) for s in ARMS for b in ARMS[s]} if CFG.get('walk_carry') else {b: local_of(own['Idle'], b, 0, False) for s in ARMS for b in ARMS[s]}
SHARE = {'StrafeL': CFG.get('strafe_arms', .5), 'StrafeR': CFG.get('strafe_arms', .5)}
def arms(name, out, n):
    if name in LOCO: plant = PLANT_OF.get(name) or stride(out)['.l']['plant']
    for k in range(n):
        if name in LOCO:                                                    # between his stance and his own run, at the same moment of the stride
            u = (k / (n - 1) + RUN_PLANT - plant) * (len(own['Run']['hips']) - 1); pose_arms(out, k, ('.l', '.r'), lambda b: half(REST[b], local_of(own['Run'], b, u, True), SHARE.get(name, .5)))
            if name in CFG.get('lift', {}):                                 # the arm that holds it raised forward by so many degrees, all through the clip: the crossing feet of the side step pass under it
                SA = CFG.get('staff_arm', '.r'); ax = (rot(out['chest'][k]) @ rot(R['chest']).inverted()) @ Vector((-1, 0, 0)); c = out['upperarm' + SA][k][:3, 3].copy()
                T = np.eye(4); T[:3, :3] = np.array(Matrix.Rotation(math.radians(CFG['lift'][name]), 3, ax)); T[:3, 3] = c - T[:3, :3] @ c
                for b in ARMS[SA]:
                    if b.startswith(('upperarm', 'lowerarm', 'hand', 'Index', 'Middle', 'Thumb')): out[b][k] = T @ out[b][k]
        elif name in IDLE_ARMS + SHIELD_ARM: pose_arms(out, k, ('.l', '.r') if name in IDLE_ARMS else ('.l',), lambda b: local_of(own['Idle'], b, 0, False))
        elif name in CFG['block']:
            t = min(1, k / 9) if name == 'Block' else 1; t = t * t * (3 - 2 * t)
            def get(b): q, v = local_of(own['Idle'], b, 0, False); q2, v2 = SHIELD[b]; return q.slerp(q2, t), v * (1 - t) + v2 * t
            pose_arms(out, k, ('.l',), get); pose_arms(out, k, ('.r',), lambda b: local_of(own['Idle'], b, 0, False))
    if LATER and name not in LOCO + IDLE_ARMS: from_stance(name, out, n)
FROM, TO = ['Throw', 'Cast', 'Cheer', 'KnockDown', 'Death', 'DeathB', 'PickUp', 'Gather', 'UseItem'], ['Throw', 'Cast', 'Cheer', 'GetUp', 'PickUp', 'Gather', 'UseItem']
def from_stance(name, out, n, ramp=12):
    """The arms leave her own stance and come back to it: the old clips start with the arms hanging, and what she holds would flip over.
    The staff arm of CFG['staff'] clips stays in the stance all through, upright however far she bends down."""
    I = own['Idle']; ease = lambda k: (lambda t: t * t * (3 - 2 * t))(min(1, k / ramp))
    for k in range(n):
        w = min(ease(k) if name in FROM else 1, ease(n - 1 - k) if name in TO else 1); staff = name in CFG.get('staff', []); SA = CFG.get('staff_arm', '.r')
        was = {b: local_of(out, b, k, False) for s in ('.l', '.r') for b in ARMS[s]}; mix = lambda b: (lambda a, c: (a[0].slerp(c[0], w), a[1] * (1 - w) + c[1] * w))(local_of(I, b, 0, False), was[b])
        pose_arms(out, k, ('.l', '.r'), mix)
        if staff:
            pose_arms(out, k, (SA,), lambda b: local_of(I, b, 0, False)); lean = rot(out['chest'][k]) @ rot(I['chest'][0]).inverted(); q = Quaternion().slerp(lean.inverted(), .85)
            c = out['upperarm' + SA][k][:3, 3].copy(); T = np.eye(4); T[:3, :3] = np.array(q.to_matrix()); T[:3, 3] = c - T[:3, :3] @ c
            for b in ARMS[SA]:
                if b.startswith(('upperarm', 'lowerarm', 'hand', 'Index', 'Middle', 'Thumb')): out[b][k] = T @ out[b][k]
def toes_up(S, k): return min(S[t][k][2, 3] - RO[t][2, 3] for t in ('toes.l', 'toes.r', 'foot.l', 'foot.r'))
STAND = toes_up(sample(clipa, old_acts['Idle'], [old_acts['Idle'].frame_range[0]]), 0)     # the old fighter's rest pose is not his standing height
def off_floor(out, n):
    """Weapon and shield turned in the hand wherever they would go under the ground: the smallest turn that clears it, close to the
    turn of the frame before, then eased over the frames round it."""
    AX = [Vector((math.cos(a), math.sin(a), 0)) for a in np.arange(0, 2 * math.pi, math.pi / 6)]
    TURN = [(ax * g, np.array(Matrix.Rotation(math.radians(g), 3, ax))) for g in range(4, 124, 4) for ax in AX]
    for b, pts in (('handslot.r', rightv), ('handslot.l', leftv)):
        if not pts.any(): continue
        T = np.c_[V[pts], np.ones(int(pts.sum()))] @ np.linalg.inv(R[b]).T
        for lap in range(4):
            need = np.zeros((n, 3)); last = np.zeros(3); floor = -.004 if lap == 0 else -.02
            for k in range(n):
                q = (T @ out[b][k].T)[:, :3]; h = out[b][k][:3, 3].copy()
                if q[:, 2].min() >= floor: last = np.zeros(3); continue
                best = min(((np.linalg.norm(v) + .6 * np.linalg.norm(np.array(v) - last) + 4000 * max(0, .004 - ((q - h) @ t.T + h)[:, 2].min()), i) for i, (v, t) in enumerate(TURN)))
                need[k] = last = np.array(TURN[best[1]][0])
            if not need.any(): break
            w = 4 if lap == 0 else 2 if lap < 3 else 0
            far = np.array([need[max(0, k - w):k + w + 1][np.linalg.norm(need[max(0, k - w):k + w + 1], axis=1).argmax()] for k in range(n)])
            ease = np.array([far[max(0, k - w // 2):k + w // 2 + 1].mean(0) for k in range(n)])
            for k in range(n):
                g = np.linalg.norm(ease[k])
                if g > 1e-3: t = np.eye(4); t[:3, :3] = np.array(Matrix.Rotation(math.radians(g), 3, Vector(ease[k] / g))); h = out[b][k][:3, 3].copy(); m = t @ out[b][k]; m[:3, 3] = h; out[b][k] = m
def lie_down(P, n, HANG, hangv):
    """What hangs from the fist, wherever it would go under the ground: laid over about the fist by the smallest turn that clears it,
    close to the turn of the frame before, eased over the frames round it; a hand too near the ground lets it rest on the ground."""
    AX = [Vector((math.cos(a), math.sin(a), 0)) for a in np.arange(0, 2 * math.pi, math.pi / 8)]; w3 = (W[0], W[1][hangv], V[hangv]); top = 0
    TURN = [(np.array(ax * g), np.array(Matrix.Rotation(math.radians(g), 3, ax))) for g in range(4, 112, 4) for ax in AX]; V_ = np.array([v for v, _ in TURN]); T_ = np.array([t for _, t in TURN])
    for lap in range(4):
        need = np.zeros((n, 3)); last = np.zeros(3); floor = -.004 if lap == 0 else -.015
        for k in range(n):
            q = skin(w3, P, R, k); h = P[HANG[0]][k][:3, 3].copy()
            if q[:, 2].min() >= floor: last = np.zeros(3); continue
            low = ((q - h) @ T_[:, 2, :].T).min(0) + h[2]; best = max(low.max(), -9.); cost = np.linalg.norm(V_, axis=1) + .6 * np.linalg.norm(V_ - last, axis=1) + 4000 * np.maximum(0, min(.004, best) - low)
            need[k] = last = V_[int(cost.argmin())]
        if not need.any(): break
        w = 5 if lap == 0 else 2 if lap < 3 else 0
        far = np.array([need[max(0, k - w):k + w + 1][np.linalg.norm(need[max(0, k - w):k + w + 1], axis=1).argmax()] for k in range(n)]); ease = np.array([far[max(0, k - w):k + w + 1].mean(0) for k in range(n)])
        for k in range(n):
            g = np.linalg.norm(ease[k]); top = max(top, g)
            if g > 1e-3:
                h = P[HANG[0]][k][:3, 3].copy(); t = np.eye(4); t[:3, :3] = np.array(Matrix.Rotation(math.radians(g), 3, Vector(ease[k] / g))); t[:3, 3] = h - t[:3, :3] @ h
                for b in HANG: P[b][k] = t @ P[b][k]
    up = np.array([max(0, -.004 - skin(w3, P, R, k)[:, 2].min()) for k in range(n)]); up = np.array([up[max(0, k - 4):k + 5].max() for k in range(n)]); up = np.array([up[max(0, k - 4):k + 5].mean() for k in range(n)])
    for b in HANG: P[b][:, 2, 3] += up
    return dict(laid_deg=round(float(top), 1), lifted_mm=round(1000 * float(up.max()), 1))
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
            elif b in HANG: M = out[p][k] @ np.linalg.inv(R[p]) @ R[b]      # the pendulum (swing) hangs it
            else:
                if b in D: q = D[b]
                elif b.startswith('ShoulderPad'): q = D['chest'].slerp(D['upperarm' + b[-2:].lower()], .7)
                elif b.startswith('ArmHalf'): q = D['chest'].slerp(D['upperarm' + b[-2:].lower()], .5)
                elif b.startswith('LegHalf'): q = D['hips'].slerp(D['upperleg' + b[-2:].lower()], .5)
                elif b.startswith(('Shoulder', 'Scarf')) or b in ('Pack', 'Sprout', 'Fuse', 'Ladder'): q = D['chest']
                elif b.startswith(('Helmet', 'Beard', 'Knot', 'Curl', 'Tail', 'Flap', 'Stache', 'Braid', 'Ribbon', 'Eye', 'Lid')): q = D['head']
                else: q = D['hips']                                        # pouches, tabard, apron
                q = q.copy(); D.setdefault(b, q)
                M = np.eye(4); M[:3, :3] = np.array((q @ rot(R[b])).to_matrix())
                if b == 'hips': M[:3, 3] = R[b][:3, 3] + ratio * (S[b][k][:3, 3] - RO[b][:3, 3])
                else: M[:3, 3] = (out[p][k] @ np.linalg.inv(R[p]) @ R[b])[:3, 3]
            out[b][k] = M
        lift[k] = max(0, toes_up(S, k) - STAND)
    arms(name, out, n)
    low = np.array([skin(W, out, R, k) for k in range(n)]); up = np.zeros(n)
    for k in range(n):
        want = ratio * lift[k] if name in LOCO + AIR else 0
        z = low[k][boots, 2].min() if name in LOCO + AIR else low[k][bodyv, 2].min()
        up[k] = want - z
    if name in LOCO: up[:] = -np.sort(low[:, boots, 2].min(1))[max(1, n // 10)]          # one height for a stride: no bobbing added
    if name in LOCO and LATER: up[:] = np.maximum(up, -.035 - low[:, :, 2].min(1).min())                     # and no toe more than 3.5 cm under the ground
    if WINGS: wings.pose(out, R, PAR, name)
    for b in ORDER:
        if b != 'root': out[b][:, 2, 3] += up
    off_floor(out, n)
    out['_up'] = up
    return out
if CFG.get('sweep'):
    P = healer_swing.make(own['Idle'], R, PAR, ORDER); keep = {k: P.pop(k) for k in ('_lantern', '_turn')}; assert len(P['hips']) == len(own[CFG['attack']]['hips']), 'as long as the clip it replaces'
    swing(KIT, WHO, P, R, PAR, RENAME, False, 0.); own[CFG['attack']] = healer_swing.finish({**P, **keep}, {b: own['Idle'][b][0] for b in ORDER}, R, PAR)
poses = {**own, **given}; rep = {'moved': {}, 'swing_deg': {}, 'triangles': {o.name: tris(o) for o in MESHES}}
FALLS = ['KnockDown', 'GetUp', 'Death', 'DeathB']                            # on the ground cloth and hair lie still: a spring knows no floor
SPEED = {'Walk': 1., 'WalkBack': -1.}
for n in given:
    fr = old_acts[n].frame_range; want = int(round((fr[1] - fr[0]) / OLD_FPS * FPS)) + 1; assert len(given[n]['hips']) == want, (n, len(given[n]['hips']), want)      # the game's timing stays
for n in [n for n in FROM_OLD if n not in given]:
    P = moved(n); up = P.pop('_up'); poses[n] = P; rep['swing_deg'][n] = swing(KIT, WHO, P, R, PAR, RENAME, n in LOCO + ['JumpAir', 'Blocking', 'Gather', 'SitIdle'], SPEED.get(n, 0) * 1.3, (W, bodyv) if n in FALLS else None); rep['moved'][n] = dict(frames=len(up), lifted_mm=[round(1000 * up.min(), 1), round(1000 * up.max(), 1)])
    if HANG: rep['moved'][n]['hangs'] = lie_down(P, len(up), HANG, hangv)
    for s_ in ('.L', '.R') if WINGS else ():                               # and no leaf under the ground
        rep['moved'][n]['wing' + s_] = lie_down(P, len(up), [b + s_ for b in wings.NAMES], wingv & (W[1][:, [W[0].index(b + s_) for b in wings.NAMES]].sum(1) > .9))

rep['run_shift_frames'] = shift; rep['run_back_shift_frames'] = back; rep['stride'] = {}
for c in ['Run', 'RunBack'] + LOCO:
    s = stride(poses[c]); rep['stride'][c] = dict(seconds=round((len(poses[c]['hips']) - 1) / FPS, 4), speed=round((s['.l']['speed'] + s['.r']['speed']) / 2, 4), left_plant=round(s['.l']['plant'], 4), right_plant=round(s['.r']['plant'], 4), lift=round(max(s['.l']['lift'], s['.r']['lift']), 3), dir=s['.l']['dir'], share=s['.l']['share'])

# ---- where the chop hits: the pick's head furthest forward (Blender -Y) and low
P = poses[CFG['attack']]; tip = []
hits = hangv if HANG else rightv; rest_tool = V[hits]; hand = R[HANG[-1] if HANG else 'handslot.r'][:3, 3]; far = np.linalg.norm(rest_tool - hand, axis=1); headv = np.where(hits)[0][far > far.max() * .75]
for k in range(len(P['hips'])): tip.append(skin((W[0], W[1][headv], V[headv]), P, R, k).mean(0))
tip = np.array(tip); sp = np.linalg.norm(np.diff(tip, axis=0), axis=1) * FPS
rep['chop'] = dict(head_highest_s=round(float(tip[:, 2].argmax() / FPS), 3), head_furthest_forward_s=round(float((-tip[:, 1]).argmax() / FPS), 3), fastest_s=round(float((sp.argmax() + .5) / FPS), 3),
                   head_at_hit=tip[int(round(CFG.get('hit', {'miner': .35, 'warrior': .40}.get(WHO)) * FPS))].round(3).tolist(), head_path=[[round(k / FPS, 3)] + tip[k].round(2).tolist() for k in range(0, len(tip), 3)])
rep['lowest_mm'] = {}
for c, P in poses.items():
    z = [skin(W, P, R, k) for k in range(0, len(P['hips']), 3)]
    rep['lowest_mm'][c] = dict(body=[round(1000 * f(a[bodyv, 2].min() for a in z), 1) for f in (min, max)], tool=round(1000 * min(a[toolv, 2].min() for a in z), 1), **(dict(wings=round(1000 * min(a[wingv, 2].min() for a in z), 1)) if WINGS else {}))
for o in (old, clipa): bpy.data.objects.remove(o)
for o in [o for o in bpy.data.objects if o not in [arm] + MESHES]: bpy.data.objects.remove(o)
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
clips = {c: write_action(arm, c, P) for c, P in sorted(poses.items())}
rep['written_mm'] = written(arm, clips, poses, W, R); log('written clips against wanted, mm', rep['written_mm']); assert rep['written_mm'] < .5
bpy.ops.wm.save_as_mainfile(filepath=f'{OUT}/{WHO}_game.blend', compress=True)
path = f'{GAME}/Art/{NEW}/{NEW}.fbx'; names = [o.name for o in MESHES]; shapes = shape_points(live); export(path, arm, MESHES, clips)
rep['round_trip'] = round_trip(path, FPS, poses, W, R, names)
rep['round_trip']['shape_mm'] = shape_check(NEW + '_Face', shapes); assert rep['round_trip']['shape_mm'] < 1, 'a face shape came back different'; rep['bytes'] = os.path.getsize(path)
kitfile = f'the kit, {WHO} {CFG["version"]}'; rep['from'] = {**{g: f'{kitfile}, {k}' for g, k in OWN.items()}, **{n: 'the kit, ' + CFG['whole'][0] for n in given},
    **{n: f'the game, {n} of {os.path.basename(CFG["old_clips"])}' for n in rep['moved']}, **({CFG['attack']: 'the game, healer_swing.py'} if CFG.get('sweep') else {})}; assert set(rep['from']) == set(poses)
json.dump(rep, open(os.path.dirname(os.path.abspath(__file__)) + f'/{WHO}_report.json', 'w'), indent=1, default=float)
log(json.dumps({k: rep[k] for k in rep if k != 'round_trip'}, default=float)); log(json.dumps(rep['round_trip'], default=float))
assert rep['round_trip']['worst_mm'] < 3, 'round trip'
log('DONE')
