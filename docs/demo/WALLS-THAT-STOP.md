# Walls that stop (`-tallWalls`, off)

In a sandbox match the hut is off, so a Builder has the pieces of hut level 0: short walls, which a jump clears. With the rule on, the second
press on a short wall raises the whole wall: 120 health, 60 seconds, 2 wood for both presses. It is off until the owners decide.

## The rule

- The first press is as before. The second, aimed at the same wall, raises every square of it that still stands. Before, it raised one square.
- The other side cannot jump it. The builder's own side can, as it jumps a short one. Without that, 2.95 fighters a match were stuck for more
  than 3 seconds instead of 0.50 (20 matches), nearly all of them his own friends at the bridge end on the way to the hill.
- Refused: where somebody stands on it, and where it would cut off ground (more than 3 squares, or anybody at all). The 7 steps round the hill stay free.
- Blows to break one square, other side's wall: Healer 6, Demolitions 5, Warrior, Farmer and Builder 4, Miner 3. His own, at half damage: 12, 9, 7, 8, 7, 5.
- Computers walk round it when that is at most 12 squares longer, else they strike one square until it falls (3.3 to 4.9 s in the test). A
  computer Builder raises his own only while an enemy comes at it, one at a time.

## What was measured

300 matches in every column, the same seeds off and on, Balanced. The stand-in puts a wall between himself and an enemy every 8 seconds at most
and presses twice. `tools/data/walls.sh`, `tools/data/walls_report.py`.

| Builder | newcomer off | on | middling off | on | strong off | on |
|---|---|---|---|---|---|---|
| his side wins, % | 42.5 | 47.8 | 55.8 | 56.7 | 69.0 | 73.2 |
| difference, seed by seed | | +5.3 ± 8.0 | | +0.8 ± 7.1 | | +4.2 ± 6.2 |
| walls built a match | 13.3 | 12.5 | 16.4 | 16.0 | 14.0 | 13.4 |
| second presses a match | 9.7 | 10.7 | 8.5 | 12.1 | 8.7 | 10.0 |
| squares broken by blows a match | 5.4 | 4.8 | 7.1 | 6.5 | 5.6 | 4.8 |
| anybody stuck over 3 s a match | 0.96 | 1.34 | 0.94 | 1.19 | 0.81 | 0.86 |
| of those, within 2 steps of a wall | 0.16 | 0.22 | 0.15 | 0.16 | 0.12 | 0.11 |

No difference in wins is larger than chance. Nobody was shut in, and nobody stood at a wall for 3 seconds without a blow. A middling stand-in who
builds only what the computer's plan asks for (2 walls a match) wins 65.7 off and 65.0 on. A Warrior's matches are the same to the last
point (90.7): no computer Builder is on the field at the start of a demo match, on either side.

## What it does not do

It ends the hop, not the run. Of the computer enemies who come to a short wall, 67 % are past it, after 1.02 s; of those who come to a tall one,
70 % are past it, after 0.96 s, because on open ground they walk round three squares. Five squares instead of three (60 matches): 71 %,
after 1.16 s. A tall wall holds somebody only where there is no short way round. How that feels by hand has not been tried.

Film: `-demoTour -tourPart tall-walls`, without and with `-tallWalls`.
