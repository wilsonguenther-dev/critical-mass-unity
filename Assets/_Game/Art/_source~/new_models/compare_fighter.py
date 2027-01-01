"""Before and after of one fighter's files, from the two measurements of measure_fighter.py. put_in.py runs it: see there."""
import json, math, re, sys
import numpy as np
WHO, NEW, OUT, GAME, rows, VERSION = sys.argv[1:7]; rows = json.loads(rows); HERE = GAME + '/Art/_source~/new_models'
A, B = [np.load(f'{OUT}/{WHO}_{t}.npz') for t in ('before', 'after')]; a, b = [json.loads(str(x['report'])) for x in (A, B)]
came = json.load(open(f'{HERE}/{WHO}_report.json')); page = json.load(open(f'{HERE}/{WHO}_victory_report.json')); bad = []; still = set(); say = print
def must(ok, what):
    if not ok: bad.append(what)
def show(x, y): return f'{x}' if x == y else f'{x} -> {y}'
say(f'=== {NEW} {VERSION}')
for part in ('match', 'page'):
    p, q = a[part], b[part]; same = p['bones'] == q['bones'] and p['parents'] == q['parents']; must(same, f'{part}: the skeleton has other bones')
    far = 1000 * np.linalg.norm(A[part + '|rest'][:, :3, 3] - B[part + '|rest'][:, :3, 3], axis=1).max() if same else -1; must(0 <= far < .5, f'{part}: a joint stands {far:.2f} mm elsewhere')
    say(f'{part} skeleton: {show(len(p["bones"]), len(q["bones"]))} bones, same names and parents {same}, joints at rest at most {far:.3f} mm apart')
LIMIT = {'LOD0': 4500, 'LOD1': 1600 if WHO == 'healer' else 1500, 'Shadow': 860 if WHO == 'healer' else 800, 'Near': 4250, 'Face': 4000}      # FighterLod.cs, NewModelsTests.cs
for group in ('meshes', 'page_meshes'):
    must(set(a[group]) == set(b[group]), 'other meshes')
    for k, q in b[group].items():
        p = a[group].get(k, q); pre = '' if group == 'page_meshes' else NEW + '_'; P, Q = A[pre + k + '|points'], B[pre + k + '|points']
        moved = f'points moved at most {1000 * np.linalg.norm(P - Q, axis=1).max():.1f} mm' if P.shape == Q.shape else 'points in another order or number'
        say(f'{group[:-6] or "match "}{k}: triangles {show(p["triangles"], q["triangles"])}, points {show(p["points"], q["points"])}, box {show(p["box_min"] + p["box_max"], q["box_min"] + q["box_max"])}, colour codes {show(p["colour_codes"], q["colour_codes"])}, '
            f'colour layers {show(p["colour_layers"], q["colour_layers"])}, picture layouts {show(p["pictures_laid"], q["pictures_laid"])}, bones used {show(p["bones_used"], q["bones_used"])}, bones a point {show(p["most_bones_a_point"], q["most_bones_a_point"])}, shapes {show(len(p["shapes"]), len(q["shapes"]))}, {moved}')
        must(p['shapes'] == q['shapes'], k + ': other face shapes'); must(p['colour_layers'] == q['colour_layers'] and p['pictures_laid'] == q['pictures_laid'], k + ': other layers')
        must(k in ('LOD1', 'Shadow') or set(p['colour_codes']) == set(q['colour_codes']), k + ': other colour codes')      # a simplified body may or may not keep a small gem
        if group == 'meshes': must(q['triangles'] <= LIMIT[k], f'{k}: {q["triangles"]} triangles, limit {LIMIT[k]}')
n = sum(q['triangles'] for q in b['page_meshes'].values()); must(20000 <= n <= (27300 if WHO == 'healer' else 27000), f'the results page: {n} triangles')
say('| clip | from | seconds | hit | lowest point mm | feet lowest mm | bones moved by at most |'); say('|---|---|---|---|---|---|---|')
for part in ('match', 'page'):
    p, q = a[part]['clips'], b[part]['clips']; must(set(p) <= set(q), f'{part}: lost clips {sorted(set(p) - set(q))}')
    for c in sorted(set(p) | set(q)):
        if c not in q or c not in p: say(f'| {c} | {"new" if c in q else "LOST"} |'); continue
        x, y = p[c], q[c]; must(abs(x['seconds'] - y['seconds']) < 1e-3, f'{c}: {x["seconds"]} s became {y["seconds"]} s'); M, N = A[f'{part}|{c}'], B[f'{part}|{c}']; move = 'another length'
        if M.shape == N.shape:
            D = 1000 * np.maximum(np.linalg.norm(M[..., :3] - N[..., :3], axis=2), np.linalg.norm(M[..., 3:] - N[..., 3:], axis=2)); f, k = np.unravel_index(D.argmax(), D.shape); first = np.nonzero(D.max(1) > 1)[0]
            still |= {c} if D.max() < .2 else set(); move = 'not at all' if D.max() < .2 else f'{D.max():.1f} mm ({a[part]["bones"][k]}, frame {f}' + (f'; over 1 mm from frame {first[0]})' if len(first) else ')')
        must(y['lowest_mm'] >= min(-1, x['lowest_mm'] - 1.5), f'{c}: now {y["lowest_mm"]} mm into the ground, was {x["lowest_mm"]}')
        hit = f'{rows[c][1]} s (frame {rows[c][1] * 60:.1f})' if c in rows else ''
        say(f'| {c} | {came["from"][c] if part == "match" else f"the kit, {WHO} {VERSION}, for the results page"} | {show(x["seconds"], y["seconds"])} | {hit} | {show(x["lowest_mm"], y["lowest_mm"])} | {show(x["feet_lowest_mm"], y["feet_lowest_mm"])} | {move} |')
say('weapon ' + ', '.join(f'{k} {show(a["swing"][k], b["swing"][k])}' for k in b['swing'])); must(b['swing']['into_the_hit_m'] >= .6 and b['swing']['after_the_hit_m'] >= .4, 'the weapon travels too little'); must(a['swing']['clip'] == b['swing']['clip'], 'another swing')
say('ground speed m/s ' + ', '.join(f'{c} {show(a["ground_speed"][c], v)}' for c, v in b['ground_speed'].items()))
for k, q in b['pictures'].items():
    p = a['pictures'][k]; say(f'picture {k}: ' + ', '.join(f'{x} {show(p[x], q[x])}' for x in q)); must(p['size'] == q['size'], k + ': another size')
    for x in ('team_cloth', 'team_light', 'blue_crystal'): must(abs(p[x] - q[x]) <= max(.002, .1 * p[x]), f'picture {k}: {x} {p[x]} became {q[x]}')
say('bytes', {k: show(a['bytes'][k], v) for k, v in b['bytes'].items()}); say(f'face shapes off by {came["round_trip"]["shape_mm"]} mm, round trip {came["round_trip"]["worst_mm"]} mm, results page {page["worst_mm"]} mm')
# ---- the numbers other files hold of these
code = open(GAME + '/Runtime/View/Anim/ClassStrides.cs').read()
for c, s in came['stride'].items():
    m = re.search(rf'new Row\("{NEW}\.fbx", "{c}", ([\d.]+)f, ([\d.]+)f, ([\d.]+)f, ([\d.]+)f\)', code); must(m is not None, f'no ClassStrides row for {c}')
    if not m: continue
    now = [float(x) for x in m.groups()]; want = [s['seconds'], s['speed'], s['left_plant'], s['lift']]
    if c in still: say(f'ClassStrides {c}: {now} stays, the clip is the same'); continue
    if c in ('StrafeL', 'StrafeR'): want[1:3] = now[1:3]                     # both feet are down for two or three frames: speed and plant were set by hand in that file, look at them
    say(f'ClassStrides {c}: {now}' + (' stays' if max(abs(x - y) for x, y in zip(now, want)) < 1e-3 else f' SHOULD BE {want}'))
stage = re.search(r'case ClassId\.' + NEW[:-3] + r': return won \? new Stand\(([^)]*)\) : new Stand\(([^)]*)\)', open(GAME + '/Runtime/Menus/ResultStage.cs').read())
for t, g in zip(('win', 'loss'), stage.groups()):
    now = [float(x.strip().rstrip('f')) for x in g.split(',')]; want = [float(x) for x in page['stand'][t].values()]; say(f'ResultStage {t}: {now}' + (' stays' if max(abs(x - y) for x, y in zip(now, want)) < 1e-3 else f' SHOULD BE {want}'))
say('PROBLEMS: ' + '; '.join(bad) if bad else 'NO PROBLEMS'); sys.exit(1 if bad else 0)
