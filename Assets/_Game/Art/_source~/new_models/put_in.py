"""One command puts a fighter's new file from the character kit into the game:
    python3 -I put_in.py farmer v4 KIT_DIR SCRATCH_DIR [--was GIT_REF] [--measure-only]
(farmer, miner, warrior, demolitionist, builder, healer; v4 = the kit's out/farmer_v4.blend and farmer_match_v4.glb.)
It copies what it needs out of the kit, which is only read; writes the version in versions.json; builds the match model (build_fighter.py)
and the results page's model and clips (build_victory.py) over the files in Art/<Name>New, whose .meta files stay; reads the files before
(GIT_REF, origin/release/paid-demo if not given) and after back in (measure_fighter.py); and prints one table: every clip, where it comes from,
its length, its hit, how far any bone moved. Exit 1: something the game had is gone or a limit is broken. It ends with the lines of C# whose
numbers come from these files, as they are and as they should be: ClassStrides.cs and ResultStage.StandOf."""
import json, os, re, shutil, subprocess, sys
HERE = os.path.dirname(os.path.abspath(__file__)); GAME = os.path.normpath(HERE + '/../../..'); REPO = os.path.normpath(GAME + '/../..')
if 'bpy' in sys.modules or '--inside' in sys.argv:                          # inside Blender: the jobs one after another
    import runpy, traceback
    sys.dont_write_bytecode = True; sys.path.insert(0, HERE); jobs = json.load(open(sys.argv[-1])); bad = 0
    for script, args in jobs:
        sys.argv = ['blender', '--', *args]
        try: runpy.run_path(f'{HERE}/{script}', run_name='__main__'); print('JOB OK', script, flush=True)
        except BaseException: traceback.print_exc(); print('JOB BAD', script, flush=True); bad = 1; break
        for m in ('build_hero', 'cast', 'page_room'): sys.modules.pop(m, None)
    sys.stdout.flush(); os._exit(bad)
WHO, VERSION, KIT, SCRATCH = sys.argv[1:5]; WAS = sys.argv[sys.argv.index('--was') + 1] if '--was' in sys.argv else 'origin/release/paid-demo'
assert WHO in ('miner', 'warrior', 'farmer', 'demolitionist', 'builder', 'healer') and re.fullmatch(r'v\d+', VERSION) and os.path.isabs(SCRATCH) and os.path.isdir(KIT)
NEW = {'demolitionist': 'Demolitions'}.get(WHO, WHO.capitalize()) + 'New'; FILES = [f'{NEW}.fbx', f'{NEW}_Hero.fbx', f'{NEW}_Victory.fbx', f'{NEW}_HeroBase.png', f'{NEW}_HeroFace.png', f'Resources/{NEW}/{NEW}_Base.png', f'Resources/{NEW}/{NEW}_FaceBase.png']
os.makedirs(SCRATCH + '/out', exist_ok=True); before = f'{SCRATCH}/before'; kit = f'{SCRATCH}/kit'

def git(*a): return subprocess.run(['git', '-C', REPO, *a], check=True, capture_output=True).stdout
for f in FILES:                                                             # the files as they were, pictures and models through git's large file store
    to = f'{before}/{NEW}/{f}'; assert not os.path.islink(before); os.makedirs(os.path.dirname(to), exist_ok=True); data = git('show', f'{WAS}:Assets/_Game/Art/{NEW}/{f}')
    if data.startswith(b'version https://git-lfs'): data = subprocess.run(['git', '-C', REPO, 'lfs', 'smudge'], input=data, check=True, capture_output=True).stdout
    assert len(data) > 1000, to; open(to, 'wb').write(data)
if '--measure-only' not in sys.argv:
    need = [f'characters/{WHO}/character.py', f'characters/{WHO}/out/{WHO}_{VERSION}.blend', f'characters/{WHO}/out/{WHO}_match_{VERSION}.glb'] + (['characters/healer/v3/healer_falls_v3.blend'] if WHO == 'healer' else [])
    assert not os.path.islink(kit) and not os.path.islink(kit + '/shared') and not os.path.realpath(SCRATCH).startswith(os.path.realpath(KIT))      # nothing is ever written into the kit
    for f in need: os.makedirs(os.path.dirname(f'{kit}/{f}'), exist_ok=True); shutil.copyfile(f'{KIT}/{f}', f'{kit}/{f}')
    shutil.copytree(f'{KIT}/shared', f'{kit}/shared', dirs_exist_ok=True, ignore=shutil.ignore_patterns('__pycache__', '*.blend*', '*.png', '*.glb', '*.jpg', '*.mp4', '*.hdr', '*.exr'))
    v = json.load(open(HERE + '/versions.json')); v[WHO] = VERSION; open(HERE + '/versions.json', 'w').write(json.dumps(v, indent=1) + '\n')
feel = open(GAME + '/Sim/Demo/DemoHooks.Feel.cs').read(); rows = {m[1]: [float(x) for x in m.groups()[1:]] for m in re.finditer(rf'File = "{NEW}\.fbx", Clip = "(\w+)", HoldAt = ([\d.]+), HitAt = ([\d.]+), DoneAt = ([\d.]+)', feel)}
swing = next(c for c in rows if c != 'Mend'); T = [str(x) for x in rows[swing]]
jobs = ([] if '--measure-only' in sys.argv else [('build_fighter.py', [WHO, kit, SCRATCH + '/out', GAME]), ('build_victory.py', [WHO, kit, SCRATCH + '/out', GAME])]) + [
    ('measure_fighter.py', [WHO, before, f'{SCRATCH}/out/{WHO}_before.npz', *T]), ('measure_fighter.py', [WHO, GAME + '/Art', f'{SCRATCH}/out/{WHO}_after.npz', *T])]
json.dump(jobs, open(f'{SCRATCH}/out/{WHO}_jobs.json', 'w')); BLENDER = '/Applications/Blender.app/Contents/MacOS/Blender'; heavy = os.path.expanduser('~/bin/cm-heavy')
with open(f'{SCRATCH}/out/{WHO}_build.log', 'w') as L:
    code = subprocess.run((['python3', '-I', heavy, 'blender'] if os.path.exists(heavy) else []) + [BLENDER, '-b', '--factory-startup', '-P', os.path.abspath(__file__), '--', '--inside', f'{SCRATCH}/out/{WHO}_jobs.json'], stdout=L, stderr=L).returncode
if code: print(f'the build stopped ({code}): {SCRATCH}/out/{WHO}_build.log'); sys.exit(1)
subprocess.run(['python3', HERE + '/compare_fighter.py', WHO, NEW, f'{SCRATCH}/out', GAME, json.dumps(rows), VERSION], check=True)
