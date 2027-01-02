// Demo tools, lane 1 (class switch, enemy spawn, freeze, health). Lane 1 owns this whole file and edits no other file in Sim.
// What each method is for and when it runs: docs/demo/HOOKS.md.
using System;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Sim.Config
{
    /// <summary>Lane 1's knobs (DemoConfig.Roster). An array needs its own line in Clone.</summary>
    public sealed class RosterDemoConfig
    {
        /// <summary>Extra slots a side for spawned enemies: 6 = one per class. They start benched (out of the match) on both
        /// sides, and only the enemy side's can be brought in. Both sides get the same number because the sim needs equal teams.</summary>
        public int SpareSlotsPerTeam = 6;

        /// <summary>Seconds a new enemy takes to stand up: it cannot act yet, and it cannot be pushed.</summary>
        public double EnterSeconds = 0.8;

        /// <summary>Seconds after standing up before a new enemy may attack. It may already walk.</summary>
        public double EnterWaitSeconds = 0.7;

        /// <summary>How far in front of the player a new enemy arrives (u).</summary>
        public double SpawnDistance = 5;

        /// <summary>The gap between neighbours in the ADD ALL SIX row (u).</summary>
        public double RowSpacing = 2.2;

        /// <summary>Seconds an enemy that was brought in to stand still goes on standing after ReleaseEnemies (the panel closing).</summary>
        public double ReleaseSeconds = 2;

        /// <summary>An added enemy goes for the player while he is this near with open ground between them (u). Further away it plays
        /// the match like any other bot. 0 = it always plays the match.</summary>
        public double ChaseRange = 16;

        /// <summary>For this long after they are let go, the added enemies do not hesitate over the first swing of the fight (s).
        /// An Easy bot lets most chances pass, and one alone could circle the player for a quarter of a minute first.</summary>
        public double OpenSeconds = 8;

        public RosterDemoConfig Clone() => (RosterDemoConfig)MemberwiseClone();
    }
}

namespace CriticalMass.Sim.Core
{
    /// <summary>Lane 1's sim state (World.Demo.Roster): public fields only, arrays sized in Init. After adding a field, regenerate
    /// Net/StateHash.Generated.cs (docs/demo/HOOKS.md).</summary>
    public sealed class RosterDemoState
    {
        /// <summary>Per fighter: 1 = benched. It is not alive, never comes back by itself, and no view shows it.</summary>
        public byte[] Benched = new byte[0];
        /// <summary>Per fighter: World.Tick it was last brought in (World.NeverTick = never). The view's entrance runs from here.</summary>
        public int[] EnterTick = new int[0];
        /// <summary>Per fighter: 1 = its body changed size; push it clear of walls once it is on the ground.</summary>
        public byte[] Settle = new byte[0];
        /// <summary>Per fighter: World.Tick it stands still until. 0 = it does not; Waiting = until ReleaseEnemies.</summary>
        public int[] StillUntil = new int[0];
        /// <summary>Slots a side that take part in the match itself; the rest of the side is spare slots, one class each.</summary>
        public int Fighters;
        /// <summary>The bots, the Kaiju and the clock stand still.</summary>
        public bool Frozen;

        public void Init(World w)
        {
            int cap = World.ActorCapacity(w.Config);
            Benched = new byte[cap];
            EnterTick = new int[cap];
            Settle = new byte[cap];
            StillUntil = new int[cap];
        }

        public void Reset(World w)
        {
            Array.Clear(Benched, 0, Benched.Length);
            Array.Fill(EnterTick, World.NeverTick);
            Array.Clear(Settle, 0, Settle.Length);
            Array.Clear(StillUntil, 0, StillUntil.Length);
            Frozen = false;
            DemoHooks.RosterStart(w, this);
        }
    }

    public static partial class DemoHooks
    {
        /// <summary>ClearOtherBots with this Amount brings the match's own bots back instead of clearing them.</summary>
        public const int BringBotsBack = 1;

        /// <summary>SpawnEnemy or SpawnAllEnemies with this Amount: the new enemy stands still until ReleaseEnemies.</summary>
        public const int StandStill = 1;

        const int Waiting = int.MaxValue;

        // ================================================================== what the views read

        /// <summary>Fighter id is benched: draw nothing for it, anywhere. Always false outside a sandbox match.</summary>
        public static bool Benched(World w, int id) =>
            w != null && w.Demo != null && id >= 0 && id < w.Demo.Roster.Benched.Length && w.Demo.Roster.Benched[id] != 0;

        /// <summary>The bots, the Kaiju and the clock are stopped.</summary>
        public static bool BotsFrozen(World w) => w != null && w.Demo != null && w.Demo.Roster.Frozen;

        /// <summary>Fighter id was brought in to stand still and has not started moving yet.</summary>
        public static bool StandsStill(World w, int id) =>
            w != null && w.Demo != null && id >= 0 && id < w.Demo.Roster.StillUntil.Length && w.Tick < w.Demo.Roster.StillUntil[id];

        /// <summary>Fighter id is a spare slot, not one of the match's own fighters.</summary>
        public static bool IsSpare(World w, int id) =>
            w != null && w.Demo != null && id >= 0 && id < w.ActorCount && World.TeamSlot(w, id) >= w.Demo.Roster.Fighters;

        /// <summary>The enemy side's spare slot of class cls, or -1.</summary>
        public static int EnemySlot(World w, ClassId cls)
        {
            if (w == null || w.Demo == null) return -1;
            int id = (w.ActorCount >> 1) + w.Demo.Roster.Fighters + (int)cls;
            return (int)cls >= 0 && id < w.ActorCount ? id : -1;
        }

        /// <summary>The presenter has brought in the enemy of class cls (standing or knocked out).</summary>
        public static bool EnemyIn(World w, ClassId cls)
        {
            int id = EnemySlot(w, cls);
            return id >= 0 && !Benched(w, id);
        }

        /// <summary>The match's own bots (not the player, not the added enemies) are cleared away.</summary>
        public static bool OtherBotsCleared(World w)
        {
            if (w == null || w.Demo == null) return false;
            for (int id = 1; id < w.ActorCount; id++) if (!IsSpare(w, id) && !Benched(w, id)) return false;
            return true;
        }

        /// <summary>Seconds since fighter id was brought in, or -1 when it never was.</summary>
        public static double SecondsSinceEntering(World w, int id)
        {
            if (w == null || w.Demo == null || id < 0 || id >= w.Demo.Roster.EnterTick.Length) return -1;
            int t = w.Demo.Roster.EnterTick[id];
            return t == World.NeverTick ? -1 : (w.Tick - t) / (double)w.Config.SimHz;
        }

        // ================================================================== hooks

        static void RosterRules(GameConfig cfg)
        {
            // Bots gather for a push in groups of a share of the team, and the spare slots count as team: keep the share of
            // the real fighters. (The other per-size bot rules are switched off or flat.)
            cfg.Depth.BotBrain.GroupShare *= DemoRules.FightersPerTeam / (double)DemoRules.TeamSize(cfg);
        }

        /// <summary>RosterDemoState.Reset: give the match its five a side, then bench one spare slot per class behind them.</summary>
        internal static void RosterStart(World w, RosterDemoState s)
        {
            int n = w.ActorCount >> 1;
            int spare = Math.Min(Math.Max(0, Cfg(w).Roster.SpareSlotsPerTeam), Math.Max(0, n - DemoRules.FightersPerTeam));
            s.Fighters = n - spare;
            if (spare == 0) return;
            var roster = new ClassId[s.Fighters];   // a match start may allocate; a tick never does
            for (int team = 0; team < 2; team++)
            {
                World.BuildRoster(w.Config, s.Fighters, team == 0 ? w.Opts.HumanClass : (ClassId?)null, roster);
                for (int slot = 0; slot < n; slot++)
                {
                    int id = team * n + slot;
                    Actor a = w.Actors[id];
                    a.Cls = slot < s.Fighters ? roster[slot] : ClassIds.All[(slot - s.Fighters) % ClassIds.All.Count];
                    a.MaxHp = Stations.MaxHp(w, a.Team, a.Cls);
                    a.Hp = a.MaxHp;
                    if (slot >= s.Fighters) Bench(w, id);
                }
            }
            // The Kaiju's health follows the team size: the fighters', not the bench's.
            w.Kaiju.MaxHp = w.Config.Kaiju.HpPerTeamMember * s.Fighters;
            w.Kaiju.Hp = w.Kaiju.MaxHp;
        }

        static void RosterApply(World w, DemoCommand c)
        {
            switch (c.Kind)
            {
                case DemoCommandKind.SwitchClass: SwitchClass(w, c.Actor, c.Class); return;
                case DemoCommandKind.SpawnEnemy: SpawnEnemy(w, c.Class, c.Amount == StandStill); return;
                case DemoCommandKind.RemoveEnemy: RemoveEnemy(w, c.Class); return;
                case DemoCommandKind.SpawnAllEnemies: SpawnAll(w, c.Amount == StandStill); return;
                case DemoCommandKind.RemoveAllEnemies:
                    for (int k = 0; k < ClassIds.All.Count; k++) RemoveEnemy(w, ClassIds.All[k]);
                    return;
                case DemoCommandKind.ClearOtherBots: ClearOthers(w, c.Amount != BringBotsBack); return;
                case DemoCommandKind.FreezeBots: SetFrozen(w, c.Amount != 0); return;
                case DemoCommandKind.RefillHealth: Refill(w); return;
                case DemoCommandKind.ReleaseEnemies: Release(w); return;
            }
        }

        static void RosterStep(World w, double dt) { }

        static void RosterEndStep(World w)
        {
            byte[] settle = w.Demo.Roster.Settle;
            for (int id = 0; id < w.ActorCount; id++)
            {
                if (settle[id] == 0) continue;
                if (w.Actors[id].Alive && w.Actors[id].AirLen > 0) continue;   // still flying: once it lands
                settle[id] = 0;
                if (w.Actors[id].Alive) PushClear(w, id);
            }
        }

        /// <summary>HATCH NOW still works while frozen: the Kaiju gets the one tick it hatches in, then stands still too.</summary>
        static bool RosterHoldsKaiju(World w) => w.Demo.Roster.Frozen && !w.ForceHatch;
        static bool RosterHoldsClock(World w) => w.Demo.Roster.Frozen;
        static bool RosterHoldsRespawn(World w, int id) => w.Demo.Roster.Benched[id] != 0;

        static void RosterBotFrame(World w, int id, InputFrame f)
        {
            RosterDemoState s = w.Demo.Roster;
            if (id == 0) return;   // the player's own fighter, also when a bot plays it
            if (s.Frozen || w.Tick < s.StillUntil[id])
            {
                f.MoveX = 0;
                f.MoveZ = 0;
                f.AimX = double.NaN;   // no aim: it keeps looking where it looked
                f.AimZ = double.NaN;
                f.Interact = false;
                f.StationBuy = 0;
                f.PingKind = 0;
                f.ClassPick = -1;
                BlankButtons(f);
                // Its brain ran all the while it was held and took the standing for being stuck: it starts afresh when let go.
                if (!s.Frozen && w.Tick + 1 >= s.StillUntil[id])
                {
                    w.Actors[id].AiState = AiState.None;
                    ForgetBotPlans(w, id);
                }
                return;
            }
            int entered = s.EnterTick[id];
            if (entered != World.NeverTick && w.Tick - entered < EnterTicks(w)) BlankButtons(f);
        }

        /// <summary>BotFsm.ThinkBot: an added enemy near the player fights him before anything else. Left to the match's own duties
        /// most of the six walked off to gather or to the hill, and in some matches nobody touched the player at all.</summary>
        public static bool GoesForPlayer(World w, int id)
        {
            if (w.Demo == null || !IsSpare(w, id) || w.Actors[id].Team == w.Actors[0].Team) return false;
            Actor p = w.Actors[0];
            if (!p.Alive || p.SpawnProtect > 0) return false;
            double r = Cfg(w).Roster.ChaseRange, dx = w.X[0] - w.X[id], dz = w.Z[0] - w.Z[id];
            return dx * dx + dz * dz <= r * r && BotSteer.FirstBlockedCell(w.Map, w.X[id], w.Z[id], w.X[0], w.Z[0]) < 0;
        }

        /// <summary>BotSteer.SteerBot: the added enemies' first swing at the player comes as soon as one has him in reach.</summary>
        public static bool OpensFight(World w, int id, int target)
        {
            if (w.Demo == null || target != 0 || !IsSpare(w, id) || w.Actors[id].Team == w.Actors[0].Team) return false;
            RosterDemoState s = w.Demo.Roster;
            int from = Math.Max(s.EnterTick[id], s.StillUntil[id]);
            if (w.Tick < from || w.Tick - from > Cfg(w).Roster.OpenSeconds * w.Config.SimHz) return false;
            // One of them opens and the rest keep their own pace: six first swings at once knocked a standing player out in three seconds.
            for (int c = 0; c < ClassIds.All.Count; c++)
            {
                int e = EnemySlot(w, ClassIds.All[c]);
                if (e >= 0 && w.Actors[e].SwingTick >= from) return false;
            }
            return true;
        }

        /// <summary>Damage.ApplyHit: a fighter brought in this very tick. A swing already in the air when it appears passes it by.</summary>
        public static bool JustArrived(World w, int id) =>
            w.Demo != null && w.Demo.Roster.EnterTick[id] != World.NeverTick && w.Tick - w.Demo.Roster.EnterTick[id] <= 1;

        static void BlankButtons(InputFrame f)
        {
            f.Attack = false;
            f.Ability = false;
            f.Terraform = false;
            f.TerraformSwitch = false;
            f.Jump = false;
            f.JumpHeld = false;
            f.Dodge = false;
            f.Cancel = false;
            f.Guard = false;
        }

        static int EnterTicks(World w)
        {
            RosterDemoConfig k = Cfg(w).Roster;
            return (int)JsMath.Round((k.EnterSeconds + k.EnterWaitSeconds) * w.Config.SimHz);
        }

        // ================================================================== class switch

        static void SwitchClass(World w, int id, ClassId cls)
        {
            if (id < 0 || id >= w.ActorCount || (int)cls < 0 || (int)cls >= ClassIds.All.Count) return;
            if (Benched(w, id) || IsSpare(w, id)) return;   // an added enemy stays the class of its button
            Actor a = w.Actors[id];
            if (!a.Alive)
            {
                // Knocked out: back now, as that class, through the game's own respawn at the end of this tick.
                LeaveLoad(w, id);
                ForgetOldClass(w, id);
                a.PendingClass = cls;
                a.RespawnIn = WaitsAnyway(w, id);
                return;
            }
            if (a.Cls == cls) return;
            double share = a.MaxHp > 0 ? a.Hp / a.MaxHp : 1;
            ForgetOldClass(w, id);
            a.Cls = cls;
            a.MaxHp = Stations.MaxHp(w, a.Team, cls);
            a.Hp = a.MaxHp * share;
            if (a.Carry == CarryKind.Corruption && !Roles.MayCorrupt(w, cls))
            {
                a.Carry = CarryKind.None;
                a.CarryAmount = 0;
            }
            if (a.AirLen > 0)
            {
                // The jump was planned for the old body. If its landing does not fit the new one, the game puts a jumper back at
                // the takeoff point; make that the nearest ground that does fit instead, so nobody is thrown back.
                if (!Collide.FootprintClear(w, id, a.AirToX, a.AirToZ) && NearestFit(w, id, a.AirToX, a.AirToZ, out double lx, out double lz))
                {
                    a.AirFromX = lx;
                    a.AirFromZ = lz;
                }
                w.Demo.Roster.Settle[id] = 1;
            }
            else PushClear(w, id);
            World.PushEvent(w, SimEventType.ClassSwitch, id, Respawn.ClassSwitchAccepted, w.X[id], w.Z[id], (int)cls);
        }

        /// <summary>Everything a fighter's old class left on it: the swing, stagger, dodge, shield, cooldowns, dig load and
        /// queued presses. Position, facing, health, a jump in flight and carried biomass stay.</summary>
        static void ForgetOldClass(World w, int id)
        {
            Actor a = w.Actors[id];
            DropCast(w, id);       // a mend or a TNT throw being wound up
            World.ClearSwing(a);   // the swing, the stagger and the push
            a.AttackCd = 0;
            a.AbilityCd = 0;
            a.AbilityActive = 0;
            a.SlowTimer = 0;
            a.GatherProgress = 0;
            a.GatherNodeId = -1;
            a.JumpBuffer = 0;
            a.PendingClass = null;
            a.ClassSwitchCd = 0;
            Delivery.CancelDelivery(a);

            CombatFeelState f = w.Depth.Feel;
            f.BufferTick[id] = CombatFeel.NoTick;
            f.StaggerCount[id] = 0;
            f.StaggerWindowEnd[id] = CombatFeel.NoTick;
            f.ImmuneUntil[id] = CombatFeel.NoTick;
            f.SlowUntil[id] = CombatFeel.NoTick;
            f.SunderUntil[id] = CombatFeel.NoTick;
            f.LockStart[id] = CombatFeel.NoTick;
            f.LockUntil[id] = CombatFeel.NoTick;
            f.LockRun[id] = 0;
            f.ArmourBreakUntil[id] = CombatFeel.NoTick;
            f.FeintLockUntil[id] = CombatFeel.NoTick;
            f.CancelUsed[id] = CombatFeel.NoTick;
            f.LandedSwing[id] = CombatFeel.NoTick;
            f.WoundedUntil[id] = CombatFeel.NoTick;
            f.WhiffRecoverUntil[id] = CombatFeel.NoTick;

            w.Dodges.Start[id] = -1;
            w.Dodges.Ready[id] = w.Tick;
            w.Terraform.Carried[id] = 0;
            w.Terraform.Mode[id] = 0;
            w.Demolitions.TntReadyTick[id] = 0;
            w.Demolitions.BotTnt[id] = 0;
            w.Healer.PurifyReadyTick[id] = 0;
            w.Healer.BotPurify[id] = 0;
            w.Walls.ReadyTick[id] = 0;
            w.Walls.LastWhy[id] = 0;
            w.Walls.BotReq[id] = 0;
        }

        /// <summary>Moves a standing fighter the shortest way to where its body fits. No move when it already does.</summary>
        static void PushClear(World w, int id)
        {
            if (!NearestFit(w, id, w.X[id], w.Z[id], out double x, out double z)) return;
            w.X[id] = JsMath.F32(x);
            w.Z[id] = JsMath.F32(z);
        }

        /// <summary>The nearest point to (x, z) where fighter id's body fits, on this side of any wall when there is one.</summary>
        static bool NearestFit(World w, int id, double x, double z, out double fx, out double fz)
        {
            fx = x;
            fz = z;
            if (Collide.FootprintClear(w, id, x, z)) return true;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int ring = 1; ring <= 40; ring++)
                {
                    double r = ring * 0.1;
                    for (int k = 0; k < 24; k++)
                    {
                        double ang = k * Math.PI / 12;
                        double px = JsMath.F32(x + JsMath.Cos(ang) * r), pz = JsMath.F32(z + JsMath.Sin(ang) * r);
                        if (!Collide.FootprintClear(w, id, px, pz)) continue;
                        if (pass == 0 && !SegmentClear.Clear(w.Map, x, z, px, pz)) continue;
                        fx = px;
                        fz = pz;
                        return true;
                    }
                }
            }
            return false;
        }

        // ================================================================== bring in and take away

        static void SpawnEnemy(World w, ClassId cls, bool still)
        {
            int id = EnemySlot(w, cls);
            if (id < 0 || w.Actors[id].Alive) return;
            double f = w.Actors[0].Facing, d = Cfg(w).Roster.SpawnDistance;
            BringIn(w, id, w.X[0] + JsMath.Cos(f) * d, w.Z[0] + JsMath.Sin(f) * d);
            if (still) w.Demo.Roster.StillUntil[id] = Waiting;
        }

        /// <summary>One row across the player's view, evenly spaced, each class always in the same place in it.</summary>
        static void SpawnAll(World w, bool still)
        {
            RosterDemoConfig k = Cfg(w).Roster;
            double f = w.Actors[0].Facing, cos = JsMath.Cos(f), sin = JsMath.Sin(f);
            int n = ClassIds.All.Count;
            for (int i = 0; i < n; i++)
            {
                int id = EnemySlot(w, ClassIds.All[i]);
                if (id < 0 || w.Actors[id].Alive) continue;
                double side = (i - (n - 1) / 2.0) * k.RowSpacing;
                BringIn(w, id, w.X[0] + cos * k.SpawnDistance - sin * side, w.Z[0] + sin * k.SpawnDistance + cos * side);
                if (still) w.Demo.Roster.StillUntil[id] = Waiting;
            }
        }

        /// <summary>Everyone still waiting gets a last moment to stand; one already let go keeps its own time.</summary>
        static void Release(World w)
        {
            int[] until = w.Demo.Roster.StillUntil;
            int at = w.Tick + (int)JsMath.Round(Cfg(w).Roster.ReleaseSeconds * w.Config.SimHz);
            for (int id = 0; id < until.Length; id++) if (until[id] == Waiting) until[id] = at;
        }

        static void RemoveEnemy(World w, ClassId cls)
        {
            int id = EnemySlot(w, cls);
            if (id >= 0 && !Benched(w, id)) Bench(w, id);
        }

        /// <summary>clear: every fighter but the player and the added enemies goes to the bench. Else those come back at their base.</summary>
        static void ClearOthers(World w, bool clear)
        {
            for (int id = 1; id < w.ActorCount; id++)
            {
                if (IsSpare(w, id) || Benched(w, id) == clear) continue;
                if (clear) { Bench(w, id); continue; }
                w.Demo.Roster.Benched[id] = 0;
                w.Actors[id].RespawnIn = 0;   // the game's own respawn takes it from here, this tick
                ForgetBotPlans(w, id);
            }
        }

        /// <summary>Takes fighter id out of the match: no body, no swing, no load (his biomass stays behind as a pile), no bombs or mines, no thought of it left.</summary>
        static void Bench(World w, int id)
        {
            Actor a = w.Actors[id];
            LeaveLoad(w, id);
            ForgetOldClass(w, id);
            w.Demo.Roster.Benched[id] = 1;
            w.Demo.Roster.EnterTick[id] = World.NeverTick;
            w.Demo.Roster.Settle[id] = 0;
            w.Demo.Roster.StillUntil[id] = 0;
            a.Alive = false;
            a.Hp = 0;
            a.RespawnIn = 0;
            a.StandUp = 0;
            a.SpawnProtect = 0;
            a.Moving = false;
            a.UnsupportedTicks = 0;
            a.Carry = CarryKind.None;
            a.CarryAmount = 0;
            a.CarryMeat = 0;
            a.LostCargo.Kind = CarryKind.None;
            a.LostCargo.Amount = 0;
            a.LastAttacker = -1;
            a.LastCause = DamageCause.None;
            a.AiState = AiState.None;
            Jump.ClearJump(a);
            w.Vx[id] = 0;
            w.Vz[id] = 0;
            w.PrevX[id] = w.X[id];
            w.PrevZ[id] = w.Z[id];
            w.HasAim[id] = 0;
            w.MeatDropped[id] = 1;       // nobody was knocked out: no meat
            w.Depth.WasAlive[id] = 0;    // and no knock-out drop
            w.Depth.PassUnits[id] = 0;
            w.Depth.OrderKind[id] = 0;

            foreach (Mine m in w.Demolitions.Mines) if (m.Active && m.Owner == id) { m.Active = false; m.Armed = false; }
            DropBombs(w, id);
            int piece = w.Builder.CarryPiece[id];
            if (piece >= 0)
            {
                w.Builder.Pieces[piece].Carrier = -1;   // BuiltPieces.PiecesSystem ends a carried piece nobody carries
                w.Builder.CarryPiece[id] = -1;
            }
            Kaiju k = w.Kaiju;
            k.Threat[id] = 0;
            w.KaijuNav.Ignore[id] = 0;
            w.KaijuNav.HitBy[id] = 0;
            if (k.TargetId == id) k.TargetId = -1;
            if (k.MeleeTargetId == id) k.MeleeTargetId = -1;
            ForgetBotPlans(w, id);
        }

        static void DropBombs(World w, int owner)
        {
            foreach (Bomb b in w.Demolitions.Bombs) if (b.Active && b.Owner == owner) { b.Active = false; b.Landed = false; }
        }

        /// <summary>The bot's memory of what it was doing. A benched bot must not keep egg duty: the team reserves that seat for it.</summary>
        static void ForgetBotPlans(World w, int id)
        {
            if (!BotBrain.TryGetBotsState(w, out BotsState st) || st.Epoch != w.Epoch) return;
            st.Role[id] = BotsState.RoleHill;
            st.RoleSince[id] = double.NegativeInfinity;
            st.StateSince[id] = double.NegativeInfinity;
            st.Corrupt[id] = 0;
            st.Target[id] = -1;
            st.TargetNode[id] = -1;
            st.EscortOf[id] = -1;
            st.Supply[id] = 0;
            st.HillSquad[id] = 0;
            st.Job[id] = 0;
            st.Rally[id] = 0;
            st.FightMode[id] = 0;
            st.InReach[id] = 0;
            st.Settled[id] = 0;
            st.AbilityReq[id] = 0;
            st.TaskKind[id] = 0;
            st.PostUntil[id] = 0;
            st.UnstickUntil[id] = 0;
            st.SideUntil[id] = 0;
            st.WantMove[id] = 0;
            st.AnchorX[id] = st.ProgressX[id] = st.JamX[id] = w.X[id];
            st.AnchorZ[id] = st.ProgressZ[id] = st.JamZ[id] = w.Z[id];
            st.AnchorTime[id] = st.ProgressTime[id] = w.Match.Time;
            st.JamTick[id] = w.Tick;
        }

        /// <summary>Stands fighter id up at the clear ground nearest (x, z), looking at the player, with full health.</summary>
        static void BringIn(World w, int id, double x, double z)
        {
            Bench(w, id);   // whatever it was: nothing of it is left
            Actor a = w.Actors[id];
            w.Demo.Roster.Benched[id] = 0;
            w.Demo.Roster.EnterTick[id] = w.Tick;
            a.Kills = 0;
            a.Deaths = 0;
            a.HillSeconds = 0;
            a.MaxHp = Stations.MaxHp(w, a.Team, a.Cls);
            if (!SpawnSpot(w, id, x, z, out double sx, out double sz)) return;   // no room anywhere near: its base, by the game's own respawn
            a.Hp = a.MaxHp;
            a.Alive = true;
            a.StandUp = Cfg(w).Roster.EnterSeconds;
            w.X[id] = w.PrevX[id] = JsMath.F32(sx);
            w.Z[id] = w.PrevZ[id] = JsMath.F32(sz);
            a.Facing = JsMath.Atan2(w.Z[0] - w.Z[id], w.X[0] - w.X[id]);
            w.MeatDropped[id] = 0;
            w.Depth.WasAlive[id] = 1;
            w.Depth.PrevHp[id] = a.Hp;
            ForgetBotPlans(w, id);
            World.PushEvent(w, SimEventType.Respawn, id, -1, w.X[id], w.Z[id], (int)a.Cls);
        }

        /// <summary>
        /// The clear ground nearest (x, z): first open floor with room to the edge, on the player's level and in a straight walk
        /// from them; then less room; then anywhere the body fits.
        /// </summary>
        static bool SpawnSpot(World w, int id, double x, double z, out double sx, out double sz)
        {
            for (int pass = 0; pass < 3; pass++)
            {
                double far = pass == 0 ? 7 : pass == 1 ? 10 : 16;
                for (double r = 0; r <= far; r += 0.5)
                {
                    int n = r == 0 ? 1 : 16;
                    for (int k = 0; k < n; k++)
                    {
                        double ang = k * Math.PI / 8;
                        sx = JsMath.F32(x + JsMath.Cos(ang) * r);
                        sz = JsMath.F32(z + JsMath.Sin(ang) * r);
                        if (GoodSpot(w, id, sx, sz, pass)) return true;
                    }
                }
            }
            sx = x;
            sz = z;
            return false;
        }

        static bool GoodSpot(World w, int id, double x, double z, int pass)
        {
            double r = Collide.ActorRadius(w, id);
            if (!Collide.ActorFits(w, x, z, r)) return false;
            double px = w.X[0], pz = w.Z[0];
            double gap = pass == 0 ? 1.8 : pass == 1 ? 1.4 : 2 * r + 0.05;
            for (int j = 0; j < w.ActorCount; j++)
                if (j != id && w.Actors[j].Alive && Near(w.X[j], w.Z[j], x, z, j == 0 && pass < 2 ? 2.5 : gap)) return false;
            if (Near(w.Kaiju.X, w.Kaiju.Z, x, z, w.Config.Kaiju.Radius + r + 0.5)) return false;
            if (pass == 2) return true;

            foreach (Mine m in w.Demolitions.Mines)
                if (m.Active && m.Team != w.Actors[id].Team && Near(m.Cx + 0.5, m.Cz + 0.5, x, z, 1.5)) return false;
            if (!Open(w, x, z, r + (pass == 0 ? 0.8 : 0.3))) return false;
            if (pass == 1) return SegmentClear.Clear(w.Map, px, pz, x, z);
            if (w.Map.Lift != null && TerrainHeight.LevelAt(w.Map, x, z, r) != TerrainHeight.LevelAt(w.Map, px, pz, Collide.ActorRadius(w, 0))) return false;
            double dx = x - px, dz = z - pz;
            int steps = 1 + (int)(Math.Sqrt(dx * dx + dz * dz) * 4);
            for (int i = 1; i <= steps; i++)
                if (!MapGrid.IsWalkable(w.Map, JsMath.FloorToInt(px + dx * i / steps), JsMath.FloorToInt(pz + dz * i / steps))) return false;
            return true;
        }

        static bool Near(double ax, double az, double bx, double bz, double d) => (ax - bx) * (ax - bx) + (az - bz) * (az - bz) < d * d;

        /// <summary>Every cell of the square of half side half around (x, z) can be walked on.</summary>
        static bool Open(World w, double x, double z, double half)
        {
            int x1 = JsMath.FloorToInt(x + half), z1 = JsMath.FloorToInt(z + half);
            for (int cz = JsMath.FloorToInt(z - half); cz <= z1; cz++)
                for (int cx = JsMath.FloorToInt(x - half); cx <= x1; cx++)
                    if (!MapGrid.IsWalkable(w.Map, cx, cz)) return false;
            return true;
        }

        // ================================================================== freeze

        static void SetFrozen(World w, bool on)
        {
            RosterDemoState s = w.Demo.Roster;
            if (s.Frozen == on) return;
            s.Frozen = on;
            if (!on) return;
            for (int id = 1; id < w.ActorCount; id++)
            {
                Actor a = w.Actors[id];
                if (!a.Alive) continue;
                DropCast(w, id);   // nor does a mend being wound up heal anybody
                // The swing in flight never lands. A push in progress stays: a hit fighter still slides.
                if (a.SwingPending)
                {
                    a.SwingPending = false;
                    World.PushEvent(w, SimEventType.AttackCancel, id, -1, w.X[id], w.Z[id], 0);
                }
                a.SwingTick = World.NeverTick;
                a.SwingWindup = 0;
                a.SwingRecovery = 0;
                a.JumpBuffer = 0;
                w.Depth.Feel.BufferTick[id] = CombatFeel.NoTick;
                w.Demolitions.BotTnt[id] = 0;
                w.Healer.BotPurify[id] = 0;
                w.Walls.BotReq[id] = 0;
                DropBombs(w, id);   // nor does a bundle already thrown
            }
        }

        // ================================================================== health

        static void Refill(World w)
        {
            FillHealth(w, 0);
            for (int k = 0; k < ClassIds.All.Count; k++)
            {
                int id = EnemySlot(w, ClassIds.All[k]);
                if (id < 0 || Benched(w, id)) continue;
                if (w.Actors[id].Alive) FillHealth(w, id);
                else
                {
                    int kills = w.Actors[id].Kills, deaths = w.Actors[id].Deaths;
                    BringIn(w, id, w.X[id], w.Z[id]);   // up again where it fell
                    w.Actors[id].Kills = kills;
                    w.Actors[id].Deaths = deaths;
                }
            }
        }

        static void FillHealth(World w, int id)
        {
            Actor a = w.Actors[id];
            if (!a.Alive)
            {
                a.RespawnIn = 0;   // back now, at the end of this tick, through the game's own respawn
                return;
            }
            double gain = a.MaxHp - a.Hp;
            a.Hp = a.MaxHp;
            w.Depth.Feel.WoundedUntil[id] = CombatFeel.NoTick;
            World.PushEvent(w, SimEventType.HealLanded, id, id, w.X[id], w.Z[id], gain);
        }
    }
}
