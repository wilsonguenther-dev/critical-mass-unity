#!/usr/bin/env python3
"""tour.py: one part of the game's own picture tour (-demoTour) in an Editor that is open on this computer.

  tour.py open                                      opens the Editor with the tour's start line (no second one beside an open one)
  tour.py run water --out DIR [--set "C#"]          plays that part and moves its pictures, clips and numbers to DIR
  tour.py run whole --out DIR                       the whole match with real keys

--set is C# run once Play has begun and before the match is made: the switches of this run. Names of the parts: DemoTour.PartNames.
Python standard library only.
"""
import argparse
import pathlib
import shutil
import subprocess
import sys
import time

ROOT = pathlib.Path(__file__).resolve().parent.parent.parent
DATA = pathlib.Path("~/.cm-hands-mbp/tour-data").expanduser()
UNITY = str(pathlib.Path("~/.unity/bin/unity").expanduser())
APP = "/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app"
LINE = f"-demoTour -noDynamicScale -seed 7 -fastClock 4 -dataDir {DATA}".split()


def unity(*words, timeout=120):
    r = subprocess.run([UNITY, *words], capture_output=True, text=True, timeout=timeout)
    if r.returncode:
        raise SystemExit("tour.py: " + (r.stderr or r.stdout).strip())
    return r.stdout.strip()


def code(text, timeout=60):
    return unity("command", "--project-path", str(ROOT), "--timeout", str(timeout), "script", "eval", "--", "--code", text, "--timeout", str(timeout), timeout=timeout + 30)


def playing():
    """Asked again when the Editor was too busy to answer: it closes the connection while it loads a scene."""
    for left in range(9, -1, -1):
        try:
            return code("return UnityEditor.EditorApplication.isPlaying ? \"yes\" : \"no\";").splitlines()[-1].strip().strip('"') == "yes"
        except (SystemExit, subprocess.TimeoutExpired):
            if not left:
                raise
            time.sleep(3)


def open_editor(log):
    DATA.mkdir(parents=True, exist_ok=True)
    subprocess.run(["open", "-g", "-n", "-a", APP, "--args", "-projectPath", str(ROOT), "-logFile", log, *LINE], check=True)
    print(unity("status", "--until-ready", "--timeout", "300", "--project-path", str(ROOT), timeout=330))


def run(part, out, switches, limit):
    out = pathlib.Path(out).expanduser().resolve()
    out.mkdir(parents=True, exist_ok=True)
    DATA.mkdir(parents=True, exist_ok=True)
    before = {p.name for p in DATA.iterdir()}
    if playing():
        raise SystemExit("tour.py: the Editor is playing already")
    fresh = DATA.parent / "empty-settings.txt"      # as on a computer that never ran the game; the Editor's own file stays as it is
    fresh.unlink(missing_ok=True)
    code("UnityEditor.EditorUtility.audioMasterMute = true; UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1920, 1080, \"hands\");"
         f"CriticalMass.Runtime.CmPrefs.SetFileForTests(\"{fresh}\");"
         "UnityEditor.SceneManagement.EditorSceneManager.OpenScene(UnityEditor.EditorBuildSettings.scenes[0].path);"
         f"UnityEditor.SessionState.SetString(\"cm.tour.parts\", \"{part}\"); return 0;")
    unity("command", "--project-path", str(ROOT), "editor", "set_auto_tick")
    unity("command", "--project-path", str(ROOT), "editor.playmode", "set_run_in_background")
    began = time.time()
    try:
        unity("command", "--project-path", str(ROOT), "editor.playmode", "start")
        if switches:
            print(code(switches))
        while playing():
            if time.time() - began > limit:
                print("tour.py: stopped at its time limit", file=sys.stderr)
                break
            time.sleep(5)
    finally:
        try:
            unity("command", "--project-path", str(ROOT), "editor.playmode", "stop")
        except SystemExit as e:
            print(e, file=sys.stderr)
        code("UnityEditor.SessionState.EraseString(\"cm.tour.parts\"); CriticalMass.Runtime.CmPrefs.SetFileForTests(null); return 0;")
    for p in sorted(DATA.iterdir()):
        if p.name not in before or p.name.startswith("tour-") or p.name == "match-frames.csv":
            shutil.move(str(p), str(out / p.name))
    print(f"{part}: {time.time() - began:.0f} s, {len(list(out.iterdir()))} things in {out}")


def main():
    p = argparse.ArgumentParser(prog="tour.py", description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(dest="what", required=True)
    o = sub.add_parser("open")
    o.add_argument("--log", default=str(DATA.parent / "editor.log"))
    r = sub.add_parser("run")
    r.add_argument("part")
    r.add_argument("--out", required=True)
    r.add_argument("--set", default="")
    r.add_argument("--limit", type=float, default=1500)
    a = p.parse_args()
    if a.what == "open":
        open_editor(a.log)
    else:
        run(a.part, a.out, a.set, a.limit)


if __name__ == "__main__":
    main()
