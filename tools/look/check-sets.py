#!/usr/bin/env python3
"""check-sets.py RUNTIME [PART=SET|SET ...] : is every command line of flag-sets.txt one the game understands?

RUNTIME is Assets/_Game/Runtime of the very commit the build was made from. A switch counts when the game's own code has it as a word
(comments do not count), spelled the way the code compares it. The words after -tourPart, -without and -quality, and the numbers, are
checked too. With parts: every set named there must exist, and so must the sets its line in pairs.txt lays side by side. Plays nothing.
Ends with 1 and one line for each thing that is wrong, so that a film is never made with a switch that does nothing."""
import os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))
UNITY = {'-batchmode', '-nographics'}
NUMBER = {'-soundvolume', '-fastclock', '-seed', '-autoplayspeed', '-autoplaytimeout', '-autoplaytitleseconds', '-autoplaymatches',
          '-matchvideofps', '-matchvideomaxseconds', '-matchvideoquality', '-matchvideoresultsseconds'}
SIZE, PATH = {'-toursize', '-matchvideosize'}, {'-matchvideo'}
QUALITY = ('Very Low', 'Low', 'Medium', 'High', 'Very High', 'Ultra')
COMMENT = re.compile(r'("(?:\\.|[^"\\\n])*")|//[^\n]*|/\*.*?\*/', re.S)


def sources(root):
    found = {}
    for folder, _, files in os.walk(root):
        for f in files:
            if f.endswith('.cs'):
                with open(os.path.join(folder, f), encoding='utf-8-sig') as h:
                    found[os.path.join(folder, f)] = COMMENT.sub(lambda m: m.group(1) or ' ', h.read())
    return found


def one(code, pattern, what):
    for text in code.values():
        m = re.search(pattern, text, re.S)
        if m:
            return m.group(1)
    sys.exit(f'check-sets: the game\'s code has no {what}; is this its Runtime folder?')


def rows(path, columns):
    out = []
    with open(path, encoding='utf-8') as h:
        for n, line in enumerate(h, 1):
            if line.strip() and not line.lstrip().startswith('#'):
                cells = [c.strip() for c in line.rstrip('\n').split('|')]
                out.append((n, cells if len(cells) == columns else None))
    return out


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    code, bad, notes = sources(sys.argv[1]), [], []
    words = {w for text in code.values() for w in re.findall(r'"(-[A-Za-z][A-Za-z0-9]*)"', text)}
    parts = set(re.findall(r'"([^"]+)"', one(code, r'string\[\] PartNames = \{(.*?)\};', 'DemoTour.PartNames')))
    looks = set()
    consts = dict(re.findall(r'(\w+) = "(-\w+)"', next(t for t in code.values() if 'class FilmLooks' in t)))
    for item in one(code, r'string\[\] Approved =\s*\{(.*?)\};', 'FilmLooks.Approved').split(','):
        item = item.strip()
        if item.endswith('.Flag'):
            name = item.split('.')[-2]
            looks.add(one(code, r'class ' + name + r'\b.*?const string Flag = "-(\w+)"', item).lower())
        elif item:
            looks.add(consts[item].lstrip('-').lower())
    always = {m.group(1).lower() for t in code.values() if re.search(r'const bool Default = true', t) for m in [re.search(r'const string Flag = "(-\w+)"', t)] if m}

    sets = {}
    for n, cells in rows(os.path.join(HERE, 'flag-sets.txt'), 4):
        if cells is None:
            bad.append(f'flag-sets.txt line {n}: not "name | seconds | class | switches"')
            continue
        name, limit, cls, args = cells
        say = lambda what: bad.append(f'{name}: {what}')
        if name in sets:
            say('stands in the file twice')
        sets[name] = args
        if not limit.isdigit() or cls not in list('012345'):
            say(f'time limit "{limit}" or class "{cls}"')
        given, low = args.split(), [a.lower() for a in args.split()]
        i = 0
        while i < len(given):
            a, l = given[i], low[i]
            i += 1
            if not a.startswith('-'):
                say(f'"{a}" follows no switch that takes a word')
                continue
            if l in UNITY:
                continue
            if a not in words and l not in words:
                near = sorted(w for w in words if w.lower() == l)
                say(f'the game has no switch {a}' + (f' (it is spelled {near[0]})' if near else ''))
                continue
            if l in always:
                notes.append(f'{name}: {a} changes nothing, that look is always on')
            takes = l in NUMBER | SIZE | PATH | {'-tourpart', '-without', '-quality'}
            if not takes:
                continue
            value = given[i] if i < len(given) and not given[i].startswith('-') else None
            i += value is not None
            if value is None:
                say(f'{a} needs a word after it')
            elif l in NUMBER and not re.fullmatch(r'\d+(\.\d+)?', value):
                say(f'{a} {value}: not a number')
            elif l in SIZE and not re.fullmatch(r'\d+x\d+', value):
                say(f'{a} {value}: not a size')
            elif l == '-quality' and value not in QUALITY:
                say(f'{a} {value}: not a quality')
            elif l == '-tourpart' and set(value.lower().split(',')) - parts:
                say('the game films no part ' + ', '.join(sorted(set(value.lower().split(',')) - parts)))
            elif l == '-without' and set(value.lower().split(',')) - looks:
                say('-without: no approved look ' + ', '.join(sorted(set(value.lower().split(',')) - looks)))
        if '-tourpart' in low and '-demotour' not in low:
            say('-tourPart without -demoTour')

    pairs = {}
    for n, cells in rows(os.path.join(HERE, 'pairs.txt'), 4):
        if cells is None:
            bad.append(f'pairs.txt line {n}: not "part | now | new | moments"')
            continue
        pairs.setdefault(cells[0], set()).update(c.split(':')[0] for c in cells[1:3] if c != '-')
    for text in sys.argv[2:]:
        part, _, named = text.partition('=')
        have = named.split('|')
        bad += [f'part {part}: flag-sets.txt has no set {s}' for s in have if s not in sets]
        bad += [f'part {part}: its sheet needs the set {s}, which this part does not play' for s in sorted(pairs.get(part, set()) - set(have))]
    for note in sorted(set(notes)):
        print('note:', note)
    for b in bad:
        print(f'::error::{b}' if os.environ.get('GITHUB_ACTIONS') else 'WRONG: ' + b)
    print(f'{len(sets)} sets, {len(sys.argv) - 2} parts, {len(words)} switches in the code, {len(bad)} wrong')
    return 1 if bad else 0


if __name__ == '__main__':
    sys.exit(main())
