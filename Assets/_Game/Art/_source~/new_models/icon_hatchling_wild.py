"""The small pictures of the frightened, purple baby, made with the kit's own icon.py and iconpost.py.
1. blender -b --factory-startup -P icon_hatchling_wild.py -- KIT_SCRIPTS_DIR RIGGED_HATCHLING_BLEND SCRATCH_DIR
2. python3 icon_hatchling_wild.py post KIT_SCRIPTS_DIR SCRATCH_DIR ASSETS_GAME_DIR"""
import sys, os
HERE = os.path.dirname(os.path.abspath(__file__))
ROW = (10.5, 2.0, -.5, 48, .55)                      # as in worried_hatchling.py
if 'post' in sys.argv[1:2]:
    from PIL import Image
    kit, tmp, game = sys.argv[2:5]; icons = f'{game}/Resources/UI/Icons'
    s = open(f'{kit}/iconpost.py').read()
    for a, b in (("os.path.expanduser('~/cm-demo/Assets/_Game/Resources/UI/Icons/kaiju-hatchling@4x.png')", repr(f'{icons}/kaiju-hatchling@4x.png')), ('../w3/icon_head.png', f'{tmp}/wild_head.png'),
                 ('../w3/icon_body.png', f'{tmp}/wild_body.png'), ("f'../kaiju-hatchling{t}.png'", f"f'{icons}/kaiju-hatchling-wild{{t}}.png'"), ('../w3/icon_check.jpg', f'{tmp}/wild_check.jpg')):
        assert s.count(a) == 1, a; s = s.replace(a, b)
    exec(compile(s, 'iconpost', 'exec'), {'__name__': 'iconpost'})
    # The results page's picture has the frame of the one it stands in for.
    old = Image.open(f'{game}/Resources/UI/Menu/bold-hatchling.png').convert('RGBA'); new = Image.open(f'{icons}/kaiju-hatchling-wild@4x.png').convert('RGBA'); box = old.getchannel('A').getbbox(); cut = new.crop(new.getchannel('A').getbbox())
    k = min((box[2] - box[0]) / cut.width, (box[3] - box[1]) / cut.height); cut = cut.resize((round(cut.width * k), round(cut.height * k)), Image.LANCZOS); out = Image.new('RGBA', old.size, (0, 0, 0, 0))
    out.paste(cut, ((box[0] + box[2] - cut.width) // 2, box[3] - cut.height)); out.save(f'{game}/Resources/UI/Menu/bold-hatchling-wild.png'); sys.exit()
kit, src, tmp = sys.argv[sys.argv.index('--') + 1:][:3]; sys.path.insert(0, kit); blend = f'{tmp}/wild_icon.blend'
s = open(f'{kit}/trouble.py').read().replace('juvenile=(', f'hatchling={ROW},juvenile=(', 1); sys.argv = ['trouble', '--', src, blend, '1']
exec(compile(s, 'trouble', 'exec'), {'__file__': f'{kit}/trouble.py', '__name__': 'trouble'})
import bpy, numpy as np
P = {}
for i in bpy.data.images:
    if i.size[0] >= 512: a = np.empty(i.size[0] * i.size[1] * 4, np.float32); i.pixels.foreach_get(a); P['glow' if 'glow' in i.name else 'base'] = (i, a.reshape(-1, 4))
sys.path.insert(0, HERE); from common import tri_pixels
WHOLE = ('Ear', 'Crown', 'Back', 'EggX', 'KneeX', 'TailX', 'TailXa', 'TailXb', 'Ridge', 'Eye')   # as in worried_hatchling.py
ob = [o for o in bpy.data.objects if 'stage' in o and o.type == 'MESH'][0]; n = P['base'][0].size[0]; pid = ob.data.attributes['pid'].data
names = [''.join(c for c in p.split('.')[0] if not c.isdigit()) in WHOLE for p in ob['parts']]; lit = np.zeros((n, n), np.float32)
for poly, _, y, x in tri_pixels(ob, n, .6):
    if names[pid[poly].value]: lit[y, x] = 1
lit = lit.reshape(-1, 1)
def purple(l):
    c = np.clip(np.array([.561, .239, .949], np.float32) * (.35 + l), 0, 1); t = np.clip((l - .88) / .12, 0, 1); t = .8 * t * t * (3 - 2 * t); return c * (1 - t) + np.array([.93, .86, 1], np.float32) * t
for i, a in P.values():                              # what glows goes purple, as bright as it was (CMToonKaijuFear)
    l = a[:, :3] @ np.array([.3, .59, .11], np.float32); m = lit * np.clip((l - .1) / .15, 0, 1)[:, None]
    a[:, :3] = a[:, :3] * (1 - m) + purple(l[:, None]) * m; i.pixels.foreach_set(a.ravel()); i.update(); i.pack()
bpy.ops.wm.save_as_mainfile(filepath=blend, compress=True)
s = open(f'{kit}/icon.py').read().replace("['Body','Scute','Arm','Shoulder','ShoulderMoss']", "['Body','Scute']"); sys.argv = ['icon', '--', blend, f'{tmp}/wild']
exec(compile(s, 'icon', 'exec'), {'__file__': f'{kit}/icon.py', '__name__': 'icon'})
