"""The carried loads, put together from the game's own props (npz from dump_props.py). Frame of the carrier: x right, y up, z the way he faces, feet at 0.
Every size keeps the pieces of the size before and adds one:
  10 a few in his arms, 25 his arms full (both: origin the middle between his hands), 50 tied round his hips, 100 a full pack on his back, 200 the
  pack and a tower on it (origin his feet). Nothing is wider than the ring he stands on: 0.55 to each side."""
import numpy as np,subprocess,os
WORK=os.environ['LOADS_WORK'].rstrip('/')+'/'   # where dump_props.py put the pieces and build.sh the `vis` tool
WATER=(.74,.90,.92); ROPE=(.86,.70,.45); WOOD=(.72,.45,.24)
def rot(y=0,p=0,r=0):
    y,p,r=np.radians([y,p,r]); c,s=np.cos,np.sin
    return np.array([[c(y),0,s(y)],[0,1,0],[-s(y),0,c(y)]])@np.array([[1,0,0],[0,c(p),-s(p)],[0,s(p),c(p)]])@np.array([[c(r),-s(r),0],[s(r),c(r),0],[0,0,1]])
class Load:
    def __init__(s): s.P,s.N,s.C,s.T,s.n,s.units=[],[],[],[],0,[]
    def add(s,P,N,C,T): s.P.append(P); s.N.append(N); s.C.append(C); s.T.append(T+s.n); s.n+=len(P)
    def prop(s,name,at,sc=1.,y=0,p=0,r=0,drop=None,base=False):
        """drop: 'earth' or 'stones' leaves out the ground the piece stands in; base: turned round its foot, not its middle"""
        d=np.load(WORK+name+'.npz'); P,N,C,T=d['P'].astype(float),d['F'].astype(float),d['C'].astype(float),d['T']
        if drop:
            c=C[T[:,0]]; k=((c[:,0]>c[:,1])&(c[:,1]>c[:,2])) if drop=='earth' else (np.ptp(c[:,:3],axis=1)<.09); T=T[~k]
        used=np.unique(T); m=np.zeros(len(P),int); m[used]=np.arange(len(used)); P,N,C,T=P[used],N[used],C[used],m[T]; mid=(P.min(0)+P.max(0))/2
        if base: mid[1]=P[:,1].min()
        R=rot(y,p,r); s.add((P-mid)@R.T*sc+np.array(at,float),N@R.T,C,T)
    def tube(s,pts,rad=.035,col=ROPE,sides=5,closed=False):
        pts=np.array(pts,float); n=len(pts); d=np.roll(pts,-1,0)-np.roll(pts,1,0) if closed else np.gradient(pts,axis=0); d/=np.linalg.norm(d,axis=1,keepdims=True); up=np.where(np.abs(d[:,1:2])>.9,[[1.,0,0]],[[0,1.,0]]); a=np.cross(d,up); a/=np.linalg.norm(a,axis=1,keepdims=True); b=np.cross(a,d); P,N,T=[],[],[]
        for i in range(n if closed else n-1):
            j=(i+1)%n
            for k in range(sides):
                w=[2*np.pi*q/sides for q in(k,k+1)]; nn=lambda i,q:a[i]*np.cos(q)+b[i]*np.sin(q); o=len(P); q=[(i,w[0]),(i,w[1]),(j,w[1]),(j,w[0])]; P+=[pts[x]+nn(x,y)*rad for x,y in q]; N+=[nn(x,y) for x,y in q]; f=np.cross(P[o+1]-P[o],P[o+2]-P[o]); T+=[(o,o+1,o+2),(o,o+2,o+3)] if f@N[o]>0 else [(o,o+2,o+1),(o,o+3,o+2)]
        C=np.tile([*col,0.],(len(P),1)); s.add(np.array(P),np.array(N),C,np.array(T))
    def ring(s,at,rx,rz,tilt=0,rad=.035,n=14,roll=0):
        t=np.arange(n)*2*np.pi/n; s.tube((np.stack([np.cos(t)*rx,t*0,np.sin(t)*rz],1)@rot(0,tilt,roll).T)+np.array(at),rad,closed=True)
    def done(s,limit=None):
        P,N,C,T=[np.concatenate(x) for x in(s.P,s.N,s.C,s.T)]; V=np.array([[np.sin(y)*np.cos(p),-np.sin(p),np.cos(y)*np.cos(p)] for p in np.radians((15,35,55,70,85)) for y in np.arange(16)*np.pi/8+.1],'f'); V.tofile(WORK+'v.f32'); Q=P-np.array([0,(P[:,1].min()+P[:,1].max())/2-1,0]); Q.astype('f').tofile(WORK+'p.f32'); T.astype('i').tofile(WORK+'t.i32')
        subprocess.check_call([WORK+'vis',WORK+'p.f32',WORK+'t.i32',str(len(P)),str(len(T)),WORK+'v.f32',str(len(V)),'110',WORK+'s.f32']); S=np.fromfile(WORK+'s.f32','f').reshape(2,-1)[0]; k=S>(8 if limit is None else 0)
        if limit and k.sum()>limit: k=np.zeros(len(T),bool); k[np.argsort(-S,kind='stable')[:limit]]=True
        share=S[k].sum()/S.sum(); T=T[k]; u,i=np.unique(T,return_inverse=True); full=len(k); return dict(P=P[u].astype('f'),N=N[u].astype('f'),F=N[u].astype('f'),O=N[u].astype('f'),C=C[u].astype('f'),uv=np.zeros((len(u),2),'f'),T=i.reshape(-1,3).astype('i')),full,share
RING=.55
PARTS=(('10','Arms'),('25','Arms'),('50','Hips'),('100','Back'),('200','Back'))
# how many triangles each part may have
LIMIT={'10':800,'25':1400,'50':1000,'100':1300,'200':2400}
def barrel(L,foot,sc,y):
    """a barrel with water in it, near white so it is nobody's team colour"""
    L.prop('prop_barrel',foot,sc,y,0,0,None,True); t=np.arange(10)*np.pi/5; P=np.stack([np.cos(t)*.18,t*0+.69,np.sin(t)*.18],1)*sc+foot
    L.add(P,np.tile([0.,1,0],(10,1)),np.tile([*WATER,0.],(10,1)),np.array([(0,i+1,i) for i in range(1,9)]))
def unit(L,kind,foot,sc,seed,tip=8):
    """one tied piece, half a metre across and as high at scale 1, standing on `foot`. L.units remembers which corners are its own (check.py)."""
    r=np.random.default_rng(seed); y=r.uniform(0,360); foot=np.array(foot,float); a=L.n
    if kind=='Biomass': L.prop('prop_carried_bundle',foot+[0,.27*sc,0],sc*.98,y,r.uniform(-tip,tip),r.uniform(-tip,tip))
    elif kind=='Corruption':
        for i in range(3): L.prop('prop_corruption_growth_s',foot+rot(y+120*i)@np.array([0,0,.09])*sc,sc*(1.02,.9,.8)[i],y+120*i,7,0,'stones',True)
        L.ring(foot+np.array([0,.17*sc,0]),.225*sc,.225*sc,0,.03,8)
    else: barrel(L,foot,sc*.80,y)
    L.units.append((a,L.n))
def log(L,at,length,yaw=0):
    a=L.n; L.prop('prop_log',at,length/1.1,yaw); L.units.append((a,L.n))
def band(L,y,x,z0,z1,rad=.021,n=14):
    """a rope drawn tight round the load at this height: as wide as x, from z0 to z1"""
    t=(np.arange(n)+.5)*2*np.pi/n; f=lambda v:np.sign(v)*np.abs(v)**.62; L.tube(np.stack([f(np.cos(t))*x,t*0+y,(z0+z1)/2+f(np.sin(t))*abs(z1-z0)/2],1),rad,ROPE,4,True)
def arms(kind,k):
    """k 0, 1. Lies on his forearms, against his chest: nothing hangs under his hands but the rope."""
    L=Load(); R=.02                                  # the top of a forearm over the middle of the hand
    if kind=='Wood':
        for a,b in((R+.11,-.06),(R+.11,.15),(R+.30,.05)): log(L,(0,a,b),.94)
        if k:
            for a,b in((R+.11,.36),(R+.30,.25),(R+.46,.16)): log(L,(0,a,b),.94)
        for x in(-.27,.27): L.ring((x,R+(.19,.26)[k],(.05,.15)[k]),(.21,.29)[k],(.20,.33)[k],0,.028,9,90)
    else:
        unit(L,kind,(-.20,R,.06),.78,1); unit(L,kind,(.20,R,.06),.78,2); unit(L,kind,(0,R+.01,.36),.76,3)
        if k:
            unit(L,kind,(-.345,R+.02,.33),.70,4); unit(L,kind,(.345,R+.02,.33),.70,5)
            unit(L,kind,(-.01,R+.24,.22),.64,6); unit(L,kind,(-.29,R+.22,.24),.58,7); unit(L,kind,(.29,R+.22,.24),.58,8)
            for x in(-.25,.25): L.tube([(x*1.1,R+.19,.55),(x*1.1,R+.38,.48),(x,R+.53,.27),(x*1.1,R+.38,.02),(x,R+.20,-.13)],.021,ROPE,4)
        else: L.tube([(-.20,R-.02,-.08),(0,R-.03,.10),(.20,R-.02,-.08)],.021,ROPE,4)
        band(L,R+.20,(.41,.515)[k],-.13,(.53,.55)[k])
    if k:                                            # the sling over his shoulders that holds it when a hand lets go
        for s in(-1,1): L.tube([(s*.29,R+.20,-.06),(s*.31,.31,-.20),(s*.32,.33,-.38),(s*.26,.24,-.56)],.028,ROPE,4)
    for p in L.P: p[:]=p*(.955,1,1)+(0,0,.09)                       # out from under his chin: it lies on his hands and wrists
    return L.done(LIMIT[PARTS[k][0]])
def hips(kind):
    """tied to his belt: two in front of his hips, two behind, one on his seat; all touch him"""
    L=Load()
    for s in(-1,1):
        for z,h in((.28,.60),(-.27,.58)):
            if kind=='Wood':
                for a,b in((0,0),(.17,.0)): log(L,(s*.385,h+.09+a,z*.9+b),.52,90)
            else: unit(L,kind,(s*.35,h,z),.70,20+s+int(z*9))
            L.tube([(s*.36,h+.48,z*.9),(s*(.40,.30)[kind!='Wood'],h+.34,z)],.028,ROPE,4)
    if kind=='Wood':
        for a in(0,.17,.34): log(L,(0,.62+a,-.43),.62)
    else: unit(L,kind,(0,.60,-.40),.72,29)
    L.ring((0,1.05,-.02),.43,.41,0,.034,12); return L.done(LIMIT['50'])
def back(kind,k):
    """k 0 the full pack on a frame, k 1 the same and a tower on it, leaning away from his head"""
    L=Load(); H=.50; g=(.43,.50)[kind=='Wood']; rows=[(H,-.76,.98),(H+g,-.78,.94)]+([(H+2*g,-.94,.86),(H+2.93*g,-1.13,.78)] if k else [])   # narrower upwards: swaying, it stays over his ring
    for j,(y,z,s) in enumerate(rows):
        if kind=='Wood':
            for i in range(3-(j>1)):
                for d in(-.13,.13): log(L,(0,y+.10+i*.165,z+d),(.98-.03*(i==1))*s)
            band(L,y+.20,.505*s,z+.29,z-.29)
        else:
            for q in(-1,1): unit(L,kind,(q*.262*s,y,z),s,40+q+j*3,5)
            band(L,y+.27*s,.50*s+.015,z+.262*s+.012,z-.262*s-.012)
    y,z,s=rows[-1]; th=.52*s if kind!='Wood' else (.52,.36)[k]
    if k:                                            # the last one on top, tied down
        if kind=='Wood': log(L,(0,y+.43,z-.08),.68); th=.52
        else: unit(L,kind,(0,y+th-.12,z-.14),.78,60,5); th+=.29
    if kind!='Wood': L.tube([(0,y_+(.0,.30)[i==len(rows)-1],z_) for i,(y_,z_,_) in enumerate(rows)],.12,WOOD,6)   # the post they are tied to: nothing shows through between them
    w=(.25,.16)[k]
    for q in(-1,1):                                  # the frame: a shelf and two uprights, and the ropes over the top
        L.tube([(q*.44,H-.04,-.47),(q*.44,1.42,-.50)],.036,WOOD,5); L.tube([(q*.40,H-.04,-.44),(q*.40,H-.04,-1.04)],.036,WOOD,4)
        f=rows[0][1]+.28; b=rows[0][1]-.28
        if k: path=[(q*w*1.5,1.36,-.50),(q*w*1.5,1.62,-.68),(q*w*1.4,2.0,-.88),(q*w,y+th-.16,z+.10),(q*w*.8,y+th+.02,z-.13),(q*w,y+th-.14,z-.34),(q*w*1.4,y+.2,z-.26),(q*w*1.5,1.45,-1.16),(q*w*1.5,.9,-1.06),(q*w*1.5,H-.04,-1.03)]
        else: path=[(q*w,1.30,-.50),(q*w,y+th-.10,f-.02),(q*w,y+th+.015,rows[1][1]),(q*w,y+th-.10,b-.02),(q*w,.95,-1.05),(q*w,H-.04,-1.03)]
        L.tube(path,.026,ROPE,4)
        L.tube([(q*.32,1.28,-.48),(q*.34,1.45,-.22),(q*.35,1.45,.0),(q*.36,1.26,.20),(q*.36,1.02,.22)],.034,ROPE,4)   # over his shoulders
    for z_ in(-.47,-1.02): L.tube([(-.48,H-.04,z_),(.48,H-.04,z_)],.036,WOOD,4)
    L.tube([(-.47,1.26,-.49),(.47,1.26,-.49)],.032,WOOD,4)
    return L.done(LIMIT[('100','200')[k]])
KINDS=('Biomass','Corruption','Wood','Water')
MAKE=(lambda K:arms(K,0),lambda K:arms(K,1),hips,lambda K:back(K,0),lambda K:back(K,1))
if __name__=='__main__':
    os.makedirs(WORK+'loads',exist_ok=True)
    for K in KINDS:
        for (size,part),f in zip(PARTS,MAKE):
            d,full,share=f(K); np.savez(WORK+f'loads/load_{K}_{size}_{part}.npz',**d); P=d['P']; print(K,size,part,len(d['T']),'of',full,'show',round(float(share),3),'x',P[:,0].min().round(3),P[:,0].max().round(3),'y',P[:,1].min().round(2),P[:,1].max().round(2),'z',P[:,2].min().round(2),P[:,2].max().round(2))
