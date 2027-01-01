#!/usr/bin/env python3
"""walk.py: flies one fixed route over the whole map and takes the same pictures and numbers after every build. Nobody drives.

  walk.py --out DIR                     every stop of map-walk-stops.json that has a place
  walk.py --out DIR --only quick        the short route; or --only A01,B1-u
  walk.py --out DIR --before OLDDIR     and says where a picture costs much more to draw than in an older walk
  more: --quality Low|Medium|High  --here (an Editor on this computer, default) or --host NAME  --project FOLDER

It starts the game with play.py, presses PLAY, waits until the teams have left their pads, and stops the world: every picture shows the
same moment, by day, without the haze over unseen land. DIR gets ID-free.jpg (the stop's own camera), ID-play.jpg (the match camera there),
sheets of twelve, numbers.csv (one row a picture), faults.txt (drawn with an empty mesh or a broken material, pictures that show nothing)
and truth.jsonl. Stops without a place (menus, moments) are listed at the end: they need a player. Numbers are of this computer's Editor:
draws, setpass and tris compare from build to build; milliseconds do not say what a player gets. Python standard library only.
"""
import argparse
import csv
import json
import os
import pathlib
import re
import shutil
import statistics
import subprocess
import sys
import tempfile

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
if "--host" not in sys.argv:
    os.environ.setdefault("CM_HANDS_HOME", "~/.cm-hands-here")   # its own session file: somebody may be playing on the other computer
import play  # noqa: E402

STOPS = HERE / "map-walk-stops.json"
DAY_AND_CLEAR = ("CriticalMass.Runtime.View.Fog.FogConfig.CaptureOverride = false;"
                 "CriticalMass.Runtime.View.Atmosphere.TimeOfDayDirector.Override = CriticalMass.Runtime.View.Atmosphere.TimeOfDay.Day;"
                 "if (CriticalMass.Runtime.View.Atmosphere.TimeOfDayDirector.Current != null) CriticalMass.Runtime.View.Atmosphere.TimeOfDayDirector.Current.SnapToTarget();")
LEVELS = {"Low": 1, "Medium": 2, "High": 3}
NUMBERS = ("draws", "batches", "setpass", "tris", "shadow_casters", "skinned", "render_ms", "gpu_ms", "main_ms", "memory_mb", "gfx_mb")
NOTHING = 9.0        # a picture whose brightness varies less than this (of 255) shows one surface, or the sky


def views(stop):
    """(name, the free camera's words) of a stop: its own camera, and the match camera where that one matters."""
    def words(line):
        m = re.search(r'play\.py (still|turn-round) "([^"]+)"', line or "")
        return (m.group(1), m.group(2)) if m else None
    own, above = words(stop.get("play")), words((stop.get("gameplay") or {}).get("topDown"))
    return [(stop["id"] + name, *w) for name, w in (("-free", own), ("-play", above)) if w]


def spread(picture):
    """How much the brightness varies over the picture."""
    with tempfile.TemporaryDirectory() as t:
        bmp = pathlib.Path(t) / "small.bmp"
        subprocess.run(["sips", "-s", "format", "bmp", "--resampleWidth", "96", str(picture), "--out", str(bmp)], capture_output=True, check=True)
        _, _, rows = play.read_bmp(bmp)
    return statistics.pstdev(0.11 * r[i] + 0.59 * r[i + 1] + 0.3 * r[i + 2] for r in rows for i in range(0, len(r) - 2, 3))


def run(a):
    stops = json.loads(STOPS.read_text())
    wanted = None if a.only in ("all", "quick") else set(a.only.split(","))
    chosen = [s for s in stops if (wanted is None and (a.only == "all" or s.get("quick"))) or (wanted and s["id"] in wanted)]
    if wanted and len(chosen) != len(wanted):
        raise play.Trouble("no such stop: " + ", ".join(sorted(wanted - {s["id"] for s in chosen})))
    flown, by_hand = [s for s in chosen if s.get("position") and s.get("kind") != "moment"], [s for s in chosen if not s.get("position") or s.get("kind") == "moment"]
    out = pathlib.Path(a.out).expanduser().resolve()
    out.mkdir(parents=True, exist_ok=True)
    argv = ["start", "--editor", "--who", "walk.py", "--out", str(out / "steps"), "--project", a.project] + (["--host", a.host] if a.host else ["--here"])
    if play.main(argv):
        return 1
    rows, faults, steps = [], [], {}
    try:
        s = play.load()
        play.send(s, "step\nshots 0\nwide 960\ndo click:200,265 1; 14\n", 15, sheet=False)
        play.csharp(play.box_of(s), s, DAY_AND_CLEAR + f"CriticalMass.Runtime.Game.RenderTier.Set({LEVELS[a.quality]}); return 0;")
        play.send(s, "step\nshots 0\nwide 960\ndo 1.5\n", 2, sheet=False)
        for stop in flown:
            for name, how, words in views(stop):
                try:
                    turn = " turn:8" if how == "turn-round" and "turn:" not in words else ""
                    answer = play.send(s, f"camera\nwide {a.wide}\nview {words}{turn}\n", 30, sheet=False)
                except play.Trouble as e:
                    faults.append(f"{name}: {e}")
                    continue
                folder = pathlib.Path(s["out"]) / f"{answer['step']:06d}"
                for i, p in enumerate(answer["pictures"]):
                    picture = out / (name + (f"-{i + 1}" if len(answer["pictures"]) > 1 else "") + ".jpg")
                    shutil.move(str(folder / p["file"]), str(picture))
                    steps[(answer["step"], i)] = picture.stem
                    rows.append({"picture": picture.stem, "stop": stop["id"], "area": stop.get("area", ""), "spread": round(spread(picture), 1)})
                    if rows[-1]["spread"] < NOTHING:
                        faults.append(f"{picture.stem}: shows nothing but one surface or the sky (spread {rows[-1]['spread']})")
    finally:
        play.main(["end"])
    read_truth(out, rows, steps, faults)
    pictures = [out / (r["picture"] + ".jpg") for r in rows]
    for i in range(0, len(pictures), 12):
        play.join(pictures[i:i + 12], out / f"sheet-{i // 12 + 1:02d}.jpg")
    if a.before:
        compare(pathlib.Path(a.before).expanduser(), rows, faults)
    with open(out / "numbers.csv", "w", newline="") as f:
        w = csv.DictWriter(f, ["picture", "stop", "area", "spread", *NUMBERS])
        w.writeheader()
        w.writerows(rows)
    (out / "faults.txt").write_text("".join(x + "\n" for x in faults))
    print(f"{len(rows)} pictures of {len(flown)} stops, {len(faults)} faults, in {out}")
    if by_hand:
        print("need a player: " + ", ".join(s["id"] for s in by_hand))
    return 0


def read_truth(out, rows, steps, faults):
    """Each picture's numbers and what was drawn wrongly, out of the run's truth file."""
    truth = out / "steps" / "truth.jsonl"
    by_name = {r["picture"]: r for r in rows}
    seen = {}
    for line in truth.read_text().splitlines() if truth.exists() else ():
        try:
            e = json.loads(line)
        except ValueError:
            continue
        kind = e.get("kind") or e.get("k")
        if kind == "still":
            step = int(e["step"])
            i = seen[step] = seen.get(step, -1) + 1
            row = by_name.get(steps.get((step, i)))
            if row is not None:
                row.update({k: e["numbers"][k] for k in NUMBERS if k in e["numbers"]})
        elif kind == "bad":
            faults.append(f"{steps.get((int(e['step']), 0), 'step ' + str(e['step']))}: {e['what']}: {e['why']} at {e['x']},{e['h']},{e['z']}")
        elif kind == "log" and e.get("type") != "Warning":
            faults.append(f"console {e.get('type')}: {e.get('text')}")
    if truth.exists():
        shutil.move(str(truth), str(out / "truth.jsonl"))


def compare(before, rows, faults):
    old = {r["picture"]: r for r in csv.DictReader(open(before / "numbers.csv"))}
    for r in rows:
        o = old.get(r["picture"])
        for k in ("draws", "setpass", "tris"):
            if o and o.get(k) and r.get(k) and float(r[k]) > 1.25 * float(o[k]) + 20:
                faults.append(f"{r['picture']}: {k} {o[k]} -> {r[k]}")


def main():
    p = argparse.ArgumentParser(prog="walk.py", description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--out", required=True)
    p.add_argument("--only", default="all")
    p.add_argument("--before")
    p.add_argument("--quality", choices=sorted(LEVELS), default="High")
    p.add_argument("--wide", type=int, default=1920)
    p.add_argument("--host")
    p.add_argument("--project", default=str(HERE.parent.parent))
    a = p.parse_args()
    try:
        return run(a)
    except play.Trouble as e:
        print(f"walk.py: {e}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
