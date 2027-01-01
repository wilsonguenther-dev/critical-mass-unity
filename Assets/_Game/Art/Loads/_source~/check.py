"""Every piece touches him or another piece: python3 check.py <folder with the posed fighters' npz and bones> (LOADS_WORK set). Before anything is pruned."""
import sys,json,numpy as np,loads
from loads import *
from scipy.spatial import cKDTree
D=sys.argv[1].rstrip('/')+'/'; BONES=json.load(open(D+'info.json')); WHO=('Miner','Warrior','Farmer','Demolitions','Builder','Healer'); kept=[]
Load.done=lambda s,limit=None:(kept.append(s),(None,0,1))[1]
g=np.linspace(0,1,7); W=np.array([(a,b,1-a-b) for a in g for b in g if a+b<=1.0001])
def dense(P,T): return np.einsum('wk,tkc->wtc',W,P[T]).reshape(-1,3)
def near(A,B): return float(cKDTree(B).query(A)[0].min())   # the least distance between two clouds
bad=0
for K in KINDS:
    for (size,part),f in zip(PARTS,MAKE):
        kept.clear(); f(K); L=kept[0]; P,T=np.concatenate(L.P),np.concatenate(L.T); own=np.zeros(len(P),int)
        for i,(a,b) in enumerate(L.units): own[a:b]=i+1
        c=[dense(P,T[own[T[:,0]]==i+1])[::3] for i in range(len(L.units))]; n=len(c); near2=np.array([[9. if i==j else near(c[i],c[j]) for j in range(n)] for i in range(n)]); out=[]
        for w in WHO:
            b=BONES[w+'_bones_carry']; q=.7 if w=='Healer' else .5; h=np.array(b['hand.l'])*(1-q)+np.array(b['hand.r'])*q if part=='Arms' else 0; d=np.load(D+f'{w}_LOD0_carry.npz'); body=dense(d['P'],d['T'])[::2]-h
            reach=np.array([near(x,body) for x in c]); held=reach<=.03
            for _ in range(n): held|=((near2<=.03)&held[None]).any(1)      # touching one that is held
            if part=='Back': held|=near2.min(1)<=.03                       # the pack itself is on the frame, the frame on his shoulders
            bad+=(~held).sum(); out.append(f'{w} {int((reach<=.03).sum())}'+('' if held.all() else f' LOOSE {np.where(~held)[0]} {reach[~held].round(3)} {near2.min(1)[~held].round(3)}'))
        print(K,size,part,n,'pieces; on his body:',', '.join(out))
print('LOOSE PIECES',bad); sys.exit(bad>0)
