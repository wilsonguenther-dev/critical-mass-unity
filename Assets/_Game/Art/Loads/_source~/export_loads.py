"""blender -b --factory-startup -P export_loads.py -- <folder with load_*.npz> <out.fbx>   One mesh a part: CarriedLoad_<kind>_<size>_<Arms|Body>.
Vertex colour 'Col' with the props' own mask codes in alpha; the corners keep the props' normals."""
import bpy,sys,glob,os,numpy as np
src,out=sys.argv[sys.argv.index('--')+1:][:2]; bpy.ops.wm.read_factory_settings(use_empty=True); total=0
back=lambda a:np.stack([-a[:,0],-a[:,2],a[:,1]],1)
for f in sorted(glob.glob(src+'/load_*.npz')):
    d=np.load(f); n='CarriedLoad_'+os.path.basename(f)[5:-4]; P,N,T=back(d['P']),back(d['N']),d['T'][:,::-1]; key,at=np.unique(np.round(P,5),axis=0,return_inverse=True); at=at.ravel(); F=at[T]; ok=(F[:,0]!=F[:,1])&(F[:,1]!=F[:,2])&(F[:,0]!=F[:,2]); T,F=T[ok],F[ok]
    same=np.unique(np.sort(F,1),axis=0,return_index=True)[1]; same.sort(); T,F=T[same],F[same]
    me=bpy.data.meshes.new(n); me.from_pydata([tuple(map(float,p)) for p in key],[],[tuple(map(int,t)) for t in F]); assert len(me.polygons)==len(F); c=T.ravel()
    a=me.color_attributes.new('Col','BYTE_COLOR','CORNER'); a.data.foreach_set('color_srgb',d['C'][c].astype('f').ravel()); me.color_attributes.active_color=a; me.color_attributes.render_color_index=0
    me.normals_split_custom_set([tuple(map(float,v)) for v in N[c]]); ob=bpy.data.objects.new(n,me); bpy.context.scene.collection.objects.link(ob); ob.select_set(True); total+=len(F); print('LOAD',n,len(F),P.min(0).round(2),P.max(0).round(2))
r=bpy.ops.export_scene.fbx(filepath=out,use_selection=True,object_types={'MESH'},use_mesh_modifiers=False,apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',global_scale=1.0,axis_forward='-Z',axis_up='Y',bake_space_transform=True,mesh_smooth_type='OFF',use_tspace=False,colors_type='SRGB',prioritize_active_color=True,add_leaf_bones=False,bake_anim=False,use_custom_props=False,path_mode='AUTO',embed_textures=False)
assert 'FINISHED' in r; bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=out)
for ob in sorted(bpy.data.objects,key=lambda o:o.name): v=np.array([ob.matrix_world@x.co for x in ob.data.vertices]); c=np.array([x.color_srgb[3] for x in ob.data.color_attributes[0].data]); print('BACK',ob.name,len(ob.data.polygons),v.min(0).round(2),v.max(0).round(2),'codes',sorted(set((c*8).round().astype(int))))
print('DONE',total)
