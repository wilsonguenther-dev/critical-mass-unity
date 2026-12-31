#!/usr/bin/env python3
"""A test leg must leave its results: without them it fails here and the last test that started is named.

  needs_results.py artifacts/PlayMode      the folder of one leg: *-results.xml (written at the very end of a run) and
                                           tests-started.txt (Runtime.PlayTests/TestNames.cs, one line as each test starts)

An editor that stood still or was cut off writes no results file; a leg like that must never look green.
"""
import glob, os, sys
import xml.etree.ElementTree as ET


MARK = "[CM.Test] "   # the same names in the editor's log


def last_started(folder):
    for path in [os.path.join(folder, "tests-started.txt")] + sorted(glob.glob(os.path.join(folder, "*.log"))):
        try:
            with open(path, encoding="utf-8", errors="replace") as fh:
                lines = [x.strip() for x in fh if x.strip()]
        except OSError:
            continue
        if path.endswith(".log"):
            lines = [x.split(MARK, 1)[1] for x in lines if MARK in x]
        if lines:
            return lines[-1], len(lines)
    return None, 0


def problem(folder):
    """None when the folder holds the results of a finished run, else what is wrong, in one line."""
    why = "no results file"
    for path in sorted(glob.glob(os.path.join(folder, "*-results.xml"))):
        try:
            total = int(ET.parse(path).getroot().get("total") or 0)
        except (ET.ParseError, OSError, ValueError) as e:
            why = f"{os.path.basename(path)} is not whole ({e})"
            continue
        if total > 0:
            return None
        why = f"{os.path.basename(path)} holds no test"
    last, n = last_started(folder)
    where = f"The last test that started (number {n}): {last}" if last else "No test had started."
    return f"{why}: the editor stood still, crashed or was cut off. {where}"


if __name__ == "__main__":
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    bad = problem(sys.argv[1])
    if bad:
        print("::error title=This leg did not finish its tests::" + bad)
        if os.environ.get("GITHUB_STEP_SUMMARY"):
            with open(os.environ["GITHUB_STEP_SUMMARY"], "a", encoding="utf-8") as fh:
                fh.write("### This leg did not finish its tests\n" + bad + "\n")
        sys.exit(1)
    print("results file: there and whole")
