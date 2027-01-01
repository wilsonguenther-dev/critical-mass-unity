#!/usr/bin/env python3
"""python3 tools/hands/test_drive.py: drive.py (the newcomers' command) against the stand-in game on this computer."""
import contextlib
import io
import os
import pathlib
import re
import sys
import tempfile
import unittest

T = tempfile.TemporaryDirectory(dir="/tmp", prefix="cmd")
os.environ["CM_HANDS_HOME"] = T.name
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import drive  # noqa: E402
import play  # noqa: E402


def say(*words):
    out, err = io.StringIO(), io.StringIO()
    with contextlib.redirect_stdout(out), contextlib.redirect_stderr(err):
        code = drive.main(list(words), editor=False, fake=True, host=None, here=True)
    return code, out.getvalue().strip(), err.getvalue()


class Drive(unittest.TestCase):
    def setUp(self):
        code, self.first, err = say("anna", "start")
        self.assertEqual((code, err), (0, ""), self.first)

    def tearDown(self):
        if play.SESSION.exists():
            say("anna", "end")

    def test_the_answer_is_one_picture_and_nothing_else(self):
        for words in (["hold", "w", "1"], ["hold", "w+shift", "1", "mouse", "300", "0"], ["hold", "mouse", "-20", "5", "0.5"], ["hold", "nothing", "1"],
                      ["hold", "left-button", "0.2"], ["hold", "up+left", "0.5"], ["click", "480", "270"], ["look"]):
            code, text, err = say("anna", *words)
            self.assertEqual((code, err), (0, ""), words)
            self.assertRegex(text, r"^/\S+/pictures/anna/\d{4}\.jpg$")
            self.assertTrue(pathlib.Path(text).stat().st_size > 0)
            self.assertEqual([p.suffix for p in pathlib.Path(text).parent.iterdir() if p.suffix != ".jpg"], [], "nothing lies beside the pictures")

    def test_a_mistake_gets_a_friendly_line_and_changes_nothing(self):
        was = play.load()["step"]
        for words, hint in ((["hold", "w"], "how many seconds"), (["hold", "spce", "1"], "did you mean 'space'"), (["hold", "w", "99"], "from 0.05 to 20"),
                            (["hold", "w", "1", "mouse", "5"], "two numbers"), (["click", "480"], "two numbers"), (["click", "2000", "10"], "from 0 to 960"),
                            (["jump"], "do not know"), (["hold", "w", "one"], "should be a number"), (["hold", "f1", "1"], "not for playing"), ([], "like one of these"),
                            (["end", "now"], "nothing after it"), (["hold", "w", "1", "s"], "do not understand"), (["hold", "nan", "1"], "no key")):
            code, text, err = say("anna", *words)
            self.assertEqual((code, err), (1, ""), words)
            self.assertIn(hint.lower(), text.lower(), words)
            self.assertNotIn("Traceback", text)
        self.assertEqual(play.load()["step"], was)
        self.assertEqual(say("anna", "hold", "w", "0.2")[0], 0)

    def test_a_key_held_by_the_last_step_is_pressed_again_and_walking_goes_on(self):
        sent, real = [], play.fetch
        play.fetch = lambda s, n, text, seconds: sent.append(text.decode()) or real(s, n, text, seconds)
        self.addCleanup(setattr, play, "fetch", real)
        todo = lambda: re.findall(r"(?m)^do (.*)$", sent[-1])[0]
        for words, want in ((["hold", "m", "0.3"], "m 0.3"), (["hold", "m", "0.3"], "0.05; m 0.3"), (["hold", "w+m", "1"], "w 0.05; w m 1"), (["hold", "w+shift", "1"], "w shift 1"),
                            (["hold", "w+shift", "1"], "w shift 1"), (["hold", "left-button", "0.2"], "lmb 0.2"), (["click", "10", "20"], "0.05; click:10,20 0.8"),
                            (["hold", "w+left-button", "1", "mouse", "5", "0"], "w 0.05; w lmb look:5,0 1"), (["hold", "nothing", "1"], "1"), (["hold", "left-button", "1"], "lmb 1")):
            self.assertEqual(say("anna", *words)[0], 0, words)
            self.assertEqual(todo(), want, words)
        say("anna", "hold", "m", "0.3")
        say("anna", "look")
        say("anna", "hold", "m", "0.3")
        self.assertEqual(todo(), "0.05; m 0.3", "a look between lets nothing go")

    def test_only_one_plays(self):
        for words in (["start"], ["hold", "w", "1"], ["end"]):
            code, text, _ = say("ben", *words)
            self.assertEqual(code, 1)
            self.assertIn("anna is playing now", text)
        self.assertIn("playing already", say("anna", "start")[1])

    def test_what_the_game_wrote_down_is_not_shown(self):
        say("anna", "hold", "w", "1")
        out = play.load()["out"]
        code, text, _ = say("anna", "end")
        self.assertEqual((code, text), (0, "Ended. Thank you for playing."))
        self.assertTrue((pathlib.Path(out) / "truth.jsonl").exists(), "it is kept for us")
        self.assertFalse(list((pathlib.Path(T.name) / "pictures").rglob("*.jsonl")))
        self.assertIn("No game is running", say("anna", "look")[1])

    def test_every_command_on_the_page_works(self):
        page = (pathlib.Path(drive.__file__).parent / "PLAY-ME.md").read_text()
        lines = re.findall(r"drive\.py NAME (hold[^\n]*|click[^\n]*|look)\n", page)
        self.assertGreater(len(lines), 8)
        for line in lines:
            code, text, _ = say("anna", *line.split())
            self.assertEqual(code, 0, f"{line}: {text}")
        for key in set(re.findall(r"`([a-z0-9-]+)`", page.split("Keys:")[1].split("Join")[0])):
            drive.keys_of(key)


if __name__ == "__main__":
    unittest.main()
