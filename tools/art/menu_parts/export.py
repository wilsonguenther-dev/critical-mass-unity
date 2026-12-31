"""Exports the menu parts (wood, stone, paper, rope, iron, backdrops, figures) as sprites.

    python3 export.py <picture folder> <chromium headless shell>

The picture folder holds the painted story art at menu size (hero.jpg, hill.jpg, <class>_stand.png, head_<class>.png, ...).
Every part is seeded, so a rebuild is identical. Sizes are pixels at 1920 x 1080; files are drawn at 4/3 of that (sharp at
2560 x 1440) and every side is a multiple of 4, which the block compressor needs. Also prints the table WoodSprites.cs holds.
"""
import sys, math, pathlib, io, random
from PIL import Image
from playwright.sync_api import sync_playwright
from kit import *
import kit
SRC=pathlib.Path(sys.argv[1]).resolve(); EXE=sys.argv[2]
HERE=pathlib.Path(__file__).resolve().parent
OUT=HERE.parents[2]/"Assets/_Game/Resources/UI/Menu"
HOV=dict(base="#C07C42",light="#E3A864",dark="#8F5530",side="#54301F",grain="#A2653A")
REST=dict(base="#7D6A60",light="#8E7B70",dark="#63534C",side="#40342F",grain="#705E55")
GOLDH=dict(base="#FFCF55",light="#FFF0B8",dark="#E09A2C",side="#8A5418",grain="#F0B53C")
REDH=dict(base="#DD6650",light="#F29070",dark="#AE453A",side="#5E2222",grain="#C65848")
FOE=dict(base="#C8474F",light="#F0787A",dark="#93303C",side="#561C28",grain="#B43D47")
PARTS=[]   # name, body w, h, pads (l,t,r,b), border inside the body (l,t,r,b), svg
def part(name,w,h,pad,border,f): PARTS.append((name,w,h,pad,border,f(pad[0],pad[1])))
def planks(size,w,h,ow,depth,cut,border,ends=True):
    pad=(8,8,14,depth+20)
    for fam,(n,o) in dict(wood=(WOOD,HOV),gold=(GOLD,GOLDH)).items():
        for st,t,d in (("",n,depth),("-on",o,depth),("-down",n,3),("-rest",REST,depth)):
            if fam=="gold" and st=="-rest": continue
            part(f"{fam}-{size}{st}",w,h,pad,border,lambda x,y,t=t,d=d: plank(x,y,w,h,300+w+h,t,ow,d,nails=False,cut=cut,ends=ends))
planks("l",330,120,8,12,16,(48,22,48,22))
planks("m",330,84,7,10,14,(44,20,44,20))
planks("s",180,54,5,6,8,(26,16,26,16),False)
for st,t,d in (("",RED,6),("-on",REDH,6),("-down",RED,3)):
    part("red-s"+st,72,62,(8,8,14,26),(0,0,0,0),lambda x,y,t=t,d=d: plank(x,y,72,62,122,t,6,d,nails=False,cut=9,ends=False))
for st,t,g,d,e in (("",WOOD,GOLD,10,14),("-on",HOV,GOLDH,10,14),("-down",WOOD,GOLD,3,4)):
    for k,s in (("a",11),("b",12)):
        part(f"sign-{k}{st}",450,78,(8,8,28,30),(0,0,0,0),lambda x,y,s=s,t=t,d=d: plank(x,y,450,78,s,t,7,d,point=True))
    part("sign-play"+st,560,136,(8,16,30,40),(0,0,0,0),lambda x,y,g=g,e=e: plank(x,y,560,136,5,g,9,e,point=True,cut=18)+iron(x+50,y-12,30,166,2))
for k,s in (("a",80),("b",82)):
    part("board-"+k,480,134,(8,8,14,30),(40,20,40,20),lambda x,y,s=s: plank(x,y,480,134,s,WOODD,8,10,nails=False,cut=10))
part("panel",560,700,(8,8,14,30),(60,60,60,60),lambda x,y: plank(x,y,560,700,84,WOODD,8,10,nails=False,cut=16))
part("rail",600,48,(8,8,14,28),(40,14,40,14),lambda x,y: plank(x,y,600,48,33,POSTW,8,8,nails=False,cut=10))
part("post",74,600,(8,8,8,8),(0,40,0,40),lambda x,y: post(x,y,74,600,3))
part("post-thin",46,600,(8,8,8,8),(0,40,0,40),lambda x,y: post(x,y,46,600,31))
part("iron",40,330,(8,8,8,8),(0,30,0,30),lambda x,y: slab(x,y,40,330,5,dict(base="#5C5B70",light="#8D8BA0",dark="#454459",side="#2E2D40",grain="#525166"),6,0,7,9,0,False))
part("nail",20,20,(2,2,2,2),(0,0,0,0),lambda x,y: nail(x+10,y+10,1.0))
part("knot",40,34,(20,20,20,20),(0,0,0,0),lambda x,y: knot(x+20,y+17,40,34))
part("knot-wide",92,30,(20,20,20,20),(0,0,0,0),lambda x,y: knot(x+46,y+15,92,30))
part("rope",16,152,(8,0,8,0),(0,0,0,0),lambda x,y: rope(f"M{x+8},-20 V{y+170}"))
for n,t,ow,d in (("tile-stone",STONE,5,5),("tile-gold",GOLD,5,5),("tile-dark",STONED,5,5),("tile-red",FOE,5,5)):
    part(n,150,90,(8,8,8,16),(24,22,24,22),lambda x,y,t=t,ow=ow,d=d: slab(x,y,150,90,130,t,ow,d,6,10,0,False))
part("slab",300,120,(8,8,14,34),(40,34,40,34),lambda x,y: slab(x,y,300,120,302,STONE,7,11,9,18,0))
for k,i in (("a",0),("b",1)):
    part("plinth-"+k,276,46,(12,46,18,30),(0,0,0,0),lambda x,y,i=i: slab(x,y,276,46,40+i,STONE,7,10)+tuft(x+138-(118 if i%2 else -116),y+18,200+i,.95)+tuft(x+138-(96 if i%2 else -92),y+22,210+i,.7,5))
part("paper",276,86,(8,8,12,18),(30,20,30,20),lambda x,y: paper(x,y,276,86,60,pins=False))
part("ring",120,90,(6,6,6,6),(28,28,28,28),lambda x,y: f'<rect x="{x}" y="{y}" width="120" height="90" rx="20" fill="none" stroke="#FFE08A" stroke-width="7"/>')
def banner(x,y,c,bw=250,H=499):
    cx=x+bw/2;b=y;e=y+H-14
    return (f'<path d="M{cx-bw/2},{b} H{cx+bw/2} V{e-60} L{cx+bw*.3},{e-20} L{cx+bw*.16},{e-46} L{cx},{e+14} L{cx-bw*.2},{e-40} L{cx-bw*.33},{e-12} L{cx-bw/2},{e-62}Z" fill="{c[0]}" stroke="{INK}" stroke-width="8" stroke-linejoin="round"/>'
        f'<path d="M{cx-bw/2+4},{b} h22 l-6,200 l5,{H-14-270} l-21,-10Z" fill="{c[2]}"/><path d="M{cx+bw/2-4},{b} h-26 l8,240 l-6,{H-14-320} l24,8Z" fill="{c[1]}"/>')
part("banner",250,499,(8,8,8,8),(0,0,0,0),lambda x,y: banner(x,y,("#24607A","#1B4A62","#35799A")))
part("banner-on",250,499,(8,8,8,8),(0,0,0,0),lambda x,y: banner(x,y,("#16879B","#0F6479","#2BB3C4")))
def sign(d): return f'<path d="{d}" stroke="{INK}" stroke-width="17" stroke-linecap="round"/><path d="{d}" stroke="{CREAM}" stroke-width="9" stroke-linecap="round"/>'
part("mark-plus",24,24,(9,9,9,9),(0,0,0,0),lambda x,y: sign(f"M{x},{y+12} h24 M{x+12},{y} v24"))
part("mark-minus",24,24,(9,9,9,9),(0,0,0,0),lambda x,y: sign(f"M{x},{y+12} h24"))
part("mark-close",28,28,(9,9,9,9),(0,0,0,0),lambda x,y: sign(f"M{x},{y} l28,28 m0,-28 l-28,28"))
CL=["warrior","farmer","miner","demolitions","builder","healer"]
def uri(n): return (SRC/n).as_uri()
for k in CL:
    im=Image.open(SRC/f"{k}_stand.png"); w=round(im.width*478/im.height)
    part("figure-"+k,w,478,(6,6,14,20),(0,0,0,0),lambda x,y,k=k,w=w: f'<image href="{uri(k+"_stand.png")}" x="{x}" y="{y}" width="{w}" height="478" filter="url(#drop)"/>')
    part("head-"+k,62,74,(1,1,1,1),(0,0,0,0),lambda x,y,k=k: f'<svg x="{x}" y="{y}" width="62" height="74" viewBox="20 0 160 185" preserveAspectRatio="xMidYMid slice"><image href="{uri("head_"+k+".png")}" width="200" height="200"/></svg>')
    part("face-"+k,62,52,(1,1,1,1),(0,0,0,0),lambda x,y,k=k: f'<svg x="{x}" y="{y}" width="62" height="52" viewBox="10 0 180 150" preserveAspectRatio="xMidYMid slice"><image href="{uri("head_"+k+".png")}" width="200" height="200"/></svg>')
# ---- the match screen: dark, slightly see-through trays with a thin wooden rim, so the fight stays the bright part
TRAY="#2A1A1C"
def tray(x,y,w,h,seed,wood="#8A5532",light="#B87C48",rim=6,a=.84,cut=11):
    r=random.Random(seed); p=hewn(x,y,w,h,r,cut,2,120); P=pts(p); i,c=clip(p)
    return (c+f'<polygon points="{P}" fill="{TRAY}" fill-opacity="{a}" stroke="{INK}" stroke-width="{rim*2+5}" stroke-linejoin="round" paint-order="stroke"/>'
        f'<polygon points="{P}" fill="none" stroke="{wood}" stroke-width="{rim*2-3}" stroke-linejoin="round"/>'
        f'<polygon points="{P}" fill="none" stroke="{light}" stroke-width="2.6" stroke-linejoin="round" transform="translate(-1.5 -{rim*.62:.1f})" opacity=".85"/>'
        f'<g clip-path="url(#{i})"><polygon points="{P}" fill="{TRAY}" fill-opacity="{a}" stroke="{INK}" stroke-width="5"/></g>')
for n,k in (("",{}),("-hot",dict(wood="#D9622A",light="#FFC08A")),("-ice",dict(wood="#6FB6D3",light="#E9FBFF"))):
    part("hud-tray"+n,240,120,(12,12,12,12),(30,30,30,30),lambda x,y,k=k: tray(x,y,240,120,31,**k))
def keycap(x,y):
    p=hewn(x,y,40,33,random.Random(7),5,1,60); return poly(off(p,0,4),INK,INK,5)+poly(p,CREAM,INK,4)
part("hud-key",40,33,(4,4,4,8),(12,10,12,10),keycap)
def mouse(x,y,side):
    cx,cy=x+14,y+19; f=lambda on: "#3A2010" if on else CREAM
    l=f'M{cx-13},{cy-1} V{cy-6} Q{cx-13},{cy-18} {cx-1.5},{cy-18} V{cy-1}Z'; r=f'M{cx+13},{cy-1} V{cy-6} Q{cx+13},{cy-18} {cx+1.5},{cy-18} V{cy-1}Z'
    return (f'<rect x="{x}" y="{y}" width="28" height="39" rx="13" fill="{CREAM}" stroke="{INK}" stroke-width="7" paint-order="stroke"/>'
        f'<path d="{l}" fill="{f(side=="l")}" stroke="#3A2010" stroke-width="1.8"/><path d="{r}" fill="{f(side=="r")}" stroke="#3A2010" stroke-width="1.8"/>')
for k in "lr": part("hud-mouse-"+k,28,39,(4,4,4,4),(0,0,0,0),lambda x,y,k=k: mouse(x,y,k))
part("hud-you",76,49,(5,5,5,5),(0,0,0,0),lambda x,y: f'<polygon points="{x},{y} {x+76},{y} {x+76},{y+32} {x+51},{y+32} {x+38},{y+49} {x+25},{y+32} {x},{y+32}" fill="#FFE08A" stroke="{INK}" stroke-width="8" stroke-linejoin="round" paint-order="stroke"/>')
def flake(x,y):
    o=""; cx,cy=x+22,y+22
    for k in range(6):
        a=math.radians(k*60); ux,uy=math.cos(a),math.sin(a)
        o+=f'<path d="M{cx},{cy} L{cx+ux*20:.1f},{cy+uy*20:.1f} M{cx+ux*18-uy*7:.1f},{cy+uy*18+ux*7:.1f} L{cx+ux*12:.1f},{cy+uy*12:.1f} L{cx+ux*18+uy*7:.1f},{cy+uy*18-ux*7:.1f}" stroke="#BFEFFF" stroke-width="4" fill="none" stroke-linecap="round"/>'
    return o
part("hud-flake",44,44,(2,2,2,2),(0,0,0,0),flake)
for k in CL:
    part("card-"+k,102,102,(1,1,1,1),(0,0,0,0),lambda x,y,k=k: f'<svg x="{x}" y="{y}" width="102" height="102" viewBox="10 0 180 180" preserveAspectRatio="xMidYMid slice"><image href="{uri("head_"+k+".png")}" width="200"/></svg>')
def pic(n,x,y,w=None,h=None,extra=""):
    s=(f' width="{w}"' if w else "")+(f' height="{h}"' if h else "")
    return f'<image href="{uri(n)}" x="{x}" y="{y}"{s} {extra}/>'
def bg_main():
    d='filter="url(#drop)"'
    return pic("hero.jpg",-560,0,2546,1080)+pic("rock_01.png",740,660,1560)+pic("kaiju_hero_neutral.png",1000,16,930,896,d)+pic("miner_stand.png",1500,470,None,460,d)+pic("warrior_stand.png",850,440,None,530,d)
def bg_classes(): return pic("hill.jpg",-300,0,2546,1080,'filter="url(#soft)"')+'<rect width="1920" height="1080" fill="#2A1830" opacity=".38"/>'
def wall(seed=4):
    r=random.Random(seed);o='<rect width="1920" height="1080" fill="#17131F"/>';y=-24;k=0
    tones=[STONED,dict(base="#524E63",light="#6B6679",dark="#3F3B50",side="#2B2739",grain="#474358"),dict(base="#454459",light="#5A596F",dark="#353449",side="#262538",grain="#3B3A4F")]
    while y<1080:
        h=r.choice((112,138,164));x=-r.randint(0,170)
        while x<1920:
            w=r.choice((130,180,230,290))+r.randint(-14,14);k+=1;t=r.choice(tones)
            if w<240 and r.random()<.4:
                a=int(h*r.uniform(.4,.6)); o+=slab(x,y,w-7,a-7,2000+k,t,6,0,6,17,0,False)+slab(x,y+a,w-7,h-a-7,3000+k,t,6,0,6,17,1,False)
            else: o+=slab(x,y,w-7,h-7,1000+k,t,6,0,7,24,r.choice((0,1,2)),False)
            x+=w
        y+=h
    return o
LAMP='<radialGradient id="lamp" cx="50%" cy="42%" r="62%"><stop offset="0" stop-color="#FFC46A" stop-opacity=".42"/><stop offset=".55" stop-color="#FF9A4A" stop-opacity=".10"/><stop offset="1" stop-color="#0C0814" stop-opacity=".62"/></radialGradient><rect width="1920" height="1080" fill="url(#lamp)"/>'
def bg_pause():
    d='filter="url(#drop)"'
    return (wall()+LAMP+pic("banner_azure.png",50,150,None,890,d)+slab(1390,900,430,120,700,STONE,8,16,11,26,3)+slab(1430,826,350,84,701,STONE,8,12,10,22,2)
        +tuft(1420,908,30,1.5)+tuft(1465,908,33,1.0,5)+tuft(1780,906,31,1.3)+tuft(1745,832,32,1.0)
        +'<radialGradient id="eg"><stop offset="0" stop-color="#B7F238" stop-opacity=".5"/><stop offset="1" stop-color="#B7F238" stop-opacity="0"/></radialGradient><circle cx="1605" cy="590" r="400" fill="url(#eg)"/>'
        +pic("egg.png",1405,350,None,500,d))
BACK=[("bg-main",bg_main),("bg-classes",bg_classes),("bg-pause",bg_pause),("bg-wall",lambda: wall(9)+LAMP)]
def html(w,h,body):
    return page(body).replace("background:#211522","background:transparent").replace('width="1920" height="1080" viewBox="0 0 1920 1080"',f'width="{w}" height="{h}" viewBox="0 0 {w} {h}"',1)
def main():
    OUT.mkdir(parents=True,exist_ok=True); tmp=SRC.parent/"_export.html"; rows=[]
    only=sys.argv[3:]
    with sync_playwright() as p:
        b=p.chromium.launch(executable_path=EXE)
        pg=b.new_page(viewport=dict(width=1920,height=1080),device_scale_factor=4/3)
        for name,w,h,(l,t,r,bt),bd,svg in PARTS:
            W=math.ceil((w+l+r)/3)*3; H=math.ceil((h+t+bt)/3)*3; r=W-w-l; bt=H-h-t
            rows.append(f'            {{ "{name}", new Part({w}, {h}, {l}, {t}, {r}, {bt}, {bd[0]}, {bd[1]}, {bd[2]}, {bd[3]}) }},')
            if only and name not in only: continue
            tmp.write_text(html(W,H,svg)); pg.goto(tmp.as_uri()); pg.wait_for_timeout(60)
            im=Image.open(io.BytesIO(pg.screenshot(omit_background=True,clip=dict(x=0,y=0,width=W,height=H)))).convert("RGBA")
            assert im.size==(W*4//3,H*4//3),(name,im.size,W,H)
            if name.startswith(("figure","head","face","card")): im=im.quantize(256,method=Image.Quantize.FASTOCTREE,dither=Image.Dither.NONE)
            im.save(OUT/(name+".png"),optimize=True)
        for name,f in BACK:
            if only and name not in only: continue
            tmp.write_text(html(1920,1080,f())); pg.goto(tmp.as_uri()); pg.wait_for_timeout(500)
            im=Image.open(io.BytesIO(pg.screenshot())).convert("RGB").resize((2048,1152),Image.LANCZOS)
            im.save(OUT/(name+".jpg"),quality=88)
        b.close()
    tmp.unlink(missing_ok=True); print("\n".join(rows))
main()
