"""What is in a fighter's files, read back from the FBX files the game imports: blender -b --factory-startup -P measure_fighter.py -- WHO ART_DIR OUT.npz HOLD HIT DONE
ART_DIR holds <Name>New/. Bones, meshes, colour codes, every clip's length, its lowest point and every bone's place in every frame, the
way the weapon's far end goes in the swing, and the speed of the foot on the ground. put_in.py runs it on the files before and after."""
import sys, os, json; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
from cast import CAST
WHO, ART, OUT = sys.argv[sys.argv.index('--') + 1:][:3]; HOLD, HIT, DONE = [float(x) for x in sys.argv[-3:]]
CFG = CAST[WHO]; NEW = CFG.get('game', CFG['name']) + 'New'; FPS = 60; rep = {}; keep = {}
SLOT = CFG.get('holds', ('', 'handslot.r'))[1]

def load(file):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.context.scene.render.fps = FPS
    bpy.ops.import_scene.fbx(filepath=f'{ART}/{NEW}/{file}', use_anim=True, ignore_leaf_bones=False, automatic_bone_orientation=False); bpy.context.scene.render.fps = FPS
    a = next(o for o in bpy.data.objects if o.type == 'ARMATURE'); bpy.context.view_layer.objects.active = a
    bpy.ops.object.mode_set(mode='EDIT'); free_bones(a); bpy.ops.object.mode_set(mode='OBJECT'); return a

def mesh(o):
    V = np.array([o.matrix_world @ v.co for v in o.data.vertices], float); keep[o.name + '|points'] = V; codes = {}
    if o.data.color_attributes:
        c = o.data.color_attributes[0].data
        for p in o.data.polygons: k = str(round(c[p.loop_indices[0]].color_srgb[3] * 8)); codes[k] = codes.get(k, 0) + 1
    used = {o.vertex_groups[g.group].name for v in o.data.vertices for g in v.groups if g.weight > 1e-4}
    return {'points': len(V), 'triangles': tris(o), 'box_min': V.min(0).round(3).tolist(), 'box_max': V.max(0).round(3).tolist(), 'colour_codes': dict(sorted(codes.items())),
            'colour_layers': len(o.data.color_attributes), 'pictures_laid': len(o.data.uv_layers), 'bones_used': len(used), 'most_bones_a_point': max(sum(g.weight > 1e-4 for g in v.groups) for v in o.data.vertices),
            'shapes': [k.name for k in o.data.shape_keys.key_blocks] if o.data.shape_keys else []}

def clips(arm, W, file):
    """Length, lowest point and every bone in every frame. The bones' places go to the npz: put_in.py lays before and after side by side."""
    R = rest(arm); names = [b.name for b in arm.data.bones]; out = {}; poses = {}
    N, w, V = W; H = np.c_[V, np.ones(len(V))]; far = np.concatenate([w[:, [N.index(n)]] * (H @ np.linalg.inv(R[n]).T)[:, :3] for n in N], 1).reshape(len(V), len(N), 3)      # points in their bones, weighted
    feet = w[:, [i for i, n in enumerate(N) if n.startswith(('toes', 'foot'))]].sum(1) > .5
    for a in sorted(bpy.data.actions, key=lambda a: a.name):
        c = a.name.split('|')[-1]; f0, f1 = a.frame_range; n = int(round(f1 - f0)) + 1; P = sample(arm, a, [f0 + k for k in range(n)]); poses[c] = P
        M = np.stack([P[b] for b in N], 1); low, sole = [], []
        for k in range(0, n, 3 if n > 300 else 1):
            z = np.einsum('vbi,bi->v', far, M[k, :, 2, :3]) + w @ M[k, :, 2, 3]; low.append(z.min()); sole.append(z[feet].min())
        out[c] = {'seconds': round((f1 - f0) / FPS, 4), 'lowest_mm': round(1000 * float(min(low)), 1), 'feet_lowest_mm': round(1000 * float(min(sole)), 1), 'feet_highest_mm': round(1000 * float(max(sole)), 1)}
        keep[f'{file}|{c}'] = np.stack([np.concatenate([P[b][:, :3, 3], P[b][:, :3, 3] + .2 * P[b][:, :3, 1]], 1) for b in names], 1)
    keep[file + '|rest'] = np.stack([R[b] for b in names]); rep[file] = {'bones': names, 'parents': [b.parent.name if b.parent else '' for b in arm.data.bones], 'clips': out}; return R, poses

arm = load(f'{NEW}.fbx'); ob = {o.name[len(NEW) + 1:]: o for o in bpy.data.objects if o.type == 'MESH'}
rep['meshes'] = {k: mesh(o) for k, o in sorted(ob.items())}; W = weights(ob['LOD0']); R, P = clips(arm, W, 'match')
swing = next(c for c in ('Attack2HChop', 'AttackSlice', 'Attack2HSlice', 'Attack') if c in P); N, w, V = W
tool = w[:, N.index(SLOT)] > .9; tip = int((np.linalg.norm(V - R[SLOT][:3, 3], axis=1) * tool).argmax()); S = P[swing]
at = lambda t: (lambda k, u: (1 - u) * T[k] + u * T[min(k + 1, len(T) - 1)])(int(t * FPS + 1e-6), t * FPS + 1e-6 - int(t * FPS + 1e-6))
pt = np.r_[V[tip], 1]; T = np.array([sum(w[tip, i] * (S[n][k] @ np.linalg.inv(R[n]) @ pt)[:3] for i, n in enumerate(N) if w[tip, i] > 0) for k in range(len(S['hips']))])
step = np.linalg.norm(np.diff(T, axis=0), axis=1); h = int(round(HIT * FPS)); dist = lambda a, b: round(float(np.linalg.norm(at(a) - at(b))), 3)
rep['swing'] = {'clip': swing, 'seconds': round((len(T) - 1) / FPS, 4), 'hold_hit_done': [HOLD, HIT, DONE], 'hit_frame': round(HIT * FPS, 1), 'into_the_hit_m': dist(HOLD, HIT), 'after_the_hit_m': dist(HIT, DONE),
                'fastest_frame': int(step.argmax()) + 1, 'fastest_after_the_hit_mm': round(1000 * float(step[h:].max())), 'fastest_back_to_guard_mm': round(1000 * float(step[h + 12:].max())), 'at_the_hit': at(HIT).round(3).tolist()}
keep['tip'] = T; PTS = {c: np.stack([P[c][n] for n in N], 1) for c in ('Run', 'Walk', 'WalkBack')}
sole = w[:, N.index('toes.l')] > .5; rep['ground_speed'] = {}
for c, M in PTS.items():
    H = np.c_[V[sole], np.ones(int(sole.sum()))]; Q = sum(w[sole][:, i, None] * np.einsum('kij,vj->kvi', M[:, i] @ np.linalg.inv(R[n]), H)[..., :3] for i, n in enumerate(N) if w[sole][:, i].any())[:-1]
    z, y = Q[..., 2].min(1), Q[..., 1].mean(1); on = z < z.min() + .02; on &= np.roll(on, -1); rep['ground_speed'][c] = round(float((np.roll(y, -1) - y)[on].mean() * FPS), 4)

arm = load(f'{NEW}_Hero.fbx'); rep['page_meshes'] = {o.name: mesh(o) for o in bpy.data.objects if o.type == 'MESH'}; RH = rest(arm); body = weights(next(o for o in bpy.data.objects if o.name == NEW + '_Near'))
arm = load(f'{NEW}_Victory.fbx'); rep['page_joint_mm'] = round(1000 * max(float(np.linalg.norm(rest(arm)[n][:3, 3] - RH[n][:3, 3])) for n in RH), 3); clips(arm, body, 'page')
for f, p in (('match', f'Resources/{NEW}/{NEW}_Base.png'), ('face', f'Resources/{NEW}/{NEW}_FaceBase.png'), ('page', f'{NEW}_HeroBase.png'), ('page face', f'{NEW}_HeroFace.png')):
    i = bpy.data.images.load(f'{ART}/{NEW}/{p}'); i.alpha_mode = 'CHANNEL_PACKED'; a = np.empty(i.size[0] * i.size[1] * 4, np.float32); i.pixels.foreach_get(a); a = a.reshape(-1, 4); al = np.round(a[:, 3] * 255); cl = al < 64
    blue = cl & (a[:, 2] >= a[:, 0] + .18) & (a[:, 2] >= a[:, 1] * .98) & (a[:, 2] >= .5)                                                # the rule of CMToonCrystalRed
    rep.setdefault('pictures', {})[f] = {'size': list(i.size), 'team_cloth': round(float(((al > 64) & (al < 192)).mean()), 4), 'team_light': round(float((al >= 192).mean()), 4), 'blue_crystal': round(float(blue.mean()), 4), 'mean': a[:, :3].astype(float).mean(0).round(4).tolist()}
rep['bytes'] = {f: os.path.getsize(f'{ART}/{NEW}/{NEW}{f}.fbx') for f in ('', '_Hero', '_Victory')}
np.savez_compressed(OUT, report=json.dumps(rep), **keep); log('MEASURED', WHO, ART)
