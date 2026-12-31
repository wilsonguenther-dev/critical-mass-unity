"""Shared steps of build_fighter.py and build_young_kaiju.py (headless Blender 5.2): clip baking, FBX export with the game's
recipe (the same call as characters_hy/rig/bake_clips.py), and the round trip that opens the FBX again and compares it."""
import bpy, json, math, os
import numpy as np
from mathutils import Matrix, Vector, Quaternion

def log(*a): print('[new-models]', *a, flush=True)

def use(arm, act):
    arm.animation_data_create()
    arm.animation_data.action = act
    sl = [s for s in act.slots if s.target_id_type == 'OBJECT']
    if sl: arm.animation_data.action_slot = sl[0]

def sample(arm, act, frames):
    """{bone: array(n,4,4)} pose matrices in world space, scale removed."""
    use(arm, act)
    out = {b.name: np.zeros((len(frames), 4, 4)) for b in arm.pose.bones}
    for k, f in enumerate(frames):
        i = math.floor(f); bpy.context.scene.frame_set(int(i), subframe=float(f - i))
        for b in arm.pose.bones:
            m = arm.matrix_world @ b.matrix
            r = m.to_quaternion().to_matrix().to_4x4(); r.translation = m.translation
            out[b.name][k] = np.array(r)
    return out

def rest(arm):
    out = {}
    for b in arm.data.bones:
        m = arm.matrix_world @ b.matrix_local
        r = m.to_quaternion().to_matrix().to_4x4(); r.translation = m.translation
        out[b.name] = np.array(r)
    return out

def write_action(arm, name, poses):
    """A new action from armature-space pose matrices (the armature object is at identity)."""
    act = bpy.data.actions.new(name); act.use_fake_user = True
    slot = act.slots.new(id_type='OBJECT', name=arm.name)
    bag = act.layers.new('L').strips.new(type='KEYFRAME').channelbag(slot, ensure=True)
    n = len(next(iter(poses.values()))); R = rest(arm)
    for b in arm.data.bones:
        P = poses[b.name]; loc = np.zeros((n, 3)); quat = np.zeros((n, 4)); last = None
        rl = np.linalg.inv(R[b.parent.name]) @ R[b.name] if b.parent else R[b.name]
        for k in range(n):
            pl = np.linalg.inv(poses[b.parent.name][k]) @ P[k] if b.parent else P[k]
            m = Matrix((np.linalg.inv(rl) @ pl).tolist()); q = m.to_quaternion()
            if last is not None and q.dot(last) < 0: q.negate()
            last = q; loc[k] = m.translation; quat[k] = q
        arm.pose.bones[b.name].rotation_mode = 'QUATERNION'
        for path, v in ((f'pose.bones["{b.name}"].location', loc), (f'pose.bones["{b.name}"].rotation_quaternion', quat)):
            for i in range(v.shape[1]):
                fc = bag.fcurves.new(path, index=i, group_name=b.name) if False else bag.fcurves.new(path, index=i)
                fc.keyframe_points.add(n)
                co = np.empty(n * 2); co[0::2] = np.arange(n); co[1::2] = v[:, i]
                fc.keyframe_points.foreach_set('co', co)
                fc.keyframe_points.foreach_set('interpolation', [1] * n)
                fc.update()
    return act

def free_bones(arm):
    """In edit mode: no connected bones (a connected bone ignores its location keys), plain parenting."""
    for b in arm.data.edit_bones: b.use_connect = False; b.use_inherit_rotation = True; b.use_local_location = True; b.inherit_scale = 'FULL'

def written(arm, clips, poses, W, R):
    """Worst distance, in mm, between a skin point as wanted and as the new actions play it."""
    worst = 0
    for c, act in clips.items():
        N = len(next(iter(poses[c].values()))); ks = sorted({0, N // 3, N // 2, N - 1}); got = sample(arm, act, ks)
        for i, k in enumerate(ks): worst = max(worst, float(np.abs(skin(W, got, R, i) - skin(W, poses[c], R, k)).max()))
    return round(worst * 1000, 3)

def weights(ob):
    """(names, W[n_verts, n_bones], world positions)"""
    names = [g.name for g in ob.vertex_groups]; W = np.zeros((len(ob.data.vertices), len(names)))
    for v in ob.data.vertices:
        for g in v.groups: W[v.index, g.group] = g.weight
    W /= np.maximum(1e-9, W.sum(1, keepdims=True))
    return names, W, np.array([ob.matrix_world @ v.co for v in ob.data.vertices])

def skin(w, pose, R, k):
    names, W, V = w; H = np.c_[V, np.ones(len(V))]; out = np.zeros((len(V), 3))
    for i, n in enumerate(names):
        if W[:, i].any(): out += W[:, i:i + 1] * (H @ (pose[n][k] @ np.linalg.inv(R[n])).T)[:, :3]
    return out

def tris(ob): ob.data.calc_loop_triangles(); return len(ob.data.loop_triangles)

def copy_mesh(ob, name, target=None):
    """A copy, simplified to `target` triangles."""
    o = ob.copy(); o.data = ob.data.copy(); o.name = o.data.name = name; bpy.context.scene.collection.objects.link(o)
    t = tris(o)
    if target and t > target:
        m = o.modifiers.new('dec', 'DECIMATE'); m.ratio = target / t; m.use_collapse_triangulate = True
        with bpy.context.temp_override(object=o, active_object=o, selected_objects=[o]):
            bpy.ops.object.modifier_move_to_index(modifier='dec', index=0); bpy.ops.object.modifier_apply(modifier='dec')
    return o

def near_body(body, name):
    """The near copy, which alone keeps the body's blend shapes (the worried face), and their names. Blender cannot simplify a
    mesh that has shapes, and far away a face does not read, so `body` itself loses them."""
    keys = body.data.shape_keys; shapes = [k.name for k in keys.key_blocks][1:] if keys else []; o = copy_mesh(body, name); log('blend shapes', shapes)
    if shapes:
        for k in o.data.shape_keys.key_blocks: k.value = 0
        if o.data.shape_keys.animation_data: o.data.shape_keys.animation_data_clear()
        body.shape_key_clear()
    return o, shapes

def shell(ob, name, target, voxel):
    """One closed skin around `ob` in `target` triangles, for a shadow: simplifying a body made of 114 loose parts opens it
    (the first shadow body missed 16% of the outline and its shadow had ragged holes). Bone weights and UVs come from ob."""
    o = ob.copy(); o.data = ob.data.copy(); o.name = o.data.name = name; bpy.context.scene.collection.objects.link(o)
    o.vertex_groups.clear()
    def do(kind, **kw):
        m = o.modifiers.new('m', kind)
        for k, v in kw.items(): setattr(m, k, v)
        with bpy.context.temp_override(object=o, active_object=o, selected_objects=[o]): bpy.ops.object.modifier_apply(modifier=m.name)
    do('REMESH', mode='VOXEL', voxel_size=voxel); do('DECIMATE', ratio=target / tris(o), use_collapse_triangulate=True)
    if not o.data.uv_layers: o.data.uv_layers.new(name=ob.data.uv_layers[0].name)
    for g in ob.vertex_groups: o.vertex_groups.new(name=g.name)
    do('DATA_TRANSFER', object=ob, use_vert_data=True, data_types_verts={'VGROUP_WEIGHTS'}, vert_mapping='POLYINTERP_NEAREST',
       use_loop_data=True, data_types_loops={'UV'}, loop_mapping='POLYINTERP_NEAREST')
    return o

def finish_mesh(ob, arm, smooth_deg=None, face_part=None):
    """Four bones a point at most, a white colour with mask code 0 (the colour comes from the texture), no parent."""
    for v in ob.data.vertices:
        g = sorted(((x.weight, x.group) for x in v.groups), reverse=True); s = sum(a for a, _ in g[:4]) or 1
        for a, i in g[4:]: ob.vertex_groups[i].remove([v.index])
        for a, i in g[:4]: ob.vertex_groups[i].add([v.index], a / s, 'REPLACE')
    me = ob.data
    for a in list(me.color_attributes): me.color_attributes.remove(a)
    c = me.color_attributes.new('Col', 'BYTE_COLOR', 'CORNER'); c.data.foreach_set('color_srgb', [1., 1., 1., 0.] * len(me.loops))
    if face_part:
        from faces import ink_off; ink_off(ob, c)
    me.color_attributes.active_color = c
    if smooth_deg is not None:
        with bpy.context.temp_override(object=ob, active_object=ob, selected_objects=[ob], selected_editable_objects=[ob]):
            if me.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
            bpy.ops.object.shade_smooth_by_angle(angle=math.radians(smooth_deg))
    m = ob.matrix_world.copy(); ob.parent = None; ob.matrix_world = m
    for x in list(ob.modifiers): ob.modifiers.remove(x)
    ob.modifiers.new('Rig', 'ARMATURE').object = arm

def export(path, arm, meshes, clips):
    """One NLA strip per clip: the importer strips "Rig|" and keeps the clip's own name."""
    arm.animation_data.action = None
    for t in list(arm.animation_data.nla_tracks): arm.animation_data.nla_tracks.remove(t)
    for n, act in clips.items():
        t = arm.animation_data.nla_tracks.new(); t.name = n
        s = t.strips.new(n, 0, act); s.name = n
        if act.slots: s.action_slot = [x for x in act.slots if x.target_id_type == 'OBJECT'][0]
    bpy.ops.object.select_all(action='DESELECT')
    for o in [arm] + meshes: o.hide_set(False); o.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.context.scene.frame_set(0)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    # the writer would key every blend shape at 0 in every clip, and the clip would then fight the game for the face
    from io_scene_fbx import export_fbx_bin as fx
    if not hasattr(fx, 'cm_do'):
        fx.cm_do = fx.fbx_animations_do; fx.fbx_animations_do = lambda data, ref, f0, f1, *a, **k: fx.cm_do(data._replace(data_deformers_shape={}, settings=data.settings._replace(bake_anim_step=.5 if f1 % 1 else 1.)), ref, f0, f1, *a, **k)   # half frames only for a clip that ends on one (the hatchling's Slam)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL', global_scale=1.0, axis_forward='-Z', axis_up='Y', bake_space_transform=True,
        add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', use_armature_deform_only=False, armature_nodetype='NULL',
        use_mesh_modifiers=False, mesh_smooth_type='FACE', colors_type='SRGB', use_tspace=False,
        bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=True, bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True, bake_anim_step=1.0, bake_anim_simplify_factor=0.05, use_custom_props=False, path_mode='STRIP')
    # the writer puts the .blend's full path on this computer in the file: write a plain name of the same length over it
    old = bpy.data.filepath.encode(); raw = open(path, 'rb').read(); name = (os.path.basename(path)[:-4] + '.blend').encode()
    if old: open(path, 'wb').write(raw.replace(old, name.ljust(len(old), b'_')))
    log('exported', os.path.basename(path), round(os.path.getsize(path) / 1e6, 2), 'MB')

def round_trip(path, fps, expected, W, R, meshes):
    """Opens the FBX in an empty Blender. expected: {clip: poses}; W, R of the first mesh. Returns a report; raises on a miss."""
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.context.scene.render.fps = fps
    bpy.ops.import_scene.fbx(filepath=path, use_anim=True, ignore_leaf_bones=False, automatic_bone_orientation=False)
    arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]; rep = {'rig': arm.name, 'bones': len(arm.data.bones), 'clips': {}, 'meshes': {}}
    joined = [b.name for b in arm.data.bones if b.use_connect]                 # Blender's reader joins a bone to a parent whose tail touches it, and
    bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT')     # a joined bone hides its location keys; the file still has them
    free_bones(arm); bpy.ops.object.mode_set(mode='OBJECT'); rep['joined_by_reader'] = joined
    acts = {a.name.split('|')[-1]: a for a in bpy.data.actions}
    assert set(acts) >= set(expected), ('clips lost', set(expected) - set(acts))
    assert {b.name for b in arm.data.bones} == set(R), ('bones', {b.name for b in arm.data.bones} ^ set(R))
    R2 = rest(arm)
    # Bone axes may be rolled by the importer; positions and the skin (which only uses pose x inverse rest) may not.
    rep['rest_joint_mm'] = round(1000 * max(np.linalg.norm(R[n][:3, 3] - R2[n][:3, 3]) for n in R), 3)
    for n in meshes:
        o = bpy.data.objects[n]; P = np.array([o.matrix_world @ v.co for v in o.data.vertices])
        rep['meshes'][n] = dict(tris=tris(o), lo=P.min(0).round(4).tolist(), hi=P.max(0).round(4).tolist(), uv=len(o.data.uv_layers), col=len(o.data.color_attributes),
                                bones_per_point=max(len(v.groups) for v in o.data.vertices))
    for n, poses in expected.items():
        N = len(poses['root'] if 'root' in poses else poses['Root']); fr = acts[n].frame_range; ks = sorted({0, N // 5, N // 3, N // 2, 3 * N // 4, N - 1})
        got = sample(arm, acts[n], [fr[0] + k for k in ks]); worst = 0
        for i, k in enumerate(ks): worst = max(worst, float(np.abs(skin(W, got, R2, i) - skin(W, poses, R, k)).max()))
        rep['clips'][n] = dict(seconds=round((fr[1] - fr[0]) / fps, 4), want=round((N - 1) / fps, 4), worst_mm=round(worst * 1000, 3))
        assert abs((fr[1] - fr[0]) - (N - 1)) < .51, (n, 'length', tuple(fr), N)
    rep['worst_mm'] = max(c['worst_mm'] for c in rep['clips'].values())
    return rep

# ---------------------------------------------------------------- texture and mask
def pixels(img):
    a = np.empty(img.size[0] * img.size[1] * 4, np.float32); img.pixels.foreach_get(a); return a.reshape(img.size[1], img.size[0], 4)[..., :3].copy()

def glow_added(base, glow):
    """The picture with its light painted in (added in linear light, as a lit screen shows it)."""
    lin = lambda c: np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
    x = np.clip(lin(base) + lin(glow), 0, 1); return np.where(x <= .0031308, x * 12.92, 1.055 * x ** (1 / 2.4) - .055)

def tri_pixels(ob, size, grow=.6):
    """For every triangle: (polygon index, vertex indices, rows, columns) of the texture pixels it covers."""
    me = ob.data; me.calc_loop_triangles(); uv = me.uv_layers[0].data
    for t in me.loop_triangles:
        p = np.array([uv[l].uv for l in t.loops]) * size - .5
        x0, y0 = np.maximum(np.floor(p.min(0) - grow), 0).astype(int); x1, y1 = np.minimum(np.ceil(p.max(0) + grow), size - 1).astype(int)
        X, Y = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1)); inside = np.ones(X.shape, bool)
        area = (p[1, 0] - p[0, 0]) * (p[2, 1] - p[0, 1]) - (p[1, 1] - p[0, 1]) * (p[2, 0] - p[0, 0]); s = 1 if area >= 0 else -1
        for i in range(3):
            a, b = p[i], p[(i + 1) % 3]; e = b - a; n = np.hypot(*e) or 1
            inside &= s * (e[0] * (Y - a[1]) - e[1] * (X - a[0])) / n >= -grow
        if not inside.any(): c = p.mean(0).round().astype(int).clip(0, size - 1); yield t.polygon_index, tuple(t.vertices), np.array([c[1]]), np.array([c[0]]); continue
        yield t.polygon_index, tuple(t.vertices), Y[inside], X[inside]

def mark_glow(ob, glow, level, lined=()):
    """Mask code 2 (a fixed glow: lit by itself, in its painted colours) on every polygon whose light map is bright on average.
    What hangs on the bones `lined` keeps code 0: its light is in the picture, and it keeps its ink line."""
    lit = {}
    for poly, _, y, x in tri_pixels(ob, glow.shape[0], 0): lit.setdefault(poly, []).append(float(glow[y, x].max(1).mean()))
    c = ob.data.color_attributes['Col'].data; n = 0; k = {ob.vertex_groups[b].index for b in lined}; own = {v.index for v in ob.data.vertices if any(g.group in k and g.weight > .5 for g in v.groups)}
    for p in ob.data.polygons:
        if np.mean(lit[p.index]) > level and not any(v in own for v in p.vertices):
            n += 1
            for l in p.loop_indices: c[l].color_srgb = (1, 1, 1, 2 / 8)
    return n

def mark_crystals(ob):
    """Blue 0 in the vertex colour of every polygon of a whole crystal or eye (worried_hatchling.py names them); mark_glow alone misses
    the faces of a crystal that are painted dark. An eye has green 0 as well: it never takes a side's colour. Nothing else reads the colour of a body that has a picture."""
    a = ob.data.attributes.get('crystal'); n = 0
    if a is None: return 0
    on = [bool(d.value) for d in a.data]; eye = [bool(d.value) for d in ob.data.attributes['eye'].data]; c = ob.data.color_attributes['Col'].data
    for p in ob.data.polygons:
        if on[p.index]:
            n += 1
            for l in p.loop_indices: r, g, _, m = c[l].color_srgb; c[l].color_srgb = (r, 0 if eye[p.index] else g, 0, m)
    for k in ('crystal', 'eye'): ob.data.attributes.remove(ob.data.attributes[k])
    return n

def save_png(path, rgb, alpha):
    """8-bit RGBA, rows bottom-up in, no colour change."""
    import zlib, struct
    a = np.dstack([np.clip(np.round(rgb * 255), 0, 255), alpha]).astype(np.uint8)[::-1]; h, w = a.shape[:2]
    d = a.copy(); d[:, 1:] = a[:, 1:] - a[:, :-1]
    raw = np.hstack([np.ones((h, 1), np.uint8), d.reshape(h, -1)]).tobytes()
    ch = lambda t, b: struct.pack('>I', len(b)) + t + b + struct.pack('>I', zlib.crc32(t + b))
    os.makedirs(os.path.dirname(path), exist_ok=True)
    open(path, 'wb').write(b'\x89PNG\r\n\x1a\n' + ch(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 6, 0, 0, 0)) + ch(b'sRGB', b'\0') + ch(b'IDAT', zlib.compress(raw, 9)) + ch(b'IEND', b''))
