"""Blender -b --factory-startup -P export_fbx.py -- <folder> [names]
Writes every piece of polish_kit.py as <name>.fbx: vertex colour 'Col' (alpha x 8 = mask code), one material slot, own normals; then reads each back."""
import bpy, sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import polish_kit as K
A = sys.argv[sys.argv.index('--') + 1:]; OUT = A[0]; bad = 0
for name in A[1:] or K.SET:
    bpy.ops.wm.read_factory_settings(use_empty=True); P, T, C, k, N = K.make(name); me = bpy.data.meshes.new(name)
    me.from_pydata([(p[0], -p[2], p[1]) for p in P], [], [tuple(int(v) for v in t) for t in T]); assert len(me.polygons) == len(T)
    at = np.array([l.vertex_index for l in me.loops]); c = me.color_attributes.new('Col', 'BYTE_COLOR', 'CORNER'); c.data.foreach_set('color_srgb', np.c_[C[at], k[at] / 8.].astype('f').ravel()); me.color_attributes.active_color = c; me.color_attributes.render_color_index = 0
    me.normals_split_custom_set([(N[i][0], -N[i][2], N[i][1]) for i in at]); me.materials.append(bpy.data.materials.new('CM_Toon')); me.uv_layers.new(name='UVMap')
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob); ob.select_set(True); me.update(); f = os.path.join(OUT, name + '.fbx')
    r = bpy.ops.export_scene.fbx(filepath=f, use_selection=True, object_types={'MESH'}, use_mesh_modifiers=False, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', global_scale=1.0,
        axis_forward='-Z', axis_up='Y', bake_space_transform=True, mesh_smooth_type='OFF', use_tspace=False, colors_type='SRGB', prioritize_active_color=True, add_leaf_bones=False, bake_anim=False, use_custom_props=False, path_mode='AUTO', embed_textures=False)
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.wm.fbx_import(filepath=f); o = bpy.data.objects[0]; m = o.data; v = np.array([o.matrix_world @ x.co for x in m.vertices]); v = v[:, [0, 2, 1]] * (1, 1, -1); a = np.array([d.color_srgb[3] for d in m.color_attributes[0].data])
    ok = len(m.polygons) == len(T) and np.abs(v.min(0) - P.min(0)).max() < .002 and np.abs(v.max(0) - P.max(0)).max() < .002 and set(np.round(a * 8).astype(int)) == set(k.tolist()) and m.materials[0].name == 'CM_Toon'; bad += not ok
    print('PIECE', name, 'triangles', len(T), 'low', P.min(0).round(2).tolist(), 'high', P.max(0).round(2).tolist(), 'reads back' if ok else 'WRONG')
print('DONE wrong', bad)
