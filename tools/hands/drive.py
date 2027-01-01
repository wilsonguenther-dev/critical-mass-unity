#!/usr/bin/env python3
"""drive.py: plays the game one short step at a time and gives back one picture. How to use it: PLAY-ME.md.

It is for a player who is told nothing, so it says nothing about the game: no clock, no numbers, no hint. What the game wrote down
(truth.jsonl) goes to play.py's own run folder, for those who read it afterwards. Python standard library only.
"""
import argparse
import difflib
import fcntl
import pathlib
import re
import shutil
import sys
import time

import play

PICTURES = play.HOME / "pictures"
MOUSE = {"left-button": "lmb", "right-button": "rmb", "middle-button": "mmb"}
KEYS = set("abcdefghijklmnopqrstuvwxyz0123456789") | {f"f{i}" for i in range(3, 13)} | set(
    "space enter esc tab shift ctrl alt backspace up down left right comma dot slash minus equals".split())
WALK = set("w a s d up down left right shift".split())   # held on from one step to the next
LET_GO = 0.05
LONGEST, FURTHEST = 20, 4000
WIDE, HIGH = 960, 540
HELP = """Write it like one of these, with your own name first:
  python3 drive.py NAME start
  python3 drive.py NAME hold w 1.5
  python3 drive.py NAME hold w+shift 1.5 mouse 300 0
  python3 drive.py NAME hold mouse 300 0 0.5
  python3 drive.py NAME hold nothing 1
  python3 drive.py NAME click 480 270
  python3 drive.py NAME look
  python3 drive.py NAME end"""


class No(Exception):
    """What was written cannot be done. Nothing has happened in the game."""


def number(text, low, high, what):
    try:
        n = float(text)
    except ValueError:
        raise No(f"'{text}' should be a number: {what}.")
    if not low <= n <= high:
        raise No(f"{what[0].upper() + what[1:]} must be from {low:g} to {high:g}, not {text}.")
    return n


def keys_of(text):
    out = []
    for k in text.lower().split("+"):
        if k in MOUSE:
            out.append(MOUSE[k])
        elif k in KEYS:
            out.append(k)
        elif k in ("f1", "f2"):
            raise No(f"The key {k} is not for playing. Any other key is fine.")
        else:
            near = difflib.get_close_matches(k, [*KEYS, *MOUSE], 1, 0.6)
            raise No(f"There is no key called '{k}'." + (f" Did you mean '{near[0]}'?" if near else "") + " Join keys with +, like w+shift.")
    return out


def line_of(words):
    """The words of 'hold' and 'click' as play.py's list, and how long it lasts."""
    what, rest = words[0], list(words[1:])
    if what == "click":
        if len(rest) != 2:
            raise No("click needs two numbers: how far from the left and how far from the top of the picture.")
        x, y = number(rest[0], 0, WIDE, "the place from the left"), number(rest[1], 0, HIGH, "the place from the top")
        return f"click:{x:g},{y:g} 0.8", 0.8
    keys, look, seconds = [], "", None
    if rest and rest[0].lower() == "nothing":
        rest.pop(0)
    elif rest and rest[0].lower() != "mouse":
        keys = keys_of(rest.pop(0))
    while rest:
        if rest[0].lower() == "mouse":
            if len(rest) < 3:
                raise No("mouse needs two numbers: how far to the right and how far down (negative: left, up).")
            look = f"look:{number(rest[1], -FURTHEST, FURTHEST, 'the way to the right'):g},{number(rest[2], -FURTHEST, FURTHEST, 'the way down'):g}"
            rest = rest[3:]
        elif seconds is None:
            seconds = number(rest.pop(0), 0.05, LONGEST, "the seconds")
        else:
            raise No(f"I do not understand '{rest[0]}'.")
    if seconds is None:
        raise No(f"Say for how many seconds, from 0.05 to {LONGEST}.")
    return " ".join(w for w in [*keys, look, f"{seconds:g}"] if w), seconds


def pressed(line):
    """The keys and buttons of a list of one piece that are not for walking."""
    out = set()
    for w in line.split()[:-1]:
        if w.startswith("click:"):
            out.add("lmb")
        elif ":" not in w and w not in WALK:
            out.add(w)
    return out


def anew(line, last):
    """A key that the last step held is still down. Pressed again, it is let go first, or the game would see one long press; walking goes on."""
    if not pressed(line) & pressed(last):
        return line, 0
    on = [w for w in line.split()[:-1] if w in WALK]
    return " ".join([*on, f"{LET_GO:g}"]) + "; " + line, LET_GO


def session():
    return play.load() if play.SESSION.exists() else None


def picture(s, answer, name):
    """The last picture of the step, under a name that says nothing."""
    last = pathlib.Path(s["out"]) / f"{answer['step']:06d}" / answer["pictures"][-1]["file"]
    folder = PICTURES / name
    folder.mkdir(parents=True, exist_ok=True)
    taken = [int(p.stem) for p in folder.glob("*.jpg") if p.stem.isdigit()]
    to = folder / f"{max(taken, default=0) + 1:04d}.jpg"
    shutil.copyfile(last, to)
    return to


def step(s, text, seconds, line=""):
    n = s["step"] + 1
    answer = play.fetch(s, n, text.encode(), seconds)
    s["step"] = n
    if line and not answer.get("problem"):
        s["line"] = line
    play.save(s)
    if answer.get("problem"):
        raise No("The game did not take that. Nothing has happened.")
    return answer


def start(name, extra):
    args = ["--name", f"{name}-{time.strftime('%Y%m%d-%H%M%S')}", "--who", name]
    o = argparse.Namespace(editor=True, app=None, fake=False, host=play.HOST, here=False, project="~/cm-remote/hands-project", quality="Medium",
                           flags=None, wait=300, name=args[1], out=None, who=name, fresh=True)
    for k, v in extra.items():
        setattr(o, k, v)
    real, sys.stdout = sys.stdout, open("/dev/null", "w")   # what play.py prints is for its own users
    try:
        play.start(o)
    finally:
        sys.stdout.close()
        sys.stdout = real
    return step(session(), "step\nshots 0\nwide 960\ndo 3\n", 3)   # the first page takes no click in its first moments


def run(argv, extra):
    if len(argv) < 2 or argv[0].startswith("-"):
        raise No(HELP)
    name, what, words = argv[0], argv[1].lower(), [argv[1].lower(), *argv[2:]]
    if not re.fullmatch(r"[A-Za-z0-9_-]{2,30}", name) or name.lower() in ("start", "hold", "click", "look", "end"):
        raise No("Your own name comes first: 2 to 30 letters, digits, - or _.\n" + HELP)
    if what not in ("start", "hold", "click", "look", "end"):
        raise No(f"I do not know '{argv[1]}'.\n" + HELP)
    if what in ("start", "look", "end") and len(words) > 1:
        raise No(f"'{what}' takes nothing after it.")
    line, seconds = line_of(words) if what in ("hold", "click") else ("", 0)
    s = session()
    if s and s.get("who") != name:
        raise No(f"{s.get('who') or 'Somebody else'} is playing now. Please try again later.")
    if what == "start":
        if s:
            raise No("You are playing already. 'look' shows where you are, 'end' stops.")
        answer = start(name, extra)
        return f"{picture(session(), answer, name)}"
    if not s:
        raise No(f"No game is running. Begin with: python3 drive.py {name} start")
    if what == "end":
        real, sys.stdout = sys.stdout, open("/dev/null", "w")
        try:
            play.end(None)
        finally:
            sys.stdout.close()
            sys.stdout = real
        return "Ended. Thank you for playing."
    if what == "look":
        return str(picture(s, step(s, "look\nwide 960\n", 0), name))
    todo, more = anew(line, s.get("line", ""))
    return str(picture(s, step(s, "step\nshots 0\nwide 960\ndo " + todo + "\n", seconds + more, line), name))


def main(argv=None, **extra):
    play.HOME.mkdir(parents=True, exist_ok=True)
    with open(play.HOME / "drive.busy", "w") as busy:
        try:
            fcntl.flock(busy, fcntl.LOCK_EX | fcntl.LOCK_NB)
        except OSError:
            print("The last command is still going. One at a time, please.")
            return 1
        try:
            print(run(list(sys.argv[1:] if argv is None else argv), extra))
            return 0
        except No as e:
            print(e)
        except play.Trouble as e:
            with open(play.HOME / "drive-trouble.log", "a") as log:
                log.write(f"{time.strftime('%F %T')} {argv or sys.argv[1:]}: {e}\n")
            print("Somebody else is playing now. Please try again later." if "somebody else" in str(e)
                  else "The game is not there just now. Nothing was lost; please tell the person who asked you to play.")
        return 1


if __name__ == "__main__":
    sys.exit(main())
