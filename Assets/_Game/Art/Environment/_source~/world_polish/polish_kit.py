"""World polish 2: the new pieces, made by script (y up, metres, foot at 0). make(name) -> P (n,3), T (m,3), C (n,3 sRGB 0..1), K (n mask code), N (n,3) or None
for flat faces. Code 0 = a fixed colour that takes the light, code 2 = lit by itself. Nothing here is taken from anywhere else."""
import numpy as np
def rgb(h): return np.array([int(h[i:i+2],16)/255 for i in(0,2,4)])
class Rnd:
    def __init__(s,k): s.r=np.random.RandomState(k)
    def __call__(s,a=0.,b=1.): return a+(b-a)*s.r.rand()
class Made:
    def __init__(s): s.p,s.t,s.c,s.k,s.n,s.flat=[],[],[],[],[],True
    def tri(s,a,b,c,col,inside=None,code=0,cols=None,n=None):
        a,b,c=(np.asarray(v,float) for v in(a,b,c)); f=np.cross(b-a,c-a); l=np.linalg.norm(f)
        if l<1e-9: return
        cols=[col]*3 if cols is None else list(cols)
        if inside is not None and f@((a+b+c)/3-np.asarray(inside,float))<0: b,c=c,b; cols[1],cols[2]=cols[2],cols[1]; f=-f
        k=len(s.p); s.p+=[a,b,c]; s.t.append((k,k+1,k+2)); s.c+=[np.clip(x,0,1) for x in cols]; s.k+=[code]*3; s.n+=[f/l if n is None else np.asarray(n,float)]*3
    def quad(s,a,b,c,d,col,inside=None,code=0,cols=None,n=None):
        cc=cols or [col]*4; s.tri(a,b,c,col,inside,code,[cc[0],cc[1],cc[2]],n); s.tri(a,c,d,col,inside,code,[cc[0],cc[2],cc[3]],n)
    def done(s): return np.array(s.p),np.array(s.t),np.array(s.c),np.array(s.k),np.array(s.n)
def blade(m,at,yaw,h,lean,w,lo,hi,flower=None):
    d=np.array([np.cos(yaw),0,np.sin(yaw)]); s=np.array([-d[2],0,d[0]])*w; at=np.asarray(at,float); a,b=at-s,at+s; q=at+d*lean*.42+(0,h*.62,0); t=at+d*lean+(0,h,0); n=(d[0]*.25,.95,d[2]*.25); mid=lo+(hi-lo)*.6
    m.tri(a,b,q+s*.8,lo,None,0,(lo,lo,mid),n); m.tri(a,q+s*.8,q-s*.8,lo,None,0,(lo,mid,mid),n); m.tri(q-s*.8,q+s*.8,t,mid,None,0,(mid,mid,hi),n)
def grass(seed,blades,h,spread,lo,hi,flowers=0,petal=None,heart=None):
    m=Made(); r=Rnd(seed)
    for k in range(blades):
        a=k*2*np.pi/blades+r(-.4,.4); q=r(.1,1)*spread; blade(m,(np.cos(a)*q,0,np.sin(a)*q),a,h*r(.65,1),h*r(.35,.75),r(.028,.045),lo*(.92+.16*r()),hi*(.92+.14*r()))
    for k in range(flowers):
        a=r(0,6.28); q=r(.2,1.1)*spread; c=np.array([np.cos(a)*q,h*r(.75,1.02),np.sin(a)*q]); s=r(.055,.08); w=[c+np.array([np.cos(b)*s,(i%2)*.012,np.sin(b)*s]) for i,b in enumerate(np.arange(5)*2*np.pi/5+a)]
        for i in range(5): m.tri(c+(0,.02,0),w[i],w[(i+1)%5],petal,c-(0,1,0),0,(heart,petal,petal),(0,1,0))
    return m
def fern(seed):
    m=Made(); r=Rnd(seed); lo,hi=rgb('3F6B3A'),rgb('7FB04A')
    for k in range(7):
        a=k*.9+r(-.15,.15); d=np.array([np.cos(a),0,np.sin(a)]); s=np.array([-d[2],0,d[0]]); l=r(.30,.42); p=[d*l*t+np.array([0,.27*np.sin(min(t*1.9,2.75)),0]) for t in(.05,.35,.7,1.)]; w=[.03,.085,.06,.0]
        for i in range(3):
            c0,c1=lo+(hi-lo)*i/3,lo+(hi-lo)*(i+1)/3; n=(0,1,0); a0,b0,b1,a1=p[i]-s*w[i],p[i]+s*w[i],p[i+1]+s*w[i+1],p[i+1]-s*w[i+1]
            m.tri(a0,b0,b1,c0,None,0,(c0,c0,c1),n)
            if i<2: m.tri(a0,b1,a1,c0,None,0,(c0,c1,c1),n)
    return m
G_LO,G_HI=rgb('5F8A38'),rgb('B7D65A'); W,Y,V=rgb('F6F1E2'),rgb('F4D777'),rgb('B9A8E8')
SET=dict(
 env_p2_grass_a=lambda:grass(1,6,.26,.13,G_LO,G_HI), env_p2_grass_b=lambda:grass(2,8,.30,.20,G_LO,G_HI*.97), env_p2_grass_c=lambda:grass(3,9,.22,.26,rgb('557F3C'),rgb('93BE55')),
 env_p2_meadow_a=lambda:grass(4,5,.22,.17,G_LO,G_HI,4,W,Y), env_p2_meadow_b=lambda:grass(5,5,.24,.18,G_LO,G_HI,4,Y,rgb('E0A848')), env_p2_meadow_c=lambda:grass(6,5,.22,.18,G_LO,rgb('A6C95A'),4,V,W),
 env_p2_fern=lambda:fern(7))
def make(name): return SET[name]().done()
