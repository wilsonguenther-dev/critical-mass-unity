#!/usr/bin/env python3
"""The results check must be able to fail, and no test of the graphics leg may wait for the end of a frame."""
import glob, os, re, subprocess, sys, tempfile, unittest
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import needs_results as n

PLAY = os.path.join(HERE, "..", "..", "Assets", "_Game", "Runtime.PlayTests")


def text(path):
    with open(path, encoding="utf-8") as fh:
        return fh.read()


class NeedsResults(unittest.TestCase):
    def run_on(self, **files):
        with tempfile.TemporaryDirectory() as d:
            for name, text in files.items():
                with open(os.path.join(d, name.replace("__", "-").replace("_xml", ".xml").replace("_txt", ".txt").replace("_log", ".log")), "w") as fh:
                    fh.write(text)
            env = {k: v for k, v in os.environ.items() if k != "GITHUB_STEP_SUMMARY"}
            r = subprocess.run([sys.executable, os.path.join(HERE, "needs_results.py"), d], capture_output=True, text=True, env=env)
            return r.returncode, r.stdout

    def test_a_finished_run_passes_even_with_failed_tests(self):
        self.assertEqual(0, self.run_on(playmode__results_xml='<test-run total="3" failed="1"/>')[0])

    def test_no_file_fails_and_names_the_last_test(self):
        code, out = self.run_on(**{"tests__started_txt": "20:17:50 N.A.One\n20:17:59 N.A.Two\n"})
        self.assertEqual(1, code)
        self.assertIn("::error", out)
        self.assertIn("N.A.Two", out)
        self.assertNotIn("N.A.One", out)

    def test_the_log_names_it_when_the_list_is_missing(self):
        self.assertIn("(number 2): N.A.Two", self.run_on(playmode_log="x\n[CM.Test] N.A.One\n[CM.Test] N.A.Two\nmore\n")[1])

    def test_nothing_at_all_half_a_file_and_no_tests_fail(self):
        self.assertIn("No test had started", self.run_on()[1])
        self.assertEqual(1, self.run_on(playmode__results_xml='<test-run total="3"><test-suite')[0])
        self.assertEqual(1, self.run_on(playmode__results_xml='<test-run total="0"/>')[0])
        self.assertIsNotNone(n.problem("/no/such/folder"))

    def test_the_graphics_leg_never_waits_for_the_end_of_a_frame(self):
        # a batch-mode Editor does not come back from it, and a test's Timeout is not looked at until it does
        files = [f for f in glob.glob(os.path.join(PLAY, "**", "*.cs"), recursive=True)
                 if 'Category("RequiresGpu")' in text(f)]
        self.assertGreater(len(files), 3, "the graphics tests were not found")
        for f in files:
            code = re.sub(r"//.*", "", text(f))
            self.assertNotRegex(code, r"new\s+WaitForEndOfFrame", os.path.basename(f))


if __name__ == "__main__":
    unittest.main()
