# Tests that already failed before the demo work

Use this page to tell a new failure from an old one. A test that fails and is **not** listed here is ours to fix. A listed
test that fails with a clearly worse number is ours too.

Starting code: commit `078b7648`. Unity results come from GitHub's Linux runners (no graphics card, category `!Slow`).

## PlayMode (run 52848110035: 294 tests, 13 failed, 1 could not measure, 4 skipped)

| Test (prefix `CriticalMass.Runtime.PlayTests.`) | On the starting code | Since |
|---|---|---|
| `GameplaySanityPlayTests.AttackInputAttacksTowardTheCursor` | swings 40 to 140 degrees off the cursor | passes after the aim fix (`0c5020a3`, run 52884322751) |
| `GameplaySanityPlayTests.WalkWithKeysThenClickSwingsAtTheRestingCursor` | 111 degrees off | passes after the aim fix |
| `KeyboardAndControllerPlayTests.LeftCtrlLocksFacingOnTheKeysAndYWalksToThePointerOnlyWithTheMouse` | Y walked to a resting cursor | passes after the aim fix |
| `ControlsPlayTests.EveryControllerButtonFiresItsAction` | stale test: B is Guard now | repaired with the aim fix, passes |
| `TerrainAffordancePlayTests.Builder_DigMarkersShow_AndFDigsTheOutlinedCell` | stale test: a dig lowers the cell | repaired with the aim fix, passes |
| `TerrainAffordancePlayTests.Builder_GhostShows_AndAbilityBuildsThePiece` | stale test: LT builds | repaired with the aim fix, passes |
| `AnimationPassPlayTests.NoMoonwalkingInEightDirectionsWithAFixedAim` | planted foot slides 0.31 u/u, down-right while aiming up | still fails, same number |
| `GameplaySanityPlayTests.ModelsStandOnTheirGroundUprightToScaleAndUnderTheirRings` | models drawn 0.35 to 0.38 u from their sim position | still fails, same number |
| `PlayerSeat.PlayerSeatFeedbackTests.F03_Mouse_ClickOnEnemy_VictimFlashAndKnockVisible(Miner,ThirdPerson)` | knock not shown right | still fails |
| the same, `(Healer,ThirdPerson)` | the same | still fails |
| `TrialPlayTests.MascotCanBeDismissedAndBroughtBack` | wanted True, got False | still fails |
| `FighterVisibilityPlayTests.EveryFighterInViewIsDrawnAsACharacterAtEveryTierAndScreen` | "RenderTexture.Create failed" | needs a graphics device, see below |
| `OwnerWalkHudPlayTests.TheMatchHudNeverCollidesAtAnyScreenShape` | "RenderTexture.Create failed" | needs a graphics device, see below |

Could not measure: `HatchFramePlayTests.TheHatchFramesStayInsideTheAllocationBudget` (no allocation counter on the runner).

The last two need a graphics device: they draw the camera into a texture, and with none Unity cannot build the render pipeline.
With the runner's software OpenGL (llvmpipe) both pass and the error is gone (run 52889226245). They are in the `RequiresGpu` group
now, and `unity-ci.yml` runs that group in its own leg, "PlayMode graphics".

`PlayerSeatFeedbackTests.F07_Mouse_StrafingEnemy_AssistLands` was green on the starting code and proved nothing: it placed the
cursor without any mouse movement, so the keys aimed. @@F07@@

F17, F27 and the shield half of the dodge test place the cursor the same way (`Set(Ms.position, ...)`). They check a cue, not the
aim, so they were left alone; do not read them as proof that the mouse aims.

## EditMode

@@EDIT@@

## Slow sim tests (no Unity, M1 Mac: 107 tests, 25 failed)

Sim code = `078b7648`. Causes are not investigated. Prefix `CriticalMass.Sim.Tests.`.

May matter for a sandbox match:

| Test | On the starting code |
|---|---|
| `MovementShiverTests.NoActorOrKaijuShiversInWholeBotMatches` | 233 flags, wanted 0 |
| `PhysicsFeelTests.Item3_TheShiverSoakHasAtLeast80PercentFewerFlags` | 233, wanted at most 187.8 |
| `PlayerSeat.PlayerSeatImpactSoak.Soak_5v5_StrongSeat_MovesTheMatch` | uplift 0.04 (wanted 0.15), kill share 0.21 (wanted 0.30) |
| `PlayerSeat.PlayerSeatImpactSoak.Soak_16v16_StrongSeat_MovesTheMatch` | kill share 0.05 (wanted 0.09) |
| `PlayerSeat.PlayerSeatEngagementSoak.S49_Engagement_5v5_NeverBored` | fails |
| `PlayerSeat.PlayerSeatEngagementSoak.S49_Engagement_16v16_NeverBored` | fails |
| `TerrainHeightTests.FortySeedSoakWithBotsOnPitsAndStacks` | one 3-level rise in a tick, wanted 0 |

Mostly about features a sandbox match switches off, class balance, or 16 a side:

| Test | On the starting code |
|---|---|
| `B16MechanicsTests.SixteenAsideTheOwnKaijuNoLongerBlocksAndWhatWorksStillWorks` | 34.1, wanted at most 14 |
| `BuilderWallTests.BalanceVsControlBuildOnOnlyToggled` | a balance limit failed |
| `DodgeTests.DodgeKeepsTheControlsBalanceOnTheSameSeeds` | 5v5 win share; dodges 0.875, wanted 1 to 4 |
| `HutTests.BalanceAgainstTheSameSeedControlStaysInsideTheLimits` | 1 limit failed |
| `MovementShiverTests.InAWholeMatchTheKaijuGetsOntoTheHillAndNeverIdlesOffItWithNoTarget(4242)` | that seed never gives an owned kaiju |
| `RulesCombinedSoakTests.RulesCombinedEverythingOnInterceptsBerserkHillAndProxyBandsHold` | 71 of 100 seeds, wanted 80 |
| `PlayerSeat.MovesBotsTests.T1_4b_StepOut_GivesTheFeintSomethingToBait_FeintBeatsBaseBy2Of40(Miner)` | fails |
| the same, `(Demolitions)` | fails |
| `PlayerSeat.MovesCombineTests.Combine_Escape_ALungingChaserLeavesAChanceEitherWay` | Warrior 2 |
| `PlayerSeat.MovesDefenceTests.T1_2_DodgeInLungesCatchMoreAndAChanceOfEscapeRemains` | Farmer 0.93 and 0.98, Warrior escape 1 |
| `PlayerSeat.MovesDefenceTests.T1_3_AndT2_1e_TheAnsweredShareOfSwingsInReach` | Farmer, Demolitions, Healer out of band |
| `PlayerSeat.MovesOffenceComboTests.T2_3b_StrongWithCombos_BeatsStrongWithout` | Miner |
| `PlayerSeat.MovesOffenceDuelTable.DuelTable_PerClass_Lane4SwitchesOn` | Healer 0; Farmer, Miner, Demolitions, Builder S45 |
| `PlayerSeat.MovesOffenceHeavyTests.T2_2c_HeavyPolicyDuels_StayWithinTheBand` | Miner 6 |
| `PlayerSeat.MovesOffenceTntTests.T1_1_Chase_Duel_And_FThrow_FromTheSeat` | fails |
| `PlayerSeat.PlayerSeatMovesTests.S63_PassiveTimeToKillAndTheTntKey` | Farmer 0.171, wanted 0.05 to 0.15 |
| `PlayerSeat.PlayerSeatMovesTests.S65_EscapeWithOneDodgeFromALungingChaser` | Warrior 2, wanted 6 to 13 |
| `PlayerSeat.PlayerSeatMovesTests.S66_ChaseCatchRates` | Farmer 0.975, wanted 1.10 |

The raw result files are kept with the demo's build notes, not in this repository.

## The Windows check of the demo player

`gh workflow run unity-ci.yml --ref <branch> -f jobs=builds -f demo=true` builds both players with `-demoBuild`. The Windows
check then fails unless every log says `[CriticalMass] demo build: on` and Pass S plays one sandbox match to its end:

```
CriticalMass.exe -batchmode -nographics -sandbox -autoplay -quitAfterMatch -autoplaySpeed 8 -autoplayTimeout 1500
```

Pass S needs exit code 0, `[CM.Autoplay] MATCH END` and `[CM.Autoplay] SANDBOX ok`. The player must have the `-sandbox`
argument (Menus lane); without it Pass S fails.
