"""Paints the world finish textures from numbers only (numpy, fixed seeds; no source art). Every tile repeats without a seam and covers
8 x 8 u. Run: python3 tools/art/world_finish/paint.py   Output: Assets/_Game/Resources/World/Finish/*.png

The ground tiles are not colours. They hold how much lighter or darker the paint makes the ground's own flat colour, 0.5 = unchanged,
so the average ground colour, and with it how well fighters read, stays where the ground shader's colours put it.
  ground_stone   rgb paint, a distance to the joint     ground_grass  rgb paint, a blade height     ground_dirt  rgb paint
  ground_stone_id  which of the 64 stones (never compressed: it is a number); their centres go to Art/Shaders/CMStoneCentres.hlsl
  grain          r strokes and cracks for stone, wood and cliff, g leaf dabs, b water streaks"""
import numpy as np, os
from scipy import ndimage as nd
from PIL import Image
D=os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','..','..','Assets','_Game','Resources','World','Finish')); S=1024
LUMA=np.array([.2126,.7152,.0722])
def lin(c): c=np.clip(c,0,1); return np.where(c<=.04045,c/12.92,((c+.055)/1.055)**2.4)
def paint(col,mean=None):
    """A painted colour tile -> the multiplier the shader uses: half the contrast, about half the hue shift, average 1."""
    c=lin(col); m=c.mean((0,1)) if mean is None else mean(c); c=c/m; l=np.maximum((c@LUMA)[...,None],1e-3); k=np.clip(l,.42,1.7)**.5; return k*(1+(c/l-1)*.55)
def level(k,mask=None): v=(k@LUMA); return k/(v.mean() if mask is None else v[mask].mean())
def save(n,a): Image.fromarray((np.clip(a,0,1)*255+.5).astype(np.uint8)).save(os.path.join(D,n+'.png'),optimize=True)
yy,xx=np.mgrid[0:S,0:S]; X=(xx+.5)/S; Y=(yy+.5)/S
def blur(a,s): return nd.gaussian_filter(a,s,mode='wrap')
def noise(cells,seed,oct=1):
    r=np.random.default_rng(seed); out=0; amp=1; tot=0
    for o in range(oct):
        n=cells*2**o; g=r.random((n,n)); g=np.pad(g,((0,3),(0,3)),'wrap'); c=nd.map_coordinates(g,[Y*n+1e-6,X*n+1e-6],order=1); fx,fy=X*n%1,Y*n%1; i,j=(X*n).astype(int),(Y*n).astype(int); u,v=fx*fx*(3-2*fx),fy*fy*(3-2*fy)
        out=out+amp*((g[j,i]*(1-u)+g[j,i+1]*u)*(1-v)+(g[j+1,i]*(1-u)+g[j+1,i+1]*u)*v); tot+=amp; amp*=.5
    return out/tot
def cells(n,seed,wx=0,wy=0,jit=.86):
    """Repeating Voronoi: nearest cell number, distance to the border, vector to its centre (in cells)."""
    r=np.random.default_rng(seed); P=(r.random((n,n,2))-.5)*jit+.5; px,py=X*n+wx,Y*n+wy; i,j=np.floor(px).astype(int),np.floor(py).astype(int); best=np.full((S,S),9.); q=[None]*3; cand=[]
    for dj in range(-2,3):
        for di in range(-2,3):
            c=P[(j+dj)%n,(i+di)%n]; dx=i+di+c[...,0]-px; dy=j+dj+c[...,1]-py; d=dx*dx+dy*dy; cand.append((dx,dy)); m=d<best; best=np.where(m,d,best); idn=((j+dj)%n)*n+(i+di)%n
            q=[np.where(m,a,b) if b is not None else a for a,b in zip((dx,dy,idn),q)]
    e=np.full((S,S),9.)
    for dx,dy in cand:
        ax,ay=dx-q[0],dy-q[1]; l=np.hypot(ax,ay); v=np.where(l>1e-4,(.5*(dx+q[0])*ax+.5*(dy+q[1])*ay)/np.maximum(l,1e-4),9.); e=-np.logaddexp(-e*26,-v*26)/26   # a soft minimum rounds the corners of each stone
    return q[2].astype(int),e,q[0],q[1]
def ss(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def cracks(seed,n,keep,width):
    wx,wy=(noise(16,seed+5,3)-.5)*.9,(noise(16,seed+6,3)-.5)*.9; i,e,_,_=cells(n,seed,wx,wy); r=np.random.default_rng(seed+9).random(n*n); mask=ss(1-keep,1-keep+.12,noise(5,seed+7,2)*.6+r[i]*.4); return (1-ss(0,width,e))*mask
def centres(n,seed,jit=.86):
    """The exact centre of every stone in the tile (the same numbers cells() draws them from), u from the tile's corner."""
    P=(np.random.default_rng(seed).random((n,n,2))-.5)*jit+.5; q=['float2(%.4f, %.4f)'%(i+P[j,i,0],j+P[j,i,1]) for j in range(n) for i in range(n)]
    open(os.path.normpath(os.path.join(D,'..','..','..','Art','Shaders','CMStoneCentres.hlsl')),'w').write('// Written by tools/art/world_finish/paint.py: the centre of each of the 64 paving stones in ground_stone.png, u from the tile\'s corner.\nstatic const float2 CM_STONE_CENTRES[64] =\n{\n'+''.join('    '+', '.join(q[k:k+4])+',\n' for k in range(0,60,4))+'    '+', '.join(q[60:])+'\n};\n')
def stones():
    w1,w2=(noise(10,1,2)-.5)*.34,(noise(10,2,2)-.5)*.34; i,e,dx,dy=cells(8,11,w1,w2); r=np.random.default_rng(3).random((3,64)); e=e+(noise(48,4,2)-.5)*.035
    big=noise(6,21,3)-.5; brush=noise(28,22,3)-.5; fine=noise(90,23,2)-.5; h=ss(.018,.075,e)
    side=blur(h,2.2); gy,gx=np.gradient(side); lit=np.clip((-gx*.55-gy*.83)*26,-1,1)   # soft bevel, lit from the top left
    v=1+(r[0][i]-.5)*.20+big*.16+brush*.13+fine*.07; v+=.15*np.clip(lit,0,1)-.13*np.clip(-lit,0,1); v+=.055*ss(.045,.08,e)*(1-ss(.08,.15,e))
    c=cracks(31,9,.44,.035); v-=.24*c*h; v+=.10*np.roll(np.roll(c,3,0),3,1)*(1-c)*h; chip=ss(.70,.76,noise(40,33,2))*h; v-=.09*chip; v+=.07*np.roll(chip,(-3,-3),(0,1))*(1-chip)
    warm=r[1][i][...,None]; col=np.array([.905,.795,.625])*(1-warm)+np.array([.80,.765,.665])*warm; col=col*v[...,None]
    moss=ss(.52,.70,noise(9,41,3)+.30*(1-ss(.03,.20,e))-.10); jo=np.array([.56,.52,.38])*(1+(brush*.5))[...,None]; jo=jo*(1-moss[...,None])+np.array([.47,.57,.25])*(1+brush*.6)[...,None]*moss[...,None]
    col=jo+(col-jo)*h[...,None]; m2=(moss*ss(.30,.05,e)*h*.65)[...,None]; col=col+(np.array([.55,.64,.29])*(1+brush*.6)[...,None]-col)*m2
    return col,np.clip(e/.5,0,1),i   # colour, distance to the joint, stone number
def grass():
    rg=np.random.default_rng(5); a=np.zeros((S,S)); H=np.zeros((S,S)); big=noise(5,51,3)-.5
    def blade(x,y,l,w,ang,val,top):
        R=int(l)+3; gy,gx=np.mgrid[-R:R+1,-R:R+1]; u=(gx*np.cos(ang)+gy*np.sin(ang))/l; v=(-gx*np.sin(ang)+gy*np.cos(ang)); m=np.clip(w*(1-np.clip(u,0,1))**.7-np.abs(v)+.5,0,1)*(u>-.08)*(u<1); iy,ix=(int(y)+gy)%S,(int(x)+gx)%S
        t=np.clip(u,0,1); a[iy,ix]=a[iy,ix]*(1-m)+(val+top*t)*m; H[iy,ix]=np.maximum(H[iy,ix]*(1-m),m*(.35+.65*t))
    for k in range(5200):
        x,y=rg.random(2)*S; g=noise_at(big,x,y); dens=g*1.1+.55
        if rg.random()>dens: continue
        blade(x,y,rg.uniform(20,44),rg.uniform(3.6,7.0),-np.pi/2+rg.normal(0,.55),rg.uniform(-.17,.02)+g*.15,rg.uniform(.10,.26))
    v=1+big*.22+(noise(24,52,3)-.5)*.10+a*.85; hue=noise(7,53,2)[...,None]; col=(np.array([.60,.725,.285])*(1-hue)+np.array([.68,.755,.315])*hue)*v[...,None]
    fl=np.zeros((S,S))
    return col,np.clip(H*.7+.3*noise(30,54,2),0,1)
def noise_at(n,x,y): return n[int(y)%S,int(x)%S]
def dirt():
    v=1+(noise(5,61,3)-.5)*.26+(noise(26,62,3)-.5)*.20+(noise(100,63,2)-.5)*.10; col=np.array([.735,.545,.355])*v[...,None]; i,e,dx,dy=cells(24,64,(noise(60,66,2)-.5)*.5,(noise(60,67,2)-.5)*.5,.9); r=np.random.default_rng(65).random((2,576)); d=np.hypot(dx,dy); rad=.12+.22*r[1][i]; p=(r[0][i]>.86)*(1-ss(rad-.05,rad,d)); lit=np.clip((-dx-dy)*-1.6,-1,1); st=np.array([.80,.72,.60])*(1-.22*lit)[...,None]
    sh=(r[0][i]>.86)*(1-ss(rad,rad+.12,np.hypot(dx-.06,dy-.08))); col=col*(1-.28*sh*(1-p))[...,None]; col=col+(st-col)*p[...,None]; c=cracks(71,14,.38,.03); col=col*(1-.20*c)[...,None]; return col
def detail():
    """One grey sheet for walls, rocks, cliffs and wood. R paint strokes and cracks, G leaf dabs (tree and bush shading), B running-water streaks."""
    b=(noise(5,81,3)-.5)*.42+(noise(18,82,3)-.5)*.34+(noise(70,83,2)-.5)*.16; i,e,dx,dy=cells(7,84,(noise(9,85,2)-.5)*.8,(noise(9,86,2)-.5)*.8,.95); r=np.random.default_rng(87).random(49); b+=(r[i]-.5)*.20; c=cracks(88,6,.52,.030); b=b-.55*c+.24*np.roll(c,(4,4),(0,1))*(1-c)
    rg=np.random.default_rng(90); L=np.full((S,S),.25)
    for k in range(5200):
        x,y=rg.random(2)*S; l,w=rg.uniform(20,34),rg.uniform(8,13); an=rg.random()*6.283; R=int(l)+2; gy,gx=np.mgrid[-R:R+1,-R:R+1]; u=(gx*np.cos(an)+gy*np.sin(an))/l; v=(-gx*np.sin(an)+gy*np.cos(an))/w; m=np.clip((1-(u*u+np.abs(v)**1.5))*6,0,1); val=rg.random(); iy,ix=(int(y)+gy)%S,(int(x)+gx)%S; L[iy,ix]=L[iy,ix]*(1-m)+(val+.18*(-v))*m
    st=noise(8,95,1); r2=np.random.default_rng(96); f=np.zeros((S,S))
    for n,a in((24,.45),(60,.35),(120,.2)): g=r2.random((max(2,n//12),n)); g=np.pad(g,((0,1),(0,1)),'wrap'); fy,fx=Y*(g.shape[0]-1),X*n; j,i2=fy.astype(int),fx.astype(int); u,v=fx%1,fy%1; u=u*u*(3-2*u); v=v*v*(3-2*v); f+=a*((g[j,i2]*(1-u)+g[j,i2+1]*u)*(1-v)+(g[j+1,i2]*(1-u)+g[j+1,i2+1]*u)*v)
    return np.dstack([np.clip(.5+b-b.mean(),0,1),np.clip(L,0,1),np.clip(f,0,1)])
if __name__=='__main__':
    os.makedirs(D,exist_ok=True)
    c,edge,ident=stones(); k=level(paint(c,lambda q:np.percentile(q.reshape(-1,3),62,axis=0)),edge>.2); save('ground_stone',np.dstack([k*.5,edge])); Image.fromarray(ident[::2,::2].astype(np.uint8)).save(os.path.join(D,'ground_stone_id.png'),optimize=True); centres(8,11)
    c,h=grass(); save('ground_grass',np.dstack([level(paint(c))*.5,h])); save('ground_dirt',level(paint(dirt()))*.5); save('grain',detail())
    for f in sorted(os.listdir(D)):
        if f.endswith('.png'): a=np.asarray(Image.open(os.path.join(D,f)))/255.; print('%-20s %s mean %s spread %s  %d KB'%(f,a.shape,a.mean((0,1)).round(3),a.std((0,1)).round(3),os.path.getsize(os.path.join(D,f))/1024))
