"""The grown kaiju for the game (walks, attacks, waking up, corrupted):
  blender -b --factory-startup -P build_kaiju_adult.py -- STORY_BLEND MASK_PNG CORRUPT_PNG SCRATCH_DIR ASSETS_GAME_DIR FINE_NPZ MOSS_NPY
Run it again with a newer STORY_BLEND or CORRUPT_PNG and the game's files are replaced; nothing else has to change.
Out: Art/Kaiju/Grown/Kaiju_Grown.fbx, a report, and three pictures in Art/Kaiju/Grown/Resources/KaijuGrown:
  Kaiju_Grown_Base     rgb the painted colour, alpha = crystals, seams and eyes (mask red)
  Kaiju_Grown_Glow     rgb its light, alpha = stone and hide (mask green)
  Kaiju_Grown_Corrupt  red when a place turns, green how purple, blue how dark (plain numbers, no colour space),
                       alpha = a soft height over the moss, 0.5 at its edge (the shader draws that edge)
Base and Glow are 2048. FINE_NPZ (base, glow, mask at 2048) and MOSS_NPY (the height at 1024) are not in the repository, they are made again in two minutes:
  blender -b --factory-startup -P fine_kaiju_pictures.py -- PAINTER_DIR adult PAINTER_DIR/adult.blend 1024 SCRATCH_DIR/adult
gives SCRATCH_DIR/adult_fine.npz and SCRATCH_DIR/adult_moss.npy. PAINTER_DIR is the folder "painter" beside the pictures of this round (studio/KAIJU-CLOSE, with the
other working files of 30 December 2026): the scripts that painted the kaiju, and the four match models. Without it the finished pictures in Resources/KaijuGrown are the
source: the moss height is the alpha of Kaiju_Grown_Corrupt.
The mask rides in the two alphas, so the game loads three pictures and not four. The clips are the artist's own, but for the frame a fist lands on (landings.py)."""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
from faces import shape_points, shape_check
from landings import soft_landings, played
SRC, MASK, CORRUPT, OUT, GAME, FINE, MOSS = sys.argv[sys.argv.index('--') + 1:][:7]; NAME = 'Kaiju_Grown'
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
fine = np.load(FINE); moss = np.load(MOSS); assert fine['base'].shape == fine['glow'].shape == (2048, 2048, 3) and moss.shape == (1024, 1024)
half = fine['base'].reshape(1024, 2, 1024, 2, 3).mean((1, 3)); assert abs(half - base).mean() < .04, 'the fine picture is another kaiju than the story one'
save_png(RES + '_Base.png', fine['base'], number(fine['mask'][..., 0])); save_png(RES + '_Glow.png', fine['glow'], number(fine['mask'][..., 1])); save_png(RES + '_Corrupt.png', corrupt, number(moss))
for m in list(body.modifiers):
    if m.type != 'ARMATURE': log('dropping preview step', m.name, m.type); body.modifiers.remove(m)
lod0, shapes = near_body(body, NAME + '_LOD0')
lod1, shadow = copy_mesh(body, NAME + '_LOD1', 1480), shell(body, NAME + '_Shadow', 1430, .1)
finish_mesh(lod0, arm); finish_mesh(lod1, arm, 50); finish_mesh(shadow, arm, 60)
for o in (lod0, lod1, shadow): o.data.materials.clear(); o.data.materials.append(bpy.data.materials.get(NAME) or bpy.data.materials.new(NAME))
for o in [o for o in bpy.data.objects if o not in (arm, lod0, lod1, shadow)]: bpy.data.objects.remove(o)
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
W = weights(lod0); rep = {'triangles': {o.name: tris(o) for o in (lod0, lod1, shadow)}, 'points': {o.name: len(o.data.vertices) for o in (lod0, lod1, shadow)}}
# landings.py: a fist that stops dead on the ground would be drawn 7 cm in it between two frames
parent = {b.name: b.parent.name if b.parent else None for b in arm.data.bones}
rep['soft_landings'] = {c: d for c, P in poses.items() for d in [soft_landings(c, P, parent, W, R, None)] if d}; log('soft landings', rep['soft_landings'])
rep['lowest_mm'] = {c: played(P, parent, W, R, None) for c, P in poses.items()}; assert min(r['low'] for r in rep['lowest_mm'].values()) > -45, rep['lowest_mm']
clips = {c: write_action(arm, c, P) for c, P in poses.items()}
rep['written_mm'] = written(arm, clips, poses, W, R); assert rep['written_mm'] < .5, rep
bpy.ops.wm.save_as_mainfile(filepath=f'{OUT}/{NAME}_game.blend', compress=True)
path = f'{GAME}/Art/Kaiju/Grown/{NAME}.fbx'; face = shape_points(lod0) if shapes else None; export(path, arm, [lod0, lod1, shadow], clips)
rep['round_trip'] = round_trip(path, FPS, poses, W, R, [NAME + s for s in ('_LOD0', '_LOD1', '_Shadow')]); rep['bytes'] = os.path.getsize(path)
rep['shapes'] = shapes; rep['shape_mm'] = shape_check(NAME + '_LOD0', face) if shapes else 0; assert rep['shape_mm'] < 1, 'the worried face came back different'
json.dump(rep, open(f'{os.path.dirname(os.path.abspath(__file__))}/{NAME}_report.json', 'w'), indent=1, default=float); log(json.dumps(rep, default=float))
assert rep['round_trip']['worst_mm'] < 3, 'round trip'
log('DONE')
