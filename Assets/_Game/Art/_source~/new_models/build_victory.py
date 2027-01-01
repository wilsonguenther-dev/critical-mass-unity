"""How a fighter takes the end of a match, on the results page: blender -b --factory-startup -P build_victory.py -- WHO KIT_DIR SCRATCH_DIR ASSETS_GAME_DIR
In (KIT_DIR = the character kit, only read): the hero .blend with the clips Victory, VictoryLoop, Defeat, DefeatLoop.
Out: Art/<Name>New/<Name>New_Victory.fbx, those four clips on the skeleton build_fighter.py gave the game's own model, and a report.
A new class is one row in cast.py and one run of this: it also makes the detailed model of him for that page (build_hero.py), and the
game finds the files by their names. A fighter without them keeps his still picture there.
The check at the end plays the new file on that detailed model, made from the same rig, and measures how much of the page he needs while he turns."""
import sys, os, math; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
WHO, KIT, OUT, GAME = sys.argv[sys.argv.index('--') + 1:][:4]
import build_hero                                                           # first: the clips are checked on the model that will play them
from cast import *
CFG = CAST[WHO]
NAME = CFG['name']; NEW = CFG.get('game', NAME) + 'New'; FPS = 60; CLIPS = ['Victory', 'VictoryLoop', 'Defeat', 'DefeatLoop']

bpy.ops.wm.open_mainfile(filepath=f'{KIT}/characters/{WHO}/out/{WHO}_{CFG["version"]}.blend')
sc = bpy.context.scene; sc.render.fps = FPS; sc.render.fps_base = 1
arm = bpy.data.objects[NAME + 'Rig']; acts = {a.name: a for a in bpy.data.actions}; assert arm.matrix_world == Matrix.Identity(4)
R0 = rest(arm); poses = {}
for c in CLIPS:
    fr = acts[c].frame_range; poses[c] = {RENAME.get(b, b): v for b, v in sample(arm, acts[c], list(range(int(fr[0]), int(fr[1]) + 1))).items()}
R = {RENAME.get(b, b): v for b, v in R0.items()}
for P in poses.values():
    for e in EYES: P[e] = P['head'] @ np.linalg.inv(R['head']) @ R[e]
arm.animation_data.action = None
for o in [o for o in bpy.data.objects if o != arm]: bpy.data.objects.remove(o)
bpy.ops.object.select_all(action='DESELECT'); arm.hide_set(False); arm.select_set(True); bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='EDIT'); free_bones(arm); bpy.ops.object.mode_set(mode='OBJECT')
for b in arm.data.bones: b.name = RENAME.get(b.name, b.name)
arm.name = arm.data.name = 'Rig'
for b in arm.pose.bones:
    for k in list(b.constraints): b.constraints.remove(k)
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
path = f'{GAME}/Art/{NEW}/{NEW}_Victory.fbx'
export(path, arm, [], {c: write_action(arm, c, P) for c, P in poses.items()})
rep = {'model': NEW, 'bytes': os.path.getsize(path), 'seconds': {c: round((len(P['hips']) - 1) / FPS, 4) for c, P in poses.items()}}

# ---- the new file on the model that plays it
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.context.scene.render.fps = FPS
def load(p, anim):
    had = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=p, use_anim=anim, ignore_leaf_bones=False, automatic_bone_orientation=False)
    bpy.context.scene.render.fps = FPS; new = [o for o in bpy.data.objects if o not in had]; a = [o for o in new if o.type == 'ARMATURE'][0]
    bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active = a
    bpy.ops.object.mode_set(mode='EDIT'); free_bones(a); bpy.ops.object.mode_set(mode='OBJECT'); return a, new
model, parts = load(f'{GAME}/Art/{NEW}/{NEW}_Hero.fbx', False); RM = rest(model)
rig, _ = load(path, True); got = {a.name.split('|')[-1]: a for a in bpy.data.actions}; assert set(got) == set(CLIPS), set(got)
assert set(RM) == {b.name for b in rig.data.bones} == set(R), set(RM) ^ {b.name for b in rig.data.bones}
rep['rest_joint_mm'] = round(1000 * max(np.linalg.norm(R[n][:3, 3] - RM[n][:3, 3]) for n in R), 3); assert rep['rest_joint_mm'] < .5
# the kit's rig may be newer than the one the game's model came from: same parents and the same rest turn, bone for bone
assert {b.name: b.parent and b.parent.name for b in rig.data.bones} == {b.name: b.parent and b.parent.name for b in model.data.bones}
rep['rest_turn_deg'] = round(max(math.degrees(2 * math.asin(min(1, np.linalg.norm(R[n][:3, :3] - RM[n][:3, :3]) / 2 / math.sqrt(2)))) for n in R if n in RM), 3)
WS = [weights(next(o for o in parts if o.name == NEW + e)) for e in ('_Near', 'Tool_Near', '_Face')]; whole = lambda P, rest, k: np.concatenate([skin(W, P, rest, k) for W in WS]); worst = 0; pts = {}
for c, P in poses.items():
    n = len(P['hips']); fr = got[c].frame_range; assert abs(fr[1] - fr[0] - (n - 1)) < .51
    S = sample(rig, got[c], [fr[0] + k for k in range(n)]); pts[c] = [whole(S, RM, k) for k in range(n)]
    worst = max(worst, max(float(np.abs(pts[c][k] - whole(P, R, k)).max()) for k in range(0, n, 7)))
HAND, SLOT = CFG.get('holds', ('hand.r', 'handslot.r'))                                         # how far a tool leaves the hand: only its own position track can say it
rep['tool_leaves_hand_m'] = {c: round(max(float(np.linalg.norm((np.linalg.inv(P[HAND][k]) @ P[SLOT][k])[:3, 3] - (np.linalg.inv(R[HAND]) @ R[SLOT])[:3, 3])) for k in range(len(P[HAND]))), 3) for c, P in poses.items()}
rep['worst_mm'] = round(1000 * worst, 3); log('the new clips on the detailed model, worst point off by mm', rep['worst_mm']); assert worst < .003

# ---- the room he needs: the page's camera (ResultStage), in page pixels from his axis and up from the ground line
def seen(V, yaw, px):
    a = math.radians(yaw); x, y = V[:, 0] * math.cos(a) - V[:, 1] * math.sin(a), V[:, 0] * math.sin(a) + V[:, 1] * math.cos(a)
    side = math.radians(12); cam = np.array([6.4 * math.sin(side), -6.4 * math.cos(side), .3]); at = np.array([0, 0, 1.42]); f = at - cam; f /= np.linalg.norm(f)
    r = np.cross(f, [0, 0, 1]); r /= np.linalg.norm(r); u = np.cross(r, f); D = np.c_[x, y, V[:, 2]] - cam; z = D @ f; k = px * np.linalg.norm(at - cam)
    g = -cam @ u / (-cam @ f) * k; return D @ r / z * k, D @ u / z * k - g
box = lambda s: [round(float(v)) for v in (min(a.min() for a, _ in s), max(a.max() for a, _ in s), min(b.min() for _, b in s), max(b.max() for _, b in s))]
rep['page'] = {'win_in': box([seen(V, 0, 368) for V in pts['Victory']]), 'win_turn': box([seen(V, y, 368) for V in pts['VictoryLoop'][::12] for y in range(0, 360, 10)]),
               'loss': box([seen(V, 0, 350) for c in ('Defeat', 'DefeatLoop') for V in pts[c]])}
import page_room as room                                                    # and where he stands on it: the numbers for ResultStage.StandOf
WANT, MOST = CFG.get('page', (326, 368)); every = [(int(t * 60) % (len(pts['VictoryLoop']) - 1), room.turn(t)) for t in np.arange(0, 9.6, 1 / 20)]
rep['stand'] = room.stand(dict({c: [seen(V, 0, 1) for V in pts[c]] for c in ('Victory', 'Defeat', 'DefeatLoop')},
                               VictoryLoop=[seen(pts['VictoryLoop'][k], y, 1) for k, y in every], yaw=[y for _, y in every]), WANT, MOST)
if 'most' in CFG: rep['stand']['win']['metre'] = min(CFG['most'], rep['stand']['win']['metre'])
json.dump(rep, open(os.path.dirname(os.path.abspath(__file__)) + f'/{WHO}_victory_report.json', 'w'), indent=1, default=float); log(json.dumps(rep, default=float)); log('DONE clips')
