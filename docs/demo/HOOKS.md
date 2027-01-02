# Demo tools: who owns what, and how to plug in

The demo tools live behind one switch, `DepthConfig.Demo.On`, which is off by default. Only a sandbox match
(`MatchMode.Sandbox`) turns it on, on that match's own config. While it is off, `World.Demo` is null, nothing is
hashed, and every hook returns its input, so normal, online and recorded matches are unchanged.

```
panel button or key  ->  DemoHooks.Queue(world, command)      (between ticks)
next tick            ->  DemoHooks.BeginTick                  (applies every waiting command, oldest first)
                     ->  <Lane>Apply(world, command)          (your file)
every tick           ->  <Lane>Step ... the game's systems ... <Lane>EndStep
```

Two rules keep the match repeatable:

1. View code reads the `World` and never writes it. Ask through a command.
2. Sim code uses no clock, no `UnityEngine`, and no random source except the world's own.

## Files per lane

Edit only your own. If you need a line in a shared file, ask the Foundation owner.

| Lane | Sim file | Panel rows | View files |
|---|---|---|---|
| Foundation | `Sim/Demo/` (all but the lane files), every line ending `// demo-hook`, `Net/ConfigHash.cs`, `Net/StateHash.Generated.cs` | `Runtime/Demo/DemoPanelRows.cs` | `Runtime/Demo/DemoBuild.cs`, `Flow/PlayModes.cs`, `Flow/GameFlow.cs`, `Replay/ReplayCapture.cs`, `Editor/Build.cs`, `Hud/GameHud.cs` after landing |
| 1 Roster | `DemoHooks.Roster.cs` | `Rows/RosterRows.cs` (Order 100 to 199) | `ActorViews.cs`, `Scoreboard.cs`, `KillFeed.cs`, minimap |
| 2 Biomass | `DemoHooks.Biomass.cs` | `Rows/BiomassRows.cs` (200 to 299) | `Runtime/Input/*`, `CarryProp.cs`, `CargoView.cs`, `CarryWeightHud.cs` |
| 3 Kaiju | `DemoHooks.Juvenile.cs` | `Rows/KaijuRows.cs` (300 to 399) | `JuvenileView.cs`, corruption readout, camera-follow button |
| 4 Menus | none | `Rows/MatchRows.cs` (400 to 499) | `Runtime/Menu/*`, `Runtime/Menus/*` including `DemoPanel.cs`, `Hud/Style/*`, `Flow/OverlayRegistry.cs`, `TitleScreen.cs` |
| 5 Feel | `DemoHooks.Feel.cs` | `Rows/FeelRows.cs` (500 to 599) | `View/Anim/ActorAnimator.cs`, `HitFeel*`, `CombatFx.cs`, clips |
| 6 Proof | none | none | `.github/`, `tools/`, `docs/testing/`, existing test files |

Paths are under `Assets/_Game/`. New sim tests go in `Sim.Tests/Demo/<YourLane>Tests.cs`; start from `DemoKit.Sandbox()`.

## Hooks

Each lane's sim file already has these as empty methods. Fill them in; the calls are in place.

| Method | When it runs | For |
|---|---|---|
| `<Lane>Rules(cfg)` | once, last, when the sandbox config is built | switches your lane needs |
| `<Lane>DemoState.Init` / `Reset` | world created / world reused | size arrays / clear them |
| `<Lane>Apply(w, c)` | start of the tick after the press | your commands |
| `<Lane>Step(w, dt)` | each tick, before every game system | timers, held states |
| `<Lane>EndStep(w)` | each tick, after every game system | reacting to what just happened |
| `RosterBotFrame(w, id, frame)` | after a bot has decided, before it acts | freeze: blank the frame |
| `RosterHoldsKaiju(w)` | each tick | true = the kaiju does nothing and the egg cannot hatch |
| `RosterHoldsClock(w)` | each tick | true = hill score, whistle and match time stand still |
| `RosterHoldsRespawn(w, id)` | each tick for a fighter that is down | true = it stays down (a benched slot) |
| `BiomassSpeedScale(w, id)` | movement | walk speed multiplier for the load; 1 = no change |
| `FeelSpeedScale(w, id)` | movement | the same, during an attack; the two multiply |
| `BiomassCarryCap(w, id, cap)` | gather, bank, hand-off, the "hands full" message | the cargo limit |
| `BiomassMeatCap(w, id, cap)` | meat pickup and hand-off | the meat limit |
| `BiomassNodeCost(w, id, node)` | one unit gathered | charges used; 0 = the bush never empties |

## Add a command

Kinds are in `Sim/Demo/DemoCommand.cs`, and most of yours are there already. The hundreds digit routes a kind to its
lane. Add new ones at the end of your own hundred and never renumber: the values are part of the match fingerprint.
`DemoCommand` carries `Actor`, `Class`, `Amount`, `X` and `Z`.

## Add a panel row

Call `DemoPanelRows.Add` in your own `Rows/*.cs` file, in `Register()`. A row is data: text, buttons, and a `Look`
that says which kind of part it uses (none = a line of buttons under the heading), never colours or sizes. `On` marks the
choice that is on now, `Note` puts a few words beside the heading, `Under` a line below. Rows
with the same `Section` need neighbouring `Order` values to share one heading.

## Worked example: HATCH NOW

The sim side (`DemoHooks.cs`; yours goes in `<Lane>Apply`):

```csharp
if (c.Kind == DemoCommandKind.HatchNow && !w.Match.Hatched) w.ForceHatch = true;
```

The panel side (`Runtime/Demo/Rows/KaijuRows.cs`):

```csharp
DemoPanelRows.Add(new DemoPanelRow
{
    Id = "kaiju.hatch", Section = "KAIJU", Order = 390, Look = DemoRowLook.Aside,
    Under = c => c.World.Match.Hatched ? "It has hatched. Restart to change this." : "The egg is waiting.",
    Buttons = new[]
    {
        new DemoPanelButton("HATCH NOW", c => c.Send(new DemoCommand(DemoCommandKind.HatchNow)), c => !c.World.Match.Hatched),
    },
});
```

The test (`Sim.Tests/Demo/DemoFoundationTests.cs`, `ACommandWaitsForTheNextTickAndThenActsOnce`): queue it, check nothing
changed, run one tick, check it hatched.

## Add state

Put public fields in your `<Lane>DemoState`. They join the match fingerprint, so regenerate the file; never hand-edit it:

1. Run the no-Unity tests with the filter `StateHashCoverageTests`. It fails with "STALE" and writes
   `Temp/ci/StateHash.Generated.cs`.
2. Copy that file over `Assets/_Game/Net/StateHash.Generated.cs` and run it again. It passes.

Two lanes adding state will conflict in the generated file. Do not merge it by hand: regenerate after the merge.

## Add a knob

Put it in your `<Lane>DemoConfig` with a one-line summary. Every config field needs a row in the tuning index, or
`TuningIndexTests` fails. Run that test: it writes `Temp/balance/TUNING-INDEX.md`. Copy it over
`docs/balance/TUNING-INDEX.md`; never add the row by hand. After a merge, regenerate it.

## Run the tests

- With dotnet: `tools/ci/sim-tests.sh`. On a Mac without it: `tools/ci/sim-tests-mac.sh --library <a Unity Library folder>`.
  Add fixture names to filter; `--all` includes the slow ones.
- These pins must never move: `SimVersionTests`, `BotDifficultyTests`, `CombatFeelTests`, `B15RulesTests`,
  `SimPhysicsSoakTests`. If one does, a demo change leaked into the normal game: find it, do not re-pin.
- Three tests that were red since the starting commit (078b7648) asked one match, or eight fights, and got luck for an answer. They ask the
  same over many now: `CrowdSeenTests` (fused bodies and trembling, 120 matches) and `PlayerSeatDuelTests.S45_MiddleClasses_Mixed` (48 fights a
  pair). How the limits were chosen, the old numbers and what is still not solved: `docs/testing/DEMO-BASELINE.md`.
- `SimTickCostTests.HeavyTicks...` measures speed: it fails on a busy machine, and its limits come from the CI runner. The release is no slower
  than the starting commit.
- `DemoSoakTests` plays whole sandbox matches with bots. Run it after any sim change.

## Notes per lane

- **Lane 1.** The world is built with a fixed number of fighters, so spawning means waking a benched slot. Raise the
  *default* of `RosterDemoConfig.SpareSlotsPerTeam` (0 now) once you can bench them; setting it in `RosterRules` is too
  late, because team size is read first. Until they are benched, spare slots play as normal bots, on both teams.
- **Lane 2.** `CarryCap` must stay at or below `int.MaxValue`. A knocked-out fighter's load is in `Actor.LostCargo`.
  `SimDriverBehaviour` clears attack and ability while the panel is open, so those two never fire from a panel click.
- **Lane 3.** Late in a match the big kaiju can stand in the narrow way out of a base and pin bots there for 10 to 20 s. The
  normal game does this too. The full corruption system is off. The number on screen is `Match.Instability`. The egg still hatches at
  the normal time.
- **Lane 4.** Start a match with `PlayFlow.StartSandbox(classId)`. `DemoBuild.On` says whether this is the demo build.
  `DemoPanelView` draws the panel from the rows; the look itself is `Menu/MenuLook.cs` and `Menu/WoodSprites.cs`, only in
  the demo build, and its pictures come from `tools/art/menu_parts/export.py`. To restyle the panel, replace the view only. Keep `DemoPanel.IsOpen`, `OwnsF1` and `KeepMouseOffTheFight`,
  which the camera, the debug box and the driver read, and never set Paused from the panel.
- **Lane 5.** Fighters already have combat feel and physics feel on; critical hits and hit-cancels are off.
- **Lane 6.** `Build.cs` takes `-demoBuild`. In `.github/workflows/unity-ci.yml` add an input and extend the player
  build's `customParameters`:

  ```yaml
      demo:
        description: "Build the demo player (-demoBuild)"
        type: boolean
        default: false
  ```
  ```yaml
          customParameters: -buildCommit ${{ steps.stamp.outputs.sha }} -buildCount ${{ steps.stamp.outputs.count }}${{ inputs.demo && ' -demoBuild' || '' }}
  ```

  The player's log says `[CriticalMass] demo build: on` when it worked.

## What a sandbox match changes

`Sim/Demo/DemoRules.cs` is the list. Off: hut and its choices, stations, coins and power-ups, wood and stone sources,
events, comeback, kaiju types, full corruption, pings, hit-cancel, critical hits, class moves (except TNT on its own key),
and both idle take-overs. The hut must stay off: with it on, the Miner can no longer place ground. Falling pillars have no
switch and stay on. The clock is a normal match's 8 minutes with the hatch at 4:00, five a side, and each team starts with 999 wall
wood because gathering is off.

- **Free play.** The first time the demo board opens it sends `BoardOpened`. From then on the match has no whistle
  (`DemoHooks.FreePlay`), `Match.GetMatchClock` has endless time left, and the clock box says "Free play". Anything new that
  acts on the last minute must ask one of the two. A restart brings the clock back.
- **The guide.** `Sim/Demo/GuidedMatch.cs` decides the step (it only reads the match, so it is not in the fingerprint),
  `Hud/Demo/DemoGuide.cs` has the words, `View/Demo/GuideGroundView.cs` the ring, the arrow and the dots on the ground. Every match
  until the hatch, whoever played before: the hill, and nothing else in the first 30 seconds (`OneThing`: no tip, no other mark), then the egg.
  The pillar is a line of 8 seconds for who has been on the hill and stands beside one where a blow makes a ramp. Behind the switch `FirstMinutes` (off; `-firstMinutes`):
  three quiet seconds, who you are, one job of your class with a ring in the world, dots from a load to the egg, the loading words.
  What the player did in two matches is passed over until somebody goes back to the title. Off: pause page or Game settings
  (`GameSettings.GuideOn`). `HillOpens` (off; `-hillOpens`): nobody holds the hill or
  scores in the first 15 seconds (`DemoConfig.HillOpensAfter`, 0 by default). The page with all controls opens only when asked for, never by itself.
  `GuideHatch` (off; `-guideHatch`, needs `FirstMinutes`) lets the hatchling in the corner say the same words instead of the goal line.
  No line names F1, the demo tools or what they set.
- **The grown kaiju close by:** his skin and light are 2048 (`ArtImportPostprocessor.KaijuSkinMax`), the young ones' too, the egg's 1024; Very Low and Low
  load all of them at half that (the mip limit group `KaijuClose` in the quality settings), the soft edge of his moss is the alpha of
  `Kaiju_Grown_Corrupt`, and `CMToonKaijuMoss` draws that edge where a texel is wider than a pixel. Films: `kaiju-close`, `young-close`.
- **Whose kaiju:** `KaijuSide` (off; `-kaijuSide` in a film): a ring in its side's colour under the hatched kaiju, closed and double for Azure, toothed
  for Crimson; none under the young one. Down, the ring is a clock, stars go round over it and the word says "Back in 32" (`View/Demo/KaijuSide.cs`).
- **A knot from above,** two looks for the owners, each alone. `ClearKnot` (off; `-clearKnot` in a film): no team colour over the face, hair, hat and
  weapon of a painted fighter; a share of it on his pack and broad back (`<Class>New_Back.png` says where), the rest as before. `PlayerOnTop` (off;
  `-playerOnTop`): from above the player's own fighter lies over those within 2.6 m, not beside the kaiju or behind a wall. A shader
  that draws his renderers and looks at the depth has `_OwnNear` and uses `CMOwnNear.hlsl`; the number comes with his renderers. Film `-tourPart clear-knot`.
- **Struck walls:** a struck piece is the same stone with one crack that grows (`StoneCracks`); the walls of the map break in two blows, so the first shows the last
  step. Rock that cannot break answers with sparks and words only. Film: `-demoTour -tourPart cracked-stone`.
- **What can be broken** `WeakWalls` (off; `-weakWalls` in a film): one sign on the walls of hill and shrine, a Builder's whole low wall and a standing pillar
  (`WeakSign`: hairline, one stone out of line, loose stones at the foot), put into the whole mesh at load; a struck or broken one has other meshes, without it.
  A Builder's wall beside a hole or the end of the island has a second ready mesh whose loose stones lie inside its cell (`BuilderBlocks.BesideHole`).
  The hill's rock that never breaks loses its joints (`GrownStone`). Film: `-demoTour -tourPart weak-walls`.
- **Under the islands** (`IslandSkirt`): every face of the heavy rock carries its mark (`PaintedRock` or `PlainRock`) plus its depth in UV4.y, the cap underneath too;
  a face without it gets the pale paint of the old thin rings (`CMCliff`) beside the dark one and stands out as a grey triangle. Film: `-demoTour -tourPart falls-feet`.
- **Zoom from above:** `ViewZoom` (off; `-zoomAbove`; `Camera/ViewZoom.cs`): the player's own distance in the view from above, 0.77 to 1.3 of the usual one,
  which is the start and the middle. Wheel (the Builder keeps it for the tools), `-` and `=`, D-pad down in steps. Kept as `cm.camera.above`. With it on, the
  step back in a fight and at the hatch is not taken. Film: `-demoTour -tourPart zoom-above -zoomAbove`.
- **Jump and dash:** `MoveHints` (on; `Hud/Demo/MoveHints.cs`) names the key on the prompt when the move helps (`Sim/Demo/MoveCues.cs`, which only reads the match): "jump over it"
  at a short wall or the nest's stones, "dash to get there faster" on a free stretch of the way to the hill in the first 40 seconds or "dash to dodge" when an enemy comes near. With nothing low in front of him nothing is said of the jump. Six seconds, once more later, never a third time,
  and never to who has used it, until somebody goes back to the title. `MovesCorner` (off; `-movesCorner`): both keys and the dash's seconds in a small box over the swing and the skill, and both keys in a second row on the loading card.
- **In reach:** the first time a blow would land, the prompt says "In reach: [key] hit now" (`MoveHints`, on), by the rules of jump and dash and before them: six seconds at most, gone a second after the
  enemy is, once more later, and never to who has hit somebody. `ReachCues.Lands` (`Sim/Demo/ReachCues.cs`, only reads) asks whether he is still within reach when the blow lands, not only at the press: of a
  Warrior's presses with an enemy within reach who runs away, none lands while he stands and about one in four while he follows. `InReach` (off; `-inReach`): that one enemy gets a light, thicker line round his
  body with a short pop and a closed ring, in place of the small corner frames. Film it with `-demoTour -tourPart in-reach`.
- **Walls that stop:** `TallWalls` (off; `-tallWalls`; `DemoConfig.TallWalls`, `Sim/Demo/DemoHooks.TallWalls.cs`): the second press on a short wall raises the whole piece to a tall one. The other side cannot
  jump it, the builder's own side can; it is refused where it would cut ground off. Computers go round it or break it (`BotSteer.MeetTallWall`). What was measured: WALLS-THAT-STOP.md. Film: `-demoTour -tourPart tall-walls`.
- **The last act:** `LastAct` (off; `-lastAct`): a kaiju knocked out late is up with a minute to go, and after 15 seconds when it falls inside the last
  minute (`DemoConfig.LastAct`, `Sim/Demo/DemoHooks.LastAct.cs`). Not in free play. Measured with `tools/data/last-act.sh`.
- **It wakes up first:** `KaijuWakes` (off; `-kaijuWakes`): for its first 5 seconds and while it grows up the hatched kaiju neither strikes nor chases
  (`DemoConfig.Waking`, `Sim/Demo/Kaiju.Waking.cs`). Its face is sleepy as long. When the grown one has roared it walks unsurely for `Unsure` seconds, from `Pace` up to its full speed, and still fights
  nobody; the picture's walk is made of the same number (`DemoHooks.KaijuFirm`), so it can strike from the moment it walks firmly. With `HatchMoment` the picture keeps the rule's time. Measured with `tools/data/waking.sh`.
- **Every line can be done.** `Sim/Demo/DemoAsks.cs` says what each step of the guide and each class's goal asks for, with which button, and which event
  shows that it is done; the demo has its own class goals (`MatchWords.ShortGoals`), because the hut is off. `GoalsDoableTests` plays every ask in real
  matches (no Unity needed), `DemoAskWordsTests` holds the words against the list. A new line without an ask, or one nobody can finish, fails.
- **Computer fighters:** `DemoConfig.Bots` (`DemoHooks.Bots.cs`). `StepIn` is on: at five a side they wait less at the hill, fight whoever is
  at arm's length and turn on a chaser. How hard the other side plays: balanced; for the owners to choose with `-reds off`, `-reds gentle` or
  `-reds hard` (`Runtime/Demo/RedsPlay.cs`, `BotsDemoConfig.Play`): more of them play at Normal while the player's side leads, fewer when it is
  behind, and both sides fight for the egg. Gentle, Balanced and Hard also have: `FightOn` (nobody turns his back on an enemy beside him),
  `Regroup` (the enemies come back to a lost hill together: up to three, waiting at most `RegroupSeconds` just outside it) and the visits
  (`VisitAfter`, `VisitBySight`: one enemy comes when the player has been alone; he knows only what one of them has seen, and nobody is sent
  to the player's base). While the player's side is behind, the first two rest (`EaseBehind`; not at Hard). At Balanced and Hard a lead can
  raise them past Normal to Hard, one at a time. `-reds balancedBefore` is Balanced without all this, as the first newcomers played it.
  For the first minutes: `CallBehind` (before the hatch the side that is 15 points behind, either one, comes to the hill with everybody until
  it is half as far behind), `ScoutAfter` (nobody has seen the player in the first 8 s of his life: one enemy looks at the egg, then at the bushes), `VisitRound` (a visitor
  who sees him past the end of a wall walks round it instead of to and fro), `LetGoAfter` (away from the hill nobody
  fights him longer than 12 s on end, then leaves him for 6 s), and the
  enemies follow the score from the start instead of after a minute. `-reds balancedSecond` is Balanced without these.
  The first life (`FirstLife`): for 60 s, or until the player has knocked out an enemy and had a breath, one enemy at a time fights
  him, one who plays at Easy, or the one he strikes; in Balanced his friends start at Easy too, so that the hill stays even. Who scores fast
  gets no breath (`FirstQuick`, `FirstSlow`), and with three knock-outs all of it is over. Health, damage and speed are never touched.
  `ScoutFarmer`: against a Farmer the enemy's first look at the egg comes at once. `MeetBack`: while the hill is theirs, one of them comes to
  meet a player on his way back from a knock-out. A Farmer away from the hill (`DemoHooks.Garden.cs`): in the first 150 s an enemy gives up when he runs for 1.5 s (`FarmerRuns`), the nearest friend with free hands comes to help (`FarmerHelp`), and where he was knocked out the enemies leave him alone for 70 s unless he strikes (`FarmerSpare`, the whole match). In Balanced nobody stands beside him with nothing to do (`DemoHooks.Beside.cs`): after 0.7 s near him an enemy strikes, or springs back half a step and comes again with a blow (`Patience`, `Feints`), one who is a little too far for his blow runs that step (`StepsUp`), in the player's first life an enemy holds his blow until 1 s after another one's (`SecondWaits`), and a hurt friend does not leave in the first 4 s of a fight with the player, unless he is nearly dead (`StayWith`); `-reds balancedFourth` is Balanced without that. None of this in Hard. `-reds balancedThird` is Balanced without these.
  Off: `GroundWork` (Builders and Miners change the ground), `SharpEnemies` (a fixed number at Normal).
- **The race for the egg:** `EggRace` (off; `-eggRace` in a film): the egg box shows one bar in both teams' colours with both numbers, says when the lead
  flips, and in the last ten seconds who gets the kaiju now (`Hud/Demo/EggRace.cs`). `Hud/Demo/LastMinute.cs` writes "One minute left" by the clock on the screen.
- **Relics and their story cards:** `DemoConfig.StoryRelics`, off. View only (`RelicField.InMatch`); a normal match always has them.
- **A player slides along walls and round corners / jumps the low stones round the nest:** `DemoConfig.Slide` (`DemoHooks.Slide.cs`:
  the switches and every number; the rule itself is `Collide.Round.cs`), `Players` and `JumpStones` on in `DemoRules.ApplySandbox`,
  `Computers` off (measured: no help to them, and it moved the results). Straight at a wall still stops. Tests: `SlideTests`.
- **A player's blows break his own side's walls / take raised blocks down:** `DemoConfig.Breaks` (`DemoHooks.Breaks.cs`), both on in
  every sandbox match (`DemoRules.ApplySandbox`), never in a normal one. To compare: `-noOwnWalls`, `-noHitBlocks`, and then a line for each on
  the panel. Computer players never do either. Numbers: `tools/ci/sim-tests-mac.sh --all WallNumbers`. A Builder's goal line says it once,
  after his first wall, when he walks into one his blows break and no enemy is within 7 u (`GuideStep.BreakOwn`, `GuidedMatch.WallInTheWay`): his own side's
  when his body is against it, the other side's when it lies on his next 3 u. "Wall in your way? Step up and swing", because from behind him nearly every
  piece goes up out of his hammer's reach (`WallPlaceTests`). It goes at once when an enemy comes or the wall falls. The pillar's line too waits until no enemy is near. A short wall has 57 health instead of 60 (`DemoRules.ShortWallHp`), one blow of a Miner.
- **A swing counts on a wall where it touches it:** `DemoConfig.Breaks.TouchFaces`, on in every sandbox match, for everybody, computer players
  too. Walls, crates, raised blocks and a Miner's breakable walls are reached at the face, not at the middle of the square. Only the nearest
  square in the arc counts so; the others must be struck at the middle, as in a normal match, or a wall would fall all at once;
  nothing solid may stand between, and raised ground counts as solid here. Fighters, the egg, the kaiju and TNT are measured as before.
  To compare: `-noWallTouch`. Numbers: `WallTouchTests`, and `CM_TEST_METHOD=WholeMatchesTouch tools/ci/sim-tests-mac.sh --all WallNumbers`.
- **Swings land:** `DemoConfig.Swings` (`DemoHooks.Swings.cs`), off. During a wind-up the feet keep up with the enemy who was within reach at
  the press: no faster than the class walks, at most 0.6 further, the same for every fighter of both teams. Reach, arc, damage and timing stay.
  To feel it: tick Critical Mass, Demo, Swings land in the Editor, or start with `-swingsLand`; the panel then has a line to turn it on and
  off. Numbers: `tools/ci/sim-tests-mac.sh --all SwingsLand`.
- **Aim help and walls** (not a switch): who points at a wall or block he can break and reach hits it; no enemy beside it takes the swing
  over, unless one stands before the wall on that line (`AimWall`, `AimAssistBrain.AtWall`).
- **A kaiju on the hill stops its own team's score:** `DemoConfig.KaijuStopsHillScore` (`KaijuHillRule`), on in every sandbox match;
  a game started with `-kaijuHillScores` is without it, to compare. Only a side's own kaiju, standing in the ring while that side holds the hill: not a wild one,
  not the other side's, not one that is knocked out. While it lasts the line under the score says "Your kaiju is on the hill: no points" (or whose it is), the goal
  line the same with what ends it, and the ring, the flag, the crown and the map show nobody's colour (`HillSays.Colour`). The line at the hatch says the rule once
  before it matters, the voice once a match when it first happens. The results page counts points and not seconds then (`EndFacts.InPoints`), and so does `-reachLine`.
  Pictures: `-demoTour -tourPart his-hill-rule`. Numbers: `tools/ci/sim-tests-mac.sh --all HillNumbers`.

## Where the lanes meet

Tests: `Assets/_Game/Sim.Tests/Demo/TogetherTests.cs`.

- **Number keys 1 to 6 and F2** belong to the class switch in a sandbox match (`RosterKeys`). The Builder picks his tools with the
  mouse wheel there; in a normal match his number keys work as before.
- **A mend or a throw being wound up** lives in lane 5's state, not in `Actor.SwingPending`. Anything that stops a fighter from
  outside (freeze, class switch, bench) must call `DemoHooks.DropCast`.
- **Freeze** holds the bots, the kaiju and the young kaiju. Ask `DemoHooks.BotsFrozen(w)` for anything new that acts on its own;
  `HoldKaiju` lets go for one tick when a frozen egg is hatched by hand.
- **Walking speed** has one product, `DemoHooks.SpeedScale` (load times attack). Do not multiply speed anywhere else.
- **The press whoosh and the ground fan** are turned down in a sandbox match only (`FeelLook.PressGainShare`, `FanFillShare`,
  `FanEdgeShare`). A fan about to hit the player keeps its full outline.
- **Restart** builds or resets the whole world; lane state must be cleared in its own `Reset`.
- **Biomass is never lost.** A fighter who leaves the field (removed, cleared) or is stood up again by a class pick drops his load
  first: call `DemoHooks.LeaveLoad` before emptying his arms. `BiomassTests.BiomassIsNeverLostWhileFightersComeAndGo` keeps the books.
- **The egg.** Who stands at it with a load reads "Hold E to feed the egg" in the prompt and in the goal line, with a bar that fills; after a press that
  was too short "Keep holding". `DemoAsks.AtHand` is the one rule for what holding the button does, for the prompt and for the player in
  `GoalsDoableTests` who presses only what the screen names (`DemoAsks.KeyOf`: in the line, in the prompt, or beside his weapon). At the egg the
  button never passes the load to a Farmer. A throw at the egg goes into it (`DemoHooks.ThrowFeeds`: in reach, and the pointer on it or the line of the throw
  within `EggAimSlack` of its middle) and counts as fed when it lands. One that misses finishes no step: the line says "Missed" (`DemoHooks.Loose`) until it is picked up, for 12 seconds.
- **The goal of a class.** While a player has not done it once, it is his goal line whenever the guide has no step for him and nothing is more urgent (`DemoGuide.GoalOpen`, `DemoHudWords.Line`), and a mark leads to the nearest thing it names: a bulb that has something, a cracked wall by the hill, a hurt friend (`GoalMark`; at the edge of the screen in `GameHud`, on the thing itself in `GuideGroundView`). The hill and, for whoever holds something, the egg have marks of their own. Bushes have no berries and duller leaves in the demo (`CrownMesh.InTheDemo`), so that only a bulb looks ripe. After the first half minute the goal of his own class comes before the bulbs, for up to 30 seconds (`GuidedMatch.OwnFor`).
- **The Farmer's line.** Before the hatch it is his egg, from the first second after what wins (`DemoHudWords.FarmersEgg`, without the first minutes): the nearest bulb; at the bulb until he holds three (`WorthTheWalk`, `HudState.AtBulb`); then the egg. Once he has fed it himself in this match and his team leads there, it is the hill like for everybody, and after the hatch too. The other five start with the hill, where what they are best at is done.
- **Too early at a bulb or the egg:** "One step closer to the bulb", "Closer to the egg" (`WhyNot.TooFar`, up to 4 m past the reach).
- **Calm words:** the line under the score, the ring, the flag, the crown, the map and the goal line all ask `HillSays` who has the hill, so they never say two things. A change is shown at once; only when the
  hill changes three times or more within a second does the next one wait for all of them together (`HillCalm`), at most a second. Only the reason why the same side scores holds two seconds (`ChipHold`); the hill that opens, the last 30 seconds and the end do not wait, and the numbers in the line are always those of now. In a fight (`HudState.InAFight`: an enemy he can see within 8 m, until 2 s after, or low health) the
  lines about what he carries or threw (`DemoHudWords.LoadWaits`, but not at the egg) and about the bulbs wait; a Farmer away from the hill then reads nothing, everybody else the hill. An answer to a press is shown in the quiet first seconds too (`DemoMessages.MayShow`).
- **Both teams in the ring:** the line under the score says why one of them scores all the same: "More Azure on the hill: they score", or "Azure is stronger there: it scores" when it is not by heads (`MatchScreenTwo.Why`).
- **"Wild 4%":** the last line of the egg box says "100%: it hits us all" for eight seconds when the number first moves, and again when it has risen by ten (`WildNews`).
- **Finding the hill.** Nobody is told to stand anywhere. The goal line goes by where he is (`DemoHudWords.Line`, `HudState.OffHill`, `BesideHill`, `OnPad`, `Still`): "Go to the hill" with the metres and a turning arrow, "This is your healing spot. The hill is that way" on the round pad of his base, "You are on the hill: your team scores" only inside the ring. The line, the mark at the edge of the screen and the trail all ask `HillGuide`, which asks `HillWay` (the way that can be walked), so they never point different ways. The mark stands near the edge on that side, clear of every box and of his own body (`HudEdgeMarkers.NearTheRay`, `DemoHillMark.MyBody`; with the hill straight behind him in third person it stands beside his legs). For the first 4.5 seconds the line says what wins. Somebody who stands still for 10 seconds in his base is sent to the hill again, unless the goal of his class has a mark of its own. `FindTheHillTests` starts on the pad, knows nothing of the map, follows only the arrow and has to be on the hill within 25 seconds, as every class. The hill's mark also keeps off the kaiju that is drawn (`DemoHillMark.KaijuBody`, `HudEdgeMarkers.Beast`, `OffTheKaiju`): off head and chest at any time, off all of it from the held breath to the end of the roar (`HatchMoment.OnStage`), and then it is put away when there is no room; the other marks at the edge keep off head and chest.
- **How to turn the camera** (`CameraTurnHint`) is said for 8 seconds in all, then not again until the next player, and never from ten seconds before the hatch until the kaiju has roared (`HatchMoment.NoHints`).
- **The way in the world.** `HillTrail`, off, for the owners: painted arrowheads from his feet along the way and a banner in the holder's colour at the hill, until he has been there once; back when he gets no nearer for 10 seconds. Start with `-hillTrail`; film with `-demoTour -tourPart find-the-hill`. Pictures, painted over the game: `docs/demo/find-the-hill/`. There is also one proposal for the healing spot, as a picture only.
- **The way to the egg.** `EggTrail`, off, for the owners (`-eggTrail`; `View/Demo/EggTrail.cs`, drawn by `GuideGroundView`, the mark in `GameHud`). While he carries biomass and the egg
  can be won (not hatched, not locked wild) the guide's lime dots lead from his feet to the egg in every sandbox match, along the guide's own flow field to the egg (walkable squares and
  height steps only; built again at most once a second when the ground changes, never per frame); where the field has no way or a step would land on ground nobody walks on, the dots
  stop there, never a straight line over a hole or water. They are solid discs with the prop's ink line, so lime reads on the grass. After two feeds of his own in a sitting
  (`EggTrail.FedThisSitting`: a static in memory, never saved, 0 again when the game starts) they are not drawn. The egg's mark stands beside the hill's from the first second the
  hill's does, empty hands or not; the hill's is placed first, its mark over the hill too (`HudEdgeMarkers.Keep`), so the egg's slides along the edge or waits. Off: no object,
  one boolean a frame, the first-minutes dots as they were. Film: `-demoTour -tourPart egg-trail` (`egg-trail`, `egg-trail-on`, `egg-trail-on-low`).
- **The first start.** Two questions for the owners, both off. `ClassFirst` (`-classFirst`): the very first PLAY opens the class page with the Warrior chosen, one press goes on; later ones go straight in with the last class (`PlayNow.Go`; `-sandbox` and films never stop there). `HealSpot` (`-healSpot`): the ring of both start pads is plain stone and the cross is green (`HealSpot.Paint` on the model's points, in `WorldView`), and small green crosses rise from whoever the spot is healing (`HealSpotView`, the rule's own question). Film them with `-demoTour -tourPart heal-spot,class-first`, with and without the switches: the pictures have the same names.
- **Words where somebody looks for them.** The line over the six faces on the knocked-out board names the face under the mouse, or the one the keys or a controller are on (`KnockedOutWords.Says`). The pause page has CONTROLS, and that page names what the class's own button does in this match (`ControlsCard.AbilityOf`). Under the six faces stand their names and one word each (`KnockedOutWords.Does`).
- **What the second kaiju is** (`YoungNews`, `Hud/Demo/YoungNews.cs`; on, with the guide): the first time in a match that the young kaiju is within 12 u of the player and on his screen, the goal line says "The young kaiju is on nobody's side" for four seconds.
  A fight, a kaiju after him, a knock-out, a countdown, news or another sentence on the line makes it wait. Three matches of a sitting, then he knows it. If the young kaiju ever gets a side or hurts somebody, this sentence has to change.
- **What nobody found out by himself** (`FirstLines`, `Hud/Demo/FirstLines.cs`; on, with the guide, not with the first minutes): when the first point falls, once in a match and only while that side holds the hill,
  "Your team holds the hill: 1 point a second"; and after the first half minute, for every class, once he has been on the hill, in a quiet moment and with empty hands: "A giant sleeps in the egg: the kaiju", "Feed it more than Crimson
  and it fights for you", "Hold E at a glowing bulb, then feed the egg" with the mark at the next bulb. A fight makes it wait. Two matches of a sitting, then he knows it. Until he has fed the egg the prompt says "glowing bulbs" and his
  first load "Glowing bulbs are biomass. Feed them to the egg" (`HudState.NewToFood`). Who feeds the egg before he has heard of it (a Farmer: his own line leads him
  there) reads once, when he is calm again and in place of his line, "You fed a giant. Feed it most and it fights for you". Food that nothing eats any more: the line says so and how to drop it, then the box and the prompt go.
- **Three choices for the owners, each off.** `YourNumber` (`-yourNumber`): the gold "YOU" beside the number of his own side in the score box. `HillFree` (`-hillFree`): on a hill that his side holds unchallenged for 2.5 s with a friend
  in the ring, the goal line names the friend's class and where he is of use: "Your Warrior holds the hill. Feed the egg" (the other side has fed more; the arrow goes to a bulb), "... Guard the egg" (an enemy whom his side sees brings food),
  "... You can go". It goes the moment the friend leaves or an enemy comes, and whoever went because of it is not called back to the hill for 20 s while it stays true. `GuardNest` (`-guardNest`): near the egg, a mark over the one enemy who
  brings it food, and once "Knock out Crimson's carrier: the food falls". It does not say that a blow stops the feeding: a blow starts the 0.4 s again and he keeps the food; who holds the key has fed before the next blow. Films:
  `-tourPart my-number`, `hill-free`, `guard-nest` (`DemoTour.PlainWords.cs`; with the switch: the set's name with `-on`), from above, at the normal and at TV size.
- **The Miner's block.** With a block in hand at a hole the line that it fills the hole comes whatever else he carries and in the first half minute too (`DigWords.FreeAtAHole`); only a fight, a kaiju or the last seconds go first. The dig key with
  the tool on "place" and no block says "No block to place: dig one first" (`WhyNot.NoBlock`).
- **The classes after the first knock-out of a match.** When he comes back is the match's own business: five seconds, whatever he reads or picks. Then the row of faces stays (`ClassSelect.Staying`, `KnockedOutBoard.Stay`) until he picks or
  plays on (`KnockedOutWords.Plays`). In a sandbox match a click on a face (or a controller's A) is the same command as its key, 1 to 6, and changes him there and then, down or standing (`ClassSelect.AtOnce`). In another match the rules take no class from somebody who stands, so a pick then is kept for the next time (`ClassSwitch.Request`). The row says which (`KnockedOutWords.ForNow`, `ForNext`). Later knock-outs as before.
- **The wait of the dig key** (`DigKeyWait`): the bomb, small, on the player's card between the health and the swing, with the seconds on it, only while it counts; the Healer's cleansing the same. Ready, the prompt says the key.
- **The line over the six faces** is about the golden one. Only the mouse on a face or a controller's ring makes it speak of another (`KnockedOutBoard.About`); with the keyboard the faces have no steps, because A and D are the keys he walks with.
- **Find me in a crowd.** `FindMe`, off, for the owners (`-findMe`; `View/Demo/FindMe.cs`): with three others within 3.5 u his ring and the YOU sign are larger and the line round those beside him is thicker; it eases in and out and never
  blinks. Film: `-demoTour -tourPart clear-knot -findMe`, beside `clear-knot` (`find-me-on`).
- **What happened to him, in a line.** `SelfNews`: "The egg ate 8" whenever it took something from him (the number over the egg and the egg's own pulse are as before), the first shield of a match ("Shield up: blocks hits from the front", then that it comes back), and who knocked him out once he stands in his base again. A throw from beside the egg goes into it wherever he points (`DemoHooks.ThrowFeeds`, as near as for feeding by hand). The tag over a fighter says whose hit was blocked (`ActionTags.Whose`). The kaiju's bar keeps off the boxes of the screen with its word (`KaijuMoments.ClearOfBox`).
- **The other side's kaiju.** The computer fighters of both sides keep the hill when the other side has it (`DemoConfig.KaijuSense`, `DemoHooks.KaijuSense.cs`, on in every sandbox match; `-kaijuHunt`: as before). At most three hit it, from nearby, and only if it is nearly down, or three are near it and nobody else is on the hill, or a person on their side hits it: then his friends near him join. They hit it from the hill's side and step out of its slam. The goal line says "Hit it together to knock it down" (`DemoAsk.KnockItDown`), and "Keep away from it" only about a wild one. What it changes: `docs/demo/SECOND-HALF.md`.
- **The stomp.** In its ring he reads "Stomp! Get ready", and "Jump now" only when a jump begun 0.1 to 0.4 seconds later is in the air at the blow (`StompCue`, from the real ticks to the blow, the flight from
  where he is and the pace: about 0.7 s before it lands at normal pace). Somebody who walks in later than that is not told to jump any more.
- **A dash is named only where there is room:** `MoveCues.DashReady` asks the dash's own path (`Dodge.HasRoom`), and the words go away while he faces a wall (`MoveLessons.Waits`).
- **A rule for the second half**, off, for the owners: `SecondHalf` (`-secondHalf`, `DemoConfig.SecondHalf`, `DemoHooks.SecondHalf.cs`). A side's kaiju that the other side knocks out is down for 105 seconds instead of 60, and the banner says "The kaiju is down. Now nobody has it" (`DemoHudWords.Fell`) and its box "Nobody has it now" (`MatchScreenTwo.SideLine`). Off it is in no fingerprint and changes nothing (`SecondHalfTests`). What it changes: `docs/demo/SECOND-HALF.md`.
- **A Farmer's round.** Until the hatch his line is the egg, round after round: "Hold E at a glowing bulb, then feed the egg", and once he has fed it "The egg wants more. Hold E at a glowing bulb" (`DemoGuide.FetchMore`), with the mark at the nearest bulb as long as his hands are empty. At the bulb he reads "Keep holding E: fill your arms first" (`DemoGuide.FillArms`) from the first piece to the seventh, until he has once carried eight (`HudState.HasFilled`), not in a fight and not in the last 30 seconds before the hatch. "Go to the hill" comes back only when the other side cannot catch up at the egg (`HudState.EggSafe`: 100 ahead, which is ten pieces, and one more for each second left), when it leads on the hill by 30 points (`HillSlips`), or 15 seconds before the hatch. Both let go later than they take hold. While he fights the bulbs wait, also the one he stands at; away from the hill his line is then empty, so nobody calls him away.
- **Nothing goes on from a moment nobody saw.** A cue that remembers is asked only while it matters, so it cannot see its moment end: `WatchGap` tells it (another match, or half a second without a look), and "Jump now" belongs to one stomp, by the tick in which that lands.
- **The chip over the YOU tag** has one thing to say: a stomp that can still hit him goes before "Stunned". At TV size it grows like the boxes at the edge.
- **Who is in the ring** has one answer, the score's: `Hill.Inside`.
- **The goal line stands for three seconds** unless something has happened (`GoalHold`): a pick-up, the ring, a kaiju, a fight that begins. A fight that ends, a bulb at hand or a hill that slips waits.
- **A Miner's first moments.** After the first half minute the cracked wall is named at the first one he comes by (`GuidedMatch.AtAWall`); what a hole does, at the first bridge he could dig one in; what his block is for, when he has one (`DigLesson`, six seconds each, once). A class goal counts also when it is done while the guide has the line.
- **Quicker picks**, off, for the owners: `QuickPicks` (`-quickPicks`, `DemoConfig.QuickPicks`, `DemoHooks.QuickPicks.cs`). Each further pick without letting go of the button takes 82 % of the time of the one before, down to two fifths of the class's own: a Farmer has ten in 5.5 seconds instead of 10, and then two and a half a second, slow enough to let go at the number he wants. A hit, letting go and handing the load in start from the beginning. The same for every class, both sides and the computer fighters. The ring at the bulb and the bar follow it (`DemoHooks.PickSeconds`); every pick has its own sound, so they come faster too. Off it is in no fingerprint and changes nothing (`FarmerRoundTests`).
- **Fair classes**, off, for the owners: `FairClasses` (`-fairClasses`, `DemoConfig.FairClasses`, `DemoHooks.FairClasses.cs`). Who picks the Builder or Demolitions takes the Miner's place in his side instead of a Warrior's, so that his side keeps two Warriors like every other one. Nothing else changes, and no number of a class. 400 matches each, a middling player who brings no food: the Builder wins 82 % instead of 57 %, Demolitions 86 % instead of 64 %, about what the Warrior and the Miner win. In the Healer's place it is 56 and 55 %, in the Farmer's 18 and 26 %. Off it is in no fingerprint and changes nothing (`FairClassesTests`).
- **A fair claw**, off, for the owners: `FairClaw` (`-fairClaw`, `DemoConfig.FairClaw`, `DemoHooks.FairClaw.cs`). Whom the grown kaiju's stomp or claw has stunned, neither of them hits again until 0.6 s after the stun is over; a claw that would still go past him is not begun. Both sides and a wild one the same. Off it is in no fingerprint and changes nothing (`FairClawTests`). 480 matches a row without pictures, off and on: the player wins 60.2 and 59.2 % (newcomer), 71.2 and 71.2 % (middling), 83.3 and 83.1 % (strong); the kaiju stands 178 to 180 s either way; near the other side's kaiju (6 u) the player lives 16.2 and 16.3, 16.3 and 16.2, 19.3 and 19.4 s. The computer's hands are seldom caught like that (39 blows in 22,874). A player who keeps running at it (120 matches, `second-half.sh OUT 120 by crimson,crimson+fair`) is: 244 of its 2,473 blows on that player, with the rule none, and a life there lasts 7.7 s instead of 7.2.
- **A big bang**, off, for the owners: `BigBang` (`-bigBang`, `DemoConfig.BigBang`, `DemoHooks.BigBang.cs`). A thrown TNT keeps 70 % of its damage at its edge instead of 35 %: 46 in the middle as ever, 39 half way, 32 at the edge instead of 16; and it goes off 1.1 s after the throw instead of 1.5, so that the red ring is on the ground for 0.7 s instead of 1.1. Both sides the same; her plate, every other blast and what she does to herself are not touched. The picture asks the match, not the start line: with it on the fire fills most of the ring (1.6 u instead of 1.1), the hot ring is twice as thick, and a TNT's hit of 30 or more has the hard hit's big number. 900 matches each without pictures, three kinds of player: a throw takes 19.4 instead of 11.2 on average, 53 of 100 throws hit nobody instead of 60, two more knock-outs a match, 73 wins of 100 instead of 69 (the difference: 3.4, give or take 4). The other side has no TNT of its own unless somebody gives it a Demolitions. Off it is in no fingerprint and changes nothing (`BigBangTests`). Film: `-tourPart big-bang`.
- **Over the edge**, off, for the owners: `EdgeFall` (`-edgeFall`, `-noEdgeFall`, `DemoConfig.Edge`, `DemoHooks.Edge.cs`). The grown kaiju's stomp can throw a fighter off the island, and a player can leap off it; walking, dashing, weapons, TNT and the claw stop at the rim as ever. *Sky* is what was empty when the match began and hangs together with the emptiness outside the map, on under the bridges; a dug hole, an empty spot with ground all round it and water are not. A stomp throws somebody over only if the way of its own push, walked with the mover that will carry him, ends over the sky; who is spared by it, dashes or jumps over it is not pushed at all, and its own side it never touches. A jump toward the sky is refused and said so; the second press the same way within 1.5 s, by a person who stands at the rim and pushes against it, leaps. Computer fighters never do. A fall is a full knock-out: the load goes down with the fighter, the body falls for a second (`DeathLaunch.OverTheEdge`, one puff at the rim, the picture stays over the island) and then the board comes. If an enemy hit him in the last 5 seconds it is that enemy's knock-out (a fighter's before the kaiju's) and he comes back in his base; else he comes back beside the spot he leapt from, on the nearest ground on foot with no sky within two cells, off the hill, after the whole wait and never sooner than on foot; a class picked on the board does not shorten that. The map has no spawn points but the two bases, so that spot is made (`DemoHooks.Beside`): from every one of the 1,050 rim cells there is one, 1.0 s on foot in the middle, 3.4 s at most, and the way back takes 6 s. 336 matches a column without pictures, off and on, for a newcomer, a middling and a strong player: the kaiju's side wins 73/74/82 and 72/73/81 %, the score is within a minute at 1:00 in 90/86/78 and 89/86/79 %, 109/111/114 knock-outs a match either way, nobody stuck or outside the map. A stomp throws somebody over in 9, 11 and 5 of the 336 matches: it seldom hits anybody at all (0.2 to 0.5 fighters in a match's 15 stomps). With `SlamThrow` 2 it is 33 of 336, with 4 it is 35. Nobody of its own side was hit or pushed. A newcomer who hops all the time without reading, 2.5 presses a second, leaps off 3.7 times a match by mistake and wins 51 instead of 57 %; with one press a second it is once in three matches. The warning at the rim ("Jump again and you are knocked out") is up only while `DemoHooks.NextPressLeaps` says so: the next press, if he goes on as he goes now, would leap. It asks the same code as the press (`LeapHolds`, `Jump.Flight`), only reads, and goes off the screen the moment the answer turns (`EdgeFall.Watch`). In the one tick in which a slide stops at the rim and the walk takes over, a press is never a leap: nobody was warned. Off it is in no fingerprint and changes nothing (`EdgeFallTests`, `EdgeFallWordsTests`).
- **Critical blows**, off as ever: `Crits` (`-crits`, `-noCrits`; `CombatFeelConfig.CritEnabled`, which `DemoRules.ApplySandbox` turns off). As in the full game: a weapon that hits somebody in the middle of his own swing, right after he missed, or from behind takes a quarter more; never by chance, never for TNT or the kaiju. 336 matches a column without pictures, off and on, newcomer, middling, strong: wins 63.4/68.8/81.2 and 64.6/68.8/82.1 %, within a minute at 1:00 in 90/86/78 and 85/90/80 %, 7.1 and 6.4 blows a knock-out. Half of all blows are critical (48/49/51 %), and 45/55/63 % of the player's knock-outs end with one. The screen says "Hit from behind", "Countered" or "Punished" over the fighter; the knocked-out board does not mention it.
<<<<<<< HEAD
- **The stomp**, three switches, all off, for the owners: `Stomps` (`-stompLate`, `-stompCrowd`, `-stompWide`, `-noStomps`; `DemoConfig.Stomp`, `DemoHooks.Stomp.cs`, for the wide ring `KaijuConfig.SlamRadius`). Why it hits nobody today: it only begins with two enemies in the ring, 2.4 on average, but every computer fighter sees the warning in the same tick (`KaijuSense.StepOut`, `BotSteer.DodgeKaiju`), 1.2 s are enough to walk out even from the middle, and whoever does not get out jumps at the right tick. Of those in the ring at the start 78 % walk out, 17 % jump it, 5 % are knocked out by somebody else first and under 1 % are hit. *Late*: a computer fighter notices after 0.4 to 0.6 s, a new time for every stomp, and gets the jump right every other time; with the late eyes alone and a perfect jump nothing changes (0.15 to 0.29 fighters a match). *Crowd*: the foot comes down where most enemies stand, up to 3 from the kaiju. *Wide*: a ring of 6 instead of 5. The player's own eyes, damage, warning time and the claw are as ever. 336 matches a column without pictures, off, late, crowd, wide, late and crowd, late and wide. Other fighters hit by stomps a match: middling player 0.15, 4.5, 0.3, 0.3, 6.7, 7.2; newcomer 0.2, 4.5, 0.3, 0.3, 6.5, 7.3. The player himself: middling 0.02, 0.03, 0.07, 0.07, 0.06, 0.04; newcomer 0.19, 0.18, 0.24, 0.29, 0.25, 0.29. The kaiju's side wins: middling 72, 75, 71, 73, 78, 73 %, newcomer 73, 67, 70, 70, 73, 73 %. Late against off on free Linux runners (`.github/workflows/sim-columns.yml`, `tools/sim-columns/columns.txt`; the same numbers as on the Mac in 672 of 672 matches played on both): the newcomer's wins on 672 fresh matches 62.6 and 63.4 %, so his drop above (66 to 60 %) was chance; strong 80 and 82 %; middling who sees the warning after 0.8 s 71 and 73 %, hit 0.12 and 0.10 times a match; who stands still in the ring 71 and 73 %, hit 0.38 and 0.35 times. With `-edgeFall` late throws 34 others off the island in 1,344 matches instead of 25, the player once instead of never. Off they are in no fingerprint and change nothing (`StompTests`, `StompsTests`).
=======
- **The stomp**, three switches, all off, for the owners: `Stomps` (`-stompLate`, `-stompCrowd`, `-stompWide`, `-noStomps`; `DemoConfig.Stomp`, `DemoHooks.Stomp.cs`, for the wide ring `KaijuConfig.SlamRadius`). Why it hits nobody today: it only begins with two enemies in the ring, 2.4 on average, but every computer fighter sees the warning in the same tick (`KaijuSense.StepOut`, `BotSteer.DodgeKaiju`), 1.2 s are enough to walk out even from the middle, and whoever does not get out jumps at the right tick. Of those in the ring at the start 78 % walk out, 17 % jump it, 5 % are knocked out by somebody else first and under 1 % are hit. *Late*: a computer fighter notices after 0.4 to 0.6 s, a new time for every stomp, and gets the jump right every other time; with the late eyes alone and a perfect jump nothing changes (0.15 to 0.29 fighters a match). *Crowd*: the foot comes down where most enemies stand, up to 3 from the kaiju. *Wide*: a ring of 6 instead of 5. The player's own eyes, damage, warning time and the claw are as ever. 336 matches a column without pictures, off, late, crowd, wide, late and crowd, late and wide. Other fighters hit by stomps a match: middling player 0.15, 4.5, 0.3, 0.3, 6.7, 7.2; newcomer 0.2, 4.5, 0.3, 0.3, 6.5, 7.3. The player himself: middling 0.02, 0.03, 0.07, 0.07, 0.06, 0.04; newcomer 0.19, 0.18, 0.24, 0.29, 0.25, 0.29. The kaiju's side wins: middling 72, 75, 71, 73, 78, 73 %, newcomer 73, 67, 70, 70, 73, 73 %. Not measured yet: a strong player, and a person who reacts late or stands still, with the switches on. Off they are in no fingerprint and change nothing (`StompTests`, `StompsTests`).
- **The stomp that throws**, off, for the owners: `Stomps` (`-stompThrow`, `-noStomps`; `StompDemoConfig.Throw`, `ThrowCentre`, `ThrowEdge`, `ThrowStunSeconds`). Whom the grown kaiju's stomp catches it pushes 2.4 in the middle and 1.2 at the ring's edge, divided by his mass as ever (a Warrior 1.5 and 0.75, a Farmer 3 and 1.5), instead of half of 2.4 and 0.6; and he can do nothing for 0.8 s instead of 0.5 (0.14 to go over, 0.3 on the ground, 0.36 to get up). A chain of blows still ends after half a second; only a run with a throw in it may last 0.8, what came before it counted (`DemoHooks.StompRoom`). Damage, the jump over it, a raised shield from the front, the warning and the 8 s between two stomps are as ever. With `-edgeFall` it throws people over the rim from farther in. The picture: the body goes over outward, leaves the ground for a moment and gets up (`KnockPose`, `MechanicsPoses`; it was there, but only from a stun of 0.55 s), a cream ring runs from the foot to the slam's real radius in 0.25 s (`FxScene.SpawnThrow`), the cracks and the ring lie over the hill's paving, where a plain stomp's are hidden under it, and more and bigger stones and dust, none of them starting within 2.2 of the player, whose warnings lie there. Reduced motion: he leans, the ring stands at once, few stones. Numbers stay for the player's own hits only (`PlayerHud`), so none is over whom a kaiju hits. Not measured and not seen in the game yet. Off it is in no fingerprint and changes nothing (`StompThrowTests`, `StompThrowViewTests`).
>>>>>>> 026958ab
- **A blast is drawn as far as it hurts.** A TNT hurts whoever's body touches the red ring on the ground (2 u). Its dust now ends there too (`FxScene.TntDustRing`, `BlastReachTests`); it used to run on to 3.4 u.
- **The grown kaiju is always drawn** (third person). It used to go see-through as a whole when it stood between the camera and the fighter or filled the picture, also while it struck. Now a round window opens over the fighter and the rest stays (`GrownWindow`, `BodyGhost.WantGrown`, `CMGrown` in the shader): an enemy's is otherwise solid, our own gives way by 40 %. From the first frame of an enemy's wind-up until 0.6 s after the blow there is no window; then the fighter's shape shows through it (`SeeThrough`). Where the lens would stand inside a grown kaiju it goes back along the view until the kaiju is before it, 6 u at most (`GroundFollow.PastTheKaiju`). The young one goes as before. `SolidKaijuTests`.
- **Dark stone** (`RockAnswer`): at the second blow "Go around it" (the low stones at the egg: "Jump over it"), to a Miner with a cracked wall within 3 u "Hit the light stones"; the same words not again for 20 s, and nothing with an enemy within 3 u.
  The rules name such a stone only when its middle is in reach, and everything breakable where the weapon touches it; the screen now goes by the touch for both (`RockAnswer.Touched`, from the swing's own `AttackContact`).
- **Walls opened** (`ActorStats.WallsOpened`, `MatchStats`): one for the fighter whose blow or blast takes the first square out of a cracked wall; one square is enough to walk through. Six walls on the map. Read from the `WallBreak` events
  outside the World, so it is in no checksum. The results page: "You opened 3 walls", for every class.
- **Refusals.** `WhyNot` says why a wall, a dig, a throw or a pick-up did not happen, from the place where it was tried; `KeepOuts` names the place, and `RefusalTests` holds it against the rules on every square of the map.
- **The match behind the menus.** It is only a picture: `GameFlow.SaysNothing` keeps its sounds, captions and banners off every page.
- **X and controller B** throw biomass in a sandbox match, so nothing else on screen may name them there (`BiomassThrow.Takes`; the
  controls card swaps its Guard line for the throw). With the base station open, 1 to 6 buy there and do not change class.
- **A swing at me is orange**, and alone: the wedge, its edge and a line round the one who swings at full strength (capped under reduced flashing); other swings draw no wedge, mine fades while an orange one is up, and in third person my sign steps back: `SwingAtMe` (`-paleSwings` brings the old look back)
- **A quality drop never freezes a fight.** When the machine reports heat (or cools again), the quality level, the render scale and the
  frames queued change at once; the scenery's tier (`RenderTier`, the part that rebuilds every scenery group in one frame) waits for a
  quiet moment: between scenes, the opaque loading card, the results page, the pause page or a menu, never his knocked-out wait (the
  match goes on behind it). `TierWait` holds the rule; a second decision replaces the owed one, and it lands once. His own change on a
  settings page is never held: "Changing the picture quality..." goes up first and the change follows one frame later. Each rebuild
  writes `[CM.Load] scenery rebuilt in one frame: <ms> ms, quality <a> to <b>, ...; why: ...; where: ...`. `-pretendHot` reports
  heat from a minute after the start, to watch it.
- **Counting canvas rebuilds without a profiler.** `-canvasCount` prints one `[CM.Canvas]` line a second (`Hud/CanvasCount.cs`):
  per watched HUD canvas ("depth", "depth tags", "mechanics", "stun", "chevrons") the frames in which one of its own pieces was
  written (Transform.hasChanged, read and cleared in Canvas.willRenderCanvases), "(moved N)" when the canvas itself moved, and
  the calls and ms of the engine's `Canvas.BuildBatch` and `PostLateUpdate.PlayerUpdateCanvases` where the player records
  them ("n/a" otherwise). `-canvasStillAt S` holds the clock for 10 s from match second S, as the film shots do; those lines
  say STILL. Without the flag nothing is hooked. A canvas that writes only on change shows about 0 in a still second.
  Each line names the mode: `tagLayer on|off`.
- **`-tagLayer` (OFF by default; `TagLayer.Override` for tests):** the name tags, the stun chip and the damage chevrons on
  canvases of their own, written only on change (`Hud/TagLayer.cs`). Off, the HUDs are exactly the release's. Read when a
  HUD is built. Measure it with two runs of one build, with and without the flag (docs/LOW-TIER-COST-LEDGER.md, item 4).
