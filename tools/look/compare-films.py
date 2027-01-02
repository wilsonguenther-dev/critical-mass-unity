#!/usr/bin/env python3
"""compare-films.py BEFORE AFTER [-o PAGE.html] : one page of pairs, before and after, by name.

BEFORE and AFTER are two film folders of the demo-look run: whole ones (match/, tour/, world/ ... inside), or one set of each
(world-cams-no-water and world-cams, to see one look off and on). Pictures and films pair up by set and name; the step number in front
of a name does not count, so a stop added in between moves nothing. The same name twice in a set pairs in its order. What only one
side has is listed at the end. The page links to the files where they lie: keep it on the Mac that has both folders.
Click a pair to see it large; space or a click changes between before and after, Escape closes.

A tour part whose scene did not come about writes "[CM.Tour] PART-FAILED <part>: <why>" into its Player.log (DemoTour, TourChecks.Line).
Every such line on either side is printed as "compare-films: PART-FAILED <before|after> <set> <part>: <why>" and listed at the top of the
page; the page is still written, and the exit code is then 3 (0 when every part came about, 1 on a wrong folder)."""
import argparse, html, os, re, sys
from urllib.parse import quote

PICTURES, FILMS = ('.jpg', '.jpeg', '.png'), ('.mp4',)
FAILED = re.compile(r'\[CM\.Tour\] PART-FAILED (\S+): (.*)$')
PARTS_FAILED = 3
NUMBER = re.compile(r'^((?:tour|world|flow|shot)-)?\d+-')


def name_of(file):
    """'tour-07-pause.jpg' and 'tour-09-pause.jpg' are both 'pause'."""
    return NUMBER.sub('', os.path.splitext(file)[0])


def set_of(root, folder):
    """The flag set a file belongs to: the folder above data/, else the folder itself, seen from root."""
    parts = [p for p in os.path.relpath(folder, root).split(os.sep) if p != '.']
    if 'data' in parts:
        parts = parts[:parts.index('data')]
    return parts[-1] if parts else ''


def failed_line(line):
    """(part, why) of a PART-FAILED line, anywhere in the line; None for any other line."""
    m = FAILED.search(line.rstrip('\r\n'))
    return (m.group(1), m.group(2).strip()) if m else None


def failed_parts(root):
    """[(set, part, why)] of every PART-FAILED line in the logs under root, once each, in order. The first log of a run played twice
    (Player-first.log) is left out: the second run is the one filmed."""
    found = []
    for folder, dirs, files in os.walk(root):
        dirs.sort()
        for f in sorted(files):
            if not f.endswith('.log') or f.endswith('-first.log'):
                continue
            with open(os.path.join(folder, f), encoding='utf-8', errors='replace') as h:
                for line in h:
                    got = failed_line(line)
                    row = (set_of(root, folder),) + got if got else None
                    if row and row not in found:
                        found.append(row)
    return found


def collect(root):
    """{(set, kind, name, n): path} of every picture and film; the single frames of a film are left out."""
    found = {}
    for folder, dirs, files in os.walk(root):
        dirs.sort()
        frames = [f for f in files if re.match(r'^f\d{3,}\.jpg$', f)]
        if frames:   # a film's frames: the film stands beside the folder; without it, its middle frame
            if not os.path.exists(folder.rstrip(os.sep) + '.mp4'):
                add(found, set_of(root, os.path.dirname(folder)), 'film', name_of(os.path.basename(folder) + '.x'), os.path.join(folder, sorted(frames)[len(frames) // 2]))
            dirs[:] = []
            continue
        if os.path.basename(folder) == 'stills':   # frames kept from a film
            dirs[:] = []
            continue
        for f in sorted(files):
            end = os.path.splitext(f)[1].lower()
            if end in PICTURES + FILMS:
                add(found, set_of(root, folder), 'film' if end in FILMS else 'picture', name_of(f), os.path.join(folder, f))
    return found


def add(found, which, kind, name, path):
    n = 1
    while (which, kind, name, n) in found:
        n += 1
    found[(which, kind, name, n)] = path


def pair(before, after):
    """The keys in both, in the order of AFTER, then those of one side only. Two folders of one set each pair whatever the sets are called."""
    if len({k[0] for k in before}) == 1 and len({k[0] for k in after}) == 1:
        before = {('',) + k[1:]: v for k, v in before.items()}
        after = {('',) + k[1:]: v for k, v in after.items()}
    both = [(k, before[k], after[k]) for k in after if k in before]
    return both, [(k, before[k]) for k in before if k not in after], [(k, after[k]) for k in after if k not in before]


def title(key):
    which, kind, name, n = key
    return name + (f' ({n})' if n > 1 else '') + (', film' if kind == 'film' else '')


def link(path, page):
    return quote(os.path.relpath(path, os.path.dirname(os.path.abspath(page))).replace(os.sep, '/'))


def show(path, page):
    src = link(path, page)
    if path.lower().endswith(FILMS):
        return f'<video src="{src}" preload="none" muted loop playsinline controls></video>'
    return f'<img src="{src}" loading="lazy" alt="">'


STYLE = '''
:root{color-scheme:light dark;--back:#fff;--ink:#1b1e24;--soft:#5c6370;--line:#d9dce2}
@media (prefers-color-scheme:dark){:root{--back:#15171b;--ink:#e8eaee;--soft:#9aa1ad;--line:#30343c}}
body{margin:0 auto;max-width:1900px;padding:24px;background:var(--back);color:var(--ink);font:16px/1.45 system-ui,sans-serif}
h1{font-size:24px;margin:0 0 4px}h2{font-size:19px;margin:36px 0 8px}p{color:var(--soft);margin:0 0 16px}
input{font:inherit;padding:8px 12px;width:min(100%,360px);border:1px solid var(--line);border-radius:6px;background:var(--back);color:var(--ink)}
section{border-top:1px solid var(--line);padding:14px 0}h3{font-size:16px;margin:0 0 8px}
.two{display:grid;grid-template-columns:1fr 1fr;gap:8px}figure{margin:0}figcaption{color:var(--soft);font-size:14px}
img,video{width:100%;display:block;background:#0002}img{cursor:zoom-in}
dialog{border:0;padding:0;background:#000;color:#fff;max-width:100vw;max-height:100vh;width:100vw;height:100vh}
dialog img{width:100%;height:calc(100vh - 34px);object-fit:contain;cursor:pointer}dialog p{color:#fff;margin:0;padding:5px 12px}
'''
SCRIPT = '''
const box=document.querySelector('dialog'),big=box.querySelector('img'),says=box.querySelector('p');let two=[],at=0;
const draw=()=>{big.src=two[at].src;says.textContent=['Before','After'][at]+': '+two[at].closest('section').dataset.name};
const turn=()=>{at=1-at;draw()};
document.querySelectorAll('section').forEach(s=>{const i=[...s.querySelectorAll('img')];
 if(i.length==2)i.forEach((e,n)=>e.onclick=()=>{two=i;at=n;draw();box.showModal()});
 const v=[...s.querySelectorAll('video')];if(v.length==2){v[0].onplay=()=>{v[1].currentTime=v[0].currentTime;v[1].play()};v[0].onpause=()=>v[1].pause()}});
big.onclick=turn;box.onkeydown=e=>{if(e.key==' '){e.preventDefault();turn()}};
document.querySelector('input').oninput=e=>{const w=e.target.value.toLowerCase();
 document.querySelectorAll('section').forEach(s=>s.hidden=!s.dataset.name.toLowerCase().includes(w))};
'''


def page_of(before_dir, after_dir, page):
    both, gone, new = pair(collect(before_dir), collect(after_dir))
    out = ['<!DOCTYPE html><html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width">',
           f'<title>Before and after</title><style>{STYLE}</style><h1>Before and after</h1>',
           f'<p>Before: {html.escape(before_dir)}<br>After: {html.escape(after_dir)}<br>{len(both)} pairs, {len(gone)} only before, {len(new)} only after. '
           'Click a picture to see it large, then space changes between the two. Playing the film on the left plays both.</p>',
           '<input type="search" placeholder="Show only names with these letters" aria-label="Show only names with these letters">']
    last = None
    for key, a, b in both:
        if key[0] != last:
            last = key[0]
            if last:
                out.append(f'<h2>{html.escape(last)}</h2>')
        t = html.escape(title(key), quote=True)
        out.append(f'<section data-name="{html.escape(key[0], quote=True)} {t}"><h3>{t}</h3><div class="two">'
                   f'<figure>{show(a, page)}<figcaption>Before</figcaption></figure><figure>{show(b, page)}<figcaption>After</figcaption></figure></div></section>')
    for words, some in (('Only before', gone), ('Only after', new)):
        if not some:
            continue
        out.append(f'<h2>{words}</h2><ul>')
        out += [f'<li><a href="{link(p, page)}">{html.escape((k[0] + ": " if k[0] else "") + title(k))}</a></li>' for k, p in some]
        out.append('</ul>')
    out.append(f'<dialog><p></p><img alt=""></dialog><script>{SCRIPT}</script></html>')
    return '\n'.join(out), len(both), len(gone), len(new)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('before')
    ap.add_argument('after')
    ap.add_argument('-o', '--out', default='compare.html', help='the page to write (compare.html here)')
    a = ap.parse_args()
    for d in (a.before, a.after):
        if not os.path.isdir(d):
            sys.exit(f'compare-films: no folder {d}')
    text, both, gone, new = page_of(a.before, a.after, a.out)
    if both == 0:
        sys.exit(f'compare-films: nothing in the two folders has the same name ({gone} only before, {new} only after)')
    failed = [('before',) + r for r in failed_parts(a.before)] + [('after',) + r for r in failed_parts(a.after)]
    if failed:
        rows = ''.join(f'<li>{html.escape(side)} {html.escape(s)} <b>{html.escape(part)}</b>: {html.escape(why)}</li>' for side, s, part, why in failed)
        text = text.replace('<input type="search"', f'<p><b>{len(failed)} tour parts whose scene did not come about:</b></p><ul>{rows}</ul><input type="search"', 1)
    with open(a.out, 'w', encoding='utf-8') as f:
        f.write(text)
    print(f'{both} pairs, {gone} only before, {new} only after: {os.path.abspath(a.out)}')
    for side, s, part, why in failed:
        print(f'compare-films: PART-FAILED {side} {s or "."} {part}: {why}')
    if failed:
        sys.exit(PARTS_FAILED)


if __name__ == '__main__':
    main()
