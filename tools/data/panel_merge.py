#!/usr/bin/env python3
"""Many play testers, one ranked list. Reads the answer files of a play-test panel, joins the records that are the same fault, ranks
the faults and writes, for each build, a page for people and a plain list for builders. Python standard library only.

  panel_merge.py FOLDER... --panel PLAYTEST-PANEL.json --out DIR [--build B] [--island RECORD] [--max-mb 12]

Answer files: findings*.json anywhere below the folders, and every *.json that lies directly in one (not form.json, not the panel's).
The panel file holds the form, the seats, the kinds of fault and the weights; this program holds only the steps. A file that breaks the
form is left out whole, with a line that says what to mend; the exit code is then 1, and the page says so too.
Writes RANKED-<build>.html, RANKED-<build>.md and SCORECARDS-<build>.md.
"""
import argparse, base64, difflib, html, json, math, os, pathlib, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import match_data
import match_report

E = lambda s: html.escape(str(s), quote=True)
BAD = ("stops-play", "confuses", "ugly-at-play-height", "ugly-close-up-only")   # worst first
BAD_WORDS = {"stops-play": "stops play", "confuses": "confuses", "ugly-at-play-height": "ugly in play", "ugly-close-up-only": "ugly close up"}
FAIR_SEATS = ("competitive", "speed", "dullest")
SURE = {1: "a guess", 2: "seen clearly", 3: "seen again or on purpose"}
NEAR_SECONDS = 5.0      # a truth file must have a sample this close to the second a newcomer names
TYPES = {"string": str, "integer": int, "number": (int, float), "boolean": bool, "object": dict, "array": list, "null": type(None)}


# ---------------------------------------------------------------- reading and refusing

def check(value, form, at=""):
    """What breaks the form, in words. The small part of JSON Schema that the form uses."""
    out, kinds = [], form.get("type")
    if kinds:
        kinds = [kinds] if isinstance(kinds, str) else kinds
        if not any(isinstance(value, TYPES[k]) and not (isinstance(value, bool) and k in ("integer", "number")) for k in kinds):
            return [f"{at or 'the record'} must be {' or '.join(kinds)}, not {json.dumps(value)[:40]}"]
    if "enum" in form and (value not in form["enum"] or isinstance(value, bool)):
        known = [str(x) for x in form["enum"] if x is not None]
        near = [k for k in known if isinstance(value, str) and value and (value.lower() in k or k in value.lower())]
        return [f"{at} {json.dumps(value)[:40]} is not on the list ({'did you mean ' + ' or '.join(near[:3]) + '?' if near else 'one of ' + ', '.join(known[:6]) + (' ...' if len(known) > 6 else '')})"]
    if isinstance(value, float) and not math.isfinite(value):
        return [f"{at} is not a number"]
    if isinstance(value, dict):
        out += [f"{at + '.' if at else ''}{k} is missing" for k in form.get("required", []) if k not in value]
        for k, v in value.items():
            if k in form.get("properties", {}):
                out += check(v, form["properties"][k], f"{at + '.' if at else ''}{k}")
    if isinstance(value, list) and "items" in form:
        for i, v in enumerate(value):
            out += check(v, form["items"], f"{at}[{i + 1}]")
    return out


def sense(r, panel):
    """What the form cannot say by itself."""
    group, p, out = panel["kinds"][r["kind"]]["group"], r["place"], []
    want = {"good": "good", "note": None}.get(group, "fault")
    if want and r["recordType"] != want or want is None and r["recordType"] not in ("could-not-try", "plan-risk"):
        out.append(f"recordType {r['recordType']} does not go with kind {r['kind']}")
    if (p.get("x") is None) != (p.get("z") is None):
        out.append("place has only one of x and z")
    if r["recordType"] == "fault" and p.get("x") is None and not p.get("screen") and not p.get("area"):
        if p["placeSource"] == "truth-at-second" and r.get("matchSecond") is None:
            out.append("place says truth-at-second, but matchSecond is empty")
        elif p["placeSource"] == "everywhere" and not panel["kinds"][r["kind"]]["anywhere"]:
            out.append(f"kind {r['kind']} needs a place: a screen, an area or x and z")
        elif p["placeSource"] not in ("truth-at-second", "everywhere"):
            out.append("it has no place: a screen, an area or x and z")
    if not r["what"].strip():
        out.append("what is empty")
    return out


def load_panel(path):
    with open(path, encoding="utf-8") as f:
        d = json.load(f)
    d["kinds"] = {k["key"]: k for k in d["faultKinds"]}
    d["seats"] = {h["id"]: h for h in d["hats"]}
    d["size"] = {h["modelId"]: h["model"] for h in d["hats"] if h.get("modelId") and h.get("model") not in (None, "any")}
    d["areaNames"] = {a["code"]: a["name"] for a in d.get("areas", [])}
    return d


def answer_files(folders):
    found = {}
    for folder in map(pathlib.Path, folders):
        if folder.is_file():
            found[folder.resolve()] = folder.parent
            continue
        for f in [*folder.rglob("findings*.json"), *folder.glob("*.json")]:
            if f.name != "form.json" and not f.name.startswith("PLAYTEST-PANEL"):
                found.setdefault(f.resolve(), folder)
    return sorted(found.items())


def no_seat(hat, seats):
    """What to write instead: the seat that was most likely meant."""
    word = re.sub(r"[^a-z0-9]+", "-", hat.lower()).strip("-")
    names = {re.sub(r"[^a-z0-9]+", "-", str(h.get("name", "")).lower()).strip("-"): i for i, h in seats.items()}
    near = difflib.get_close_matches(word, [*seats, *names], 1, 0.6)
    ends = [i for i in seats if word and (i.endswith("-" + word) or i.startswith(word + "-"))]
    meant = word if word in seats else names.get(word) or (ends[0] if len(ends) == 1 else None) or (names.get(near[0], near[0]) if near and not ends else None)
    return f'who.hat "{hat}" is not a seat of the panel' + (f' (did you mean {meant}?)' if meant else "")


def read_answers(path, panel):
    """(records, None) or (None, why it is refused)."""
    try:
        data = json.loads(path.read_text("utf-8-sig"))
    except UnicodeDecodeError:
        return None, "it is not UTF-8 text"
    except json.JSONDecodeError as e:
        return None, f"it is not JSON: line {e.lineno}, column {e.colno}: {e.msg}" + (" (is it cut off?)" if e.pos >= len(e.doc.rstrip()) - 1 else "")
    if not isinstance(data, list):
        return None, "it must be a list of records: [ {...}, {...} ]"
    wrong = []
    for n, r in enumerate(data, 1):
        why = check(r, panel["answerForm"])
        if not why:
            why = sense(r, panel)
            if r["who"]["hat"] not in panel["seats"]:
                why.append(no_seat(r["who"]["hat"], panel["seats"]))
        name = r.get("id") if isinstance(r, dict) else None
        wrong += [f"record {n}{f' ({name})' if name else ''}: {w}" for w in why]
    if not wrong and len({(r["who"]["hat"], r["who"]["build"]) for r in data}) > 1:
        wrong.append("it holds records of more than one seat or build")
    if wrong:
        names = ". The seats of this panel are: " + ", ".join(panel["seats"]) if any("is not a seat of the panel" in w for w in wrong) else ""
        return None, "; ".join(wrong[:4]) + (f"; and {len(wrong) - 4} more" if len(wrong) > 4 else "") + names
    return data, None


# ---------------------------------------------------------------- places

def truth(run):
    """The player's own fighter in the truth files of a run: [[(clock, x, z)]], one list a match, in the order played."""
    matches, last = [], None
    for f in sorted(run.rglob("truth*.jsonl")):
        last = None
        for line in f.read_text("utf-8", errors="replace").splitlines():
            if '"k":"world"' in line:
                last = None
            if '"k":"sample"' not in line or '"me"' not in line:
                continue
            try:
                s = json.loads(line)
                me = next(x for x in s["fighters"] if x[0] == s["me"]["id"])
                t, x, z = float(s["clock"]), float(me[3]), float(me[4])
            except (ValueError, KeyError, StopIteration, IndexError, TypeError):
                continue   # the last line of a game that was stopped
            if last is None or t < last - 1:
                matches.append([])
            last = t
            matches[-1].append((t, x, z))
    return matches


def fill(records, run, notes):
    """Gives every record with placeSource truth-at-second the place of its fighter at that second."""
    need = [r for r in records if r["place"]["placeSource"] == "truth-at-second" and r["place"].get("x") is None and r.get("matchSecond") is not None]
    if not need:
        return
    matches = truth(run)
    for r in need:
        n = r.get("match") or (1 if len(matches) == 1 else 0)
        near = min(matches[n - 1], key=lambda s: abs(s[0] - r["matchSecond"]), default=None) if 0 < n <= len(matches) else None
        if near and abs(near[0] - r["matchSecond"]) <= NEAR_SECONDS:
            r["place"]["x"], r["place"]["z"] = round(near[1], 1), round(near[2], 1)
        else:
            notes.append(f"{r['id']}: no place found for match {r.get('match') or '?'}, second {r['matchSecond']:g}" + ("" if matches else " (no truth.jsonl beside the answers)"))


def has_xz(r):
    return r["place"].get("x") is not None and r["place"].get("z") is not None


def everywhere(r):
    p = r["place"]
    return p["placeSource"] == "everywhere" or not (p.get("screen") or p.get("area") or has_xz(r)) and r.get("key", "").endswith("|everywhere")


def metres(a, b):
    return math.hypot(a["place"]["x"] - b["place"]["x"], a["place"]["z"] - b["place"]["z"])


def same_place(a, b, kind):
    p, q = a["place"], b["place"]
    if p.get("screen") and p.get("screen") == q.get("screen"):
        return True
    if has_xz(a) and has_xz(b):
        return metres(a, b) <= kind["radius_u"]
    if kind["anywhere"] and everywhere(a) and everywhere(b):
        return not a.get("class") or not b.get("class") or a["class"] == b["class"]
    bare = any(not has_xz(r) and not r["place"].get("screen") for r in (a, b))
    return bool(bare and p.get("area") and p.get("area") == q.get("area"))


def same_fault(a, b, panel):
    return a["who"]["build"] == b["who"]["build"] and a["kind"] == b["kind"] and a["subject"] == b["subject"] and same_place(a, b, panel["kinds"][a["kind"]])


def join(records, panel):
    """Clusters by single link: a record that matches any record of a cluster joins it, and may join two clusters into one."""
    groups = []
    for r in records:
        mine = [g for g in groups if any(same_fault(r, o, panel) for o in g)]
        groups = [g for g in groups if g not in mine] + [[x for g in mine for x in g] + [r]]
    return groups


# ---------------------------------------------------------------- the ranking

def build_order(b):
    return [(0, int(x), "") if x.isdigit() else (1, 0, x) for x in re.findall(r"\d+|\D+", str(b))]


class Fault:
    def __init__(self, records, panel):
        self.records, self.kind, self.subject = records, panel["kinds"][records[0]["kind"]], records[0]["subject"]
        seats, rank = panel["seats"], panel["ranking"]
        self.testers = sorted({r["who"]["hat"] for r in records}, key=lambda h: list(seats).index(h))
        count = [h for h in self.testers if seats[h].get("countsAsFinder", True)]
        self.new = [h for h in count if seats[h]["group"] == "newcomer"]
        self.bad = min((r["howBad"] for r in records), key=BAD.index)
        self.sure = max(r["sure"] for r in records)
        self.weight = {h: self.w(h, seats) for h in count}
        self.c = 1 if self.sure >= 2 else 0.5
        self.a = 1.5 if self.new and len(self.new) < len(count) else 1
        self.severity = rank["severity"][self.bad]
        self.score = self.severity * sum(self.weight.values()) * self.c * self.a
        newcomers = [h for h, s in seats.items() if s["group"] == "newcomer"]
        self.band = 1 if newcomers and len(self.new) == len(newcomers) or len(count) >= 3 or any(r["howBad"] == "stops-play" and r["sure"] >= 2 for r in records) else 2
        self.since = min((r["since"] for r in records if r.get("since")), key=build_order, default=None)
        # The sentence to show: the surest record, then one with a picture, then the worst, then the shortest that says something.
        self.best = min(records, key=lambda r: (-r["sure"], not r["picture"], BAD.index(r["howBad"]), len(r["what"]) < 25, len(r["what"])))
        places = [r for r in records if has_xz(r)]
        self.at = self.best if has_xz(self.best) else places[0] if places else None
        self.spread = max((metres(a, b) for a in places for b in places), default=0)
        self.picture = None

    def w(self, hat, seats):
        group, s = self.kind["group"], seats[hat]
        return 2 if (s["group"] == "newcomer" and group == "learn") or (s["group"] == "dev" and group == "craft") or (hat in FAIR_SEATS and group == "fair") else 1

    @property
    def key(self):
        p = self.best["place"]
        return f"{self.kind['key']}|{self.subject}|" + (f"screen:{p['screen']}" if p.get("screen") else f"area:{p['area']}" if p.get("area") else "everywhere" if everywhere(self.best) or not self.at else f"{self.at['place']['x']:g},{self.at['place']['z']:g}")

    def where(self, panel, island):
        out = [f"screen {s}" for s in sorted({r["place"]["screen"] for r in self.records if r["place"].get("screen")})]
        out += [f"{panel['areaNames'].get(a, a)} ({a})" for a in sorted({r["place"]["area"] for r in self.records if r["place"].get("area")})]
        if self.at:
            x, z = self.at["place"]["x"], self.at["place"]["z"]
            out.append(f"{match_report.nearest(island, x, z)}, x {x:g} z {z:g}")
        return "; ".join(out) or ("everywhere" if any(map(everywhere, self.records)) else "place not known")

    def show(self):
        line = next((r["place"]["playLine"] for r in [self.best] + self.records if r["place"].get("playLine")), None)
        if line or not self.at:
            return line or ""
        p = self.at["place"]
        return f'play.py still "at:{p["x"]:g},{p.get("h") or 1:g},{p["z"]:g} from:6,4,6"'


def ranked(records, panel):
    faults = [Fault(g, panel) for g in join(records, panel)]
    return sorted(faults, key=lambda f: (f.band, -f.score, build_order(f.since) if f.since else [(2, 0, "")], f.key))


def maybe_same(faults, panel):
    """Two faults in one place about one thing, under two kinds of one group: for a person to decide, never joined here."""
    out = []
    for i, a in enumerate(faults):
        for b in faults[i + 1:]:
            if a.kind["key"] != b.kind["key"] and a.subject == b.subject and a.kind["group"] == b.kind["group"]:
                wide = {"radius_u": min(a.kind["radius_u"], b.kind["radius_u"]), "anywhere": a.kind["anywhere"] and b.kind["anywhere"]}
                if any(same_place(x, y, wide) for x in a.records for y in b.records):
                    out.append((a, b))
    return out


# ---------------------------------------------------------------- pictures

def picture_of(path):
    """(kind, bytes) of a real JPEG, PNG or WebP, else None."""
    try:
        data = path.read_bytes()
    except OSError:
        return None
    kind = "jpeg" if data[:3] == b"\xff\xd8\xff" else "png" if data[:8] == b"\x89PNG\r\n\x1a\n" else "webp" if data[:4] == b"RIFF" and data[8:12] == b"WEBP" else None
    return (kind, data) if kind else None


def find_picture(fault, top):
    """The first picture that is really there, the surest and worst record's first. Only from inside the folders that were given."""
    for r in sorted(fault.records, key=lambda r: (r is not fault.best, -r["sure"], BAD.index(r["howBad"]))):
        for name in r["picture"]:
            p = (r["_run"] / name).resolve()
            if any(t == p or t in p.parents for t in top) and p.is_file() and picture_of(p):
                return p, r["who"]["hat"]
    return None, None


# ---------------------------------------------------------------- the scorecard

MARKS = {1: ("Goal", lambda v, c: v <= 60), 2: ("Job", lambda v, c: v <= (45 if c.lower() in ("builder", "farmer") else 30)), 3: ("Decisions", lambda v, c: v >= 40),
         4: ("Longest dead", lambda v, c: v < 10), 5: ("Not understood", lambda v, c: v <= 2), 6: ("Outs not seen coming", lambda v, c: v <= 0), 7: ("Lead changes seen", lambda v, c: v >= 1),
         8: ("Hints", lambda v, c: v <= 1), 9: ("Enjoyed", lambda v, c: v >= 2), 10: ("Fourth match", lambda v, c: v >= 1)}


def seconds(text):
    """A number out of a cell: 45, 45 s, 1:10, yes, no. None when it says nothing."""
    text = text.strip().strip("*").lower()
    m = re.match(r"(\d+):(\d\d)\b", text)
    if m:
        return int(m[1]) * 60 + int(m[2])
    if text in ("yes", "no"):
        return int(text == "yes")
    m = re.match(r"[~<>]?\s*(-?\d+(?:\.\d+)?)", text)
    return float(m[1]) if m else None


def scorecards(path):
    """Rows of scorecard.md: [{build, view, match, class, 1..10}]."""
    head, rows = None, []
    for line in path.read_text("utf-8", errors="replace").splitlines():
        cells = [c.strip() for c in line.strip().strip("|").split("|")] if line.strip().startswith("|") else None
        if cells is None:
            head = None
        elif head is None:
            names = [int(m[1]) if (m := re.match(r"(\d+)\s", c)) else c.lower() for c in cells]
            head = names if 1 in names and 10 in names else []
        elif head and not re.fullmatch(r"[:\-\s]*", "".join(cells)):
            row = dict(zip(head, cells))
            if any(row.get(k) for k in MARKS):
                rows.append(row)
    return rows


def marks(row):
    """{number: (value, passed)} of the cells that hold a number."""
    got = {k: seconds(row.get(k, "")) for k in MARKS}
    return {k: (v, MARKS[k][1](v, row.get("class", ""))) for k, v in got.items() if v is not None}


def log_lines(run):
    """What a seat logged: [(match, second, word)] from lines like  m1 | clock 6:42 | 1:18 in | LOST | ..."""
    out = []
    for f in sorted(run.glob("log*.txt")):
        for line in f.read_text("utf-8", errors="replace").splitlines():
            c = [x.strip() for x in line.split("|")]
            if len(c) >= 4 and re.fullmatch(r"m\d+", c[0].lower()):
                out.append((int(c[0][1:]), seconds(c[2]), c[3].upper().split()[0] if c[3] else ""))
    return out


def fix_first(run):
    for f in sorted(run.glob("report*.md")):
        for line in reversed(f.read_text("utf-8", errors="replace").splitlines()):
            m = re.search(r"the one thing I would fix first\W*(.+)", line, re.I)
            if m:
                return m[1].strip(" *_")
    return ""


# ---------------------------------------------------------------- the page and the list

CSS = """<style>
.fault{display:grid;grid-template-columns:44px 1fr 300px;gap:4px 16px;padding:16px 0;border-top:1px solid var(--grid)}.fault:first-of-type{border-top:0}.no{font-size:24px;font-weight:700;line-height:1.1}.fault h3{margin:0 0 4px;font-size:17px;line-height:1.35}
.fault p{margin:4px 0;font-size:14.5px}.fault img{width:300px;max-height:220px;object-fit:cover;border-radius:6px}.fault dl{display:grid;grid-template-columns:90px 1fr;gap:2px 10px;margin:8px 0 0;font-size:13.5px}.fault dt{color:var(--soft)}.fault dd{margin:0}
.worst{font-weight:600}a{color:inherit}td{white-space:normal}.warn{border-left:4px solid var(--cr);padding-left:14px}.dot{fill:var(--cr);stroke:var(--card);stroke-width:.35}.dot2{fill:var(--h3);stroke:var(--card);stroke-width:.35}.dotn{font-size:2.1px;font-weight:700;fill:#fff;text-anchor:middle}.isl{max-width:860px;margin:0 auto}
@media(max-width:800px){.fault{grid-template-columns:36px 1fr}.fault .pic{grid-column:2}}
</style>"""


def plural(n, word):
    return f"{n} {word}{'' if n == 1 else 's'}"


def seat_name(h, panel):
    return panel["seats"][h]["name"]


def island_map(faults, m):
    """The island with the rank of every fault that has a place. Numbers that would cover each other move apart."""
    isle, w, h = match_report.island(m)
    spots = []
    for n, f in enumerate(faults, 1):
        if f.at and len(spots) < 40:
            x0, z0 = f.at["place"]["x"], f.at["place"]["z"]
            x, z, k = x0, z0, 0
            while any(math.hypot(x - a, z - b) < 3.1 for _, _, a, b, _, _ in spots) and k < 200:
                k += 1
                x, z = x0 + 0.35 * math.sqrt(k) * 1.6 * math.cos(k * 2.4), z0 + 0.35 * math.sqrt(k) * 1.6 * math.sin(k * 2.4)
            spots.append((n, f, x, z, x0, z0))
    if not spots:
        return ""
    lo_x, lo_z = min(0, *(s[2] - 3 for s in spots)), min(0, *(s[3] - 3 for s in spots))
    hi_x, hi_z = max(w, *(s[2] + 3 for s in spots)), max(h, *(s[3] + 3 for s in spots))
    b = [f'<use href="#isle" width="{w}" height="{h}"/>']
    b += [f'<line class="axis" stroke-width=".3" x1="{x0}" y1="{z0}" x2="{x:.1f}" y2="{z:.1f}"/>' for _, _, x, z, x0, z0 in spots if (x, z) != (x0, z0)]
    b += [f'<a href="#f{n}"><title>{n}. {E(f.best["what"])}</title><circle class="{"dot" if f.band == 1 else "dot2"}" cx="{x:.1f}" cy="{z:.1f}" r="1.6"/><text class="dotn" x="{x:.1f}" y="{z + .75:.1f}">{n}</text></a>' for n, f, x, z, _, _ in spots]
    other = sum(f.at is None for f in faults)
    return isle + f'<svg class="isl" viewBox="{lo_x:g} {lo_z:g} {hi_x - lo_x:g} {hi_z - lo_z:g}" role="img" aria-label="Where the faults are">{"".join(b)}</svg><p class="small">Red: band 1. Blue: band 2. The number is the rank. {plural(other, "fault")} on a screen, in a whole area or everywhere {"is" if other == 1 else "are"} not on the map.</p>'


def who_words(f, panel):
    return f"{len(f.testers)}: " + "; ".join(seat_name(h, panel) for h in f.testers)


def card(n, f, panel, island, img):
    b = f.best
    others = [r for r in f.records if r is not b]
    far = f' They lie up to {f.spread:.0f} m apart: look whether it is one fault.' if f.spread > max(f.kind["radius_u"], 12) else ""
    rows = [("Where", E(f.where(panel, island)) + far), ("Found by", E(who_words(f, panel))), ("How sure", E(SURE[f.sure])), ("Who fixes", E(f.kind["whoFixes"]))]
    if f.since:
        rows.append(("Since", "build " + E(f.since)))
    if f.show():
        rows.append(("Show it", f"<code>{E(f.show())}</code>"))
    more = f'<details><summary>In the words of {plural(len(others), "other record")}</summary><ul>' + "".join(f"<li>{E(seat_name(r['who']['hat'], panel))}: {E(r['what'])}</li>" for r in others) + "</ul></details>" if others else ""
    return (f'<div class="fault" id="f{n}"><div class="no">{n}</div><div><h3>{E(b["what"])}</h3><p>Expected: {E(b["expected"]) or "not said"}</p>'
            f'<p class="small"><span class="worst">{BAD_WORDS[f.bad]}</span>, {E(f.kind["label"])}, {plural(len(f.testers), "tester")}, score {f.score:g}</p><dl>' + "".join(f"<dt>{k}</dt><dd>{v}</dd>" for k, v in rows) + f'</dl>{more}</div><div class="pic">{img}</div></div>')


def images(faults, top, out, limit, panel):
    """Pictures go into the page, best faults first, until it is full; the rest are links that work where the page lies now."""
    used, got = 0, {}
    for f in faults:
        p, hat = find_picture(f, top)
        f.picture = p
        if not p:
            continue
        kind, data = picture_of(p)
        if used + len(data) <= limit:
            used += len(data)
            src = f"data:image/{kind};base64," + base64.b64encode(data).decode("ascii")
        else:
            src = E(pathlib.Path(os.path.relpath(p, out)).as_posix())
        got[id(f)] = f'<img loading="lazy" alt="{E(f.best["what"])}" src="{src}">' + (f'<p class="small">Picture: {E(seat_name(hat, panel))}</p>' if len(f.testers) > 1 else "")
    return got


def page_name(build, kind="RANKED", end="html"):
    return f"{kind}-" + re.sub(r"[^\w.-]+", "_", str(build)) + "." + end


def cell(s):
    return str(s).replace("|", "/").replace("\n", " ")


def matches_table(runs, panel):
    """One row a match: the ten numbers of every scorecard."""
    rows = []
    for (hat, model), run, _ in runs:
        for f in sorted(run.glob("scorecard*.md")):
            for row in scorecards(f):
                m = marks(row)
                rows.append((hat, model, row, m, sum(p for _, p in m.values()), len(m)))
    return rows


def write(build, records, refused, notes, runs, panel, a, top, island):
    out = pathlib.Path(a.out).resolve()
    faults, keep = ranked([r for r in records if r["recordType"] == "fault"], panel), [Fault(g, panel) for g in join([r for r in records if r["recordType"] == "good"], panel)]
    keep.sort(key=lambda f: -len(f.testers))
    pics = images(faults + keep, top, out, a.max_mb * 1e6, panel)
    testers = {h for (h, _), _, _ in runs}
    first = sum(f.band == 1 for f in faults)
    lead = "".join(f"<li><b>{E(f.best['what'])}</b> ({plural(len(f.testers), 'tester')})</li>" for f in faults[:3])
    warn = f'<div class="warn"><p><b>{plural(len(refused), "answer file")} left out.</b> This list is not whole until {"it is" if len(refused) == 1 else "they are"} mended.</p><ul>' + "".join(f"<li><code>{E(n)}</code>: {E(w)}</li>" for n, w in refused) + "</ul></div>" if refused else ""
    parts = [("", CSS + f"<p>{plural(len(testers), 'tester')} of {len(panel['seats'])} answered with {plural(len([r for r in records if r['recordType'] == 'fault']), 'fault record')}. Joined, they are <b>{plural(len(faults), 'fault')}</b>, {first} of them in band 1.</p>" + (f"<p>First of all:</p><ol>{lead}</ol>" if lead else "") + warn)]
    where = island_map(faults, island)
    if where:
        parts.append(("Where", where))
    cards = [card(n, f, panel, island, pics.get(id(f), '<p class="small">No picture.</p>')) for n, f in enumerate(faults, 1)]
    parts.append(("Band 1: fix these first", "".join(cards[:first]) or "<p>None.</p>"))
    parts.append(("Band 2", ("".join(cards[first:first + 10]) + (f"<details><summary>{len(cards) - first - 10} more</summary>{''.join(cards[first + 10:])}</details>" if len(cards) > first + 10 else "")) or "<p>None.</p>"))
    number = {id(f): n for n, f in enumerate(faults, 1)}
    same = maybe_same(faults, panel)
    if same:
        parts.append(("Maybe one fault under two names", "<p>Same thing, same place, two kinds. They are counted apart; a person should decide.</p><ul>" + "".join(f'<li><a href="#f{number[id(x)]}">{number[id(x)]}</a> {E(x.best["what"])} <br><a href="#f{number[id(y)]}">{number[id(y)]}</a> {E(y.best["what"])}</li>' for x, y in same) + "</ul>"))
    if keep:
        parts.append(("Do not break: what they liked", "<ul>" + "".join(f"<li>{E(f.best['what'])} <span class='small'>({E(who_words(f, panel))}; {E(f.where(panel, island))})</span></li>" for f in keep) + "</ul>"))
    # the seats
    table, seats = match_report.table, []
    for (hat, model), run, recs in runs:
        mine = [f for f in faults if hat in f.testers]
        seats.append([E(seat_name(hat, panel)), E(panel["size"].get(model, "another") if model else "?"), sum(r["recordType"] == "fault" for r in recs), sum(f.band == 1 for f in mine), sum(f.testers == [hat] for f in mine), sum(r["recordType"] == "good" for r in recs), E(fix_first(run)) or "not said"])
    cards_ = matches_table(runs, panel)
    score = ""
    if cards_:
        head = ["Seat", "Match", "Class"] + [f"{k} {MARKS[k][0]}" for k in MARKS] + ["Passed"]
        rows = [[E(seat_name(h, panel)), E(row.get("match", "")), E(row.get("class", ""))] + [(f"{E(row.get(k, ''))}&nbsp;{'&#10003;' if m[k][1] else '<b>&#10007;</b>'}" if k in m else "-") for k in MARKS] + [f"<b>{ok} of {n}</b>" + (", a pass" if ok >= 8 else "")] for h, _, row, m, ok, n in cards_]
        score = "<h3>The ten numbers of every match</h3>" + table(head, rows) + '<p class="small">A tick is a passed mark, a cross a failed one, a dash a number nobody wrote down. Eight marks of ten pass a match. Number 6 passes here only at 0; number 9 does not see whether one of them was the hatch.</p>'
    news = []
    for (hat, model), run, _ in runs:
        if panel["seats"][hat]["group"] != "newcomer":
            continue
        log = log_lines(run)
        for h, _, row, m, _, _ in (c for c in cards_ if c[0] == hat):
            n = int(seconds(row.get("match", "")) or 0)
            quits = [s for k, s, word in log if k == n and word == "WOULD-QUIT" and s is not None]
            news.append([E(seat_name(hat, panel)), E(panel["size"].get(model, "another")), n] + [E(row.get(k, "")) or "-" for k in (1, 2)] + [sum(k == n and word == "LOST" for k, _, word in log) if log else "-", E(row.get(8, "")) or "-", {1: "yes", 0: "no"}.get(m.get(10, (None,))[0], "-"), match_report.clock(min(quits)) if quits else "never" if log else "-"])
    if news:
        score += "<h3>The newcomers side by side</h3>" + table(["Who", "Model", "Match", "Knew the goal (s)", "First job (s)", "Times lost", "Hints", "Would play again", "First wanted to stop"], news) + f'<p class="small">{E(panel.get("newcomerCompare", {}).get("reading", ""))}</p>'
    silent = [s["name"] for h, s in panel["seats"].items() if h not in testers]
    parts.append(("The seats", table(["Seat", "Model", "Faults", "In band 1", "Found by nobody else", "Good moments", "Would fix first"], seats) + score + (f'<p class="small">No answers that could be read from: {E("; ".join(silent))}.</p>' if silent else "")))
    rest = [r for r in records if r["recordType"] in ("could-not-try", "plan-risk")]
    if rest or notes:
        parts.append(("Not ranked", (("<ul>" + "".join(f"<li>{'Could not try' if r['recordType'] == 'could-not-try' else 'Risk'}: {E(r['what'])} <span class='small'>({E(seat_name(r['who']['hat'], panel))})</span></li>" for r in rest) + "</ul>") if rest else "") + (("<h3>Notes of the merge</h3><ul>" + "".join(f"<li>{E(n)}</li>" for n in notes) + "</ul>") if notes else "")))
    parts.append(("How the list is made", f"<p>Two records are one fault when kind and subject are equal and the places agree. The words do not count, so each card shows everybody's.</p><p>{E(panel['ranking']['formula'])}</p><p class='small'>{E(panel['ranking']['testerWeight'])} {E(panel['ranking']['sureFactor'])} {E(panel['ranking']['agreement'])} {E(panel['ranking']['bands'])}</p>"))
    (out / page_name(build)).write_text(match_report.page(f"Play test of build {build}: what to fix first", f"{plural(len(testers), 'tester')}, {plural(len(faults), 'fault')}", parts), "utf-8")

    # the plain list
    columns = panel["ranking"]["columns"]
    md = [f"# Ranked faults, build {build}", "", f"{plural(len(testers), 'tester')} of {len(panel['seats'])}, {plural(len(faults), 'fault')}. Sorted by band, score, first build.", ""]
    md += [f"**Left out:** `{n}`: {w}" for n, w in refused] + ([""] if refused else [])
    md += ["| " + " | ".join(columns) + " |", "|" + "---|" * len(columns)]
    for n, f in enumerate(faults, 1):
        found = f"{len(f.testers)}: " + ", ".join(sorted({f"{r['who']['hat']}/{panel['size'].get(r['who']['model'], 'any')}" for r in f.records}))
        row = [n, f.band, f"{f.score:g}", f.key.replace("|", " / "), f.kind["key"], f.where(panel, island), f.best["what"], f.best["expected"], f.bad, found, len(f.new), f.sure, f.since or "", pathlib.Path(os.path.relpath(f.picture, out)).as_posix() if f.picture else "", f.show(), f.kind["whoFixes"], ""]
        md.append("| " + " | ".join(cell(x) for x in row[:len(columns)]) + " |")
    md += ["", "The last column is for the producer.", "", "## By who fixes", ""]
    fixers = {}
    for n, f in enumerate(faults, 1):
        fixers.setdefault(f.kind["whoFixes"], []).append(f"{n}. {cell(f.best['what'])}")
    for who, lines in fixers.items():
        md += [f"**{who}**", ""] + [f"- {x}" for x in lines] + [""]
    if keep:
        md += ["## Do not break", ""] + [f"- {cell(f.best['what'])} ({', '.join(f.testers)})" for f in keep] + [""]
    if notes:
        md += ["## Notes of the merge", ""] + [f"- {cell(n)}" for n in notes] + [""]
    (out / page_name(build, end="md")).write_text("\n".join(md), "utf-8")
    heads = ["Build", "Seat", "Model", "View", "Match", "Class"] + [f"{k} {MARKS[k][0]}{' (s)' if k in (1, 2, 4) else ' (1 or 0)' if k == 10 else ''}" for k in MARKS] + ["Marks passed (of 10)"]
    lines = ["| " + " | ".join(heads) + " |", "|" + "---|" * len(heads)]
    lines += ["| " + " | ".join(cell(x) for x in [build, h, panel["size"].get(model, "any"), row.get("view", ""), row.get("match", ""), row.get("class", "")] + [row.get(k, "") for k in MARKS] + [ok if n == 10 else f"{ok} ({n} read)"]) + " |" for h, model, row, m, ok, n in cards_]
    (out / page_name(build, "SCORECARDS", "md")).write_text("\n".join(lines) + "\n", "utf-8")
    return faults


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("folders", nargs="+")
    p.add_argument("--panel", required=True)
    p.add_argument("--out", required=True)
    p.add_argument("--build")
    p.add_argument("--island", default=os.path.join(HERE, "island.tsv"), help="a match record to take the island's plan from")
    p.add_argument("--max-mb", type=float, default=12, help="pictures inside the page, in megabytes")
    a = p.parse_args(argv)
    panel, island = load_panel(a.panel), match_data.read(a.island)
    top = [pathlib.Path(f).resolve() if os.path.isdir(f) else pathlib.Path(f).resolve().parent for f in a.folders]
    builds, refused, files = {}, [], answer_files(a.folders)
    for path, folder in files:
        name = path.relative_to(folder.resolve()).as_posix()
        records, why = read_answers(path, panel)
        if why is None and not records and path.parent.name not in panel["seats"]:
            why = "it is empty and does not say whose it is (put it in a folder named like its seat)"
        if why:
            refused.append((name, why))
            print(f"refused: {name}: {why}", file=sys.stderr)
            continue
        run, notes = path.parent, []
        for r in records:
            r["_run"] = run
        fill(records, run, notes)
        build = str(records[0]["who"]["build"]) if records else None
        hat, model = (records[0]["who"]["hat"], records[0]["who"]["model"]) if records else (run.name, None)
        builds.setdefault(build, []).append(((hat, model), run, records, notes))
    empty = builds.pop(None, [])
    if a.build:
        builds = {b: v for b, v in builds.items() if b == a.build}
    if not builds:
        print("no answers to merge" + (f" for build {a.build}" if a.build else "") + (f": {len(files)} files, {len(refused)} refused" if files else ": no findings*.json found"), file=sys.stderr)
        return 66
    os.makedirs(a.out, exist_ok=True)
    for build in sorted(builds, key=build_order):
        runs = builds[build] + (empty if len(builds) == 1 else [])
        faults = write(build, [r for x in runs for r in x[2]], refused, [n for x in runs for n in x[3]], [x[:3] for x in runs], panel, a, top, island)
        print(f"build {build}: {plural(len(runs), 'answer file')}, {plural(len(faults), 'fault')}, {sum(f.band == 1 for f in faults)} in band 1: {os.path.join(a.out, page_name(build))}")
    return 1 if refused else 0


if __name__ == "__main__":
    sys.exit(main())
