#!/usr/bin/env python3
"""pair-sheets.py LOOK OUT PART : the sheets of one part of a film run, small enough to open at once.

LOOK is the folder run-look.sh filled. Each line of pairs.txt for PART becomes one sheet, 1920 wide: a row a moment, as it is now on the left,
with the switch on on the right, and no words but "now" and "new". A line with nothing new becomes plain pictures, two in a row. With
+films the films of both lie side by side in one film each. Needs Pillow and ffmpeg. A moment only one side has is named and left out.
Ends with 1 when a sheet has nothing on it, or when no picture of a whole sheet differs: then the switch did nothing."""
import fnmatch, os, re, subprocess, sys, tempfile
from PIL import Image, ImageChops, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
WIDE, HALF, HIGH, GAP = 1920, 957, 538, 6
MOST = 60                # rows on one sheet: a JPEG ends at 65535 lines
SAME = 12                # the largest step in brightness (of 255) that is only noise
NUMBER = re.compile(r'^(?:(?:tour|world|flow|shot)-)?\d+-')


def name_of(file):
    return NUMBER.sub('', os.path.splitext(file)[0])


def collect(look, which):
    """({name: picture}, {name: film}) of a set, or of its pictures whose names end in :word. The first of a name counts."""
    which, _, end = which.partition(':')
    pictures, films = {}, {}
    root = os.path.join(look, which)
    for folder in (root, os.path.join(root, 'data')):
        for f in sorted(os.listdir(folder)) if os.path.isdir(folder) else []:
            kind = {'.jpg': pictures, '.mp4': films}.get(os.path.splitext(f)[1].lower())
            name = name_of(f)
            if end and not name.endswith('-' + end):
                continue
            if kind is not None:
                kind.setdefault(name[:-len(end) - 1] if end else name, os.path.join(folder, f))
    return pictures, films


def moments(asked, *sides):
    """The moments asked for, in the order asked; a * takes them in the order of the last side that has them."""
    out = []
    for word in asked:
        name, _, second = word.partition('@')
        k = 1 if second else 0
        have = list(dict.fromkeys(n for side in reversed(sides) for n in side[k]))
        hits = [n for n in have if fnmatch.fnmatchcase(n, name)]
        if not hits:
            print(f'no moment {word}')
        out += [(n, second) for n in hits if (n, second) not in out]
    return out


def take(side, moment, scratch):
    """The picture of a moment, 16 to 9 on black whatever its own shape; None when this side has none."""
    name, second = moment
    path = side[1 if second else 0].get(name)
    if path and second:
        still = os.path.join(scratch, f'{abs(hash((path, second)))}.png')
        subprocess.run(['ffmpeg', '-v', 'error', '-y', '-ss', second, '-i', path, '-frames:v', '1', still], stdin=subprocess.DEVNULL)
        path = still if os.path.exists(still) else None   # the film is shorter than that
    if not path:
        return None
    with Image.open(path) as im:
        im = im.convert('RGB')
        im.thumbnail((HALF, HIGH), Image.LANCZOS)
        if im.size == (HALF, HIGH):
            return im
        out = Image.new('RGB', (HALF, HIGH))
        out.paste(im, ((HALF - im.width) // 2, (HIGH - im.height) // 2))
        return out


def label(word):
    font = ImageFont.load_default(26)
    box = font.getbbox(word)
    im = Image.new('RGB', (box[2] - box[0] + 24, 40), (16, 18, 22))
    ImageDraw.Draw(im).text((12 - box[0], 20), word, font=font, fill=(255, 255, 255), anchor='lm')
    return im


def differs(a, b):
    small = [im.convert('L').resize((240, 135), Image.BOX) for im in (a, b)]
    return ImageChops.difference(*small).getextrema()[1] > SAME


def sheet(rows, out):
    page = Image.new('RGB', (WIDE, len(rows) * (HIGH + GAP) - GAP), (255, 255, 255))
    now, new = label('now'), label('new')
    for k, (left, right, pair) in enumerate(rows):
        y = k * (HIGH + GAP)
        page.paste(left, (0, y))
        page.paste(now, (12, y + 12))
        if right is not None:
            page.paste(right, (WIDE - HALF, y))
            page.paste(new if pair else now, (WIDE - HALF + 12, y + 12))
    page.save(out, quality=86)
    print(f'{out}: {len(rows)} rows, {os.path.getsize(out) / 1e6:.1f} MB')


def film(a, b, out, scratch):
    """Two films side by side, or one alone, without sound."""
    now, new = os.path.join(scratch, 'now.png'), os.path.join(scratch, 'new.png')
    label('now').save(now)
    label('new').save(new)
    if b:
        fit = f'scale={WIDE // 2}:540:force_original_aspect_ratio=decrease,pad={WIDE // 2}:540:(ow-iw)/2:(oh-ih)/2,setsar=1'
        put = ['-i', a, '-i', b, '-i', now, '-i', new, '-filter_complex',
               f'[0:v]{fit}[a];[1:v]{fit}[b];[a][2:v]overlay=12:12[x];[b][3:v]overlay=12:12[y];[x][y]hstack=shortest=1[v]', '-map', '[v]']
    else:
        put = ['-i', a, '-vf', 'scale=1280:-2', '-an']
    done = subprocess.run(['ffmpeg', '-v', 'error', '-y', *put, '-c:v', 'libx264', '-crf', '29', '-pix_fmt', 'yuv420p', '-movflags', '+faststart', out], stdin=subprocess.DEVNULL)
    return done.returncode == 0


def main():
    if len(sys.argv) != 4:
        sys.exit(__doc__)
    look, out, part = sys.argv[1:]
    lines = []
    with open(os.path.join(HERE, 'pairs.txt'), encoding='utf-8') as h:
        for line in h:
            cells = [c.strip() for c in line.split('|')]
            if not line.startswith('#') and len(cells) == 4 and cells[0] == part:
                lines.append(cells[1:])
    if not lines:
        print(f'{part} has no line in pairs.txt: no sheet')
        return 0
    os.makedirs(out, exist_ok=True)
    bad = 0
    with tempfile.TemporaryDirectory() as scratch:
        for n, (now, new, asked) in enumerate(lines, 1):
            asked = [w.strip() for w in asked.split(',') if w.strip()]
            films = '+films' in asked
            asked = [w for w in asked if w != '+films']
            a = collect(look, now)
            b = collect(look, new) if new != '-' else None
            rows, changed = [], False
            for m in moments(asked, *([a, b] if b else [a])):
                left = take(a, m, scratch)
                right = take(b, m, scratch) if b else None
                if left is None or (b and right is None):
                    print(f'{m[0]}{"@" + m[1] if m[1] else ""}: left out, {"now" if left is None else "new"} has no such moment')
                    continue
                if b:
                    changed |= differs(left, right)
                    rows.append((left, right, True))
                elif rows and rows[-1][1] is None:
                    rows[-1] = (rows[-1][0], left, False)
                else:
                    rows.append((left, None, False))
            name = part + (f'-{n}' if len(lines) > 1 else '')
            if len(rows) > MOST:
                print(f'{name}: only the first {MOST} of {len(rows)} rows')
                rows = rows[:MOST]
            if rows:
                sheet(rows, os.path.join(out, name + '.jpg'))
            if not rows or (b and not changed):
                print(f'::error::{name}: ' + ('nothing to show, see above' if not rows else f'no picture of {new} differs from {now}: the switch did nothing'))
                bad = 1
            if films:
                stems = [f for f in (b or a)[1] if f in a[1] and any(fnmatch.fnmatchcase(f, w.partition('@')[0]) for w in asked)]
                for f in stems:
                    if not film(a[1][f], b[1][f] if b else None, os.path.join(out, f'{name}-{f}.mp4'), scratch):
                        print(f'{f}: the two films could not be joined')
    return bad


if __name__ == '__main__':
    sys.exit(main())
