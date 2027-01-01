# The second half of a sandbox match

What the kaiju is worth, and what the computer fighters do about it. All numbers are from matches without pictures: 480 seconds, five a
side, enemies on Balanced, a computer stand-in in the player's seat (always Azure). They say nothing about how it feels.

## How it is measured

The same seed is played with the kaiju given to Azure, given to Crimson, and with none. Until the hatch the matches are the same, so the
difference afterwards is the kaiju. `tools/data/second-half.sh OUT [N] [SEATS] [ARMS]` plays them (only through the shared simulation
queue on the Mac), `tools/data/second_half_report.py OUT` prints the tables. The words for the arms are at the top of
`tools/data/SecondHalfMatches.cs`.

## What it was worth, and what it is worth now

240 seeds in every row. Points: how much further ahead its side ends than in the same match without a kaiju, give or take 5 to 8.

| Player | Kaiju | Points before | Points now | Its side wins before | Now | Without any kaiju |
|---|---|---|---|---|---|---|
| newcomer | Azure | +53 | +27 | 94 % | 81 % | 47 % |
| newcomer | Crimson | +49 | +23 | 94 % | 79 % | 53 % |
| middling | Azure | +73 | +34 | 97 % | 84 % | 51 % |
| middling | Crimson | +38 | +23 | 89 % | 77 % | 49 % |
| strong | Azure | +74 | +36 | 98 % | 84 % | 60 % |
| strong | Crimson | +32 | +24 | 79 % | 76 % | 40 % |
| autopilot | Azure | +88 | +56 | 100 % | 93 % | 62 % |
| autopilot | Crimson | +29 | +24 | 71 % | 67 % | 38 % |

Before, the other side left the hill to hunt something that scores nothing, and hit it from the far side. Now it keeps the hill
(`KaijuSense`, see HOOKS.md). `-kaijuHunt` is the old way.

With the egg choosing for itself, three stand-in players, 720 matches: the side that is behind at the hatch and has no kaiju wins 14 to
20 % (before 3 to 7 %), the lead changes about three times after the hatch (before 1.8), the player wins 56, 67 and 75 % (newcomer,
middling, strong; before 58, 71, 90), and one match in 720 is a walkover (the winner has more than three times the points).
