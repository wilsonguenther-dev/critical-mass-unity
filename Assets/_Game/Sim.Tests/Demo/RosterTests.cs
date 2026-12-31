using System;
using System.Collections.Generic;
using CriticalMass.Net;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>Lane 1: the instant class switch, bringing enemies in and taking them away, the freeze, the health refill.</summary>
    public sealed class RosterTests
    {
        const int Hz = 30;
        static readonly IReadOnlyList<ClassId> All = ClassIds.All;

        // ------------------------------------------------------------------ helpers

        static void Do(World w, DemoCommandKind kind, ClassId cls = ClassId.Warrior, int amount = 0, int actor = 0)
        {
            Assert.IsTrue(DemoHooks.Queue(w, new DemoCommand(kind, amount, cls, actor)));
            DemoKit.Run(w, 1, DemoKit.Still());
        }

        /// <summary>A sandbox with nobody in it but the player.</summary>
        static World Empty(int seed = 4242, ClassId cls = ClassId.Warrior)
        {
            World w = DemoKit.Sandbox(seed, cls);
            Do(w, DemoCommandKind.ClearOtherBots);
            return w;
        }

        static void Put(World w, int id, double x, double z)
        {
            w.X[id] = w.PrevX[id] = JsMath.F32(x);
            w.Z[id] = w.PrevZ[id] = JsMath.F32(z);
            w.Vx[id] = w.Vz[id] = 0;
        }

        static int Living(World w, TeamId team)
        {
            int n = 0;
            for (int i = 0; i < w.ActorCount; i++) if (w.Actors[i].Alive && w.Actors[i].Team == team) n++;
            return n;
        }

        static TeamId Enemy(World w) => World.OtherTeam(w.Opts.HumanTeam);

        static bool Fits(World w, int id) => Collide.FootprintClear(w, id, w.X[id], w.Z[id]);

        /// <summary>The bridge cell centre where the widest body fits that is nearest the hill, on a diagonal deck or a straight one.</summary>
        static bool BridgePoint(World w, bool diagonal, out double x, out double z)
        {
            double best = double.PositiveInfinity;
            x = z = 0;
            for (int cz = 0; cz < w.Map.Height; cz++)
                for (int cx = 0; cx < w.Map.Width; cx++)
                {
                    if (w.Map.Cells[cz * w.Map.Width + cx] != Cell.Bridge) continue;
                    double px = cx + 0.5, pz = cz + 0.5;
                    if (!Collide.ActorFits(w, px, pz, 0.45) || Collide.DeckSpanAt(w, px, pz, 0.45) != null != diagonal) continue;
                    double dx = px - w.Map.Hill.X, dz = pz - w.Map.Hill.Z, d = dx * dx + dz * dz;
                    if (d < best) { best = d; x = px; z = pz; }
                }
            return best < double.PositiveInfinity;
        }

        /// <summary>A floor point where the slimmest body fits and the widest does not: flat against a wall or an edge.</summary>
        static void TightPoint(World w, out double x, out double z)
        {
            for (int cz = 2; cz < w.Map.Height - 2; cz++)
                for (int cx = 2; cx < w.Map.Width - 2; cx++)
                {
                    x = cx + 0.41;
                    z = cz + 0.5;
                    if (Collide.ActorFits(w, x, z, 0.4) && !Collide.ActorFits(w, x, z, 0.45)) return;
                }
            throw new InvalidOperationException("no tight point on this map");
        }

        static List<(string name, double x, double z)> Points(World w)
        {
            var p = new List<(string, double, double)>();
            PadDef pad = w.Map.Pads[(int)w.Opts.HumanTeam];
            p.Add(("own base", pad.X, pad.Z));
            p.Add(("hill", w.Map.Hill.X, w.Map.Hill.Z));
            Assert.IsTrue(BridgePoint(w, true, out double bx, out double bz) | BridgePoint(w, false, out double sx, out double sz), "the map has bridges");
            if (BridgePoint(w, true, out bx, out bz)) p.Add(("diagonal bridge", bx, bz));
            if (BridgePoint(w, false, out sx, out sz)) p.Add(("bridge", sx, sz));
            TightPoint(w, out double tx, out double tz);
            p.Add(("against a wall", tx, tz));
            PadDef foe = w.Map.Pads[1 - (int)w.Opts.HumanTeam];
            p.Add(("enemy base", foe.X, foe.Z));
            Assert.GreaterOrEqual(p.Count, 5);
            return p;
        }

        /// <summary>Nothing of the old class is on fighter id.</summary>
        static void AssertClean(World w, int id, ClassId cls, string at)
        {
            Actor a = w.Actors[id];
            Assert.IsTrue(a.Alive, at);
            Assert.AreEqual(cls, a.Cls, at);
            Assert.AreEqual(Stations.MaxHp(w, a.Team, cls), a.MaxHp, at);
            Assert.IsFalse(a.SwingPending, at + ": swing");
            Assert.AreEqual(World.NeverTick, a.SwingTick, at + ": swing");
            Assert.AreEqual(0, a.HitStunTicks, at + ": stagger");
            Assert.AreEqual(0, a.AttackCd, at + ": attack wait");
            Assert.AreEqual(0, a.AbilityCd, at + ": ability wait");
            Assert.AreEqual(0, a.AbilityActive, at + ": shield");
            Assert.IsNull(a.PendingClass, at);
            Assert.IsFalse(Dodge.Active(w, id), at + ": dodge");
            Assert.AreEqual(0, w.Terraform.Carried[id], at + ": dig load");
            Assert.LessOrEqual(w.Demolitions.TntReadyTick[id], w.Tick, at + ": TNT wait");
            Assert.IsTrue(Combat.AttackReady(w, id), at + ": ready to swing");
        }

        /// <summary>Puts the marks of a busy fight on fighter id.</summary>
        static void Dirty(World w, int id)
        {
            Actor a = w.Actors[id];
            a.AttackCd = 1;
            a.AbilityCd = 9;
            a.AbilityActive = 2;
            a.HitStunTicks = a.HitStunLen = 9;
            w.Terraform.Carried[id] = 1;
            w.Demolitions.TntReadyTick[id] = w.Tick + 200;
            w.Depth.Feel.BufferTick[id] = w.Tick;
        }

        // ------------------------------------------------------------------ item 2: class switch

        [Test]
        public void EveryClassPairSwitchesAtOnceAnywhereStandingOrMidSwing()
        {
            int checkedPairs = 0;
            foreach (ClassId from in All)
            {
                World w = Empty(cls: from);
                foreach ((string name, double x, double z) in Points(w))
                    foreach (bool swinging in new[] { false, true })
                        foreach (ClassId to in All)
                        {
                            string at = $"{from} to {to}, {name}, {(swinging ? "mid-swing" : "standing")}";
                            Put(w, 0, x, z);
                            Do(w, DemoCommandKind.SwitchClass, from);
                            Put(w, 0, x, z);
                            Actor a = w.Actors[0];
                            a.StandUp = 0;
                            a.Hp = a.MaxHp * 0.5;
                            a.Carry = CarryKind.Biomass;
                            a.CarryAmount = 2;
                            if (swinging)
                            {
                                InputFrame hit = DemoKit.Still();
                                hit.Attack = true;
                                a.AttackCd = 0;
                                w.Demolitions.TntReadyTick[0] = w.Tick + 200;
                                DemoKit.Run(w, 2, hit);
                                Assert.IsTrue(a.SwingPending, at + ": the test really is mid-swing");
                            }
                            if (from != to) Dirty(w, 0);
                            double facing = a.Facing;
                            Do(w, DemoCommandKind.SwitchClass, to);
                            if (from == to) { Assert.AreEqual(to, a.Cls); continue; }
                            AssertClean(w, 0, to, at);
                            Assert.AreEqual(0.5, a.Hp / a.MaxHp, 0.06, at + ": the same share of health (the base heals a little)");
                            Assert.AreEqual(CarryKind.Biomass, a.Carry, at);
                            Assert.AreEqual(2, a.CarryAmount, at);
                            Assert.AreEqual(facing, a.Facing, 1e-9, at);
                            Assert.IsTrue(Fits(w, 0), at + ": not inside a wall");
                            Assert.Less(Math.Abs(w.X[0] - x) + Math.Abs(w.Z[0] - z), 0.5, at + ": the same spot");
                            checkedPairs++;
                        }
            }
            Assert.GreaterOrEqual(checkedPairs, 30 * 5 * 2);
        }

        [Test]
        public void EveryClassPairSwitchesInTheAirAndLandsOnGround()
        {
            foreach (ClassId from in All)
            {
                World w = Empty(cls: from);
                foreach ((string name, double x, double z) in Points(w))
                    foreach (ClassId to in All)
                    {
                        string at = $"{from} to {to}, in the air from {name}";
                        Put(w, 0, x, z);
                        Do(w, DemoCommandKind.SwitchClass, from);
                        DemoKit.Run(w, 25, DemoKit.Still());
                        Put(w, 0, x, z);
                        InputFrame jump = DemoKit.Still();
                        jump.MoveX = 1;
                        DemoKit.Run(w, 4, jump);
                        jump.Jump = true;
                        DemoKit.Run(w, 1, jump);
                        jump.Jump = false;
                        for (int k = 0; k < 40 && w.Actors[0].AirLen == 0; k++) DemoKit.Run(w, 1, jump);
                        if (w.Actors[0].AirLen == 0) continue;   // the game refuses a jump with nowhere to land
                        DemoKit.Run(w, 2, jump);
                        Assert.Greater(w.Actors[0].AirLen, 0, at + ": the test really is in the air");
                        double px = w.X[0], pz = w.Z[0];
                        Do(w, DemoCommandKind.SwitchClass, to);
                        AssertCleanInAir(w, to, at);
                        for (int k = 0; k < 40; k++)
                        {
                            DemoKit.Run(w, 1, DemoKit.Still());
                            double step = Math.Abs(w.X[0] - px) + Math.Abs(w.Z[0] - pz);
                            Assert.Less(step, 1.2, at + ": no jump back across the map");
                            px = w.X[0];
                            pz = w.Z[0];
                        }
                        Assert.AreEqual(0, w.Actors[0].AirLen, at);
                        Assert.IsTrue(Fits(w, 0), at + ": lands where the new body fits");
                    }
            }
        }

        static void AssertCleanInAir(World w, ClassId to, string at)
        {
            Assert.AreEqual(to, w.Actors[0].Cls, at);
            Assert.IsTrue(w.Actors[0].Alive, at);
            Assert.IsFalse(w.Actors[0].SwingPending, at);
        }

        [Test]
        public void EveryClassPairWhileKnockedOutComesBackAtOnceAsTheNewClass()
        {
            foreach (ClassId from in All)
                foreach (ClassId to in All)
                {
                    World w = Empty(cls: from);
                    w.Actors[0].SpawnProtect = 0;
                    Put(w, 0, w.Map.Hill.X, w.Map.Hill.Z);
                    Damage.ApplyDamage(w, 0, 9999, -1, w.X[0], w.Z[0]);
                    Assert.IsFalse(w.Actors[0].Alive);
                    DemoKit.Run(w, 5, DemoKit.Still());
                    Dirty(w, 0);
                    Do(w, DemoCommandKind.SwitchClass, to);
                    Actor a = w.Actors[0];
                    Assert.IsTrue(a.Alive, $"{from} to {to}: back on the next tick");
                    Assert.AreEqual(to, a.Cls);
                    Assert.AreEqual(a.MaxHp, a.Hp);
                    Assert.AreEqual(0, a.AbilityCd);
                    Assert.IsNull(a.PendingClass);
                    Assert.IsTrue(Fits(w, 0));
                }
        }

        [Test]
        public void AHealerDropsCorruptionAndKeepsNothingElseBack()
        {
            World w = Empty();
            w.Actors[0].Carry = CarryKind.Corruption;
            w.Actors[0].CarryAmount = 1;
            Do(w, DemoCommandKind.SwitchClass, ClassId.Miner);
            Assert.AreEqual(CarryKind.Corruption, w.Actors[0].Carry, "a Miner may carry it");
            Do(w, DemoCommandKind.SwitchClass, ClassId.Healer);
            Assert.AreEqual(CarryKind.None, w.Actors[0].Carry);
            Assert.AreEqual(0, w.Actors[0].CarryAmount);
        }

        [Test]
        public void SwitchingThroughAllSixInABrawlNeverBreaksTheFight()
        {
            for (int seed = 1; seed <= 4; seed++)
            {
                World w = DemoKit.Sandbox(seed);
                Do(w, DemoCommandKind.SpawnAllEnemies);
                for (int k = 0; k < 60 * Hz / 10; k++)
                {
                    DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.SwitchClass, 0, All[k % 6]));
                    DemoKit.Run(w, 10, null, x =>
                    {
                        for (int i = 0; i < x.ActorCount; i++)
                        {
                            Actor a = x.Actors[i];
                            Assert.IsTrue(double.IsFinite(x.X[i]) && double.IsFinite(x.Z[i]) && double.IsFinite(a.Hp));
                            Assert.LessOrEqual(a.Hp, a.MaxHp + 1e-9);
                        }
                    });
                    if (w.Actors[0].Alive) Assert.AreEqual(All[k % 6], w.Actors[0].Cls);
                }
            }
        }

        // ------------------------------------------------------------------ item 3: bring in and take away

        [Test]
        public void AFreshSandboxIsFiveASideWithEverySpareBenched()
        {
            foreach (ClassId cls in All)
            {
                World w = DemoKit.Sandbox(7, cls);
                Assert.AreEqual(22, w.ActorCount);
                Assert.AreEqual(5, Living(w, TeamId.Azure));
                Assert.AreEqual(5, Living(w, TeamId.Crimson));
                // the same five a side, in the same places, as a match without spare slots
                var cfg = GameConfig.CreateDefault();
                cfg.Depth.Demo.Roster.SpareSlotsPerTeam = 0;
                DemoRules.ApplySandbox(cfg);
                World plain = World.CreateWorld(new WorldOptions
                {
                    Seed = 7, TeamSize = DemoRules.TeamSize(cfg), HumanTeam = TeamId.Azure, HumanClass = cls, Config = cfg, BotDifficulty = BotDifficulty.Easy,
                });
                Assert.AreEqual(10, plain.ActorCount);
                Assert.AreEqual(plain.Kaiju.MaxHp, w.Kaiju.MaxHp, "the bench does not make the Kaiju tougher");
                Assert.AreEqual(plain.Kaiju.Hp, w.Kaiju.Hp);
                for (int i = 0; i < 10; i++)
                {
                    int id = i < 5 ? i : 11 + i - 5;
                    Assert.AreEqual(plain.Actors[i].Cls, w.Actors[id].Cls, $"fighter {i}");
                    Assert.AreEqual(plain.Actors[i].MaxHp, w.Actors[id].MaxHp);
                    Assert.AreEqual(plain.X[i], w.X[id]);
                    Assert.AreEqual(plain.Z[i], w.Z[id]);
                }
                foreach (ClassId c in All)
                {
                    int id = DemoHooks.EnemySlot(w, c);
                    Assert.AreEqual(c, w.Actors[id].Cls);
                    Assert.AreEqual(Enemy(w), w.Actors[id].Team);
                    Assert.IsTrue(DemoHooks.Benched(w, id));
                }
            }
        }

        [Test]
        public void TheBenchNeverTakesPartOnEitherSide()
        {
            World w = DemoKit.Sandbox(3);
            int head = 0;
            DemoKit.Run(w, 150 * Hz, null, x =>
            {
                for (int id = 0; id < x.ActorCount; id++)
                {
                    if (!DemoHooks.IsSpare(x, id)) continue;
                    Actor a = x.Actors[id];
                    if (a.Alive || a.Hp != 0 || a.Deaths != 0 || a.CarryAmount != 0 || !DemoHooks.Benched(x, id)) Assert.Fail($"tick {x.Tick}: spare {id} woke up");
                }
                for (; head < x.EventHead; head++)
                {
                    SimEvent e = x.Events[head % x.Events.Length];
                    bool aboutFighter = e.Type == SimEventType.Hit || e.Type == SimEventType.Death || e.Type == SimEventType.Respawn || e.Type == SimEventType.AttackStart || e.Type == SimEventType.MeatPop;
                    if (aboutFighter && DemoHooks.IsSpare(x, e.A)) Assert.Fail($"{e.Type} about the benched fighter {e.A}");
                }
            });
            foreach (LooseOrb o in w.Orbs) Assert.IsFalse(o.Active && DemoHooks.IsSpare(w, o.Source), "no meat from the bench");
        }

        [Test]
        public void EachEnemyClassComesInOnceAndGoesAwayFiftyTimes()
        {
            World w = DemoKit.Sandbox(11);
            foreach (ClassId c in All)
            {
                int id = DemoHooks.EnemySlot(w, c);
                for (int k = 0; k < 50; k++)
                {
                    int before = Living(w, Enemy(w));
                    Do(w, DemoCommandKind.SpawnEnemy, c);
                    int after = 0;
                    for (int i = 0; i < w.ActorCount; i++) if (DemoHooks.IsSpare(w, i) && w.Actors[i].Alive) after++;
                    Assert.AreEqual(1, after, $"{c} round {k}: one, and only that one");
                    Assert.LessOrEqual(Living(w, Enemy(w)), before + 1 + 5);
                    Assert.IsTrue(w.Actors[id].Alive);
                    Assert.AreEqual(c, w.Actors[id].Cls);
                    Assert.AreEqual(w.Actors[id].MaxHp, w.Actors[id].Hp);
                    Assert.IsTrue(Fits(w, id), $"{c} round {k}: on ground");
                    DemoKit.Run(w, k * 3 % 70, DemoKit.Still());
                    Do(w, DemoCommandKind.RemoveEnemy, c);
                    AssertGone(w, id, $"{c} round {k}");
                }
            }
        }

        static void AssertGone(World w, int id, string at)
        {
            Actor a = w.Actors[id];
            Assert.IsTrue(DemoHooks.Benched(w, id), at);
            Assert.IsFalse(a.Alive, at);
            Assert.IsFalse(a.SwingPending, at + ": swing");
            Assert.AreEqual(0, a.CarryAmount, at + ": load");
            Assert.AreEqual(0, a.AirLen, at + ": jump");
            foreach (Mine m in w.Demolitions.Mines) Assert.IsFalse(m.Active && m.Owner == id, at + ": mine");
            foreach (Bomb b in w.Demolitions.Bombs) Assert.IsFalse(b.Active && b.Owner == id, at + ": bomb");
            Assert.AreNotEqual(id, w.Kaiju.TargetId, at);
            Assert.IsTrue(BotBrain.TryGetBotsState(w, out BotsState st));
            Assert.AreEqual(BotsState.RoleHill, st.Role[id], at + ": holds no egg duty");
            Assert.AreEqual(0, BotDirector.DeadKaijuDuty(w, st, a.Team) - DeadFeeders(w, st, a.Team), at);
        }

        static int DeadFeeders(World w, BotsState st, TeamId team)
        {
            int n = 0;
            for (int i = 0; i < w.ActorCount; i++)
                if (!DemoHooks.IsSpare(w, i) && w.Actors[i].Team == team && !w.Actors[i].Alive && st.Role[i] == BotsState.RoleKaiju) n++;
            return n;
        }

        [Test]
        public void RemovalMidSwingInTheAirKnockedOutAndOnABridgeLeavesNothing()
        {
            foreach (ClassId c in All)
            {
                World w = Empty(5);
                int id = DemoHooks.EnemySlot(w, c);
                Assert.IsTrue(BridgePoint(w, true, out double bx, out double bz) || BridgePoint(w, false, out bx, out bz));
                for (int how = 0; how < 4; how++)
                {
                    string at = $"{c}, case {how}";
                    Put(w, 0, w.Map.Hill.X, w.Map.Hill.Z);
                    w.Actors[0].Hp = w.Actors[0].MaxHp;
                    Do(w, DemoCommandKind.SpawnEnemy, c);
                    DemoKit.Run(w, 60, DemoKit.Still());
                    Actor a = w.Actors[id];
                    if (how == 0)
                    {
                        a.SwingTick = w.Tick;
                        a.SwingWindup = 12;
                        a.SwingPending = true;
                        Put(w, id, w.X[0] + 1, w.Z[0]);
                    }
                    if (how == 1)
                    {
                        a.AirLen = 15;
                        a.AirTick = 3;
                        a.AirFromX = a.AirToX = w.X[id];
                        a.AirFromZ = a.AirToZ = w.Z[id];
                    }
                    if (how == 2) Damage.ApplyDamage(w, id, 9999, 0, w.X[0], w.Z[0]);
                    if (how == 3) Put(w, id, bx, bz);
                    double hp = w.Actors[0].Hp;
                    int orbs = ActiveOrbs(w), head = w.EventHead;
                    Do(w, DemoCommandKind.RemoveEnemy, c);
                    AssertGone(w, id, at);
                    DemoKit.Run(w, 20 * Hz, DemoKit.Still());
                    AssertGone(w, id, at + " 20 s later");
                    Assert.GreaterOrEqual(w.Actors[0].Hp, hp, at + ": its swing never landed");
                    Assert.LessOrEqual(ActiveOrbs(w), orbs, at + ": no meat appears where it stood");
                    for (int e = head; e < w.EventHead; e++)
                        Assert.IsFalse(w.Events[e % w.Events.Length].Type == SimEventType.Death && w.Events[e % w.Events.Length].A == id, at + ": not announced as a knock-out");
                }
            }
        }

        static int ActiveOrbs(World w)
        {
            int n = 0;
            foreach (LooseOrb o in w.Orbs) if (o.Active) n++;
            return n;
        }

        [Test]
        public void ANewEnemyArrivesAFewStepsAheadOnOpenGroundAndWaitsBeforeItFights()
        {
            World w = Empty(9);
            foreach ((string name, double x, double z) in Points(w))
                foreach (ClassId c in All)
                {
                    string at = $"{c} at {name}";
                    Put(w, 0, x, z);
                    w.Actors[0].StandUp = 0;
                    w.Actors[0].Hp = w.Actors[0].MaxHp;
                    Do(w, DemoCommandKind.SpawnEnemy, c);
                    int id = DemoHooks.EnemySlot(w, c);
                    double d = Math.Sqrt((w.X[id] - w.X[0]) * (w.X[id] - w.X[0]) + (w.Z[id] - w.Z[0]) * (w.Z[id] - w.Z[0]));
                    Assert.That(d, Is.InRange(1.8, 14.0), at + ": near, not on top of you");
                    Assert.IsTrue(Fits(w, id), at);
                    double r = Collide.ActorRadius(w, id) + 0.25;
                    foreach (double sx in new[] { -r, r })
                        foreach (double sz in new[] { -r, r })
                            Assert.IsTrue(MapGrid.IsWalkable(w.Map, JsMath.FloorToInt(w.X[id] + sx), JsMath.FloorToInt(w.Z[id] + sz)), at + ": not on an edge");
                    Assert.Greater(w.Actors[id].StandUp, 0, at + ": it gets up first");
                    int head = w.EventHead, quiet = 0;
                    for (; quiet < 44; quiet++)
                    {
                        DemoKit.Run(w, 1, DemoKit.Still());
                        for (; head < w.EventHead; head++)
                        {
                            SimEvent e = w.Events[head % w.Events.Length];
                            Assert.IsFalse(e.Type == SimEventType.AttackStart && e.A == id, at + $": attacked after {quiet} ticks");
                        }
                    }
                    Do(w, DemoCommandKind.RemoveEnemy, c);
                }
        }

        [Test]
        public void SixAddedWithThePanelOpenDoNothingUntilTwoSecondsAfterItCloses()
        {
            foreach (int seed in new[] { 9, 31, 4242 })
            {
                World w = Empty(seed);
                double hp = w.Actors[0].Hp;
                Do(w, DemoCommandKind.SpawnAllEnemies, amount: DemoHooks.StandStill);
                var x = new double[w.ActorCount];
                var z = new double[w.ActorCount];
                DemoKit.Run(w, 1, DemoKit.Still());
                foreach (ClassId c in All)
                {
                    int id = DemoHooks.EnemySlot(w, c);
                    Assert.IsTrue(DemoHooks.StandsStill(w, id), c.ToString());
                    x[id] = w.X[id];
                    z[id] = w.Z[id];
                }

                int head = w.EventHead;
                void Quiet(string when)
                {
                    for (; head < w.EventHead; head++)
                        Assert.AreNotEqual(SimEventType.AttackStart, w.Events[head % w.Events.Length].Type, when);
                    foreach (ClassId c in All)
                    {
                        int id = DemoHooks.EnemySlot(w, c);
                        Assert.AreEqual(x[id], w.X[id], 1e-3, $"{when}: {c} moved");
                        Assert.AreEqual(z[id], w.Z[id], 1e-3, $"{when}: {c} moved");
                    }
                    Assert.AreEqual(hp, w.Actors[0].Hp, when);
                }
                DemoKit.Run(w, 10 * Hz, DemoKit.Still(), _ => Quiet("panel open"));
                Do(w, DemoCommandKind.ReleaseEnemies);
                DemoKit.Run(w, 2 * Hz - 2, DemoKit.Still(), _ => Quiet("just closed"));
                DemoKit.Run(w, 2, DemoKit.Still());
                foreach (ClassId c in All) Assert.IsFalse(DemoHooks.StandsStill(w, DemoHooks.EnemySlot(w, c)), "two seconds are over");
                DemoKit.Run(w, 5 * Hz, DemoKit.Still());
                foreach (ClassId c in All)
                {
                    int id = DemoHooks.EnemySlot(w, c);
                    Assert.Greater(Math.Abs(w.X[id] - x[id]) + Math.Abs(w.Z[id] - z[id]), 0.5, $"{c} is playing again (seed {seed})");
                }
            }
        }

        /// <summary>The board is shut on six added enemies, or on one, and the player just stands there: he is in a fight within
        /// seconds, at his base and out in the field. They used to walk off to the bushes and the hill.</summary>
        [Test]
        public void AddedEnemiesComeForThePlayerWithinSecondsOfClosingTheBoard()
        {
            for (int seed = 1; seed <= 12; seed++)
                foreach (bool six in new[] { true, false })
                    foreach (bool hill in new[] { false, true })
                    {
                        World w = Empty(seed);
                        if (hill) Put(w, 0, w.Map.Hill.X, w.Map.Hill.Z);
                        Do(w, six ? DemoCommandKind.SpawnAllEnemies : DemoCommandKind.SpawnEnemy, ClassId.Warrior, DemoHooks.StandStill);
                        DemoKit.Run(w, 5 * Hz, DemoKit.Still());
                        Do(w, DemoCommandKind.ReleaseEnemies);
                        int from = w.Tick, swing = -1, hurt = -1;
                        double hp = w.Actors[0].Hp;
                        DemoKit.Run(w, 10 * Hz, DemoKit.Still(), v =>
                        {
                            for (int id = 1; id < v.ActorCount && swing < 0; id++) if (v.Actors[id].Alive && v.Actors[id].SwingTick >= from) swing = v.Tick - from;
                            if (hurt < 0 && v.Actors[0].Hp < hp) hurt = v.Tick - from;
                            hp = v.Actors[0].Hp;
                        });
                        string at = $"seed {seed}, {(six ? "six" : "one")}, {(hill ? "hill" : "base")}";
                        Assert.That(swing, Is.InRange(2 * Hz, 6 * Hz), at + ": the first swing");   // two seconds of grace, then at once
                        if (six) Assert.That(hurt, Is.InRange(2 * Hz, 7 * Hz), at + ": the first wound");
                    }
        }

        [Test]
        public void AnAddedEnemyFarFromThePlayerPlaysTheMatch()
        {
            World w = Empty(3);
            w.Actors[0].SpawnProtect = 0;
            Do(w, DemoCommandKind.SpawnEnemy, ClassId.Miner);
            int id = DemoHooks.EnemySlot(w, ClassId.Miner);
            Assert.IsTrue(DemoHooks.GoesForPlayer(w, id));
            Put(w, id, w.Map.Hill.X, w.Map.Hill.Z);
            Assert.IsFalse(DemoHooks.GoesForPlayer(w, id), "half the map away");
            World n = DemoKit.Normal(3);
            for (int i = 0; i < n.ActorCount; i++) Assert.IsFalse(DemoHooks.GoesForPlayer(n, i) || DemoHooks.OpensFight(n, i, 0), "a normal match knows no added enemy");
        }

        [Test]
        public void ClosingThePanelAgainDoesNotStopAnEnemyThatIsAlreadyMoving()
        {
            World w = Empty(9);
            int first = DemoHooks.EnemySlot(w, ClassId.Miner), second = DemoHooks.EnemySlot(w, ClassId.Farmer);
            Do(w, DemoCommandKind.SpawnEnemy, ClassId.Miner, DemoHooks.StandStill);
            Do(w, DemoCommandKind.ReleaseEnemies);
            DemoKit.Run(w, 2 * Hz, DemoKit.Still());
            Assert.IsFalse(DemoHooks.StandsStill(w, first));
            Do(w, DemoCommandKind.SpawnEnemy, ClassId.Farmer, DemoHooks.StandStill);
            Do(w, DemoCommandKind.ReleaseEnemies);
            Assert.IsFalse(DemoHooks.StandsStill(w, first));
            Assert.IsTrue(DemoHooks.StandsStill(w, second));
            Do(w, DemoCommandKind.RemoveEnemy, ClassId.Farmer);
            Do(w, DemoCommandKind.SpawnEnemy, ClassId.Farmer);
            Assert.IsFalse(DemoHooks.StandsStill(w, second), "taken away and brought in the plain way: no old wait is left on it");
        }

        [Test]
        public void AddAllSixIsASpacedRowAndRemoveAllEmptiesIt()
        {
            World w = Empty(2);
            foreach ((string name, double x, double z) in Points(w))
            {
                Put(w, 0, x, z);
                w.Actors[0].Hp = w.Actors[0].MaxHp;
                Do(w, DemoCommandKind.SpawnAllEnemies);
                Assert.AreEqual(6, Living(w, Enemy(w)), name);
                for (int i = 0; i < 6; i++)
                    for (int j = i + 1; j < 6; j++)
                    {
                        int p = DemoHooks.EnemySlot(w, All[i]), q = DemoHooks.EnemySlot(w, All[j]);
                        double dx = w.X[p] - w.X[q], dz = w.Z[p] - w.Z[q];
                        Assert.Greater(Math.Sqrt(dx * dx + dz * dz), 0.9, $"{name}: {All[i]} and {All[j]} do not overlap");
                    }
                Do(w, DemoCommandKind.RemoveAllEnemies);
                Assert.AreEqual(0, Living(w, Enemy(w)), name);
            }
            // on open ground it is a real row
            Put(w, 0, w.Map.Hill.X, w.Map.Hill.Z);
            Do(w, DemoCommandKind.SpawnAllEnemies);
            double nearest = double.PositiveInfinity;
            for (int i = 0; i < 6; i++)
                for (int j = i + 1; j < 6; j++)
                {
                    int p = DemoHooks.EnemySlot(w, All[i]), q = DemoHooks.EnemySlot(w, All[j]);
                    nearest = Math.Min(nearest, Math.Sqrt((w.X[p] - w.X[q]) * (w.X[p] - w.X[q]) + (w.Z[p] - w.Z[q]) * (w.Z[p] - w.Z[q])));
                }
            Assert.Greater(nearest, 1.7, "spaced");
        }

        [Test]
        public void AddedEnemiesFightAndComeBackAfterAKnockOut()
        {
            World w = Empty(8);
            Put(w, 0, w.Map.Hill.X, w.Map.Hill.Z);
            Do(w, DemoCommandKind.SpawnAllEnemies);
            int head = w.EventHead, hits = 0;
            DemoKit.Run(w, 20 * Hz, DemoKit.Still(), x => { for (; head < x.EventHead; head++) if (x.Events[head % x.Events.Length].Type == SimEventType.Hit) hits++; });
            Assert.Greater(hits, 0, "they come for the player");
            int id = DemoHooks.EnemySlot(w, ClassId.Miner);
            w.Actors[id].SpawnProtect = 0;
            Damage.ApplyDamage(w, id, 9999, 0, w.X[0], w.Z[0]);
            Assert.IsFalse(w.Actors[id].Alive);
            Assert.IsTrue(DemoHooks.EnemyIn(w, ClassId.Miner), "knocked out is not taken away");
            DemoKit.Run(w, 15 * Hz, DemoKit.Still());
            Assert.IsTrue(w.Actors[id].Alive, "it respawns like anybody else");
        }

        [Test]
        public void TheFieldCanBeEmptiedAndTheBotsBroughtBack()
        {
            World w = DemoKit.Sandbox(6);
            DemoKit.Run(w, 20 * Hz, DemoKit.Still());
            Do(w, DemoCommandKind.ClearOtherBots);
            Assert.IsTrue(DemoHooks.OtherBotsCleared(w));
            Assert.AreEqual(1, Living(w, TeamId.Azure) + Living(w, TeamId.Crimson), "only the player");
            DemoKit.Run(w, 30 * Hz, DemoKit.Still());
            Assert.AreEqual(1, Living(w, TeamId.Azure) + Living(w, TeamId.Crimson), "and it stays empty");
            Do(w, DemoCommandKind.ClearOtherBots, amount: DemoHooks.BringBotsBack);
            Assert.AreEqual(5, Living(w, TeamId.Azure));
            Assert.AreEqual(5, Living(w, TeamId.Crimson), "the added enemies stay away");
            int moved = 0;
            var x0 = (double[])w.X.Clone();
            DemoKit.Run(w, 5 * Hz, DemoKit.Still());
            for (int i = 1; i < w.ActorCount; i++) if (w.Actors[i].Alive && Math.Abs(w.X[i] - x0[i]) > 1) moved++;
            Assert.GreaterOrEqual(moved, 7, "they play again");
        }

        [Test]
        public void ARestartPutsEverythingBack()
        {
            World w = DemoKit.Sandbox(12);
            ulong fresh = StateHash.Of(w);
            Do(w, DemoCommandKind.SpawnAllEnemies);
            Do(w, DemoCommandKind.FreezeBots, amount: 1);
            Do(w, DemoCommandKind.SwitchClass, ClassId.Healer);
            World.ResetWorld(w, w.Opts);
            Assert.IsFalse(DemoHooks.BotsFrozen(w));
            foreach (ClassId c in All) Assert.IsFalse(DemoHooks.EnemyIn(w, c));
            Assert.AreEqual(5, Living(w, Enemy(w)));
            Assert.AreEqual(w.Kaiju.MaxHp, DemoKit.Sandbox(12).Kaiju.MaxHp);
            Assert.AreNotEqual(0UL, fresh);
        }

        // ------------------------------------------------------------------ item 4: freeze

        [Test]
        public void FrozenBotsNeitherWalkNorAttackAndMoveAgainWithinASecond()
        {
            for (int seed = 1; seed <= 5; seed++)
            {
                World w = DemoKit.Sandbox(seed);
                Do(w, DemoCommandKind.SpawnAllEnemies);
                DemoKit.Run(w, 40 * Hz, DemoKit.Still());
                Do(w, DemoCommandKind.FreezeBots, amount: 1);
                DemoKit.Run(w, 30, DemoKit.Still());   // jumps land, dashes and slides end, everyone stops
                var x0 = (double[])w.X.Clone();
                var z0 = (double[])w.Z.Clone();
                double time = w.Match.Time, kx = w.Kaiju.X, hill = w.Match.HillSeconds.Azure + w.Match.HillSeconds.Crimson;
                var born = new int[w.ActorCount];
                for (int i = 0; i < born.Length; i++) born[i] = w.Actors[i].Deaths * 1000 + (w.Actors[i].Alive ? 1 : 0);
                int head = w.EventHead;
                DemoKit.Run(w, 300, DemoKit.Still(), x =>
                {
                    for (; head < x.EventHead; head++)
                    {
                        SimEvent e = x.Events[head % x.Events.Length];
                        Assert.IsFalse((e.Type == SimEventType.AttackStart || e.Type == SimEventType.Hit || e.Type == SimEventType.Knock) && e.A != 0, $"seed {seed}: {e.Type} while frozen");
                    }
                });
                int still = 0;
                for (int i = 1; i < w.ActorCount; i++)
                {
                    if (!w.Actors[i].Alive || born[i] % 1000 == 0) continue;   // came back at its base meanwhile
                    Assert.AreEqual(x0[i], w.X[i], 1e-3, $"seed {seed}: fighter {i} walked");
                    Assert.AreEqual(z0[i], w.Z[i], 1e-3, $"seed {seed}: fighter {i} walked");
                    still++;
                }
                Assert.Greater(still, 5);
                Assert.AreEqual(time, w.Match.Time, "the clock stands still");
                Assert.AreEqual(kx, w.Kaiju.X, "the Kaiju too");
                Assert.AreEqual(hill, w.Match.HillSeconds.Azure + w.Match.HillSeconds.Crimson);

                x0 = (double[])w.X.Clone();
                z0 = (double[])w.Z.Clone();
                Do(w, DemoCommandKind.FreezeBots, amount: 0);
                head = w.EventHead;
                var acted = new bool[w.ActorCount];
                DemoKit.Run(w, 30, DemoKit.Still(), x =>
                {
                    for (int i = 0; i < x.ActorCount; i++)
                    {
                        InputFrame f = x.Inputs[i];
                        if (Math.Abs(x.X[i] - x0[i]) + Math.Abs(x.Z[i] - z0[i]) > 0.05 || f.Interact || f.Attack) acted[i] = true;
                    }
                    for (; head < x.EventHead; head++) if (x.Events[head % x.Events.Length].Type == SimEventType.AttackStart) acted[x.Events[head % x.Events.Length].A] = true;
                });
                // A bot settled on its hill post stands there in a normal match too; everybody else has somewhere to be.
                int awake = 0, idle = 0;
                for (int i = 1; i < w.ActorCount; i++)
                {
                    Actor a = w.Actors[i];
                    if (!a.Alive || a.StandUp > 0) continue;
                    if (acted[i]) awake++;
                    else if (a.AiState != AiState.HoldHill) Assert.Fail($"seed {seed}: fighter {i} ({a.Cls}, {a.AiState}) still stands a second after the freeze");
                    else idle++;
                }
                Assert.Greater(awake, idle, $"seed {seed}: {awake} up and about, {idle} on their hill posts");
                Assert.Greater(w.Match.Time, time);
            }
        }

        [Test]
        public void HatchNowWorksWhileFrozenAndTheKaijuThenStandsStill()
        {
            World w = DemoKit.Sandbox(4);
            Do(w, DemoCommandKind.FreezeBots, amount: 1);
            Do(w, DemoCommandKind.HatchNow);
            Assert.IsTrue(w.Match.Hatched);
            double x = w.Kaiju.X, z = w.Kaiju.Z;
            DemoKit.Run(w, 300, DemoKit.Still());
            Assert.AreEqual(x, w.Kaiju.X);
            Assert.AreEqual(z, w.Kaiju.Z);
        }

        [Test]
        public void ASwingOrAThrowInFlightIsCancelledByTheFreeze()
        {
            foreach (ClassId c in All)
            {
                World w = Empty(14);
                Put(w, 0, w.Map.Hill.X, w.Map.Hill.Z);
                Do(w, DemoCommandKind.SpawnEnemy, c);
                int id = DemoHooks.EnemySlot(w, c);
                Actor a = w.Actors[id];
                DemoKit.Run(w, 50, DemoKit.Still());
                Put(w, id, w.X[0] + 1, w.Z[0]);
                a.Facing = Math.PI;
                a.AttackCd = 0;
                a.SwingTick = w.Tick;
                a.SwingWindup = 6;
                a.SwingRecovery = 6;
                a.SwingFacing = Math.PI;
                a.SwingPending = true;
                w.Depth.Feel.BufferTick[id] = w.Tick;
                Bomb b = w.Demolitions.Bombs[0];
                b.Active = true;
                b.Owner = id;
                b.Team = a.Team;
                b.X = w.X[0];
                b.Z = w.Z[0];
                b.BlastTick = w.Tick + 10;
                w.Actors[0].Hp = w.Actors[0].MaxHp;
                w.Actors[0].SpawnProtect = 0;
                Do(w, DemoCommandKind.FreezeBots, amount: 1);
                DemoKit.Run(w, 60, DemoKit.Still());
                Assert.AreEqual(w.Actors[0].MaxHp, w.Actors[0].Hp, $"{c}: nothing lands after the freeze");
                Assert.IsFalse(a.SwingPending);
            }
        }

        [Test]
        public void AHitStillPushesAFrozenEnemy()
        {
            World w = Empty(14);
            Put(w, 0, w.Map.Hill.X, w.Map.Hill.Z);
            Do(w, DemoCommandKind.SpawnEnemy, ClassId.Farmer);
            int id = DemoHooks.EnemySlot(w, ClassId.Farmer);
            DemoKit.Run(w, 50, DemoKit.Still());
            Do(w, DemoCommandKind.FreezeBots, amount: 1);
            Put(w, id, w.X[0] + 1.2, w.Z[0]);
            DemoKit.Run(w, 10, DemoKit.Still());
            double x = w.X[id], hp = w.Actors[id].Hp;
            InputFrame hit = DemoKit.Still();
            hit.Attack = true;
            hit.AimX = w.X[id];
            hit.AimZ = w.Z[id];
            DemoKit.Run(w, 20, hit);
            Assert.Less(w.Actors[id].Hp, hp, "the player can still hit");
            Assert.Greater(w.X[id], x + 0.1, "and the hit pushes");
        }

        [Test]
        public void AnEnemyBroughtInWhileFrozenStartsFrozen()
        {
            World w = Empty(14);
            Put(w, 0, w.Map.Hill.X, w.Map.Hill.Z);
            Do(w, DemoCommandKind.FreezeBots, amount: 1);
            Do(w, DemoCommandKind.SpawnAllEnemies);
            var x0 = (double[])w.X.Clone();
            var z0 = (double[])w.Z.Clone();
            int head = w.EventHead;
            DemoKit.Run(w, 300, DemoKit.Still());
            Assert.AreEqual(6, Living(w, Enemy(w)));
            foreach (ClassId c in All)
            {
                int id = DemoHooks.EnemySlot(w, c);
                Assert.AreEqual(x0[id], w.X[id], 1e-3, c.ToString());
                Assert.AreEqual(z0[id], w.Z[id], 1e-3, c.ToString());
                Assert.AreEqual(0, w.Actors[id].StandUp, "it still finishes standing up");
            }
            for (; head < w.EventHead; head++) Assert.AreNotEqual(SimEventType.AttackStart, w.Events[head % w.Events.Length].Type);

            Do(w, DemoCommandKind.FreezeBots, amount: 0);
            DemoKit.Run(w, 30, DemoKit.Still());
            foreach (ClassId c in All)
            {
                int id = DemoHooks.EnemySlot(w, c);
                bool moved = Math.Abs(w.X[id] - x0[id]) + Math.Abs(w.Z[id] - z0[id]) > 0.05 || w.Actors[id].SwingTick > 0;
                Assert.IsTrue(moved, $"{c} goes for the player within a second of the unfreeze");
            }
        }

        // ------------------------------------------------------------------ item 5: health

        [Test]
        public void OneButtonBringsThePlayerAndEveryAddedEnemyToFullHealth()
        {
            World w = Empty(21);
            Put(w, 0, w.Map.Hill.X, w.Map.Hill.Z);
            Do(w, DemoCommandKind.SpawnAllEnemies);
            Do(w, DemoCommandKind.FreezeBots, amount: 1);
            DemoKit.Run(w, 40, DemoKit.Still());
            w.Actors[0].SpawnProtect = 0;
            Damage.ApplyDamage(w, 0, 50, -1, w.X[0], w.Z[0]);
            for (int k = 0; k < 6; k++)
                Damage.ApplyDamage(w, DemoHooks.EnemySlot(w, All[k]), k < 2 ? 9999 : 40, 0, w.X[0], w.Z[0]);
            Assert.IsFalse(w.Actors[DemoHooks.EnemySlot(w, All[0])].Alive);
            Do(w, DemoCommandKind.RefillHealth);
            Assert.AreEqual(w.Actors[0].MaxHp, w.Actors[0].Hp);
            foreach (ClassId c in All)
            {
                Actor a = w.Actors[DemoHooks.EnemySlot(w, c)];
                Assert.IsTrue(a.Alive, c.ToString());
                Assert.AreEqual(a.MaxHp, a.Hp, c.ToString());
                Assert.IsTrue(Fits(w, a.Id));
            }

            Damage.ApplyDamage(w, 0, 9999, -1, w.X[0], w.Z[0]);
            Assert.IsFalse(w.Actors[0].Alive);
            Do(w, DemoCommandKind.RefillHealth);
            Assert.IsTrue(w.Actors[0].Alive, "a knocked-out player is back too");
            Assert.AreEqual(w.Actors[0].MaxHp, w.Actors[0].Hp);
        }

        [Test]
        public void RefillDoesNotBringInEnemiesNobodyAdded()
        {
            World w = DemoKit.Sandbox(21);
            Do(w, DemoCommandKind.RefillHealth);
            foreach (ClassId c in All) Assert.IsFalse(DemoHooks.EnemyIn(w, c));
        }

        // ------------------------------------------------------------------ the normal game

        [Test]
        public void TheSpareSlotKnobDoesNotTouchANormalMatch()
        {
            World none = DemoKit.Normal(77, c => c.Depth.Demo.Roster.SpareSlotsPerTeam = 0);
            World six = DemoKit.Normal(77);
            Assert.AreEqual(6, six.Config.Depth.Demo.Roster.SpareSlotsPerTeam, "the default");
            Assert.AreEqual(10, six.ActorCount, "no spare slots outside a sandbox match");
            for (int k = 0; k < 20; k++)
            {
                DemoKit.Run(none, 90);
                DemoKit.Run(six, 90);
                Assert.AreEqual(StateHash.Of(none), StateHash.Of(six), $"tick {six.Tick}");
            }
            for (int id = 0; id < six.ActorCount; id++) Assert.IsFalse(DemoHooks.Benched(six, id) || DemoHooks.IsSpare(six, id));
        }

        [Test]
        public void TheSamePresentationGivesTheSameMatchTwice()
        {
            ulong[] Play()
            {
                World w = DemoKit.Sandbox(31);
                var marks = new ulong[30];
                for (int m = 0; m < marks.Length; m++)
                {
                    DemoHooks.Queue(w, new DemoCommand((DemoCommandKind)(100 + m % 8), m % 3, All[m % 6]));
                    DemoKit.Run(w, 40);
                    marks[m] = StateHash.Of(w);
                }
                return marks;
            }
            CollectionAssert.AreEqual(Play(), Play());
        }
    }
}
