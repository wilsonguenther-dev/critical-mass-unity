#!/usr/bin/env python3
"""One page about one match or many, from match records (tools/data/README.md). Python standard library only; the page is one file
with its pictures inside and loads nothing.

  match_report.py RECORD_OR_FOLDER... --out page.html
  match_report.py FOLDER_A --against FOLDER_B --out page.html [--names "before,after"]      two sets side by side
  --json FILE   the numbers of every match as well
"""
import argparse, html, json, math, os, statistics, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import match_data as d

E = html.escape
W = 960
SCREEN_CHECKS = {"no-body": "A fighter in view has no visible body", "empty-mesh": "An empty mesh", "material": "A missing or pink material",
                 "height": "Below the ground or floating", "goal": "The goal line names something impossible now", "text": "A text that does not fit"}
RULE_CHECKS = {"stuck": "A fighter stuck for 5 seconds", "stand-off": "Two enemies within 3 m for 2 seconds without a swing", "off-ground": "A fighter where there is no ground"}


def clock(t):
    return "never" if t is None else f"{int(t) // 60}:{int(t) % 60:02d}"


def num(v, unit=""):
    if v is None:
        return "-"
    if unit == "clock":
        return clock(v)
    if unit == "%":
        return f"{100 * v:.1f}%" if abs(v) < 0.1 else f"{100 * v:.0f}%"
    s = f"{v:.0f}" if abs(v) >= 20 else f"{v:.2f}" if 0 < abs(v) < 0.095 else f"{v:.1f}"
    return s + (" " + unit if unit else "")


def cls(c):
    return d.CLASS_NAMES.get(c, c)


def mean(v):
    v = [x for x in v if x is not None]
    return statistics.fmean(v) if v else None


def middle(v):
    v = [x for x in v if x is not None]
    return statistics.median(v) if v else None


# ---------------------------------------------------------------- pictures

class Plot:
    """A time picture: minutes along the bottom, one scale up the side."""
    L, R, T, B = 46, 14, 12, 24

    def __init__(self, seconds, lo, hi, height=200):
        self.s, self.lo, self.hi, self.h, self.b = max(seconds, 1), lo, hi if hi > lo else lo + 1, height, []
        step = next(x for x in (0.5, 1, 2, 5, 10, 20, 25, 50, 100, 200, 500, 1000) if (self.hi - lo) / x <= 5.5)
        v = math.ceil(lo / step) * step
        while v <= self.hi + 1e-9:
            self.b.append(f'<line class="{"axis" if abs(v) < 1e-9 else "grid"}" x1="{self.L}" x2="{W - self.R}" y1="{self.y(v):.1f}" y2="{self.y(v):.1f}"/><text class="tick" x="{self.L - 6}" y="{self.y(v) + 4:.1f}" text-anchor="end">{abs(v):g}</text>')
            v += step
        every = 30 if seconds < 200 else 60
        for t in range(0, int(seconds) + 1, every):
            self.b.append(f'<text class="tick" x="{self.x(t):.1f}" y="{height - 6}" text-anchor="middle">{clock(t)}</text>')

    def x(self, t): return self.L + (W - self.L - self.R) * t / self.s
    def y(self, v): return self.T + (self.h - self.T - self.B) * (1 - (min(max(v, self.lo), self.hi) - self.lo) / (self.hi - self.lo))

    def line(self, pts, css, name="", tip=""):
        if pts:
            self.b.append(f'<path class="ln {css}" d="M' + "L".join(f"{self.x(t):.1f} {self.y(v):.1f}" for t, v in pts) + f'">{f"<title>{E(tip)}</title>" if tip else ""}</path>')
            if name:
                self.b.append(f'<text class="name" x="{W - self.R - 4}" y="{max(self.T + 10, self.y(pts[-1][1]) - 6):.1f}" text-anchor="end">{E(name)}</text>')

    def band(self, a, b, css, tip):
        self.b.append(f'<rect class="{css}" x="{self.x(a):.1f}" y="{self.T}" width="{max(1.5, self.x(b) - self.x(a)):.1f}" height="{self.h - self.T - self.B}"><title>{E(tip)}</title></rect>')

    def mark(self, t, css, tip, label=""):
        x = self.x(t)
        self.b.append(f'<g><title>{E(tip)}</title><line class="mk {css}" x1="{x:.1f}" x2="{x:.1f}" y1="{self.T}" y2="{self.h - self.B}"/><rect x="{x - 5:.1f}" y="{self.T}" width="10" height="{self.h - self.T - self.B}" fill="transparent"/>'
                      + (f'<text class="name" x="{x + 4:.1f}" y="{self.T + 10}">{E(label)}</text>' if label else "") + "</g>")

    def svg(self, what, series=None):
        """series: [(name, [(t, text)])] for the pointer: it shows the values of the moment under it."""
        data = f" data-l='{self.L}' data-r='{self.R}' data-s='{self.s:g}' data-v='{E(json.dumps(series, separators=(',', ':')))}'" if series else ""
        return f'<svg class="plot" viewBox="0 0 {W} {self.h}" role="img" aria-label="{E(what)}"{data}>{"".join(self.b)}</svg>'


def thin(line, every=1.0):
    """One point a second is enough for the eye."""
    out = []
    for t, v in line:
        if not out or t - out[-1][0] >= every - 1e-9:
            out.append((round(t, 2), v))
    return out


def island(m):
    """The island from above: runs of ground in each row of the map, once, as a symbol that every small map uses."""
    b = []
    for z, row in enumerate(m.rows):
        x = 0
        while x < len(row):
            c, x0 = row[x], x
            while x < len(row) and row[x] == c:
                x += 1
            k = {"1": "gr", "5": "gr", "7": "br", "2": "wa", "3": "wa", "4": "wa", "6": "we", "8": "wa", "9": "wa"}.get(c)
            if k:
                b.append(f'<rect class="{k}" x="{x0}" y="{z}" width="{x - x0}" height="1.02"/>')
    for k, x, z, r, name in m.places:
        if k in ("hill", "egg", "pad"):
            b.append(f'<circle class="pl" cx="{x}" cy="{z}" r="{max(r, 1.5)}"/>')
    w, h = len(m.rows[0]), len(m.rows)
    return f'<svg width="0" height="0" style="position:absolute"><symbol id="isle" viewBox="0 0 {w} {h}">{"".join(b)}</symbol></svg>', w, h


def heat_map(title, cells, unit, size, note="", top=None):
    w, h = size
    own = max(cells.values(), default=0)
    most = top or own   # the colours of two sets share one scale; the words name this set's own number
    b = [f'<use href="#isle" width="{w}" height="{h}"/>']
    for (x, z), v in sorted(cells.items()):
        k = min(5, int(5 * math.sqrt(v / most)) + 1) if most else 1
        b.append(f'<rect class="h{k}" x="{x * 2}" y="{z * 2}" width="2" height="2"><title>{num(v, unit)} a match</title></rect>')
    for name, x, z, dy in (("hill", w / 2, 40, 9.5), ("egg", w / 2, 8, -3)):
        b.append(f'<text class="isn" x="{x}" y="{z + dy}" text-anchor="middle">{name}</text>')
    total = sum(cells.values())
    return f'<figure><figcaption><b>{E(title)}</b> {E(note)}</figcaption><svg viewBox="0 0 {w} {h}" role="img" aria-label="{E(title)}">{"".join(b)}</svg><p class="small">{"Nothing in these matches." if not total else f"Darkest square: {num(own, unit)} a match. All: {num(total, unit)} a match."}</p></figure>'


def table(head, rows, css=""):
    return f'<div class="wide"><table class="{css}"><tr>' + "".join(f"<th>{h}</th>" for h in head) + "</tr>" + "".join("<tr>" + "".join(f"<td>{c}</td>" for c in r) + "</tr>" for r in rows) + "</table></div>"


def legend(*items):
    return '<p class="legend">' + "".join(f'<span><i class="{c}"></i>{E(t)}</span>' for c, t in items) + "</p>"


# ---------------------------------------------------------------- the parts of the page

def seat(m):
    team, c = m.classes_at(0).get(m.player, ("", "nobody"))
    return f"{cls(c)} of {team}"


def part_score(ms):
    if len(ms) == 1:
        m = ms[0]
        p = Plot(m.seconds, 0, max(max(r[2], r[3]) for r in m.now) * 1.1, 220)
        for n, (t, team) in enumerate(m.lead_list):
            p.mark(t, "lead", f"{clock(t)}: {team} {'takes the lead' if n else 'is the first to lead'}", "lead changes" if n else "")
        az, cr = [(r[0], r[2]) for r in m.now], [(r[0], r[3]) for r in m.now]
        p.line(thin(az), "az", "Azure"), p.line(thin(cr), "cr", "Crimson")
        return legend(("az", "Azure"), ("cr", "Crimson")) + p.svg("Hill seconds of both teams over time", [["Azure", [[t, num(v)] for t, v in thin(az, 2)]], ["Crimson", [[t, num(v)] for t, v in thin(cr, 2)]]])
    top = max(abs(r[2] - r[3]) for m in ms for r in m.now)
    low = min(min(r[2] - r[3] for r in m.now) for m in ms)
    p = Plot(max(m.seconds for m in ms), min(low, -top / 4), top, 260)
    for m in ms:
        a, c = m.end[2], m.end[3]
        p.line(thin([(r[0], r[2] - r[3]) for r in m.now], 4), "one " + ("az" if a >= c else "cr"), tip=f"{m.name}: {num(a)} to {num(c)}, {max(0, len(m.lead_list) - 1)} lead changes")
    seconds = range(0, int(max(m.seconds for m in ms)) + 1, 4)
    rows = [{int(r[0]): r[2] - r[3] for r in m.now} for m in ms]
    mid = [(t, middle([r.get(t) for r in rows])) for t in seconds]
    p.line([(t, v) for t, v in mid if v is not None], "mid", "the middle of all matches")
    return ('<p>Each thin line is a match: how many hill seconds Azure is ahead (above the line) or behind (below it). A match that is in doubt stays near the line and crosses it.</p>'
            + legend(("az", "Azure won"), ("cr", "Crimson won"), ("mid", "the middle of all matches")) + p.svg("Lead of Azure over time in every match", [["middle match, Azure ahead by", [[t, num(v)] for t, v in mid if v is not None]]]))


def part_late(ms):
    """Who leads near the end, whether the gap can still be caught, and what came of it."""
    rows = []
    for left in d.LEFT:
        v = [(m.late[left], m.teams().get(m.player)) for m in ms if left in m.late]
        if not v:
            continue
        led = [x for x, _ in v if x[0]]
        rows.append([f"{left // 60}:{left % 60:02d}", num(middle([x[1] for x, _ in v]), "s"), num(mean([x[0] == own for x, own in v]), "%"), num(mean([x[2] for x, _ in v]), "%"),
                     num(mean([x[3] > 0 for x, _ in v]), "%"), num(mean([x[3] for x, _ in v])), num(mean([x[4] for x in led]), "%")])
    if not rows:
        return '<p class="small">No match here was played to the whistle.</p>'
    return ('<p>A second on the hill is one point, so a side can catch up as long as it is not further behind than there are seconds left.</p>'
            + table(["Time left", "Gap in the middle match", "The player's side leads", "Can still be caught", "The lead changes after that", "Changes a match", "Who leads then wins"], rows))


def frames_svg(m, seconds):
    if not m.frames:
        return '<p class="small">No picture was drawn in this match (or its frame times are not beside the record), so there is no frame time.</p>', []
    worst = {}
    for t, v in m.frames:
        worst[int(t)] = max(worst.get(int(t), 0), v)
    pts = sorted(worst.items())
    p = Plot(seconds, 0, max(50, sorted(v for _, v in pts)[int(0.995 * (len(pts) - 1))]), 130)
    p.b.append(f'<line class="lim" x1="{p.L}" x2="{W - p.R}" y1="{p.y(33.3):.1f}" y2="{p.y(33.3):.1f}"/><text class="name" x="{p.L + 4}" y="{p.y(33.3) - 4:.1f}">33 ms: under 30 pictures a second</text>')
    p.line(pts, "ms")
    bad, rows = sorted(m.frames, key=lambda f: -f[1]), []
    for t, v in bad:
        if len(rows) == 8 or v <= 33.4:
            break
        if any(abs(t - r[0]) < 2 for r in rows):
            continue
        what = [e for e in m.events if abs(e[0] - t) <= 0.5 and e[1] in d.WEIGHT or e[1] in d.EVERYWHERE and abs(e[0] - t) <= 0.5]
        names = sorted({e[1] for e in what}, key=lambda k: -(d.WEIGHT.get(k, 0) + d.EVERYWHERE.get(k, 0)))[:3]
        cost = next((s for s in m.slow if abs(s[0] - t) <= 0.3), None)
        rows.append((t, v, ", ".join(names) or "nothing special", ", ".join(f"{E(n)} {x:.0f} ms" for n, x in cost[2]) if cost and cost[2] else "not measured"))
    tab = table(["When", "Frame", "What happened then", "What took the time"], [[clock(t), f"{v:.0f} ms", a, b] for t, v, a, b in rows]) if rows else "<p>No frame was slower than 33 ms.</p>"
    return p.svg("Slowest frame of every second", [["slowest frame of this second", [[t, f"{v:.0f} ms"] for t, v in pts]]]), [tab]


FORMULA = ("<p class='small'><b>The formula.</b> Everything that happens adds its worth, and that fades to half every {h:g} seconds: "
           "<b>excitement = sum of worth &times; nearness &times; own &times; 0.5<sup>age / {h:g} s</sup></b>. Nearness is 1 up to {n:g} m from the player, falls evenly to 0 at {f:g} m. "
           "Own is {o:g} when he does it or it is done to him, else 1. Worth: {w}. Wherever he stands: {e}. "
           "An ability counts only with an enemy within {m:g} m. A <b>dead stretch</b> is {s:g} seconds or more in which nothing worth {u:g} or more reaches him, which is half a hit beside him. The worths are a guess by us, the same for every match, so the line compares matches and moments; it does not measure fun.</p>")


def formula():
    words = lambda t: ", ".join(f"{k} {v:g}" for k, v in sorted(t.items(), key=lambda x: -x[1]))
    return FORMULA.format(h=d.HALF_LIFE, n=d.NEAR, f=d.FAR, o=d.OWN, s=d.DEAD_SECONDS, u=d.FELT, m=d.DECIDE_METRES, w=words(d.WEIGHT), e=words(d.EVERYWHERE))


def doing(m, a, b):
    """What the player did through most of a stretch."""
    names, count, x, z, n = m.head.get("doing", "").split(","), {}, 0, 0, 0
    for t, here in m.pos:
        if a <= t <= b and m.player in here:
            p = here[m.player]
            k = "knocked out" if "x" in p[5] else names[p[3]] if p[3] < len(names) else "?"
            count[k] = count.get(k, 0) + 1
            x, z, n = x + p[0], z + p[1], n + 1
    return (max(count, key=count.get) if count else "?"), (x / n, z / n) if n else (0, 0)


def part_excitement(ms):
    b = []
    if len(ms) == 1:
        m = ms[0]
        p = Plot(m.seconds, 0, sorted(v for _, v in m.line)[int(0.99 * (len(m.line) - 1))] * 1.15, 200)
        for s, e in m.dead:
            p.band(s, e, "dead", f"Dead stretch {clock(s)} to {clock(e)}: {e - s:.0f} seconds")
        for e in m.events:
            if e[1] in ("Hatch", "KaijuKO") or e[1] == "Death" and m.player in (e[2], e[3]):
                label = {"Hatch": "the egg hatches", "KaijuKO": "the kaiju is down"}.get(e[1]) or ("player is knocked out" if e[2] == m.player else "player knocks one out")
                p.mark(e[0], "out" if e[1] == "Death" and e[2] == m.player else "lead", f"{clock(e[0])}: {label}", "hatch" if e[1] == "Hatch" else "")
        p.line(thin(m.line, 0.5), "ex")
        b += [legend(("ex", "excitement beside the player"), ("dead", "dead stretch, 10 s or more"), ("out", "player is knocked out")), p.svg("Excitement beside the player over time", [["excitement", [[t, f"{v:.1f}"] for t, v in thin(m.line)]]])]
        f, more = frames_svg(m, m.seconds)
        b += ["<h3>Frame time, on the same clock</h3>", f] + more
    else:
        end = max(m.seconds for m in ms)
        seconds = [s for s in range(0, int(end) + 1, 2)]
        cols = [[m.line[int(s / d.STEP)][1] for m in ms if int(s / d.STEP) < len(m.line)] for s in seconds]
        mid = [(s, middle(c)) for s, c in zip(seconds, cols)]
        lo = [(s, sorted(c)[len(c) // 10]) for s, c in zip(seconds, cols)]
        p = Plot(end, 0, max(v for _, v in mid) * 1.3, 200)
        p.line(mid, "ex", "the middle of all matches"), p.line(lo, "exlo", "one match in ten is under this")
        b += [legend(("ex", "the middle of all matches"), ("exlo", "one match in ten is under this")), p.svg("Excitement beside the player in all matches", [["middle match", [[t, f"{v:.1f}"] for t, v in mid]], ["one in ten under", [[t, f"{v:.1f}"] for t, v in lo]]])]
        share = [(s, 100 * sum(any(a <= s < e for a, e in m.dead) for m in ms) / len(ms)) for s in seconds]
        p = Plot(end, 0, max(10, max(v for _, v in share) * 1.15), 120)
        p.line(share, "ms")
        b += ["<h3>In how many matches the player sits in a dead stretch at this moment (of 100)</h3>", p.svg("Share of matches in a dead stretch", [["of 100 matches", [[t, f"{v:.0f}"] for t, v in share]]])]
        frames = [m for m in ms if m.frames]
        if frames:
            m = max(frames, key=lambda x: max(v for _, v in x.frames))
            f, more = frames_svg(m, m.seconds)
            b += [f"<h3>Frame time of the match with the slowest frame ({E(m.name)})</h3>", f] + more
        else:
            b.append('<p class="small">No picture was drawn in these matches, so there is no frame time.</p>')
    dead = sorted(((e - s, m, s, e) for m in ms for s, e in m.dead), key=lambda x: -x[0])[:12]
    if dead:
        rows = []
        for sec, m, s, e in dead:
            what, at = doing(m, s, e)
            rows.append([f"{sec:.0f} s", f"{clock(s)} to {clock(e)}", E(seat(m)), E(what), E(nearest(m, *at)), E(m.name) if len(ms) > 1 else ""])
        b += ["<h3>The longest dead stretches</h3>", table(["How long", "When", "Player", "Mostly", "Where", "Record"], rows)]
    else:
        b.append("<p>No dead stretch: something happened near the player at least every ten seconds.</p>")
    return "".join(b) + formula()


def nearest(m, x, z):
    k, px, pz, r, name = min(m.places, key=lambda p: math.hypot(p[1] - x, p[2] - z) - p[3])
    away = math.hypot(px - x, pz - z) - r
    return ("at " if away < 2 else f"{away:.0f} m from ") + name


def part_maps(ms, size, tops=None):
    h, tops = d.heat(ms), tops or {}
    return ('<div class="maps">' + heat_map("Where they walk", h["walk"], "s", size, "", tops.get("walk")) + heat_map("Where they fight", h["fight"], "", size, "hits on a fighter", tops.get("fight"))
            + heat_map("Where they fall", h["out"], "", size, "knock-outs", tops.get("out")) + heat_map("Where they stand still", h["still"], "s", size, "5 s or more", tops.get("still"))
            + heat_map("Where they dig", h["dig"], "", size, "and blow holes", tops.get("dig")) + heat_map("Where they build", h["build"], "", size, "walls, barricades, ladders, ground put back", tops.get("build")) + "</div>")


def part_classes(ms):
    data, per = d.by_minute(ms)
    b = ["<p>For one fighter of the class, minute by minute. Shares are of the time he is on his feet; the rest is how many times in that minute. Darker is more, each row by itself.</p>"]
    for c, rows in data.items():
        n = len(next(iter(rows.values())))
        out = []
        for what in d.DID:
            vals = rows[what]
            top = max((v for v in vals if v is not None), default=0)
            if not top:
                out.append(f"<tr><td>{what}</td><td colspan='{n}' class='never'>never</td></tr>")
                continue
            unit = d.DID_UNIT.get(what, "")
            out.append(f"<tr><td>{what}</td>" + "".join(f'<td class="c{0 if not v else min(4, int(4 * v / top) + (v < top))}">{num(v, unit)}</td>' for v in vals) + "</tr>")
        b.append(f'<div class="wide"><table class="minutes"><tr><th>{cls(c)}</th>' + "".join(f"<th>{i}:00</th>" for i in range(n)) + f'</tr>{"".join(out)}</table></div><p class="small">{per[c]:.1f} of them in a match on average.</p>')
    return "".join(b)


def part_first(ms, ns):
    rows = []
    for k in ("first fight", "first point", "first knock-out", "player's first fight", "player on the hill", "player's first knock-out"):
        v = [n[k] for n in ns]
        have = sorted(x for x in v if x is not None)
        never = len(v) - len(have)
        rows.append([E(d.MEASURES[k][0]), clock(middle(v))] + ([clock(have[0]) if have else "-", clock(have[-1]) if have else "-", f"{never} of {len(v)}"] if len(ms) > 1 else []))
    return table(["", "The middle match", "Soonest", "Latest", "Never"] if len(ms) > 1 else ["", "When"], rows)


def part_fights(ms):
    fs = [f for m in ms for f in m.fight_list]
    if not fs:
        return "<p>No fight at all.</p>"
    kinds = {}
    for f in fs:
        kinds.setdefault(d.ending(f), []).append(f)
    order = ["Azure came out ahead", "Crimson came out ahead", "as many on both sides", "nobody was knocked out"]
    css = {"Azure came out ahead": "az", "Crimson came out ahead": "cr"}
    most, b, y = max(len(v) for v in kinds.values()), [], 4
    for k in order:
        n = len(kinds.get(k, []))
        w = 600 * n / most
        b.append(f'<text class="lab" x="200" y="{y + 15}" text-anchor="end">{k}</text><rect class="bar {css.get(k, "no")}" x="208" y="{y}" width="{max(1, w):.0f}" height="20" rx="3"/><text class="lab" x="{214 + w:.0f}" y="{y + 15}">{100 * n / len(fs):.0f}%, {n / len(ms):.1f} a match</text>')
        y += 28
    size, secs = [len(f["who"]) for f in fs], [f["to"] - f["from"] for f in fs]
    long_ = sorted(fs, key=lambda f: f["from"] - f["to"])[0]
    return (f'<p>{len(fs) / len(ms):.0f} fights a match. The middle one lasts {middle(secs):.0f} seconds with {middle(size):.0f} fighters and {middle([f["hits"] for f in fs]):.0f} hits; '
            f'{100 * sum(s == 2 for s in size) / len(fs):.0f}% are one against one. The longest went on for {long_["to"] - long_["from"]:.0f} seconds.</p>'
            f'<svg class="plot" viewBox="0 0 {W} {y}" role="img" aria-label="How fights ended">{"".join(b)}</svg>'
            f'<p class="small">A fight is hits between the two teams with less than {d.FIGHT_GAP:g} seconds and {d.FIGHT_METRES:g} m between them, two hits or a knock-out at least. Blows of the kaiju do not count.</p>')


def part_unused(ms):
    u, v, (ground, share) = d.used(ms), d.visited(ms), d.untouched(ms)
    n = len(ms)
    never = [w for w, could, did, _ in u if could and not did]
    nobody = [w for w, could, _, _ in u if not could]
    away = [name for name, seen, _ in v if not seen]
    there = {c for m in ms for _, _, _, c, inn in m.who if inn}
    missing = [cls(c) for c in d.CLASSES if c not in there]
    b = ["<ul>", f"<li><b>Never done by anybody who could:</b> {E('; '.join(never)) or 'nothing, everything was used at least once'}.</li>"]
    if missing:
        b.append(f"<li><b>Not in {'the match' if n == 1 else 'any match'}:</b> {', '.join(missing)}, so nothing of theirs could happen ({E('; '.join(nobody))}).</li>")
    b.append(f"<li><b>Places nobody went to:</b> {E(', '.join(away)) or 'none of the named ones'}. Ground nobody ever stood on: {100 * share:.0f}% of all there is.</li></ul>")
    rare = sorted(((w, could, did, t) for w, could, did, t in u if could), key=lambda r: r[2] / r[1])
    b.append("<details><summary>Everything, with how often</summary>" + table(["What", "Times a match", "In how many matches", "Matches with somebody who can"], [[E(w), f"{t / c:.1f}", str(k), str(c)] for w, c, k, t in rare])
             + table(["Place", "Somebody is there, seconds a match", "In how many matches"], [[E(name), f"{s:.0f}", f"{k} of {n}"] for name, k, s in sorted(v, key=lambda r: r[2])]) + "</details>")
    return "".join(b)


def part_checks(ms):
    ran = any(not m.head.get("source", "").startswith("headless") for m in ms)
    rows = []
    for k, words in {**RULE_CHECKS, **SCREEN_CHECKS}.items():
        fl = [(m, f) for m in ms for f in m.flags if f[1] == k]
        if k in SCREEN_CHECKS and not ran:
            rows.append([words, "not run", "needs the drawn game"])
            continue
        sec = [d.union_seconds(d.spans(m, k)) for m in ms]
        rows.append([words, f"<b>{len(fl)}</b>" if fl else "0", f"in {len({id(m) for m, _ in fl})} of {len(ms)} matches, {mean(sec):.1f} s a match" if fl else ""])
    b = [table(["Check", "Flags", ""], rows)]
    length = {(id(m), o[1], o[2], o[3], round(o[0], 2)): o[4] for m in ms for o in m.overs}

    def lasted(m, f):
        return next((v for k, v in sorted(length.items(), key=lambda kv: kv[0][4]) if k[:4] == (id(m), f[1], f[2], f[3]) and k[4] >= f[0] - 0.01), None)
    every = [(lasted(m, f), m, f) for m in ms for f in m.flags]
    every.sort(key=lambda r: (r[2][1] in ("stand-off",), -(r[0] or 0)))
    if every:
        shown = every[:60]
        rows = []
        for sec, m, f in shown:
            who = m.classes_at(f[0])
            name = " and ".join(f"{i} ({who[i][0]} {cls(who[i][1])})" for i in (f[2], f[3]) if i in who)
            rows.append([clock(f[0]), E(f[1]), E(name), f"{sec:.0f} s" if sec else "", E(f[7]), f"<code>at:{f[4]:g},{f[5]:g},{f[6]:g}</code>", E(m.name)])
        b.append(f"<details {'open' if len(every) <= 12 else ''}><summary>{'All' if len(every) == len(shown) else f'The first {len(shown)} of'} {len(every)} flags, with the place for the free camera</summary>"
                 + table(["When", "Check", "Fighter", "Lasted", "What", "Place", "Record"], rows) + "</details>")
    return "".join(b)


def glance(ms, ns):
    n = len(ms)
    az = sum(m.end is not None and m.end[1] == "Azure" for m in ms)
    cr = sum(m.end is not None and m.end[1] == "Crimson" for m in ms)
    hand = sum(m.head.get("by-hand") == "1" for m in ms)
    tiles = [("Azure wins" if n > 1 else "Winner", f"{az} of {n}" if n > 1 else ("Azure" if az else "Crimson" if cr else "nobody")), ("Gap at the whistle", num(middle([x["final gap"] for x in ns]), "s")),
             ("The lead is settled at", clock(middle([x["last lead change"] for x in ns]))), ("Hill: both teams on it", num(mean([x["hill contested"] for x in ns]), "%")),
             ("Player: nobody near, empty hands", num(mean([x["nothing near"] for x in ns]), "%")), ("Time spent standing still", num(mean([x["standing"] for x in ns]), "%")),
             ("Enemies beside each other, no swing", num(mean([x["stand-off seconds"] for x in ns]), "s")), ("First fight", clock(middle([x["first fight"] for x in ns])))]
    who = "The player's fighter was played by a bot: this is not how a person plays." if not hand else f"Played by hand: {hand} of {n}."
    left = sum(m.end is None or m.end[4] != "whistle" for m in ms)
    say = []
    no_change = sum(x["lead changes"] == 0 for x in ns)
    say.append(f"In {no_change} of {n} matches the lead never changes after somebody has it." if n > 1 else "The lead " + {0: "never changes", 1: "changes once"}.get(ns[0]["lead changes"], f"changes {ns[0]['lead changes']} times") + ".")
    dead = mean([x["dead seconds"] for x in ns])
    say.append(f"Dead stretches near the player take {dead:.1f} seconds a match ({sum(x['dead seconds'] > 0 for x in ns)} of {n} have one); for the other fighters it is {num(mean([x['dead seconds, other fighters'] for x in ns]), 's')}.")
    return (f'<p>{who}{f" {left} of {n} did not reach the whistle." if left else ""}</p><div class="tiles">' + "".join(f"<div><span>{E(a)}</span><b>{E(b)}</b></div>" for a, b in tiles) + "</div>" + ('<p class="small">The gap and the two clock times are those of the middle match; the other numbers are averages.</p>' if n > 1 else "") + "<ul>" + "".join(f"<li>{s}</li>" for s in say) + "</ul>")


def part_numbers(ns):
    rows = []
    for k, (words, unit, _) in d.MEASURES.items():
        v = sorted(x[k] for x in ns if x[k] is not None)
        if v:
            rows.append([E(words), num(statistics.median(v), unit), num(statistics.fmean(v), unit), num(v[0], unit), num(v[-1], unit)])
    return "<details><summary>Every number of these matches</summary>" + table(["", "The middle match", "Average", "Lowest", "Highest"], rows) + "</details>"


CSS = """
:root{--bg:#f9f9f9;--card:#fff;--ink:#191919;--soft:#666;--grid:#e7e7e7;--axis:#c2c2c2;--az:#2a78d6;--cr:#d03b3b;--ex:#6a4ce2;--dead:#fbb31555;--gr:#dcdcd6;--br:#c4c0b4;--wa:#a9a79f;--we:#dfe9ef;--h1:#84b9f3;--h2:#519ced;--h3:#257de0;--h4:#1b64be;--h5:#0e3d7e;--c1:#eaf3fe;--c2:#cce3fd;--c3:#9dc8f7;--c4:#84b9f3}
@media(prefers-color-scheme:dark){:root{--bg:#0b0b0b;--card:#191919;--ink:#efefef;--soft:#9c9c9c;--grid:#303030;--axis:#474747;--az:#3987e5;--cr:#e66767;--ex:#9887ef;--dead:#fbb31540;--gr:#34342f;--br:#4a463a;--wa:#5d5b54;--we:#1f2a31;--h1:#1757ac;--h2:#2370cd;--h3:#338ced;--h4:#6aabf1;--h5:#cce3fd;--c1:#1c2a3a;--c2:#1a3a60;--c3:#174a8a;--c4:#1757ac}}
body{margin:0;background:var(--bg);color:var(--ink);font:16px/1.5 system-ui,sans-serif}main{max-width:1040px;margin:0 auto;padding:28px 20px 60px}
h1{font-size:28px;line-height:1.2;margin:0 0 4px}h2{font-size:20px;margin:0 0 8px}h3{font-size:15px;margin:18px 0 6px}section{background:var(--card);border-radius:10px;padding:18px 20px;margin:16px 0}p{margin:6px 0;max-width:75ch}
.small,.legend{font-size:13px;color:var(--soft)}.small{max-width:110ch}svg{display:block;width:100%;height:auto}.grid{stroke:var(--grid)}.axis{stroke:var(--axis)}.tick,.name{font-size:12px;fill:var(--soft)}.name{paint-order:stroke;stroke:var(--card);stroke-width:3px}.lab{font-size:14px;fill:var(--ink)}
.ln{fill:none;stroke-width:2;stroke-linejoin:round}.ln.one{stroke-width:1.2;opacity:.45}.ln.one:hover{stroke-width:3;opacity:1}.ln.az{stroke:var(--az)}.ln.cr{stroke:var(--cr)}.ln.mid{stroke:var(--ink);stroke-width:2.5}.ln.ex{stroke:var(--ex)}.ln.exlo{stroke:var(--ex);stroke-dasharray:4 4}.ln.ms{stroke:var(--soft)}
.ln.setb{stroke-dasharray:6 4}.lim{stroke:var(--cr);stroke-dasharray:3 4}.mk{stroke:var(--soft);stroke-dasharray:2 3}.mk.out{stroke:var(--cr);stroke-dasharray:none}rect.dead{fill:var(--dead)}.bar.az{fill:var(--az)}.bar.cr{fill:var(--cr)}.bar.no{fill:var(--axis)}
.legend span{margin-right:16px}.legend i{display:inline-block;width:14px;height:3px;margin-right:6px;vertical-align:middle;background:var(--soft)}.legend i.az{background:var(--az)}.legend i.cr,.legend i.out{background:var(--cr)}.legend i.mid{background:var(--ink)}.legend i.ex{background:var(--ex)}.legend i.exlo,.legend i.setb{background:repeating-linear-gradient(90deg,var(--ex) 0 4px,transparent 4px 7px)}.legend i.dead{height:12px;background:var(--dead)}
.gr{fill:var(--gr)}.br{fill:var(--br)}.wa{fill:var(--wa)}.we{fill:var(--we)}.pl{fill:none;stroke:var(--soft);stroke-width:.4}.isn{font-size:3.4px;fill:var(--ink);paint-order:stroke;stroke:var(--card);stroke-width:.8px}
.h1{fill:var(--h1)}.h2{fill:var(--h2)}.h3{fill:var(--h3)}.h4{fill:var(--h4)}.h5{fill:var(--h5)}.maps{display:grid;grid-template-columns:repeat(auto-fit,minmax(300px,1fr));gap:18px}figure{margin:0}figcaption{font-size:14px;margin-bottom:4px}
.tiles{display:grid;grid-template-columns:repeat(auto-fit,minmax(200px,1fr));gap:12px;margin:14px 0}.tiles div{border-top:2px solid var(--axis);padding-top:6px}.tiles span{display:block;font-size:13px;color:var(--soft)}.tiles b{font-size:24px}
.wide{overflow-x:auto}table{border-collapse:collapse;font-size:14px;margin:8px 0}th,td{text-align:left;padding:4px 10px 4px 0;border-bottom:1px solid var(--grid);vertical-align:top}th{font-weight:600;color:var(--soft)}.minutes td:not(:first-child),.minutes th:not(:first-child){text-align:right;padding:4px 8px;font-variant-numeric:tabular-nums}.minutes th:first-child{color:var(--ink);min-width:130px}.never{color:var(--soft)}
.c1{background:var(--c1)}.c2{background:var(--c2)}.c3{background:var(--c3)}.c4{background:var(--c4)}code{font-size:13px}summary{cursor:pointer;margin:8px 0}ul{margin:8px 0;padding-left:20px}li{max-width:90ch}#tip{position:fixed;pointer-events:none;background:var(--ink);color:var(--card);font-size:13px;padding:4px 8px;border-radius:5px;display:none;z-index:2}
.pair{display:grid;grid-template-columns:1fr 1fr;gap:18px}.pair .maps{grid-template-columns:1fr}@media(max-width:700px){.pair{grid-template-columns:1fr}}
"""
JS = """
const tip=document.getElementById('tip');document.querySelectorAll('svg[data-v]').forEach(s=>{const v=JSON.parse(s.dataset.v),L=+s.dataset.l,R=+s.dataset.r,S=+s.dataset.s;
const c=document.createElementNS('http://www.w3.org/2000/svg','line');c.setAttribute('class','axis');c.setAttribute('y1',0);c.setAttribute('y2',s.viewBox.baseVal.height-24);c.style.display='none';s.append(c);
s.addEventListener('pointermove',e=>{const b=s.getBoundingClientRect(),x=(e.clientX-b.left)/b.width*960,t=(x-L)/(960-L-R)*S;if(t<0||t>S){tip.style.display=c.style.display='none';return}
c.setAttribute('x1',x);c.setAttribute('x2',x);c.style.display='';const m=Math.floor(t/60)+':'+String(Math.floor(t%60)).padStart(2,'0');
tip.textContent=m+'  '+v.map(([n,p])=>{let k=p[0];for(const q of p){if(q[0]>t)break;k=q}return k?n+' '+k[1]:''}).join(',  ');tip.style.display='block';tip.style.left=Math.min(innerWidth-tip.offsetWidth-8,e.clientX+14)+'px';tip.style.top=(e.clientY+16)+'px'});
s.addEventListener('pointerleave',()=>{tip.style.display=c.style.display='none'})});
"""


def page(title, sub, parts):
    return (f'<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>{E(title)}</title><style>{CSS}</style></head><body><main><h1>{E(title)}</h1><p class="small">{E(sub)}</p>'
            + "".join(f"<section>{f'<h2>{E(h)}</h2>' if h else ''}{b}</section>" for h, b in parts) + f'</main><div id="tip"></div><script>{JS}</script></body></html>')


def about(ms):
    kinds, builds = sorted({m.head.get("source", "?") for m in ms}), sorted({m.head.get("build", "") or "unknown" for m in ms})
    return f"{len(ms)} {' and '.join(kinds)} {'match' if len(ms) == 1 else 'matches'}, build {', '.join(builds)}, {sum(m.seconds for m in ms) / 3600:.1f} hours of play"


def one_set(ms, ns):
    isle, w, h = island(ms[0])
    title = f"One match: {seat(ms[0])}" if len(ms) == 1 else f"{len(ms)} matches at a glance"
    return page(title, about(ms) + (f", {ms[0].name}" if len(ms) == 1 else ""), [
        ("", isle + glance(ms, ns) + part_numbers(ns)), ("The score, and when the lead changes", part_score(ms)), ("Is it still open near the end?", part_late(ms)), ("How much happens near the player", part_excitement(ms)),
        ("The first times", part_first(ms, ns)), ("Where it happens", part_maps(ms, (w, h)) + '<p class="small">Squares of 2 m on the island as it is at the start. Every fighter counts.</p>'),
        ("The fights and how they ended", part_fights(ms)), ("What nobody used, where nobody went", part_unused(ms)), ("What each class does", part_classes(ms)), ("The check list", part_checks(ms))])


def two_sets(a, na, b, nb, names):
    key = lambda m: (m.head.get("seed"), m.head.get("player"), tuple(sorted(m.classes_at(0).items())))
    ib = {key(m): i for i, m in enumerate(b)}
    paired = len(ib) == len(b) == len(a) and all(key(m) in ib for m in a)
    if paired:
        at = [ib[key(m)] for m in a]
        b, nb = [b[i] for i in at], [nb[i] for i in at]
    rows, sure = [], []
    for k, va, vb, p, big in d.compare(na, nb, paired):
        words, unit, good = d.MEASURES[k]
        better = good and (vb - va) * good > 0
        verdict = f"<b>larger than chance{', better' if good and better else ', worse' if good else ''}</b>" if big else "may be chance"
        rows.append([E(words), num(va, unit), num(vb, unit), verdict, f"{p:.3f}" if p >= 0.001 else "under 0.001"])
        if big:
            sure.append(f"{E(words)}: {num(va, unit)} before, {num(vb, unit)} after" if names == ["before", "after"] else f"{E(words)}: {num(va, unit)} against {num(vb, unit)}")
    wins = [sum(m.end and m.end[1] == "Azure" for m in s) for s in (a, b)]
    how = ("Both sets played the same matches (same seeds and classes), so they are compared pair by pair. " if paired else "The sets played different matches. ") + \
        "Chance: how often the same averages come out at least this far apart when the values change sides by lot. With this many measures one of them often looks different by luck, so each must clear a higher bar (Holm's rule, 5 in 100 for all together)."
    isle, w, h = island(a[0])
    end = max(m.seconds for m in a + b)
    lines = []
    for s in (a, b):
        r = [{int(x[0]): abs(x[2] - x[3]) for x in m.now} for m in s]
        lines.append(([(t, middle([m.line[int(t / d.STEP)][1] for m in s if int(t / d.STEP) < len(m.line)])) for t in range(0, int(end), 4)], [(t, v) for t in range(0, int(end), 4) if (v := middle([x.get(t) for x in r])) is not None]))
    charts = []
    for which, what in ((1, "The gap between the teams, hill seconds, the middle of all matches"), (0, "Excitement beside the player, the middle of all matches")):
        p = Plot(end, 0, max(v for s in lines for _, v in s[which]) * 1.15, 190)
        p.line(lines[0][which], "ex"), p.line(lines[1][which], "ex setb")
        charts.append(f"<h3>{what}</h3>" + legend(("ex", names[0]), ("setb", names[1])) + p.svg(what, [[names[i], [[t, f"{v:.1f}"] for t, v in lines[i][which]]] for i in (0, 1)]))
    ha, hb = d.heat(a), d.heat(b)
    tops = {k: max([*ha[k].values(), *hb[k].values()], default=0) for k in ha}
    side = lambda s, n: f"<div><h3>{E(n)}: {E(about(s))}</h3>{part_maps(s, (w, h), tops)}</div>"
    return page(f"Two sets of matches: {names[0]} and {names[1]}", f"{names[0]}: {about(a)}. {names[1]}: {about(b)}.", [
        ("What is different", isle + (("<ul>" + "".join(f"<li>{s}</li>" for s in sure) + "</ul>") if sure else "<p>Nothing differs by more than chance would do.</p>") + f"<p>Azure wins {wins[0]} of {len(a)} and {wins[1]} of {len(b)}.</p>"
         + table(["Average of a match", E(names[0]), E(names[1]), "The difference", "Chance"], rows) + f'<p class="small">{how}</p>'),
        ("Over time", "".join(charts)), ("How fights end", f"<h3>{E(names[0])}</h3>{part_fights(a)}<h3>{E(names[1])}</h3>{part_fights(b)}"),
        ("Where it happens, on the same scale", f'<div class="pair">{side(a, names[0])}{side(b, names[1])}</div>')])


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("records", nargs="+")
    p.add_argument("--against", nargs="+")
    p.add_argument("--names", default="before,after")
    p.add_argument("--out", required=True)
    p.add_argument("--json")
    a = p.parse_args(argv)
    sets = []
    for paths in [a.records] + ([a.against] if a.against else []):
        ms, left = d.load(paths)
        for n in left:
            print(f"left out, under ten seconds of a match: {n}", file=sys.stderr)
        if not ms:
            print(f"no match record in {' '.join(paths)}", file=sys.stderr)
            return 66
        sets.append((ms, [d.numbers(m) for m in ms]))
    names = [x.strip() for x in a.names.split(",")][:2]
    text = two_sets(*sets[0], *sets[1], names if len(names) == 2 else ["before", "after"]) if len(sets) == 2 else one_set(*sets[0])
    with open(a.out, "w", encoding="utf-8") as f:
        f.write(text)
    if a.json:
        with open(a.json, "w", encoding="utf-8") as f:
            json.dump([{m.name: n for m, n in zip(*s)} for s in sets], f, indent=1)
    print(f"{a.out}: {' and '.join(str(len(s[0])) for s in sets)} matches, {os.path.getsize(a.out) // 1024} KB")
    return 0


if __name__ == "__main__":
    sys.exit(main())
