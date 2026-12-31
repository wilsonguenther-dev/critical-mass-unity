"""Shapes for the menu mock-ups: hewn wood, cut stone, paper, rope, iron. Every shape is seeded, so a rebuild is identical."""
import random, math
INK="#211522"
WOOD=dict(base="#A8683A",light="#C98A4E",dark="#7A4527",side="#54301F",grain="#8A5230")
WOODD=dict(base="#653C28",light="#7F4F33",dark="#4C2B1F",side="#331C16",grain="#543021")
POSTW=dict(base="#875333",light="#AC7345",dark="#5E3722",side="#3D2318",grain="#6D4028")
GOLD=dict(base="#F4B93A",light="#FFE08A",dark="#D08A22",side="#8A5418",grain="#DFA02C")
STONE=dict(base="#8B8794",light="#B9B4B8",dark="#67647A",side="#3F3D52",grain="#74717F")
STONED=dict(base="#4A4860",light="#5F5D76",dark="#3A384E",side="#2A2840",grain="#403E55")
RED=dict(base="#C9523F",light="#E67A5C",dark="#9A382F",side="#5E2222",grain="#B24638")
CREAM="#F7F0E3"; PAPERD="#DCC9A2"; AZURE="#16C7D9"; BIO="#B7F238"; CORR="#8B3FD1"; CRIM="#FF5A5F"

def pts(p): return " ".join(f"{x:.1f},{y:.1f}" for x,y in p)
def hewn(x,y,w,h,r,cut=14,j=3.0,step=110):
    """A rectangle cut by hand: uneven corners, edges with a few shallow chips."""
    c=[r.uniform(.55,1.1)*cut for _ in range(8)]; P=[]
    def edge(x0,y0,x1,y1,nx,ny):
        L=math.hypot(x1-x0,y1-y0);n=max(1,int(L/step));P.append((x0,y0))
        for i in range(1,n):
            t=(i+r.uniform(-.25,.25))/n;d=r.uniform(-j,j*.4);P.append((x0+(x1-x0)*t+nx*d,y0+(y1-y0)*t+ny*d))
        P.append((x1,y1))
    edge(x+c[0],y,x+w-c[1],y,0,-1); edge(x+w,y+c[2],x+w,y+h-c[3],1,0)
    edge(x+w-c[4],y+h,x+c[5],y+h,0,1); edge(x,y+h-c[6],x,y+c[7],-1,0)
    return P
_id=[0]
def clip(p):
    _id[0]+=1; i=f"c{_id[0]}"
    return i,f'<clipPath id="{i}"><polygon points="{pts(p)}"/></clipPath>'
def off(p,dx,dy): return [(x+dx,y+dy) for x,y in p]
def poly(p,fill,st=None,sw=0,extra=""):
    s=f' stroke="{st}" stroke-width="{sw}" stroke-linejoin="round"' if st else ""
    return f'<polygon points="{pts(p)}" fill="{fill}"{s} {extra}/>'
def nail(x,y,s=1.0):
    return f'<g><circle cx="{x}" cy="{y}" r="{9*s}" fill="{INK}"/><circle cx="{x}" cy="{y}" r="{6*s}" fill="#77758A"/><path d="M{x-3.5*s},{y-1.5*s} A{4*s},{4*s} 0 0 1 {x+1*s},{y-4*s}" stroke="#D5D2DC" stroke-width="{2.2*s}" fill="none" stroke-linecap="round"/></g>'
def grain(x,y,w,h,r,t,n):
    o=""
    for i in range(n):
        gy=y+h*(i+.5+r.uniform(-.25,.25))/n; a=x+r.uniform(-20,w*.45); L=r.uniform(.25,.75)*w; b=min(x+w+10,a+L); d=r.uniform(-4,4); k=r.uniform(3,5.5)
        m=(a+b)/2
        o+=f'<path d="M{a:.1f},{gy:.1f} Q{m:.1f},{gy+d:.1f} {b:.1f},{gy:.1f} Q{m:.1f},{gy+d+k:.1f} {a:.1f},{gy:.1f}Z" fill="{t["grain"]}"/>'
    return o
def plank(x,y,w,h,seed,t=WOOD,ow=7,depth=11,nails=True,point=False,cut=13,shadow=True,ends=True):
    r=random.Random(seed); p=hewn(x,y,w,h,r,cut)
    if point:
        p=[q for q in p if q[0]<x+w-30]; mid=y+h/2
        k=next(i for i,q in enumerate(p) if q[1]>mid and q[0]>x+w*.3) if any(q[1]>mid and q[0]>x+w*.3 for q in p) else len(p)
        p=p[:k]+[(x+w-34,y+2),(x+w+16,mid-4),(x+w+13,mid+7),(x+w-38,y+h-1)]+p[k:]
    i,c=clip(p); o="<g>"+c
    if shadow: o+=poly(off(p,5,depth+11),"#120A14",extra='opacity=".38"')
    o+=poly(off(p,0,depth),t["side"],INK,ow)+poly(p,t["base"],INK,ow)
    o+=f'<g clip-path="url(#{i})">'
    for _ in range(max(2,int(w/150))):
        a=x+r.uniform(0,.92)*w; L=r.uniform(50,150); up=r.random()<.55; yy=y if up else y+h*.5; hh=h*r.uniform(.3,.55)
        o+=f'<polygon points="{a:.1f},{yy:.1f} {a+L:.1f},{yy:.1f} {a+L*.8:.1f},{yy+hh:.1f} {a+L*.15:.1f},{yy+hh*.85:.1f}" fill="{t["light"] if up else t["dark"]}" opacity=".34"/>'
    o+=grain(x,y+8,w,h-16,r,t,max(3,int(h/15)))
    # light runs along the top edge, shade along the bottom: one lamp, upper left
    o+=f'<path d="M{x-5},{y-5} H{x+w+20} V{y+7} L{x+w*.72:.1f},{y+10} L{x+w*.3:.1f},{y+8} L{x+7},{y+12} V{y+h} H{x-5}Z" fill="{t["light"]}"/>'
    o+=f'<path d="M{x-5},{y+h+5} V{y+h-9} L{x+w*.4:.1f},{y+h-6} L{x+w*.8:.1f},{y+h-10} L{x+w+20},{y+h-8} V{y+h+5}Z" fill="{t["dark"]}"/>'
    if ends:
        for s in (0,1):
            for _ in range(2):
                ey=y+r.uniform(.25,.8)*h; L=r.uniform(14,34); ex=x if s==0 else x+w; q=1 if s==0 else -1
                o+=f'<path d="M{ex},{ey-3:.1f} L{ex+q*L:.1f},{ey+1:.1f} L{ex},{ey+4:.1f}Z" fill="{INK}" opacity=".75"/>'
    o+="</g>"+poly(p,"none",INK,ow)
    if nails: o+=nail(x+21,y+h/2)+nail(x+w-(34 if point else 21),y+h/2)
    return o+"</g>"
def slab(x,y,w,h,seed,t=STONE,ow=7,depth=11,bev=9,cut=18,cracks=2,shadow=True):
    r=random.Random(seed); p=hewn(x,y,w,h,r,cut); i,c=clip(p); o="<g>"+c
    if shadow: o+=poly(off(p,5,depth+11),"#120A14",extra='opacity=".38"')
    if depth: o+=poly(off(p,0,depth),t["side"],INK,ow)
    o+=poly(p,t["dark"],INK,ow)+f'<g clip-path="url(#{i})">'
    o+=f'<polygon points="{x-9},{y-9} {x+w+9},{y-9} {x+w-bev*2},{y+h*.5:.1f} {x+bev*2},{y+h+9} {x-9},{y+h+9}" fill="{t["light"]}"/>'
    q=hewn(x+bev,y+bev,w-2*bev,h-2*bev,r,cut*.9,2.5); o+=poly(q,t["base"])
    for _ in range(max(2,int(w*h/22000))):
        cx,cy=x+r.uniform(.05,.95)*w,y+r.uniform(.15,.85)*h; s=r.uniform(8,22)
        o+=poly([(cx,cy),(cx+s*1.5,cy-s*.3),(cx+s*1.9,cy+s*.35),(cx+s*.5,cy+s*.5)],t["grain"])
    for _ in range(cracks):
        s=r.choice((0,1)); cx=x+r.uniform(.04,.96)*w; cy=y if s else y+h; d=1 if s else -1; q=[(cx,cy)]
        for _k in range(3): cx+=r.uniform(-14,14); cy+=d*r.uniform(8,h*.1+8); q.append((cx,cy))
        o+=f'<polyline points="{pts(q)}" fill="none" stroke="{t["side"]}" stroke-width="4" stroke-linejoin="round" stroke-linecap="round"/>'
    return o+"</g>"+poly(p,"none",INK,ow)+"</g>"
def tuft(x,y,seed,s=1.0,n=7):
    """A clump of pointed leaves growing from a crack: the bible's grass, hard edged, two greens."""
    r=random.Random(seed); L=[]
    for i in range(n):
        a=math.radians(-90+(i-(n-1)/2)*(150/n)+r.uniform(-7,7)); l=s*r.uniform(20,34)*(1-.35*abs(i-(n-1)/2)/(n/2)); w=s*r.uniform(5.5,8)
        ox=x+(i-(n-1)/2)*s*4.2; tx,ty=ox+math.cos(a)*l,y+math.sin(a)*l; px,py=-math.sin(a)*w,math.cos(a)*w; mx,my=ox+math.cos(a)*l*.45,y+math.sin(a)*l*.45
        L.append((abs(i-(n-1)/2),[(ox-px*.5,y+2),(mx-px,my-py),(tx,ty),(mx+px,my+py),(ox+px*.5,y+2)],[(ox,y+2),(mx,my),(tx,ty),(mx+px,my+py),(ox+px*.5,y+2)]))
    L.sort(key=lambda q:-q[0]); o="".join(poly(p,INK,INK,7*s**.5) for _,p,_2 in L)
    return "<g>"+o+"".join(poly(p,"#B4DC3A")+poly(q,"#7DAA25") for _,p,q in L)+"</g>"
def paper(x,y,w,h,seed,ow=5,pins=True,rot=0,shadow=True):
    r=random.Random(seed); p=hewn(x,y,w,h,r,7,2.6,46); i,c=clip(p)
    o=f'<g transform="rotate({rot} {x+w/2} {y+h/2})">'+c
    if shadow: o+=poly(off(p,3,8),"#120A14",extra='opacity=".35"')
    o+=poly(p,CREAM,INK,ow)+f'<g clip-path="url(#{i})"><path d="M{x},{y+h} V{y+h-8} L{x+w*.5},{y+h-5} L{x+w-7},{y+h-9} V{y} H{x+w+4} V{y+h+4}Z" fill="{PAPERD}"/></g>'
    if pins: o+=nail(x+w/2,y+4,.95)
    return o+"</g>"
def rope(d,w=13):
    return f'<g fill="none" stroke-linecap="round"><path d="{d}" stroke="{INK}" stroke-width="{w+8}"/><path d="{d}" stroke="#C99A55" stroke-width="{w}"/><path d="{d}" stroke="#8A5E2E" stroke-width="{w}" stroke-dasharray="3.5 10" stroke-linecap="butt"/><path d="{d}" stroke="#EBC98A" stroke-width="{w*.22}" stroke-dasharray="8 5.5" transform="translate(-{w*.2:.1f} -{w*.2:.1f})" stroke-linecap="butt"/></g>'
def knot(x,y,w=46,h=30,seed=1):
    """Rope lashed round a post."""
    o=""
    for i in range(3): o+=rope(f"M{x-w/2},{y-h/2+i*h/2+3} L{x+w/2},{y-h/2+i*h/2-3}",9)
    return o
def iron(x,y,w,h,seed,ow=6):
    r=random.Random(seed); t=dict(base="#5C5B70",light="#8D8BA0",dark="#454459",side="#2E2D40",grain="#525166")
    o=slab(x,y,w,h,seed,t,ow,0,7,9,0,False)
    return o+nail(x+w/2,y+h*.28,.8)+nail(x+w/2,y+h*.72,.8) if h>50 else o+nail(x+w/2,y+h/2,.8)
def post(x,y,w,h,seed,t=POSTW,ow=8):
    r=random.Random(seed); p=hewn(x,y,w,h,r,10,3,170); i,c=clip(p)
    o="<g>"+c+poly(p,t["base"],INK,ow)+f'<g clip-path="url(#{i})">'
    o+=f'<rect x="{x}" y="{y}" width="{w*.24:.1f}" height="{h}" fill="{t["light"]}"/><rect x="{x+w*.8:.1f}" y="{y}" width="{w*.2+5:.1f}" height="{h}" fill="{t["dark"]}"/>'
    for _ in range(int(h/60)):
        gx=x+r.uniform(.28,.76)*w; gy=y+r.uniform(0,.9)*h; L=r.uniform(40,150)
        o+=f'<path d="M{gx:.1f},{gy:.1f} q4,{L/2:.1f} 0,{L:.1f} q-4,-{L/2:.1f} 0,-{L:.1f}Z" fill="{t["grain"]}"/>'
    return o+"</g>"+poly(p,"none",INK,ow)+"</g>"
def text(s,x,y,size,fill=CREAM,outline=INK,ow=None,anchor="middle",font="Head",lift=True,extra=""):
    ow=size*.2 if ow is None else ow
    a=f'x="{x}" y="{y}" font-family="{font}" font-size="{size}" text-anchor="{anchor}" {extra}'
    o=""
    if outline and ow:
        if lift: o+=f'<text {a} fill="{outline}" stroke="{outline}" stroke-width="{ow}" stroke-linejoin="round" transform="translate(0 {size*.07:.1f})">{s}</text>'
        o+=f'<text {a} fill="{outline}" stroke="{outline}" stroke-width="{ow}" stroke-linejoin="round">{s}</text>'
    return o+f'<text {a} fill="{fill}">{s}</text>'
def carved(s,x,y,size,fill="#3A2010",anchor="middle",font="Head",hi="#FFE9A8"):
    """Dark letters cut into gold or paper: a light lower lip instead of an outline."""
    a=f'font-family="{font}" font-size="{size}" text-anchor="{anchor}"'
    return f'<text x="{x}" y="{y+size*.045:.1f}" {a} fill="{hi}">{s}</text><text x="{x}" y="{y}" {a} fill="{fill}">{s}</text>'
def img(n,x,y,w=None,h=None,extra=""):
    s=(f' width="{w}"' if w else "")+(f' height="{h}"' if h else "")
    return f'<image href="img/{n}" x="{x}" y="{y}"{s} {extra}/>'
def page(body,defs=""):
    return f'''<!doctype html><meta charset="utf-8"><style>
@font-face{{font-family:Head;src:url(fonts/Skranji-Bold.ttf)}}@font-face{{font-family:Body;src:url(fonts/NunitoSans-ExtraBold.ttf)}}
html,body{{margin:0;background:#211522}}svg{{display:block}}</style>
<svg xmlns="http://www.w3.org/2000/svg" width="1920" height="1080" viewBox="0 0 1920 1080"><defs>
<filter id="soft" x="-10%" y="-10%" width="120%" height="120%"><feGaussianBlur stdDeviation="5"/></filter>
<filter id="drop" x="-20%" y="-20%" width="140%" height="150%"><feDropShadow dx="6" dy="12" stdDeviation="0" flood-color="#120A14" flood-opacity=".35"/></filter>{defs}</defs>{body}</svg>'''
