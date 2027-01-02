"""The kaiju's pictures at twice the grain, for build_kaiju_adult.py, build_young_kaiju.py and build_kaiju_egg.py:
  blender -b --factory-startup -P fine_kaiju_pictures.py -- PAINTER_DIR STAGE REF_BLEND OLD_SIDE OUT_PREFIX
STAGE and OLD_SIDE: adult 1024, hatchling 1024, juvenile 1024, egg 512. PAINTER_DIR holds the scripts that painted them, REF_BLEND the match model they were painted on.
The painter works every texel out from its place on the body, so the same mesh, patches and seeds on a finer grid are the same picture, only sharper.
First at OLD_SIDE, the control: it has to equal the picture in REF_BLEND, or the painter was changed since and nothing is written. Then at twice that.
Out: PREFIX_fine.npz (base, glow, mask, corr; first row = lowest v) and, for the adult, PREFIX_moss.npy (his moss edge at OLD_SIDE, 0..1, a half on the edge).
Two minutes each. Lines keep the width they had, and single bright texels of the edge bake, where two triangles of one flat face meet, take the middle of their 25 neighbours."""
import sys,os,time; D,stage,ref,was,out=sys.argv[sys.argv.index('--')+1:][:5]; was=int(was); sys.path.insert(0,D); t0=time.time()
import bpy, numpy as np
if stage=='egg': exec(compile(open(D+'/egg_model.py').read(),D+'/egg_model.py','exec'))
else:
    bpy.ops.wm.read_factory_settings(use_empty=True); import lib, model, bake, paintk; P,T=model.build(stage,1)
import bake, paintk; ob,LOC=bake.join(P,'K')
with bpy.data.libraries.load(ref) as (a,d): d.objects=list(a.objects); d.images=list(a.images)
old=max((x for x in d.objects if x and x.type=='MESH'),key=lambda x:len(x.data.vertices)); me,mo=ob.data,old.data
def get(c,n,k,t=np.float32): x=np.empty(len(c)*k,t); c.foreach_get(n,x); return x
assert len(me.vertices)==len(mo.vertices) and len(me.loops)==len(mo.loops),(len(me.vertices),len(mo.vertices)); print('OUT points',len(me.vertices),'largest difference m %.6f'%abs(get(me.vertices,'co',3)-get(mo.vertices,'co',3)).max(),'same corners',(get(me.loops,'vertex_index',1,np.int32)==get(mo.loops,'vertex_index',1,np.int32)).all())
if not me.uv_layers: me.uv_layers.new(name='UVMap')
me.uv_layers[0].uv.foreach_set('vector',get(mo.uv_layers[0].uv,'vector',2)); bpy.context.view_layer.objects.active=ob; ob.select_set(True)
def px(i): a=np.empty(i.size[0]*i.size[1]*4,np.float32); i.pixels.foreach_get(a); return a.reshape(i.size[1],i.size[0],4)[...,:3]
REF={k:px(i) for i in d.images if i and i.size[0]==was for k in('base','glow') if k in i.name}; paintk.paint.was=was
def calm(B,G,res):   # single bright texels where two triangles of one flat face meet: away from a real edge the middle one of 25 counts
    e=B[...,1]; ok=G[...,14]>0; S_=np.stack([np.where(np.roll(ok,(y,x),(0,1)),np.roll(e,(y,x),(0,1)),np.nan) for y in range(-2,3) for x in range(-2,3)])
    with np.errstate(all='ignore'): m=np.nanmedian(S_,0)
    far=ok&(G[...,15]>1.4); print('OUT calmed',int((far&(abs(m-e)>.05)).sum()),'of',int(ok.sum())); B[...,1]=np.where(far,m,e)
for res in (was,2*was):
    paintk.paint.fld=None
    G=bake.raster(ob,LOC,res); B=bake.bake_ao(ob,res,None,256 if res>was and stage!='adult' else 16);   # 16 a texel at the finer grid left speckles where pieces touch, plainest on the egg; the grown one's picture shows none and stays as it is
    B[...,1]=bake.bake_edge(ob,res)
    if res>was: calm(B,G,res)
    O,E=paintk.paint(G,B,P,T,res); cov=G[...,14]>0; fld=paintk.paint.fld
    half=lambda a:a if res==was else a.reshape(was,2,was,2,3).mean((1,3))
    for k,v in(('base',O),('glow',E)): x=abs(half(v)-REF[k])*255; print('OUT',stage,res,k,'against the shipped one: mean %.2f'%x.mean(),'share of texels off by more than 2: %.2f%%'%(100*(x.max(-1)>2).mean()),'%.0f s'%(time.time()-t0),flush=True)
    if res==was:
        assert all((abs(half(v)-REF[k]).max(-1)>3/255).mean()<.001 for k,v in(('base',O),('glow',E))),'the control is not the shipped picture'
        if fld is not None:      # the edge of the moss as a soft height; the gaps between the patches are filled from their neighbours
            F=np.full((res,res),np.nan,np.float32); F[fld[0]]=fld[1]; ok=~np.isnan(F); V=np.where(ok,np.clip(.5+np.nan_to_num(F,nan=0)*2,0,1),0)
            for _ in range(6):
                a=np.zeros_like(V); c=np.zeros(V.shape)
                for s,x in((1,0),(-1,0),(1,1),(-1,1)): k=np.roll(ok,s,x); a+=np.roll(V,s,x)*k; c+=k
                n=~ok&(c>0); V[n]=a[n]/c[n]; ok|=n
            np.save(out+'_moss.npy',np.round(V*255)/255)
    else: np.savez_compressed(out+'_fine.npz',base=O.astype(np.float32),glow=E.astype(np.float32),mask=paintk.paint.mask.astype(np.float32),corr=paintk.paint.corr.astype(np.float32))
