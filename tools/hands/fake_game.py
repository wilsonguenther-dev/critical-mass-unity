#!/usr/bin/env python3
"""A stand-in for the game in a -hands run: follows the same files (tools/hands/README.md), so play.py can be tested without Unity.
It "plays" ten times as fast. The word badkey is an unknown key, crash ends it in the middle, closegame is a player who presses QUIT.
  fake_game.py FOLDER
"""
import base64
import json
import os
import pathlib
import sys
import time

JPG = base64.b64decode("""
/9j/4AAQSkZJRgABAQAASABIAAD/4QCARXhpZgAATU0AKgAAAAgABAEaAAUAAAABAAAAPgEbAAUAAAABAAAARgEoAAMAAAABAAIAAIdpAAQAAAABAAAATgAA
AAAAAABIAAAAAQAAAEgAAAABAAOgAQADAAAAAQABAACgAgAEAAAAAQAAAKCgAwAEAAAAAQAAAFoAAAAA/+0AOFBob3Rvc2hvcCAzLjAAOEJJTQQEAAAAAAAA
OEJJTQQlAAAAAAAQ1B2M2Y8AsgTpgAmY7PhCfv/AABEIAFoAoAMBIgACEQEDEQH/xAAfAAABBQEBAQEBAQAAAAAAAAAAAQIDBAUGBwgJCgv/xAC1EAACAQMD
AgQDBQUEBAAAAX0BAgMABBEFEiExQQYTUWEHInEUMoGRoQgjQrHBFVLR8CQzYnKCCQoWFxgZGiUmJygpKjQ1Njc4OTpDREVGR0hJSlNUVVZXWFlaY2RlZmdo
aWpzdHV2d3h5eoOEhYaHiImKkpOUlZaXmJmaoqOkpaanqKmqsrO0tba3uLm6wsPExcbHyMnK0tPU1dbX2Nna4eLj5OXm5+jp6vHy8/T19vf4+fr/xAAfAQAD
AQEBAQEBAQEBAAAAAAAAAQIDBAUGBwgJCgv/xAC1EQACAQIEBAMEBwUEBAABAncAAQIDEQQFITEGEkFRB2FxEyIygQgUQpGhscEJIzNS8BVictEKFiQ04SXx
FxgZGiYnKCkqNTY3ODk6Q0RFRkdISUpTVFVWV1hZWmNkZWZnaGlqc3R1dnd4eXqCg4SFhoeIiYqSk5SVlpeYmZqio6Slpqeoqaqys7S1tre4ubrCw8TFxsfI
ycrS09TV1tfY2dri4+Tl5ufo6ery8/T19vf4+fr/2wBDAA8PDw8PDxoPDxokGhoaJDEkJCQkMT4xMTExMT5LPj4+Pj4+S0tLS0tLS0taWlpaWlppaWlpaXZ2
dnZ2dnZ2dnb/2wBDARITEx4cHjQcHDR7VEVUe3t7e3t7e3t7e3t7e3t7e3t7e3t7e3t7e3t7e3t7e3t7e3t7e3t7e3t7e3t7e3t7e3v/3QAEAAr/2gAMAwEA
AhEDEQA/AMUU4UwU8V1NlseKcKYKeKlshjxThTBTxUtkMeKcKYKeKhshjxThTBTxUtkMeKcKYKeKlshjxThTBTxUNkMeKcKYKeKlshjxThTBTxUtkMeKcKYK
eKhshn//0MQU4UwU8Vu2aMeKcKYKeKhshjxThTBTxUtkMeKcKYKeKlshjxThTBTxUNkMeKcKYKeKlshjxThTBTxUtkMeKcKYKeKhshjxThTBTxUtkMeKcKYK
eKlshn//0cMU4UwU8VbZox4pwpgp4qWyGPFOFMFPFS2Qx4pwpgp4qGyGPFOFMFPFS2Qx4pwpgp4qWyGPFOFMFPFQ2Sx4pwpgp4qWyGPFOFMFPFQ2Qx4pwpgp
4qWyGf/SwhThTBTxQ2aseKcKYKeKhshjxThTBTxUtkMeKcKYKeKlshjxThTBTxUNkMeKcKYKeKlshjxThTBTxUtkMeKcKYKeKhshjxThTBTxUtkMeKcKYKeK
lshn/9PBFOFMFPFZtmrHinCmCnipbIY8U4UwU8VLZDHinCmCniobJY8U4UwU8VLZDHinCmCniobIY8U4UwU8VLZDHinCmCnipbIY8U4UwU8VDZDHinCmCnip
bIZ//9TAFOFNFOFYNmzHinCminCpbIY8U4U0U4VDZDHinCmCnipbIY8U4UwU8VLZDHinCminCobIY8U4UwU8VLZDHinCmCnipbIY8U4UwU8VDZDHinCmCnip
bIZ//9k=
""")


def main(folder):
    folder = pathlib.Path(folder)
    truth = open(folder / "truth.jsonl", "w", buffering=1)
    clock, step = 0.0, 0

    def answer(pictures, played, still=True, problem=None):
        d = folder / f"{step:06d}"
        d.mkdir(exist_ok=True)
        rows = []
        for i, at in enumerate(pictures):
            name = f"p{i + 1:02d}-{at:.2f}s.jpg"
            (d / name).write_bytes(JPG)
            rows.append({"file": name, "at": at})
        a = {"step": step, "time": round(clock, 3), "played": played, "stands_still": still, "pictures": rows}
        if problem:
            a["problem"] = problem
        (d / "answer.part").write_text(json.dumps(a))
        os.replace(d / "answer.part", d / "answer.json")
        truth.write(json.dumps({"k": "command", "t": clock, "step": step}) + "\n")

    time.sleep(0.3)
    clock = 5.0
    answer([5.0], 5.0)
    while True:
        file = folder / f"cmd-{step + 1:06d}.txt"
        while not file.exists():
            time.sleep(0.01)
        lines = dict((l.split(" ", 1) + [""])[:2] for l in file.read_text().splitlines())
        what, step = next(iter(lines)), step + 1
        if what == "end":
            answer([], 0)
            return 0
        if what == "look":
            answer([0], 0)
        elif what == "camera":
            turn = [int(w[5:]) for w in lines["view"].split() if w.startswith("turn:")]
            answer(list(range(turn[0] if turn else 1)), 0)
        elif "badkey" in lines["do"]:
            answer([], 0, problem="unknown key 'badkey'")
        elif "crash" in lines["do"]:
            return 9
        elif "closegame" in lines["do"]:
            answer([], 0.2, problem="the game was closed")
            return 0
        else:
            seconds = sum(float(p.split()[-1]) for p in lines["do"].split(";") if p.strip())
            time.sleep(seconds / 10)
            clock += seconds
            gap = 1 / float(lines["shots"]) if float(lines["shots"]) else seconds + 1   # 0: only the last one
            answer([gap * i for i in range(1, int(seconds / gap))] + [seconds], seconds, still=what == "step")


if __name__ == "__main__":
    sys.exit(main(sys.argv[1]))
