# A match in numbers

One record of a match, the same from a headless, a played and a filmed one, and one page that shows it: where it is close, where
nothing happens, where nobody goes, what is broken.

    tools/data/run-matches.sh --matches 48 --out /tmp/a                     # headless, about a second a match; bots play every seat
    tools/data/run-matches.sh --matches 48 --player middling --out /tmp/a   # a stand-in for a person: newcomer, middling or strong
    tools/data/match_report.py /tmp/a --out a.html                          # many matches; give one file for one match
    tools/data/match_report.py /tmp/a --against /tmp/b --names "old,new" --out ab.html
    python3 tools/data/test_match_data.py                                   # the format and the formulas

`run-matches.sh --root CHECKOUT` plays another checkout with this recorder. Same seeds in both folders: the report then compares match
by match, which finds smaller differences. Needs Unity 6000.3.28f1 installed, not running.

**Who plays.** The enemies are those of the demo (`--reds Balanced`; also Gentle, Hard and Off). Records made before this was an option had
them Off: then the player's side runs away with the match, and those numbers say nothing about the demo of today. With `--player` a stand-in
for a person plays (`Person.cs`): late hands, and a side that does not count him as one of its computer fighters.

**Is it still open near the end?** The page says, with 4:00, 2:00, 1:30 and 1:00 left: how far apart the sides are, who leads, in how many
matches the gap can still be caught (a hill second is one point), how often the lead changes after that, and how often who leads then wins.

**A played or filmed match** writes a record only when asked, into a folder that exists:
in the Editor, menu Critical Mass / Dev / Match record (files in `Logs/match-records`); in a built game, `-matchRecord FOLDER`; a game
played with `tools/hands` writes one into its own run folder. The demo build never does: its start is compiled out and the packager
refuses the switch, so a film made with the demo build has no record. Nothing is sent anywhere; no name of a person or computer is in it.

**The last act.** `tools/data/last-act.sh OUT 240` plays the same seeds without and with the rule that has the kaiju on its feet for the last
minute (`-lastAct`), against easy and even computer enemies; `last_act_report.py OUT` says who wins, how often the lead changes and who is knocked out.

**The format** (`Assets/_Game/Sim/Diagnostics/MatchRecord.cs`): lines of text, tabs between the fields, about 700 KB a match.

| Line | Fields |
|---|---|
| `cm-match` | 1, the version |
| `head` | key, value: source, build, seed, player, by-hand, rules, doing (the names behind the numbers in `pos`) ... |
| `map`, `place` | a row of the island, one digit a metre; kind, x, z, radius, name |
| `who` | time, fighter, team, class, in or out |
| `ev` | time, kind, who, other, x, z, how much, more. In a hit `who` is hit and `other` did it; -2 is the kaiju |
| `pos` | time, then for each fighter `id,x,z,health,doing,load,marks`; four times a second |
| `now` | once a second: clock, both scores, hill, egg, kaiju |
| `frame`, `slow` | frame times in ms; a frame over 33.4 ms with the parts that took it |
| `flag`, `over` | time, check, who, other, place, words; and how long it lasted |
| `end` | time, winner, scores, whistle or left |

**The formulas** stand in `match_data.py` and are written out on the page. Excitement = worth x nearness x own, fading to half every
3 seconds. The worths are our guess. It compares moments and matches; it does not measure fun. A difference between two sets is called
larger than chance after a permutation test with Holm's rule over all measures, 5 in 100.

**The check list** raises a `flag` with time and place; give the place to the free camera (`play.py still "at:X,H,Z from:6,4,6"`).
Every match: stuck for 5 s, two enemies within 3 m for 2 s without a swing, a fighter where there is no ground. Only with the game
drawn: no visible body, empty mesh, missing or pink material, below the ground or floating, a goal line that cannot be done now
(`GoalCheck.cs` goes by the words: change a goal line, change it there), a text that does not fit.

**Many testers, one list.** `panel_merge.py RUNS --panel PLAYTEST-PANEL.json --out DIR` reads the answer files of a play-test panel
(`findings.json`, one folder a seat), joins the records that are the same fault, ranks them by the panel's own formula and writes
`RANKED-<build>.html` for people, `RANKED-<build>.md` for builders and `SCORECARDS-<build>.md`. Same fault: same kind, same subject, and
one screen or within the kind's radius. The words never count, so each card shows everybody's; two kinds for one thing in one place are
listed as "maybe one fault", not joined. A newcomer's match second becomes a place through `truth.jsonl` in the seat's folder. A file that breaks the
form is left out whole, with a line that says what to mend, on the screen and on the page; the exit code is then 1. Tests:
`test_panel_merge.py`. `island.tsv` is the plan for the map: the `map` and `place` lines of a headless record; renew it when the island changes.

**What else there is.** Unity's own tools answer "why is this frame slow": Profiler (the game's frame recorder already reads its
counters), Frame Debugger, Memory Profiler, Profile Analyzer for two captures. Worth a try one day: Project Auditor, a package for this
version, which reads the project for costly code and settings. The Performance Testing package measures frames in Play Mode tests. None
of them knows what a match is. The open-source heat map and telemetry helpers we found were old, had no licence or needed a server, so
nothing was added.

**Walls.** `walls.sh OUT [MATCHES] [SEATS] [ARMS] [CLASSES] [SEED0]` plays the same seeds with the rule `-tallWalls` off and on, without pictures, and `walls_report.py OUT`
prints the table: walls built, raised and broken, how long an enemy who comes to one needs to get past it, who is stuck near one, and the win shares with the difference
seed by seed. Seats and arms are explained at the top of `WallMatches.cs`. Results: `docs/demo/WALLS-THAT-STOP.md`.
