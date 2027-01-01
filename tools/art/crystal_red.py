#!/usr/bin/env python3
"""The Crimson Miner's pictures and the results page's baby kaiju of Crimson: their blue crystals in red, by the game's own rule (CMToonCrystalRed in
Assets/_Game/Art/Shaders/CMToonCommon.hlsl). Cloth, steel, eyes and outlines keep every number they have.

  python3 tools/art/crystal_red.py          writes the pictures (the same pixels every time)
  python3 tools/art/crystal_red.py --check  says which are missing or differ, exit 1

A picture both teams use gets a second file beside it, <name>-crimson.png (WoodSprites.For and BoldLook.Figure choose it).
Crimson's own icons are changed in place; a red crystal is not blue any more, so a second run changes nothing. The rule
alone would also take the light on the navy scarf and on the steel round the lamp, which the model's cloth mask spares, so
each picture says where its crystals are, in its own pixels. Needs numpy and Pillow.
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Game", "Resources", "UI")


def rule(rgb):
    """rgb: float sRGB 0..1, (..., 3). Returns the recoloured picture and where the rule took hold."""
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    hit = ~((b < r + 0.18) | (b < g * 0.98) | (b < 0.5))
    red = np.stack([b, r + (g - r) * 0.15, r + (g - r) * 0.19], -1)
    return np.where(hit[..., None], red, rgb), hit


def kaiju(rgb):
    """The same pixels in the two colours of Crimson's kaiju (KaijuLook.Crimson): red, with amber where the cyan is pale."""
    _, hit = rule(rgb)
    glow, light = np.array([0xF5, 0x34, 0x1A]) / 255.0, np.array([0xFF, 0xB2, 0x2E]) / 255.0
    pale = np.clip((rgb[..., :1] - 0.45) / 0.45, 0, 1)
    return np.where(hit[..., None], (glow + (light - glow) * pale) * rgb[..., 2:3], rgb), hit


def box(x0, y0, x1, y1):
    return [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]


def icon(k):
    """The pick's stone on the 216 px icon, k = the icon's size over that."""
    return [[(x * k, y * k) for x, y in [(99, 32), (121, 32), (138, 40), (139, 49), (134, 53), (117, 54), (96, 55), (84, 51), (87, 41)]]]


# picture: (where the red one goes, or None = in place; the outlines of its crystals)
PICTURES = {
    "Menu/bold-figure-miner": ("Menu/bold-figure-miner-crimson", [
        box(12, 130, 124, 301), box(391, 0, 474, 114), box(392, 390, 462, 480), box(277, 86, 304, 123), box(303, 304, 330, 334),
        box(270, 633, 308, 657), box(496, 296, 521, 327), box(499, 609, 530, 637), box(546, 248, 568, 297), box(486, 94, 492, 99)]),
    "Menu/figure-miner": ("Menu/figure-miner-crimson", [
        [(160, 5), (193, 30), (194, 45), (186, 46), (182, 76), (166, 91), (146, 93), (136, 47)],
        [(96, 44), (92, 62), (80, 75), (77, 86), (70, 92), (66, 104), (57, 104), (54, 92), (66, 58), (84, 49)],
        box(92, 108, 101, 118), box(170, 259, 188, 276), box(314, 258, 326, 275), box(250, 332, 305, 404),
        box(128, 529, 162, 561), box(320, 523, 348, 553)]),
    "Menu/portrait-miner": ("Menu/portrait-miner-crimson", [
        [(33, 0), (27, 12), (36, 54), (53, 54), (66, 42), (69, 25), (72, 15), (78, 13), (76, 0)]]),
    "Menu/card-miner": ("Menu/card-miner-crimson", [
        [(26, 0), (22, 11), (28, 42), (42, 42), (52.5, 31.5), (53.5, 16), (55.5, 11.5), (60, 11), (59, 0)]]),
    "Menu/head-miner": ("Menu/head-miner-crimson", [
        [(11, 0), (9, 9), (13, 30), (23.5, 30), (29, 25.5), (31, 21), (32.5, 14), (33, 9), (37, 8.5), (36, 0)]]),
    "Menu/face-miner": ("Menu/face-miner-crimson", [
        [(17, 0), (14, 8), (17, 25), (26, 25), (30, 21), (33, 15), (34, 9), (38, 8.2), (37, 0)]]),
    "Menu/New/card-miner": ("Menu/New/card-miner-crimson", [box(64, 12, 103, 64), box(21, 51, 34, 69), box(113, 54, 119, 61)]),
    "Menu/New/head-miner": ("Menu/New/head-miner-crimson", [box(39, 8, 69, 48), box(8, 37, 18, 52)]),
    "Menu/New/face-miner": ("Menu/New/face-miner-crimson", [box(39, 1, 66, 36), box(12, 26, 22, 39)]),
    "Menu/bold-hatchling": ("Menu/bold-hatchling-crimson", [box(52, 32, 77, 54), box(107, 37, 111, 42)]),
}
KAIJU = {"Menu/bold-hatchling"}
for _kind in ("attack", "class"):
    for _t in (1, 2, 4):
        PICTURES["Icons/%s-miner-crimson@%dx" % (_kind, _t)] = (None, icon(_t / 4.0))


def inside(size, outlines):
    """The pixels whose middle is in one of the outlines."""
    k = 8
    m = Image.new("L", (size[0] * k, size[1] * k), 0)
    d = ImageDraw.Draw(m)
    for o in outlines:
        d.polygon([(x * k, y * k) for x, y in o], fill=255)
    return np.array(m)[k // 2::k, k // 2::k] > 0


def make(name):
    """The red picture of one name, and where it differs from the picture it is made from."""
    old = np.array(Image.open(os.path.join(ROOT, name + ".png")).convert("RGBA"))
    red, hit = (kaiju if name in KAIJU else rule)(old[..., :3] / 255.0)
    hit &= inside((old.shape[1], old.shape[0]), PICTURES[name][1]) & (old[..., 3] > 0)
    new = old.copy()
    new[hit, :3] = np.floor(red[hit] * 255.0 + 0.5).astype(np.uint8)
    return new, hit


def main():
    bad = 0
    for name, (to, _) in PICTURES.items():
        new, hit = make(name)
        path = os.path.join(ROOT, (to or name) + ".png")
        same = os.path.exists(path) and np.array_equal(np.array(Image.open(path).convert("RGBA")), new)
        if "--check" in sys.argv:
            bad += not same
            print("%s %s" % ("ok  " if same else "DIFF", to or name))
        elif not same:
            Image.fromarray(new, "RGBA").save(path, optimize=True)
            print("%s: %d pixels" % (to or name, hit.sum()))
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
