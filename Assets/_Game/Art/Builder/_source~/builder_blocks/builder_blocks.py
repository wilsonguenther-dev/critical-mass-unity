"""The Builder's block set, made by script. Units are world units, x and z from the middle of one cell, y up from the ground.
Footprint 1 x 1. wall = 0.6 high (a short wall). course = 0.45 (one level of a stack), top = 0.45 (the highest level).
Colours are sRGB vertex colours, so the pieces can go through the material that already draws placed blocks."""
import numpy as np
SLATE=[(98,100,110),(88,92,94),(108,107,108),(80,85,92)]; WARM=(141,131,113); CAP=[(190,175,142),(172,159,130)]; MORTAR=(44,45,54); WOOD=(176,120,58); WOODD=(128,84,42); CRACK=(46,42,48)
CLOTH=dict(azure=((30,152,178),(14,98,122)),crimson=((226,82,82),(158,46,56)))
class B:
    def __init__(s): s.P,s.T,s.C,s.W=[],[],[],[]
    def poly(s,p,c,out,w=1.):
        """a flat fan; out = a direction the face must look toward"""
        p=np.asarray(p,float); n=sum(np.cross(p[i]-p[0],p[i+1]-p[0]) for i in range(1,len(p)-1)); p=p[::-1] if n@np.asarray(out,float)<0 else p; k=len(s.P)
        s.P+=list(p); s.C+=[c]*len(p); s.W+=[w]*len(p); s.T+=[(k,k+i,k+i+1) for i in range(1,len(p)-1)]
    def stone(s,x0,x1,z0,z1,y0,y1,b,c,r=None,j=.0,cut=None,lift=(0,0,0,0),light=1.0):
        """a dressed stone: four sides, bevelled upright and top edges, no underside (30 triangles). cut = {corner: size} knocks a corner off."""
        cx,cz,m=(x0+x1)/2,(z0+z1)/2,((x0+x1)/2,(y0+y1)/2,(z0+z1)/2); q=[(x0,z0,1,1),(x1,z0,-1,1),(x1,z1,-1,-1),(x0,z1,1,-1)]; lo,mi,tp=[],[],[]
        for i,(x,z,ix,iz) in enumerate(q):
            k=(cut or {}).get(i,b); d=(r.uniform(0,j) if r is not None else 0); a=(x,z+iz*k),(x+ix*k,z); a=a if i%2==0 else a[::-1]; h=y1-b-(k-b)*.6-lift[i]
            lo.append([(u,y0,v) for u,v in a]); mi.append([(u,h,v) for u,v in a]); tp.append((x+ix*(max(b,k*.62)+d),y1-lift[i],z+iz*(max(b,k*.62)+d)))
        edge=tuple(min(255,int(v*1.13*light)) for v in c); c=tuple(int(v*light) for v in c)
        for i in range(4):
            n=(i+1)%4; f=lambda *p:s.poly(p,c,np.mean(p,0)-m); e=lambda *p:s.poly(p,edge,np.mean(p,0)-np.array(m)+(0,.05,0))
            f(lo[i][0],lo[i][1],mi[i][1],mi[i][0]); f(lo[i][1],lo[n][0],mi[n][0],mi[i][1]); e(mi[i][1],mi[n][0],tp[n],tp[i]); e(mi[i][0],mi[i][1],tp[i])
        s.poly(tp,c,(0,1,0))
    def flat(s,p,y,c): s.poly([(x,y,z) for x,z in p],c,(0,1,0),0.)
def course(s,y0,y1,r,mirror=False,skip=None,b=.05,e=.478):
    """four stones laid like a pinwheel: each side shows one long and one short stone, so any side meets any side"""
    L=[(-e,.16,-e,-.16),(.19,e,-e,.16),(-.16,e,.19,e),(-e,-.19,-.16,e)]; k=r.permutation(4)
    for i,(a,c,d,f) in enumerate(L):
        if mirror: a,c=-c,-a
        col=WARM if k[i]==0 else SLATE[(k[i]+i)%4]
        if skip==i: s.stone(a,c,d,f,y0,y0+(y1-y0)*.42,b,col,r,.03,light=.92); continue
        s.stone(a,c,d,f,y0,y1,b,col,r,.02)
    g=e-.05
    for q in(((-g,-g),(g,-g)),((g,-g),(g,g)),((g,g),(-g,g)),((-g,g),(-g,-g))): (a,b_),(c,d)=q; s.poly([(a,y0,b_),(c,y0,d),(c,y1-.02,d),(a,y1-.02,b_)],MORTAR,(a+c,0,b_+d),0.)
def strip(s,pts,y,w,c):
    """a crack: a thin dark zigzag that runs out to a point at both ends"""
    p=np.asarray(pts,float); t=np.gradient(p,axis=0); t/=np.linalg.norm(t,axis=1,keepdims=True); n=np.c_[-t[:,1],t[:,0]]*w*np.r_[0,np.ones(len(p)-2),0][:,None]*.5
    for i in range(len(p)-1): s.flat([p[i]-n[i],p[i+1]-n[i+1],p[i+1]+n[i+1],p[i]+n[i]],y,c)
def cloth(s,top,team,hurt=0,w=.135):
    """a band of team cloth laid over the block and pinned under its cap; it hangs a little way down the two long faces of the wall"""
    if team is None: return
    c,d=CLOTH[team]; y=top+.012
    for k in(-1,1):
        f=.5*k; hang=(.27,.27) if hurt==0 else (.27,.15) if (hurt==1 and k==1) else (.13,.21); yb=top-.06; end=0 if not(hurt==2 and k==1) else .06
        s.poly([(f*.0+end,y,-w),(f*.0+end*1.6,y,w),(f*.96,y,w),(f*.96,y,-w)],c,(0,1,0),0.); s.poly([(f*.96,y,-w),(f*.96,y,w),(f,yb,w),(f,yb,-w)],c,(k,1,0),0.)
        a,b=yb-hang[0],yb-hang[1]; m=max(a,b)+.07; s.poly([(f,yb,-w),(f,a+.05,-w),(f,m+.05,0),(f,b+.05,w),(f,yb,w)][:5],c,(k,0,0),0.); 
        for p in([(f,a+.05,-w),(f,a,-w),(f,m,0),(f,m+.05,0)],[(f,b+.05,w),(f,b,w),(f,m,0),(f,m+.05,0)]): s.poly(p,d,(k,0,0),0.)
def cap(s,y1,r,hurt=0,h=.15,e=.492):
    """two pale slabs with a joint off the middle; timber ends of the lifting beams show under them"""
    y0=y1-h; j=.16
    if hurt==0: s.stone(-e,e,-e,j-.012,y0,y1,.045,CAP[0],r,.015); s.stone(-e,e,j+.012,e,y0,y1,.045,CAP[1],r,.015)
    elif hurt==1: s.stone(-e,e,-e,j-.012,y0,y1,.045,CAP[0],r,.015,cut={0:.20}); s.stone(-e,e,j+.012,e,y0,y1,.045,CAP[1],r,.015,cut={2:.12})
    else:
        s.stone(-e,e,-e,j-.012,y0,y1,.045,CAP[0],r,.015,cut={0:.24,1:.10}); s.stone(-e,-.02,j+.012,e,y0,y1,.045,CAP[1],r,.015,cut={3:.15}); s.stone(.10,e-.03,j+.05,e-.03,y0-.10,y1-.09,.045,CAP[1],r,.015,lift=(0,.05,.07,.02),light=.93)
def beams(s,y,hurt=0):
    for z in(-.30,.33):
        for k in(-1,1):
            if hurt==2 and z>0 and k==1: continue
            f=.497*k; a=.055; q=[(f,y-a,z-a),(f,y-a,z+a),(f,y+a,z+a),(f,y+a,z-a)]; s.poly(q,WOOD,(k,0,0),0.)
            for i in range(4): u,v=q[i],q[(i+1)%4]; g=(.42*k,)+u[1:],(.42*k,)+v[1:]; s.poly([u,v,g[1],g[0]],WOODD,(0,(u[1]+v[1])/2-y,(u[2]+v[2])/2-z),0.)
def make(kind,team=None,hurt=0,seed=3,mirror=False):
    r=np.random.default_rng(seed); s=B(); H=.6 if kind=='wall' else .45
    if kind=='course': course(s,0,.45,r,mirror)
    else:
        y=H-.15; course(s,0,y,r,mirror,skip=1 if hurt==2 else None); beams(s,y-.085,hurt); cap(s,H,r,hurt); cloth(s,H,team,hurt)
        if hurt==2: s.flat([(-.44,-.44),(.44,-.44),(.44,.44),(-.44,.44)],y*.62,MORTAR)
        if hurt:
            strip(s,[(-.40,-.12),(-.27,-.20),(-.22,-.33),(-.05,-.38),(.05,-.47)],H+.006,.050,CRACK); strip(s,[(.47,.02),(.33,-.02),(.28,-.16),(.17,-.20)],H+.006,.040,CRACK)
        if hurt==2: strip(s,[(-.46,.30),(-.33,.27),(-.27,.38),(-.17,.40)],H+.006,.042,CRACK); strip(s,[(.12,.12),(.24,.02),(.38,-.12),(.42,-.30)],H+.006,.050,CRACK)
    P=np.array(s.P); T=np.array(s.T); return dict(P=P,T=T,C=np.array(s.C,float)/255,W=np.array(s.W))
def before(kind,levels=1):
    """today's block, from the numbers in TerrainEditMesh.cs: top, four slopes, and a side of flat bands"""
    s=B(); TOP,SIDE,FOOT,SEAM=(208,197,168),(174,162,134),(130,119,100),(86,78,68); H=.6 if kind=='wall' else .45*levels; b=.1; g=.5-b
    s.poly([(-g,H,-g),(g,H,-g),(g,H,g),(-g,H,g)],TOP,(0,1,0))
    for k in range(4):
        a=np.pi/2*k; c,q=round(np.cos(a)),round(np.sin(a)); R=lambda u,y,o:(c*o-q*u,y,q*o+c*u); out=R(0,0,1); s.poly([R(-.5,H-b,.5),R(.5,H-b,.5),R(g,H,g),R(-g,H,g)],SIDE,np.array(out)+(0,1,0))
        for l in range(levels if kind!='wall' else 1):
            y0=H-b if l==0 else H-.45*l; y1=(-.02 if kind=='wall' else H-.45*(l+1)); h=y0-y1; m=h*.5; d0=0
            for i,(d1,co) in enumerate(((m-.0125,SIDE),(m+.0125,SEAM),(h-.08,SIDE),(h,FOOT))):
                f=lambda u0,u1,cc:s.poly([R(u0,y0-d0,.5),R(u1,y0-d0,.5),R(u1,y0-d1,.5),R(u0,y0-d1,.5)],cc,out)
                f(-.5,-.47,SEAM); f(.47,.5,SEAM)
                if i==0: f(-.47,.115,co); f(.115,.145,SEAM); f(.145,.47,tuple(int(v*.97) for v in co))
                else: f(-.47,.47,co)
                d0=d1
    return dict(P=np.array(s.P),T=np.array(s.T),C=np.array(s.C,float)/255,W=np.array(s.W))
if __name__=='__main__':
    for k,t,h in(('wall','azure',0),('wall','azure',1),('wall','azure',2),('wall',None,0),('course',None,0),('top','azure',0),('top',None,0)):
        m=make(k,t,h); p=m['P']; print(k,t,h,'triangles',len(m['T']),'low',p.min(0).round(3),'high',p.max(0).round(3))
    print('today wall',len(before('wall')['T']),'stack of 3',len(before('s',3)['T']))
