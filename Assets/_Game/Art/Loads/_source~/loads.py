"""The carried loads, put together from the game's own props (npz from dump.py). Frame of the carrier: x right, y up, z the way he faces, feet at 0.
Two parts: what he holds in his arms (origin: the middle between his hands) and what is tied round him (origin: his feet)."""
import numpy as np,subprocess,os
WORK=os.environ['LOADS_WORK'].rstrip('/')+'/'   # where dump_props.py put the pieces and build.sh the `vis` tool
WATER=(.74,.90,.92); ROPE=(.86,.70,.45); WOOD=(.72,.45,.24)
def rot(y=0,p=0,r=0):
    y,p,r=np.radians([y,p,r]); c,s=np.cos,np.sin
    return np.array([[c(y),0,s(y)],[0,1,0],[-s(y),0,c(y)]])@np.array([[1,0,0],[0,c(p),-s(p)],[0,s(p),c(p)]])@np.array([[c(r),-s(r),0],[s(r),c(r),0],[0,0,1]])
class Load:
    def __init__(s): s.P,s.N,s.C,s.T,s.n=[],[],[],[],0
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
STEPS=('10','25','50','100','200')
# how many triangles each part may have
LIMIT_ARMS=(560,900,1000,1000,1000); LIMIT_BODY=(0,800,1500,2400,3400)
def barrel(L,foot,sc,y):
    """a barrel with water in it, near white so it is nobody's team colour"""
    L.prop('prop_barrel',foot,sc,y,0,0,None,True); t=np.arange(10)*np.pi/5; P=np.stack([np.cos(t)*.18,t*0+.69,np.sin(t)*.18],1)*sc+foot
    L.add(P,np.tile([0.,1,0],(10,1)),np.tile([*WATER,0.],(10,1)),np.array([(0,i+1,i) for i in range(1,9)]))
def unit(L,kind,at,sc,seed):
    """one tied piece about half a metre across at scale 1"""
    r=np.random.default_rng(seed); y=r.uniform(0,360); at=np.array(at,float)
    if kind=='Biomass': L.prop('prop_carried_bundle',at,sc,y,r.uniform(-14,14),r.uniform(-14,14))
    elif kind=='Corruption':
        for i in range(2): L.prop('prop_corruption_growth_s',at+rot(y+180*i)@np.array([0,-.26,.03])*sc,sc*(1.12,.94)[i],y+180*i,20,0,'stones',True)
        L.ring(at+np.array([0,-.05*sc,0]),.20*sc,.20*sc,8,.032,7)
    elif kind=='Wood':
        for a,b in((-.13,-.07),(.13,-.07),(0,.14)): L.prop('prop_log',at+np.array([0,b,a])*sc,sc*.66,r.uniform(-6,6),0,0)
        for q in(-.17,.17): L.ring(at+np.array([q,.02,0])*sc,.24*sc,.25*sc,0,.028,8,90)
    else: barrel(L,at-np.array([0,.273,0])*sc,sc*.78,y)
def sprig(L,kind,at,out,sc,lean=56):
    """a long piece that sticks out of the load, its foot at `at`, leaning towards the compass angle `out` (0 = ahead)"""
    if kind=='Biomass': L.prop('prop_biomass_sprout',at,sc*3.1,out,lean,0,'earth',True)
    elif kind=='Corruption': L.prop('prop_corruption_growth_l',at,sc*.72,out,lean*.8,0,'stones',True)
    elif kind=='Wood': L.prop('prop_log',np.array(at,float)+rot(out)@np.array([0,.1,.25])*sc,sc*.9,out+90,0,-24)
    else: barrel(L,np.array(at,float),sc*.6,out)
def arms(kind,k):
    L=Load(); s=(.92,1.,1.08,1.08,1.08)[k]
    if k==0: unit(L,kind,(-.17,0,.05),s*.92,1); unit(L,kind,(.19,-.02,.06),s*.86,2); unit(L,kind,(.02,.02,.30),s*.8,3)
    else:
        unit(L,kind,(-.27,0,.06),s*.95,1); unit(L,kind,(.28,-.01,.07),s*.92,2); unit(L,kind,(0,-.05,.34),s,3); unit(L,kind,(.02,.17,.16),s*.74,4)
    if k>=2: sprig(L,kind,(-.30,-.02,.16),-62,.62); sprig(L,kind,(.32,-.02,.16),66,.58)
    return L.done(LIMIT_ARMS[k])
def body(kind,k):
    """k 1 to 4. Low at his sides, so his arms and shoulders stay clear; high only well behind him, where the match camera still sees his
    head, shoulders and what his class wears on its back over it."""
    L=Load(); g=(0,.96,1.06,1.2,1.3)[k]; X=(0,.54,.62,.70,.76)[k]; Z=(0,-.70,-.86,-.94,-.96)[k]
    for s in(-1,1): unit(L,kind,(s*X,.74,(-.16,-.10)[k>1]),g*.96,20+s+3*k)
    if k==1: unit(L,kind,(0,.70,Z),1.05,14)
    else:
        for s in(-1,1): L.tube([(s*X*.62,.42,.06),(s*X*.62,.42,Z-(.27,.33,.86)[k-2])],.05,WOOD,4)
        for z in(-.42,Z-.02,Z-(.24,.30,.36)[k-2])+((Z-.74,) if k==4 else ()): L.tube([(-X-.10,.46,z),(X+.10,.46,z)],.05,WOOD,4)
        for s in(-1,1): unit(L,kind,(s*(X-.02),.72,-.54),g,24+s)
        for i,x in enumerate((-.52,.0,.52) if k>2 else(-.28,.28)): unit(L,kind,(x*g*.9,.74,Z-.06),g,30+i)
    if k==3:
        for i,x in enumerate((-.27,.27)): unit(L,kind,(x*g,1.12,Z-.10),g*.94,54+i)
    if k==4:
        for i,x in enumerate((-.52,.0,.52)): unit(L,kind,(x*g*.9,.74,Z-.60),g,50+i)
        for i,x in enumerate((-.50,.0,.50)): unit(L,kind,(x*g*.86,1.18,Z-.34),g,54+i)
        unit(L,kind,(-.02,1.58,Z-.36),g*.98,58)
        for s in(-1,1): unit(L,kind,(s*(X+.40),.70,-.30),g*.92,60+s)
    if k>=3:
        top=(1.16,1.24)[k-3]; back=Z-(.12,.36)[k-3]
        for s in(-1,1): sprig(L,kind,(s*.62*g*.8,top,back),s*78,.78*g); sprig(L,kind,(s*X,.86,-.36),s*86,.70*g,66)
        sprig(L,kind,(.16,(1.3,1.5)[k-3],back-.12),176,.80*g,50)
    # the ropes: round his waist, back to the load, and over it
    L.ring((0,.98,-.03),.44,.42,0,.036,14)
    if k>1:
        for s in(-1,1): L.tube([(s*.30,1.0,.30),(s*.36,1.33,-.02),(s*.36,1.16,-.44),(s*.40,(.98,1.42,1.62)[k-2],Z-(0,.04,.30)[k-2]),(s*.42,(.9,1.1,1.1)[k-2],Z-(.27,.34,.92)[k-2]),(s*.42,.5,Z-(.27,.34,.94)[k-2])],.034)
    return L.done(LIMIT_BODY[k])
KINDS=('Biomass','Corruption','Wood','Water')
if __name__=='__main__':
    for K in KINDS:
        for k in range(5):
            for part,f in(('Arms',arms),('Body',body)):
                if part=='Body' and k==0 or part=='Arms' and k>2: continue   # 100 and 200 hold the same armful as 50
                d,full,share=f(K,k); np.savez(WORK+f'load_{K}_{STEPS[k]}_{part}.npz',**d); print(K,STEPS[k],part,len(d['T']),'of',full,'triangles show',round(float(share),3))
