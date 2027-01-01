#!/usr/bin/env python3
"""The shard checks must be able to fail: a fixture in no shard, in two, a stale name, a lost test, a test run twice."""
import os, sys, tempfile, unittest
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import editmode_shards as e

NONE = frozenset()
FX = {"N.ATests": [("One", 1, NONE), ("Two", 2, NONE), ("Long", 1, {"Slow"})], "N.BTests": [("One", 1, NONE)], "N.CTests": [("One", 1, NONE)],
      "N.DSoak": [("One", 2, {"Slow"})]}
SPLIT = [["N.ATests"], ["N.BTests"], []]


def xml(path, full, cases):
    os.makedirs(os.path.dirname(path))
    body = "".join(f'<test-case fullname="{f}.{t}" classname="{f}" result="Passed" duration="1"/>' for f, t in cases)
    with open(path, "w") as fh:
        fh.write(f'<test-run><test-suite type="TestSuite" testcasecount="{full}">{body}</test-suite></test-run>')


class Shards(unittest.TestCase):
    def verify(self, *shards, full=8, split=SPLIT):
        with tempfile.TemporaryDirectory() as d:
            for i, cases in enumerate(shards):
                xml(os.path.join(d, f"s{i}", "r.xml"), full, cases)
            return e.verify(split, FX, d, e.DEFAULT_CATEGORY)[0]

    A = [("N.ATests", "One"), ("N.ATests", "Two(1)"), ("N.ATests", "Two(2)")]
    B = [("N.BTests", "One")]
    C = [("N.CTests", "One")]

    def test_a_good_split_passes(self):
        self.assertEqual([], e.check(SPLIT, FX))
        self.assertEqual([], self.verify(self.A, self.B, self.C))

    def test_listed_twice_or_stale_fails(self):
        self.assertTrue(e.check([["N.ATests"], ["N.ATests"], []], FX))
        self.assertTrue(e.check([["N.Gone"], ["N.BTests"], []], FX))

    def test_a_name_that_matches_two_filters_fails(self):
        fx = dict(FX, **{"N.BTestsMore": [("One", 1, NONE)]})
        self.assertEqual(2, sum(e.matches(e.filter_of([["N.BTestsMore"], ["N.BTest"], []], i), "N.BTestsMore.One") for i in range(3)))
        self.assertTrue(e.check([["N.BTestsMore"], ["N.BTest"], []], fx))

    def test_a_missing_shard_a_lost_test_and_a_double_run_fail(self):
        self.assertTrue(self.verify(self.A, self.B))
        self.assertTrue(self.verify(self.A[:2], self.B, self.C))
        self.assertTrue(self.verify(self.A, self.B, []))
        self.assertTrue(self.verify(self.A, self.B, self.C + self.B))
        self.assertTrue(self.verify(self.A, self.B, self.C, full=9))

    def test_the_crowd_parts_are_judged_as_one_sum(self):
        line = "[crowd part] {0}/2 minutes 30 stuck {1} 0.5 trembling 9 0.5 kaiju {2} 0.1"
        self.assertEqual([], e.crowd([line.format(1, 20.5, 1), line.format(2, 5, 2)])[0])   # one part over, the sum is not
        self.assertTrue(e.crowd([line.format(1, 20, 1), line.format(2, 11, 2)])[0])
        self.assertTrue(e.crowd([line.format(1, 5, 5), line.format(2, 5, 2)])[0])
        self.assertTrue(e.crowd([line.format(1, 5, 1)])[0])   # a part is missing
        self.assertTrue(e.crowd([""])[0])

    def test_an_inherited_test_counts_for_the_fixture_it_ran_in(self):
        with tempfile.TemporaryDirectory() as d:
            p = os.path.join(d, "r.xml")
            with open(p, "w") as fh:
                fh.write('<test-run><test-suite type="TestSuite" testcasecount="1"><test-suite type="TestFixture" fullname="N.Crowd1Tests(5)">'
                         '<test-case fullname="N.Crowd1Tests(5).One" classname="N.Crowd" result="Passed" duration="1"/></test-suite></test-suite></test-run>')
            self.assertEqual("N.Crowd1Tests", e.results(p)[2][0][1])

    def test_the_crowd_parts_are_read_from_the_logs(self):
        fx = {"N.CrowdSeen1Tests": [("One", 1, NONE)]}
        with tempfile.TemporaryDirectory() as d:
            xml(os.path.join(d, "s0", "r.xml"), 1, [("N.CrowdSeen1Tests", "One")])
            self.assertTrue(e.verify([[]], fx, d, e.DEFAULT_CATEGORY)[0])
            with open(os.path.join(d, "s0", "editmode.log"), "w") as fh:
                fh.write("[crowd part] 1/1 minutes 30 stuck 5 0.5 trembling 9 0.5 kaiju 1 0.1\n")
            self.assertEqual([], e.verify([[]], fx, d, e.DEFAULT_CATEGORY)[0])

    def test_the_workflow_must_run_every_shard_once(self):
        leg = "          - {{ mode: EditMode, shard: '{0}of2', n: {0} }}\n"
        self.assertEqual([], e.check_matrix(leg.format(1) + leg.format(2), 2))
        self.assertTrue(e.check_matrix(leg.format(1), 2))
        self.assertTrue(e.check_matrix(leg.format(1) * 2, 2))

    def test_the_source_scan_counts_cases_and_categories(self):
        c = {}
        e.parse('''namespace N { // [Test] in a comment
            [TestFixture] public sealed class Q : Base { string s = "[Test] {"; [Test] public void A() { if (x) { } } /* [Test] */
            [TestCase(1)] [TestCase(2, Category = "Slow")] public void B(int i) => Go(i);
            [Test, Category("Slow")] public void C([Values(1, 2)] int i) { } void Helper() { } } }''', c)
        self.assertEqual([("A", 1, set()), ("B", 1, {"Slow"}), ("B", 1, set()), ("C", None, {"Slow"})], c["N.Q"]["tests"])


if __name__ == "__main__":
    unittest.main()
