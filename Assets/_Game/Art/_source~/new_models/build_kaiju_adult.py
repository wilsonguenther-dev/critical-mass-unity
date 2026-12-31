"""The grown kaiju for the game (walks, attacks, waking up, corrupted):
  blender -b --factory-startup -P build_kaiju_adult.py -- STORY_BLEND MASK_PNG CORRUPT_PNG SCRATCH_DIR ASSETS_GAME_DIR
Run it again with a newer STORY_BLEND or CORRUPT_PNG and the game's files are replaced; nothing else has to change.
Out: Art/Kaiju/Grown/Kaiju_Grown.fbx, a report, and three pictures in Art/Kaiju/Grown/Resources/KaijuGrown:
  Kaiju_Grown_Base     rgb the painted colour, alpha = crystals, seams and eyes (mask red)
  Kaiju_Grown_Glow     rgb its light, alpha = stone and hide (mask green)
  Kaiju_Grown_Corrupt  red when a place turns, green how purple, blue how dark (plain numbers, no colour space)
The mask rides in the two alphas, so the game loads three pictures and not four. The clips are the artist's own, untouched."""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
SRC, MASK, CORRUPT, OUT, GAME = sys.argv[sys.argv.index('--') + 1:][:5]; NAME = 'Kaiju_Grown'
bpy.ops.wm.open_mainfile(filepath=SRC); sc = bpy.context.scene; FPS = sc.render.fps
arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]; body = max((o for o in bpy.data.objects if o.type == 'MESH'), key=lambda o: len(o.vertex_groups))
assert arm.matrix_world == Matrix.Identity(4) and FPS == 30, (arm.matrix_world, FPS)
CLIPS = ['Idle', 'Walk', 'WalkSqueeze', 'Roar', 'SlamWindup', 'Slam', 'Swipe', 'Berserk', 'Flinch', 'KO',
         'WakeIdle', 'WakeWalk', 'WakeWalkHalf', 'CorruptIdle', 'CorruptIdleHalf', 'CorruptWalk', 'CorruptWalkHalf']
ren = lambda n: n.replace('.L', '_L').replace('.R', '_R'); poses = {}
for c in CLIPS:
    a = bpy.data.actions[c]; fr = a.frame_range
    poses[c] = {ren(n): M for n, M in sample(arm, a, list(range(int(fr[0]), int(fr[1]) + 1))).items()}
log('frames', {c: len(P['Hips']) for c, P in poses.items()})
arm.animation_data.action = None
for t in list(arm.animation_data.nla_tracks): arm.animation_data.nla_tracks.remove(t)
bpy.ops.object.select_all(action='DESELECT'); arm.hide_set(False); arm.select_set(True); bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='EDIT'); free_bones(arm); bpy.ops.object.mode_set(mode='OBJECT')
for b in arm.data.bones: b.name = ren(b.name)
for g in body.vertex_groups: g.name = ren(g.name)
arm.name = arm.data.name = 'Rig'; R = rest(arm)
for b in arm.pose.bones:
    for k in list(b.constraints): b.constraints.remove(k)
own = {n.image for m in body.data.materials if m and m.use_nodes for n in m.node_tree.nodes if n.type == 'TEX_IMAGE' and n.image}
log('pictures', [(i.name, tuple(i.size)) for i in own])
base = pixels([i for i in own if 'glow' not in i.name.lower() and 'corrupt' not in i.name.lower() and 'mask' not in i.name.lower()][0])
glow = pixels([i for i in own if 'glow' in i.name.lower()][0])
def plain(path):
    i = bpy.data.images.load(path); i.colorspace_settings.name = 'Non-Color'; return pixels(i)
mask, corrupt = plain(MASK), plain(CORRUPT)
assert base.shape == glow.shape == mask.shape == corrupt.shape == (1024, 1024, 3), (base.shape, glow.shape, mask.shape, corrupt.shape)
number = lambda a: np.clip(np.round(a * 255), 0, 255)
RES = f'{GAME}/Art/Kaiju/Grown/Resources/KaijuGrown/{NAME}'
save_png(RES + '_Base.png', base, number(mask[..., 0])); save_png(RES + '_Glow.png', glow, number(mask[..., 1])); save_png(RES + '_Corrupt.png', corrupt, np.full((1024, 1024), 255.))
for m in list(body.modifiers):
    if m.type != 'ARMATURE': log('dropping preview step', m.name, m.type); body.modifiers.remove(m)
# The worried face (blend shape Troubled) stays on the near body only: a mesh with shapes cannot be simplified, and far away it does not read.
shapes = [k.name for k in body.data.shape_keys.key_blocks][1:] if body.data.shape_keys else []; log('blend shapes', shapes)
lod0 = copy_mesh(body, NAME + '_LOD0')
if shapes:
    for k in lod0.data.shape_keys.key_blocks: k.value = 0
    lod0.data.shape_keys.animation_data_clear(); body.shape_key_clear()
lod1, shadow = copy_mesh(body, NAME + '_LOD1', 1480), shell(body, NAME + '_Shadow', 1430, .1)
finish_mesh(lod0, arm); finish_mesh(lod1, arm, 50); finish_mesh(shadow, arm, 60)
for o in (lod0, lod1, shadow): o.data.materials.clear(); o.data.materials.append(bpy.data.materials.get(NAME) or bpy.data.materials.new(NAME))
for o in [o for o in bpy.data.objects if o not in (arm, lod0, lod1, shadow)]: bpy.data.objects.remove(o)
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
W = weights(lod0); rep = {'triangles': {o.name: tris(o) for o in (lod0, lod1, shadow)}, 'points': {o.name: len(o.data.vertices) for o in (lod0, lod1, shadow)}}
def low(P, k): return skin(W, P, R, k)[:, 2].min()
rep['lowest_mm'] = {c: [round(1000 * f(low(P, k) for k in range(0, len(P['Hips']), 6)), 1) for f in (min, max)] for c, P in poses.items()}
clips = {c: write_action(arm, c, P) for c, P in poses.items()}
rep['written_mm'] = written(arm, clips, poses, W, R); assert rep['written_mm'] < .5, rep
bpy.ops.wm.save_as_mainfile(filepath=f'{OUT}/{NAME}_game.blend', compress=True)
path = f'{GAME}/Art/Kaiju/Grown/{NAME}.fbx'; export(path, arm, [lod0, lod1, shadow], clips)
rep['round_trip'] = round_trip(path, FPS, poses, W, R, [NAME + s for s in ('_LOD0', '_LOD1', '_Shadow')]); rep['bytes'] = os.path.getsize(path); keys = bpy.data.objects[NAME + '_LOD0'].data.shape_keys
rep['shapes'] = [k.name for k in keys.key_blocks][1:] if keys else []; assert rep['shapes'] == shapes, (rep['shapes'], shapes)
json.dump(rep, open(f'{os.path.dirname(os.path.abspath(__file__))}/{NAME}_report.json', 'w'), indent=1, default=float); log(json.dumps(rep, default=float))
assert rep['round_trip']['worst_mm'] < 3, 'round trip'
log('DONE')
