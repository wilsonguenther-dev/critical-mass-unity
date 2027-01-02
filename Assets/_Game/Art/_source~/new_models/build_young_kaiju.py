"""The young kaiju for the game: blender -b --factory-startup -P build_young_kaiju.py -- KIT_BLEND NAME SCRATCH_DIR ASSETS_GAME_DIR FINE_NPZ
NAME is YoungKaijuHatchling or YoungKaijuJuvenile. Out: Art/YoungKaiju/NAME.fbx, its texture and a report.
The texture is 2048: FINE_NPZ is made by fine_kaiju_pictures.py with the stage hatchling or juvenile and the old side 1024 (build_kaiju_adult.py says where its PAINTER_DIR is).
Bones get the names the game's kaiju use (Foot.L becomes Foot_L); the clips are the kit's own, but for the frame a fist lands on (landings.py). The hatchling
also carries the hatch's clips, two of them under the names the game's kaiju use: Attack is Swipe and Hit is Flinch."""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
from faces import shape_points, shape_check
from landings import soft_landings, played
from mouth_walls import close_mouth
SRC, NAME, OUT, GAME, FINE = sys.argv[sys.argv.index('--') + 1:][:5]
bpy.ops.wm.open_mainfile(filepath=SRC); sc = bpy.context.scene; FPS = sc.render.fps
arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]; body = max((o for o in bpy.data.objects if o.type == 'MESH'), key=lambda o: len(o.vertex_groups))
assert arm.matrix_world == Matrix.Identity(4)
CLIPS = {c: c for c in ('Idle', 'Walk', 'TurnLeft', 'TurnRight', 'LookAround', 'Roar')}   # the game's name: the kit's
if NAME == 'YoungKaijuHatchling': CLIPS.update(Hatch='Hatch', Run='Run', Swipe='Attack', Flinch='Hit', SlamWindup='SlamWindup', Slam='Slam', Berserk='Berserk', KO='KO')
ren = lambda n: n.replace('.L', '_L').replace('.R', '_R'); poses, grows, ends = {}, {}, {}
for c, kit in CLIPS.items():
    a = bpy.data.actions[kit]; fr = a.frame_range
    ends[c] = fr[1]                            # Slam is 17.5 frames long and still over its last half frame
    poses[c] = {ren(n): M for n, M in sample(arm, a, list(range(int(fr[0]), int(fr[1]) + 1))).items()}
    # A clip that grows the whole body from its feet: written at full size, because the game's clips carry no size. The game grows
    # the model itself (KaijuAnimator.HatchGrowth); the numbers are in the report.
    size = []
    for f in range(int(fr[0]), int(fr[1]) + 1): sc.frame_set(f); size.append(arm.pose.bones['Root'].matrix.to_scale().x)
    if max(size) - min(size) > .01:
        assert np.abs(poses[c]['Root'][:, :3, 3]).max() < 1e-4, (c, 'grows away from its feet')
        for M in poses[c].values(): M[:, :3, 3] /= np.array(size)[:, None]
        grows[c] = [round(x, 4) for x in size]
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
fine = np.load(FINE); close_mouth(lod0, NAME, fine['base'])                 # only near by: from where LOD1 is drawn no one sees into the mouth
finish_mesh(lod0, arm); finish_mesh(lod1, arm, 50); finish_mesh(shadow, arm, 60)
log('glowing polygons', [mark_glow(o, imgs['glow'], .2) for o in (lod0, lod1, shadow)], 'whole crystals', [mark_crystals(o) for o in (lod0, lod1, shadow)], 'triangles', [tris(o) for o in (lod0, lod1, shadow)])
assert fine['base'].shape == (2048, 2048, 3) and abs(fine['base'].reshape(1024, 2, 1024, 2, 3).mean((1, 3)) - imgs['base']).mean() < .04, 'the fine picture is of another body'
save_png(f'{GAME}/Art/YoungKaiju/Resources/YoungKaiju/{NAME}_Base.png', glow_added(fine['base'], fine['glow']), np.zeros((2048, 2048)))
for o in (lod0, lod1, shadow): o.data.materials.clear(); o.data.materials.append(bpy.data.materials.get(NAME) or bpy.data.materials.new(NAME))
for o in [o for o in bpy.data.objects if o not in (arm, lod0, lod1, shadow)]: bpy.data.objects.remove(o)
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
W = weights(lod0); rep = {}
# landings.py: a fist that stops dead on the ground would be drawn 7 cm in it between two frames
parent = {b.name: b.parent.name if b.parent else None for b in arm.data.bones}
rep['soft_landings'] = {c: d for c, P in poses.items() for d in [soft_landings(c, P, parent, W, R, ends[c])] if d}; log('soft landings', rep['soft_landings'])
rep['lowest_mm'] = {c: played(P, parent, W, R, ends[c]) for c, P in poses.items()}; assert min(r['low'] for r in rep['lowest_mm'].values()) > -45, rep['lowest_mm']
clips = {c: write_action(arm, c, P) for c, P in poses.items()}
for c, a in clips.items():
    if ends[c] % 1: a.use_frame_range = True; a.frame_start = 0; a.frame_end = ends[c]
rep['grows'] = grows
rep['written_mm'] = written(arm, clips, poses, W, R); assert rep['written_mm'] < .5, rep
bpy.ops.wm.save_as_mainfile(filepath=f'{OUT}/{NAME}_game.blend', compress=True)
path = f'{GAME}/Art/YoungKaiju/{NAME}.fbx'; face = shape_points(lod0) if shapes else None; export(path, arm, [lod0, lod1, shadow], clips)
rep['round_trip'] = round_trip(path, FPS, poses, W, R, [NAME + s for s in ('_LOD0', '_LOD1', '_Shadow')]); rep['bytes'] = os.path.getsize(path)
rep['shapes'] = shapes; rep['shape_mm'] = shape_check(NAME + '_LOD0', face) if shapes else 0; assert rep['shape_mm'] < 1, 'the worried face came back different'
json.dump(rep, open(f'{os.path.dirname(os.path.abspath(__file__))}/{NAME}_report.json', 'w'), indent=1, default=float); log(json.dumps(rep, default=float))
assert rep['round_trip']['worst_mm'] < 3, 'round trip'
log('DONE')
