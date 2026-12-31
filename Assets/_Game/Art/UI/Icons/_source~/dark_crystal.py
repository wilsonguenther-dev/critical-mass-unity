from PIL import Image, ImageDraw
import uuid,re,os
S=54*4*4
im=Image.new('RGBA',(S,S),(0,0,0,0)); d=ImageDraw.Draw(im); k=S/54
def P(pts): return [(x*k,y*k) for x,y in pts]
INK=(14,20,40,255)
def crystal(cx,base,w,h,lean,c):
    dark,mid,light,shine=c
    top=(cx+lean,base-h); sl=(cx-w+lean*.62,base-h*.68); sr=(cx+w+lean*.62,base-h*.62); bl=(cx-w*.72,base); br=(cx+w*.72,base); mb=(cx+w*.05,base+2); ms=(cx+lean*.62-w*.1,base-h*.55)
    out=[top,sr,br,mb,bl,sl]
    d.line(P(out+[top,sr]),fill=INK,width=int(5.2*k),joint='curve')
    for q in out: d.ellipse([q[0]*k-2.6*k,q[1]*k-2.6*k,q[0]*k+2.6*k,q[1]*k+2.6*k],fill=INK)
    d.polygon(P(out),fill=mid)
    d.polygon(P([top,ms,mb,bl,sl]),fill=light)
    d.polygon(P([top,sr,br,mb,ms]),fill=dark)
    d.polygon(P([top,sl,ms]),fill=shine)
C=((70,24,122,255),(110,48,178,255),(150,82,226,255),(214,168,255,255))
D=((52,16,96,255),(88,36,150,255),(120,60,196,255),(180,130,240,255))
crystal(15,45,7,24,-6,D); crystal(41,45,6.5,20,6,D); crystal(28,48,9,41,1.5,C)
root=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../../../')
for n in (1,2,4):
    p=root+f'Resources/UI/Icons/carry-dark-crystal@{n}x.png'
    im.resize((54*n,54*n),Image.LANCZOS).save(p)
    m=open(root+f'Resources/UI/Icons/carry-corruption@{n}x.png.meta').read()
    open(p+'.meta','w').write(re.sub(r'guid: \w+','guid: '+uuid.uuid4().hex,m,1))

