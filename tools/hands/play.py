#!/usr/bin/env python3
"""play.py: play the game from a command line and look at pictures of it. Guide: tools/hands/README.md.

  play.py start --editor                 the game in the Unity Editor of the other Mac, from its title page
  play.py start --editor --here --project FOLDER   the same in an Editor on this computer
  play.py start --app PATH.app           a built player there (copied first); --fake: a stand-in, no game at all
  play.py do "w+lmb look:200,0 1.5; 0.5" hold keys and mouse for that many seconds, then everything stands still
  play.py live "w 3; tap:e"              the same, but the game runs on afterwards (the next "do" stops it again)
  play.py look                           one picture of this moment
  play.py still "at:kaiju from:6,4,6"    the free camera, while nothing moves
  play.py turn-round "at:me radius:4"    eight pictures all the way round
  play.py code "C#"                      one line of C# in the Editor while the game stands still (a switch, a number)
  play.py end                            stop, and bring the truth file over
  play.py sheet PICTURES... --out X.jpg  many pictures in one, with their times

Each prints the new pictures' paths. Python standard library only; pictures are joined with the Mac's own sips.
"""
import argparse
import hashlib
import io
import json
import os
import pathlib
import re
import shlex
import struct
import subprocess
import sys
import tarfile
import tempfile
import time

HERE = pathlib.Path(__file__).resolve().parent
ROOT = HERE.parent.parent
HOST = os.environ.get("CM_HANDS_HOST", "Wilsons-MacBook-Air.local")
# What all checkouts on this computer share: the ssh connections (their path has to be short) and the wheel of an Editor here.
SHARED = pathlib.Path(os.environ.get("CM_HANDS_HOME") or "~/.cm-hands").expanduser()
# The session and the pictures belong to this checkout: with one file for everybody a step of one player went into another player's game.
HOME = SHARED if os.environ.get("CM_HANDS_HOME") else SHARED / f"{ROOT.name[:40]}-{hashlib.sha256(str(ROOT).encode()).hexdigest()[:8]}"
SESSION = HOME / "session.json"
LOWEST_BATTERY = 20


class Trouble(Exception):
    """Something the caller must read; no traceback."""


# ---------------------------------------------------------------- the other Mac, or this one

class Box:
    """Runs shell lines on a host over one kept ssh connection; host None is this computer (the stand-in and the tests)."""

    def __init__(self, host):
        self.host = host
        SHARED.mkdir(parents=True, exist_ok=True)
        self.ssh = ["ssh", "-o", "BatchMode=yes", "-o", "ConnectTimeout=15", "-o", "ServerAliveInterval=20", "-o", "ForwardAgent=no",
                    "-o", "ForwardX11=no", "-o", "ClearAllForwardings=yes", "-o", "ControlMaster=auto", "-o", "ControlPersist=4h",
                    "-o", f"ControlPath={SHARED}/%C"]

    def run(self, script, data=b"", timeout=60):
        if self.host:
            cmd = self.ssh + [self.host, "exec /bin/bash -c " + shlex.quote(script)]
        else:
            cmd = ["/bin/bash", "-c", script]
        try:
            return subprocess.run(cmd, input=data, capture_output=True, timeout=timeout)
        except subprocess.TimeoutExpired:
            raise Trouble(f"no answer after {timeout:.0f} s")

    def need(self, script, data=b"", timeout=60):
        r = self.run(script, data, timeout)
        if r.returncode:
            raise Trouble((r.stderr or r.stdout).decode("utf-8", "replace").strip() or f"exit {r.returncode}")
        return r.stdout.decode("utf-8", "replace").strip()

    def copy(self, source, target, *more):
        where = f"{self.host}:{target}" if self.host else target
        e = ["-e", " ".join(map(shlex.quote, self.ssh))] if self.host else []
        subprocess.run(["rsync", "-a", *e, *more, str(source), where], check=True)


BATTERY = r'''b="$(pmset -g batt 2>/dev/null | sed -n 's/.*[[:space:]]\([0-9]*\)%; discharging.*/\1/p' | head -1)"
if [ -n "$b" ] && [ "$b" -le LOWEST ]; then echo "the battery is at $b percent and not charging: no more playing" >&2; exit 67; fi
'''.replace("LOWEST", str(LOWEST_BATTERY))

# One step: put the command there, wait for the answer, send the step's folder back. $1 folder, $2 step, $3 longest wait.
STEP = BATTERY + r'''cd "$1" || exit 66
if [ "$2" != 000000 ]; then cat > "cmd-$2.part" && mv "cmd-$2.part" "cmd-$2.txt"; fi
n=0
while [ ! -e "$2/answer.json" ]; do
  n=$((n+1))
  if [ $((n % 20)) -eq 0 ]; then
    if [ -e alive ] && ! kill -0 "$(cat alive)" 2>/dev/null; then echo "the game is not running any more" >&2; exit 70; fi
    if [ -e ../state ] && grep -q '^done' ../state; then echo "the game has ended: $(cat ../state)" >&2; exit 70; fi
    if [ $n -ge $(($3 * 20)) ]; then echo "the game did not answer within $3 s" >&2; exit 75; fi
  fi
  sleep 0.05
done
tar -cf - "$2"
'''


# ---------------------------------------------------------------- the session

def machine():
    """This computer's own name. Not the network's name for it, which can change while somebody plays."""
    try:
        r = subprocess.run(["scutil", "--get", "LocalHostName"], capture_output=True, text=True, timeout=5)
        name = r.stdout.strip()
    except (OSError, subprocess.TimeoutExpired):
        name = ""
    return name or os.uname().nodename.split(".")[0]


def whose(s):
    return f"{s.get('who') or 'somebody'}, run {s.get('name')}, from {s.get('checkout') or 'an unknown checkout'} on {s.get('machine') or 'an unknown computer'}"


def not_mine(s):
    """Was this session begun by somebody else: in another checkout, on another computer, or by another name than CM_HANDS_WHO? A session
    of before this was written down says nothing; only who names its folder with CM_HANDS_HOME can meet one."""
    me = os.environ.get("CM_HANDS_WHO")
    return ("checkout" in s and (s["checkout"] != str(ROOT) or s.get("machine") != machine())) or bool(me and s.get("who") != me)


def load():
    """The session, only for who began it: every command goes through here before it touches the game."""
    if not SESSION.exists():
        old = SHARED / "session.json"
        more = f" (a run of an older play.py is in {old}: CM_HANDS_HOME={SHARED} names it)" if old != SESSION and old.exists() else ""
        raise Trouble("no game is being played from this checkout: begin with 'play.py start'" + more)
    s = json.loads(SESSION.read_text())
    if not_mine(s):
        raise Trouble(f"somebody else is playing: {whose(s)}. Nothing was sent to that game")
    return s


def save(s):
    HOME.mkdir(parents=True, exist_ok=True)
    part = SESSION.with_suffix(".part")
    part.write_text(json.dumps(s, indent=1))
    part.replace(SESSION)


def box_of(s):
    return Box(s["host"])


def send(s, text, seconds=0.0, sheet=True):
    """One command; returns the answer, pictures fetched."""
    step = s["step"] + 1
    answer = fetch(s, step, text.encode(), seconds)
    s["step"] = step
    save(s)
    show(s, answer, sheet)
    return answer


def fetch(s, step, data, seconds):
    name = f"{step:06d}"
    wait = int(60 + seconds * 4)
    script = f"set -- {shlex.quote(s['folder'])} {name} {wait}\n" + STEP
    r = box_of(s).run(script, data, wait + 30)
    if r.returncode:
        raise Trouble(r.stderr.decode("utf-8", "replace").strip() or f"exit {r.returncode}")
    out = pathlib.Path(s["out"])
    with tarfile.open(fileobj=io.BytesIO(r.stdout)) as t:
        for m in t.getmembers():
            p = pathlib.PurePosixPath(m.name)
            # only this step's pictures and its answer; nothing else may arrive this way
            if m.isfile() and len(p.parts) == 2 and p.parts[0] == name and (p.suffix == ".jpg" or p.name == "answer.json"):
                (out / name).mkdir(parents=True, exist_ok=True)
                (out / name / p.name).write_bytes(t.extractfile(m).read())
    return json.loads((out / name / "answer.json").read_text())


def show(s, a, sheet=True):
    folder = pathlib.Path(s["out"]) / f"{a['step']:06d}"
    files = [folder / p["file"] for p in a["pictures"]]
    print(f"step {a['step']}, clock {a['time']:.2f} s, played {a['played']:.2f} s, " + ("stands still" if a["stands_still"] else "RUNNING ON"))
    if sheet and len(files) > 1:
        out = folder / "sheet.jpg"
        join(files, out)
        print(f"sheet {out}")
    for f in files:
        print(f)
    if a.get("problem"):
        raise Trouble(a["problem"])


def length(text):
    """About how long a list lasts, to know how long to wait. The game reads it properly."""
    return sum(float(m.group(1)) if (m := re.search(r"(?:^|\s)(\d+(?:\.\d+)?)s?\s*$", p)) else 0.5 for p in text.split(";") if p.strip())


# ---------------------------------------------------------------- start and end

def start(a):
    if SESSION.exists():
        s = json.loads(SESSION.read_text())
        if not_mine(s):
            raise Trouble(f"somebody else is playing: {whose(s)} ({SESSION})")
        raise Trouble(f"a game is being played already ({SESSION}); 'play.py end' first")
    name = a.name or time.strftime("%Y%m%d-%H%M%S")
    if not re.fullmatch(r"[A-Za-z0-9_-]{1,60}", name):
        raise Trouble("--name: letters, digits, - and _ only")
    out = pathlib.Path(a.out or HOME / "runs" / name).expanduser().resolve()
    out.mkdir(parents=True, exist_ok=True)
    host = None if a.here else a.host
    box = Box(host)
    base = box.need("echo $HOME/cm-remote") if host else str(SHARED / "here")
    box.need(BATTERY + f"mkdir -p {shlex.quote(base)}/runs {shlex.quote(base)}/work")
    s = {"host": host, "base": base, "out": str(out), "step": 0, "name": name, "began": f"{time.time():.1f}".replace(".", "-"), "who": a.who, "checkout": str(ROOT), "machine": machine(), "fresh": a.fresh, "kind": "fake" if a.fake else "editor" if a.editor else "app"}
    take_wheel(box, s, a.who)
    try:
        {"fake": start_fake, "editor": start_editor, "app": start_app}[s["kind"]](box, s, a)
        answer = fetch(s, 0, b"", a.wait)
    except BaseException:
        if s["kind"] == "editor":
            stop_editor(box, s)
        give_wheel(box, s)
        raise
    save(s)
    print(f"pictures go to {out}")
    show(s, answer)


def wheel(s):
    return f"{s['base']}/hands-driver.lock"


def take_wheel(box, s, who):
    """One driver at a time. The lock is never taken over by itself: a driver may think for an hour."""
    w = shlex.quote(wheel(s))
    line = shlex.quote(f"{who} run={s['name']} since={time.strftime('%Y-%m-%dT%H:%M:%SZ', time.gmtime())}")
    r = box.run(f"mkdir {w} 2>/dev/null && echo {line} > {w}/owner")
    if r.returncode:
        owner = box.run(f"cat {w}/owner").stdout.decode().strip() or "somebody"
        raise Trouble(f"somebody else is playing: {owner}. When that run is surely over: play.py free-wheel")


def give_wheel(box, s):
    w = shlex.quote(wheel(s))
    box.run(f"grep -q {shlex.quote('run=' + s['name'] + ' ')} {w}/owner && unlink {w}/owner && rmdir {w}")


def run_id(s):
    """A folder of its own for every start, also for the second start with one name: the answers of the run before would still lie there, every
    step would come back at once with an old picture, and the line of code after it would meet a game that has not begun."""
    return f"hands-{s['name']}-{s['began']}"


def start_fake(box, s, a):
    s["folder"] = f"{s['base']}/runs/{run_id(s)}/hands"
    f = shlex.quote(s["folder"])
    box.need(f"mkdir -p {f}")
    game = f"{s['base']}/work/fake_game.py"
    box.copy(HERE / "fake_game.py", game)
    box.need(f"cd {f} && {{ nohup python3 -I {shlex.quote(game)} {f} > ../fake.log 2>&1 < /dev/null & echo $! > alive; }}")


UNITY = 'export PATH="$HOME/.unity/bin:$PATH"; '


def editor(box, s, *words, timeout=60):
    """One command of the running Editor."""
    line = " ".join(map(shlex.quote, ("unity", "command", "--project-path", s["project"], *words)))
    return box.need(UNITY + line, timeout=timeout)


def csharp(box, s, code, timeout=60):
    line = " ".join(map(shlex.quote, ("unity", "command", "--project-path", s["project"], "script", "eval", "--", "--code", code, "--timeout", "30")))
    return box.need(UNITY + line, timeout=timeout)


def reload_code(box, s):
    """The project enters Play without reloading its code, so everything static would stay from the run before: the menu's "ignore presses until"
    (a time of the old clock: no button worked for minutes), the art that was unloaded. A built game always starts clean; so does each run."""
    csharp(box, s, "if (UnityEditor.EditorApplication.isPlaying) throw new System.Exception(\"the Editor is playing already\");"
                   "System.AppDomain.CurrentDomain.SetData(\"cm.hands.old\", \"yes\"); UnityEditor.EditorUtility.RequestScriptReload(); return 0;")
    until = time.time() + 120
    while time.time() < until:
        time.sleep(2)
        try:
            if "clean" in csharp(box, s, "return System.AppDomain.CurrentDomain.GetData(\"cm.hands.old\") == null && !UnityEditor.EditorApplication.isCompiling ? \"clean\" : \"old\";"):
                return
        except Trouble:   # it does not answer while it reloads
            pass
    raise Trouble("the Editor did not reload its code, and without that a run is not like a fresh start")


def start_editor(box, s, a):
    s["project"] = str(pathlib.Path(a.project).expanduser().resolve()) if a.here else a.project.replace("~/cm-remote", s["base"], 1)
    s["folder"] = f"{s['base']}/runs/{run_id(s)}/hands"
    ready = box.run(UNITY + f"unity status --until-ready --timeout 60 --project-path {shlex.quote(s['project'])}", timeout=90)
    if ready.returncode:
        raise Trouble("the Unity Editor does not answer; tools/hands/README.md says how to open it")
    reload_code(box, s)
    box.need(f"mkdir -p {shlex.quote(s['folder'])}")
    csharp(box, s, "if (UnityEditor.EditorApplication.isPlaying) throw new System.Exception(\"the Editor is playing already\");"
                   "UnityEditor.EditorUtility.audioMasterMute = true;"
                   "UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1920, 1080, \"hands\");"
                   + (f"CriticalMass.Runtime.CmPrefs.SetFileForTests(\"{s['folder']}/../settings.txt\");" if s["fresh"] else "") +
                   "if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty) throw new System.Exception(\"a scene there is not saved\");"
                   "UnityEditor.SceneManagement.EditorSceneManager.OpenScene(UnityEditor.EditorBuildSettings.scenes[0].path);"
                   f"UnityEditor.SessionState.SetString(\"cm.hands.folder\", \"{s['folder']}\"); return UnityEditor.EditorUtility.audioMasterMute;")
    editor(box, s, "editor", "set_auto_tick")
    editor(box, s, "editor.playmode", "set_run_in_background")
    editor(box, s, "editor.playmode", "start")


def stop_editor(box, s):
    for words in (("editor.playmode", "stop"),):
        try:
            editor(box, s, *words)
        except Trouble as e:
            print(f"note: {e}", file=sys.stderr)
    time.sleep(2)
    try:
        csharp(box, s, 'UnityEditor.SessionState.EraseString("cm.hands.folder"); CriticalMass.Runtime.CmPrefs.SetFileForTests(null); return 0;')
    except Trouble as e:
        print(f"note: {e}", file=sys.stderr)


def start_app(box, s, a):
    app = pathlib.Path(a.app or "").expanduser()
    if not (app / "Contents/MacOS").is_dir():
        raise Trouble(f"no built player at '{app}' (--app PATH.app), or use --editor")
    stamp = re.search(rb"commit=([0-9a-f]{7,40})", (app / "Contents/Resources/Data/resources.assets").read_bytes())
    build = stamp.group(1).decode() if stamp else "hands-build"
    rid = run_id(s)
    run = f"{s['base']}/runs/{rid}"
    s["folder"] = f"{run}/hands"
    box.need(f"mkdir -p {shlex.quote(s['folder'])} {s['base']}/bin {s['base']}/builds/{build} && touch {s['base']}/builds/{build}")
    for f, to in (("air-run.sh", "bin/air-run.sh"), ("env.sh", "env.sh")):
        box.copy(ROOT / "tools/remote" / f, f"{s['base']}/{to}")
    print(f"copying the build ({build}) ...")
    box.copy(str(app).rstrip("/") + "/", f"{s['base']}/builds/{build}/CriticalMass.app/", "--delete")
    flags = f"-hands {s['folder']} -showWindow -noReplay " + (a.flags or "")
    words = ["/bin/bash", "bin/air-run.sh", "--id", rid, "--build", f"builds/{build}", "--no-autoplay", "--timeout", "10800", "--quality", a.quality,
             "--width", "1920", "--height", "1080", "--lock-wait", str(a.wait), "--player-args", flags]
    box.need(f"cd {s['base']} && {{ nohup {' '.join(map(shlex.quote, words))} > runs/{rid}/runner.log 2>&1 < /dev/null & }}; echo started")


def end(a):
    s = load()
    box = box_of(s)
    try:
        send(s, "end\n", sheet=False)
    except Trouble as e:
        print(f"note: {e}", file=sys.stderr)
    if s["kind"] == "editor":
        stop_editor(box, s)
    elif s["kind"] == "app":
        box.run(f"cd {shlex.quote(s['folder'])}/.. && for i in $(seq 1 60); do grep -q '^done' state && break; sleep 0.5; done")
    records = box.run(f"cd {shlex.quote(s['folder'])} && /bin/ls | grep -E '^match-[A-Za-z0-9_-]+[.]tsv$'").stdout.decode().split()   # tools/data/README.md
    for f in ("truth.jsonl", "../Player.log", "../fake.log", *records):
        r = box.run(f"cat {shlex.quote(s['folder'] + '/' + f)}", timeout=300)
        if r.returncode == 0:
            (pathlib.Path(s["out"]) / pathlib.Path(f).name).write_bytes(r.stdout)
    give_wheel(box, s)
    SESSION.unlink()
    print(f"ended after {s['step']} commands; for the review: {pathlib.Path(s['out']) / 'truth.jsonl'}")


# ---------------------------------------------------------------- many pictures in one

FONT = {"0": (7, 5, 5, 5, 7), "1": (2, 6, 2, 2, 7), "2": (7, 1, 7, 4, 7), "3": (7, 1, 7, 1, 7), "4": (5, 5, 7, 1, 1), "5": (7, 4, 7, 1, 7),
        "6": (7, 4, 7, 5, 7), "7": (7, 1, 1, 1, 1), "8": (7, 5, 7, 5, 7), "9": (7, 5, 7, 1, 7), ".": (0, 0, 0, 0, 2), "s": (3, 4, 2, 1, 6), " ": (0,) * 5,
        "A": (2, 5, 7, 5, 5), "B": (6, 5, 6, 5, 6), "C": (3, 4, 4, 4, 3), "D": (6, 5, 5, 5, 6), "E": (7, 4, 6, 4, 7), "F": (7, 4, 6, 4,
        4), "G": (3, 4, 5, 5, 3), "H": (5, 5, 7, 5, 5), "I": (7, 2, 2, 2, 7), "J": (1, 1, 1, 5, 2), "K": (5, 5, 6, 5, 5), "L": (4, 4, 4,
        4, 7), "M": (5, 7, 7, 5, 5), "N": (6, 5, 5, 5, 5), "O": (2, 5, 5, 5, 2), "P": (6, 5, 6, 4, 4), "Q": (2, 5, 5, 6, 3), "R": (6, 5,
        6, 5, 5), "T": (7, 2, 2, 2, 2), "U": (5, 5, 5, 5, 7), "V": (5, 5, 5, 2, 2), "W": (5, 5, 7, 7, 5), "X": (5, 5, 2, 5, 5), "Y": (5,
        5, 2, 2, 2), "Z": (7, 1, 2, 4, 7), "-": (0, 0, 7, 0, 0)}


def read_bmp(path):
    """(width, height, rows from the top as bytes, blue green red)."""
    d = pathlib.Path(path).read_bytes()
    off, size, w, h, _, bits = struct.unpack_from("<I", d, 10)[0], *struct.unpack_from("<IiiHH", d, 14)
    if d[:2] != b"BM" or bits not in (24, 32):
        raise Trouble(f"{path}: not a picture sips could turn into a plain one")
    n, up = bits // 8, h > 0
    h, stride = abs(h), (w * n + 3) // 4 * 4
    rows = []
    for y in range(h):
        row = d[off + (h - 1 - y if up else y) * stride:][:w * n]
        if n == 4:
            b = bytearray(w * 3)
            b[0::3], b[1::3], b[2::3] = row[0::4], row[1::4], row[2::4]
            row = bytes(b)
        rows.append(row)
    return w, h, rows


def label(text, k=4):
    """The words as white on black rows, k pixels to a dot."""
    rows = []
    for line in range(-1, 6):
        row = b"\0\0\0" * k
        for c in text:
            bits = FONT.get(c, FONT[" "])[line] if 0 <= line < 5 else 0
            for x in (4, 2, 1, 0):
                row += (b"\xff\xff\xff" if x and bits & x else b"\0\0\0") * k
        rows += [row] * k
    return rows


def join(files, out, wide=480):
    """A contact sheet, each picture with its time (read from names like p03-0.75s.jpg)."""
    files = [pathlib.Path(f) for f in files]
    if not files:
        raise Trouble("no pictures to join")
    with tempfile.TemporaryDirectory() as t:
        own = [pathlib.Path(t) / f"{i:04d}{f.suffix}" for i, f in enumerate(files)]   # pictures of two steps may have the same name
        for f, o in zip(files, own):
            o.write_bytes(f.read_bytes())
        r = subprocess.run(["sips", "-s", "format", "bmp", "--resampleWidth", str(wide), *map(str, own), "--out", t], capture_output=True)
        if r.returncode:
            raise Trouble("sips: " + r.stderr.decode("utf-8", "replace").strip())
        tiles = [read_bmp(o.with_suffix(".bmp")) for o in own]
        across = 1 if len(files) == 1 else 2 if len(files) <= 4 else 3 if len(files) <= 12 else 4
        high, gap = max(h for _, h, _ in tiles), 4
        width = across * wide + (across - 1) * gap
        body = []
        for i in range(0, len(tiles), across):
            line = tiles[i:i + across]
            marks = []
            for f in files[i:i + across]:
                m = re.search(r"p(\d+)-(\d+\.\d+)s", f.stem)
                marks.append(label(f"{m.group(2)}s" if m else f.stem[:14].upper()))
            for y in range(high):
                row = b""
                for (w, h, rows), mark in zip(line, marks):
                    part = (rows[y] if y < h else b"")[:wide * 3].ljust(wide * 3, b"\0")
                    if y < len(mark):
                        part = mark[y] + part[len(mark[y]):]
                    row += (b"\x40\x40\x40" * gap if row else b"") + part
                body.append(row.ljust(width * 3, b"\0"))
            body += [b"\x40\x40\x40" * width] * gap
        pad = b"\0" * (-width * 3 % 4)
        pixels = b"".join(r + pad for r in reversed(body))
        bmp = pathlib.Path(t) / "sheet-of-all.bmp"
        bmp.write_bytes(b"BM" + struct.pack("<IHHI", 54 + len(pixels), 0, 0, 54) + struct.pack("<IiiHHIIiiII", 40, width, len(body), 1, 24, 0, len(pixels), 2835, 2835, 0, 0) + pixels)
        r = subprocess.run(["sips", "-s", "format", "jpeg", "-s", "formatOptions", "80", str(bmp), "--out", str(out)], capture_output=True)
        if r.returncode:
            raise Trouble("sips: " + r.stderr.decode("utf-8", "replace").strip())


# ---------------------------------------------------------------- the command line

def main(argv=None):
    p = argparse.ArgumentParser(prog="play.py", description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(dest="what", required=True)
    b = sub.add_parser("start")
    how = b.add_mutually_exclusive_group(required=True)
    how.add_argument("--editor", action="store_true")
    how.add_argument("--app")
    how.add_argument("--fake", action="store_true")
    b.add_argument("--host", default=HOST)
    b.add_argument("--here", action="store_true", help="on this computer: the stand-in, or an Editor that is open here (--project FOLDER)")
    b.add_argument("--project", default="~/cm-remote/hands-project")
    b.add_argument("--fresh", action="store_true", help="in the Editor: empty settings, as on a computer that never ran the game")
    b.add_argument("--quality", default="Medium")
    b.add_argument("--flags", help="more start flags for a built player")
    b.add_argument("--wait", type=int, default=300, help="seconds for the game to come up, or for the other Mac to be free")
    b.add_argument("--name")
    b.add_argument("--out")
    b.add_argument("--who", default=os.environ.get("CM_HANDS_WHO") or "play.py")
    for name in ("do", "live"):
        d = sub.add_parser(name)
        d.add_argument("list")
        d.add_argument("--shots", type=float, default=4)
        d.add_argument("--wide", type=int, default=960)
    sub.add_parser("look").add_argument("--wide", type=int, default=960)
    for name in ("still", "turn-round"):
        v = sub.add_parser(name)
        v.add_argument("view", nargs="?", default="at:me")
        v.add_argument("--wide", type=int, default=1280)
        v.add_argument("--pictures", type=int, default=8)
    sub.add_parser("code").add_argument("csharp")
    sub.add_parser("end")
    sub.add_parser("status")
    sub.add_parser("free-wheel").add_argument("--host", default=HOST)
    j = sub.add_parser("sheet")
    j.add_argument("pictures", nargs="+")
    j.add_argument("--out", required=True)
    a = p.parse_args(argv)
    try:
        if a.what == "start":
            if a.here and a.app:
                raise Trouble("--here goes with --editor or --fake")
            start(a)
        elif a.what in ("do", "live"):
            send(load(), f"{'step' if a.what == 'do' else 'live'}\nshots {a.shots:g}\nwide {a.wide}\ndo {' '.join(a.list.split())}\n", length(a.list))
        elif a.what == "look":
            send(load(), f"look\nwide {a.wide}\n")
        elif a.what in ("still", "turn-round"):
            turn = f" turn:{a.pictures}" if a.what == "turn-round" else ""
            send(load(), f"camera\nwide {a.wide}\nview {' '.join(a.view.split())}{turn}\n", 30)
        elif a.what == "code":
            s = load()
            if s["kind"] != "editor":
                raise Trouble("only in the Editor")
            print(csharp(box_of(s), s, a.csharp))
        elif a.what == "end":
            end(a)
        elif a.what == "status":
            if SESSION.exists():   # whoever it is: looking touches nothing
                print(SESSION.read_text())
            else:
                load()
        elif a.what == "free-wheel":
            print(Box(a.host).need('w="$HOME/cm-remote/hands-driver.lock"; cat "$w/owner"; unlink "$w/owner"; rmdir "$w"; echo freed'))
        elif a.what == "sheet":
            join(a.pictures, a.out)
            print(a.out)
    except Trouble as e:
        print(f"play.py: {e}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
