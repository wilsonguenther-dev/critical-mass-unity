"""Reads match records (tools/data/README.md) and works out the numbers of a match. Python standard library only.
Every formula the report page prints is a function here, and test_match_data.py tests it on a small match made by hand."""
import bisect, csv, glob, gzip, json, math, os, random, statistics

VERSION = 1
TEAMS = ("Azure", "Crimson")
CLASSES = ("Warrior", "Farmer", "Miner", "Builder", "Demolitions", "Healer")
CLASS_NAMES = {"Demolitions": "Demolitionist"}

# ---------------------------------------------------------------- excitement
# What one thing is worth when it happens right beside the player. A hit is 1; everything else is a guess in hits.
WEIGHT = {"Hit": 1, "Death": 4, "KaijuSlam": 3, "KaijuTelegraph": 2, "KaijuDamaged": 0.3, "Explosion": 3, "TntThrown": 1, "MinePlaced": 0.5,
          "WallBreak": 1, "WallBuilt": 1, "WallBroken": 2, "BarricadePlaced": 1, "BarricadeBroken": 2, "PiecePlaced": 1, "Topple": 4,
          "Terraform": 1, "DeliverBiomass": 1.5, "DeliverCorruption": 1.5, "DeliverIntercepted": 2, "Throw": 1, "PickUp": 0.5,
          "HillOwnerChange": 1, "Dodge": 0.5, "Ability": 0.5, "HealLanded": 0.2, "Respawn": 0.5}
# What everybody feels wherever he stands.
EVERYWHERE = {"Hatch": 6, "KaijuKO": 4, "KaijuRecover": 2, "BerserkLocked": 4, "LeadChange": 4}
NEAR, FAR = 6.0, 18.0        # metres: full worth up to NEAR, nothing from FAR on, evenly less between
HALF_LIFE = 3.0              # seconds until it counts half
OWN = 2.0                    # he did it, or it was done to him
FELT, DEAD_SECONDS = 0.5, 10.0 # a thing is felt when its worth, nearness and own counted, is this much
STEP = 0.25
DECIDE_METRES = 12.0         # an enemy this close is something to decide about
REFUSED = {"Ability", "Terraform", "Topple", "WallBuilt", "BarricadePlaced", "PiecePlaced"}   # a negative amount: it did not happen

STILL_SECONDS, STILL_METRES = 5.0, 0.75
FIGHT_GAP, FIGHT_METRES = 4.0, 10.0
LEAD_BY = 1.0                # a lead is a lead from one second on
LEFT = (240, 120, 90, 60)    # seconds before the whistle at which the page looks at the score


def near(metres):
    return 1.0 if metres <= NEAR else 0.0 if metres >= FAR else (FAR - metres) / (FAR - NEAR)


class Match:
    def __init__(self, path=""):
        self.path, self.head, self.rows, self.places = path, {}, [], []
        self.who, self.events, self.pos, self.now, self.frames, self.slow, self.flags, self.overs, self.end = [], [], [], [], [], [], [], [], None

    @property
    def name(self):
        return os.path.basename(self.path).split(".tsv")[0]

    @property
    def player(self):
        return int(self.head.get("player", 0))

    @property
    def seconds(self):
        return self.end[0] if self.end else (self.pos[-1][0] if self.pos else 0.0)

    def classes_at(self, t):
        """{fighter: (team, class)} of everybody in the match at t."""
        out = {}
        for when, i, team, cls, inn in self.who:
            if when > t + 1e-9:
                break
            if inn:
                out[i] = (team, cls)
            else:
                out.pop(i, None)
        return out

    def teams(self):
        return {i: team for _, i, team, _, _ in self.who}


def read(path):
    m = Match(path)
    with (gzip.open if path.endswith(".gz") else open)(path, "rt", encoding="utf-8") as f:
        first = f.readline().rstrip("\n").split("\t")
        if first[0] != "cm-match" or len(first) < 2 or first[1] != str(VERSION):
            raise ValueError(f"{path}: not a match record of format {VERSION}")
        for raw in f:
            if not raw.endswith("\n"):
                break                       # the program was stopped in the middle of a line
            l = raw[:-1].split("\t")
            k = l[0]
            if k == "pos":
                here = {}
                for field in l[2:]:
                    i, x, z, hp, doing, load, marks = field.split(",")
                    here[int(i)] = (float(x), float(z), int(hp), int(doing), load, marks)
                m.pos.append((float(l[1]), here))
            elif k == "ev":
                m.events.append((float(l[1]), l[2], int(l[3]), int(l[4]), float(l[5]), float(l[6]), float(l[7]), l[8]))
            elif k == "now":
                m.now.append((float(l[1]), float(l[2]), float(l[3]), float(l[4]), l[5], float(l[6]), float(l[7]), float(l[8]), l[9], float(l[10]), float(l[11]), float(l[12])))
            elif k == "frame":
                m.frames += [(float(l[1]), float(v)) for v in l[2].split(",")]
            elif k == "slow":
                m.slow.append((float(l[1]), float(l[2]), [(l[i], float(l[i + 1])) for i in range(3, len(l) - 1, 2)]))
            elif k == "flag":
                m.flags.append((float(l[1]), l[2], int(l[3]), int(l[4]), float(l[5]), float(l[6]), float(l[7]), l[8]))
            elif k == "over":
                m.overs.append((float(l[1]), l[2], int(l[3]), int(l[4]), float(l[5])))
            elif k == "who":
                m.who.append((float(l[1]), int(l[2]), l[3], l[4], l[5] == "in"))
            elif k == "map":
                m.rows.append(l[2])
            elif k == "place":
                m.places.append((l[1], float(l[2]), float(l[3]), float(l[4]), l[5]))
            elif k == "head":
                m.head[l[1]] = l[2]
            elif k == "end":
                m.end = (float(l[1]), l[2], float(l[3]), float(l[4]), l[5])
            # a kind this version does not know is passed over: a later recorder may add one
    return m


def find(paths):
    """Records named by files and folders, in order."""
    out = []
    for p in paths:
        out += sorted(glob.glob(os.path.join(p, "**", "match-*.tsv"), recursive=True) + glob.glob(os.path.join(p, "**", "match-*.tsv.gz"), recursive=True)) if os.path.isdir(p) else [p]
    return out


def load(paths):
    """Every record that holds at least ten seconds of a match, with the frame times that lie beside it."""
    out, left_out, nth = [], [], {}
    for p in find(paths):
        m = read(p)
        d = os.path.dirname(os.path.abspath(p))
        nth[d] = nth.get(d, 0) + 1
        if not m.pos or m.seconds < 10:
            left_out.append(m.name)
            continue
        if not m.frames:
            m.frames = frames_beside(d, nth[d])
        out.append(m)
    return out, left_out


def frames_beside(folder, number):
    """Frame times of a film (match-frames.csv) or of a match played from the command line (truth.jsonl): both leave out the time the
    recording itself took."""
    film, truth = os.path.join(folder, "match-frames.csv"), os.path.join(folder, "truth.jsonl")
    if os.path.isfile(film):
        with open(film, encoding="utf-8") as f:
            return [(float(r["match_s"]), float(r["real_ms"])) for r in csv.DictReader(f) if int(r["match"]) == number]
    out, world = [], 0
    if os.path.isfile(truth):
        with open(truth, encoding="utf-8") as f:
            for raw in f:
                try:
                    o = json.loads(raw)
                except ValueError:
                    continue
                if o.get("k") == "world" and not o.get("backdrop"):
                    world += 1
                elif o.get("k") == "sample" and world == number and "clock" in o:
                    out += [(o["clock"], ms) for ms in o.get("ms", []) if ms is not None]
    return out


# ---------------------------------------------------------------- the formulas

def leads(now):
    """[(time, team)] each time another team takes the lead by LEAD_BY seconds or more; the first is the first lead, not a change."""
    out = []
    for row in now:
        gap = row[2] - row[3]
        team = "Azure" if gap >= LEAD_BY else "Crimson" if gap <= -LEAD_BY else None
        if team and (not out or out[-1][1] != team):
            out.append((row[0], team))
    return out


def late(m):
    """{seconds left: (who leads, gap, can it be caught, lead changes after that, does he win)} at LEFT. A hill second is one point, so a side
    can catch up while its gap is not larger than the seconds left. Empty without the length of the match or without a whistle."""
    whole = float(m.head.get("match-seconds", 0))
    if not whole or not m.end or m.end[4] != "whistle":
        return {}
    out, turns = {}, leads(m.now)
    for left in LEFT:
        row = next((r for r in m.now if r[1] >= whole - left - 1e-6), None)
        if row is None or whole - left < 1:
            continue
        gap = row[2] - row[3]
        who = "Azure" if gap >= LEAD_BY else "Crimson" if gap <= -LEAD_BY else None
        out[left] = (who, abs(gap), abs(gap) <= left, sum(t > row[0] for t, _ in turns[1:]), None if who is None else m.end[1] == who)
    return out


def felt(m, seat):
    """[(time, worth x nearness x own)] of everything that reaches this fighter. His own ability counts only with an enemy within
    DECIDE_METRES: a shield raised at nobody is not an event."""
    team = m.teams()
    happened = [(t, k, a, b, x, z) for t, k, a, b, x, z, v, _ in m.events if (k in WEIGHT or k in EVERYWHERE) and not (k in REFUSED and v < 0)]
    happened += [(t, "LeadChange", -1, -1, 0, 0) for t, _ in leads(m.now)[1:]]
    happened.sort(key=lambda e: e[0])
    times, out = [t for t, _ in m.pos], []
    for t, kind, a, b, x, z in happened:
        if kind in EVERYWHERE:
            out.append((t, float(EVERYWHERE[kind])))
            continue
        here = m.pos[max(0, bisect.bisect_right(times, t + 1e-6) - 1)][1]
        p = here.get(seat)
        if not p:
            continue
        if kind == "Ability" and not any(team[i] != team[seat] and "x" not in q[5] and math.hypot(p[0] - q[0], p[1] - q[1]) <= DECIDE_METRES for i, q in here.items()):
            continue
        # The first number of a change on the hill is the side, not a fighter.
        v = WEIGHT[kind] * OWN if seat in (a, b) and kind != "HillOwnerChange" else WEIGHT[kind] * near(math.hypot(p[0] - x, p[1] - z))
        if v > 0:
            out.append((t, v))
    return out


def excitement(m, seat, things=None):
    """[(time, value)] every STEP seconds: the sum of everything felt, each fading to half every HALF_LIFE seconds."""
    things = felt(m, seat) if things is None else things
    out, value, k, fade = [], 0.0, 0, 0.5 ** (STEP / HALF_LIFE)
    for n in range(int(m.seconds / STEP) + 1):
        t = n * STEP
        value *= fade
        while k < len(things) and things[k][0] <= t + 1e-6:
            value += things[k][1]
            k += 1
        out.append((t, value))
    return out


def dead_stretches(things, seconds):
    """[(from, to)]: DEAD_SECONDS or more in which nothing of worth FELT or more reaches him. The walk to the first fight counts."""
    at = [0.0] + [t for t, v in things if v >= FELT] + [seconds]
    return [(a, b) for a, b in zip(at, at[1:]) if b - a >= DEAD_SECONDS]


def stills(m):
    """{fighter: [(from, to, x, z)]}: alive and inside a circle of STILL_METRES for STILL_SECONDS or more."""
    open_, out = {}, {}

    def close(i, t):
        s = open_.pop(i, None)
        if s and t - s[0] >= STILL_SECONDS:
            out.setdefault(i, []).append((s[0], t, s[1], s[2]))
    for t, here in m.pos:
        for i in list(open_):
            if i not in here:
                close(i, t)
        for i, p in here.items():
            s = open_.get(i)
            if "x" in p[5]:
                close(i, t)
            elif s is None or math.hypot(p[0] - s[1], p[1] - s[2]) > STILL_METRES:
                close(i, t)
                open_[i] = (t, p[0], p[1])
    for i in list(open_):
        close(i, m.seconds)
    return out


def fights(m):
    """Hits between the two teams, joined when less than FIGHT_GAP seconds and FIGHT_METRES lie between them.
    [{from, to, x, z, who, hits, out: {team: fallen}}]; a fight is at least two hits, or one that knocks somebody out."""
    team, live, done = m.teams(), [], []
    for t, kind, a, b, x, z, _, _ in m.events:
        if kind not in ("Hit", "Death") or a not in team or b not in team or team[a] == team[b]:
            continue
        done += [f for f in live if t - f["to"] > FIGHT_GAP]
        live = [f for f in live if t - f["to"] <= FIGHT_GAP]
        mine = [f for f in live if math.hypot(f["x"] - x, f["z"] - z) <= FIGHT_METRES]
        if mine:
            f = mine[0]
            for g in mine[1:]:                       # this blow joins two fights into one
                f["from"], f["hits"] = min(f["from"], g["from"]), f["hits"] + g["hits"]
                f["who"] |= g["who"]
                for s in TEAMS:
                    f["out"][s] += g["out"][s]
                live.remove(g)
        else:
            f = {"from": t, "to": t, "x": x, "z": z, "who": set(), "hits": 0, "out": dict.fromkeys(TEAMS, 0)}
            live.append(f)
        f["to"], f["x"], f["z"] = t, (f["x"] * 3 + x) / 4, (f["z"] * 3 + z) / 4
        f["who"] |= {a, b}
        if kind == "Hit":
            f["hits"] += 1
        else:
            f["out"][team[a]] += 1
    return sorted((f for f in done + live if f["hits"] >= 2 or sum(f["out"].values())), key=lambda f: f["from"])


def ending(f):
    a, c = f["out"]["Azure"], f["out"]["Crimson"]
    return "nobody was knocked out" if a + c == 0 else "as many on both sides" if a == c else "Azure came out ahead" if c > a else "Crimson came out ahead"


def nothing_near(m, seat):
    """Share of his living time with no enemy and no kaiju within DECIDE_METRES and nothing in his hands."""
    team, alive, empty, kaiju, k = m.teams(), 0, 0, None, 0
    for t, here in m.pos:
        while k < len(m.now) and m.now[k][0] <= t + 1e-6:
            kaiju = m.now[k][9:11] if m.now[k][8] not in ("None", "Young", "Egg") else None
            k += 1
        p = here.get(seat)
        if not p or "x" in p[5]:
            continue
        alive += 1
        close = any(team[i] != team[seat] and "x" not in q[5] and math.hypot(p[0] - q[0], p[1] - q[1]) <= DECIDE_METRES for i, q in here.items())
        if not close and not p[4] and not (kaiju and math.hypot(p[0] - kaiju[0], p[1] - kaiju[1]) <= DECIDE_METRES):
            empty += 1
    return empty / alive if alive else 0.0


def spans(m, check):
    """[(from, to, who, other)] of a check, from its flags and their ends."""
    out, ends = [], [o for o in m.overs if o[1] == check]
    for t, c, who, other, *_ in m.flags:
        if c != check:
            continue
        e = next((o for o in ends if o[0] >= t - 1e-6 and o[2] == who and o[3] == other), None)
        out.append((e[0] - e[4], e[0], who, other) if e else (t, t, who, other))
    return out


def union_seconds(pieces):
    total, to = 0.0, -1.0
    for a, b in sorted((p[0], p[1]) for p in pieces):
        if b > to:
            total += b - max(a, to)
            to = b
    return total


def first(m, test):
    return next((e[0] for e in m.events if test(e)), None)


def numbers(m):
    """The measures of one match: {name: number or None}. MEASURES says what each is called and whether more is better."""
    team, seat, lead, fs, still = m.teams(), m.player, leads(m.now), fights(m), stills(m)
    things = felt(m, seat)
    line, dead = excitement(m, seat, things), dead_stretches(things, m.seconds)
    others = [dead_stretches(felt(m, i), m.seconds) for i in sorted(m.classes_at(0)) if i != seat]
    lived = {i: 0 for i in team}
    for _, here in m.pos:
        for i, p in here.items():
            lived[i] += "x" not in p[5]
    lived_all = sum(lived.values()) * STEP or 1
    hill = [r[4] for r in m.now]
    a, c = (m.end[2], m.end[3]) if m.end else (m.now[-1][2], m.now[-1][3])
    ms = sorted(v for _, v in m.frames)
    minutes = m.seconds / 60
    hx, hz, hr = next(((x, z, r) for k, x, z, r, _ in m.places if k == "hill"), (0, 0, 0))
    m.line, m.dead, m.fight_list, m.still, m.lead_list, m.late = line, dead, fs, still, lead, late(m)
    last = m.late.get(60)
    return {
        "lead changes": max(0, len(lead) - 1),
        "final gap": abs(a - c),
        "score of the losing team": min(a, c),
        "last lead change": lead[-1][0] if lead else None,
        "gap, a minute left": last[1] if last else None,
        "open, a minute left": float(last[2]) if last else None,
        "late lead changes": last[3] if last else None,
        "hill contested": hill.count("Contested") / len(hill),
        "excitement": statistics.fmean(v for _, v in line),
        "dead seconds": sum(e - s for s, e in dead),
        "longest dead stretch": max((e - s for s, e in dead), default=0),
        "dead seconds, other fighters": statistics.fmean(sum(e - s for s, e in o) for o in others) if others else None,
        "nothing near": nothing_near(m, seat),
        "standing": sum(e - s for l in still.values() for s, e, *_ in l) / lived_all,
        "standing off the hill": sum(e - s for l in still.values() for s, e, x, z in l if math.hypot(x - hx, z - hz) > hr) / lived_all,
        "stand-off seconds": union_seconds(spans(m, "stand-off")),
        "fights a minute": len(fs) / minutes,
        "knock-outs a minute": sum(1 for e in m.events if e[1] == "Death") / minutes,
        "first fight": fs[0]["from"] if fs else None,
        "first point": next((r[0] for r in m.now if r[2] + r[3] > 0), None),
        "first knock-out": first(m, lambda e: e[1] == "Death"),
        "player's first fight": first(m, lambda e: e[1] in ("Hit", "Death") and e[2] in team and e[3] in team and seat in (e[2], e[3])),
        "player on the hill": next((t for t, here in m.pos if seat in here and "x" not in here[seat][5] and math.hypot(here[seat][0] - hx, here[seat][1] - hz) <= hr), None),
        "player's first knock-out": first(m, lambda e: e[1] == "Death" and e[3] == seat),
        "player knocked out": sum(1 for e in m.events if e[1] == "Death" and e[2] == seat),
        "stuck": sum(1 for f in m.flags if f[1] == "stuck"),
        "slow frames": sum(1 for v in ms if v > 33.4) / len(ms) if ms else None,
        "99th frame": ms[min(len(ms) - 1, int(0.99 * len(ms)))] if ms else None,
    }


# name: (what the page calls it, unit, +1 more is better, -1 less is better, 0 neither)
MEASURES = {
    "lead changes": ("Lead changes in a match", "", 1),
    "final gap": ("Gap at the whistle", "s", -1),
    "score of the losing team": ("Hill seconds of the losing team", "s", 1),
    "last lead change": ("The winner takes the lead for good at", "clock", 1),
    "gap, a minute left": ("Gap with a minute left", "s", -1),
    "open, a minute left": ("Matches that can still turn with a minute left", "%", 1),
    "late lead changes": ("Lead changes in the last minute", "", 1),
    "hill contested": ("Hill: both teams on it", "%", 1),
    "excitement": ("Excitement beside the player, on average", "", 1),
    "dead seconds": ("Dead stretches of the player, in all", "s", -1),
    "longest dead stretch": ("Longest dead stretch of the player", "s", -1),
    "dead seconds, other fighters": ("The same for the other fighters, on average", "s", -1),
    "nothing near": ("Player: no enemy near and empty hands", "%", -1),
    "standing": ("Fighters standing still (5 s or more)", "%", -1),
    "standing off the hill": ("... and not on the hill", "%", -1),
    "stand-off seconds": ("Enemies beside each other, nobody swings", "s", -1),
    "fights a minute": ("Fights a minute", "", 1),
    "knock-outs a minute": ("Knock-outs a minute", "", 0),
    "first fight": ("First fight", "clock", -1),
    "first point": ("First second scored on the hill", "clock", -1),
    "first knock-out": ("First knock-out", "clock", -1),
    "player's first fight": ("The player's first blow, given or taken", "clock", -1),
    "player on the hill": ("The player first stands on the hill", "clock", -1),
    "player's first knock-out": ("The player first knocks somebody out", "clock", -1),
    "player knocked out": ("Times the player is knocked out", "", 0),
    "stuck": ("Fighters stuck for 5 s", "", -1),
    "slow frames": ("Frames slower than 33 ms", "%", -1),
    "99th frame": ("One frame in a hundred is slower than", "ms", -1),
}


def chance(a, b, paired, rounds=4000):
    """How often mere chance makes the two averages at least this different: the values change sides by lot, pair by pair when both
    sets played the same matches."""
    lot, goal = random.Random(1), abs(statistics.fmean(a) - statistics.fmean(b)) - 1e-12
    if paired:
        d = [x - y for x, y in zip(a, b)]
        if not any(d):
            return 1.0
        n = sum(abs(sum(v if lot.random() < 0.5 else -v for v in d)) / len(d) >= goal for _ in range(rounds))
    else:
        pool, k, n = a + b, len(a), 0
        whole = sum(pool)
        for _ in range(rounds):
            lot.shuffle(pool)
            s = sum(pool[:k])
            n += abs(s / k - (whole - s) / len(b)) >= goal
    return (n + 1) / (rounds + 1)


def compare(a, b, paired):
    """[(measure, average a, average b, chance, larger than chance)]. Many measures are looked at together, so each has to clear a
    higher bar (Holm's rule at 5 in 100 for all of them)."""
    out = []
    for k in MEASURES:
        both = [(x[k], y[k]) for x, y in zip(a, b)] if paired else []
        va = [p[0] for p in both if None not in p] if paired else [x[k] for x in a if x[k] is not None]
        vb = [p[1] for p in both if None not in p] if paired else [y[k] for y in b if y[k] is not None]
        if len(va) >= 4 and len(vb) >= 4:
            out.append([k, statistics.fmean(va), statistics.fmean(vb), chance(va, vb, paired), False])
    left = len(out)
    for row in sorted(out, key=lambda r: r[3]):
        if row[3] > 0.05 / left:
            break
        row[4] = True
        left -= 1
    return out


# ---------------------------------------------------------------- what was used, where they were

# (words, event, test on the amount, the class that does it or None = anybody)
THINGS = [
    ("Feed the egg biomass", "DeliverBiomass", None, None), ("Bring the egg dark crystals", "DeliverCorruption", None, None), ("Throw biomass", "Throw", None, None),
    ("Pick a load up from the ground", "PickUp", None, None), ("Stop a carrier at the egg", "DeliverIntercepted", None, None), ("Clean the egg", "Cleanse", None, None),
    ("Jump", "Jump", None, None), ("Dodge", "Dodge", None, None), ("Knock a stone pillar over", "Topple", 1, None), ("Break a wall of the island", "WallBreak", None, None),
    ("Change class", "ClassSwitch", None, None), ("Knock the kaiju down", "KaijuKO", None, None),
    ("Warrior: shield", "Ability", 1, "Warrior"), ("Farmer: roots", "Ability", 1, "Farmer"), ("Miner: dig a hole", "Terraform", 1, "Miner"),
    ("Miner: put ground back", "Terraform", 2, "Miner"), ("Miner: barricade", "BarricadePlaced", 1, "Miner"), ("Builder: wall", "WallBuilt", 1, "Builder"),
    ("Builder: ladder or rope bridge", "PiecePlaced", None, "Builder"), ("Demolitionist: TNT", "TntThrown", None, "Demolitions"),
    ("Demolitionist: a hole blown in the ground", "Terraform", 1, "Demolitions"),
    ("Demolitionist: land mine", "MinePlaced", None, "Demolitions"), ("Healer: heal", "HealCast", 1, "Healer"), ("Healer: calm the egg", "Purify", None, "Healer"),
]


def used(matches):
    """[(words, matches where somebody could, matches where it happened, times in all)]"""
    out = []
    for words, kind, amount, cls in THINGS:
        could = did = times = 0
        for m in matches:
            has = {i for _, i, _, c, inn in m.who if inn and (cls is None or c == cls)}
            if not has:
                continue
            could += 1
            exact = kind in ("Terraform",)
            n = sum(1 for e in m.events if e[1] == kind and (kind == "KaijuKO" or kind == "DeliverIntercepted" or e[2] in has)
                    and (amount is None or (e[6] == amount if exact else e[6] >= amount)))
            did += n > 0
            times += n
        out.append((words, could, did, times))
    return out


def visited(matches):
    """[(name, matches visited, seconds a match somebody is there)] of every named place."""
    out = []
    for n, (kind, px, pz, r, name) in enumerate(matches[0].places):
        seen, seconds = 0, 0.0
        for m in matches:
            k = sum(any("x" not in p[5] and math.hypot(p[0] - px, p[1] - pz) <= max(r, 2) + 1 for p in here.values()) for _, here in m.pos)
            seen += k > 0
            seconds += k * STEP
        out.append((name, seen, seconds / len(matches)))
    return out


def heat(matches):
    """{map: {(x, z): amount}} in squares of 2 metres. Walking and standing are seconds, the rest are counts; all for one match."""
    out = {k: {} for k in ("walk", "fight", "out", "still", "dig", "build")}

    def add(k, x, z, v):
        at = (int(x // 2), int(z // 2))
        out[k][at] = out[k].get(at, 0) + v / len(matches)
    for m in matches:
        last = {}
        for _, here in m.pos:
            for i, p in here.items():
                if "x" in p[5]:
                    last.pop(i, None)
                    continue
                q = last.get(i)
                if q and math.hypot(p[0] - q[0], p[1] - q[1]) > 0.1:
                    add("walk", p[0], p[1], STEP)
                last[i] = p
        for l in (m.still if hasattr(m, "still") else stills(m)).values():
            for s, e, x, z in l:
                add("still", x, z, e - s)
        for _, k, a, b, x, z, v, _ in m.events:
            if k == "Hit":
                add("fight", x, z, 1)
            elif k == "Death":
                add("out", x, z, 1)
            elif k == "Terraform" and v == 1:
                add("dig", x, z, 1)
            elif (k == "Terraform" and v == 2) or (k in ("WallBuilt", "BarricadePlaced") and v > 0) or k == "PiecePlaced":
                add("build", x, z, 1)
    return out


def untouched(matches):
    """Share of the ground one can walk on at the start that nobody ever stood on, in squares of 2 metres."""
    ground = {(x // 2, z // 2) for z, row in enumerate(matches[0].rows) for x, c in enumerate(row) if c in "157"}
    been = {(int(p[0] // 2), int(p[1] // 2)) for m in matches for _, here in m.pos for p in here.values()}
    return ground - been, len(ground - been) / max(1, len(ground))


DID = ("on the hill", "walking", "standing still", "carrying", "swings", "hits landed", "knock-outs", "knocked out", "healed others", "fed the egg", "dug or built", "ability")
DID_UNIT = {"on the hill": "%", "walking": "%", "standing still": "%", "carrying": "%"}


def by_minute(matches):
    """{class: {what: [value of each minute]}} for one fighter of the class: shares of the minute he lived, or times."""
    minutes = max(1, math.ceil(max(m.seconds for m in matches) / 60))
    sums = {c: {d: [0.0] * minutes for d in DID} for c in CLASSES}
    lived, was = {c: [0.0] * minutes for c in CLASSES}, {c: [0.0] * minutes for c in CLASSES}
    for m in matches:
        hx, hz, hr = next((x, z, r) for k, x, z, r, _ in m.places if k == "hill")
        still = m.still if hasattr(m, "still") else stills(m)
        for t, here in m.pos:
            n, who = min(minutes - 1, int(t // 60)), m.classes_at(t)
            for i, p in here.items():
                if i not in who:
                    continue
                c = who[i][1]
                was[c][n] += STEP / 60
                if "x" in p[5]:
                    continue
                lived[c][n] += 1
                row = sums[c]
                row["on the hill"][n] += math.hypot(p[0] - hx, p[1] - hz) <= hr
                row["walking"][n] += "w" in p[5]
                row["carrying"][n] += bool(p[4])
                row["standing still"][n] += any(s <= t <= e for s, e, *_ in still.get(i, ()))
        for t, k, a, b, x, z, v, _ in m.events:
            n, who = min(minutes - 1, int(t // 60)), m.classes_at(t)

            def did(i, what, by=1):
                if i in who:
                    sums[who[i][1]][what][n] += by
            if k == "AttackStart": did(a, "swings")
            elif k == "Hit": did(b, "hits landed")
            elif k == "Death": did(b, "knock-outs"); did(a, "knocked out")
            elif k == "HealLanded" and a != b: did(b, "healed others")
            elif k == "DeliverBiomass": did(a, "fed the egg")
            elif (k in ("Terraform", "WallBuilt", "BarricadePlaced") and v > 0) or k == "PiecePlaced": did(a, "dug or built")
            elif k in ("TntThrown", "MinePlaced") or (k == "Ability" and v > 0): did(a, "ability")
    for c in CLASSES:
        for d in DID:
            per = lived[c] if d in DID_UNIT else was[c]
            sums[c][d] = [v / p if p else None for v, p in zip(sums[c][d], per)]
    return {c: v for c, v in sums.items() if any(was[c])}, {c: sum(was[c]) * 60 / sum(m.seconds for m in matches) for c in CLASSES}
