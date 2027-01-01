"""blender -b --factory-startup -P dump_props.py -- <game Art folder> <out folder>   The meshes of Art/Props as npz, in Unity's axes."""
import bpy,sys,os,json,numpy as np
ART,OUT=sys.argv[sys.argv.index('--')+1:][:2]; os.makedirs(OUT,exist_ok=True)
U=lambda a:np.stack([-a[:,0],a[:,2],-a[:,1]],1)
def arrays(m,M,rest=None):
    """per corner: position, normal, outline direction (averaged over corners that meet at rest), smooth normal, colour, uv"""
    m.calc_loop_triangles(); n=len(m.loops); vi=np.empty(n,int); m.loops.foreach_get('vertex_index',vi); co=np.empty(len(m.vertices)*3); m.vertices.foreach_get('co',co); co=co.reshape(-1,3)@M[:3,:3].T+M[:3,3]
    N=np.empty(n*3); m.corner_normals.foreach_get('vector',N); N=N.reshape(-1,3)@M[:3,:3].T; N/=np.maximum(np.linalg.norm(N,axis=1,keepdims=True),1e-9)
    uv=np.zeros(n*2); 
    if m.uv_layers: m.uv_layers[0].data.foreach_get('uv',uv)
    uv=uv.reshape(-1,2); C=np.ones((n,4)); C[:,3]=0
    if m.color_attributes:
        c=m.color_attributes[0]; b=np.empty(len(c.data)*4); c.data.foreach_get('color_srgb',b); b=b.reshape(-1,4); C=b if c.domain=='CORNER' else b[vi]
    T=np.empty(len(m.loop_triangles)*3,int); m.loop_triangles.foreach_get('loops',T); T=T.reshape(-1,3)
    return dict(P=U(co)[vi],N=U(N),C=C,uv=uv,T=T[:,::-1],vi=vi,R=(co if rest is None else rest)[vi])
def finish(a):
    key=np.unique(np.round(a['R']*1e4).astype(int),axis=0,return_inverse=True)[1].ravel(); full=np.concatenate([key[:,None],np.round(a['N']*1e3).astype(int),np.round(a['uv']*1e5).astype(int)],1)
    first=np.unique(full,axis=0,return_index=True)[1]; k=key.max()+1; S=np.zeros((k,3)); np.add.at(S,key[first],a['N'][first]); l=np.linalg.norm(S,axis=1,keepdims=True); O=np.where(l>1e-4,S/np.maximum(l,1e-9),0)[key]; O=np.where((np.abs(O).sum(1)>0)[:,None],O,a['N'])
    order=np.argsort(key[first]); f=first[order]; ks=key[f]; st=np.searchsorted(ks,np.arange(k)); en=np.searchsorted(ks,np.arange(k),side='right'); SN=a['N'].copy()
    for i in first:
        q=f[st[key[i]]:en[key[i]]]; nn=a['N'][q]; s=nn[nn@a['N'][i]>.5].sum(0); a_=np.linalg.norm(s); SN[i]=s/a_ if a_>1e-6 else SN[i]
    inv=np.unique(full,axis=0,return_inverse=True)[1].ravel(); SN=SN[first][inv]
    return dict(P=a['P'].astype('f'),N=SN.astype('f'),F=a['N'].astype('f'),O=O.astype('f'),C=a['C'].astype('f'),uv=a['uv'].astype('f'),T=a['T'].astype('i'),unique=len(first))
def load(path): bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.wm.fbx_import(filepath=path) if 'New' not in path else bpy.ops.import_scene.fbx(filepath=path)
info={}
for f in sorted(os.listdir(ART+'/Props')):
    if not f.endswith('.fbx'): continue
    load(f'{ART}/Props/{f}')
    for o in bpy.data.objects:
        if o.type=='MESH': a=finish(arrays(o.data,np.array(o.matrix_world))); np.savez(f'{OUT}/{o.name}.npz',**a); info[o.name]=dict(tris=len(a['T']),lo=a['P'].min(0).round(3).tolist(),hi=a['P'].max(0).round(3).tolist(),codes=sorted(set(np.round(a['C'][:,3]*8).astype(int).tolist())),src=f)
print('DUMPED',len(info))
