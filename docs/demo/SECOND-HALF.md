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

## The shape of the second half

While the kaiju stands, its side scores about 36 points a minute and the other 21; while it lies, about 22 and 35 (before: 43 to 14, and
20 to 37). Its own side does not stay with it. The enemies follow the score, so by the time the player's kaiju falls they play mostly at
Hard. Following more gently after the hatch was tried (100 seeds in every row) and is not worth it: held within one fighter's step of
Normal, the kaiju's side wins 86 to 92 % and the lead changes 1.8 to 2.0 times instead of 3.1; no step for 30 seconds after a hatch or a
fall gives 74 to 76 % and 2.4 to 2.8 changes.

## The rule behind -secondHalf (off)

A side's kaiju that the other side knocks out is down for 105 seconds instead of 60. Most often that is nearly all that is left of the
match, so the knock-down takes it out of the other side's hands. 240 seeds in every row:

| Player | Kaiju | Points | Its side wins | Without any kaiju |
|---|---|---|---|---|
| newcomer | Azure | +16 | 68 % | 47 % |
| newcomer | Crimson | +13 | 72 % | 53 % |
| middling | Azure | +18 | 68 % | 51 % |
| middling | Crimson | +14 | 68 % | 49 % |
| strong | Azure | +26 | 75 % | 60 % |
| strong | Crimson | +16 | 67 % | 40 % |
| autopilot | Azure | +40 | 83 % | 62 % |
| autopilot | Crimson | +21 | 64 % | 38 % |

With the egg choosing for itself (newcomer, middling, strong): the side that is behind and has no kaiju wins 34, 31 and 20 %, the player
wins 56, 59 and 70 %, the lead changes about three times, 2 matches in 720 are walkovers. A side has its kaiju on its feet for about 2:20
of the four minutes.

What else was tried, and why not:

- **It gets up wild.** Its side wins 50 to 60 %, and a kaiju of Crimson's is worth nothing (0 to 5 points).
- **It gets up wild, and is twice as hard to knock down.** 70 % on average, but 78 to 93 % for Azure's and 41 to 65 % for Crimson's.
- **It gets up for the other side.** Its own side wins 31 %.
- **Wild only after the second fall.** 82 to 87 %: too few matches have a second fall.
- **Down for 90 or 120 seconds.** 73 to 75 % and 60 to 64 %; 105 is between them.

## Once more on release d363e85b

The tables above were measured before the first-life changes were merged. 120 seeds in every row with them (give or take 9 points of a
percentage, more for the side that is behind: about 60 matches in a row):

| Player | Wins without any kaiju | Wins, the egg choosing | The same with -secondHalf | Behind without it wins | The same with -secondHalf |
|---|---|---|---|---|---|
| newcomer | 60 % (before 52) | 69 % | 73 % | 12 % | 14 % |
| middling | 65 % (49) | 69 % | 69 % | 11 % | 20 % |
| strong | 72 % (57) | 88 % | 83 % | 6 % | 13 % |

The kaiju's side wins 80 to 82 % without the rule and 70 to 76 % with it, as before. But the player's side is now the stronger one, and it
gets the egg more often (72, 78 and 88 %), so a side that is behind without the kaiju is mostly Crimson and wins less than in the tables
above.

## Is it still open near the end?

Release 3c78fd31, enemies on Balanced, 312 matches a player, every class as often: `tools/data/run-matches.sh --player middling` (and
`strong`), then `tools/data/match_report.py`. A second on the hill is one point, so a gap can be caught while it is not larger than the
seconds left. Give or take 5 points of a percentage.

| Time left | Gap in the middle match | The player's side leads | Can still be caught | The lead changes after that | Who leads then wins |
|---|---|---|---|---|---|
| middling, 4:00 | 10 | 57 % | 100 % | 85 % | 56 % |
| 2:00 | 31 | 80 % | 100 % | 45 % | 78 % |
| 1:30 | 30 | 80 % | 92 % | 39 % | 77 % |
| 1:00 | 32 | 77 % | 75 % | 33 % | 73 % |
| strong, 4:00 | 12 | 66 % | 100 % | 75 % | 66 % |
| 2:00 | 37 | 86 % | 99 % | 35 % | 87 % |
| 1:30 | 39 | 86 % | 88 % | 32 % | 82 % |
| 1:00 | 42 | 87 % | 64 % | 25 % | 83 % |

Older numbers (a gap of 256 with a minute left, 18 % can be caught) came from a recorder that played with the enemy setting Off.

**Tried and left out: computer fighters who play the clock.** In the last 90 seconds a side that is behind and can catch up goes to the hill
without waiting for company, and a side that is ahead stays there. 336 matches each, without and with it: the lead changes in the last minute
in 39 and 51 % of the middling player's matches and in 22 and 40 % of the strong one's, but they win 61 instead of 74 % and 72 instead of 86 %.
Nearly all of it is one thing: the enemies no longer send somebody after the player. Nobody gathers or carries food then anyway, so the rest
changes nothing. In the last 45 seconds only: 66 % wins, and the lead changes no more often than by chance.
