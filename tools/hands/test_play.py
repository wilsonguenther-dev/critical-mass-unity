#!/usr/bin/env python3
"""python3 tools/hands/test_play.py [HOST]: play.py against the stand-in game, on this computer or, with HOST, over ssh."""
import contextlib
import io
import json
import os
import pathlib
import sys
import tempfile
import time
import unittest

HOST = sys.argv.pop(1) if len(sys.argv) > 1 and not sys.argv[1].startswith("-") else None
T = tempfile.TemporaryDirectory(dir="/tmp", prefix="cmh")   # short: the ssh socket's path has a limit
os.environ["CM_HANDS_HOME"] = T.name
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import play  # noqa: E402


def call(*words):
    out, err = io.StringIO(), io.StringIO()
    with contextlib.redirect_stdout(out), contextlib.redirect_stderr(err):
        code = play.main(list(words))
    return code, out.getvalue(), err.getvalue()


class Play(unittest.TestCase):
    count = 0

    def setUp(self):
        Play.count += 1
        self.out = pathlib.Path(T.name) / f"out{Play.count}"
        where = ["--host", HOST] if HOST else ["--here"]
        code, text, err = call("start", "--fake", *where, "--out", str(self.out), "--name", f"test{os.getpid()}-{Play.count}", "--who", "the-test")
        self.assertEqual(code, 0, err)

    def tearDown(self):
        if play.SESSION.exists():
            call("end")

    def test_a_step_brings_its_pictures_and_a_sheet(self):
        code, text, err = call("do", "w 1; w+lmb 1")
        self.assertEqual(code, 0, err)
        self.assertIn("stands still", text)
        self.assertEqual(len([l for l in text.splitlines() if "/p0" in l]), 8)
        self.assertTrue((self.out / "000001/sheet.jpg").stat().st_size > 1000)

    def test_pictures_of_two_steps_with_one_name_stay_two(self):
        light, dark = (pathlib.Path(T.name) / d / "p01-0.25s.jpg" for d in ("light", "dark"))
        for f, grey in ((light, 250), (dark, 5)):
            f.parent.mkdir(exist_ok=True)
            row = bytes([grey]) * 48
            bmp = f.with_suffix(".bmp")
            bmp.write_bytes(b"BM" + play.struct.pack("<IHHI", 54 + 48 * 9, 0, 0, 54) + play.struct.pack("<IiiHHIIiiII", 40, 16, 9, 1, 24, 0, 48 * 9, 0, 0, 0, 0) + row * 9)
            play.subprocess.run(["sips", "-s", "format", "jpeg", str(bmp), "--out", str(f)], check=True, capture_output=True)
        out = pathlib.Path(T.name) / "two.jpg"
        play.join([light, dark], out)
        play.subprocess.run(["sips", "-s", "format", "bmp", str(out), "--out", str(out.with_suffix(".bmp"))], check=True, capture_output=True)
        w, h, rows = play.read_bmp(out.with_suffix(".bmp"))
        y = h - 20
        self.assertGreater(rows[y][240 * 3], 200)
        self.assertLess(rows[y][(480 + 4 + 240) * 3], 60)

    def test_a_second_run_with_one_name_gets_no_answer_of_the_first(self):
        call("do", "w 1")
        call("end")
        where = ["--host", HOST] if HOST else ["--here"]
        code, _, err = call("start", "--fake", *where, "--out", str(self.out), "--name", f"test{os.getpid()}-{Play.count}", "--who", "the-test")
        self.assertEqual(code, 0, err)
        _, text, err = call("do", "w 3")
        self.assertIn("played 3.00 s", text, err)

    def test_live_runs_on(self):
        self.assertIn("RUNNING ON", call("live", "w 1")[1])
        self.assertIn("stands still", call("do", "0.5")[1])

    def test_the_free_camera(self):
        self.assertEqual(call("still", "at:me from:1,2,3")[1].count(".jpg"), 1)
        self.assertEqual(call("turn-round", "at:kaiju radius:8")[1].count("/p0"), 8)
        self.assertEqual(call("look")[1].count(".jpg"), 1)

    def test_a_command_that_makes_no_sense_costs_nothing(self):
        code, _, err = call("do", "badkey 1")
        self.assertEqual(code, 1)
        self.assertIn("unknown key", err)
        self.assertEqual(call("do", "w 0.5")[0], 0)

    def test_the_player_never_gets_the_truth_before_the_end(self):
        call("do", "w 1")
        self.assertFalse(list(self.out.rglob("*.jsonl")))
        self.assertEqual(set(json.loads((self.out / "000001/answer.json").read_text())), {"step", "time", "played", "stands_still", "pictures"})
        self.assertEqual(call("end")[0], 0)
        self.assertTrue((self.out / "truth.jsonl").stat().st_size > 0)

    def test_a_game_that_dies_is_noticed(self):
        t = time.time()
        code, _, err = call("do", "crash 1")
        self.assertEqual(code, 1)
        self.assertIn("not running", err)
        self.assertLess(time.time() - t, 8)

    def test_code_is_for_the_editor_only(self):
        self.assertIn("only in the Editor", call("code", "return 1;")[2])

    def test_quit_in_the_games_own_menu(self):
        code, _, err = call("do", "closegame 1")
        self.assertEqual((code, "was closed" in err), (1, True))

    def test_one_driver_at_a_time(self):
        kept = play.SESSION.read_text()
        play.SESSION.unlink()
        where = ["--host", HOST] if HOST else ["--here"]
        code, _, err = call("start", "--fake", *where, "--name", "second")
        play.SESSION.write_text(kept)
        self.assertEqual(code, 1)
        self.assertIn("the-test", err)

    def change(self, **what):
        """The session as somebody else would have left it."""
        s = json.loads(play.SESSION.read_text())
        kept = dict(s)
        s.update(what)
        play.SESSION.write_text(json.dumps(s))
        self.addCleanup(lambda: play.SESSION.exists() and play.save(kept))
        return kept

    def test_a_step_never_goes_into_somebody_elses_game(self):
        for what in ({"checkout": "/somewhere/else"}, {"machine": "another-computer"}):
            kept = self.change(who="the-other-one", **what)
            before = sorted(p.name for p in pathlib.Path(kept["folder"]).iterdir()) if not HOST else None
            for words in (("do", "w 1"), ("live", "w 1"), ("look",), ("still",), ("code", "return 1;"), ("end",), ("start", "--fake", "--here")):
                code, _, err = call(*words)
                self.assertEqual(code, 1, words)
                self.assertIn("somebody else is playing: the-other-one", err)
                self.assertIn(next(iter(what.values())), err)
            self.assertEqual(call("status")[0], 0, "looking is free")
            if not HOST:
                self.assertEqual(before, sorted(p.name for p in pathlib.Path(kept["folder"]).iterdir()), "nothing reached that game")
            play.save(kept)
            self.assertEqual(call("do", "w 0.5")[0], 0, "the one who began it goes on")

    def test_a_name_keeps_two_players_of_one_checkout_apart(self):
        os.environ["CM_HANDS_WHO"] = "second-player"
        self.addCleanup(os.environ.pop, "CM_HANDS_WHO", None)
        self.assertIn("somebody else is playing: the-test", call("do", "w 1")[2])
        os.environ["CM_HANDS_WHO"] = "the-test"
        self.assertEqual(call("do", "w 0.5")[0], 0)

    def test_every_checkout_has_its_own_session(self):
        """Two copies of these files, one home folder, no CM_HANDS_HOME: two sessions, and the second finds no game to step into."""
        with tempfile.TemporaryDirectory(dir="/tmp", prefix="cmt") as t:
            here = pathlib.Path(__file__).resolve().parent
            env = {k: v for k, v in os.environ.items() if not k.startswith("CM_HANDS")} | {"HOME": t}

            def run(checkout, *words):
                r = play.subprocess.run([sys.executable, str(pathlib.Path(t) / checkout / "tools/hands/play.py"), *words], env=env, capture_output=True, text=True)
                return r.returncode, r.stdout, r.stderr

            for c in ("one", "two"):
                (pathlib.Path(t) / c / "tools/hands").mkdir(parents=True)
                for f in ("play.py", "fake_game.py"):
                    (pathlib.Path(t) / c / "tools/hands" / f).write_bytes((here / f).read_bytes())
            code, _, err = run("one", "start", "--fake", "--here", "--name", "first", "--who", "one")
            self.assertEqual(code, 0, err)
            try:
                code, _, err = run("two", "do", "w 1")
                self.assertEqual((code, "no game is being played from this checkout" in err), (1, True), err)
                code, _, err = run("two", "start", "--fake", "--here", "--name", "second")
                self.assertEqual((code, "somebody else is playing: one" in err), (1, True), err)   # the wheel is for the whole computer
                self.assertEqual(run("one", "do", "w 0.5")[0], 0)
            finally:
                self.assertEqual(run("one", "end")[0], 0)
            self.assertEqual(len(list(pathlib.Path(t, ".cm-hands").glob("*/runs/first/truth.jsonl"))), 1)

    def test_a_step_is_quick(self):
        call("do", "w 0.1")
        t = time.time()
        call("do", "w 0.1")
        took = time.time() - t
        print(f"\none step: {took:.2f} s", file=sys.stderr)
        self.assertLess(took, 3)


if __name__ == "__main__":
    try:
        unittest.main(verbosity=1)
    finally:
        pass
