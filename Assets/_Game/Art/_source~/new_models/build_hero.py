"""The detailed model of a fighter for the results page: blender -b --factory-startup -P build_hero.py -- WHO KIT_DIR SCRATCH_DIR ASSETS_GAME_DIR
In (KIT_DIR = the character kit, only read): the hero .blend, about 25,000 triangles with four 2048 pictures.
Out: Art/<Name>New/<Name>New_Hero.fbx, his body, his tool and his moving face on the game's skeleton, no clips; <Name>New_HeroBase.png and
<Name>New_HeroFace.png beside it, not in a Resources folder: only the results page's pack points at them, so a match never loads them.
Normals, seams and points are the kit's own, untouched. The team cloth is marked in the picture's alpha as in build_fighter.py."""
import sys, os, math; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
from faces import live_face, shape_points
from cast import *
WHO, KIT, OUT, GAME = sys.argv[sys.argv.index('--') + 1:][:4]
CFG = CAST[WHO]; NAME = CFG['name']; NEW = CFG.get('game', NAME) + 'New'; HERE = os.path.dirname(os.path.abspath(__file__)); DIR = f'{GAME}/Art/{NEW}'

bpy.ops.wm.open_mainfile(filepath=f'{KIT}/characters/{WHO}/out/{WHO}_{CFG["version"]}.blend')
sc = bpy.context.scene; sc.render.fps = 60; sc.render.fps_base = 1
arm = bpy.data.objects[NAME + 'Rig']; assert arm.matrix_world == Matrix.Identity(4)
arm.animation_data_clear()
for b in arm.pose.bones: b.matrix_basis = Matrix.Identity(4)
body, tool, kitface = [bpy.data.objects[n] for n in (NAME, CFG['tool'], NAME + 'Face')]
face = live_face(kitface, KIT, WHO, 10 ** 9)                                # every point kept, the game's three expressions as its shapes
pic = {i.name[len(WHO) + 1:]: pixels(i) for i in bpy.data.images if i.name.startswith(WHO + '_')}; SIZE = pic['base'].shape[0]

# ---- the pictures: light painted in; alpha 128 the team's cloth, 255 the team's light
base, glow = pic['base'], pic['emit']; alpha = np.zeros(base.shape[:2])
if CFG.get('navy'):
    names, W, _ = weights(body); UPPER = [i for i, n in enumerate(names) if n in ('Spine', 'Chest', 'Neck') or n.startswith(('Shoulder.', 'UpperArm', 'ArmHalf'))]
    r, g, b = base[..., 0], base[..., 1], base[..., 2]; navy = (b > r + .04) & (b > g + .015) & (base.max(2) < .60)
    for _, vs, y, x in tri_pixels(body, SIZE, 2):
        if W[list(vs)][:, UPPER].sum(1).mean() > .5 and navy[y, x].mean() > .35: alpha[y[navy[y, x]], x[navy[y, x]]] = 128
    BLUE = np.array([int(CFG['navy'][i:i + 2], 16) for i in (1, 3, 5)]) / 255; base = np.where(alpha[..., None] > 0, np.clip(BLUE * np.clip(base.max(2, keepdims=True) / .40, 0, 1.25), 0, 1), base)
else:
    hi, lo = base.max(2), base.min(2); d = np.maximum(hi - lo, 1e-6); hue = np.where(hi == base[..., 2], 240 + 60 * (base[..., 0] - base[..., 1]) / d, np.where(hi == base[..., 1], 120 + 60 * (base[..., 2] - base[..., 0]) / d, 0))
    teal = (hue > 172) & (hue < 204) & ((hi - lo) / np.maximum(hi, 1e-6) > .33); alpha[teal] = 128; alpha[teal & (glow.max(2) > .12)] = 0 if CFG.get('own_glow') else 255
if CFG.get('lamp'):                                                         # only the tool is drawn with this meaning of the alpha (ResultFigureLook)
    shine, was = np.zeros(alpha.shape, bool), alpha.copy()
    for _, vs, y, x in tri_pixels(tool, SIZE, 2):
        alpha[y, x] = np.round(255 * np.clip(glow[y, x].max(-1) / .09, 0, 1)); shine[y, x] = True      # the glass is painted with a light of .08 to .11
    for _, vs, y, x in tri_pixels(body, SIZE, 0): assert not (shine[y, x] & (was[y, x] != alpha[y, x])).any(), 'the body uses a part of the picture that is the lamp\'s'
    log('lamp: share of its picture that shines', round(float((alpha[shine] > 64).mean()), 3))
# the kit's own teal: CFG['cloth'] makes up for the match's light, and this page has the kit's
save_png(f'{DIR}/{NEW}_HeroBase.png', glow_added(base, glow), alpha)
fp = glow_added(pic['face_base'], pic['face_emit']); save_png(f'{DIR}/{NEW}_HeroFace.png', fp, np.zeros(fp.shape[:2]))

# ---- the meshes, under the names the game's moving face looks for
want = {}
for o, n in ((body, NEW + '_Near'), (tool, NEW + 'Tool_Near'), (face, NEW + '_Face')):
    o.name = o.data.name = n; finish_mesh(o, arm, None, True)
    o.data.materials.clear(); o.data.materials.append(bpy.data.materials.get(NEW) or bpy.data.materials.new(NEW))
    for g in o.vertex_groups: g.name = RENAME.get(g.name, g.name)
MESHES = [body, tool, face]
for o in [o for o in bpy.data.objects if o not in MESHES + [arm]]: bpy.data.objects.remove(o)
bpy.ops.object.select_all(action='DESELECT'); arm.hide_set(False); arm.select_set(True); bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='EDIT'); free_bones(arm); bpy.ops.object.mode_set(mode='OBJECT')
for b in arm.data.bones: b.name = RENAME.get(b.name, b.name)
arm.name = arm.data.name = 'Rig'
for b in arm.pose.bones:
    for k in list(b.constraints): b.constraints.remove(k)
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
def corners(o):
    m = o.data; n = np.empty(len(m.loops) * 3, np.float32); m.corner_normals.foreach_get('vector', n); v = np.array([l.vertex_index for l in m.loops])
    return np.array([p.co for p in m.vertices])[v], n.reshape(-1, 3)
sent = {o.name: corners(o) for o in MESHES}; shapes = shape_points(face); R = rest(arm); rep = {'model': NEW, 'triangles': {o.name: tris(o) for o in MESHES}}
arm.animation_data_create(); path = f'{DIR}/{NEW}_Hero.fbx'; export(path, arm, MESHES, {}); rep['bytes'] = os.path.getsize(path)

# ---- the file again: every corner and its normal, the shapes, and the same rest pose as the game's own model, bone for bone
def load(p):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=p, use_anim=False, ignore_leaf_bones=False, automatic_bone_orientation=False)
    return next(o for o in bpy.data.objects if o.type == 'ARMATURE')
a = load(path); H = rest(a); par = {b.name: b.parent and b.parent.name for b in a.data.bones}; off = turn = 0
for n, (p, nn) in sent.items():
    o = bpy.data.objects[n]; q, mm = corners(o); M = np.array(o.matrix_world); q = q @ M[:3, :3].T + M[:3, 3]; mm = mm @ M[:3, :3].T; mm /= np.linalg.norm(mm, axis=1, keepdims=True)
    off = max(off, float(np.abs(p - q).max())); turn = max(turn, float(np.degrees(np.arccos(np.clip((nn * mm).sum(1), -1, 1))).max()))
b2, s2 = shape_points(bpy.data.objects[NEW + '_Face']); assert set(s2) == set(shapes[1]); rep['shapes_mm'] = round(1000 * max(float(np.abs(shapes[1][k] - s2[k]).max()) for k in s2), 3)
rep['point_mm'], rep['normal_deg'] = round(1000 * off, 3), round(turn, 2)
m = load(f'{DIR}/{NEW}.fbx'); G = rest(m); same = par == {b.name: b.parent and b.parent.name for b in m.data.bones}; rep['same_bones'] = same; assert same or CFG.get('newer')
rep['rest_joint_mm'] = round(1000 * max(np.linalg.norm(H[n][:3, 3] - G[n][:3, 3]) for n in G if n in H), 3)
json.dump(rep, open(f'{HERE}/{WHO}_hero_report.json', 'w'), indent=1, default=float); log(json.dumps(rep, default=float)); log('DONE hero')
assert rep['point_mm'] < .1 and rep['normal_deg'] < 1.5 and (rep['rest_joint_mm'] < .5 or CFG.get('newer')) and rep['shapes_mm'] < .1
