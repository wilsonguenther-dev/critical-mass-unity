#!/usr/bin/env python3
"""columns.py list FILE            the columns as the JSON a workflow matrix takes (and a check of the file)
columns.py table FILE.txt...    the results as one Markdown table, a line a column"""
import collections, json, re, sys

PLAYER = re.compile(r'(newcomer|middling|strong)(\+late0\.8)?(\+still)?')
SWITCHES = re.compile(r'off|(stompLate|stompCrowd|stompWide|stompThrow|edgeFall)(\+(stompLate|stompCrowd|stompWide|stompThrow|edgeFall))*')


def read(path):
    out = []
    for n, line in enumerate(open(path), 1):
        line = line.split('#')[0].strip()
        if not line:
            continue
        p = [x.strip() for x in line.split('|')]
        ok = len(p) == 5 and re.fullmatch(r'[A-Za-z0-9.-]{1,40}', p[0]) and PLAYER.fullmatch(p[1]) and SWITCHES.fullmatch(p[2])
        ok = ok and re.fullmatch(r'\d{1,5}', p[3]) and re.fullmatch(r'\d{1,3}', p[4]) and 0 < int(p[4]) <= 672 and int(p[4]) % 6 == 0
        if not ok:
            sys.exit(f'{path}:{n}: not a column')
        out.append(dict(zip(('name', 'player', 'switches', 'first', 'matches'), p)))
    if not 0 < len(out) <= 20 or len({c['name'] for c in out}) != len(out):
        sys.exit(f'{path}: 1 to 20 columns, each with its own name')
    return out


def table(paths):
    head = ['column', 'matches', 'player wins %', "kaiju's side wins %", 'within a minute at 1:00 %', 'stomps', 'that hit %', 'other fighters hit', 'reds hit', 'player in the ring',
            'player hit', 'player knocked out by it', 'others thrown off', 'player thrown off', 'player leapt off', 'seconds near their kaiju']
    print('|' + '|'.join(head) + '|\n|' + '---|' * len(head))
    for path in sorted(paths):
        s, m, won, side, sided, close = collections.Counter(), 0, 0, 0, 0, 0
        for line in open(path):
            f = line.strip().split(',')
            if f[0] == 'S':
                for kv in f[1:]:
                    k, v = kv.split('=')
                    s[k] += float(v)
            elif f[0] == 'K':
                m += 1
                whose, one, w = int(f[3]), float(f[5]), int(f[7])
                won += w
                close += abs(one) <= 60
                if whose:
                    sided += 1
                    side += w if whose > 0 else 1 - w
        if not m:
            print('|' + re.sub(r'.*/|\.txt$', '', path) + '|0|' + '|' * (len(head) - 2))
            continue
        a = lambda k: f'{s[k] / m:.2f}'
        t = lambda k: f'{s[k]:.0f} in all'
        print('|' + '|'.join([re.sub(r'.*/|\.txt$', '', path), str(m), f'{100 * won / m:.1f}', f'{100 * side / max(1, sided):.1f}', f'{100 * close / m:.1f}', a('stomps'),
                              f"{100 * s['stompsHit'] / max(1, s['stomps']):.0f}", a('hitE'), a('hitRed'), a('meIn'), a('hitMe'), a('koStompMe'), t('thrownE'), t('thrownMe'), t('leapMe'), a('near10foe')]) + '|')


if __name__ == '__main__':
    if len(sys.argv) == 3 and sys.argv[1] == 'list':
        print(json.dumps(read(sys.argv[2])))
    elif len(sys.argv) > 2 and sys.argv[1] == 'table':
        table(sys.argv[2:])
    else:
        sys.exit(__doc__)
