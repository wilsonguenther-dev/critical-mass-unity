"""Draws the Demolitionist's prybar as a weapon icon, in the disc and team ring of the other weapon icons.

    python3 prybar_icon.py <chromium headless shell>

Writes attack-prybar-<team>@1x/2x/4x.png beside them. The disc is taken from the Builder's icon (its clean right half twice) with the
middle filled in, so the ring matches to the pixel.
"""
import io, pathlib, sys
from PIL import Image, ImageDraw
from playwright.sync_api import sync_playwright
ICONS=pathlib.Path(__file__).resolve().parents[3]/"Assets/_Game/Resources/UI/Icons"
INK="#0B0F1E"
# one bar, upright, 0..200 wide, 0..400 high; turned 38 degrees when it is placed
HOOK="M86,112 C82,58 96,18 136,16 C164,15 182,34 190,64 L176,70 L160,58 L162,82 L148,84 C140,66 132,58 126,62 C116,70 116,92 118,112 Z"
SHAFT="M86,108 H118 V330 H86 Z"
FOOT="M84,326 H120 L124,362 L112,392 H94 L78,364 Z"
def bar():
    o=f'<g stroke="{INK}" stroke-width="13" stroke-linejoin="round">'+"".join(f'<path d="{d}" fill="#6F7690"/>' for d in (FOOT,SHAFT,HOOK))+"</g>"
    o+=f'<path d="{FOOT}" fill="#7B839C"/><path d="M84,326 H100 L98,392 H94 L78,364Z" fill="#A9B1C6"/><path d="M110,326 H120 L124,362 L112,392 H106Z" fill="#4A5068"/>'
    o+=f'<path d="{SHAFT}" fill="#7B839C"/><path d="M86,108 h11 V330 h-11Z" fill="#B4BCD0"/><path d="M109,108 h9 V330 h-9Z" fill="#4A5068"/>'
    o+=f'<path d="{HOOK}" fill="#7B839C"/><path d="M86,112 C82,58 96,18 136,16 C150,15 162,20 171,30 C140,24 112,34 101,112Z" fill="#C6CDDD"/>'
    o+='<path d="M118,112 C116,92 116,70 126,62 C132,58 140,66 148,84 L150,70 C138,46 120,46 112,66 C107,80 108,96 109,112Z" fill="#4A5068"/><path d="M190,64 L176,70 L160,58 L158,46 C168,44 180,50 190,64Z" fill="#E4E9F2"/>'
    # leather grip and two brass bands, the colours of the other weapons
    o+=f'<g stroke="{INK}" stroke-width="7" stroke-linejoin="round"><rect x="79" y="214" width="46" height="96" rx="8" fill="#8A4B36"/><rect x="76" y="198" width="52" height="22" rx="6" fill="#C98F3E"/><rect x="76" y="304" width="52" height="22" rx="6" fill="#C98F3E"/></g>'
    for y in (228,250,272,294): o+=f'<path d="M82,{y+8} L122,{y-6}" stroke="#5E2F24" stroke-width="6"/>'
    o+='<path d="M85,224 V302" stroke="#B66B4C" stroke-width="7" opacity=".8"/><path d="M82,203 H102 M82,309 H102" stroke="#F3CB77" stroke-width="6" stroke-linecap="round"/>'
    return o
def main():
    S=864   # 4 x the largest size
    svg=f'<svg xmlns="http://www.w3.org/2000/svg" width="{S}" height="{S}" viewBox="0 0 864 864"><g transform="translate(432 432) rotate(38) scale(2.0 1.62) translate(-116 -204)">{bar()}</g></svg>'
    with sync_playwright() as p:
        b=p.chromium.launch(executable_path=sys.argv[1]); pg=b.new_page(viewport=dict(width=S,height=S))
        pg.set_content(f'<body style="margin:0;background:transparent">{svg}</body>')
        art=Image.open(io.BytesIO(pg.screenshot(omit_background=True))).convert("RGBA"); b.close()
    for team in ("azure","crimson"):
        disc=Image.open(ICONS/f"attack-builder-{team}@4x.png").convert("RGBA"); w=disc.width
        disc.paste(disc.crop((w-w//2,0,w,w)).transpose(Image.FLIP_LEFT_RIGHT),(0,0))   # the mallet's handle crosses the ring on the left
        big=disc.resize((S,S),Image.LANCZOS); mask=Image.new("L",(S,S),0); r=S*0.405
        ImageDraw.Draw(mask).ellipse((S/2-r,S/2-r,S/2+r,S/2+r),fill=255)
        big.paste(Image.new("RGBA",(S,S),disc.getpixel((w//2,round(w*0.13)))),(0,0),mask)
        big.alpha_composite(art)
        for k in (1,2,4):
            n=Image.open(ICONS/f"attack-builder-{team}@{k}x.png").size
            big.resize(n,Image.LANCZOS).save(ICONS/f"attack-prybar-{team}@{k}x.png",optimize=True)
main()
