"""Blender -b --factory-startup -P export_fbx.py -- <out.fbx>
Writes the Builder's block set for the game: nine meshes in one file, each standing on the middle of its cell.
Colour: vertex colour 'Col', alpha 0 (a fixed colour). UV0.x: 1 = the outline follows this corner, 0 = no outline (cloth, cracks, timber, mortar)."""
import bpy, sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import builder_blocks as K
out = sys.argv[sys.argv.index('--') + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
SET = [('Wall_' + t.capitalize() + s, 'wall', t, h) for t in ('azure', 'crimson') for h, s in enumerate(('', '_Cracked', '_Broken'))]
SET += [('Course_A', 'course', None, 0), ('Course_B', 'course', None, 0), ('Top', 'top', None, 0)]
for name, kind, team, hurt in SET:
    q = K.make(kind, team, hurt, seed=5 if name == 'Course_B' else 3, mirror=name == 'Course_B'); me = bpy.data.meshes.new('BuilderBlock_' + name)
    me.from_pydata([(p[0], -p[2], p[1]) for p in q['P']], [], [tuple(int(v) for v in t) for t in q['T']])
    at = np.array([l.vertex_index for l in me.loops])
    c = me.color_attributes.new('Col', 'BYTE_COLOR', 'CORNER'); c.data.foreach_set('color_srgb', np.c_[q['C'][at], np.zeros(len(at))].astype('f').ravel()); me.color_attributes.active_color = c
    me.color_attributes.render_color_index = 0
    u = me.uv_layers.new(name='Line'); u.data.foreach_set('uv', np.c_[q['W'][at], np.zeros(len(at))].astype('f').ravel())
    ob = bpy.data.objects.new(me.name, me); bpy.context.scene.collection.objects.link(ob); ob.select_set(True); me.update()
    print('PIECE', ob.name, 'triangles', len(me.polygons), 'from', np.round(q['P'].min(0), 3), 'to', np.round(q['P'].max(0), 3))
r = bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={'MESH'}, use_mesh_modifiers=False, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', global_scale=1.0,
    axis_forward='-Z', axis_up='Y', bake_space_transform=True, mesh_smooth_type='FACE', use_tspace=False, colors_type='SRGB', prioritize_active_color=True, add_leaf_bones=False, bake_anim=False,
    use_custom_props=False, path_mode='AUTO', embed_textures=False)
assert 'FINISHED' in r
# read it back: the same corners, the same colours, the same line marks
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.wm.fbx_import(filepath=out)
for ob in sorted(bpy.data.objects, key=lambda o: o.name):
    me = ob.data; v = np.array([ob.matrix_world @ x.co for x in me.vertices]); c = me.color_attributes[0]; a = np.array([d.color_srgb[:] for d in c.data]); u = np.array([d.uv[:] for d in me.uv_layers[0].data])
    print('BACK', ob.name, 'triangles', len(me.polygons), 'from', v.min(0).round(3), 'to', v.max(0).round(3), 'colours', len(np.unique((a[:, :3] * 255).round(), axis=0)), 'alpha', a[:, 3].min(), a[:, 3].max(), 'line marks', sorted(set(u[:, 0].round(2))))
print('DONE')
