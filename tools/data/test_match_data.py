#!/usr/bin/env python3
"""python3 tools/data/test_match_data.py : the format and the formulas, on a small match made by hand."""
import os, subprocess, sys, tempfile, unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import match_data as d
import match_report as r


def record(events=(), flags=(), seconds=60, where=None, now=None, more=(), seed=1):
    """Two fighters of Azure (0, 1) and one of Crimson (11) on a small island. where(fighter, time) -> (x, z, load, marks)."""
    where = where or (lambda i, t: ((5, 5, "", ""), (6, 5, "", ""), (35, 5, "", ""))[(0, 1, 11).index(i)])
    now = now or (lambda t: (t, 0.0, "Azure"))
    rows = [(0, 0, l) for l in (["cm-match", "1"], ["head", "source", "headless"], ["head", "seed", str(seed)], ["head", "player", "0"], ["head", "doing", "None,ToHill,HoldHill"])]
    rows += [(0, 1, ["map", str(z), "1" * 40]) for z in range(12)] + [(0, 2, ["place", "hill", "20", "5", "4", "the hill"]), (0, 2, ["place", "bush", "38", "10", "2", "bush 1"])]
    rows += [(0, 3, ["who", "0.00", str(i), team, c, "in"]) for i, team, c in ((0, "Azure", "Warrior"), (1, "Azure", "Farmer"), (11, "Crimson", "Miner"))]
    for n in range(seconds * 4 + 1):
        t = n / 4
        rows.append((t, 5, ["pos", f"{t:.2f}"] + ["{},{},{},{},1,{},{}".format(i, *where(i, t)[:2], 0 if "x" in where(i, t)[3] else 100, *where(i, t)[2:]) for i in (0, 1, 11)]))
        if n % 4 == 0:
            a, c, hill = now(t)
            rows.append((t, 6, ["now", f"{t:.2f}", f"{t:g}", f"{a:g}", f"{c:g}", hill, "0", "0", "0", "Egg", "20", "1", "0"]))
    rows += [(t, 4, ["ev", f"{t:.2f}", k, str(a), str(b), str(x), str(z), str(v), ""]) for t, k, a, b, x, z, v in events]
    rows += [(t, 4, [str(f) for f in l]) for t, l in flags] + [(t, 4, [str(f) for f in l]) for t, l in more]
    rows.append((seconds, 9, ["end", f"{seconds:.2f}", "Azure", f"{now(seconds)[0]:g}", f"{now(seconds)[1]:g}", "whistle"]))
    rows.sort(key=lambda x: (x[0], x[1]))
    return "".join("\t".join(l) + "\n" for _, _, l in rows)


class Data(unittest.TestCase):
    def setUp(self):
        self.dir = tempfile.TemporaryDirectory()
        self.addCleanup(self.dir.cleanup)

    def match(self, name="match-1", **k):
        p = os.path.join(self.dir.name, name + ".tsv")
        with open(p, "w") as f:
            f.write(record(**k))
        return d.read(p)

    def test_reads_every_kind_and_passes_over_new_ones(self):
        m = self.match(events=[(3, "Hit", 11, 0, 6, 5, 12)], more=[(4, ["frame", "4.00", "16.7,40"]), (4, ["slow", "4.00", "40", "Sim", "9"]), (5, ["something-new", "5"])])
        self.assertEqual((len(m.events), len(m.frames), m.slow[0][2]), (1, 2, [("Sim", 9.0)]))
        self.assertEqual((m.seconds, m.player, len(m.rows), m.classes_at(0)[11]), (60, 0, 12, ("Crimson", "Miner")))

    def test_another_format_or_half_a_line(self):
        p = os.path.join(self.dir.name, "match-9.tsv")
        with open(p, "w") as f:
            f.write("cm-match\t2\n")
        self.assertRaises(ValueError, d.read, p)
        with open(p, "w") as f:
            f.write(record()[:-9])
        self.assertIsNone(d.read(p).end)

    def test_lead_changes(self):
        m = self.match(now=lambda t: (min(t, 20) + max(0, t - 50) * 3, max(0, min(t, 45) - 20), "Azure"))
        self.assertEqual([x for _, x in d.leads(m.now)], ["Azure", "Crimson", "Azure"])
        self.assertEqual(d.numbers(m)["lead changes"], 2)
        m = self.match(now=lambda t: (5 + t % 2 * 0.9, 5, "Contested"))
        self.assertEqual(d.leads(m.now), [], "less than a second is no lead")

    def test_is_it_still_open(self):
        # Azure has 100 points after 100 s, then only Crimson scores: level at 200, Crimson wins 140 to 100 at 240
        long = dict(seconds=240, now=lambda t: (min(t, 100), max(0, t - 100), "Azure"), more=[(0, ["head", "match-seconds", "240"])])
        m = self.match(**long)
        m.end = (m.end[0], "Crimson", *m.end[2:])
        self.assertEqual(d.late(m), {120: ("Azure", 80.0, True, 1, False), 90: ("Azure", 50.0, True, 1, False), 60: ("Azure", 20.0, True, 1, False)})
        n = d.numbers(m)
        self.assertEqual((n["gap, a minute left"], n["open, a minute left"], n["late lead changes"]), (20, 1, 1))
        self.assertIn("1:30", r.part_late([m]))
        far = self.match(seconds=240, now=lambda t: (t, 0, "Azure"), more=long["more"])
        self.assertEqual(d.late(far)[60], ("Azure", 180.0, False, 0, True))
        self.assertEqual(d.late(self.match()), {}, "the length of the match is not known")
        self.assertIsNone(d.numbers(self.match())["open, a minute left"])

    def test_excitement_is_the_formula(self):
        self.assertEqual([d.near(x) for x in (0, 6, 12, 18, 40)], [1, 1, 0.5, 0, 0])
        m = self.match(events=[(10, "Hit", 11, 1, 5 + 12, 5, 9), (20, "Hit", 11, 0, 35, 5, 9), (30, "Topple", 1, 0, 5, 5, -2), (40, "Hatch", -1, -1, 20, 1, 0), (50, "Ability", 0, -1, 5, 5, 1)])
        self.assertEqual(d.felt(m, 0), [(10, 0.5), (20, 2.0), (40, 6.0)], "near, own, refused, everywhere, an ability at nobody")
        line = dict(d.excitement(m, 0))
        self.assertAlmostEqual(line[10], 0.5)
        self.assertAlmostEqual(line[13], 0.25, 6)
        self.assertAlmostEqual(line[20], 2 + 0.5 * 0.5 ** (10 / 3), 6)

    def test_dead_stretches(self):
        self.assertEqual(d.dead_stretches([(5, 1), (14, 1), (20, 0.2), (30, 1)], 39), [(14, 30)])
        self.assertEqual(d.dead_stretches([], 12), [(0, 12)])

    def test_standing_still(self):
        def where(i, t):
            return (5 + (0 if t < 10 else (t - 10) * 2 if t < 15 else 10), 5, "", "x" if i == 1 else "")
        still = d.stills(self.match(where=where, seconds=30))
        self.assertEqual([(round(s), round(e)) for s, e, *_ in still[0]], [(0, 10), (15, 30)])
        self.assertNotIn(1, still, "who is knocked out does not stand")

    def test_fights(self):
        hits = [(t, "Hit", 11, 0, 10, 5, 9) for t in (10, 12, 15)] + [(16, "Death", 11, 0, 10, 5, 9)] + [(30, "Hit", 0, 11, 10, 5, 9)] + [(40, "Hit", 0, 11, 10, 5, 9), (41, "Hit", 0, 11, 30, 5, 9), (41.5, "Hit", 11, 0, 30, 5, 9)] \
            + [(50, "Hit", 0, 1, 5, 5, 1), (51, "Hit", 0, -2, 5, 5, 1)]
        fs = d.fights(self.match(events=hits))
        self.assertEqual([(f["from"], f["to"], f["hits"], d.ending(f)) for f in fs], [(10, 16, 3, "Azure came out ahead"), (41, 41.5, 2, "nobody was knocked out")])

    def test_nothing_near(self):
        m = self.match(where=lambda i, t: (5 if i != 11 else 35 if t < 30 else 10, 5, "b3" if i == 0 and t < 15 else "", ""))
        self.assertAlmostEqual(d.nothing_near(m, 0), 0.25, 2)

    def test_checks_and_their_length(self):
        m = self.match(flags=[(7, ["flag", "7.00", "stand-off", 0, 11, 5, 1, 5, "words"]), (9, ["over", "9.00", "stand-off", 0, 11, 4]), (8, ["flag", "8.00", "stand-off", 1, 11, 5, 1, 5, "words"]), (12, ["over", "12.00", "stand-off", 1, 11, 6])])
        self.assertEqual(d.spans(m, "stand-off"), [(5, 9, 0, 11), (6, 12, 1, 11)])
        self.assertEqual(d.union_seconds(d.spans(m, "stand-off")), 7)

    def test_used_and_visited(self):
        ms = [self.match(events=[(5, "Jump", 0, -1, 5, 5, 0), (6, "Terraform", 11, 3, 5, 5, -3)])]
        u = {w: (c, k, n) for w, c, k, n in d.used(ms)}
        self.assertEqual((u["Jump"], u["Miner: dig a hole"], u["Healer: heal"]), ((1, 1, 1), (1, 0, 0), (0, 0, 0)))
        self.assertEqual([(n, s) for n, s, _ in d.visited(ms)], [("the hill", 0), ("bush 1", 0)])

    def test_chance(self):
        self.assertLess(d.chance([1, 2, 3, 2, 1, 2] * 3, [9, 8, 9, 7, 9, 8] * 3, False), 0.01)
        self.assertGreater(d.chance([1, 9, 5, 3, 7], [2, 8, 5, 4, 6], False), 0.5)
        self.assertLess(d.chance([1, 20, 5, 40, 9, 70, 3, 30], [2, 21, 6, 41, 10, 71, 4, 31], True), 0.02, "a small difference that is there in every pair")
        self.assertEqual(d.chance([1, 2], [1, 2], True), 1.0)
        same = [d.numbers(self.match(name=f"match-{i}", seed=i)) for i in range(6)]
        self.assertFalse([x for x in d.compare(same, same, True) if x[4]])

    def test_frame_times_beside_the_record(self):
        self.match()
        with open(os.path.join(self.dir.name, "match-frames.csv"), "w") as f:
            f.write("frame,real_ms,match,tick,match_s,clock_speed,filming\n0,16.6,1,3,0.10,1,\n1,90.0,1,9,0.30,1,\n2,20,2,9,0.30,1,\n")
        self.assertEqual(d.load([self.dir.name])[0][0].frames, [(0.1, 16.6), (0.3, 90.0)])

    def test_the_pages(self):
        for n in range(5):
            self.match(name=f"match-{n}", seed=n, events=[(10 + n, "Hit", 11, 0, 10, 5, 9), (11 + n, "Death", 11, 0, 10, 5, 9)], more=[(4, ["frame", "4.00", "16.7,80"])])
        out = os.path.join(self.dir.name, "page.html")
        for args in ([self.dir.name], [os.path.join(self.dir.name, "match-1.tsv")], [self.dir.name, "--against", self.dir.name]):
            p = subprocess.run([sys.executable, r.__file__, *args, "--out", out], capture_output=True, text=True)
            self.assertEqual(p.returncode, 0, p.stderr)
            text = open(out, encoding="utf-8").read()
            self.assertNotIn("http://", text.replace("http://www.w3.org/2000/svg", ""))
            self.assertNotIn("https://", text)
            self.assertNotIn(self.dir.name, text, "no folder of somebody's computer")


if __name__ == "__main__":
    unittest.main()
