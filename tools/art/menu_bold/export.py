"""Pictures and the title typeface of the bold menus (Assets/_Game/Runtime/Menu/BoldLook.cs).

The shapes of that look are drawn by the game (BoldShape), so the only pictures are the hill, the fighters, the kaiju, five
faces and the hatchling. Usage: python3 export.py <folder with img/ and fonts/ of the look's sources> <folder of character
renders> <Assets/_Game/Resources/UI>. Every side is a multiple of four, so the block compressor takes all of them.
"""
import math
import os
import sys
from PIL import Image, ImageDraw, ImageFilter
sys.path.insert(0, sys.argv[1])
SRC, CHARS, OUT = sys.argv[1], sys.argv[2], sys.argv[3]
os.chdir(SRC)
T8 = math.tan(math.radians(8))
CLASSES = dict(warrior="warrior", farmer="farmer", miner="miner", demolitions="demolitionist", builder="builder")


def four(im, h):
    w = max(4, round(im.width * h / im.height / 4) * 4)
    p = im.convert("RGBa").resize((w, h), Image.LANCZOS)   # premultiplied: no dark or light seam round the cut-out
    return p.convert("RGBA")


def save(im, name):
    im.save(os.path.join(OUT, "Menu", name), optimize=True, **(dict(quality=90) if name.endswith("jpg") else {}))
    print(name, im.size)


def hill():
    h = Image.open("img/hill.jpg").convert("RGB")
    save(h.resize((2544, 1080), Image.LANCZOS), "bg-hill.jpg")
    soft = h.filter(ImageFilter.GaussianBlur(3.4)).resize((640, 272), Image.LANCZOS)
    haze = Image.new("RGB", soft.size, "#DDF1FF")
    mask = Image.new("L", (1, soft.height))
    for y in range(soft.height):
        mask.putpixel((0, y), round(255 * .35 * y / (soft.height - 1)))
    save(Image.composite(haze, soft, mask.resize(soft.size)), "bg-hill-soft.jpg")


def tile_face(face, box):
    """A face inside the leaning tile: box = where the face stands, tile units (150 a side)."""
    k = 4
    w, h = 172, 150
    pic = Image.new("RGBa", (w * k, h * k))
    f = face.convert("RGBa")
    s = min(box[2] / f.width, box[3] / f.height) * k
    f = f.resize((round(f.width * s), round(f.height * s)), Image.LANCZOS)
    pic.paste(f, (round((box[0] + 11) * k + (box[2] * k - f.width) / 2), round((box[1] + box[3]) * k - f.height)))
    d, c, i = 150 * T8 / 2, 18, 3
    shape = [(d + i, i), (150 + d - c * 1.25, i), (150 + d - c * .62 - 1, c * .36 + i), (150 + d - c * .05 - T8 * c * .9 - i, c * .95 + 1), (150 - d - i, 150 - i), (-d + i, 150 - i)]
    m = Image.new("L", pic.size)
    ImageDraw.Draw(m).polygon([((x + 11) * k, y * k) for x, y in shape], fill=255)
    pic = Image.composite(pic, Image.new("RGBa", pic.size), m)
    return pic.resize((216, 188), Image.LANCZOS).convert("RGBA")


def people(work):
    """The studio renders cut out of their grey, as the look's own prep.py does it."""
    import prep
    os.makedirs(os.path.join(work, "img"), exist_ok=True)
    os.chdir(work)
    for name, kit in CLASSES.items():
        prep.cut(os.path.join(CHARS, kit, "out/renders/hero_pose.png"), name + ".png", hmax=960 if name == "warrior" else 760)
        prep.cut(os.path.join(CHARS, kit, "out/renders/face.png"), name + "-face.png", hmax=420)
    for name in CLASSES:
        body = Image.open(f"img/{name}.png")
        save(four(body, 960 if name == "warrior" else 760), f"bold-figure-{name}.png")
        save(tile_face(Image.open(f"img/{name}-face.png"), (-27, -4, 204, 200) if name == "warrior" else (-12, 2, 174, 164)), f"bold-face-{name}.png")
    os.chdir(SRC)
    healer = Image.open("img/healer.png").convert("RGBA")
    save(four(healer, 700), "bold-figure-healer.png")
    head = healer.crop((190, 0, 440, 240))
    save(tile_face(head, (-8, 8, 166, 160)), "bold-face-healer.png")
    save(four(Image.open("img/kaiju.png").convert("RGBA"), 800), "bold-kaiju.png")
    save(four(Image.open("img/hatchling_head.png").convert("RGBA"), 184), "bold-hatchling.png")


def typeface():
    """Titles: the condensed black cut with the 8 degree lean in its outlines (a leaning style made by Unity is steeper)."""
    from fontTools.ttLib import TTFont
    from fontTools.ttLib.tables._g_l_y_f import GlyphCoordinates
    f = TTFont("fonts/NunitoSans-CondensedBlack.ttf")
    glyf = f["glyf"]
    for n in f.getGlyphOrder():
        g = glyf[n]
        if g.isComposite():
            for c in g.components:
                c.x = round(c.x + c.y * T8)
        elif g.numberOfContours > 0:
            g.coordinates = GlyphCoordinates([(round(x + y * T8), y) for x, y in g.coordinates])
        if hasattr(g, "program"):
            g.removeHinting()
    for n in f.getGlyphOrder():
        glyf[n].recalcBounds(glyf)
        f["hmtx"][n] = (f["hmtx"][n][0], getattr(glyf[n], "xMin", 0) or 0)
    for t in ("fpgm", "prep", "cvt ", "GDEF", "GSUB", "STAT"):
        if t in f:
            del f[t]
    f["post"].italicAngle = -8
    names = {1: "Nunito Sans Condensed Black Lean", 2: "Regular", 3: "NunitoSans-CondensedBlackLean", 4: "Nunito Sans Condensed Black Lean", 6: "NunitoSans-CondensedBlackLean", 16: None, 17: None, 25: None}
    for i, v in names.items():
        f["name"].removeNames(nameID=i)
        if v:
            f["name"].setName(v, i, 3, 1, 0x409)
    out = os.path.join(OUT, "Fonts", "NunitoSans-CondensedBlackLean.ttf")
    f.save(out)
    print(out, os.path.getsize(out))


if __name__ == "__main__":
    import tempfile
    hill()
    with tempfile.TemporaryDirectory() as work:
        people(work)
    typeface()
