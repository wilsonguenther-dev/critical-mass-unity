"""Does any clip go into the ground, at any moment, as the engine plays it? blender -b --factory-startup -P check_ground.py -- FBX [FBX ...] [keep=0.1]
Opens the game's own files (landings.py says how the engine plays them) and prints, for every clip, in mm at the model's size, which is the
size the game draws (the hatchling 1% smaller, the grown kaiju up to 10% bigger). Fails below 45 mm."""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
from landings import played, KEEP
args = sys.argv[sys.argv.index('--') + 1:]; keep = ([float(a[5:]) for a in args if a.startswith('keep=')] or [KEEP])[0]; bad = []
for path in [a for a in args if not a.startswith('keep=')]:
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.context.scene.render.fps = 30
    bpy.ops.import_scene.fbx(filepath=path, use_anim=True, ignore_leaf_bones=False, automatic_bone_orientation=False)
    arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]; bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='EDIT'); free_bones(arm); bpy.ops.object.mode_set(mode='OBJECT')
    lod = [o for o in bpy.data.objects if o.name.endswith('_LOD0')][0]; W, R = weights(lod), rest(arm); parent = {b.name: b.parent.name if b.parent else None for b in arm.data.bones}
    log(os.path.basename(path), 'key reduction', keep)
    for a in sorted(bpy.data.actions, key=lambda a: a.name):
        f0, f1 = a.frame_range; P = sample(arm, a, [f0 + k for k in range(int(f1 - f0 + 1e-3) + 1)]); r = played(P, parent, W, R, f1 - f0, keep)
        log(f"  {a.name.split('|')[-1]:16s} {(f1 - f0) / 30:6.3f} s  lowest {r['low']:6.1f} at frame {r['frame']:6.2f} ({r['bone']}), on whole frames {r['whole']:6.1f}; the test's 13 moments {r['test'][0]:6.1f} to {r['test'][1]:5.1f}")
        if r['low'] < -45: bad.append((os.path.basename(path), a.name, r['low']))
log('IN THE GROUND' if bad else 'ALL CLEAR', bad); sys.exit(1 if bad else 0)
