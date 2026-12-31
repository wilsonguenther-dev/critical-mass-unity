"""The young kaiju for the game: blender -b --factory-startup -P build_young_kaiju.py -- KIT_BLEND NAME SCRATCH_DIR ASSETS_GAME_DIR
NAME is YoungKaijuHatchling or YoungKaijuJuvenile. Out: Art/YoungKaiju/NAME.fbx, its texture and a report.
Bones get the names the game's kaiju use (Foot.L becomes Foot_L); the clips are the kit's own, untouched."""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
from faces import shape_points, shape_check
SRC, NAME, OUT, GAME = sys.argv[sys.argv.index('--') + 1:][:4]
bpy.ops.wm.open_mainfile(filepath=SRC); sc = bpy.context.scene; FPS = sc.render.fps
arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]; body = max((o for o in bpy.data.objects if o.type == 'MESH'), key=lambda o: len(o.vertex_groups))
assert arm.matrix_world == Matrix.Identity(4)
CLIPS = ['Idle', 'Walk', 'TurnLeft', 'TurnRight', 'LookAround', 'Roar']; ren = lambda n: n.replace('.L', '_L').replace('.R', '_R'); poses = {}
for c in CLIPS:
    a = bpy.data.actions[c]; fr = a.frame_range
    poses[c] = {ren(n): M for n, M in sample(arm, a, list(range(int(fr[0]), int(fr[1]) + 1))).items()}
arm.animation_data.action = None
for t in list(arm.animation_data.nla_tracks): arm.animation_data.nla_tracks.remove(t)
bpy.ops.object.select_all(action='DESELECT'); arm.hide_set(False); arm.select_set(True); bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='EDIT'); free_bones(arm); bpy.ops.object.mode_set(mode='OBJECT')
for b in arm.data.bones: b.name = ren(b.name)
for g in body.vertex_groups: g.name = ren(g.name)
arm.name = arm.data.name = 'Rig'; R = rest(arm)
for b in arm.pose.bones:
    for k in list(b.constraints): b.constraints.remove(k)
imgs = {('glow' if 'glow' in i.name else 'base'): pixels(i) for i in bpy.data.images if i.size[0] == 1024}; assert set(imgs) == {'base', 'glow'}, [i.name for i in bpy.data.images]
for m in list(body.modifiers):
    if m.type != 'ARMATURE': log('dropping preview step', m.name, m.type); body.modifiers.remove(m)
lod0, shapes = near_body(body, NAME + '_LOD0')
lod1, shadow = copy_mesh(body, NAME + '_LOD1', 1480), copy_mesh(body, NAME + '_Shadow', 1450)
finish_mesh(lod0, arm); finish_mesh(lod1, arm, 50); finish_mesh(shadow, arm, 60)
log('glowing polygons', [mark_glow(o, imgs['glow'], .2) for o in (lod0, lod1, shadow)], 'triangles', [tris(o) for o in (lod0, lod1, shadow)])
save_png(f'{GAME}/Art/YoungKaiju/Resources/YoungKaiju/{NAME}_Base.png', glow_added(imgs['base'], imgs['glow']), np.zeros(imgs['base'].shape[:2]))
for o in (lod0, lod1, shadow): o.data.materials.clear(); o.data.materials.append(bpy.data.materials.get(NAME) or bpy.data.materials.new(NAME))
for o in [o for o in bpy.data.objects if o not in (arm, lod0, lod1, shadow)]: bpy.data.objects.remove(o)
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
W = weights(lod0); rep = {}
def low(P, k): return skin(W, P, R, k)[:, 2].min()
rep['lowest_mm'] = {c: [round(1000 * f(low(P, k) for k in range(0, len(P['Root']), 6)), 1) for f in (min, max)] for c, P in poses.items()}
clips = {c: write_action(arm, c, P) for c, P in poses.items()}
rep['written_mm'] = written(arm, clips, poses, W, R); assert rep['written_mm'] < .5, rep
bpy.ops.wm.save_as_mainfile(filepath=f'{OUT}/{NAME}_game.blend', compress=True)
path = f'{GAME}/Art/YoungKaiju/{NAME}.fbx'; face = shape_points(lod0) if shapes else None; export(path, arm, [lod0, lod1, shadow], clips)
rep['round_trip'] = round_trip(path, FPS, poses, W, R, [NAME + s for s in ('_LOD0', '_LOD1', '_Shadow')]); rep['bytes'] = os.path.getsize(path)
rep['shapes'] = shapes; rep['shape_mm'] = shape_check(NAME + '_LOD0', face) if shapes else 0; assert rep['shape_mm'] < 1, 'the worried face came back different'
json.dump(rep, open(f'{os.path.dirname(os.path.abspath(__file__))}/{NAME}_report.json', 'w'), indent=1, default=float); log(json.dumps(rep, default=float))
assert rep['round_trip']['worst_mm'] < 3, 'round trip'
log('DONE')
