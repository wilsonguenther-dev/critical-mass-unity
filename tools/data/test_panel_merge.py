#!/usr/bin/env python3
"""python3 tools/data/test_panel_merge.py : the panel merge, with made-up seats and made-up answers."""
import contextlib, io, json, os, pathlib, struct, sys, tempfile, unittest, zlib

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import panel_merge as p

SEATS = [("new-a", "newcomer", "small"), ("new-b", "newcomer", "middle"), ("new-c", "newcomer", "large"), ("dullest", "player", "any"), ("looker", "player", "any"), ("artist", "dev", "any"), ("level", "dev", "any"), ("planner", "dev", "any")]
KINDS = [("goal-unclear", "learn", 12, True), ("lost-way", "learn", 12, False), ("next-step-unclear", "learn", 12, False), ("word-unreadable", "learn", 0, False), ("dull-win", "fair", 0, True), ("stuck", "bug", 3, False),
         ("body-missing", "bug", 3, False), ("art-broken", "craft", 3, False), ("bored", "fun", 12, True), ("good-moment", "good", 12, True), ("could-not-try", "note", 0, True)]
S = lambda *more: {"type": ["string", "null"], **({"enum": [*more, None]} if more else {})}
N = {"type": ["number", "null"]}
PANEL = {
    "hats": [{"id": i, "name": i.replace("-", " ").title(), "group": g, "model": m, "modelId": "model-" + m, "countsAsFinder": i != "planner"} for i, g, m in SEATS],
    "faultKinds": [{"key": k, "group": g, "label": k.replace("-", " "), "radius_u": r, "anywhere": e, "whoFixes": {"craft": "art director", "learn": "interface"}.get(g, "gameplay engineer")} for k, g, r, e in KINDS],
    "areas": [{"code": "R", "name": "the hill"}, {"code": "A", "name": "Azure base"}],
    "ranking": {"severity": {"stops-play": 8, "confuses": 4, "ugly-at-play-height": 2, "ugly-close-up-only": 1}, "formula": "score", "testerWeight": "w", "sureFactor": "c", "agreement": "a", "bands": "b",
                "columns": ["Rank", "Band", "Score", "Fault key", "Kind", "Where", "What", "Expected", "How bad", "Found by", "Newcomers", "Sure", "Since build", "Picture", "Show it", "Who fixes", "Producer"]},
    "answerForm": {"type": "object", "required": ["id", "who", "recordType", "kind", "subject", "key", "place", "what", "expected", "howBad", "sure", "picture"], "properties": {
        "id": {"type": "string"}, "who": {"type": "object", "required": ["hat", "model", "build"], "properties": {"hat": {"type": "string"}, "model": {"type": "string"}, "build": {"type": "string"}}},
        "recordType": {"enum": ["fault", "good", "could-not-try", "plan-risk"]}, "match": {"type": ["integer", "null"]}, "class": S(), "matchSecond": N,
        "place": {"type": "object", "required": ["placeSource"], "properties": {"screen": S("title", "match-hud"), "area": S("A", "R"), "x": N, "h": N, "z": N, "playLine": S(), "placeSource": {"enum": ["screen", "free-camera", "truth-at-second", "estimate", "everywhere"]}}},
        "kind": {"enum": [k[0] for k in KINDS]}, "subject": {"enum": ["me", "hill", "egg", "bridge", "wall", "score"]}, "key": {"type": "string"}, "what": {"type": "string"}, "expected": {"type": "string"},
        "howBad": {"enum": list(p.BAD)}, "sure": {"enum": [1, 2, 3]}, "picture": {"type": "array", "items": {"type": "string"}}, "since": S()}},
}


def rec(hat, kind, subject, what, x=None, z=None, screen=None, area=None, source=None, bad="confuses", sure=2, build="18", **more):
    source = source or ("screen" if screen else "free-camera" if x is not None else "estimate" if area else "everywhere")
    place = {"screen": screen, "area": area, "x": x, "h": None, "z": z, "placeSource": source}
    kinds = {"good-moment": "good", "could-not-try": "could-not-try"}
    return {"id": f"PP-{build}-{hat}-{abs(hash(what)) % 1000}", "who": {"hat": hat, "model": "model-" + dict((i, m) for i, _, m in SEATS)[hat], "build": build}, "recordType": kinds.get(kind, "fault"), "kind": kind,
            "subject": subject, "key": "k", "place": place, "what": what, "expected": "that it works", "howBad": bad, "sure": sure, "picture": [], **more}


def png(size=4):
    chunk = lambda k, d: struct.pack(">I", len(d)) + k + d + struct.pack(">I", zlib.crc32(k + d))
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", size, size, 8, 2, 0, 0, 0)) + chunk(b"IDAT", zlib.compress((b"\0" + b"\xd0\x30\x30" * size) * size)) + chunk(b"IEND", b"")


class Panel(unittest.TestCase):
    def setUp(self):
        t = tempfile.TemporaryDirectory()
        self.addCleanup(t.cleanup)
        self.top, self.out = pathlib.Path(t.name, "runs"), pathlib.Path(t.name, "out")
        self.top.mkdir()
        self.panel_file = pathlib.Path(t.name, "PLAYTEST-PANEL.json")
        self.panel_file.write_text(json.dumps(PANEL))
        self.panel = p.load_panel(self.panel_file)

    def file(self, hat, records):
        run = self.top / hat
        run.mkdir(exist_ok=True)
        (run / "findings.json").write_text(records if isinstance(records, str) else json.dumps(records))
        return run

    def merge(self, *more):
        said, wrong = io.StringIO(), io.StringIO()
        with contextlib.redirect_stdout(said), contextlib.redirect_stderr(wrong):
            code = p.main([str(self.top), "--panel", str(self.panel_file), "--out", str(self.out), *more])
        return code, wrong.getvalue()

    def page(self, end="html", build="18"):
        return (self.out / f"RANKED-{build}.{end}").read_text("utf-8")

    def ranked(self, *records):
        return p.ranked(list(records), self.panel)

    # ---- joining

    def test_the_same_fault_in_different_words_is_one(self):
        f = self.ranked(rec("new-a", "lost-way", "hill", "I have no idea where I should run now", 50, 40), rec("artist", "lost-way", "hill", "Nothing leads the eye to the centre", 58, 44),
                        rec("looker", "lost-way", "hill", "WHERE IS IT???", 60, 40))
        self.assertEqual([len(x.records) for x in f], [3])
        self.assertEqual(f[0].testers, ["new-a", "looker", "artist"])

    def test_two_faults_in_one_place_stay_two(self):
        f = self.ranked(rec("artist", "art-broken", "bridge", "The rail floats", 40, 30), rec("level", "stuck", "bridge", "I cannot walk on at the rail", 40, 30), rec("looker", "art-broken", "wall", "The wall is pink", 40, 30))
        self.assertEqual(len(f), 3)

    def test_the_radius_is_the_kinds_own_and_links_make_a_chain(self):
        at = lambda *xs: [rec("artist", "stuck", "wall", f"stuck at {x}", x, 10) for x in xs]
        self.assertEqual(len(self.ranked(*at(10, 13))), 1)
        self.assertEqual(len(self.ranked(*at(10, 13.1))), 2)
        self.assertEqual(len(self.ranked(*at(10, 16, 13))), 1, "the one between joins the two, whatever the order")

    def test_screens_areas_and_everywhere(self):
        w = lambda hat, **k: rec(hat, k.pop("kind", "word-unreadable"), "score", "too small", **k)
        self.assertEqual(len(self.ranked(w("new-a", screen="match-hud"), w("looker", screen="match-hud"), w("artist", screen="title"))), 2)
        self.assertEqual(len(self.ranked(w("new-a", kind="lost-way", area="R"), w("looker", kind="lost-way", area="R", x=50, z=40), w("artist", kind="lost-way", area="A"))), 2, "an area letter counts where one has no x and z")
        self.assertEqual(len(self.ranked(w("new-a", kind="lost-way", area="R", x=40, z=40), w("looker", kind="lost-way", area="R", x=60, z=40))), 2, "both have x and z: metres count, not the letter")
        e = lambda hat, c: rec(hat, "bored", "me", "dull", **{"class": c})
        self.assertEqual(len(self.ranked(e("new-a", "Healer"), e("looker", "Healer"))), 1)
        self.assertEqual(len(self.ranked(e("new-a", "Healer"), e("looker", "Miner"))), 2)
        self.assertEqual(len(self.ranked(e("new-a", "Healer"), e("looker", None))), 1)

    def test_two_builds_never_join(self):
        self.assertEqual(len(self.ranked(rec("new-a", "stuck", "wall", "a", 1, 1, build="18"), rec("new-a", "stuck", "wall", "a", 1, 1, build="19"))), 2)

    def test_near_names_are_shown_not_joined(self):
        f = self.ranked(rec("new-a", "lost-way", "hill", "where to?", 50, 40), rec("new-b", "next-step-unclear", "hill", "what now?", 52, 40), rec("new-c", "stuck", "hill", "cannot walk", 52, 40))
        self.assertEqual(len(f), 3)
        self.assertEqual([{x.kind["key"], y.kind["key"]} for x, y in p.maybe_same(f, self.panel)], [{"lost-way", "next-step-unclear"}])

    # ---- the formula, worked out by hand

    def test_score(self):
        one = lambda *r: self.ranked(*r)[0]
        self.assertEqual(one(rec("looker", "stuck", "wall", "a", 1, 1)).score, 4 * 1 * 1 * 1)
        self.assertEqual(one(rec("looker", "stuck", "wall", "a", 1, 1, sure=1)).score, 4 * 1 * 0.5)
        self.assertEqual(one(rec("new-a", "lost-way", "hill", "a", 1, 1)).score, 4 * 2, "a newcomer on learning")
        self.assertEqual(one(rec("artist", "art-broken", "wall", "a", 1, 1, bad="ugly-at-play-height")).score, 2 * 2, "the studio on craft")
        self.assertEqual(one(rec("dullest", "dull-win", "hill", "a"), rec("looker", "dull-win", "hill", "b")).score, 4 * (2 + 1), "fair")
        self.assertEqual(one(rec("new-a", "lost-way", "hill", "a", 1, 1, sure=1), rec("artist", "lost-way", "hill", "b", 1, 1, sure=3, bad="stops-play")).score, 8 * (2 + 1) * 1 * 1.5, "worst word, surest, both sorts")
        self.assertEqual(one(*[rec("new-a", "lost-way", "hill", str(i), 1, 1) for i in range(5)]).score, 8, "five times by one tester is one tester")
        self.assertEqual(one(rec("planner", "stuck", "wall", "a", 1, 1), rec("looker", "stuck", "wall", "b", 1, 1)).score, 4, "a seat that does not play does not count")

    def test_bands_and_order(self):
        band = lambda *r: self.ranked(*r)[0].band
        g = lambda hat, **k: rec(hat, "goal-unclear", "hill", hat, **k)
        self.assertEqual(band(g("new-a"), g("new-b")), 2)
        self.assertEqual(band(g("new-a"), g("new-b"), g("new-c")), 1)
        self.assertEqual(band(g("new-a"), g("looker"), g("artist")), 1)
        self.assertEqual(band(g("looker", bad="stops-play")), 1)
        self.assertEqual(band(g("looker", bad="stops-play", sure=1)), 2)
        f = self.ranked(rec("new-a", "lost-way", "egg", "high score, band 2", 90, 1), rec("new-b", "lost-way", "egg", "x", 90, 1), rec("looker", "stuck", "me", "band 1", 9, 9, bad="stops-play"),
                        rec("looker", "stuck", "wall", "later", 1, 1, since="17"), rec("looker", "stuck", "wall", "earlier", 30, 1, since="9"), rec("looker", "stuck", "wall", "unknown", 60, 1))
        self.assertEqual([x.best["what"] for x in f][0], "band 1")
        self.assertEqual([x.best["what"] for x in f][2:], ["earlier", "later", "unknown"])

    # ---- refusing

    def test_a_broken_file_is_refused_with_a_line_that_says_why(self):
        ok = rec("looker", "stuck", "wall", "fine", 1, 1)
        def without(k): return {a: b for a, b in ok.items() if a != k}
        for name, text, say in (("cut", json.dumps([ok])[:-20], "not JSON: line 1"), ("dict", {"a": 1}, "must be a list"), ("missing", [ok, without("howBad")], "record 2 (" + ok["id"] + "): howBad is missing"),
                                ("kind", [{**ok, "kind": "stuck-wall"}], 'kind "stuck-wall" is not on the list (did you mean stuck?)'), ("sure", [{**ok, "sure": True}], "sure"), ("text", ["hello"], "must be object"),
                                ("seat", [{**ok, "who": {**ok["who"], "hat": "nobody"}}], "not a seat"), ("place", [rec("looker", "stuck", "wall", "x")], "needs a place"), ("half", [rec("looker", "stuck", "wall", "x", 1, None)], "only one of x and z"),
                                ("type", [{**ok, "recordType": "good"}], "does not go with"), ("two", [ok, rec("artist", "stuck", "wall", "x", 1, 1)], "more than one seat")):
            path = self.file(name, text) / "findings.json"
            records, why = p.read_answers(path, self.panel)
            self.assertIsNone(records, name)
            self.assertIn(say, why, name)
            self.assertNotIn("\n", why)

    def test_a_seat_it_does_not_know_gets_the_names_it_knows(self):
        seats = {i: {"name": n} for i, n in (("newcomer-student", "Student, 20"), ("newcomer-parent", "Parent"), ("newcomer-12", "Twelve years old"), ("speed", "Speed player"))}
        for wrong, meant in (("student", "newcomer-student"), ("Newcomer Parent", "newcomer-parent"), ("newcomer_12", "newcomer-12"), ("12", "newcomer-12"), ("Twelve years old", "newcomer-12"),
                             ("newcomer-studnet", "newcomer-student"), ("newcomer", None), ("zzz", None)):
            self.assertEqual(p.no_seat(wrong, seats), f'who.hat "{wrong}" is not a seat of the panel' + (f" (did you mean {meant}?)" if meant else ""))
        ok = rec("looker", "stuck", "wall", "fine", 1, 1)
        bad = {**ok, "who": {**ok["who"], "hat": "the-looker"}}
        why = p.read_answers(self.file("seats", [bad] * 6) / "findings.json", self.panel)[1]
        self.assertIn("(did you mean looker?)", why)
        self.assertTrue(why.endswith("The seats of this panel are: " + ", ".join(self.panel["seats"])), why)
        self.assertEqual(why.count("The seats of this panel are"), 1, "said once, however many records")

    def test_one_broken_file_does_not_hide_and_does_not_stop_the_rest(self):
        self.file("looker", [rec("looker", "stuck", "wall", "stuck at the wall", 1, 1)])
        self.file("artist", "[{")
        code, said = self.merge()
        self.assertEqual(code, 1)
        self.assertIn("refused: artist/findings.json", said)
        for end in ("html", "md"):
            self.assertIn("stuck at the wall", self.page(end))
            self.assertIn("artist/findings.json", self.page(end))

    def test_nothing_to_merge(self):
        self.assertEqual(self.merge()[0], 66)
        self.assertFalse(self.out.exists())

    # ---- places from the truth file

    def test_a_newcomers_second_becomes_a_place(self):
        run = self.file("new-a", [rec("new-a", "lost-way", "hill", "where?", source="truth-at-second", match=2, matchSecond=30), rec("new-a", "stuck", "me", "no such match", source="truth-at-second", match=7, matchSecond=30)])
        world = '{"k":"world","t":0}\n'
        s = lambda clock, x: json.dumps({"k": "sample", "clock": clock, "me": {"id": 1}, "fighters": [[0, "Miner", "Azure", 99, 99], [1, "Warrior", "Azure", x, 20]]}, separators=(",", ":")) + "\n"
        (run / "truth.jsonl").write_text(world + s(0, 1) + s(30, 2) + world + s(0, 3) + s(29.9, 4) + s(31, 5) + '{"k":"sample","clock"')
        self.file("artist", [rec("artist", "lost-way", "hill", "no sign", 10, 22)])
        self.assertEqual(self.merge()[0], 0)
        records = json.loads((run / "findings.json").read_text())
        p.fill(records, run, [])
        self.assertEqual((records[0]["place"]["x"], records[0]["place"]["z"]), (4, 20), "the second match, the nearest sample, his own fighter")
        rows = [l for l in self.page("md").splitlines() if l.startswith("| lost-way") or " lost-way / " in l]
        self.assertEqual(len(rows), 1)
        self.assertIn("2: artist/any, new-a/small", rows[0])
        self.assertIn("no place found for match 7, second 30", self.page())

    # ---- the page

    def test_page_pictures_and_words(self):
        run = self.file("looker", [rec("looker", "stuck", "wall", "<b>stuck</b> & fast", 20, 30, picture=["shots/gone.jpg", "shots/a.png", "../../secret.png"]), rec("looker", "good-moment", "egg", "the egg cracked", 56, 8), rec("looker", "could-not-try", "me", "no controller here")])
        (run / "shots").mkdir()
        (run / "shots/a.png").write_bytes(png())
        (self.top.parent / "secret.png").write_bytes(png(5))
        self.assertEqual(self.merge()[0], 0)
        text, md = self.page(), self.page("md")
        self.assertIn("&lt;b&gt;stuck&lt;/b&gt; &amp; fast", text)
        self.assertNotIn("<b>stuck</b>", text)
        self.assertEqual(text.count("data:image/png;base64,"), 1)
        self.assertIn("shots/a.png", md)
        self.assertIn("the egg cracked", md.split("## Do not break")[1])
        self.assertIn("no controller here", text)
        self.assertEqual(self.merge("--max-mb", "0")[0], 0)
        self.assertIn('src="../runs/looker/shots/a.png"', self.page())

    def test_a_picture_outside_the_folders_or_no_picture_is_not_shown(self):
        self.file("looker", [rec("looker", "stuck", "wall", "a", 20, 30, picture=["../../secret.png", "notes.png"])])
        (self.top.parent / "secret.png").write_bytes(png())
        (self.top / "looker/notes.png").write_text("not a picture")
        self.assertEqual(self.merge()[0], 0)
        self.assertNotIn("<img", self.page())

    def test_scorecard_by_seat(self):
        run = self.file("new-a", [rec("new-a", "goal-unclear", "hill", "what wins?")])
        (run / "scorecard.md").write_text("# mine\n| Build | View | Match | Class | 1 Goal (s) | 2 Job (s) | 3 Decisions | 4 Longest dead (s) | 5 Not understood | 6 Outs not seen coming | 7 Lead changes seen | 8 Hints | 9 Enjoyed | 10 Fourth match (1 or 0) |\n"
                                          + "|---" * 14 + "|\n| 18 | top-down | 1 | Farmer | 1:10 | 40 s | 41 | 9 | 3 | 0 | 1 | 1 | 2 | yes |\n| 18 | | 2 | Warrior | 20 | 40 | | 12 | 0 | 0 | 0 | 0 | 0 | 0 |\n| | | 3 | | | | | | | | | | | |\nScore: 5 to 9\n")
        (run / "log.txt").write_text("m1 | clock 6:42 | 1:18 in | LOST | where now | a.jpg\nm1 | clock 6:00 | 2:00 in | WOULD-QUIT | dull | b.jpg\n")
        (run / "report.md").write_text("bla\nThe one thing I would fix first: show the hill.\n")
        rows = p.scorecards(run / "scorecard.md")
        self.assertEqual(len(rows), 2)
        m = p.marks(rows[0])
        self.assertEqual({k for k, (_, ok) in m.items() if not ok}, {1, 5}, "a Farmer may take 45 s for the job")
        self.assertEqual({k for k, (_, ok) in p.marks(rows[1]).items() if not ok}, {2, 4, 7, 9, 10})
        self.assertEqual(self.merge()[0], 0)
        text = self.page()
        for say in ("8 of 10</b>, a pass", "4 of 9", "show the hill.", "2:00"):
            self.assertIn(say, text)
        self.assertIn("| 18 | new-a | small | top-down | 1 | Farmer | 1:10 |", (self.out / "SCORECARDS-18.md").read_text())

    def test_every_build_gets_its_own_page(self):
        self.file("looker", [rec("looker", "stuck", "wall", "a", 1, 1)])
        self.file("artist", [rec("artist", "stuck", "wall", "b", 1, 1, build="19")])
        self.assertEqual(self.merge()[0], 0)
        self.assertEqual(sorted(x.name for x in self.out.glob("RANKED*.html")), ["RANKED-18.html", "RANKED-19.html"])
        self.assertNotIn("No picture.</p></div></div><div", self.page())


if __name__ == "__main__":
    unittest.main()
