"""The hatchling's worried face: blender -b --factory-startup -P worried_hatchling.py -- KIT_SCRIPTS_DIR HATCHLING_BLEND OUT_BLEND [DROP MID TOP TILT PUP]
The kit's own trouble.py makes the shape "Troubled" for the grown one and the juvenile; this gives it the hatchling's row of numbers
(mouth corners down, middle up, where the lip stops moving, brow slope, pupil size) and nothing else."""
import sys
kit, src, out, *row = sys.argv[sys.argv.index('--') + 1:]
row = tuple(float(x) for x in row) or (10.5, 2.0, -.5, 48, .55)
sys.path.insert(0, kit); sys.argv = ['trouble', '--', src, out]
s = open(f'{kit}/trouble.py').read()
for a, b in (("juvenile=(", f'hatchling={row},juvenile=('), ("bpy.data.objects['Kaiju']", "[o for o in bpy.data.objects if 'stage' in o and o.type == 'MESH'][0]")):
    assert s.count(a) == 1, a; s = s.replace(a, b)
exec(compile(s, f'{kit}/trouble.py', 'exec'), {'__file__': f'{kit}/trouble.py', '__name__': 'trouble'})
# As the kit ships a body: its own notes on it taken off, saved again.
import bpy
ob = [o for o in bpy.data.objects if 'stage' in o and o.type == 'MESH'][0]; ob.data.shape_keys.key_blocks['Troubled'].value = 0
# Which polygons are crystals and eyes, whole parts by the kit's names, so that they change colour as a whole (build_young_kaiju.py).
WHOLE = ('Ear', 'Crown', 'Back', 'EggX', 'KneeX', 'TailX', 'TailXa', 'TailXb', 'Ridge', 'Eye')
names = [''.join(c for c in p.split('.')[0] if not c.isdigit()) in WHOLE for p in ob['parts']]; pid = ob.data.attributes['pid'].data
flags = [names[pid[i].value] for i in range(len(ob.data.polygons))]; ob.data.attributes.new('crystal', 'BOOLEAN', 'FACE').data.foreach_set('value', flags); print('crystal polygons', sum(flags), sorted({p.split('.')[0] for p in ob['parts']}))
eyes = [ob['parts'][pid[i].value].startswith('Eye') for i in range(len(flags))]; ob.data.attributes.new('eye', 'BOOLEAN', 'FACE').data.foreach_set('value', eyes)
for k in ('zone', 'pid'): ob.data.attributes.remove(ob.data.attributes[k])
for k in list(ob.keys()): del ob[k]
used = {g.group for v in ob.data.vertices for g in v.groups}
for g in [g for g in ob.vertex_groups if g.index not in used]: ob.vertex_groups.remove(g)
bpy.ops.wm.save_as_mainfile(filepath=out, compress=True)
