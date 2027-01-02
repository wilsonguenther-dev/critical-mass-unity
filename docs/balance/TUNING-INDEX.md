# Tuning index

Every tuning field the sim reads from `GameConfig`, found by reflection (`Assets/_Game/Sim.Tests/Harness/TuningIndex.cs`). Values are the game's config (`GameConfig.CreateDefault()`, the Full rules) when this file was generated; the meaning is the field's doc comment. Nothing was moved or renamed: the dials stay in their own config classes.

Regenerate: `tools/balance/balance-report.sh tuning-index (or the balance-report workflow, mode tuning-index)`. `TuningIndexTests` fails when a field has no row here. Paths work as `--set Path=Value` switches for the balance report.

1231 fields.

## (top level)

| Path | Value | Type | File | Meaning |
|---|---|---|---|---|
| `Seed` | 1337 | int | `Assets/_Game/Sim/Config/GameConfig.cs` | Default RNG seed. |
| `SimHz` | 30 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Fixed simulation rate (Hz). |
| `TeamSize` | 16 | int | `Assets/_Game/Sim/Config/GameConfig.cs` | Players per team including the human (U-004 default 16; browser main 5). |
| `TeamSizeOptions` | [5, 16] | int[] | `Assets/_Game/Sim/Config/GameConfig.cs` | Team sizes the menu and debug overlay offer. |
| `TeamSizeMax` | 16 | int | `Assets/_Game/Sim/Config/GameConfig.cs` | Largest team size; sizes actor storage. |
| `DefaultSpeed` | 1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Initial match pace (driver time scale, sim ticks per wall second / SimHz). |
| `MatchSeconds` | 480 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Match clock (sim seconds); hill time is the only win condition. |
| `HatchSeconds` | 240 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Egg hatches at this many seconds elapsed (4:00 of 8:00). |
| `DrawEpsilonSeconds` | 0.1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Hill totals within this many seconds of each other at the final whistle are a draw. |

## Hill

| Path | Value | Type | File | Meaning |
|---|---|---|---|---|
| `Hill.Radius` | 6 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |

## Movement

| Path | Value | Type | File | Meaning |
|---|---|---|---|---|
| `Movement.AccelSeconds` | 0.12 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Movement.BrakeSeconds` | 0.08 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |

## Jump

| Path | Value | Type | File | Meaning |
|---|---|---|---|---|
| `Jump.AirTicks` | 18 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Airborne ticks of a full jump. |
| `Jump.ApexUnits` | 0.8 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Apex lift of a full jump in world units. |
| `Jump.MinAirTicks` | 6 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Shortest jump the landing guard may shorten to (ticks). |
| `Jump.CoyoteSeconds` | 0.1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-02 coyote time in sim seconds (not in the browser; Travis's "Jumping", gap list row DG-02): a grounded actor whose footing was removed may still take off for this long. Counted in ticks (Jump.CoyoteTicks, 3 at 30 Hz). |
| `Jump.BufferSeconds` | 0.1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-02 jump buffer in sim seconds (not in the browser): a press this early (before landing, before the get-up ends, or refused by the landing guard) fires on the first tick it can. Counted in ticks (Jump.BufferTicks, 3). |

## Respawn

| Path | Value | Type | File | Meaning |
|---|---|---|---|---|
| `Respawn.DelaySeconds` | 5 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Respawn.ProtectionSeconds` | 3 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Spawn protection ends after this many seconds or when the actor leaves the base pad. |
| `Respawn.StandUpSeconds` | 0.8 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | CM-20: sim seconds an actor takes to get up off the pad after a respawn. |
| `Respawn.ClassSwitchCooldownTicks` | 150 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | CM-54: sim ticks after an accepted class switch before another is accepted. |

## Heal

| Path | Value | Type | File | Meaning |
|---|---|---|---|---|
| `Heal.HpPerTick` | 1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | HP restored per sim tick inside the own base fountain zone, up to maxHp. |
| `Heal.ZoneRadius` | 3.75 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Zone radius around the pad centre. |
| `Heal.SeekHpShare` | 0.3 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Bot retreat threshold as a share of maxHp (read by BotFsm.LowHp). |

## KaijuFeed

| Path | Value | Type | File | Meaning |
|---|---|---|---|---|
| `KaijuFeed.BiomassAllegiancePerUnit` | 10 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Allegiance per plant biomass unit. |
| `KaijuFeed.MeatAllegiancePerUnit` | 6 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | CM-35: allegiance per meat biomass unit. |
| `KaijuFeed.CorruptionAllegiancePerUnit` | 4 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `KaijuFeed.CorruptionInstabilityPerUnit` | 9 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | CM-34: instability per corruption unit. |
| `KaijuFeed.BiomassInstabilityPerUnit` | 0.125 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | CM-85: instability per biomass unit delivered (plant and meat alike). |
| `KaijuFeed.BerserkThreshold` | 100 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Instability at or above this before hatch locks berserk. |
| `KaijuFeed.RandomBerserk` | false | bool | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-41 (U-062, not in the browser): when true the line is random per match instead of BerserkThreshold: u^2 x BerserkCurveMax with u uniform in [0, 1) from the match seed (SimResources.BerserkLine), so the chance that ... |
| `KaijuFeed.BerserkCurveMax` | 800 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-41: the instability at which the random line has surely been crossed (the top of the sqrt curve). |
| `KaijuFeed.ShrineInteractRange` | 3 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `KaijuFeed.DeliverWindupTicks` | 12 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | CM-64: sim ticks a carrier stands in the delivery zone holding interact before its load goes in; an enemy hit during the wind-up interrupts it and it restarts from zero. |
| `KaijuFeed.Cleanse.Units` | 2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Corruption units one cleanse drains (x CorruptionInstabilityPerUnit = 18 instability at 9). |
| `KaijuFeed.Cleanse.Ticks` | 90 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Ticks the drain is spread over (3 s). |
| `KaijuFeed.Cleanse.CooldownTicks` | 2700 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Ticks the cleansing team waits from the start (90 s). |
| `KaijuFeed.Cleanse.HoldTicks` | 15 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Ticks of held interact that start it (0.5 s). |
| `KaijuFeed.Cleanse.BotNetUnits` | 8 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | The human slot on autopilot cleanses once this many net corruption units sit in the egg; pure bots never cleanse. |

## Resources

| Path | Value | Type | File | Meaning |
|---|---|---|---|---|
| `Resources.NodeInteractRange` | 1.8 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Resources.BiomassNodeCharges` | 6 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Resources.BiomassRegrowSeconds` | 20 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Resources.CorruptionNodeCharges` | 3 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Resources.CorruptionRegrowSeconds` | 30 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Resources.MeatUnitsPerKill` | 2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | CM-35: biomass units in the meat orb a killed actor drops. |
| `Resources.MeatOrbLifetimeTicks` | 600 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | CM-35: sim ticks a meat orb lies on the ground before it rots away. |
| `Resources.MeatPickupRange` | 1.2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | CM-35: walk-over pickup reach from the orb centre, added to the actor's radius. |
| `Resources.MeatCarryCapacity` | 2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | CM-35: meat units one actor can carry, outside the class cargo. |

## Kaiju

| Path | Value | Type | File | Meaning |
|---|---|---|---|---|
| `Kaiju.HpPerTeamMember` | 400 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Kaiju max HP = HpPerTeamMember x TeamSize, computed at world creation and reset. |
| `Kaiju.MoveSpeed` | 2.6 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Kaiju.Radius` | 1.64 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Hit radius against actors (also the cleave and slam radius). |
| `Kaiju.GridRadius` | 0.7 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Grid collision radius (walls and pathing). |
| `Kaiju.MeleeDamage` | 30 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Kaiju.MeleeRange` | 2.6 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Kaiju.MeleeCooldown` | 1.6 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Kaiju.MeleeWindupTicks` | 11 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | CM-26: sim ticks a melee swing winds up before it lands. |
| `Kaiju.SlamDamage` | 45 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Kaiju.SlamRadius` | 5 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Kaiju.SlamTelegraphSeconds` | 1.2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Kaiju.SlamCooldown` | 8 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Kaiju.NeutralThreatMemorySeconds` | 8 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | A neutral Kaiju only retaliates against actors that damaged it in the last N seconds. |
| `Kaiju.KoSeconds` | 60 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | At 0 HP the Kaiju is knocked out for this long, then recovers to full HP. |

## Classes

| Path | Value | Type | File | Meaning |
|---|---|---|---|---|
| `Classes[0].MaxHp` | 160 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Classes[0].MoveSpeed` | 3.8 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Units per second. |
| `Classes[0].Radius` | 0.45 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Collision circle. |
| `Classes[0].AttackDamage` | 22 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Classes[0].AttackRange` | 1.7 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Melee reach from the actor centre. |
| `Classes[0].AttackArcDeg` | 120 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Cleave arc, centred on facing. |
| `Classes[0].AttackCooldown` | 0.7 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Classes[0].AbilityCooldown` | 10 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Classes[0].GatherSeconds` | 2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Time to pull one unit from a node. |
| `Classes[0].CarryCapacity` | 1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Max units carried. |
| `Classes[0].AttackWindupSeconds` | 0.12 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-69 / OD-2: real seconds from the attack press to the hit (0 = the browser's press-tick hit). |
| `Classes[0].RecoverySeconds` | 0.08 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-69: real seconds of slowed follow-through after the hit (the view's recovery; movement stays slowed). |
| `Classes[0].Mass` | 1.6 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-70 / OD-3: knock distances are divided by this (Warrior heaviest, Farmer lightest). |
| `Classes[0].Poise` | 25 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-70: a single hit of at least this much damage staggers this class (HeavyStunSeconds). |
| `Classes[1].MaxHp` | 100 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Classes[1].MoveSpeed` | 4.2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Units per second. |
| `Classes[1].Radius` | 0.4 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Collision circle. |
| `Classes[1].AttackDamage` | 12 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Classes[1].AttackRange` | 1.4 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Melee reach from the actor centre. |
| `Classes[1].AttackArcDeg` | 90 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Cleave arc, centred on facing. |
| `Classes[1].AttackCooldown` | 0.6 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Classes[1].AbilityCooldown` | 9 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Classes[1].GatherSeconds` | 1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Time to pull one unit from a node. |
| `Classes[1].CarryCapacity` | 3 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Max units carried. |
| `Classes[1].AttackWindupSeconds` | 0.1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-69 / OD-2: real seconds from the attack press to the hit (0 = the browser's press-tick hit). |
| `Classes[1].RecoverySeconds` | 0.08 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-69: real seconds of slowed follow-through after the hit (the view's recovery; movement stays slowed). |
| `Classes[1].Mass` | 0.8 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-70 / OD-3: knock distances are divided by this (Warrior heaviest, Farmer lightest). |
| `Classes[1].Poise` | 15 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-70: a single hit of at least this much damage staggers this class (HeavyStunSeconds). |
| `Classes[2].MaxHp` | 120 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Classes[2].MoveSpeed` | 4 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Units per second. |
| `Classes[2].Radius` | 0.45 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Collision circle. |
| `Classes[2].AttackDamage` | 16 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Classes[2].AttackRange` | 1.5 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Melee reach from the actor centre. |
| `Classes[2].AttackArcDeg` | 90 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Cleave arc, centred on facing. |
| `Classes[2].AttackCooldown` | 0.65 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Classes[2].AbilityCooldown` | 12 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Classes[2].GatherSeconds` | 2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Time to pull one unit from a node. |
| `Classes[2].CarryCapacity` | 1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Max units carried. |
| `Classes[2].AttackWindupSeconds` | 0.1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-69 / OD-2: real seconds from the attack press to the hit (0 = the browser's press-tick hit). |
| `Classes[2].RecoverySeconds` | 0.08 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-69: real seconds of slowed follow-through after the hit (the view's recovery; movement stays slowed). |
| `Classes[2].Mass` | 1.1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-70 / OD-3: knock distances are divided by this (Warrior heaviest, Farmer lightest). |
| `Classes[2].Poise` | 18 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-70: a single hit of at least this much damage staggers this class (HeavyStunSeconds). |
| `Classes[3].MaxHp` | 120 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Classes[3].MoveSpeed` | 4 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Units per second. |
| `Classes[3].Radius` | 0.45 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Collision circle. |
| `Classes[3].AttackDamage` | 16 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Classes[3].AttackRange` | 1.5 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Melee reach from the actor centre. |
| `Classes[3].AttackArcDeg` | 90 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Cleave arc, centred on facing. |
| `Classes[3].AttackCooldown` | 0.65 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Classes[3].AbilityCooldown` | 12 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Classes[3].GatherSeconds` | 2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Time to pull one unit from a node. |
| `Classes[3].CarryCapacity` | 1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Max units carried. |
| `Classes[3].AttackWindupSeconds` | 0.1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-69 / OD-2: real seconds from the attack press to the hit (0 = the browser's press-tick hit). |
| `Classes[3].RecoverySeconds` | 0.08 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-69: real seconds of slowed follow-through after the hit (the view's recovery; movement stays slowed). |
| `Classes[3].Mass` | 1.1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-70 / OD-3: knock distances are divided by this (Warrior heaviest, Farmer lightest). |
| `Classes[3].Poise` | 18 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-70: a single hit of at least this much damage staggers this class (HeavyStunSeconds). |
| `Classes[4].MaxHp` | 120 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Classes[4].MoveSpeed` | 4 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Units per second. |
| `Classes[4].Radius` | 0.45 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Collision circle. |
| `Classes[4].AttackDamage` | 16 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Classes[4].AttackRange` | 1.5 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Melee reach from the actor centre. |
| `Classes[4].AttackArcDeg` | 90 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Cleave arc, centred on facing. |
| `Classes[4].AttackCooldown` | 0.65 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Classes[4].AbilityCooldown` | 12 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Classes[4].GatherSeconds` | 2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Time to pull one unit from a node. |
| `Classes[4].CarryCapacity` | 1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Max units carried. |
| `Classes[4].AttackWindupSeconds` | 0.1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-69 / OD-2: real seconds from the attack press to the hit (0 = the browser's press-tick hit). |
| `Classes[4].RecoverySeconds` | 0.08 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-69: real seconds of slowed follow-through after the hit (the view's recovery; movement stays slowed). |
| `Classes[4].Mass` | 1.1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-70 / OD-3: knock distances are divided by this (Warrior heaviest, Farmer lightest). |
| `Classes[4].Poise` | 18 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-70: a single hit of at least this much damage staggers this class (HeavyStunSeconds). |
| `Classes[5].MaxHp` | 110 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Classes[5].MoveSpeed` | 4.1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Units per second. |
| `Classes[5].Radius` | 0.42 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Collision circle. |
| `Classes[5].AttackDamage` | 0 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Classes[5].AttackRange` | 4.5 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Melee reach from the actor centre. |
| `Classes[5].AttackArcDeg` | 90 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Cleave arc, centred on facing. |
| `Classes[5].AttackCooldown` | 0.8 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Classes[5].AbilityCooldown` | 9 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Classes[5].GatherSeconds` | 1.5 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Time to pull one unit from a node. |
| `Classes[5].CarryCapacity` | 2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Max units carried. |
| `Classes[5].AttackWindupSeconds` | 0 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-69 / OD-2: real seconds from the attack press to the hit (0 = the browser's press-tick hit). |
| `Classes[5].RecoverySeconds` | 0 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-69: real seconds of slowed follow-through after the hit (the view's recovery; movement stays slowed). |
| `Classes[5].Mass` | 0.9 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-70 / OD-3: knock distances are divided by this (Warrior heaviest, Farmer lightest). |
| `Classes[5].Poise` | 15 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-70: a single hit of at least this much damage staggers this class (HeavyStunSeconds). |

## Abilities

| Path | Value | Type | File | Meaning |
|---|---|---|---|---|
| `Abilities.WarriorShield.DurationSeconds` | 2.5 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.WarriorShield.DamageReduction` | 0.6 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.WarriorShield.MoveSpeedMultiplier` | 0.7 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.FarmerRoots.CastRange` | 6 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.FarmerRoots.Radius` | 2.5 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.FarmerRoots.SlowMultiplier` | 0.5 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.FarmerRoots.SlowSeconds` | 3 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.MinerWallBreak.HitsPerState` | 1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.MinerWallBreak.Reach` | 1.6 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.MinerBarricade.MaxActivePerMiner` | 2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.MinerBarricade.LifetimeSeconds` | 20 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.MinerBarricade.MaxHp` | 120 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.MinerBarricade.MinDistanceFromActor` | 0.9 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.MinerBarricade.PlaceRange` | 2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.MinerTerraform.Reach` | 1.6 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.MinerTerraform.DigAimedCell` | true | bool | `Assets/_Game/Sim/Config/GameConfig.cs` | b15 fix round (Full profile only): dig / place on the aimed cell when its square reaches into the Reach circle, instead of the cell under the aim pulled back to Reach (which could land one cell short of the marked cell). |
| `Abilities.MinerTerraform.TeamCooldownTicks` | 30 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.MinerTerraform.MinGapTicks` | 15 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.MinerTerraform.ActorMargin` | 0.05 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.MinerTerraform.CarryMax` | 3 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-09 (U-053, not in the browser): blocks a miner can carry. The browser carries exactly one (CarryMax 1 replays it exactly: dig, place, dig...). |
| `Abilities.MinerTerraform.FallSearchRings` | 6 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-09 fall rule (U-053, not in the browser): square cell rings searched around a fallen actor for ground to climb out onto [guess: 6, wider than any hole the rate cap lets one team dig in a few seconds]; none = back t... |
| `Abilities.Topple.HitsToTopple` | 3 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.Topple.LengthCells` | 4 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.Topple.WidthCells` | 3 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.Topple.FallTicks` | 18 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.Topple.Reach` | 0.5 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.DemolitionsMine.PlaceRange` | 1.6 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.DemolitionsMine.MaxActivePerOwner` | 2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.DemolitionsMine.ArmTicks` | 15 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.DemolitionsMine.Damage` | 70 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.DemolitionsMine.BlastRadius` | 1.2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.DemolitionsMine.LifetimeTicks` | 1800 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.DemolitionsTnt.ThrowRange` | 5 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.DemolitionsTnt.FuseTicks` | 45 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.DemolitionsTnt.BlastRadius` | 2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.DemolitionsTnt.Damage` | 55 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.DemolitionsTnt.CarveRadius` | 1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.DemolitionsTnt.CooldownTicks` | 150 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.DemolitionsTnt.FlightTicks` | 12 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-22 (not in the browser, U-059): ticks from the throw until the bundle touches down (the TntLanded event; the fuse still counts from the throw) [guess: 0.4 s]. |
| `Abilities.DemolitionsTnt.ThrowOnAttack` | true | bool | `Assets/_Game/Sim/Config/GameConfig.cs` | b12-jz RULE (Full rules only, off while Depth.Classic): the ATTACK press throws TNT whenever it is ready (her default attack: aim point, or the nearest enemy within ThrowRange + BlastRadius when there is no aim, else ... |
| `Abilities.DemolitionsTnt.MinThrowRange` | 2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | b12-jz: an attack throw lands at least this far from her (the crater never opens at her feet; her blast never hurts her or her team either way, Demolitions.BlastActors skips her team). |
| `Abilities.BuilderPieces.LadderCost` | 1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Biomass a ladder costs (it spans a wall / cliff cell run up to LadderMaxCells long). |
| `Abilities.BuilderPieces.BridgeCost` | 2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Biomass a rope bridge costs (it spans a void / water run up to BridgeMaxCells long). |
| `Abilities.BuilderPieces.StartBiomass` | 2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Spendable biomass each team starts a match with (so a Builder can act before the first delivery). |
| `Abilities.BuilderPieces.LadderMaxCells` | 2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.BuilderPieces.BridgeMaxCells` | 12 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | b12-jz RULE (was 6): longest void / water run a rope bridge spans. |
| `Abilities.BuilderPieces.WidthCells` | 3 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Lanes across the span, centred on the line the builder looks along (Topple.WidthCells: wide enough for bots). |
| `Abilities.BuilderPieces.ReachCells` | 2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | The gap or wall must start within this many cells ahead of the builder's cell. |
| `Abilities.BuilderPieces.LifetimeTicks` | 1800 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | A piece lasts this long (60 s; Travis: "temporary ladders/bridges"), carried time included. |
| `Abilities.BuilderPieces.WarnTicks` | 90 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | The PieceCrumbling warning goes out this long before the end (3 s). |
| `Abilities.BuilderPieces.MaxActivePerBuilder` | 2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Pieces one Builder may own at once (on the ground or carried). |
| `Abilities.BuilderPieces.PickupRange` | 1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | An actor picks a piece up (Interact) within this distance of one of its cells (cell edge, plus its radius). |
| `Abilities.BuilderPieces.RefuseLockSeconds` | 0.5 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | A refused build locks Space this long (so a held key never floods the event ring). |
| `Abilities.Healer.MendHeal` | 6 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | MEND (the attack press, class AttackCooldown): HP to the hurt ally nearest the aim within MendRange of her (not herself). |
| `Abilities.Healer.MendRange` | 5.5 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.Healer.PulseCastRange` | 6 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | HEALING PULSE (Space, class AbilityCooldown): at the aim pulled back to PulseCastRange, PulseHeal to every ally within PulseRadius, her included. |
| `Abilities.Healer.PulseRadius` | 3.5 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.Healer.PulseHeal` | 30 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.Healer.PurifyUnits` | 1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | PURIFY (DigPlace): within PurifyRange of the shrine while a cleanse could run, removes PurifyUnits corruption units at once. |
| `Abilities.Healer.PurifyRange` | 4 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Abilities.Healer.PurifyCooldownTicks` | 900 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |

## Bots

| Path | Value | Type | File | Meaning |
|---|---|---|---|---|
| `Bots.ThinkHz` | 4 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Bots.DirectorPeriodSeconds` | 2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Bots.InertiaBonus` | 0.25 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Utility bonus for staying in the current state. |
| `Bots.MinStateSeconds` | 2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Minimum time in a state before a non-urgent switch. |
| `Bots.HillMinFraction` | 0.3 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Director keeps at least this fraction of living bots on hill duty. |
| `Bots.KaijuGroupFraction` | 0.25 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Director sends this fraction (rounded, min 1) to biomass / Kaiju duty as the base quota. |
| `Bots.CorruptWhenBehindBy` | 10 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | A team behind in allegiance by at least this many points may send corruption runs. |
| `Bots.ClassMix` | [0.4, 0.3, 0.3, 0, 0, 0] | double[] | `Assets/_Game/Sim/Config/GameConfig.cs` | Fraction of bots per team per class when filling the roster, indexed by (int)ClassId. |
| `Bots.StuckSeconds` | 1.5 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Bots.TurnRateDegPerSec` | 300 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | CM-21: a moving bot's move direction turns toward its flow direction at most this fast (deg / s). |
| `Bots.InterceptShrineRadius` | 14 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | CM-64: an enemy carrier inside this radius of the shrine centre is contestable by Kaiju-duty bots. |
| `Bots.PassiveSeconds` | 0 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-16 (the guided first match): for the first PassiveSeconds of match time bots neither target nor damage the human slot (actor 0). 0 = off (the default; every bot decision is the browser's). |
| `Bots.Easy.ThinkPeriodScale` | 1.5 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Reaction delay: the think period is round(Normal period x this) ticks (Normal 8 at 30 Hz: Easy 12, Hard 4). |
| `Bots.Easy.AimErrorUnits` | 1.5 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Aim error: thrown or cast ability points (roots, mines, TNT) land up to this many units off, uniform over a disc. |
| `Bots.Easy.TntLeadFraction` | 0 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Aim: TNT aimed at a moving enemy leads it by velocity x fuse time x this (0 = aim where it stands, as Normal). |
| `Bots.Easy.SwingHesitation` | 0.4 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Hesitation: share of 1/3-second windows in which the bot holds its melee swing. |
| `Bots.Easy.AbilityChance` | 0.5 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Ability use: chance per think that a decided ability press (or TNT throw) is sent; else it waits for the next think. |
| `Bots.Easy.ShieldCrowd` | 3 | int | `Assets/_Game/Sim/Config/GameConfig.cs` | Ability use: a Warrior raises its shield with this many enemies within 3 (Normal 2). |
| `Bots.Easy.FocusCarriers` | false | bool | `Assets/_Game/Sim/Config/GameConfig.cs` | Target choice: weight enemies by carried cargo or meat (x CarrierWeight on distance squared) and by missing HP. |
| `Bots.Easy.CarrierWeight` | 0.25 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Target choice: distance-squared multiplier for a carrier when FocusCarriers is on. |
| `Bots.Easy.HealerWeight` | 1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | U-078 (depth rules only, with FocusCarriers): distance-squared multiplier for an enemy Healer (Hard 0.25: it cuts the healer down first). |
| `Bots.Easy.HillSquadFraction` | -1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | U-078 (depth rules only): share of the team's hill-duty bots in the hill squad (U-076); below 0 = Depth.Roles.HillSquadFraction. |
| `Bots.Easy.RolesCarrierWeight` | 0.25 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | U-078: CarrierWeight while the class-roles rule is on (every class carries food, so chasing carriers pulls a Hard bot off the hill all match: 1 = no carrier preference; measured Hard 16 -> 11 of 40 wins against it). |
| `Bots.Easy.OffHillChaseFactor` | 1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Objective discipline: a hill holder's fight utility vs an enemy off the hill is multiplied by this (Normal 0.5). |
| `Bots.Easy.RetreatRange` | 6 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Objective discipline: a hurt bot retreats when an enemy is within this range (Normal 6). |
| `Bots.Easy.DodgeKaiju` | false | bool | `Assets/_Game/Sim/Config/GameConfig.cs` | Sim-physics lane (appended): the bot steps out of a telegraphed Kaiju claw cone or slam ring (and jumps the slam). Hard only. |
| `Bots.Hard.ThinkPeriodScale` | 0.5 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Reaction delay: the think period is round(Normal period x this) ticks (Normal 8 at 30 Hz: Easy 12, Hard 4). |
| `Bots.Hard.AimErrorUnits` | 0 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Aim error: thrown or cast ability points (roots, mines, TNT) land up to this many units off, uniform over a disc. |
| `Bots.Hard.TntLeadFraction` | 0.6 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Aim: TNT aimed at a moving enemy leads it by velocity x fuse time x this (0 = aim where it stands, as Normal). |
| `Bots.Hard.SwingHesitation` | 0 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Hesitation: share of 1/3-second windows in which the bot holds its melee swing. |
| `Bots.Hard.AbilityChance` | 1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Ability use: chance per think that a decided ability press (or TNT throw) is sent; else it waits for the next think. |
| `Bots.Hard.ShieldCrowd` | 1 | int | `Assets/_Game/Sim/Config/GameConfig.cs` | Ability use: a Warrior raises its shield with this many enemies within 3 (Normal 2). |
| `Bots.Hard.FocusCarriers` | true | bool | `Assets/_Game/Sim/Config/GameConfig.cs` | Target choice: weight enemies by carried cargo or meat (x CarrierWeight on distance squared) and by missing HP. |
| `Bots.Hard.CarrierWeight` | 0.25 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Target choice: distance-squared multiplier for a carrier when FocusCarriers is on. |
| `Bots.Hard.HealerWeight` | 0.25 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | U-078 (depth rules only, with FocusCarriers): distance-squared multiplier for an enemy Healer (Hard 0.25: it cuts the healer down first). |
| `Bots.Hard.HillSquadFraction` | 1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | U-078 (depth rules only): share of the team's hill-duty bots in the hill squad (U-076); below 0 = Depth.Roles.HillSquadFraction. |
| `Bots.Hard.RolesCarrierWeight` | 1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | U-078: CarrierWeight while the class-roles rule is on (every class carries food, so chasing carriers pulls a Hard bot off the hill all match: 1 = no carrier preference; measured Hard 16 -> 11 of 40 wins against it). |
| `Bots.Hard.OffHillChaseFactor` | 0.25 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Objective discipline: a hill holder's fight utility vs an enemy off the hill is multiplied by this (Normal 0.5). |
| `Bots.Hard.RetreatRange` | 3 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Objective discipline: a hurt bot retreats when an enemy is within this range (Normal 6). |
| `Bots.Hard.DodgeKaiju` | true | bool | `Assets/_Game/Sim/Config/GameConfig.cs` | Sim-physics lane (appended): the bot steps out of a telegraphed Kaiju claw cone or slam ring (and jumps the slam). Hard only. |

## Render

| Path | Value | Type | File | Meaning |
|---|---|---|---|---|
| `Render.CameraPitchDeg` | 38 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Render.CameraYawDeg` | 45 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Render.CameraDistance` | 60 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Render.ViewHeightUnits` | 20 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Ortho framing: every screen shows this many world units vertically. |
| `Render.WheelFactorMin` | 0.8 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Render.WheelFactorMax` | 1.25 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Render.WheelSensitivity` | 0.0015 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Render.CameraBoundsInset` | 6 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Camera target is clamped to map bounds inset by this many units. |
| `Render.CharacterHeight` | 2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | World height of a character model. |
| `Render.KaijuHeight` | 5 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | World height of the Kaiju. |
| `Render.CameraFollowSharpness` | 8 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Render.DprMin` | 1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Render.DprMax` | 2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Render.ShadowMapSize` | 2048 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Sun shadow map size (px, square). |
| `Render.AutoDropFps` | 50 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Below this fps the postprocessing chain degrades one step. |
| `Render.StandUpClipStart` | 1.45 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | CM-20: Lie_StandUp is posed from this clip time (seconds) to its end. |

## Debug

| Path | Value | Type | File | Meaning |
|---|---|---|---|---|
| `Debug.ClockSpeedOptions` | [1, 2, 4, 8] | double[] | `Assets/_Game/Sim/Config/GameConfig.cs` |  |

## Physics

| Path | Value | Type | File | Meaning |
|---|---|---|---|---|
| `Physics.Classic` | false | bool | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Browser parity master switch: all physics rules off, today's timings (the "classic" setting). |
| `Physics.FairTrades` | true | bool | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | All melee hits of a tick are collected first and applied together, so actor id order never decides a trade. |
| `Physics.KaijuClawMinRealSeconds` | 0.45 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | OD-7: the Kaiju claw wind-up lasts at least this long on screen. |
| `Physics.KaijuSlamMinRealSeconds` | 0.8 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | OD-7: the Kaiju slam telegraph lasts at least this long on screen. |
| `Physics.AttackWindup` | true | bool | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Melee swings wind up before they land (false = damage on the press tick, the browser). |
| `Physics.SwingMoveMultiplier` | 1 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Move speed multiplier while winding up and recovering. DG-69 asks 0.4 (no skating swings); shipped 1.0 because 0.4 cost bot hill presence 0.81 -> 0.68 and CM-64 intercepts 81 -> 77 of 100 (PR tuning table). |
| `Physics.SwingSlowsRecovery` | true | bool | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | The slowdown also covers the recovery after contact (false: the wind-up only). |
| `Physics.Knockback` | false | bool | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Hits shove, heavy hits stagger. Default OFF: with it on, the D-030 passive check fell to 11 of 200 and the CM-64 berserk share to 0.06 (bands 30 and 0.10). Turn on per match; every rule test stages it. |
| `Physics.KnockDecayPer30Hz` | 0.82 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Knock velocity kept per 1/30 s (exponential decay, re-derived for other SimHz). |
| `Physics.KnockStopSpeed` | 0.1 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Knock velocity below this (u/s) is zeroed. |
| `Physics.MeleeKnockPerDamage` | 0.03 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Melee knock distance (u, for mass 1) per point of damage: the Warrior's 22 cleave = 0.66 u. |
| `Physics.KaijuClawKnock` | 2 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Kaiju claw knock distance (u, mass 1). |
| `Physics.SlamKnockCentre` | 2.4 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Slam knock distance at the centre and at the edge (u, mass 1), outward. |
| `Physics.SlamKnockEdge` | 0.6 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.BlastKnockCentre` | 1.8 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | TNT / mine knock distance at the centre and at the edge (u, mass 1), outward. |
| `Physics.BlastKnockEdge` | 0.5 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.CrushKnock` | 1 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | DG-99: a landing pillar shoves anyone under it this far (u, mass 1), out of its strip. |
| `Physics.ShieldFrontKnockShare` | 0.3 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | A Warrior's raised shield takes the push from the front: only this share of the knock reaches him. |
| `Physics.KnockSparesCarriers` | false | bool | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | A fighter carrying biomass or corruption is neither shoved nor staggered (keeps deliveries landing). |
| `Physics.HeavyHitDamage` | 20 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Hit tiers (PR #30's table): light under HeavyHitDamage, heavy, critical at CriticalHitDamage or a finishing blow. |
| `Physics.CriticalHitDamage` | 40 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.HeavyStunSeconds` | 0.1 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Hit-stun (real seconds): a hit at or over the victim's Poise staggers; Kaiju hits stun; the slam knocks down. |
| `Physics.KaijuStunSeconds` | 0.3 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.SlamStunSeconds` | 0.5 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.BlastStunSeconds` | 0.2 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.CrushStunSeconds` | 0.3 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.WallsBlockHits` | true | bool | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Walls, barricades and intact breakables block melee, Kaiju hits, slam, blasts and wall breaks. |
| `Physics.KaijuClawCone` | true | bool | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | The claw hits the cone it showed at wind-up start (not the locked target), every hostile in it. |
| `Physics.KaijuClawConeDeg` | 90 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.SlamShockwave` | true | bool | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Slam damage: full inside SlamFullRadiusShare x R, falling linearly to SlamEdgeDamageShare at R. |
| `Physics.SlamFullRadiusShare` | 0.35 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | 1.75 u: anyone touching the solid body (1.3 + r) takes the full slam |
| `Physics.SlamEdgeDamageShare` | 0.38 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.AirDodgesSlam` | true | bool | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | An actor in the air on the resolve tick takes no slam damage and no push. |
| `Physics.KaijuKnockback` | true | bool | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | The Kaiju's claw and slam throw and stagger (KaijuClawKnock / KaijuStunSeconds, SlamKnock* / SlamStunSeconds) even while the fighters' Knockback is off (the owner: "it's not hitting, it's not fighting"). |
| `Physics.KaijuTopples` | true | bool | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | The Kaiju's claw arc and slam ring knock down structures (Topple: each strike takes one hit off every standing piece in the claw cone, or within KaijuSlamToppleShare x SlamRadius of the slam). |
| `Physics.KaijuSlamToppleShare` | 0.6 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.KaijuKnockScale` | 0.5 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Share of the Kaiju's designed throw distances (KaijuClawKnock, SlamKnock*) applied through KaijuKnockback while the fighters' Knockback is off; the stagger (stun) is always full. With Knockback on, throws are full. |
| `Physics.SolidKaiju` | true | bool | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | The Kaiju is an immovable disc fighters cannot enter; it shoves them as it walks; no trample damage. |
| `Physics.KaijuBodyRadius` | 1.3 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.KaijuGridRadius` | 1.1 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | The Kaiju's wall collider while SolidKaiju (KaijuConfig.GridRadius 0.7 otherwise): its body no longer sinks into walls. |
| `Physics.KaijuNavGuard` | true | bool | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | The Kaiju never walks at a point its body cannot reach (it holds at the last cell it fits in), faces the way it actually moved, claws and slams only what it can see, keeps its target unless a clearly better one appear... |
| `Physics.KaijuGiveUpSeconds` | 1.5 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Seconds of no progress (net move under KaijuProgressRadius, not attacking) before the Kaiju gives its target up. |
| `Physics.KaijuIgnoreSeconds` | 4 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Seconds a given-up target is skipped by target choice. |
| `Physics.KaijuProgressRadius` | 1 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.KaijuRetargetMargin` | 2 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | A new target must be this much closer (straight-line units) than the current one to take over. |
| `Physics.KaijuHiddenPenalty` | 6 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Target choice adds this to the distance of a target behind a wall (prefer what it can see). |
| `Physics.BotWideLine` | true | bool | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Bots walk straight at a fight target only when their whole body fits along the line (not just its centre), so the straight-line / route choice does not flip every tick at a wall end; and they do not strafe and swing a... |
| `Physics.KaijuBridgeSqueeze` | true | bool | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | The Kaiju squeezes across the narrow bridges: on a bridge cell, or within KaijuSqueezeHalo cells of one, a cell counts as walkable for it when its wall collider fits at KaijuSqueezeRadius (the stair-stepped diagonal b... |
| `Physics.KaijuSqueezeRadius` | 0.7 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.KaijuSqueezeHalo` | 2 | int | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.KaijuUnsqueezeRate` | 1 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Metres per second the wall collider grows back to KaijuGridRadius on wide ground. |
| `Physics.KaijuHillSiege` | true | bool | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | The Kaiju gets onto the hill. Miners holding the hill drop barricades in the ring's gaps, and one barricade closes a gap to its 1.1 m body (the east gap is two body cells wide) while fighters still slip past, so the h... |
| `Physics.KaijuBarricadeDamage` | 60 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.KaijuSiegeRadius` | 13 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Barricades this far (metres) from the hill centre count as "in the way" (the ring is at 10.5). |
| `Physics.KaijuHillFightRadius` | 13 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | fix/kaiju-hill-1 round 3 (art lead 2026-11-15: "Fighting on the hill"): an owned (not Berserk, not Neutral) Kaiju picks only hostile fighters within KaijuHillFightRadius of the hill centre (the hill disc and the ring ... |
| `Physics.KaijuHillLeash` | 15 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.KaijuBarricadeCrushPerSecond` | 240 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Its body crushes a barricade it presses against (barricade HP per second; 120 HP = half a second), and its path planning treats barricade cells as passable: a fort of crates round the hill holders no longer cuts the h... |
| `Physics.KaijuHitMemorySeconds` | 4 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.BotCalmSteer` | true | bool | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | fix/movement-shiver-2: bot steering with hysteresis. Straight line or route is a choice held at least BotModeHoldSeconds (straight needs the whole body to fit, it is left only when the centre line is blocked); the cir... |
| `Physics.BotModeHoldSeconds` | 0.5 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.BotReachSlack` | 0.4 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.BotPostArrive` | 0.5 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.BotPostArrivePerAlly` | 0.35 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.BotPostArriveMax` | 1.6 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.BotPostRelease` | 0.8 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.BotMoveDeadzone` | 0.15 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.RelaxedSeparation` | true | bool | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Order-free relaxed separation: pushes accumulated, Iterations passes at Relax, capped per tick (mass split off: it cost the passive check 9 of 200 seeds). |
| `Physics.SeparationIterations` | 3 | int | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.SeparationRelax` | 1 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.SeparationMaxStep` | 0.2 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.AllyPushShare` | 0.5 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Teammates push each other this much softer than enemies (a carrier squeezes past). |
| `Physics.AllyPassOpposing` | true | bool | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | U-071 (DG-22 Demolitions soak stall): a bot in Retreat and a teammate walking INTO it (input directions with a dot product under AllyPassDot) do not push at all, so the retreating bot and the allies coming the other w... |
| `Physics.AllyPassDot` | -0.3 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.SeparationByMass` | false | bool | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Separation splits each push by ClassConfig.Mass (false: half each, as the classic pass). |
| `Physics.CornerRounding` | true | bool | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Bodies slide round convex wall corners instead of snagging (S10, every actor). |
| `Physics.CornerNudgeMax` | 0.1 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Largest overlap with a corner cell that is slid round (u); deeper overlaps still stop. |
| `Physics.BlastShockwave` | true | bool | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Blast damage falls from full at the centre to BlastEdgeDamageShare at the edge; push outward; air = push only. |
| `Physics.BlastEdgeDamageShare` | 0.35 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.ChainReaction` | true | bool | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | A blast arms every live TNT or armed mine in its radius to blow on the next tick. |
| `Physics.PillarFallsOnLanding` | true | bool | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | A toppling pillar changes the ground when it lands (Topple.FallTicks later), crushing and pushing anyone under it. |
| `Physics.PillarCrushDamage` | 25 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.ArcCoversBody` | true | bool | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | The cleave arc is widened per target by asin(r / d), so a swing at a big body's flank connects. |
| `Physics.MeatPop` | true | bool | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Meat orbs pop a short deterministic hop from the corpse onto walkable ground instead of stacking. |
| `Physics.MeatPopDistance` | 0.6 | double | `Assets/_Game/Sim/Config/PhysicsConfig.cs` |  |
| `Physics.CleaveMaxTargets` | 0 | int | `Assets/_Game/Sim/Config/PhysicsConfig.cs` | Most enemies one swing can hit (0 = no cap; OD-10 says no cap for now). |

## Depth

| Path | Value | Type | File | Meaning |
|---|---|---|---|---|
| `Depth.Classic` | false | bool | `Assets/_Game/Sim/Config/DepthConfig.cs` | Master switch: true = none of the mechanics-depth rules run (the "classic" setting). |
| `Depth.Roles.Enabled` | true | bool | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Roles.MayFeed` | [true, true, true, true, true, true] | bool[] | `Assets/_Game/Sim/Config/DepthConfig.cs` | May this class hand biomass (plant, meat, wood, water) to the egg? U-070 (owner 2026-11-12, supersedes U-063's Farmers-only feeding): every class, at every team size, as in the browser. |
| `Depth.Roles.BestFeeder` | [false, true, false, false, false, false] | bool[] | `Assets/_Game/Sim/Config/DepthConfig.cs` | U-070: the class that is BEST at feeding (the Farmer): its deliveries count BestFeederBonus extra, on top of its browser carry (3 a trip) and gather speed (1 s). Other classes hand their food to it for the PassBonus. |
| `Depth.Roles.BestFeederBonus` | 0.25 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | U-070: extra allegiance share of a best feeder's delivery (0.25 = a Farmer's unit counts 1.25). Chosen from the PR table. |
| `Depth.Roles.PassBonus` | 0.1 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | U-070: extra allegiance share of a unit that reached the egg through a hand-off to a Farmer or the team stock (the optional plays): paid once, on delivery, never on a deposit (no bank-and-withdraw loop). |
| `Depth.Roles.BestFeederGatherBias` | 1.25 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | U-070 bots: a Farmer bot's gather utility is scaled by this (it prioritises feeding). |
| `Depth.Roles.DeliverNearShrine` | 10 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | U-070 bots: any bot holding food within this many units of the shrine goes to deliver it. |
| `Depth.Roles.MayCorrupt` | [true, true, true, true, true, false] | bool[] | `Assets/_Game/Sim/Config/DepthConfig.cs` | May this class gather, carry and deliver corruption? U-072 (2026-11-12): every class but the Healer (she purifies). |
| `Depth.Roles.CorruptionRunner` | [true, false, true, true, false, false] | bool[] | `Assets/_Game/Sim/Config/DepthConfig.cs` | U-072 bots: the classes a team that is behind sends on a deliberate corruption run first (the raiders). |
| `Depth.Roles.HandoffRange` | 1.6 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | A carrier that may not feed hands its biomass to an allied feeder within this distance (edge to edge) by holding interact. |
| `Depth.Roles.RefuseLockTicks` | 45 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Sim ticks between two DeliverRefused events for one actor (a held key never floods the event ring). |
| `Depth.Roles.ClassMix` | [0.3125, 0.25, 0.125, 0.125, 0.0625, 0.125] | double[] | `Assets/_Game/Sim/Config/DepthConfig.cs` | The bot lineup when the rules are on (replaces Bots.ClassMix): every class on the field so every role exists. |
| `Depth.Roles.SmallTeamMax` | 8 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | The lineup for a team of SmallTeamMax or fewer: more fighters, no Demolitions or Builder (a five with one of each class had a single Warrior and two classes with no weapon). |
| `Depth.Roles.SmallTeamClassMix` | [0.4, 0.2, 0.2, 0, 0, 0.2] | double[] | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Roles.EscortSeekRange` | 30 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Bots: an escort (an egg-duty bot that may not feed) follows the nearest allied carrier within this many units. |
| `Depth.Roles.EscortKeepDistance` | 2.5 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Bots: an escort stops this close to the carrier it guards. |
| `Depth.Roles.EscortUtility` | 0.75 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Bots: utility of escorting (over the 0.6 x hp fight of an egg-duty bot, under an intercept at 1). |
| `Depth.Roles.HillSquadFraction` | 0.5 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | U-076 bots: the hill squad. Every director period, ceil(hill-duty bots x HillSquadFraction) of a team's hill-duty bots that do not run supply hold the hill and leave the side jobs (power-ups, supply drops, calls other... |
| `Depth.Roles.HillSquadStyleRank` | [1, 0, 3, 2] | double[] | `Assets/_Game/Sim/Config/DepthConfig.cs` | U-076: squad rank per play style, indexed Brawler, Guard, Harvester, Sapper (BotNames). |
| `Depth.Roles.ShortHandedMinShare` | 0.15 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | U-077 bots: the director's short-handed plan (CM-09: one egg-duty bot, everyone else on the hill) starts only when the team is down by at least this share of the other side's active players. |
| `Depth.Sources.Enabled` | true | bool | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Sources.WoodAnchors` | [8, 29, 27, 14, 27, 59] | double[] | `Assets/_Game/Sim/Config/DepthConfig.cs` | Wood groves: (x, z) anchors on the west half, each mirrored to the east; placed on the nearest open floor. |
| `Depth.Sources.WaterAnchors` | [43, 45, 50, 6, 56, 64] | double[] | `Assets/_Game/Sim/Config/DepthConfig.cs` | Water springs: west-half anchors, mirrored; an anchor on the centre line (x = 56) is a single spring. |
| `Depth.Sources.WoodCharges` | 4 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Sources.WaterCharges` | 3 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Sources.WoodRegrowTicks` | 600 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Ticks for one charge to grow back (wood 20 s, water 15 s). |
| `Depth.Sources.WaterRegrowTicks` | 450 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Sources.WoodGatherScale` | [1, 1.5, 0.5, 0.75, 0.5, 1] | double[] | `Assets/_Game/Sim/Config/DepthConfig.cs` | Gather time = class GatherSeconds x this. Builders and Miners chop fastest. |
| `Depth.Sources.WaterGatherScale` | [1, 1, 1, 1, 1, 0.67] | double[] | `Assets/_Game/Sim/Config/DepthConfig.cs` | Healers and Farmers draw water fastest. |
| `Depth.Sources.WoodAllegiancePerUnit` | 7 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Allegiance per unit fed to the egg (plant is 10, meat 6). |
| `Depth.Sources.WaterAllegiancePerUnit` | 4 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Sources.WaterCoolPerUnit` | 3 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Instability one unit of water removes when fed to the egg (a corruption unit adds 9). |
| `Depth.Sources.BankRange` | 4.5 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | The base zone: a press of interact within this distance of the own pad centre banks the load. |
| `Depth.Sources.PlaceSearchRings` | 8 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Placement: rings searched around an anchor, and keep-outs from other landmarks. |
| `Depth.Sources.NodeKeepOut` | 4 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Sources.ShrineKeepOut` | 5.5 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Sources.HillKeepOut` | 3 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Sources.PadKeepOut` | 2 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Sources.SupplyFraction` | 0.125 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Bots: floor(living bots x this) per team run supply before the hatch (16: 2, 5: 0). |
| `Depth.Sources.SupplyClassRank` | [9, 9, 1, 2, 0, 9] | double[] | `Assets/_Game/Sim/Config/DepthConfig.cs` | Bots: which classes run supply, lowest first; 9 = never. |
| `Depth.Sources.SupplyUtility` | 0.8 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Bots: utility of the supply run (under a hill bot's fight at full health, over the hill's 0.7). |
| `Depth.Stations.Enabled` | true | bool | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Stations.Range` | 4.5 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | The station zone: within this distance of the own pad centre. |
| `Depth.Stations.UpgradeWood` | [3, 5] | double[] | `Assets/_Game/Sim/Config/DepthConfig.cs` | Wood to go from level L to L + 1 (index L - 1). |
| `Depth.Stations.UpgradeWater` | [1, 2] | double[] | `Assets/_Game/Sim/Config/DepthConfig.cs` | Water to go from level L to L + 1. |
| `Depth.Stations.MaxHpBonus` | [0.15, 0.3] | double[] | `Assets/_Game/Sim/Config/DepthConfig.cs` | Max HP bonus at level L + 1 (index L - 1), over the class row. |
| `Depth.Stations.SwitchAbilityLockSeconds` | 3 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Seconds the ability stays locked after a live class switch. |
| `Depth.Stations.BotBuyPeriodTicks` | 30 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Bots: a Builder bot in its station tries to buy once per this many ticks. |
| `Depth.Pickups.Enabled` | true | bool | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pickups.PickupRange` | 1.2 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Walk-over reach from the pickup centre, added to the actor's radius. |
| `Depth.Pickups.Capacity` | 96 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Slots of the fixed pickup pool. |
| `Depth.Pickups.CoinsPerKnockOut` | 3 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Coins a knocked-out actor leaves where it fell, and how long they lie there (20 s). |
| `Depth.Pickups.CoinDropLifetimeTicks` | 600 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pickups.CoinAnchors` | [31, 17, 31, 56, 46, 29, 46, 51, 52, 11] | double[] | `Assets/_Game/Sim/Config/DepthConfig.cs` | Coin piles on the map: west-half (x, z) anchors, each mirrored; value, first spawn and respawn after a pick-up (30 s). |
| `Depth.Pickups.CoinPileValue` | 5 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pickups.CoinFirstTicks` | 150 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pickups.CoinRespawnTicks` | 900 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pickups.PowerSpotsZ` | [30, 50, 14, 66] | double[] | `Assets/_Game/Sim/Config/DepthConfig.cs` | Power-up spots on the centre line (x = half the map width): their z. |
| `Depth.Pickups.FirstPowerUpTicks` | 600 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | First power-up at 20 s, then one every 45 s; announced 5 s before it can be taken; gone 30 s after that. |
| `Depth.Pickups.PowerUpPeriodTicks` | 1350 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pickups.PowerUpArmTicks` | 150 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pickups.PowerUpLifetimeTicks` | 900 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pickups.HasteSpeed` | 1.3 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pickups.HasteTicks` | 300 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pickups.MightDamage` | 1.5 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pickups.MightTicks` | 300 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pickups.WardHp` | 60 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pickups.WardTicks` | 450 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pickups.DropMinTicks` | 60 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | A knocked-out carrier drops its power-up when at least this much time was left; the drop lies 15 s. |
| `Depth.Pickups.DropLifetimeTicks` | 450 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pickups.BotGrabRange` | 9 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Bots: a bot in transit or in a fight goes for a power-up within this range and in line of sight, at this utility. |
| `Depth.Pickups.BotGrabUtility` | 0.97 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pings.Enabled` | true | bool | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pings.RateCount` | 3 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | At most RateCount pings per actor in any RateWindowTicks (3 per 5 s, the HUD's limit). |
| `Depth.Pings.RateWindowTicks` | 150 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pings.PingLifeTicks` | 180 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Ticks the marker lives (6 s; the view fades it). An answer already taken runs its own timer. |
| `Depth.Pings.AnswerRange` | 40 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pings.MaxAttack` | 3 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pings.MaxDefend` | 3 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pings.MaxHelp` | 2 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pings.HillMinMates` | 2 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | A bot holding the hill answers only with at least this many teammates on the hill. |
| `Depth.Pings.AttackSeekRange` | 8 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pings.AttackTicks` | 360 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pings.ArriveRange` | 1.5 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pings.DefendHoldRange` | 5 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pings.DefendReach` | 3 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pings.DefendTicks` | 360 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pings.HelpTicks` | 240 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pings.HelpKeepDistance` | 2.5 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pings.OrderUtility` | 0.98 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Utility of following an order (over the hill's 0.7 + inertia, under a retreat's 0.9 only for the hurt, who drop the order first). |
| `Depth.Pings.RouteSlotsPerTeam` | 4 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Route slots per team (one per answered ping, round robin; a bot whose slot was reused walks straight). |
| `Depth.Pings.BotCalls` | true | bool | `Assets/_Game/Sim/Config/DepthConfig.cs` | Bots call too. |
| `Depth.Pings.BotHelpHpFraction` | 0.35 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pings.BotPingCooldownTicks` | 600 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pings.BotTeamPingGapTicks` | 240 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pings.BotPingResponders` | 1 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pings.WarriorGuardShare` | 0.4 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Play styles: share of Warriors that are Guards, how readily each style fights, and its distance multiplier when answering Attack, and Defend or Help. |
| `Depth.Pings.StyleFightScale` | [1.15, 0.95, 0.8, 1] | double[] | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pings.StyleAttackBias` | [0.6, 1, 1.5, 1] | double[] | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Pings.StyleDefendBias` | [1, 0.6, 1.5, 1] | double[] | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Events.Enabled` | true | bool | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Events.BridgeCollapse` | false | bool | `Assets/_Game/Sim/Config/DepthConfig.cs` | Bridge collapse in the event rotation (2026-11-13, off by default). |
| `Depth.Events.FirstEventTicks` | 1500 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | First event at 50 s, then one every 60 s; the three kinds rotate from a seed-fixed start. |
| `Depth.Events.PeriodTicks` | 1800 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Events.DropSpotsZ` | [34, 46, 22, 58] | double[] | `Assets/_Game/Sim/Config/DepthConfig.cs` | Supply drop: centre-line spots (their z), warning 8 s, claim by standing 3 s uncontested within range, gone after 30 s. |
| `Depth.Events.DropWarnTicks` | 240 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Events.DropClaimRange` | 2.5 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Events.DropClaimTicks` | 90 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Events.DropLifetimeTicks` | 900 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Events.DropWood` | 4 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Events.DropWater` | 2 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Events.DropCoins` | 10 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Events.DropPowerUpDelayTicks` | 30 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Events.BotDropRange` | 12 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Bots: a bot within this range and in line of sight walks to the drop, at this utility (a healthy hill bot's fight still wins). |
| `Depth.Events.BotDropUtility` | 0.85 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Events.EggWindowTicks` | 600 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Egg exposed: 20 s in which every delivery counts this many times toward allegiance. |
| `Depth.Events.EggFeedScale` | 2 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Events.BridgeWarnTicks` | 240 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Bridge collapse: warning 8 s; the middle third within this half width falls; a span with fewer bridge cells there is skipped. |
| `Depth.Events.BridgeHalfWidth` | 3 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Events.BridgeMinCells` | 2 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Events.BridgeRepairRange` | 3 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | A Builder within this range of a broken end holds interact 3 s and pays this much wood; else it rebuilds itself after 45 s. |
| `Depth.Events.BridgeRepairTicks` | 90 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Events.BridgeRepairWood` | 2 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.Events.BridgeAutoRepairTicks` | 1350 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.LightWeapons.Enabled` | true | bool | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.LightWeapons.Builder.Damage` | 16 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Damage per hit (before the Might pickup). |
| `Depth.LightWeapons.Builder.Range` | 1.5 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Reach from the wielder's centre (u); a target counts when its body edge is inside. |
| `Depth.LightWeapons.Builder.ArcDeg` | 90 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Full width of the swing arc (degrees). |
| `Depth.LightWeapons.Builder.CooldownSeconds` | 0.65 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Seconds between swings (the attack cooldown; the Healer shares it with her Mend). |
| `Depth.LightWeapons.Builder.WindupSeconds` | 0.1 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Wind-up before contact and follow-through after it (real seconds at the pace; 0 with sim physics off). |
| `Depth.LightWeapons.Builder.RecoverySeconds` | 0.08 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.LightWeapons.Builder.Shove` | 0.5 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Push on every hit that lands (u travelled at mass 1; heavier classes move less). With fighter knockback on, the normal damage knock counts toward it, so the total push is this, never more. |
| `Depth.LightWeapons.Demolitions.Damage` | 9 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Damage per hit (before the Might pickup). |
| `Depth.LightWeapons.Demolitions.Range` | 1.3 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Reach from the wielder's centre (u); a target counts when its body edge is inside. |
| `Depth.LightWeapons.Demolitions.ArcDeg` | 90 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Full width of the swing arc (degrees). |
| `Depth.LightWeapons.Demolitions.CooldownSeconds` | 0.75 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Seconds between swings (the attack cooldown; the Healer shares it with her Mend). |
| `Depth.LightWeapons.Demolitions.WindupSeconds` | 0.12 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Wind-up before contact and follow-through after it (real seconds at the pace; 0 with sim physics off). |
| `Depth.LightWeapons.Demolitions.RecoverySeconds` | 0.1 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.LightWeapons.Demolitions.Shove` | 0.5 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Push on every hit that lands (u travelled at mass 1; heavier classes move less). With fighter knockback on, the normal damage knock counts toward it, so the total push is this, never more. |
| `Depth.LightWeapons.Healer.Damage` | 8 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Damage per hit (before the Might pickup). |
| `Depth.LightWeapons.Healer.Range` | 1.2 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Reach from the wielder's centre (u); a target counts when its body edge is inside. |
| `Depth.LightWeapons.Healer.ArcDeg` | 90 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Full width of the swing arc (degrees). |
| `Depth.LightWeapons.Healer.CooldownSeconds` | 0.8 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Seconds between swings (the attack cooldown; the Healer shares it with her Mend). |
| `Depth.LightWeapons.Healer.WindupSeconds` | 0.12 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Wind-up before contact and follow-through after it (real seconds at the pace; 0 with sim physics off). |
| `Depth.LightWeapons.Healer.RecoverySeconds` | 0.1 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.LightWeapons.Healer.Shove` | 0.6 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | Push on every hit that lands (u travelled at mass 1; heavier classes move less). With fighter knockback on, the normal damage knock counts toward it, so the total push is this, never more. |
| `Depth.Hut.On` | true | bool | `Assets/_Game/Sim/Config/HutConfig.cs` | The rule's own switch (Full profile only: systems read it through DepthRules.On). |
| `Depth.Hut.LevelCost` | [6, 10, 14, 18, 24] | double[] | `Assets/_Game/Sim/Config/HutConfig.cs` | Ore each level costs, levels 1 to 5 (72 in all). The hut starts at level 0. |
| `Depth.Hut.StatPerLevel` | 0.05 | double | `Assets/_Game/Sim/Config/HutConfig.cs` | +5% max HP, damage dealt and healing per level, every class of the team (move speed and cooldowns are not scaled). |
| `Depth.Hut.MineTicks` | 30 | double | `Assets/_Game/Sim/Config/HutConfig.cs` | One channel per ore (30 ticks = 1.0 s); a hit restarts it. |
| `Depth.Hut.OreCarry` | 3 | double | `Assets/_Game/Sim/Config/HutConfig.cs` | Ore a Miner carries (his class CarryCapacity row stays 1 for every other kind). |
| `Depth.Hut.HaulTicks` | 150 | double | `Assets/_Game/Sim/Config/HutConfig.cs` | 150 ticks = 5 s of HaulSpeed and no carry slowdown. |
| `Depth.Hut.HaulSpeed` | 1.2 | double | `Assets/_Game/Sim/Config/HutConfig.cs` |  |
| `Depth.Hut.OreAnchors` | [31, 13, 31, 59, 42, 40] | double[] | `Assets/_Game/Sim/Config/HutConfig.cs` | (31,13) NW courtyard north, (31,59) SW courtyard south, (42,40) central island west rim (contested). |
| `Depth.Hut.OreCharges` | 6 | double | `Assets/_Game/Sim/Config/HutConfig.cs` |  |
| `Depth.Hut.OreRegrowTicks` | 360 | double | `Assets/_Game/Sim/Config/HutConfig.cs` | One charge regrows per 360 ticks (12 s; was 450 = 15 s). b14-c item 1 (16v16 L5 in 4 of 16 matches, limit one third): the cause is the r3 HILL SHIFT, not dodge or walls. |
| `Depth.Hut.ExtraWoodAnchors` | [40, 27, 40, 53] | double[] | `Assets/_Game/Sim/Config/HutConfig.cs` | More trees for the Builder (Jeisil): added to the groves, mirrored, so 10 groves instead of 6. |
| `Depth.Hut.BuilderTerraform` | true | bool | `Assets/_Game/Sim/Config/HutConfig.cs` | While the hut rule is on, the dig / place terraform (F, Terraform.cs: same costs, reach, carry and rate cap) belongs to the BUILDER instead of the Miner (the Miner's F is MINE). |
| `Depth.Hut.BotMineUtility` | 0.82 | double | `Assets/_Game/Sim/Config/HutConfig.cs` | Task MineOre utility (supply is 0.8, corrupt 0.85 x greed). |
| `Depth.Hut.BotCarryUtility` | 0.92 | double | `Assets/_Game/Sim/Config/HutConfig.cs` | Task utility once the bot carries ore (mining on, or the hut run): above the shrine delivery utility (0.9) so a Miner bot never walks ore to the egg. |
| `Depth.Hut.BotHaulEnemyRange` | 8 | double | `Assets/_Game/Sim/Config/HutConfig.cs` | HAUL when carrying ore and an enemy is this close (u). |
| `Depth.Hut.BotHaulHomeOre` | 2 | double | `Assets/_Game/Sim/Config/HutConfig.cs` | HAUL on the way to the hut with this much ore. |
| `Depth.Hut.BotFightRange` | 8 | double | `Assets/_Game/Sim/Config/HutConfig.cs` | An empty-handed Miner bot with an enemy this close fights (today's logic) instead of walking to a vein (u). |
| `Depth.Hut.BotFightWithOreRange` | 4 | double | `Assets/_Game/Sim/Config/HutConfig.cs` | b13 integrator tuning pass: a Miner bot carrying ore still fights back when an enemy is this close (u). |
| `Depth.Hut.BotDefendUtility` | 1 | double | `Assets/_Game/Sim/Config/HutConfig.cs` | b13 r3 (Miner bots fight): the Fight utility BotMine offers when an empty-handed Miner bot sees an enemy within BotFightRange (with ore: BotFightWithOreRange), and at the top level when he stands on the hill (radius p... |
| `Depth.Hut.BotTopFightHillMargin` | 2 | double | `Assets/_Game/Sim/Config/HutConfig.cs` |  |
| `Depth.Hut.BotHillShiftFromLevel` | 3 | int | `Assets/_Game/Sim/Config/HutConfig.cs` | b13 r3: the HILL SHIFT (BotMine): from this hut level a Miner bot that has just banked his ore spends BotHillShiftSeconds on the hill before mining again (0 s = off). |
| `Depth.Hut.BotHillShiftSeconds` | 15 | double | `Assets/_Game/Sim/Config/HutConfig.cs` |  |
| `Depth.Hut.BotHillShiftAheadSeconds` | 45 | double | `Assets/_Game/Sim/Config/HutConfig.cs` | b13 r3 integrator (snowball guard, "higher-level team at 6:00 wins at most 75%"): the shift when his team's hut is AHEAD of the enemy's (longer, and no per-team cap: the leader's Miners mine less) and when it is BEHIN... |
| `Depth.Hut.BotHillShiftBehindSeconds` | 0 | double | `Assets/_Game/Sim/Config/HutConfig.cs` |  |
| `Depth.Hut.BotHillShiftMaxPerTeam` | 1 | int | `Assets/_Game/Sim/Config/HutConfig.cs` | At most this many of a team's Miners are on a hill shift at once (the others keep mining). |
| `Depth.Hut.BotEscapeUtility` | 2 | double | `Assets/_Game/Sim/Config/HutConfig.cs` | A Miner bot that ended up in Deliver with ore (the shrine would refuse it) is pulled back to the hut at this utility. |
| `Depth.Hut.BotTaskSeconds` | 20 | double | `Assets/_Game/Sim/Config/HutConfig.cs` | A task lasts this long without a fresh think (s). |
| `Depth.Build.On` | true | bool | `Assets/_Game/Sim/Config/BuildConfig.cs` | The rule's own switch (Full profile only: systems read it through DepthRules.On). |
| `Depth.Build.Reach` | 3 | double | `Assets/_Game/Sim/Config/BuildConfig.cs` | The aim point is clamped to this distance from the Builder; the cell under it is the piece's centre. |
| `Depth.Build.AimAxisMin` | 0.3 | double | `Assets/_Game/Sim/Config/BuildConfig.cs` | Below this aim distance the wall's axis follows his facing instead of the aim direction. |
| `Depth.Build.WallCells` | 3 | double | `Assets/_Game/Sim/Config/BuildConfig.cs` | Cells in a wall (tier 0 and 1, and every short wall). |
| `Depth.Build.WallCellsTier2` | 5 | double | `Assets/_Game/Sim/Config/BuildConfig.cs` | Cells in a tall wall at tier 2 (hut level 4 to 5). |
| `Depth.Build.TierAtHutLevel` | [0, 0, 1, 1, 2, 2] | int[] | `Assets/_Game/Sim/Config/BuildConfig.cs` | Tier by the team's hut level 0..5 (Blacksmith.Level): 0 = short pieces only, 1 = tall pieces, 2 = 5-cell tall walls at TallHp2. |
| `Depth.Build.HillKeepout` | 7 | double | `Assets/_Game/Sim/Config/BuildConfig.cs` | No piece cell within this distance of the hill centre. b16: 7 u (was 3 u, inside a 6 u scoring disc, so a Builder could wall its outer half). |
| `Depth.Build.ActorClearance` | 0.9 | double | `Assets/_Game/Sim/Config/BuildConfig.cs` | No piece cell where a living actor or the hatched Kaiju is within this distance + its radius of the cell centre (MinerBarricade.MinDistanceFromActor). |
| `Depth.Build.ShortHp` | 60 | double | `Assets/_Game/Sim/Config/BuildConfig.cs` | Short pieces (Cell.LowWall: a jump clears them): HP per cell and life. |
| `Depth.Build.ShortLifeTicks` | 1350 | double | `Assets/_Game/Sim/Config/BuildConfig.cs` |  |
| `Depth.Build.TallHp` | 120 | double | `Assets/_Game/Sim/Config/BuildConfig.cs` | Tall pieces (Cell.Barricade: a jump does not clear them): HP per cell at tier 1, at tier 2, and life. |
| `Depth.Build.TallHp2` | 150 | double | `Assets/_Game/Sim/Config/BuildConfig.cs` |  |
| `Depth.Build.TallLifeTicks` | 1800 | double | `Assets/_Game/Sim/Config/BuildConfig.cs` |  |
| `Depth.Build.MaxCellsPerBuilder` | 15 | double | `Assets/_Game/Sim/Config/BuildConfig.cs` | Wall cells one Builder may have standing; building past it crumbles his oldest piece first. |
| `Depth.Build.LockTicks` | 18 | double | `Assets/_Game/Sim/Config/BuildConfig.cs` | Ticks between two builds of one Builder (0.6 s). |
| `Depth.Build.TntDamage` | 60 | double | `Assets/_Game/Sim/Config/BuildConfig.cs` | A TNT blast takes this much HP off every enemy piece cell whose centre is within BlastRadius. |
| `Depth.Build.PoolBuildersPerTeam` | 4 | double | `Assets/_Game/Sim/Config/BuildConfig.cs` | The barricade pool grows at world creation by MaxCellsPerBuilder x this x 2 teams slots (class switching can add Builders; past it a build is refused "full"). |
| `Depth.Build.CostShortWall` | 1 | double | `Assets/_Game/Sim/Config/BuildConfig.cs` |  |
| `Depth.Build.CostTallWall` | 2 | double | `Assets/_Game/Sim/Config/BuildConfig.cs` |  |
| `Depth.Build.CostBlock` | 1 | double | `Assets/_Game/Sim/Config/BuildConfig.cs` |  |
| `Depth.Build.CostFill` | 1 | double | `Assets/_Game/Sim/Config/BuildConfig.cs` |  |
| `Depth.Build.StartWood` | 4 | double | `Assets/_Game/Sim/Config/BuildConfig.cs` | Wood each team starts with for walls (its own credit, so BuilderPieces.StartBiomass is not counted twice). |
| `Depth.Build.BotHillEnemies` | 3 | double | `Assets/_Game/Sim/Config/BuildConfig.cs` | Rule 1: the team holds the hill and this many living enemies are within BotHillEnemyRange of its centre. |
| `Depth.Build.BotHillEnemyRange` | 14 | double | `Assets/_Game/Sim/Config/BuildConfig.cs` |  |
| `Depth.Build.BotHillEdgeExtra` | 1.5 | double | `Assets/_Game/Sim/Config/BuildConfig.cs` | Rule 1: the wall goes at hill radius + this toward the enemy centroid, at most once per BotHillEveryTicks. |
| `Depth.Build.BotHillEveryTicks` | 90 | double | `Assets/_Game/Sim/Config/BuildConfig.cs` | b13 integrator: 180 -> 90 (walls per 16v16 match 1.5 after the first pass, need 2) |
| `Depth.Build.BotGuardHpShare` | 0.5 | double | `Assets/_Game/Sim/Config/BuildConfig.cs` | Rule 2: own HP under this share of max and an enemy within BotGuardRange: a short wall BotGuardDistance toward it. |
| `Depth.Build.BotGuardRange` | 5 | double | `Assets/_Game/Sim/Config/BuildConfig.cs` | b13 integrator: 4 -> 5 |
| `Depth.Build.BotGuardDistance` | 2 | double | `Assets/_Game/Sim/Config/BuildConfig.cs` | b13 integrator: 1.5 -> 2.0 (fewer refusals for overlapping the fight) |
| `Depth.Dodge.On` | true | bool | `Assets/_Game/Sim/Config/DodgeConfig.cs` | The rule's own switch (Full profile only: systems read it through DepthRules.On). |
| `Depth.Dodge.Distance` | 3 | double | `Assets/_Game/Sim/Config/DodgeConfig.cs` | Dash length (u) and its ticks (0.2 s); the per-tick shares are an ease-out (Dodge.Share). |
| `Depth.Dodge.DashTicks` | 6 | int | `Assets/_Game/Sim/Config/DodgeConfig.cs` |  |
| `Depth.Dodge.IFrameTicks` | 5 | int | `Assets/_Game/Sim/Config/DodgeConfig.cs` | Invulnerable on dash ticks 1 to IFrameTicks (0.17 s), every cause but Fall. |
| `Depth.Dodge.RecoverTicks` | 2 | int | `Assets/_Game/Sim/Config/DodgeConfig.cs` | Then this many ticks of walking at RecoverSpeedScale of the class speed. |
| `Depth.Dodge.RecoverSpeedScale` | 0.5 | double | `Assets/_Game/Sim/Config/DodgeConfig.cs` |  |
| `Depth.Dodge.CooldownTicks` | 90 | int | `Assets/_Game/Sim/Config/DodgeConfig.cs` | From the press to the next dodge (3.0 s). |
| `Depth.Dodge.MinMoveInput` | 0.2 | double | `Assets/_Game/Sim/Config/DodgeConfig.cs` | The move input decides the direction when its length is over this; else the facing. |
| `Depth.Dodge.MinClearTicks` | 2 | int | `Assets/_Game/Sim/Config/DodgeConfig.cs` | A planned path with fewer clear ticks than this is refused. |
| `Depth.Dodge.DodgeReward` | true | bool | `Assets/_Game/Sim/Config/DodgeConfig.cs` | The reward rule's own switch: a melee swing dodged by an enemy (it started its dodge during the wind-up from a spot the swing would have hit, or took the contact inside its i-frames) leaves the WHIFFING attacker open ... |
| `Depth.Dodge.DodgePunishSeconds` | 0.8 | double | `Assets/_Game/Sim/Config/DodgeConfig.cs` | Real seconds after a dodged whiff's contact tick in which a melee hit on the attacker is a PUNISH critical (CombatFeel crit kind 2). |
| `Depth.Dodge.DodgeRewardHumansOnly` | true | bool | `Assets/_Game/Sim/Config/DodgeConfig.cs` | px DM (lead's call 18): the DodgePunishSeconds window only when the dodger is a human seat; a bot's dodge leaves the attacker its own whiff recovery (batch 16). |
| `Depth.Dodge.PerfectDodgeTicks` | 2 | int | `Assets/_Game/Sim/Config/DodgeConfig.cs` | A dodge started this many ticks or fewer before the contact tick is PERFECT (HitBlocked Tier 1). |
| `Depth.Dodge.PerfectDodgeCooldownRefund` | 0 | double | `Assets/_Game/Sim/Config/DodgeConfig.cs` | Share of the dodge cooldown a PERFECT dodge gives back (0 = none). |
| `Depth.Dodge.ReactionTicks` | [12, 8, 5] | int[] | `Assets/_Game/Sim/Config/DodgeConfig.cs` | A bot reacts to a threat only once it has existed this many ticks (the ORDER's numbers). |
| `Depth.Dodge.DodgeChance` | [0.15, 0.35, 0.6] | double[] | `Assets/_Game/Sim/Config/DodgeConfig.cs` | Chance a bot dodges a slam, claw or melee threat (one decision per threat per bot, a stateless hash of seed, tick and id). |
| `Depth.Dodge.TntChance` | [0.1, 0.25, 0.4] | double[] | `Assets/_Game/Sim/Config/DodgeConfig.cs` | b13 r3: chance a bot dodges an enemy TNT it stands next to (its own roll, lower than the others). |
| `Depth.Dodge.SlamTicksLeft` | 15 | int | `Assets/_Game/Sim/Config/DodgeConfig.cs` | Kaiju slam: the telegraph circle covers the bot with this many ticks or fewer left. |
| `Depth.Dodge.TntFuseTicksLeft` | 20 | int | `Assets/_Game/Sim/Config/DodgeConfig.cs` | Enemy TNT: landed, this many fuse ticks or fewer left, the bot within BlastRadius + TntSlack. |
| `Depth.Dodge.TntSlack` | 0.3 | double | `Assets/_Game/Sim/Config/DodgeConfig.cs` |  |
| `Depth.Dodge.MeleeSlack` | 0.3 | double | `Assets/_Game/Sim/Config/DodgeConfig.cs` | Enemy melee at the bot within the attacker's reach + MeleeSlack (+ the bot's body). |
| `Depth.Dodge.MeleeThreatIsTheCycle` | true | bool | `Assets/_Game/Sim/Config/DodgeConfig.cs` | b13 r3: a melee threat is the attacker's whole swing CYCLE aimed at the bot (wind-up, then its attack cooldown until the next swing), not only the wind-up. |
| `Depth.Dodge.HillAware` | true | bool | `Assets/_Game/Sim/Config/DodgeConfig.cs` | b13 r3 hill-aware dodges: a bot standing inside the hill ring only takes a dodge whose end stays at least HillMargin inside the ring (it tries the threat direction, then turned 45, 90, 135 and 180 degrees, never towar... |
| `Depth.Dodge.HillMargin` | 0.5 | double | `Assets/_Game/Sim/Config/DodgeConfig.cs` |  |
| `Depth.Dodge.JumpProbe` | 1 | double | `Assets/_Game/Sim/Config/DodgeConfig.cs` | Jump: a LowWall within JumpProbe u ahead of the steering and the cell past it walkable; at most once per JumpEveryTicks. |
| `Depth.Dodge.JumpEveryTicks` | 30 | int | `Assets/_Game/Sim/Config/DodgeConfig.cs` |  |
| `Depth.KaijuTypes.On` | true | bool | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` | The rule's own switch (Full profile only: systems read it through DepthRules.On). |
| `Depth.KaijuTypes.RefShare` | [0.76, 0.17, 0.03, 0.04] | double[] | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` | Reference share per kind (plant, meat, wood, water): a kind's share of the feed divided by this is its score. |
| `Depth.KaijuTypes.RefFloor` | 0.02 | double | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` | The floor applied when pinning RefShare to a kind the control never feeds (wood, water). |
| `Depth.KaijuTypes.TieEps` | 1E-09 | double | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` | Two best scores within this of each other = a tie = ELDER. |
| `Depth.KaijuTypes.ElderBelowScore` | 1.12 | double | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` | b13 r3 (ELDER reachable): a BALANCED feed hatches ELDER. When the best score is below this (no kind fed more than 3 % over its reference share) the mix is "today's mix" and today's Kaiju hatches. |
| `Depth.KaijuTypes.LevelUnits` | [8, 16, 24] | double[] | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` | Units of the type's own kind fed (both teams) for power level 1, 2, 3 (below the first: level 0, trait only). |
| `Depth.KaijuTypes.GroveHpScale` | 1.05 | double | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` | b13 r3 tuning (first Kaiju knock-out +24 % against the control, limit 20 %): GROVE was the cause. |
| `Depth.KaijuTypes.GroveSpeedScale` | 0.98 | double | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` |  |
| `Depth.KaijuTypes.RegrowthDelayTicks` | 240 | int | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` | REGROWTH starts after this many Kaiju ticks without damage (240 = 8 s at 30 Hz; batch 13 shipped 150). |
| `Depth.KaijuTypes.RegrowthPctPerSecond` | [0.2, 0.35, 0.5] | double[] | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` | REGROWTH per level 1..3: percent of max HP healed per second (never above max, not while knocked out; batch 13 shipped 0.4 / 0.7 / 1.0). |
| `Depth.KaijuTypes.BruteMeleeDamageScale` | 1.15 | double | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` |  |
| `Depth.KaijuTypes.BruteSpeedScale` | 1.08 | double | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` |  |
| `Depth.KaijuTypes.BruteHpScale` | 0.95 | double | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` |  |
| `Depth.KaijuTypes.FrenzyBelowHpShare` | 0.5 | double | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` | FRENZY applies below this share of max HP. |
| `Depth.KaijuTypes.FrenzyMeleeCooldownScale` | [0.85, 0.75, 0.65] | double[] | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` | FRENZY per level 1..3: melee (claw) cooldown multiplier. |
| `Depth.KaijuTypes.TimberHpScale` | 1.05 | double | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` |  |
| `Depth.KaijuTypes.TimberSlamRadiusAdd` | 0.75 | double | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` |  |
| `Depth.KaijuTypes.BarkskinExplosionScale` | [0.8, 0.7, 0.6] | double[] | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` | BARKSKIN per level 1..3: multiplier on explosion damage to the Kaiju (DamageCause.Explosion: TNT). |
| `Depth.KaijuTypes.MireSlamCooldownScale` | 0.8 | double | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` |  |
| `Depth.KaijuTypes.MireSpeedScale` | 0.92 | double | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` |  |
| `Depth.KaijuTypes.ShroudTriggerCount` | 3 | int | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` | SHROUD triggers when at least this many affected fighters are within ShroudTriggerRange of the Kaiju. |
| `Depth.KaijuTypes.ShroudTriggerRange` | 8 | double | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` |  |
| `Depth.KaijuTypes.ShroudPuffTicks` | 15 | int | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` | The puff telegraph (event KaijuPower) before the cloud, in ticks (15 = 0.5 s). |
| `Depth.KaijuTypes.ShroudRadius` | [5, 6, 7] | double[] | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` | Cloud radius per level 1..3 (u), centred on the Kaiju and following it. |
| `Depth.KaijuTypes.ShroudTicks` | [120, 150, 180] | int[] | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` | Cloud duration per level 1..3 in ticks (4 / 5 / 6 s). |
| `Depth.KaijuTypes.ShroudCooldownTicks` | 600 | int | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` | Cooldown from the cloud's end, in ticks (20 s). |
| `Depth.KaijuTypes.SightInCloud` | 2.5 | double | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` | An affected fighter inside the cloud sees (and bots target) only this far. |
| `Depth.KaijuTypes.BotsAvoidCloud` | true | bool | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` | b13 r3: bots the SHROUD would blind leave the cloud and skirt its rim unless contesting the hill (BotKaijuFeed.AvoidCloud). |
| `Depth.KaijuTypes.FeedPlanGatherScale` | [1, 0.6, 0.8, 0.8] | double[] | `Assets/_Game/Sim/Config/KaijuTypesConfig.cs` | Per plan (0 plant, 1 meat, 2 wood, 3 water): multiplier on the bots' plant-gather utility (plan 0 = today). |
| `Depth.Corruption.On` | false | bool | `Assets/_Game/Sim/Config/CorruptionConfig.cs` | The rule's own switch (Full profile only: systems read it through DepthRules.On). |
| `Depth.TerrainHeight.Enabled` | true | bool | `Assets/_Game/Sim/Config/TerrainHeightConfig.cs` | The ONE switch of the rule (default on in Full rules). |
| `Depth.TerrainHeight.MaxStack` | 3 | int | `Assets/_Game/Sim/Config/TerrainHeightConfig.cs` | Highest stack (levels above the island) and deepest pit (levels below). |
| `Depth.TerrainHeight.MaxDepth` | 2 | int | `Assets/_Game/Sim/Config/TerrainHeightConfig.cs` |  |
| `Depth.TerrainHeight.StepU` | 0.45 | double | `Assets/_Game/Sim/Config/TerrainHeightConfig.cs` | One level in view units (the view only; the sim works in whole levels). |
| `Depth.TerrainHeight.WalkUp` | 1 | int | `Assets/_Game/Sim/Config/TerrainHeightConfig.cs` | Levels a grounded walker steps up without help; an airborne (jumping) actor rises this many. |
| `Depth.TerrainHeight.JumpUp` | 2 | int | `Assets/_Game/Sim/Config/TerrainHeightConfig.cs` |  |
| `Depth.TerrainHeight.ClimbTicks` | 15 | int | `Assets/_Game/Sim/Config/TerrainHeightConfig.cs` | CLIMB: walking into a ledge exactly JumpUp levels above for this many ticks climbs it. |
| `Depth.TerrainHeight.StepSlowTicks` | 6 | int | `Assets/_Game/Sim/Config/TerrainHeightConfig.cs` | Slows after a level change: a 1-level step, a drop of 2 or more, a climb of 2. |
| `Depth.TerrainHeight.StepSlowScale` | 0.7 | double | `Assets/_Game/Sim/Config/TerrainHeightConfig.cs` |  |
| `Depth.TerrainHeight.DropSlowTicks` | 12 | int | `Assets/_Game/Sim/Config/TerrainHeightConfig.cs` |  |
| `Depth.TerrainHeight.DropSlowScale` | 0.5 | double | `Assets/_Game/Sim/Config/TerrainHeightConfig.cs` |  |
| `Depth.TerrainHeight.ClimbSlowTicks` | 10 | int | `Assets/_Game/Sim/Config/TerrainHeightConfig.cs` |  |
| `Depth.TerrainHeight.ClimbSlowScale` | 0.6 | double | `Assets/_Game/Sim/Config/TerrainHeightConfig.cs` |  |
| `Depth.TerrainHeight.PathCostStep1` | 0.5 | double | `Assets/_Game/Sim/Config/TerrainHeightConfig.cs` | Bot fields: extra cost of an edge with a 1-level and a 2-level difference (3 or more: closed). |
| `Depth.TerrainHeight.PathCostStep2` | 3 | double | `Assets/_Game/Sim/Config/TerrainHeightConfig.cs` |  |
| `Depth.TerrainHeight.PathCostLadder` | 1 | double | `Assets/_Game/Sim/Config/TerrainHeightConfig.cs` | Extra path cost of climbing a height ladder (a Bridge cell 1+ levels above its neighbour): about 1 cell. |
| `Depth.TerrainHeight.TntLevels` | 2 | int | `Assets/_Game/Sim/Config/TerrainHeightConfig.cs` | TNT: levels a raised cell in CarveRadius loses (people on it drop). |
| `Depth.TerrainHeight.KaijuSmashFrom` | 2 | int | `Assets/_Game/Sim/Config/TerrainHeightConfig.cs` | Kaiju: a cell its body overlaps at this lift or more is smashed down to SmashTo at once. |
| `Depth.TerrainHeight.SmashTo` | 1 | int | `Assets/_Game/Sim/Config/TerrainHeightConfig.cs` |  |
| `Depth.TerrainHeight.KaijuSmashMargin` | 0.25 | double | `Assets/_Game/Sim/Config/TerrainHeightConfig.cs` | Kaiju body overlap test: its wall collider radius (PhysicsConfig.KaijuBodyRadius) plus this margin, u. |
| `Depth.CombatFeel.Enabled` | true | bool | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | The one switch (default ON in Full). False = the game before b15 combat feel, bit for bit. |
| `Depth.CombatFeel.Classes[0].MaxHp` | 115 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Depth.CombatFeel.Classes[0].MoveSpeed` | 3.61 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Units per second. |
| `Depth.CombatFeel.Classes[0].Radius` | 0.45 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Collision circle. |
| `Depth.CombatFeel.Classes[0].AttackDamage` | 24 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Depth.CombatFeel.Classes[0].AttackRange` | 1.8 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Melee reach from the actor centre. |
| `Depth.CombatFeel.Classes[0].AttackArcDeg` | 110 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Cleave arc, centred on facing. |
| `Depth.CombatFeel.Classes[0].AttackCooldown` | 0.9 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Depth.CombatFeel.Classes[0].AbilityCooldown` | 10 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Depth.CombatFeel.Classes[0].GatherSeconds` | 2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Time to pull one unit from a node. |
| `Depth.CombatFeel.Classes[0].CarryCapacity` | 1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Max units carried. |
| `Depth.CombatFeel.Classes[0].AttackWindupSeconds` | 0.4 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-69 / OD-2: real seconds from the attack press to the hit (0 = the browser's press-tick hit). |
| `Depth.CombatFeel.Classes[0].RecoverySeconds` | 0.3 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-69: real seconds of slowed follow-through after the hit (the view's recovery; movement stays slowed). |
| `Depth.CombatFeel.Classes[0].Mass` | 1.6 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-70 / OD-3: knock distances are divided by this (Warrior heaviest, Farmer lightest). |
| `Depth.CombatFeel.Classes[0].Poise` | 30 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-70: a single hit of at least this much damage staggers this class (HeavyStunSeconds). |
| `Depth.CombatFeel.Classes[1].MaxHp` | 100 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Depth.CombatFeel.Classes[1].MoveSpeed` | 4.2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Units per second. |
| `Depth.CombatFeel.Classes[1].Radius` | 0.4 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Collision circle. |
| `Depth.CombatFeel.Classes[1].AttackDamage` | 22 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Depth.CombatFeel.Classes[1].AttackRange` | 2.3 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Melee reach from the actor centre. |
| `Depth.CombatFeel.Classes[1].AttackArcDeg` | 60 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Cleave arc, centred on facing. |
| `Depth.CombatFeel.Classes[1].AttackCooldown` | 0.7 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Depth.CombatFeel.Classes[1].AbilityCooldown` | 9 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Depth.CombatFeel.Classes[1].GatherSeconds` | 1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Time to pull one unit from a node. |
| `Depth.CombatFeel.Classes[1].CarryCapacity` | 3 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Max units carried. |
| `Depth.CombatFeel.Classes[1].AttackWindupSeconds` | 0.31 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-69 / OD-2: real seconds from the attack press to the hit (0 = the browser's press-tick hit). |
| `Depth.CombatFeel.Classes[1].RecoverySeconds` | 0.22 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-69: real seconds of slowed follow-through after the hit (the view's recovery; movement stays slowed). |
| `Depth.CombatFeel.Classes[1].Mass` | 0.8 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-70 / OD-3: knock distances are divided by this (Warrior heaviest, Farmer lightest). |
| `Depth.CombatFeel.Classes[1].Poise` | 20 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-70: a single hit of at least this much damage staggers this class (HeavyStunSeconds). |
| `Depth.CombatFeel.Classes[2].MaxHp` | 115 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Depth.CombatFeel.Classes[2].MoveSpeed` | 4 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Units per second. |
| `Depth.CombatFeel.Classes[2].Radius` | 0.45 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Collision circle. |
| `Depth.CombatFeel.Classes[2].AttackDamage` | 19 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Depth.CombatFeel.Classes[2].AttackRange` | 1.5 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Melee reach from the actor centre. |
| `Depth.CombatFeel.Classes[2].AttackArcDeg` | 90 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Cleave arc, centred on facing. |
| `Depth.CombatFeel.Classes[2].AttackCooldown` | 0.65 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Depth.CombatFeel.Classes[2].AbilityCooldown` | 12 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Depth.CombatFeel.Classes[2].GatherSeconds` | 2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Time to pull one unit from a node. |
| `Depth.CombatFeel.Classes[2].CarryCapacity` | 1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Max units carried. |
| `Depth.CombatFeel.Classes[2].AttackWindupSeconds` | 0.35 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-69 / OD-2: real seconds from the attack press to the hit (0 = the browser's press-tick hit). |
| `Depth.CombatFeel.Classes[2].RecoverySeconds` | 0.18 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-69: real seconds of slowed follow-through after the hit (the view's recovery; movement stays slowed). |
| `Depth.CombatFeel.Classes[2].Mass` | 1.1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-70 / OD-3: knock distances are divided by this (Warrior heaviest, Farmer lightest). |
| `Depth.CombatFeel.Classes[2].Poise` | 24 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-70: a single hit of at least this much damage staggers this class (HeavyStunSeconds). |
| `Depth.CombatFeel.Classes[3].MaxHp` | 120 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Depth.CombatFeel.Classes[3].MoveSpeed` | 4 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Units per second. |
| `Depth.CombatFeel.Classes[3].Radius` | 0.45 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Collision circle. |
| `Depth.CombatFeel.Classes[3].AttackDamage` | 18 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Depth.CombatFeel.Classes[3].AttackRange` | 1.4 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Melee reach from the actor centre. |
| `Depth.CombatFeel.Classes[3].AttackArcDeg` | 90 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Cleave arc, centred on facing. |
| `Depth.CombatFeel.Classes[3].AttackCooldown` | 0.65 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Depth.CombatFeel.Classes[3].AbilityCooldown` | 12 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Depth.CombatFeel.Classes[3].GatherSeconds` | 2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Time to pull one unit from a node. |
| `Depth.CombatFeel.Classes[3].CarryCapacity` | 1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Max units carried. |
| `Depth.CombatFeel.Classes[3].AttackWindupSeconds` | 0.23 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-69 / OD-2: real seconds from the attack press to the hit (0 = the browser's press-tick hit). |
| `Depth.CombatFeel.Classes[3].RecoverySeconds` | 0.25 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-69: real seconds of slowed follow-through after the hit (the view's recovery; movement stays slowed). |
| `Depth.CombatFeel.Classes[3].Mass` | 1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-70 / OD-3: knock distances are divided by this (Warrior heaviest, Farmer lightest). |
| `Depth.CombatFeel.Classes[3].Poise` | 22 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-70: a single hit of at least this much damage staggers this class (HeavyStunSeconds). |
| `Depth.CombatFeel.Classes[4].MaxHp` | 120 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Depth.CombatFeel.Classes[4].MoveSpeed` | 4 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Units per second. |
| `Depth.CombatFeel.Classes[4].Radius` | 0.45 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Collision circle. |
| `Depth.CombatFeel.Classes[4].AttackDamage` | 26 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Depth.CombatFeel.Classes[4].AttackRange` | 1.6 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Melee reach from the actor centre. |
| `Depth.CombatFeel.Classes[4].AttackArcDeg` | 100 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Cleave arc, centred on facing. |
| `Depth.CombatFeel.Classes[4].AttackCooldown` | 0.9 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Depth.CombatFeel.Classes[4].AbilityCooldown` | 12 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Depth.CombatFeel.Classes[4].GatherSeconds` | 2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Time to pull one unit from a node. |
| `Depth.CombatFeel.Classes[4].CarryCapacity` | 1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Max units carried. |
| `Depth.CombatFeel.Classes[4].AttackWindupSeconds` | 0.35 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-69 / OD-2: real seconds from the attack press to the hit (0 = the browser's press-tick hit). |
| `Depth.CombatFeel.Classes[4].RecoverySeconds` | 0.3 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-69: real seconds of slowed follow-through after the hit (the view's recovery; movement stays slowed). |
| `Depth.CombatFeel.Classes[4].Mass` | 1.3 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-70 / OD-3: knock distances are divided by this (Warrior heaviest, Farmer lightest). |
| `Depth.CombatFeel.Classes[4].Poise` | 26 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-70: a single hit of at least this much damage staggers this class (HeavyStunSeconds). |
| `Depth.CombatFeel.Classes[5].MaxHp` | 110 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Depth.CombatFeel.Classes[5].MoveSpeed` | 4.1 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Units per second. |
| `Depth.CombatFeel.Classes[5].Radius` | 0.42 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Collision circle. |
| `Depth.CombatFeel.Classes[5].AttackDamage` | 14 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Depth.CombatFeel.Classes[5].AttackRange` | 1.5 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Melee reach from the actor centre. |
| `Depth.CombatFeel.Classes[5].AttackArcDeg` | 90 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Cleave arc, centred on facing. |
| `Depth.CombatFeel.Classes[5].AttackCooldown` | 0.8 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Depth.CombatFeel.Classes[5].AbilityCooldown` | 9 | double | `Assets/_Game/Sim/Config/GameConfig.cs` |  |
| `Depth.CombatFeel.Classes[5].GatherSeconds` | 1.5 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Time to pull one unit from a node. |
| `Depth.CombatFeel.Classes[5].CarryCapacity` | 2 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | Max units carried. |
| `Depth.CombatFeel.Classes[5].AttackWindupSeconds` | 0.23 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-69 / OD-2: real seconds from the attack press to the hit (0 = the browser's press-tick hit). |
| `Depth.CombatFeel.Classes[5].RecoverySeconds` | 0.22 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-69: real seconds of slowed follow-through after the hit (the view's recovery; movement stays slowed). |
| `Depth.CombatFeel.Classes[5].Mass` | 0.9 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-70 / OD-3: knock distances are divided by this (Warrior heaviest, Farmer lightest). |
| `Depth.CombatFeel.Classes[5].Poise` | 20 | double | `Assets/_Game/Sim/Config/GameConfig.cs` | DG-70: a single hit of at least this much damage staggers this class (HeavyStunSeconds). |
| `Depth.CombatFeel.Strikes[0].Knock` | 0.9 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Knock of a landed hit (u travelled by a mass-1 body; Knock.Effective divides by the victim's Mass). |
| `Depth.CombatFeel.Strikes[0].ArmouredWindup` | true | bool | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Hits under this class's Poise do not stagger it (or cancel its swing) while it winds up. |
| `Depth.CombatFeel.Strikes[1].Knock` | 0.7 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Knock of a landed hit (u travelled by a mass-1 body; Knock.Effective divides by the victim's Mass). |
| `Depth.CombatFeel.Strikes[1].ArmouredWindup` | false | bool | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Hits under this class's Poise do not stagger it (or cancel its swing) while it winds up. |
| `Depth.CombatFeel.Strikes[2].Knock` | 0.3 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Knock of a landed hit (u travelled by a mass-1 body; Knock.Effective divides by the victim's Mass). |
| `Depth.CombatFeel.Strikes[2].ArmouredWindup` | false | bool | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Hits under this class's Poise do not stagger it (or cancel its swing) while it winds up. |
| `Depth.CombatFeel.Strikes[3].Knock` | 0.4 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Knock of a landed hit (u travelled by a mass-1 body; Knock.Effective divides by the victim's Mass). |
| `Depth.CombatFeel.Strikes[3].ArmouredWindup` | false | bool | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Hits under this class's Poise do not stagger it (or cancel its swing) while it winds up. |
| `Depth.CombatFeel.Strikes[4].Knock` | 1.3 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Knock of a landed hit (u travelled by a mass-1 body; Knock.Effective divides by the victim's Mass). |
| `Depth.CombatFeel.Strikes[4].ArmouredWindup` | false | bool | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Hits under this class's Poise do not stagger it (or cancel its swing) while it winds up. |
| `Depth.CombatFeel.Strikes[5].Knock` | 0.6 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Knock of a landed hit (u travelled by a mass-1 body; Knock.Effective divides by the victim's Mass). |
| `Depth.CombatFeel.Strikes[5].ArmouredWindup` | false | bool | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Hits under this class's Poise do not stagger it (or cancel its swing) while it winds up. |
| `Depth.CombatFeel.BufferSeconds` | 0.35 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | An attack press this early (real seconds) before it could be accepted fires on the first tick it can. |
| `Depth.CombatFeel.WindupMoveMultiplier` | 1 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Move speed while winding up and while recovering (no skating swings; the shipped physics value is 1.0). |
| `Depth.CombatFeel.RecoveryMoveMultiplier` | 1 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` |  |
| `Depth.CombatFeel.WhiffRecoverySeconds` | 0.15 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Extra recovery (real seconds) after a swing that hit nothing: the whiff is punishable. |
| `Depth.CombatFeel.StaggerSeconds` | 0.1 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Every melee hit staggers this long (real seconds): input ignored, no attack; a non-armoured wind-up is cancelled. |
| `Depth.CombatFeel.HeavyStaggerSeconds` | 0.25 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | A hit at or over the victim's Poise staggers this long instead. |
| `Depth.CombatFeel.StaggerWindowSeconds` | 1.2 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Diminishing returns: each earlier stagger inside the window multiplies the next by StaggerDecay. |
| `Depth.CombatFeel.StaggerDecay` | 0.5 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` |  |
| `Depth.CombatFeel.StaggerMaxInWindow` | 3 | int | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | After this many staggers inside one window the victim is immune to stagger for StaggerImmuneSeconds. |
| `Depth.CombatFeel.StaggerImmuneSeconds` | 0.8 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` |  |
| `Depth.CombatFeel.StaggerMaxLockSeconds` | 0.4 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | No stun-lock: a run of melee staggers (each new one landing before the last ends) never lasts longer than this (real seconds); a hit that would extend it past the cap is clipped and gives StaggerImmuneSeconds at once. |
| `Depth.CombatFeel.StaggerChainCapSeconds` | 0.5 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Pass 3: no stun from any source (melee, Kaiju, blast) carries one unbroken stagger run past this; a stun that lands inside a run is shortened to fit (Knock.Push). StaggerMaxLockSeconds caps the melee share inside it. |
| `Depth.CombatFeel.BotUnjam` | true | bool | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Bots side-step when jammed (BotSteer.Unjam). False = the FSM's own unstick only. |
| `Depth.CombatFeel.BotUnjamKaijuClear` | 6 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` |  |
| `Depth.CombatFeel.BotUnjamHillClear` | -1 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | No side-step within the hill disc grown by this many u (negative = no such rule). |
| `Depth.CombatFeel.BotUnjamHillZone` | 0 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Pass 4: no side-step within this many u of the hill centre while the Kaiju is hatched (the Kaiju's fight zone, KaijuHillFightRadius 13 plus its leash; 0 = no such rule). |
| `Depth.CombatFeel.BotUnjamBudget` | 3 | int | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Pass 4: the side-step budget: at most BotUnjamBudget side-steps per bot in any BotUnjamBudgetSeconds window (0 = unbounded). Past it the FSM's own slower unstick (StuckSeconds) takes over. |
| `Depth.CombatFeel.BotUnjamBudgetSeconds` | 6 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` |  |
| `Depth.CombatFeel.StaggerSlowSeconds` | 0.3 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | After a stagger the victim moves at StaggerSlowMultiplier for StaggerSlowSeconds. |
| `Depth.CombatFeel.StaggerSlowMultiplier` | 1 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | OWNER FEEL-TEST: 0.6 slows after a stagger (see WindupMoveMultiplier) |
| `Depth.CombatFeel.FarmerCloseRange` | 1.2 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` |  |
| `Depth.CombatFeel.FarmerCloseShare` | 0.6 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` |  |
| `Depth.CombatFeel.SunderSeconds` | 3 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` |  |
| `Depth.CombatFeel.SunderDamageTaken` | 0.15 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` |  |
| `Depth.CombatFeel.MinerHeavyPierce` | 1.25 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | px S1 [3]: 1.4 -> 1.25 with the Miner at 19 (Miner on Builder stays 6 hits, 3+ s) |
| `Depth.CombatFeel.MinerHeavyMass` | 1.3 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` |  |
| `Depth.CombatFeel.MinerStructureMultiplier` | 2 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` |  |
| `Depth.CombatFeel.BuilderHomeRadius` | 3.5 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` |  |
| `Depth.CombatFeel.BuilderHomeMultiplier` | 1.5 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` |  |
| `Depth.CombatFeel.SunderBreaksArmour` | false | bool | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | True (b15): a SUNDERED body (a Miner hit it in the last SunderSeconds) loses its armoured wind-up. False: the Warrior's armour holds against every hit under his Poise, SUNDER or not (SUNDER still adds its damage). |
| `Depth.CombatFeel.MinerPierceWarrior` | true | bool | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | True (b15): the Miner's heavy pierce (MinerHeavyPierce on Mass at or over MinerHeavyMass) applies to the Warrior too. False: it pierces the Builder (and any other heavy non-fighter) but not the Warrior. |
| `Depth.CombatFeel.StaggerCancelRefund` | 0.6 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Share of the attack cooldown given back when a stagger cancels a wind-up (0 = b15: a cancelled swing keeps its full cooldown, so the faster wind-up always wins the exchange). |
| `Depth.CombatFeel.StrikeStaggers` | [true, true, true, true, true, false] | bool[] | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Per class (indexed by ClassId): does a landed melee hit of this class stagger (and so cancel a wind-up)? null = every class staggers (b15). The knock and the damage are unchanged either way. |
| `Depth.CombatFeel.PulseSelfShare` | 1 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Share of her own HEALING WINGS pulse the Healer gets herself (1 = b15; her allies always get all of it). |
| `Depth.CombatFeel.WhiffExtraSeconds` | [0, 0, 0, 0, 0, 0] | double[] | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Per class: extra recovery (real seconds) on top of WhiffRecoverySeconds after a swing that hit nothing (null = none). The trade for a strong 1v1 Warrior: a miss in a crowd is punished. |
| `Depth.CombatFeel.OutnumberedBreaksArmour` | true | bool | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Outnumbered: an armoured class hit by a SECOND enemy within OutnumberedSeconds of another enemy's hit loses its armoured wind-up for OutnumberedSeconds (one on one it never triggers). False = b15. |
| `Depth.CombatFeel.OutnumberedSeconds` | 1 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` |  |
| `Depth.CombatFeel.SoloGuard` | [0.45, 0, 0, 0, 0, 0] | double[] | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Per target class: share of melee damage it shrugs off while ONE enemy fights it (no other enemy struck it within OutnumberedSeconds; null = none). The fighter's one-on-one edge that does not carry into a crowd. |
| `Depth.CombatFeel.CancelEnabled` | true | bool | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | The one switch (default ON in Full so the owner and the advisor can feel it; the settings toggle turns it off for the local player, the rule stays in the config so every machine agrees). |
| `Depth.CombatFeel.FeintRecoverySeconds` | 0.1 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | FEINT: a press during the wind-up drops the swing (no hit). The attacker cannot swing again for FeintRecoverySeconds; FeintRefund of the attack cooldown left is given back (the rest is the price). |
| `Depth.CombatFeel.FeintRefund` | 0.7 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` |  |
| `Depth.CombatFeel.FeintLockoutSeconds` | 0.5 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | No second feint within this many real seconds of a feint (a feint cannot be chained for free). |
| `Depth.CombatFeel.HitCancelShare` | 0.4 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | HIT-CANCEL: a press during the recovery after a swing that LANDED (never before the hit tick, never on a whiff) cuts this share of the recovery left, and the cooldown by the same time. |
| `Depth.CombatFeel.TntCooldownTicks` | 180 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` |  |
| `Depth.CombatFeel.TntSelfShare` | 0.35 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Share of her own TNT's blast damage the thrower takes when she stands inside its radius. |
| `Depth.CombatFeel.TntDamage` | 46 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Thrown TNT blast damage while the rule is on (DemolitionsTntConfig.Damage is 55). |
| `Depth.CombatFeel.MendHeal` | 10 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | The Healer's mend while the rule is on (HealerConfig MendHeal 6 / MendRange 5.5). |
| `Depth.CombatFeel.MendRange` | 6 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` |  |
| `Depth.CombatFeel.HealerBotStandOff` | 4 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Bots: a Healer keeps this far from the enemy she is near (she mends from there, swings only when caught). |
| `Depth.CombatFeel.LadderSpeedMultiplier` | 0.55 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Speed over a built ladder's cells (a ladder is at most LadderMaxCells = 2 long: about 0.9 s to climb at 0.55). |
| `Depth.CombatFeel.LadderAllyPass` | true | bool | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` |  |
| `Depth.CombatFeel.LadderFallKnock` | 1.2 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` |  |
| `Depth.CombatFeel.BotNarrowRawStep` | false | bool | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | In narrow spots bots follow the raw next-cell step, not the blended flow. OFF by default: the shiver gate's match (seed 7) had 4 hard flags with it and 0 without (sim run 44233001957, CombatFeelTests shiver-by-part). |
| `Depth.CombatFeel.BotLeadSeconds` | 0.13 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | Bots lead a moving target by at most this much of their wind-up (real seconds) when they chase and aim. |
| `Depth.CombatFeel.SwingTrackDegPerSecond` | 360 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | [1] Swing tracking: during the wind-up the swing turns toward the current aim at up to this many degrees a second (every actor, bots too). |
| `Depth.CombatFeel.SwingTrackDegPerSecondByClass` | null | double[] | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | [1] Per class override of SwingTrackDegPerSecond (indexed by ClassId; 0 or null = the shared value). |
| `Depth.CombatFeel.SwingTrackLockTicks` | 2 | int | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | [1] The swing stops turning this many ticks before its contact tick (a late side-step or dodge still beats it). |
| `Depth.CombatFeel.LightHitsKeepWindup` | true | bool | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | [6] A hit under the victim's Poise does not stagger (so does not cancel) a wind-up of any class; heavy hits still do. |
| `Depth.CombatFeel.LightHitKeepFromShare` | 0 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | [6] ... from this share of the wind-up on (0 = the whole wind-up). Light hits earlier still cancel. |
| `Depth.CombatFeel.LightHitInterrupts` | [false, true, false, false, false, false] | bool[] | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | [6] Per attacking class (by ClassId): its light hits still interrupt a wind-up (null = none). |
| `Depth.CombatFeel.WoundedSeconds` | 2 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | [4][5] A landed melee hit leaves the victim WOUNDED for this many real seconds (0 = no such rule). |
| `Depth.CombatFeel.WoundedHealShare` | 0.3 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | [4] Share of mend and pulse healing a wounded body receives. Baseline: one Healer bot (15.8 HP/s) out-healed a 50%-landing human in 25 of 36 match-ups (audit); probe healed mode 29/288 kills within 20 s. |
| `Depth.CombatFeel.WoundedFountainShare` | 0.25 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | [4] Share of the fountain's 30 HP/s a wounded body receives in its own fountain. |
| `Depth.CombatFeel.WoundedSlowHpShare` | 0.3 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | [5] A wounded body below this share of its HP moves at WoundedSlowMultiplier (catchable when it flees). Baseline: off the hill a 29%-HP bot fled from a lag-6 human Warrior and was caught within 4 s 5 of 48 times. |
| `Depth.CombatFeel.WoundedSlowMultiplier` | 0.75 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` |  |
| `Depth.CombatFeel.CritEnabled` | true | bool | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | [9] Critical strikes, earned by skill and never rolled (co-founder ask, PLAN call 12): a melee hit on a body in its own wind-up (counter), in the recovery of its whiff (punish) or from its rear arc (back hit). |
| `Depth.CombatFeel.CritDamageMul` | 1.25 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | [9] Damage of a critical hit, applied after every other multiplier (kinds do not stack). Start value of the ask. |
| `Depth.CombatFeel.CritBackArcDeg` | 120 | double | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | [9] The rear arc (degrees, centred on the back) a back hit comes from: 120 = more than 120 deg off his facing. |
| `Depth.CombatFeel.BotHumanLimits` | true | bool | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | [2] Bots fight by human limits (BotAim): aim delay, aim error and a class-arc press cone. False = b16 bots. |
| `Depth.CombatFeel.BotSwingHesitation` | [0.3, 0.85, 0] | double[] | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | px S3: share of 1/3-s windows in which a bot holds a ready swing, by BotDifficulty (Normal, Easy, Hard); the larger of this and the BotSkillConfig.SwingHesitation profile wins (Easy's profile is 0.4). |
| `Depth.CombatFeel.BotSwingHesitationHumansOnly` | true | bool | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | px DM (slow triage R1): BotSwingHesitation holds only a swing at a HUMAN seat. |
| `Depth.CombatFeel.BotAimHumansOnly` | true | bool | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | px DM (lead's call 18): the human-limit aim (BotAim.Perceive: aim delay, lead, aim error) only when the bot's melee target is a human seat; at other bots it aims as on batch 16. |
| `Depth.CombatFeel.BotSwingTrackHumansOnly` | true | bool | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | px DM (call 18): BotSwingTrackScale only while the bot's target is a human seat. |
| `Depth.CombatFeel.BotMeleeDodgeHumansOnly` | true | bool | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | px DM (call 18): BotMeleeDodgeChance only against a human attacker; a bot's swing is dodged at DodgeConfig.DodgeChance. |
| `Depth.CombatFeel.BotMeleeAimDelayTicks` | [5, 12, 2] | int[] | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | [2] Melee aim delay (ticks at 30 Hz) by BotDifficulty (Normal, Easy, Hard): the bot aims at where its target was this long ago (a 0.2 s human = 6). |
| `Depth.CombatFeel.BotMeleeAimErrorDeg` | [20, 45, 5] | double[] | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | [2] Melee aim error (degrees, uniform +-) by BotDifficulty, redrawn every 1/3 s. |
| `Depth.CombatFeel.BotSwingTrackScale` | [0.1, 0, 0.5] | double[] | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | [2] A bot's swing tracks at this share of SwingTrackDegPerSecond, by BotDifficulty (Normal, Easy, Hard). Measured: with full tracking a Normal bot landed 95% on an evasive circle-strafing human (target 40-75%). |
| `Depth.CombatFeel.BotMeleeDodgeChance` | [0.05, 0.1, 0.6] | double[] | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | [3] Melee dodge chance of a bot (Easy, Normal, Hard: DodgeConfig order) while BotHumanLimits is on; null = DodgeConfig.DodgeChance (0.15 / 0.35 / 0.60). |
| `Depth.CombatFeel.BotPressConeIsClassArc` | true | bool | `Assets/_Game/Sim/Config/CombatFeelConfig.cs` | [2] The bot presses only with the target inside its own class arc (b16: a flat 60 degrees each side for all). |
| `Depth.BotBrain.Enabled` | true | bool | `Assets/_Game/Sim/Config/DepthConfig.cs` | b15 integrator: ON by default in Full (TeamBrain.On keeps Classic and PhysicsOnly off) |
| `Depth.BotBrain.KiteSquad` | 2 | int | `Assets/_Game/Sim/Config/DepthConfig.cs` | Kite squad size at 10 living bots or fewer, and above that. |
| `Depth.BotBrain.KiteSquadLarge` | 3 | int | `Assets/_Game/Sim/Config/DepthConfig.cs` | Kite squad size at 10 living bots or fewer, and above that. |
| `Depth.BotBrain.KiteMinHpShare` | 0.5 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | A kiter needs this share of its HP when it is picked. |
| `Depth.BotBrain.KiteEngageRange` | 40 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | A kiter goes for the hostile Kaiju from this far (the plain FSM engages within 12 u). |
| `Depth.BotBrain.GuardCount` | 2 | int | `Assets/_Game/Sim/Config/DepthConfig.cs` | Hill-squad bots that never chase off the hill (the cocky rule skips them). |
| `Depth.BotBrain.StageRadius` | 15 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` | The staging ring: this far from the hill centre (outside the Kaiju's 13 u fight zone). |
| `Depth.BotBrain.GroupMin` | 3 | int | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.BotBrain.GroupShare` | 0.5 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.BotBrain.RallySeconds` | 6 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.BotBrain.RallyOutnumberedBy` | 2 | int | `Assets/_Game/Sim/Config/DepthConfig.cs` | A respawned bot stages only while the enemy has at least this many more bodies on the hill disc. |
| `Depth.BotBrain.TargetHealersFirst` | true | bool | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.BotBrain.TargetStickScore` | 1.5 | double | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.BotBrain.CallToHillDeficit` | 3 | int | `Assets/_Game/Sim/Config/DepthConfig.cs` |  |
| `Depth.BotBrain.OwnKaijuEscort` | true | bool | `Assets/_Game/Sim/Config/DepthConfig.cs` | KAIJU HOLDS NOTHING job (PR #219's rule: a team scores nothing while its own sided Kaiju stands in the hill ring). |
| `Depth.BotBrain.OwnKaijuRuleAssumed` | false | bool | `Assets/_Game/Sim/Config/DepthConfig.cs` | Test lever for a base without PR #219: behave as if the rule were on (it does not change the score). |
| `Depth.Comeback.Enabled` | true | bool | `Assets/_Game/Sim/Config/ComebackConfig.cs` | The rule's own switch (default on; Full profile only). |
| `Depth.Comeback.RallyOn` | true | bool | `Assets/_Game/Sim/Config/ComebackConfig.cs` | RALLY on / off (each lever has its own switch; the rule's Enabled turns them all off). |
| `Depth.Comeback.TrailThresholdSeconds` | 5 | double | `Assets/_Game/Sim/Config/ComebackConfig.cs` | Behind on hill seconds by more than this (s) = trailing (RALLY and FORWARD RETURN). |
| `Depth.Comeback.RallyPerMille` | 250 | int | `Assets/_Game/Sim/Config/ComebackConfig.cs` | Extra credit per owned tick while trailing, per mille of a tick (250 = the hill counts x1.25). |
| `Depth.Comeback.BonusCapSeconds` | 45 | double | `Assets/_Game/Sim/Config/ComebackConfig.cs` | Extra hill seconds a team can bank from RALLY in one match. |
| `Depth.Comeback.RespawnCurveOn` | true | bool | `Assets/_Game/Sim/Config/ComebackConfig.cs` |  |
| `Depth.Comeback.RespawnStartSeconds` | 3 | double | `Assets/_Game/Sim/Config/ComebackConfig.cs` |  |
| `Depth.Comeback.RespawnEndSeconds` | 8 | double | `Assets/_Game/Sim/Config/ComebackConfig.cs` |  |
| `Depth.Comeback.SmallTeamMaxSize` | 5 | int | `Assets/_Game/Sim/Config/ComebackConfig.cs` |  |
| `Depth.Comeback.SmallRallyPerMille` | 500 | int | `Assets/_Game/Sim/Config/ComebackConfig.cs` |  |
| `Depth.Comeback.SmallBonusCapSeconds` | 60 | double | `Assets/_Game/Sim/Config/ComebackConfig.cs` |  |
| `Depth.Comeback.SmallRespawnStartSeconds` | 2 | double | `Assets/_Game/Sim/Config/ComebackConfig.cs` |  |
| `Depth.Comeback.SmallRespawnEndSeconds` | 5 | double | `Assets/_Game/Sim/Config/ComebackConfig.cs` |  |
| `Depth.Comeback.SmallForwardWhenHillLost` | true | bool | `Assets/_Game/Sim/Config/ComebackConfig.cs` |  |
| `Depth.Comeback.CurvePower` | 1 | int | `Assets/_Game/Sim/Config/ComebackConfig.cs` | 1 = linear, 2 = quadratic (slow start). Integers only. |
| `Depth.Comeback.WaveSeconds` | 0 | double | `Assets/_Game/Sim/Config/ComebackConfig.cs` | WAVES: a knocked-out fighter comes back at his team's next wave (every WaveSeconds of match time, both teams on the same beat), never sooner than his own wait: the dead regroup and walk back together. 0 = off. |
| `Depth.Comeback.KaijuTurncoat` | false | bool | `Assets/_Game/Sim/Config/ComebackConfig.cs` | TURNCOAT KAIJU: a sided Kaiju knocked out by the other team gets up on the side of the team that knocked it down ("it becomes what beat it"); a neutral or berserk Kaiju never turns. |
| `Depth.Comeback.FeedTrailingPerMille` | 0 | int | `Assets/_Game/Sim/Config/ComebackConfig.cs` | TRAILING FEED (arm C): while a team trails on hill seconds by more than TrailThresholdSeconds, its deliveries to the egg count this many per mille EXTRA toward allegiance (500 = x1.5). |
| `Depth.Comeback.KaijuHillPerMille` | 0 | int | `Assets/_Game/Sim/Config/ComebackConfig.cs` | KAIJU HOLDS NOTHING (arm D): while a sided Kaiju is up and standing in the hill ring (hill radius plus its own radius), its team's hill seconds count this many per mille (500 = half). |
| `Depth.Comeback.KaijuHillAnywhere` | false | bool | `Assets/_Game/Sim/Config/ComebackConfig.cs` | KAIJU HOLDS NOTHING applies wherever the sided Kaiju is while it is up (not only while it stands on the hill). |
| `Depth.Comeback.HoldFatigueOn` | true | bool | `Assets/_Game/Sim/Config/ComebackConfig.cs` | HOLD FATIGUE: after HoldGraceSeconds of unbroken ownership the owner's hill seconds count less and less, down to HoldMinPerMille / 1000 after HoldSpanSeconds more; a lost, contested or empty hill resets the streak. |
| `Depth.Comeback.HoldGraceSeconds` | 20 | double | `Assets/_Game/Sim/Config/ComebackConfig.cs` |  |
| `Depth.Comeback.HoldSpanSeconds` | 40 | double | `Assets/_Game/Sim/Config/ComebackConfig.cs` |  |
| `Depth.Comeback.HoldMinPerMille` | 250 | int | `Assets/_Game/Sim/Config/ComebackConfig.cs` |  |
| `Depth.Comeback.MajorityMargin` | 1 | int | `Assets/_Game/Sim/Config/ComebackConfig.cs` | MAJORITY: the hill is owned only with at least this many more bodies than the other team (1 = today's rule); fewer is contested and nobody scores. |
| `Depth.Comeback.ForwardReturnOn` | true | bool | `Assets/_Game/Sim/Config/ComebackConfig.cs` | FORWARD RETURN: a team trailing by more than TrailThresholdSeconds respawns at a rally point ForwardShare of the way from its pad to the hill (on open floor; the pad when the point is blocked). |
| `Depth.Comeback.ForwardShare` | 0.4 | double | `Assets/_Game/Sim/Config/ComebackConfig.cs` |  |
| `Depth.Comeback.ForwardWhenHillLost` | false | bool | `Assets/_Game/Sim/Config/ComebackConfig.cs` | FORWARD RETURN also for a team whose hill the other team holds (not only a trailing team). |
| `Depth.HutChoices.Enabled` | true | bool | `Assets/_Game/Sim/Config/HutChoicesConfig.cs` | The rule's own switch (default on; Full profile only, and only while the hut rule is on). |
| `Depth.HutChoices.VoteSeconds` | 10 | double | `Assets/_Game/Sim/Config/HutChoicesConfig.cs` | b16: 10 s (was 8). Two cards are a name and one line each: about 2 s of reading each plus the choice. |
| `Depth.HutChoices.BotThinkSeconds` | 1 | double | `Assets/_Game/Sim/Config/HutChoicesConfig.cs` | A bot votes this many seconds after the vote opens, plus a seeded 0..BotThinkSpreadSeconds. |
| `Depth.HutChoices.BotThinkSpreadSeconds` | 3 | double | `Assets/_Game/Sim/Config/HutChoicesConfig.cs` |  |
| `Depth.HutChoices.BotContrarianShare` | 0.2 | double | `Assets/_Game/Sim/Config/HutChoicesConfig.cs` | Share of bot votes that go against the team-need choice (seeded per bot and level): the picks vary and a human's vote can swing a split team. |
| `Depth.HutChoices.QuickReturnSeconds` | 1.5 | double | `Assets/_Game/Sim/Config/HutChoicesConfig.cs` | QUICK RETURN: the team's knock-out wait is this much shorter (s), never under RespawnFloorSeconds. |
| `Depth.HutChoices.RespawnFloorSeconds` | 2 | double | `Assets/_Game/Sim/Config/HutChoicesConfig.cs` |  |
| `Depth.HutChoices.ToughWallScale` | 1.5 | double | `Assets/_Game/Sim/Config/HutChoicesConfig.cs` | TOUGH WALLS: the team's Builder walls and blocks get this HP and life multiplier. |
| `Depth.HutChoices.RichVeinsMineScale` | 0.6 | double | `Assets/_Game/Sim/Config/HutChoicesConfig.cs` | RICH VEINS: one ore takes this share of the mining channel (0.6 = 40% faster). |
| `Depth.HutChoices.ShieldWallScale` | 0.8 | double | `Assets/_Game/Sim/Config/HutChoicesConfig.cs` | SHIELD WALL: a Warrior of the team with his shield up takes this share of every hit, from any side, before the shield's own frontal cut. |
| `Depth.HutChoices.ShortFuseScale` | 0.7 | double | `Assets/_Game/Sim/Config/HutChoicesConfig.cs` | SHORT FUSE: the team's TNT blows after this share of the fuse (0.7 = 45 ticks to 32). |
| `Depth.HutChoices.BlastGuardScale` | 0.75 | double | `Assets/_Game/Sim/Config/HutChoicesConfig.cs` | BLAST GUARD: the team takes this share of explosion damage (TNT and mines). |
| `Depth.HutChoices.WideMendScale` | 1.4 | double | `Assets/_Game/Sim/Config/HutChoicesConfig.cs` | WIDE MEND: the team's Healers reach this much further with MEND (x MendRange: 5.5 u to 7.7 u). |
| `Depth.HutChoices.KaijuHunterScale` | 1.25 | double | `Assets/_Game/Sim/Config/HutChoicesConfig.cs` | KAIJU HUNTERS: the team deals this much damage to the Kaiju. |
| `Depth.HutChoices.SwiftFeetScale` | 1.1 | double | `Assets/_Game/Sim/Config/HutChoicesConfig.cs` | SWIFT FEET: the team moves this much faster while off the hill (beyond the hill radius + SwiftHillMargin). |
| `Depth.HutChoices.SwiftHillMargin` | 2 | double | `Assets/_Game/Sim/Config/HutChoicesConfig.cs` |  |
| `Depth.PhysicsFeel.Enabled` | true | bool | `Assets/_Game/Sim/Config/PhysicsFeelConfig.cs` |  |
| `Depth.PhysicsFeel.KaijuWalkSlide` | false | bool | `Assets/_Game/Sim/Config/PhysicsFeelConfig.cs` | px DM (two-minute walking shiver): a grounded walker touching the hatched solid Kaiju walks ALONG its body (the into-body share of its step is removed before the step), instead of stepping in and being pushed back out... |
| `Depth.PhysicsFeel.KaijuWalkSlideSlack` | 0.05 | double | `Assets/_Game/Sim/Config/PhysicsFeelConfig.cs` | Contact slack (u) beyond body + actor radius inside which the walk slides round the Kaiju. |
| `Depth.PhysicsFeel.CornerNudgeMax` | 0.35 | double | `Assets/_Game/Sim/Config/PhysicsFeelConfig.cs` | Largest overlap with a corner cell that is slid round (u; PhysicsConfig.CornerNudgeMax 0.1 otherwise). |
| `Depth.PhysicsFeel.WallSlideKeep` | 0.92 | double | `Assets/_Game/Sim/Config/PhysicsFeelConfig.cs` | Share of the step kept along a wall when one axis is blocked and the input is within WallSlideFullDeg of the wall (pure projection keeps cos(angle): 71 percent at 45 degrees). |
| `Depth.PhysicsFeel.WallSlideFullDeg` | 45 | double | `Assets/_Game/Sim/Config/PhysicsFeelConfig.cs` |  |
| `Depth.PhysicsFeel.WallSlideFadeDeg` | 75 | double | `Assets/_Game/Sim/Config/PhysicsFeelConfig.cs` |  |
| `Depth.PhysicsFeel.KaijuPinStepMax` | 0.2 | double | `Assets/_Game/Sim/Config/PhysicsFeelConfig.cs` | Most a fighter is moved in one tick by the Kaiju body's push-out and its end-of-tick depenetration together (u; with a top-speed step, 0.13 u, the whole tick stays under 0.35 u). |
| `Depth.PhysicsFeel.KaijuNetSpeedMax` | 3 | double | `Assets/_Game/Sim/Config/PhysicsFeelConfig.cs` | A pinned fighter (no free spot on its own side within KaijuPinStepMax) holds the Kaiju: the body gives way instead of the fighter being placed through it, by what is missing (at most KaijuPinStepMax), with the Kaiju's... |
| `Depth.PhysicsFeel.KaijuCrowdShoveMax` | 0.02 | double | `Assets/_Game/Sim/Config/PhysicsFeelConfig.cs` | Most the whole crowd of fighters wedged against it can shove the Kaiju in one tick (u, about 0.6 u/s of drift). The rest is dropped: fighters do not move the Kaiju beyond a slow drift. |
| `Depth.PhysicsFeel.KaijuTurnDegPerSec` | 300 | double | `Assets/_Game/Sim/Config/PhysicsFeelConfig.cs` | The Kaiju's sim facing turns at most this fast (degrees per real second). It starts a claw only once it faces the target, so the claw cone always matches the drawn facing. |
| `Depth.PhysicsFeel.BlastShove` | true | bool | `Assets/_Game/Sim/Config/PhysicsFeelConfig.cs` | TNT and mine blasts shove under their own switch (PhysicsConfig.Knockback, which gates every fighter knock and is off, no longer decides it). |
| `Depth.PhysicsFeel.BlastShoveCentre` | 2.8 | double | `Assets/_Game/Sim/Config/PhysicsFeelConfig.cs` | Shove at the blast centre (u travelled for mass 1), falling linearly to 0 at the blast radius. |
| `Depth.PhysicsFeel.BlastStunSeconds` | 0.25 | double | `Assets/_Game/Sim/Config/PhysicsFeelConfig.cs` | Stagger at the centre (real seconds), falling linearly to 0 at the radius. |
| `Depth.PhysicsFeel.BlastKaijuShove` | 0.35 | double | `Assets/_Game/Sim/Config/PhysicsFeelConfig.cs` | The hatched Kaiju inside a TNT blast slides this far at the centre (u), falling to 0 at the edge. |
| `Depth.PhysicsFeel.KaijuPushDecay` | 0.7 | double | `Assets/_Game/Sim/Config/PhysicsFeelConfig.cs` | The Kaiju's blast slide keeps this share of its speed per 1/30 s. |
| `Depth.PhysicsFeel.BotPullDeadband` | 0.2 | double | `Assets/_Game/Sim/Config/PhysicsFeelConfig.cs` | The circle-strafe keep-distance pull is zero within this band (u) of the wanted distance (no in-out flip at it). |
| `Depth.PhysicsFeel.SeparationNoReversal` | true | bool | `Assets/_Game/Sim/Config/PhysicsFeelConfig.cs` | Separation never pushes a walking body backwards past a standstill in one tick: the part of the push against its own step this tick is capped at that step's length (lateral and forward parts are kept). |
| `Depth.PhysicsFeel.BotNoSnapReversal` | true | bool | `Assets/_Game/Sim/Config/PhysicsFeelConfig.cs` | [3] A bot whose wish flips over 120 degrees off its motion turns through the side at the bot turn rate instead of stepping straight back (fighters and straight walkers; the field-following turn limit already covers th... |
| `Depth.PhysicsFeel.AllyPushRampFrom` | 0.1 | double | `Assets/_Game/Sim/Config/PhysicsFeelConfig.cs` | Teammates push at PhysicsConfig.AllyPushShare up to AllyPushRampFrom of overlap, rising to the full push at AllyPushFullAt. |
| `Depth.PhysicsFeel.AllyPushFullAt` | 0.25 | double | `Assets/_Game/Sim/Config/PhysicsFeelConfig.cs` |  |
| `Depth.PhysicsFeel.AllyPassInGapsOnly` | true | bool | `Assets/_Game/Sim/Config/PhysicsFeelConfig.cs` | The U-071 opposing-ally pass (no push between a retreating bot and an ally walking into it) only inside or at the mouth of a one-cell passage, where they cannot step round each other. |
| `Depth.PhysicsFeel.GapFlow` | true | bool | `Assets/_Game/Sim/Config/PhysicsFeelConfig.cs` | Bodies queue through one-cell gaps: inside a gap (or one cell from its mouth along its walk) a body's push across the passage is dropped, and of a pair where only one is there, that one takes GapLeadShare of the push. |
| `Depth.PhysicsFeel.GapLeadShare` | 0.2 | double | `Assets/_Game/Sim/Config/PhysicsFeelConfig.cs` |  |
| `Depth.PhysicsFeel.JumpRefusedEvent` | true | bool | `Assets/_Game/Sim/Config/PhysicsFeelConfig.cs` | A jump press the sim refuses (no clear landing, past the coyote window) raises SimEventType.JumpRefused once the buffer runs out, for the view's cue. |
| `Depth.Mech.KaijuIdleOffHill` | true | bool | `Assets/_Game/Sim/Config/MechRulesConfig.cs` | With no target, a sided Kaiju waits on the hill's edge OUTSIDE the scoring ring (hill radius + its own radius + KaijuIdleMargin), on the side facing the other team's pad, facing in, instead of 1.5 u from the centre wh... |
| `Depth.Mech.KaijuIdleMargin` | 1 | double | `Assets/_Game/Sim/Config/MechRulesConfig.cs` | Extra distance outside the scoring ring (u). |
| `Depth.Mech.KaijuIdleStop` | 0.75 | double | `Assets/_Game/Sim/Config/MechRulesConfig.cs` | The idle point is reached when the body is this close to it (u); it then stands and faces the hill. |
| `Depth.Mech.AfkAutopilot` | true | bool | `Assets/_Game/Sim/Config/MechRulesConfig.cs` | A human whose frames carry no input for AfkSeconds is played by the autopilot (the same bot input a dropped player gets) until his next input, which hands the fighter back on that tick. |
| `Depth.Mech.AfkSeconds` | 30 | double | `Assets/_Game/Sim/Config/MechRulesConfig.cs` | lane S2 (2026-11-22): 15 -> 30, a player holding a spot or reading the vote card is not idle |
| `Depth.Mech.FeedExtrasShare` | false | bool | `Assets/_Game/Sim/Config/MechRulesConfig.cs` |  |
| `Depth.Mech.FeedExtraShare` | 0.12 | double | `Assets/_Game/Sim/Config/MechRulesConfig.cs` |  |
| `Depth.Mech.HutBotsWaitForHumans` | true | bool | `Assets/_Game/Sim/Config/MechRulesConfig.cs` | On a team with at least one human at the controls, bots hold their votes until HutBotLastSeconds are left in the window or every such human has voted, whichever is first, and then follow the humans' majority; when the... |
| `Depth.Mech.HutBotLastSeconds` | 3 | double | `Assets/_Game/Sim/Config/MechRulesConfig.cs` |  |
| `Depth.Mech.WarriorHoldWeight` | 2 | int | `Assets/_Game/Sim/Config/MechRulesConfig.cs` | A Warrior standing on the hill counts this many bodies for holding and contesting it (1 = off). |
| `Depth.Mech.HillContributorCap` | 10 | int | `Assets/_Game/Sim/Config/MechRulesConfig.cs` | At most this many WEIGHTED bodies per team count toward holding or contesting the hill at a team size of HillCapReferenceTeam; other sizes scale it: round(cap x size / reference), at least 1 (16: 10, 8: 5, 5: 3). |
| `Depth.Mech.HillCapReferenceTeam` | 16 | int | `Assets/_Game/Sim/Config/MechRulesConfig.cs` |  |
| `Depth.Mech.HillCapScalesWithSize` | false | bool | `Assets/_Game/Sim/Config/MechRulesConfig.cs` | b16 combine (D, blowouts): false = the cap is HillContributorCap at every team size (the design ruling's "at most 10 units per team"), so it bites at 16 a side only; true = scaled by team size as above. |
| `Depth.Mech.HillCapBotsOffHill` | true | bool | `Assets/_Game/Sim/Config/MechRulesConfig.cs` | Bots on a team already at the cap do something else: hill-job bots past it take the INTERCEPT job (stand on the enemy's approach, InterceptAlong u of path from the hill toward the enemy pad, and fight whoever comes). |
| `Depth.Mech.InterceptAlong` | 12 | double | `Assets/_Game/Sim/Config/MechRulesConfig.cs` |  |
| `Depth.Mech.HillCapLockSeconds` | 3 | double | `Assets/_Game/Sim/Config/MechRulesConfig.cs` | A bot's intercept / hill switch holds at least this long (no flip-flop at the disc edge). |
| `Depth.Mech.HillCapWalkInSlack` | 1 | int | `Assets/_Game/Sim/Config/MechRulesConfig.cs` | Off-disc hill bots still walk in while the team's counted bodies plus this are under the cap. |
| `Depth.Mech.HealerTieBreak` | false | bool | `Assets/_Game/Sim/Config/MechRulesConfig.cs` | true: bots score a Healer like any other target minus HealerTieBonus (a tie-breaker) instead of as if she stood at 1 % of her distance (an override that made her die 18 times a match). |
| `Depth.Mech.HealerTieBonus` | 2 | double | `Assets/_Game/Sim/Config/MechRulesConfig.cs` |  |
| `Depth.Seat.On` | true | bool | `Assets/_Game/Sim/Config/PlayerSeatConfig.cs` | The whole lane: reporting events (HitBlocked, StructureHit, ActionRefused, WorldAction, AutopilotChanged) and the class repairs below. Runs only with the Full rules (CombatFeel.On and not Depth.Classic). |
| `Depth.Seat.RefuseRepeatSeconds` | 1 | double | `Assets/_Game/Sim/Config/PlayerSeatConfig.cs` | A held or mashed button raises at most one ActionRefused per this many seconds, per actor and button. |
| `Depth.Seat.InteractSlack` | 0 | double | `Assets/_Game/Sim/Config/PlayerSeatConfig.cs` | Interact: slack (u) added to the interact reaches when deciding "nothing in reach" (0 = the systems' exact reaches; a positive slack trades a missed refusal for never refusing a press a system might still take). |
| `Depth.Seat.PointBlankRange` | 1.7 | double | `Assets/_Game/Sim/Config/PlayerSeatConfig.cs` | With TNT ready, an Attack press with an enemy within this centre-to-centre distance inside her pry-bar arc swings the pry bar (the TNT stays ready). 0 = off (always throw). |
| `Depth.Seat.PointBlankStructures` | true | bool | `Assets/_Game/Sim/Config/PlayerSeatConfig.cs` | px DM (review defect 9): an enemy barricade or wall cell inside her pry-bar reach and arc (and within PointBlankRange) also takes the pry bar instead of a throw. False = only enemy bodies count (lane S2). |
| `Depth.Seat.ShieldStopsStagger` | true | bool | `Assets/_Game/Sim/Config/PlayerSeatConfig.cs` | px DM (review defect 6): a frontal hit cut by the Warrior's raised shield does not stagger him (the hit still lands reduced and knocks; HitBlocked BlockedShield says BLOCKED). False = it staggers like any hit. |
| `Depth.Seat.HealerFightAimRadius` | 1.2 | double | `Assets/_Game/Sim/Config/PlayerSeatConfig.cs` | An Attack press whose aim point is within this of an enemy inside her lantern reach swings the lantern, even with hurt allies near (human seat only). 0 = off. |
| `Depth.Seat.HealerAimPickRadius` | 2 | double | `Assets/_Game/Sim/Config/PlayerSeatConfig.cs` | Human mend target: the hurt ally nearest the aim point when the aim is within this of that ally; else the MOST hurt ally in range (the bots' rule). |
| `Depth.Seat.MinerDigsAwayFromVein` | true | bool | `Assets/_Game/Sim/Config/PlayerSeatConfig.cs` | A human Miner's DigPlace away from an ore vein digs the cell ahead with the Builder's DIG rule (no carry, no place). Bots never dig. |
| `Depth.Seat.IdleAimUnits` | 0.5 | double | `Assets/_Game/Sim/Config/PlayerSeatConfig.cs` | An aim point that moved this far (u) from where it was when input was last counted is input. |
| `Depth.Seat.IdleAimDegrees` | 2 | double | `Assets/_Game/Sim/Config/PlayerSeatConfig.cs` | An aim DIRECTION from the body that turned this far (degrees) is input (third person: fighter + camera yaw). |
| `Depth.Seat.MinerTapMinesToFull` | true | bool | `Assets/_Game/Sim/Config/PlayerSeatConfig.cs` | Lane S3 (lead's call): one tap of F at an ore vein keeps a human Miner mining unit after unit until his cargo is full or the vein is out; moving, attacking, Cancel, a hit or a get-up stops it (no need to hold F). |
| `Depth.Seat.MinerTapStopMoveShare` | 0.25 | double | `Assets/_Game/Sim/Config/PlayerSeatConfig.cs` | Lane S3: move input (stick share, 0..1) above which a tapped mining channel stops ("he moves"); under it is stick drift. 0.25 = a deliberate push on a pad, any WASD key. |
| `Depth.Moves.DemoTntOnDigOnly` | false | bool | `Assets/_Game/Sim/Config/MovesConfig.cs` | T1-1 (lane 4): Demolitions' Attack is always the pry bar; F / U / pad Y throws TNT (the DemolitionsTntConfig.ThrowOnAttack = false path). Bots that threw through the Attack bit request it on DigPlace. |
| `Depth.Moves.DodgeLunge` | false | bool | `Assets/_Game/Sim/Config/MovesConfig.cs` | T1-2 (lane 2): a dodge toward an enemy stops short at LungeStopShare x reach and an Attack buffered in the dash fires on the first recover tick with the wind-up x LungeWindupMul (LUNGE). |
| `Depth.Moves.DodgeAvoidRefund` | false | bool | `Assets/_Game/Sim/Config/MovesConfig.cs` | T1-3 (lane 2): any dodge that produces HitBlocked BlockedDodge gives back AvoidRefundShare of the cooldown left. |
| `Depth.Moves.FeintBait` | false | bool | `Assets/_Game/Sim/Config/MovesConfig.cs` | T1-4a (sim side lane 2, words lane 6): FeintBaited event when the victim started a dodge, guard or parry attempt FeintBaitBeforeTicks before the feint or FeintBaitAfterTicks after it. Event only. |
| `Depth.Moves.BotStepOut` | false | bool | `Assets/_Game/Sim/Config/MovesConfig.cs` | T1-4b (lane 5): on a read human wind-up a bot steps out of reach (no dodge) with BotStepOutChance. |
| `Depth.Moves.BuilderQuickWall` | false | bool | `Assets/_Game/Sim/Config/MovesConfig.cs` | T1-5 (lane 5): the wheel's SHORT WALL becomes the QUICK WALL (QuickWall* knobs). |
| `Depth.Moves.Guard` | false | bool | `Assets/_Game/Sim/Config/MovesConfig.cs` | T2-1 (lane 2): GUARD (hold InputFrame.Guard) and PARRY (a Guard press edge inside the window), every class; the Warrior parries only (his SHIELD stays his block). Bots guard / parry with the Bot* chances (lane 5). |
| `Depth.Moves.Heavy` | false | bool | `Assets/_Game/Sim/Config/MovesConfig.cs` | T2-2 (lane 4): hold Attack to charge a heavy (tap stays light; a held Attack no longer auto-repeats). |
| `Depth.Moves.Combos` | false | bool | `Assets/_Game/Sim/Config/MovesConfig.cs` | T2-3 (lane 4): light chains in the hit-cancel window (ComboSteps per class, finisher on the last step). |
| `Depth.Moves.Travel` | false | bool | `Assets/_Game/Sim/Config/MovesConfig.cs` | T2-4 (lane 3): TRAVEL, the automatic sprint out of combat. |
| `Depth.Moves.Slide` | false | bool | `Assets/_Game/Sim/Config/MovesConfig.cs` | T2-5 (lane 3): SLIDE, the dodge while travelling (a SLIDE TRIP on an enemy body). Needs Travel to ever fire. |
| `Depth.Moves.Glide` | false | bool | `Assets/_Game/Sim/Config/MovesConfig.cs` | T2-6 (lane 3): GLIDE, Healer only (GlideClasses): hold Jump after the apex (InputFrame.JumpHeld). |
| `Depth.Moves.JumpEvade` | false | bool | `Assets/_Game/Sim/Config/MovesConfig.cs` | T2-7 (lanes 2 + 3): ground melee misses an airborne body on air ticks JumpEvadeFrom..JumpEvadeTo (lane 2's hit test, BlockedAir), then the landing recovery and the jump lock (lane 3). |
| `Depth.Moves.SecondWind` | false | bool | `Assets/_Game/Sim/Config/MovesConfig.cs` | T2-8 (lane 2): once per life below SecondWindBelowShare, the next dodge / parry / guard block heals. |
| `Depth.Moves.LungeConeDeg` | 35 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` | A dodge within this many degrees of an enemy direction is a dodge-in. |
| `Depth.Moves.LungeStopShare` | 0.6 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` | The dash is clipped to end at this share of the dodger's reach from the enemy body. |
| `Depth.Moves.LungeWindupMul` | 0.75 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` | The lunge swing's wind-up multiplier (Warrior 12 to 9 ticks). |
| `Depth.Moves.AvoidRefundShare` | 0.4 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` | Share of the dodge cooldown LEFT given back by a dodge that avoided a hit (BlockedDodge). |
| `Depth.Moves.FeintBaitBeforeTicks` | 6 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.FeintBaitAfterTicks` | 3 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.BotStepOutChance` | [0.3, 0.15, 0.45] | double[] | `Assets/_Game/Sim/Config/MovesConfig.cs` | Bot step-out chance on a read human wind-up: Normal, Easy, Hard (BotDifficulty order). |
| `Depth.Moves.QuickWallCells` | 3 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.QuickWallDistance` | 1.5 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.QuickWallWood` | 1 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.QuickWallSeconds` | 8 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.QuickWallHp` | 60 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.QuickWallHillKeepOut` | 3 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.QuickWallMaxPerBuilder` | 1 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.GuardCut` | [0, 0.4, 0.45, 0.35, 0.55, 0.2] | double[] | `Assets/_Game/Sim/Config/MovesConfig.cs` | Damage share a frontal guard cuts (Warrior 0 = no guard). Integrator (decision 1): the Healer's cut 0.35 -> 0.20. |
| `Depth.Moves.GuardMeter` | [0, 40, 50, 35, 60, 35] | double[] | `Assets/_Game/Sim/Config/MovesConfig.cs` | Damage the guard absorbs before it breaks. |
| `Depth.Moves.GuardMoveMul` | [1, 0.6, 0.6, 0.6, 0.5, 0.6] | double[] | `Assets/_Game/Sim/Config/MovesConfig.cs` | Move speed multiplier while guarding. |
| `Depth.Moves.ParryWindowTicks` | [3, 4, 4, 4, 3, 0] | int[] | `Assets/_Game/Sim/Config/MovesConfig.cs` | Parry window: ticks before an enemy melee contact in which a Guard press edge parries (0 = no parry). |
| `Depth.Moves.WarriorParryWindowShieldDown` | 2 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` | The Warrior's parry window while his shield is down (3 with it up is ParryWindowTicks[0]). |
| `Depth.Moves.GuardFrontalDeg` | 60 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.GuardRaiseTicks` | 2 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` | guard fix: 3 -> 2, the guard cuts from the press tick + 2 (the Healer, who has no parry, cut from + 3) |
| `Depth.Moves.GuardReleaseTicks` | 2 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.GuardRefillPerSecond` | 15 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.GuardRefillDelaySeconds` | 1 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.GuardBreakStaggerTicks` | 15 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.GuardDrainWarriorCleave` | 1.5 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.GuardDrainMinerPick` | 2 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.GuardBlastCutShare` | 0.5 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` | TNT and mines are cut by this share of the class cut; the Kaiju is never cut. |
| `Depth.Moves.ParryStaggerTicks` | 12 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.ParryPunishSeconds` | 0.8 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` | The parrier's next melee hit inside this is the existing PUNISH critical (no new crit kind). |
| `Depth.Moves.ParryWhiffHoldTicks` | 9 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` | A Guard press outside the window holds the guard at least this many ticks (a whiffed parry). |
| `Depth.Moves.ParryLockoutSeconds` | 1 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.BotGuardChance` | [0.15, 0, 0.4] | double[] | `Assets/_Game/Sim/Config/MovesConfig.cs` | Bot guard chance on a read human wind-up (Normal, Easy, Hard) and bot parry chance (Hard only). |
| `Depth.Moves.BotParryChance` | [0, 0, 0.1] | double[] | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.ChargeStartTick` | 8 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.ChargeFullTick` | 24 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.ChargeAutoReleaseTick` | 36 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.ChargeDamageMulMax` | 1.6 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.ChargeKnockMulMax` | 1.6 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.ChargeMoveMul` | 0.5 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.HeavyWhiffExtraRecoveryTicks` | 8 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.ChargeCancelRefund` | 0.7 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` | Cancel during the charge is a feint with this cooldown refund (as today). |
| `Depth.Moves.HeavyReach` | [1.8, 2.9, 1.5, 1.4, 1.8, 1.6] | double[] | `Assets/_Game/Sim/Config/MovesConfig.cs` | Heavy shape per class: reach, arc in degrees (the Builder's slam is a 360 radius). |
| `Depth.Moves.HeavyArcDeg` | [70, 30, 90, 90, 360, 180] | double[] | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.HeavyKnockMul` | [1, 2, 1, 1, 1.5, 1.4] | double[] | `Assets/_Game/Sim/Config/MovesConfig.cs` | Extra knock multiplier per class on top of the charge (Farmer x2.0, Builder 1.5 radial, Healer x1.4). |
| `Depth.Moves.HeavyDamageBonus` | [true, true, true, true, true, false] | bool[] | `Assets/_Game/Sim/Config/MovesConfig.cs` | False = the heavy has no damage bonus (the Healer's flare is a disengage). |
| `Depth.Moves.MinerSunderSeconds` | 5 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.MinerHeavyGuardDrain` | 3 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.DemoFuseDamage` | 12 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.DemoFuseSeconds` | 1 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.DemoFuseRadius` | 1 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.ComboSteps` | [2, 3, 3, 2, 3, 1] | int[] | `Assets/_Game/Sim/Config/MovesConfig.cs` | Steps per class (the last step is the finisher; 1 = no combo). Integrator (decision 1, the Healer ruling): the Healer has no chain (2 -> 1; with it her duel variants reached 10 to 14 of 40). |
| `Depth.Moves.ComboStepWindupMul` | 0.7 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.ComboStepDamageMul` | 1.1 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.FinisherDamageMul` | 1.35 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.FinisherKnockMul` | 1.8 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.FinisherDamageMulByClass` | [-1, -1, -1, 1.3, -1, -1] | double[] | `Assets/_Game/Sim/Config/MovesConfig.cs` | Integrator: per-class finisher damage, -1 = FinisherDamageMul. Demolitions on 2 steps: passive time to kill fell 0.170 at 1.35 (band 0.05 to 0.15). |
| `Depth.Moves.AvoidRefundShareByClass` | [-1, -1, -1, -1, -1, -1] | double[] | `Assets/_Game/Sim/Config/MovesConfig.cs` | Healer ruling (fix/mv-healer-ruling): per-class AvoidRefundShare, -1 = AvoidRefundShare. Read with DodgeAvoidRefund. |
| `Depth.Moves.SecondWindByClass` | [1, 1, 1, 1, 1, 1] | int[] | `Assets/_Game/Sim/Config/MovesConfig.cs` | Healer ruling: 1 = the class may get the second wind (read with SecondWind), 0 = never. |
| `Depth.Moves.GlideStrikeDamageMul` | 0.8 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` | Healer ruling: with Glide on, a melee strike by a GlideClasses class on an enemy actor deals this share of its damage (the glide's price: she escapes, she does not out-fight). 1 = unchanged. |
| `Depth.Moves.GlideStrikeKnockMul` | 1 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` | Healer ruling: with Glide on, the knock distance of a melee strike by a GlideClasses class (her lantern's shove) is multiplied by this. 1 = unchanged. |
| `Depth.Moves.FinisherExtraRecoveryTicks` | 6 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.ComboResetSeconds` | 1 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.TravelAfterMoveTicks` | 15 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` | integrator decision 5: x1.5 after 15 (16v16 respawn-to-first-hit 12.1 s -> 9.8 s; Warrior slowest, S58 0 stuck, bands hold) |
| `Depth.Moves.TravelEnemyRadius` | 8 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.TravelNoCombatSeconds` | 3 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.TravelSpeedMul` | 1.5 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.TravelRampTicks` | 9 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.SlideDistance` | 4.5 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.SlideTicks` | 10 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.SlideTripDamage` | 8 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.SlideTripStaggerTicks` | 10 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.SlideTripKnock` | 0.5 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.SlideTripRecoveryTicks` | 6 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.GlideClasses` | [false, false, false, false, false, true] | bool[] | `Assets/_Game/Sim/Config/MovesConfig.cs` | Classes that glide (Healer only by default; adding the Farmer later is one entry). |
| `Depth.Moves.GlideFromAirTick` | 9 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.GlideExtraTicks` | 24 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.GlideSpeedMul` | 0.9 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.GlideMaxVoidCells` | 3 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.GlideCooldownSeconds` | 4 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.JumpEvadeFromAirTick` | 5 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.JumpEvadeToAirTick` | 12 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.JumpEvadeLandingTicks` | 4 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.JumpEvadeRelockSeconds` | 1 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.SecondWindBelowShare` | 0.25 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.SecondWindHealShare` | 0.15 | double | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.ComboDodgeOutOfKnock` | 1 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` | T2-3 (lane 2 rule, decision 2 "every combo is dodgeable"): with Combos on, a victim whose stagger is over may start a dodge during the knock slide of an enemy's melee LIGHT strike (not a heavy) taken in the last Combo... |
| `Depth.Moves.GuardKeepsFooting` | [true, true, true, true, true, false] | bool[] | `Assets/_Game/Sim/Config/MovesConfig.cs` | T2-1 (decision 1, ruling "Healer loses nearly every one-on-one"): a guard-blocked melee hit neither staggers nor fully knocks a class marked true here. The Healer's guard only cuts damage: she still staggers and slides. |
| `Depth.Moves.GuardReleaseTicksByClass` | [-1, -1, -1, -1, -1, 16] | int[] | `Assets/_Game/Sim/Config/MovesConfig.cs` | T2-1 (decision 1): per-class recovery after the guard drops, -1 = GuardReleaseTicks. The Healer's guard is slow to drop (her weakest guard): block-then-punish is not her game. |
| `Depth.Moves.ComboKnockDodgeTicks` | 20 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Moves.ComboBreaksOnDodge` | 1 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` | T2-3 (decision 2): a victim's dodge breaks every chain whose last landed strike hit it, so the next swing is an opener (no step bonus, no finisher). |
| `Depth.Moves.LungeArmour` | 1 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` | T1-2 (decision 6): a LUNGE wind-up shrugs off a hit under the lunger's class Poise (no stagger, the swing goes on), so a fleeing target's light hit does not cancel the lunge it ran into. |
| `Depth.Moves.LungeWindupMulByClass` | [-1, -1, 0.6, -1, -1, -1] | double[] | `Assets/_Game/Sim/Config/MovesConfig.cs` | T1-2 (decision 6): per-class lunge wind-up multiplier, -1 = LungeWindupMul. |
| `Depth.Moves.SlideCarryTicks` | 30 | int | `Assets/_Game/Sim/Config/MovesConfig.cs` | T2-5 (lane 3's constant, now a knob): after TRAVEL ends because an enemy came within TravelEnemyRadius, Dodge stays the SLIDE for this many ticks unless a press, a hit or an enemy wind-up within 8 u ends it. |
| `Depth.Moves.BotChargeChance` | [0.1, 0, 0.2] | double[] | `Assets/_Game/Sim/Config/MovesConfig.cs` | T2-2 / T2-3 bot use (lane 5's constants, now knobs; Normal, Easy, Hard): the chance a bot charges a heavy at a human in heavy reach once per swing cycle, and the chance it chains a LANDED light hit on a human. |
| `Depth.Moves.BotComboChance` | [0.25, 0, 0.5] | double[] | `Assets/_Game/Sim/Config/MovesConfig.cs` |  |
| `Depth.Demo.On` | false | bool | `Assets/_Game/Sim/Demo/DemoConfig.cs` | The demo switch. Off everywhere except a sandbox match. |
| `Depth.Demo.KaijuStopsHillScore` | true | bool | `Assets/_Game/Sim/Demo/DemoConfig.cs` | A team scores nothing while its own kaiju stands on the hill it holds: the agreed rule, on in every sandbox match. This one switch turns it on and off; nothing else in ComebackConfig comes with it. |
| `Depth.Demo.HillOpensAfter` | 0 | double | `Assets/_Game/Sim/Demo/DemoConfig.cs` | The hill belongs to nobody and scores nothing until this many seconds of the match have gone (0 = open from the start, as agreed). |
| `Depth.Demo.StoryRelics` | false | bool | `Assets/_Game/Sim/Demo/DemoConfig.cs` | Relics lie on the ground and picking one up opens its story card. Off in a sandbox match (a card over a fight hides the fighter); a normal match does not read it and always has them. View only: no rule looks at it. |
| `Depth.Demo.Roster.SpareSlotsPerTeam` | 6 | int | `Assets/_Game/Sim/Demo/DemoHooks.Roster.cs` | Extra slots a side for spawned enemies: 6 = one per class. They start benched (out of the match) on both sides, and only the enemy side's can be brought in. |
| `Depth.Demo.Roster.EnterSeconds` | 0.8 | double | `Assets/_Game/Sim/Demo/DemoHooks.Roster.cs` | Seconds a new enemy takes to stand up: it cannot act yet, and it cannot be pushed. |
| `Depth.Demo.Roster.EnterWaitSeconds` | 0.7 | double | `Assets/_Game/Sim/Demo/DemoHooks.Roster.cs` | Seconds after standing up before a new enemy may attack. It may already walk. |
| `Depth.Demo.Roster.SpawnDistance` | 5 | double | `Assets/_Game/Sim/Demo/DemoHooks.Roster.cs` | How far in front of the player a new enemy arrives (u). |
| `Depth.Demo.Roster.RowSpacing` | 2.2 | double | `Assets/_Game/Sim/Demo/DemoHooks.Roster.cs` | The gap between neighbours in the ADD ALL SIX row (u). |
| `Depth.Demo.Roster.ReleaseSeconds` | 2 | double | `Assets/_Game/Sim/Demo/DemoHooks.Roster.cs` | Seconds an enemy that was brought in to stand still goes on standing after ReleaseEnemies (the panel closing). |
| `Depth.Demo.Roster.ChaseRange` | 16 | double | `Assets/_Game/Sim/Demo/DemoHooks.Roster.cs` | An added enemy goes for the player while he is this near with open ground between them (u). Further away it plays the match like any other bot. 0 = it always plays the match. |
| `Depth.Demo.Roster.OpenSeconds` | 8 | double | `Assets/_Game/Sim/Demo/DemoHooks.Roster.cs` | For this long after they are let go, the added enemies do not hesitate over the first swing of the fight (s). An Easy bot lets most chances pass, and one alone could circle the player for a quarter of a minute first. |
| `Depth.Demo.Biomass.SlowPerUnit` | 0.08 | double | `Assets/_Game/Sim/Demo/DemoHooks.Biomass.cs` | Walk speed is divided by 1 + this x units carried. There is no minimum speed. |
| `Depth.Demo.Biomass.FarmerSlowPerUnit` | 0.05 | double | `Assets/_Game/Sim/Demo/DemoHooks.Biomass.cs` | The same for the Farmer, who carries best. |
| `Depth.Demo.Biomass.TapUnits` | 5 | int | `Assets/_Game/Sim/Demo/DemoHooks.Biomass.cs` | Units a tap throws (fewer when the thrower holds fewer). Holding throws everything. |
| `Depth.Demo.Biomass.ThrowRange` | 8 | double | `Assets/_Game/Sim/Demo/DemoHooks.Biomass.cs` | How far one unit flies, u; divided by 1 + RangeDropPerUnit x units, and never under ThrowMinRange. |
| `Depth.Demo.Biomass.RangeDropPerUnit` | 0.02 | double | `Assets/_Game/Sim/Demo/DemoHooks.Biomass.cs` |  |
| `Depth.Demo.Biomass.ThrowMinRange` | 2.5 | double | `Assets/_Game/Sim/Demo/DemoHooks.Biomass.cs` |  |
| `Depth.Demo.Biomass.FlightSpeed` | 14 | double | `Assets/_Game/Sim/Demo/DemoHooks.Biomass.cs` | Flight speed, u per second, and the shortest flight in ticks. |
| `Depth.Demo.Biomass.FlightMinTicks` | 9 | int | `Assets/_Game/Sim/Demo/DemoHooks.Biomass.cs` |  |
| `Depth.Demo.Biomass.PickupRange` | 0.8 | double | `Assets/_Game/Sim/Demo/DemoHooks.Biomass.cs` | A pile is picked up by a fighter whose edge is this close to its middle, u. |
| `Depth.Demo.Biomass.SettleTicks` | 6 | int | `Assets/_Game/Sim/Demo/DemoHooks.Biomass.cs` | Ticks after landing before anybody can pick a pile up, and after a throw before the thrower can. |
| `Depth.Demo.Biomass.OwnerWaitTicks` | 45 | int | `Assets/_Game/Sim/Demo/DemoHooks.Biomass.cs` |  |
| `Depth.Demo.Biomass.OwnerStepAway` | 0.5 | double | `Assets/_Game/Sim/Demo/DemoHooks.Biomass.cs` | And the thrower must have moved this far from where he threw, u: a pile that fell at his feet (a throw at a cliff or a wall is short) does not jump back into the hands that threw it. |
| `Depth.Demo.Biomass.MergeRange` | 1 | double | `Assets/_Game/Sim/Demo/DemoHooks.Biomass.cs` | Piles that come to rest closer than this become one, u. |
| `Depth.Demo.Juvenile.On` | true | bool | `Assets/_Game/Sim/Demo/DemoHooks.Juvenile.cs` | The young kaiju walks the map in a sandbox match. |
| `Depth.Demo.Juvenile.MoveSpeed` | 2.4 | double | `Assets/_Game/Sim/Demo/DemoHooks.Juvenile.cs` | Young kaiju walking speed, units per second (the grown one walks 2.6, an empty fighter 3.61 or more, times DemoRules.WalkPace). |
| `Depth.Demo.Juvenile.TurnDegPerSec` | 120 | double | `Assets/_Game/Sim/Demo/DemoHooks.Juvenile.cs` | Fastest the young kaiju turns, degrees per second; it eases in and out of every turn. |
| `Depth.Demo.Juvenile.PauseMinSeconds` | 1.2 | double | `Assets/_Game/Sim/Demo/DemoHooks.Juvenile.cs` | Shortest stop between two walks, seconds. |
| `Depth.Demo.Juvenile.PauseMaxSeconds` | 2.6 | double | `Assets/_Game/Sim/Demo/DemoHooks.Juvenile.cs` | Longest stop between two walks, seconds. Turning to the next spot comes on top; together they stay under 6. |
| `Depth.Demo.Feel.Swings[0].WindupSeconds` | 0.4 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | Wind-up: from the press to the hit (real seconds). Longer = easier to see coming. |
| `Depth.Demo.Feel.Swings[0].RecoverySeconds` | 0.4 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | Follow-through: from the hit until this fighter can swing again (real seconds). Longer = a bigger opening to hit back. |
| `Depth.Demo.Feel.Swings[0].PlayerWindupWalk` | 0.45 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | How fast the PLAYER walks during the wind-up, as a share of normal (1 = no slowing, 0 = rooted). Bots are never slowed. |
| `Depth.Demo.Feel.Swings[0].PlayerRecoveryWalk` | 0.6 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | The same share during the follow-through. |
| `Depth.Demo.Feel.Swings[1].WindupSeconds` | 0.29 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | Wind-up: from the press to the hit (real seconds). Longer = easier to see coming. |
| `Depth.Demo.Feel.Swings[1].RecoverySeconds` | 0.2 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | Follow-through: from the hit until this fighter can swing again (real seconds). Longer = a bigger opening to hit back. |
| `Depth.Demo.Feel.Swings[1].PlayerWindupWalk` | 0.6 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | How fast the PLAYER walks during the wind-up, as a share of normal (1 = no slowing, 0 = rooted). Bots are never slowed. |
| `Depth.Demo.Feel.Swings[1].PlayerRecoveryWalk` | 0.8 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | The same share during the follow-through. |
| `Depth.Demo.Feel.Swings[2].WindupSeconds` | 0.35 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | Wind-up: from the press to the hit (real seconds). Longer = easier to see coming. |
| `Depth.Demo.Feel.Swings[2].RecoverySeconds` | 0.25 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | Follow-through: from the hit until this fighter can swing again (real seconds). Longer = a bigger opening to hit back. |
| `Depth.Demo.Feel.Swings[2].PlayerWindupWalk` | 0.55 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | How fast the PLAYER walks during the wind-up, as a share of normal (1 = no slowing, 0 = rooted). Bots are never slowed. |
| `Depth.Demo.Feel.Swings[2].PlayerRecoveryWalk` | 0.75 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | The same share during the follow-through. |
| `Depth.Demo.Feel.Swings[3].WindupSeconds` | 0.24 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | Wind-up: from the press to the hit (real seconds). Longer = easier to see coming. |
| `Depth.Demo.Feel.Swings[3].RecoverySeconds` | 0.2 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | Follow-through: from the hit until this fighter can swing again (real seconds). Longer = a bigger opening to hit back. |
| `Depth.Demo.Feel.Swings[3].PlayerWindupWalk` | 0.7 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | How fast the PLAYER walks during the wind-up, as a share of normal (1 = no slowing, 0 = rooted). Bots are never slowed. |
| `Depth.Demo.Feel.Swings[3].PlayerRecoveryWalk` | 0.85 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | The same share during the follow-through. |
| `Depth.Demo.Feel.Swings[4].WindupSeconds` | 0.46 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | Wind-up: from the press to the hit (real seconds). Longer = easier to see coming. |
| `Depth.Demo.Feel.Swings[4].RecoverySeconds` | 0.36 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | Follow-through: from the hit until this fighter can swing again (real seconds). Longer = a bigger opening to hit back. |
| `Depth.Demo.Feel.Swings[4].PlayerWindupWalk` | 0.45 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | How fast the PLAYER walks during the wind-up, as a share of normal (1 = no slowing, 0 = rooted). Bots are never slowed. |
| `Depth.Demo.Feel.Swings[4].PlayerRecoveryWalk` | 0.55 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | The same share during the follow-through. |
| `Depth.Demo.Feel.Swings[5].WindupSeconds` | 0.19 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | Wind-up: from the press to the hit (real seconds). Longer = easier to see coming. |
| `Depth.Demo.Feel.Swings[5].RecoverySeconds` | 0.2 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | Follow-through: from the hit until this fighter can swing again (real seconds). Longer = a bigger opening to hit back. |
| `Depth.Demo.Feel.Swings[5].PlayerWindupWalk` | 0.75 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | How fast the PLAYER walks during the wind-up, as a share of normal (1 = no slowing, 0 = rooted). Bots are never slowed. |
| `Depth.Demo.Feel.Swings[5].PlayerRecoveryWalk` | 0.9 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | The same share during the follow-through. |
| `Depth.Demo.Feel.MendWindupSeconds` | 0.18 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | Healer's mend: from the press to the moment the friend is healed (real seconds). 0 = heals at once, as the normal game does. |
| `Depth.Demo.Feel.ThrowWindupSeconds` | 0.3 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | Demolitions' TNT: from the player's press to the moment it leaves her hand (real seconds). 0 = at once. Bots throw at once. |
| `Depth.Demo.Feel.PlayerThrowWalk` | 0.55 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | How fast the player walks while drawing the arm back for a TNT throw, as a share of normal. |
| `Depth.Demo.Feel.PlayerHitPower` | 1.5 | double | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | How hard the PLAYER's weapon hits, as a multiple of the class's normal damage (1 = the same as a bot). Bots never get it. |
| `Depth.Demo.Feel.MovementAssist` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.Feel.cs` | The steering help that bends a player's walk toward things nearby. Off in a sandbox match: your keys do exactly what you press. |
| `Depth.Demo.Breaks.OwnWalls` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.Breaks.cs` | A player's swing, and his TNT, also damage the walls and crates of his own side. Computer players never do. |
| `Depth.Demo.Breaks.OwnWallShare` | 0.5 | double | `Assets/_Game/Sim/Demo/DemoHooks.Breaks.cs` | The share of the damage his own side's walls take (1 = as much as an enemy's). |
| `Depth.Demo.Breaks.HitBlocks` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.Breaks.cs` | A player's swing chips the nearest raised block in front of him, whoever put it there. |
| `Depth.Demo.Breaks.BlockHits` | 3 | double | `Assets/_Game/Sim/Demo/DemoHooks.Breaks.cs` | Swings that take one level off a raised block, the same for every class (a Miner's dig still takes one at once). |
| `Depth.Demo.Breaks.TouchFaces` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.Breaks.cs` | A swing counts on the nearest wall, crate or raised block as soon as it reaches its face, not only its middle; on others only at the middle. |
| `Depth.Demo.Slide.Players` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.Slide.cs` | A walking player slides along every wall he does not run straight at, and round the corners he brushes (Collide.RoundWall). |
| `Depth.Demo.Slide.Computers` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.Slide.cs` | The same for computer players. Off: they find their way round walls already. |
| `Depth.Demo.Slide.JumpStones` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.Slide.cs` | A jump goes over the hip-high stones round the egg's nest. |
| `Depth.Demo.Slide.LeanFrom` | 0.07 | double | `Assets/_Game/Sim/Demo/DemoHooks.Slide.cs` | Less lean than this (4 degrees) is straight at the wall: he stops, as he should. |
| `Depth.Demo.Slide.LeanGood` | 0.26 | double | `Assets/_Game/Sim/Demo/DemoHooks.Slide.cs` | At this lean (15 degrees) he keeps KeepGood of his pace, and from LeanFull (45 degrees) on Keep. |
| `Depth.Demo.Slide.LeanFull` | 0.707 | double | `Assets/_Game/Sim/Demo/DemoHooks.Slide.cs` | At this lean (15 degrees) he keeps KeepGood of his pace, and from LeanFull (45 degrees) on Keep. |
| `Depth.Demo.Slide.KeepGood` | 0.6 | double | `Assets/_Game/Sim/Demo/DemoHooks.Slide.cs` |  |
| `Depth.Demo.Slide.Keep` | 0.92 | double | `Assets/_Game/Sim/Demo/DemoHooks.Slide.cs` |  |
| `Depth.Demo.Slide.KeepRound` | 0.45 | double | `Assets/_Game/Sim/Demo/DemoHooks.Slide.cs` | The least he keeps on the short way round a corner or out of a stair of a round wall. |
| `Depth.Demo.Slide.BrushReach` | 0.55 | double | `Assets/_Game/Sim/Demo/DemoHooks.Slide.cs` | A corner this near is only brushed (half a body): he goes round it even when he leans a little (BrushMaxLean, 20 degrees) the other way. |
| `Depth.Demo.Slide.BrushMaxLean` | 0.342 | double | `Assets/_Game/Sim/Demo/DemoHooks.Slide.cs` | A corner this near is only brushed (half a body): he goes round it even when he leans a little (BrushMaxLean, 20 degrees) the other way. |
| `Depth.Demo.Slide.StraightReach` | 1.05 | double | `Assets/_Game/Sim/Demo/DemoHooks.Slide.cs` | Straight at it (less lean than LeanFrom) a corner this near is gone round, the nearer one first: a post he runs at with the middle of his body. |
| `Depth.Demo.Slide.NotchReach` | 2.05 | double | `Assets/_Game/Sim/Demo/DemoHooks.Slide.cs` | The longest stair of a round wall he is led out of against his lean. |
| `Depth.Demo.Slide.Look` | 3.5 | double | `Assets/_Game/Sim/Demo/DemoHooks.Slide.cs` | How far along the wall he looks to judge where it leads. |
| `Depth.Demo.Slide.ClimbLean` | 0.5 | double | `Assets/_Game/Sim/Demo/DemoHooks.Slide.cs` | At a ledge he can climb he climbs unless he leans more than this (30 degrees). |
| `Depth.Demo.Slide.StoneJumpSpeed` | 6.5 | double | `Assets/_Game/Sim/Demo/DemoHooks.Slide.cs` | The fastest a fighter may leave the ground to get over those stones (units a second): a loaded one, or one who jumps from a standing push against them, has too little pace of his own to land on the other side. |
| `Depth.Demo.Swings.SwingsLand` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.Swings.cs` | During a wind-up the feet keep up with the enemy who was within reach at the press. Every fighter of both teams has it. |
| `Depth.Demo.Swings.Pace` | 1 | double | `Assets/_Game/Sim/Demo/DemoHooks.Swings.cs` | How fast the feet may be while keeping up, as a share of the class's own walking speed (the walk itself counts). |
| `Depth.Demo.Swings.MaxStep` | 0.6 | double | `Assets/_Game/Sim/Demo/DemoHooks.Swings.cs` | The farthest the feet carry him in one swing beyond his own walk (sim units; a body is about 0.9 wide). |
| `Depth.Demo.Swings.Inside` | 0.1 | double | `Assets/_Game/Sim/Demo/DemoHooks.Swings.cs` | He stops this far inside his reach, so that the blow does not miss by a hair (sim units). |
| `Depth.Demo.Bots.StepIn` | true | bool | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | Computer fighters step in: a short wait for company well outside the circle instead of up to ten seconds at its edge, a fight with whoever is at arm's length, and a step out to an enemy just off the circle. |
| `Depth.Demo.Bots.WaitFrom` | 10 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | They wait for company between these two distances from the middle of the hill; nearer than that they go on in. |
| `Depth.Demo.Bots.WaitTo` | 12.5 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | They wait for company between these two distances from the middle of the hill; nearer than that they go on in. |
| `Depth.Demo.Bots.WaitSeconds` | 2.5 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.WaitGroup` | 2 | int | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | This many together are enough to go in. |
| `Depth.Demo.Bots.StepOut` | 3 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | A holder goes for an enemy this far outside the circle. |
| `Depth.Demo.Bots.TurnOnChaser` | 2.6 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | On an errand, with an enemy this near: he turns and fights him instead of running on with him at his heels. |
| `Depth.Demo.Bots.CirclePace` | 0.6 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | In reach of each other they circle at this share of a full run, so that blows line up. |
| `Depth.Demo.Bots.FightOn` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | They see a fight through: with an enemy within FightOnRange a fighter does not go back to his post because he has taken a hit, nor turn his back to run while the other can reach him; and he stands at StandShare of his... |
| `Depth.Demo.Bots.FightOnEnemiesOnly` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.FightOnRange` | 3 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.RunFrom` | 2.2 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.StandShare` | 0.8 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.Circle` | 0.25 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.Regroup` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | The enemies come back to a hill they have lost together: those on their way wait for each other just outside it, in sight, until RegroupSize of them (or all who are on their feet and coming) are there, or the first ha... |
| `Depth.Demo.Bots.RegroupSize` | 3 | int | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.RegroupSeconds` | 8 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.KaijuFighters` | 1 | int | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | ... and at most this many of them see to a hostile kaiju; the others come to the hill. |
| `Depth.Demo.Bots.EaseBehind` | 1000 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | While the player's side is behind by more than this many points, the enemies neither regroup nor fight on. |
| `Depth.Demo.Bots.CallBehind` | 0 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | A side, either one, that is this many points behind before the hatch leaves the bushes and the egg and comes to the hill, everybody, until it is less than half as far behind. 0 = off. |
| `Depth.Demo.Bots.VisitRound` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | A visitor who sees him past the end of a wall walks round it, to the place nearest to him; else back towards the hill, where he loses sight of him, and so to and fro. |
| `Depth.Demo.Bots.LetGoAfter` | 0 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | Away from the hill an enemy who has fought the player this long, s, leaves him for LetGoRest and does his own work. 0 = never. |
| `Depth.Demo.Bots.LetGoRest` | 6 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.LetGoNear` | 0 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | ... and only the time within this distance of him counts, not the way to him. 0 = all of it. |
| `Depth.Demo.Bots.CallLeaves` | 0 | int | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | ... except this many, who go on feeding the egg. |
| `Depth.Demo.Bots.SharpEnemies` | 0 | int | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | Against Easy enemies: this many of them, the first in the line-up, play at Normal all the same. 0 = off. |
| `Depth.Demo.Bots.FollowMost` | 0 | int | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | The number of sharper enemies follows the score instead: one more for every FollowStep points the player's side leads by, from FollowFrom on and up to FollowMost (once all of them play at Normal, one more at a time at... |
| `Depth.Demo.Bots.FollowFrom` | 10 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.FollowStep` | 20 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.FollowBack` | 10 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.FollowAfter` | 60 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | No change before this many seconds of the match, and at most one in FollowEvery seconds. |
| `Depth.Demo.Bots.FollowEvery` | 15 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | No change before this many seconds of the match, and at most one in FollowEvery seconds. |
| `Depth.Demo.Bots.FollowUnseen` | 25 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | Besides at a return, a fighter changes this far from the player and out of a fight, where nobody sees it. |
| `Depth.Demo.Bots.VisitAfter` | 0 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | Enemies come for the player in waves: once he has had no living enemy within VisitNear for VisitAfter seconds, the Visitors nearest ones who carry nothing go for him, from up to VisitRange away. |
| `Depth.Demo.Bots.VisitNear` | 8 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.VisitRange` | 40 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.VisitStay` | 8 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.VisitRest` | 10 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.Visitors` | 1 | int | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.VisitBySight` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | They know only what they see: where he is while one of them has a clear line to him within SightRange; after that, the place where he was seen last; and once that is SightMemory seconds old, the bushes of his side nea... |
| `Depth.Demo.Bots.SightRange` | 18 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.SightMemory` | 10 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.ScoutAfter` | 0 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | When none of them has seen him for this long after he came to life, one goes to look: at the egg, where the food goes, then at the bushes of his side. 0 = off. |
| `Depth.Demo.Bots.FirstLife` | 0 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | For this many seconds of the match, or until the player has knocked out an enemy: one enemy at a time fights him, the nearest and easiest within FirstNear, or the one who strikes him; the others keep to their own work... |
| `Depth.Demo.Bots.FirstNear` | 10 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.FirstLevel` | 0 | int | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.FirstFarmer` | 0 | int | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | ... and this many against a Farmer, whose first minute is the food and the egg, not the hill. |
| `Depth.Demo.Bots.FarmerCare` | 0 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | A Farmer: this many seconds of the match an enemy lets him go when he runs (FarmerRuns) and a friend comes to help (FarmerHelp). |
| `Depth.Demo.Bots.FarmerRuns` | 0 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | Seconds he has to keep away from the enemy who is after him until that one gives up. 0 = never. |
| `Depth.Demo.Bots.FarmerHelp` | 0 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | A friend within this distance comes when an enemy is at him, u. 0 = nobody. |
| `Depth.Demo.Bots.FarmerSpare` | 0 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | Seconds after a knock-out in which the enemies leave him alone at the place where it happened (FarmerSpareNear, u), never at the hill. 0 = off. |
| `Depth.Demo.Bots.FarmerSpareNear` | 12 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.Patience` | 0 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | An enemy who has the player in reach holds his blow no longer than this, s. 0 = as long as his skill says. |
| `Depth.Demo.Bots.Feints` | 0 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | Then this share of them springs back for FeintSeconds and comes again with a blow; FeintsFirst in the player's first life. |
| `Depth.Demo.Bots.FeintsFirst` | 0 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | Then this share of them springs back for FeintSeconds and comes again with a blow; FeintsFirst in the player's first life. |
| `Depth.Demo.Bots.FeintSeconds` | 0.5 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | Then this share of them springs back for FeintSeconds and comes again with a blow; FeintsFirst in the player's first life. |
| `Depth.Demo.Bots.StepsUp` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | An enemy at the player who is a little too far for his blow runs up to him, instead of creeping after him at the pace he circles at. |
| `Depth.Demo.Bots.SecondWaits` | 0 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | In the player's first life: after one enemy's blow at him every other one holds his for this long, s. 0 = off. |
| `Depth.Demo.Bots.StayWith` | 0 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | Seconds from the beginning of a fight with the player in which a friend beside him does not leave, unless he has less than StayLife of his life. 0 = off. |
| `Depth.Demo.Bots.StayLife` | 0.15 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.FirstBreath` | 45 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | After his first knock-out the others come only this many seconds later. |
| `Depth.Demo.Bots.FirstEasy` | 35 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | ... and the limit of FirstLevel holds this much longer, s. |
| `Depth.Demo.Bots.FirstEnough` | 3 | int | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | With this many knock-outs he needs none of it any more: all of it ends at once. |
| `Depth.Demo.Bots.FirstQuick` | 15 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | FirstBreath and FirstEasy in full for who needed FirstSlow seconds of the match for his first knock-out, nothing for who needed FirstQuick, in between by share. |
| `Depth.Demo.Bots.FirstSlow` | 20 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | FirstBreath and FirstEasy in full for who needed FirstSlow seconds of the match for his first knock-out, nothing for who needed FirstQuick, in between by share. |
| `Depth.Demo.Bots.FirstFriends` | 0 | int | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | This many of his friends, the first in the line-up, start at Easy like the enemies, and go to their own level once that limit is over, each at a return or out of sight. |
| `Depth.Demo.Bots.ScoutFarmer` | 0 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | The player is a Farmer: the first look at the egg after this many seconds already. 0 = as ScoutAfter. |
| `Depth.Demo.Bots.ScoutStays` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | Who goes to look at a place by a guess goes all the way and waits there for SightMemory seconds. |
| `Depth.Demo.Bots.MeetBack` | 0 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | He comes back after a knock-out: an enemy goes to meet him MeetBack u before the hill, on the way from his base. 0 = off. |
| `Depth.Demo.Bots.MeetOwners` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | ... only while the hill is theirs, and somebody can be spared. |
| `Depth.Demo.Bots.EggFights` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | Before the hatch they fight for the egg: of each side, the nearest fighter with free hands goes for an enemy carrying food within HuntRange. |
| `Depth.Demo.Bots.HuntRange` | 12 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.HuntLate` | 90 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.HuntLateRange` | 30 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.GroundWork` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` | Computer Builders and Miners change the ground: a Builder of the side on the hill walls off the way the enemies come, for WallCrowd of them within WallRange of the middle; a Miner on the run, or behind an enemy carrie... |
| `Depth.Demo.Bots.WallCrowd` | 1 | int | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.WallRange` | 18 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.DigRange` | 6 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.Bots.DigEvery` | 6 | double | `Assets/_Game/Sim/Demo/DemoHooks.Bots.cs` |  |
| `Depth.Demo.LastAct.On` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.LastAct.cs` | A kaiju knocked out late in the match gets up in time for the last act. |
| `Depth.Demo.LastAct.Seconds` | 60 | double | `Assets/_Game/Sim/Demo/DemoHooks.LastAct.cs` | Seconds before the whistle at which it is on its feet again. |
| `Depth.Demo.LastAct.LeastDown` | 15 | double | `Assets/_Game/Sim/Demo/DemoHooks.LastAct.cs` | It is down at least this long, so that knocking it out is always worth something. |
| `Depth.Demo.LastAct.Inside` | true | bool | `Assets/_Game/Sim/Demo/DemoHooks.LastAct.cs` | Knocked out inside the last act it is down for LeastDown too; false: for as long as ever, which is past the whistle. |
| `Depth.Demo.Waking.On` | false | bool | `Assets/_Game/Sim/Demo/Kaiju.Waking.cs` | A young kaiju neither strikes nor chases while it wakes and while it grows up. |
| `Depth.Demo.Waking.Seconds` | 5 | double | `Assets/_Game/Sim/Demo/Kaiju.Waking.cs` | Seconds from the hatch in which it is calm; for the first Stands of them it does not leave its place. |
| `Depth.Demo.Waking.Stands` | 3.4 | double | `Assets/_Game/Sim/Demo/Kaiju.Waking.cs` | Seconds from the hatch in which it is calm; for the first Stands of them it does not leave its place. |
| `Depth.Demo.Waking.Pace` | 0.5 | double | `Assets/_Game/Sim/Demo/Kaiju.Waking.cs` | Share of its walking speed at which it stumbles along until then. |
| `Depth.Demo.Waking.GrowsAt` | 6.7 | double | `Assets/_Game/Sim/Demo/Kaiju.Waking.cs` | Seconds from the hatch at which it begins to grow up; how long that takes, from the first light to the end of the roar; and how far into it the one body takes over from the other. |
| `Depth.Demo.Waking.GrowSeconds` | 5.65 | double | `Assets/_Game/Sim/Demo/Kaiju.Waking.cs` | Seconds from the hatch at which it begins to grow up; how long that takes, from the first light to the end of the roar; and how far into it the one body takes over from the other. |
| `Depth.Demo.Waking.ChangesAt` | 1.3 | double | `Assets/_Game/Sim/Demo/Kaiju.Waking.cs` | Seconds from the hatch at which it begins to grow up; how long that takes, from the first light to the end of the roar; and how far into it the one body takes over from the other. |
| `Depth.Demo.Waking.Unsure` | 4 | double | `Assets/_Game/Sim/Demo/Kaiju.Waking.cs` | Seconds after that in which it walks unsurely and still fights nobody: from Pace up to its full speed. |
| `Depth.Demo.Waking.AfterBlow` | 0.6 | double | `Assets/_Game/Sim/Demo/Kaiju.Waking.cs` | It begins that long after a blow of its own, and that long after it got up from a knock-out. |
| `Depth.Demo.Waking.AfterKo` | 1 | double | `Assets/_Game/Sim/Demo/Kaiju.Waking.cs` | It begins that long after a blow of its own, and that long after it got up from a knock-out. |
| `Depth.Demo.KaijuSense.On` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.KaijuSense.cs` | The side without the kaiju keeps the hill and goes for the kaiju only when it is worth it. |
| `Depth.Demo.KaijuSense.Enough` | 3 | int | `Assets/_Game/Sim/Demo/DemoHooks.KaijuSense.cs` | It is worth hitting while no enemy stands on the hill and this many of them are within NearIt of it ... |
| `Depth.Demo.KaijuSense.NearIt` | 8 | double | `Assets/_Game/Sim/Demo/DemoHooks.KaijuSense.cs` |  |
| `Depth.Demo.KaijuSense.NearlyDown` | 0.3 | double | `Assets/_Game/Sim/Demo/DemoHooks.KaijuSense.cs` | ... or it has no more than this share of its health left ... |
| `Depth.Demo.KaijuSense.Join` | 14 | double | `Assets/_Game/Sim/Demo/DemoHooks.KaijuSense.cs` | ... or a person on their side is hitting it: then those within Join of it help. |
| `Depth.Demo.KaijuSense.Hitters` | 3 | int | `Assets/_Game/Sim/Demo/DemoHooks.KaijuSense.cs` | At most this many hit it at once; the others keep the hill. |
| `Depth.Demo.KaijuSense.FromTheHill` | true | bool | `Assets/_Game/Sim/Demo/DemoHooks.KaijuSense.cs` | They hit it from the hill's side, and from inside the circle when it can be reached from there. |
| `Depth.Demo.KaijuSense.StepOut` | true | bool | `Assets/_Game/Sim/Demo/DemoHooks.KaijuSense.cs` | Everybody steps out of its slam and its claw, not only who hunts it. |
| `Depth.Demo.SecondHalf.On` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.SecondHalf.cs` | A side's kaiju that the other side knocks out stays down for most of what is left: then nobody has it. |
| `Depth.Demo.SecondHalf.DownSeconds` | 105 | double | `Assets/_Game/Sim/Demo/DemoHooks.SecondHalf.cs` | For this long, instead of KaijuConfig.KoSeconds. |
| `Depth.Demo.TallWalls.On` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.TallWalls.cs` | The second press on a short wall makes the whole piece a tall one, which only the builder's own side clears with a jump. |
| `Depth.Demo.TallWalls.RaiseReach` | 1.25 | double | `Assets/_Game/Sim/Demo/DemoHooks.TallWalls.cs` | He means the wall when he aims this near to the middle of one of its squares (from above, the top of a wall lies over the ground behind it). |
| `Depth.Demo.TallWalls.PocketCells` | 3 | int | `Assets/_Game/Sim/Demo/DemoHooks.TallWalls.cs` | A wall may close off a corner of so many squares with nobody in it; a bigger piece of ground never. |
| `Depth.Demo.TallWalls.BotBreakCells` | 12 | double | `Assets/_Game/Sim/Demo/DemoHooks.TallWalls.cs` | A computer player walks round a tall wall when that is at most so many squares longer than straight on; else it breaks an enemy's. |
| `Depth.Demo.TallWalls.BotRaiseEnemyRange` | 8 | double | `Assets/_Game/Sim/Demo/DemoHooks.TallWalls.cs` | A computer Builder raises his own short wall while an enemy is this near on its other side. |
| `Depth.Demo.TallWalls.BotTallMost` | 1 | int | `Assets/_Game/Sim/Demo/DemoHooks.TallWalls.cs` | And has at most so many tall ones standing. |
| `Depth.Demo.QuickPicks.On` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.QuickPicks.cs` | Each further pick without letting go of the button is faster; a hit, or a load handed in, starts from the beginning. For every class and both sides the same, and for the computer fighters too. |
| `Depth.Demo.QuickPicks.Faster` | 0.82 | double | `Assets/_Game/Sim/Demo/DemoHooks.QuickPicks.cs` | The next pick takes this share of the time of the one before, down to Least of the class's own time: a Farmer's ten take five and a half seconds, and from the sixth on he has time to let go at the number he wants. |
| `Depth.Demo.QuickPicks.Least` | 0.4 | double | `Assets/_Game/Sim/Demo/DemoHooks.QuickPicks.cs` | The next pick takes this share of the time of the one before, down to Least of the class's own time: a Farmer's ten take five and a half seconds, and from the sixth on he has time to let go at the number he wants. |
| `Depth.Demo.FairClasses.On` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.FairClasses.cs` | A side is two Warriors, a Farmer, a Miner and a Healer. Who picks the Builder or Demolitions takes the place of a Warrior, and his side fights with one Warrior against two. |
| `Depth.Demo.FairClasses.MakesRoom` | Miner | ClassId | `Assets/_Game/Sim/Demo/DemoHooks.FairClasses.cs` | The class that makes room, if the side has one. |
| `Depth.Demo.FairClaw.On` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.FairClaw.cs` | Whom the grown kaiju's stomp or claw has stunned, neither of them hits again before he could do something about it. For both sides the same. |
| `Depth.Demo.FairClaw.After` | 0.6 | double | `Assets/_Game/Sim/Demo/DemoHooks.FairClaw.cs` | This long after the stun is over (real s). |
| `Depth.Demo.Edge.On` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.Edge.cs` | The kaiju's stomp can throw a fighter off the island, and a player can leap off it. Nothing else crosses the rim. |
| `Depth.Demo.Edge.HitSeconds` | 5 | double | `Assets/_Game/Sim/Demo/DemoHooks.Edge.cs` | An enemy's hit no longer ago than this makes the fall that enemy's knock-out (real s). |
| `Depth.Demo.Edge.AgainSeconds` | 1.5 | double | `Assets/_Game/Sim/Demo/DemoHooks.Edge.cs` | A jump toward open sky is refused and said so; a second press the same way within this, by somebody who stands at the rim and pushes against it, leaps (real s). |
| `Depth.Demo.Edge.FallSeconds` | 1 | double | `Assets/_Game/Sim/Demo/DemoHooks.Edge.cs` | The fall itself, before the wait begins (real s). |
| `Depth.Demo.Edge.Inland` | 2 | int | `Assets/_Game/Sim/Demo/DemoHooks.Edge.cs` | Who leapt with no enemy at him comes back beside the spot, on ground with no sky within this many cells. |
| `Depth.Demo.Edge.SlamThrow` | 1 | double | `Assets/_Game/Sim/Demo/DemoHooks.Edge.cs` | How far a stomp throws whoever it throws over the rim, times its plain push. 1 = only whom the plain push carries over. |
| `Depth.Demo.Stomp.LateEyes` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.Stomp.cs` | A computer fighter notices the warning of a stomp only after a person's time, a new one for every stomp, instead of in the same tick. |
| `Depth.Demo.Stomp.EyesFrom` | 0.4 | double | `Assets/_Game/Sim/Demo/DemoHooks.Stomp.cs` | That time lies between these two (real s). |
| `Depth.Demo.Stomp.EyesTo` | 0.6 | double | `Assets/_Game/Sim/Demo/DemoHooks.Stomp.cs` |  |
| `Depth.Demo.Stomp.JumpShare` | 0.5 | double | `Assets/_Game/Sim/Demo/DemoHooks.Stomp.cs` | ... and, still in the ring at the end, it gets its jump over the blow right in this share of the stomps. 1 = always, as ever. |
| `Depth.Demo.Stomp.AtCrowd` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.Stomp.cs` | The kaiju puts its foot down where most enemies stand, no farther than Reach from itself, instead of always under itself. |
| `Depth.Demo.Stomp.Reach` | 3 | double | `Assets/_Game/Sim/Demo/DemoHooks.Stomp.cs` |  |
| `Depth.Demo.Stomp.Throw` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.Stomp.cs` | Whom the stomp catches it throws: ThrowCentre and ThrowEdge instead of PhysicsConfig.SlamKnockCentre / SlamKnockEdge x KaijuKnockScale, and ThrowStunSeconds instead of SlamStunSeconds. |
| `Depth.Demo.Stomp.ThrowCentre` | 2.4 | double | `Assets/_Game/Sim/Demo/DemoHooks.Stomp.cs` | How far, for a fighter of mass 1, outward (u): right under the foot and at the ring's edge, even in between. Divided by his mass as every push is. |
| `Depth.Demo.Stomp.ThrowEdge` | 1.2 | double | `Assets/_Game/Sim/Demo/DemoHooks.Stomp.cs` |  |
| `Depth.Demo.Stomp.ThrowStunSeconds` | 0.8 | double | `Assets/_Game/Sim/Demo/DemoHooks.Stomp.cs` | How long he can do nothing (real s, at most 1): 0.14 to go over, 0.3 on the ground, 0.36 to get up. |
| `Depth.Demo.Stomp.ThrowFreeSeconds` | 0.6 | double | `Assets/_Game/Sim/Demo/DemoHooks.Stomp.cs` | Whom a stomp threw no claw of the kaiju hits before he could do something for this long after that stun (real s). The next stomp still hits him. |
| `Depth.Demo.BigBang.On` | false | bool | `Assets/_Game/Sim/Demo/DemoHooks.BigBang.cs` | The thrown TNT has its own share at the edge and its own fuse. Both sides the same; her plate, every other blast and what she does to herself are not touched. |
| `Depth.Demo.BigBang.EdgeShare` | 0.7 | double | `Assets/_Game/Sim/Demo/DemoHooks.BigBang.cs` | What is left of a TNT's damage at its edge, instead of PhysicsConfig.BlastEdgeDamageShare. |
| `Depth.Demo.BigBang.FuseTicks` | 33 | double | `Assets/_Game/Sim/Demo/DemoHooks.BigBang.cs` | From the throw to the blast, in ticks of 1/30 s, instead of DemolitionsTntConfig.FuseTicks (45). It flies for 12 of them, so the red ring is seen for 0.7 s after it has landed: no shorter. |
