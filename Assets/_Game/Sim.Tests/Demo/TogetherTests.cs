using System;
using CriticalMass.Net;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>
    /// The demo lanes against each other. Each lane's own file tests its own feature; this one tests what only shows when two
    /// of them meet: a freeze in the middle of a mend, a class switch in the middle of a throw, a fighter taken off the field
    /// while a bot chases it, every button at once and then a restart.
    /// </summary>
    public sealed class TogetherTests
    {
        const int Hz = 30;

        static void Do(World w, DemoCommandKind kind, int amount = 0, ClassId cls = ClassId.Warrior, int actor = 0, double x = double.NaN, double z = double.NaN)
        {
            Assert.IsTrue(DemoHooks.Queue(w, new DemoCommand(kind, amount, cls, actor, x, z)), kind.ToString());
            DemoKit.Run(w, 1, DemoKit.Still());
        }

        static void Put(World w, int id, double x, double z)
        {
            w.X[id] = w.PrevX[id] = x;
            w.Z[id] = w.PrevZ[id] = z;
        }

        /// <summary>The player on the hill, the match's own bots off the field.</summary>
        static World Alone(int seed, ClassId cls = ClassId.Warrior)
        {
            World w = DemoKit.Sandbox(seed, cls);
            Do(w, DemoCommandKind.ClearOtherBots);
            Put(w, 0, w.Map.Hill.X, w.Map.Hill.Z);
            w.Actors[0].SpawnProtect = 0;
            return w;
        }

        // ================================================================== freeze

        [Test]
        public void TheFreezeAlsoStopsAMendBeingWoundUp()
        {
            int stopped = 0;
            for (int early = 0; early < 2; early++)   // the control: without the freeze the same mend heals
            {
                World w = Alone(21);
                Do(w, DemoCommandKind.SpawnEnemy, cls: ClassId.Healer);
                Do(w, DemoCommandKind.SpawnEnemy, cls: ClassId.Miner);
                int healer = DemoHooks.EnemySlot(w, ClassId.Healer), hurt = DemoHooks.EnemySlot(w, ClassId.Miner);
                Put(w, hurt, w.X[healer] + 1.5, w.Z[healer]);
                w.Actors[hurt].Hp = 20;
                FeelDemoState s = w.Demo.Feel;
                s.CastKind[healer] = s.LastCast[healer] = FeelCast.Mend;
                s.CastStart[healer] = w.Tick;
                s.CastAt[healer] = w.Tick + 4;
                w.Actors[healer].StandUp = w.Actors[hurt].StandUp = 0;
                if (early == 0) { DemoKit.Run(w, 6, DemoKit.Still()); Assert.Greater(w.Actors[hurt].Hp, 20, "the mend heals when nobody freezes it"); continue; }
                Do(w, DemoCommandKind.FreezeBots, 1);
                Assert.AreEqual(FeelCast.None, s.CastKind[healer]);
                DemoKit.Run(w, 60, DemoKit.Still());
                Assert.AreEqual(20, w.Actors[hurt].Hp, "a frozen healer heals nobody");
                stopped++;
            }
            Assert.AreEqual(1, stopped);
        }

        [Test]
        public void TheFreezeAlsoHoldsTheYoungKaiju()
        {
            World w = DemoKit.Sandbox(5);
            JuvenileDemoState j = w.Demo.Juvenile;
            Assert.IsTrue(j.Present);
            for (int t = 0; t < 40 * Hz && j.Speed < 1; t++) DemoKit.Run(w, 1, DemoKit.Still());
            Assert.Greater(j.Speed, 1, "it is walking when the freeze comes");
            Do(w, DemoCommandKind.FreezeBots, 1);
            double x = j.X, z = j.Z, facing = j.Facing;
            int mode = j.ModeTicks;
            for (int t = 0; t < 10 * Hz; t++)
            {
                if (t == 100) DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.HatchNow));   // the big kaiju gets its one tick; this one does not
                DemoKit.Run(w, 1, DemoKit.Still());
                Assert.AreEqual(x, j.X, "tick " + t);
                Assert.AreEqual(z, j.Z, "tick " + t);
                Assert.AreEqual(facing, j.Facing, "tick " + t);
                Assert.AreEqual(x, j.PrevX, "nor does the picture slide, tick " + t);
            }
            Assert.IsTrue(w.Match.Hatched, "HATCH NOW still works");
            Assert.AreEqual(mode, j.ModeTicks, "the wait is not counted");
            Do(w, DemoCommandKind.FreezeBots, 0);
            DemoKit.Run(w, 10 * Hz, DemoKit.Still());
            Assert.Greater(Math.Abs(j.X - x) + Math.Abs(j.Z - z), 1, "and it strolls on");
        }

        [Test]
        public void ASwingJustAsTheYoungKaijuSetsOffDoesNotMakeOneLongStopOfTwo()
        {
            World w = DemoKit.Sandbox(5);
            JuvenileDemoState j = w.Demo.Juvenile;
            for (int t = 0; t < 40 * Hz && j.Mode != JuvenileMode.Walk; t++) DemoKit.Run(w, 1, DemoKit.Still());
            Assert.AreEqual(JuvenileMode.Walk, j.Mode);
            Actor me = w.Actors[0];
            bool Swing()
            {
                Put(w, 0, j.X - 1, j.Z);
                me.SwingFacing = 0;
                me.SwingWindup = 6;
                me.SwingTick = w.Tick - 6;
                int before = j.GrumbleTick;
                JuvenileWalk.FeelSwings(w, j);
                return j.GrumbleTick != before;
            }
            Assert.IsFalse(Swing(), "it has only just set off: it keeps going");
            Assert.AreEqual(JuvenileMode.Walk, j.Mode);
            DemoKit.Run(w, Hz + 2, DemoKit.Still());
            Assert.AreEqual(JuvenileMode.Walk, j.Mode, "still on that walk");
            Assert.IsTrue(Swing(), "a second later a swing stops it and it grumbles");
            Assert.AreEqual(JuvenileMode.Pause, j.Mode);
        }

        [Test]
        public void AFrozenBotPicksNothingUp()
        {
            World w = DemoKit.Sandbox(9);
            DemoKit.Run(w, 60, DemoKit.Still());
            int mate = -1;
            for (int i = 1; i < w.ActorCount && mate < 0; i++)
                if (w.Actors[i].Alive && w.Actors[i].Team == w.Actors[0].Team && w.Actors[i].Carry == CarryKind.None && Roles.MayFeed(w, w.Actors[i].Cls)) mate = i;
            Assert.GreaterOrEqual(mate, 0);
            Do(w, DemoCommandKind.FreezeBots, 1);
            Do(w, DemoCommandKind.SetBiomass, 40);
            Put(w, 0, w.X[mate] - 3, w.Z[mate]);
            Do(w, DemoCommandKind.ThrowBiomass, 10, x: w.X[mate], z: w.Z[mate]);
            for (int t = 0; t < 90; t++)
            {
                DemoKit.Run(w, 1, DemoKit.Still());
                Assert.AreEqual(0, w.Actors[mate].CarryAmount, "frozen, he takes nothing, tick " + t);
            }
            Do(w, DemoCommandKind.FreezeBots, 0);
            Assert.Greater(w.Actors[mate].CarryAmount, 0, "awake again, he takes what lies at his feet (else this proves nothing)");
        }

        // ================================================================== who leaves drops his biomass

        static int Total(World w)
        {
            int n = 0;
            for (int i = 0; i < w.ActorCount; i++) if (w.Actors[i].Carry == CarryKind.Biomass) n += w.Actors[i].CarryAmount;
            foreach (int u in w.Demo.Biomass.PileUnits) n += u;
            return n;
        }

        [Test]
        public void ARemovedEnemysLoadStaysOnTheGroundAndHeComesBackWithEmptyHands()
        {
            for (int same = 0; same < 2; same++)   // 1 = out and in again on one tick
            {
                World w = Alone(12);
                Do(w, DemoCommandKind.SpawnEnemy, cls: ClassId.Miner);
                int id = DemoHooks.EnemySlot(w, ClassId.Miner);
                Do(w, DemoCommandKind.FreezeBots, 1);
                Do(w, DemoCommandKind.SetBiomass, 25, actor: id);
                int before = Total(w);
                Assert.GreaterOrEqual(before, 25);
                DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.RemoveEnemy, 0, ClassId.Miner));
                if (same == 0) { DemoKit.Run(w, 1, DemoKit.Still()); Assert.AreEqual(before, Total(w), "nothing lost when he goes"); }
                Do(w, DemoCommandKind.SpawnEnemy, cls: ClassId.Miner);
                Assert.IsTrue(w.Actors[id].Alive);
                Assert.AreEqual(0, w.Actors[id].CarryAmount, "and nothing from nowhere when he comes back");
                Assert.AreEqual(before, Total(w));
            }
        }

        [Test]
        public void AClassPickOnTheTickHeFallsKeepsHisBiomassInTheMatch()
        {
            World w = Alone(13);
            Do(w, DemoCommandKind.SetBiomass, 30);
            Damage.ApplyDamage(w, 0, 100000, -1, w.X[0], w.Z[0], DamageCause.Fall);
            Assert.IsFalse(w.Actors[0].Alive);
            Do(w, DemoCommandKind.SwitchClass, cls: ClassId.Farmer);
            Assert.IsTrue(w.Actors[0].Alive, "he is back at once");
            Assert.AreEqual(30, Total(w));
        }

        // ================================================================== class switch

        [Test]
        public void AClassSwitchInTheMiddleOfAThrowOrAMendDropsItAndLeavesNoSlowWalk()
        {
            foreach (byte cast in new[] { FeelCast.Throw, FeelCast.Mend })
            {
                ClassId from = cast == FeelCast.Throw ? ClassId.Demolitions : ClassId.Healer;
                foreach (ClassId to in ClassIds.All)
                {
                    if (to == from) continue;
                    for (int back = 0; back < 2; back++)   // 1 = there and back again before the next tick
                    {
                        World w = Alone(31, from);
                        Actor me = w.Actors[0];
                        FeelDemoState s = w.Demo.Feel;
                        s.CastKind[0] = s.LastCast[0] = cast;
                        s.CastStart[0] = w.Tick;
                        s.CastAt[0] = w.Tick + 6;
                        me.AttackCd = 1;
                        DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.SwitchClass, 0, to));
                        if (back == 1) DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.SwitchClass, 0, from));
                        DemoKit.Run(w, 1, DemoKit.Still());
                        string at = from + " to " + to + (back == 1 ? " and back" : "");
                        Assert.AreEqual(back == 1 ? from : to, me.Cls, at);
                        Assert.AreEqual(FeelCast.None, s.CastKind[0], at);
                        Assert.AreEqual(0, me.AttackCd, 1e-9, at + ": ready to fight at once");
                        Assert.AreEqual(1.0, DemoHooks.SpeedScale(w, 0), 1e-9, at + ": full walking speed");
                        DemoKit.Run(w, 20, DemoKit.Still());
                        foreach (Bomb b in w.Demolitions.Bombs) Assert.IsFalse(b.Active, at + ": nothing was thrown");
                        Assert.AreEqual(0, w.Healer.Stats.Mends, at);
                    }
                }
            }
        }

        // ================================================================== everything at once

        /// <summary>One random button (from the test's own seeded sequence), the way an excited presenter presses them.</summary>
        static void AnyButton(World w, Random r)
        {
            DemoCommandKind[] kinds =
            {
                DemoCommandKind.SwitchClass, DemoCommandKind.SwitchClass, DemoCommandKind.SpawnEnemy, DemoCommandKind.SpawnEnemy, DemoCommandKind.RemoveEnemy,
                DemoCommandKind.SpawnAllEnemies, DemoCommandKind.RemoveAllEnemies, DemoCommandKind.ClearOtherBots, DemoCommandKind.FreezeBots, DemoCommandKind.RefillHealth,
                DemoCommandKind.AddBiomass, DemoCommandKind.SetBiomass, DemoCommandKind.ThrowBiomass, DemoCommandKind.AddCorruption, DemoCommandKind.SetCorruption,
            };
            DemoCommandKind k = kinds[r.Next(kinds.Length)];
            int amount = k == DemoCommandKind.FreezeBots ? (r.Next(4) == 0 ? 1 : 0) : k == DemoCommandKind.ClearOtherBots ? r.Next(2)
                : k == DemoCommandKind.AddCorruption ? r.Next(-30, 31) : k == DemoCommandKind.AddBiomass ? r.Next(-10, 31) : r.Next(60);
            DemoHooks.Queue(w, new DemoCommand(k, amount, ClassIds.All[r.Next(6)], 0, w.X[0] + r.Next(-9, 10), w.Z[0] + r.Next(-9, 10)));
            if (r.Next(25) == 0) DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.HatchNow));
        }

        static ulong Mash(int seed, int ticks, Action<World> eachTick)
        {
            World w = DemoKit.Sandbox(seed);
            var r = new Random(seed);
            for (int t = 0; t < ticks; t++)
            {
                if (t % 12 == 0) AnyButton(w, r);
                DemoKit.Run(w, 1);   // a bot plays the player, so he walks and fights through all of it
                eachTick?.Invoke(w);
            }
            Assert.AreEqual(ticks, w.Tick, "the match is still running");
            return StateHash.Of(w);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void EveryButtonInAnyOrderNeverBreaksTheMatchAndNobodyActsOnTheBench(int seed)
        {
            int head = 0;
            ulong a = Mash(seed, 120 * Hz, w =>
            {
                for (int i = 0; i < w.ActorCount; i++)
                {
                    Actor f = w.Actors[i];
                    if (!double.IsFinite(w.X[i]) || !double.IsFinite(w.Z[i]) || !double.IsFinite(f.Hp) || !double.IsFinite(f.AttackCd)) Assert.Fail($"tick {w.Tick}: fighter {i} is not finite");
                    if (f.CarryAmount < 0 || (f.CarryAmount > 0) != (f.Carry != CarryKind.None)) Assert.Fail($"tick {w.Tick}: fighter {i} carries {f.CarryAmount} of {f.Carry}");
                    double speed = DemoHooks.SpeedScale(w, i);
                    if (!(speed > 0 && speed <= 1)) Assert.Fail($"tick {w.Tick}: fighter {i} walks at {speed}");
                    if (!DemoHooks.Benched(w, i)) continue;
                    if (f.Alive || f.SwingPending || f.CarryAmount != 0 || w.Demo.Feel.CastKind[i] != FeelCast.None) Assert.Fail($"tick {w.Tick}: benched {i} is in the match");
                    if (w.Kaiju.TargetId == i || w.Kaiju.MeleeTargetId == i) Assert.Fail($"tick {w.Tick}: the kaiju hunts benched {i}");
                }
                for (; head < w.EventHead; head++)
                {
                    SimEvent e = w.Events[head % w.Events.Length];
                    bool acts = e.Type == SimEventType.AttackStart || e.Type == SimEventType.Hit || e.Type == SimEventType.Death || e.Type == SimEventType.HealCast || e.Type == SimEventType.MeatPop;
                    // An event of this very tick from before the bench is fine only in the tick a fighter leaves; commands run first, so none is.
                    if (acts && DemoHooks.Benched(w, e.A)) Assert.Fail($"tick {w.Tick}: {e.Type} about benched {e.A}");
                }
            });
            Assert.AreEqual(a, Mash(seed, 120 * Hz, null), "the same buttons give the same match");
        }

        [Test]
        public void NoBotKeepsChasingAFighterWhoLeftTheField()
        {
            World w = DemoKit.Sandbox(8);
            int chased = 0;
            for (int round = 0; round < 40; round++)
            {
                Do(w, DemoCommandKind.SpawnAllEnemies);
                DemoKit.Run(w, 60);
                Assert.IsTrue(BotBrain.TryGetBotsState(w, out BotsState st));
                for (int i = 0; i < w.ActorCount; i++) if (w.Actors[i].Alive && st.Target[i] >= 0 && DemoHooks.IsSpare(w, st.Target[i])) chased++;
                Do(w, DemoCommandKind.RemoveAllEnemies);
                DemoKit.Run(w, 15);
                for (int i = 0; i < w.ActorCount; i++)
                    if (w.Actors[i].Alive && st.Target[i] >= 0) Assert.IsFalse(DemoHooks.Benched(w, st.Target[i]), $"round {round}: fighter {i} still wants benched {st.Target[i]}");
            }
            Assert.Greater(chased, 0, "the added enemies were being chased (else this proves nothing)");
        }

        // ================================================================== restart

        /// <summary>Every public field the same, all the way down. A path's version numbers are only compared by the sim, never kept.</summary>
        static void SameState(object want, object got, string at)
        {
            if (want == null || got == null) { Assert.IsTrue(want == null && got == null, at); return; }
            Type t = want.GetType();
            if (t.IsPrimitive || t.IsEnum || t == typeof(string)) { Assert.AreEqual(want, got, at); return; }
            if (t == typeof(KaijuNav)) return;   // worked out again from the ground on its first use
            if (want is Array a)
            {
                var b = (Array)got;
                Assert.AreEqual(a.Length, b.Length, at);
                for (int i = 0; i < a.Length; i++) SameState(a.GetValue(i), b.GetValue(i), at + "[" + i + "]");
                return;
            }
            foreach (System.Reflection.FieldInfo f in t.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
                SameState(f.GetValue(want), f.GetValue(got), at + "." + f.Name);
        }

        [TestCase(44)]
        [TestCase(45)]
        [TestCase(46)]
        [TestCase(47)]
        public void ARestartClearsEveryLanesStateAndKeepsTheClass(int seed)
        {
            World w = DemoKit.Sandbox(seed, ClassId.Miner);
            Do(w, DemoCommandKind.SwitchClass, cls: ClassId.Healer);
            Do(w, DemoCommandKind.SpawnAllEnemies);
            Do(w, DemoCommandKind.ClearOtherBots);
            Do(w, DemoCommandKind.SetBiomass, 40);
            Do(w, DemoCommandKind.ThrowBiomass, 10);
            Do(w, DemoCommandKind.SetCorruption, 100);
            DemoKit.Run(w, 200);
            Do(w, DemoCommandKind.FreezeBots, 1);
            Assert.IsTrue(DemoHooks.BotsFrozen(w));

            // The game's restart builds a new world with the class on screen; a reset in place must do the same.
            World fresh = DemoKit.Sandbox(seed, ClassId.Healer);
            WorldOptions o = fresh.Opts;
            World.ResetWorld(w, new WorldOptions { Seed = o.Seed, TeamSize = o.TeamSize, HumanTeam = o.HumanTeam, HumanClass = w.Actors[0].Cls, Config = w.Config, BotDifficulty = o.BotDifficulty });
            Assert.AreEqual(ClassId.Healer, w.Actors[0].Cls, "the class stays");
            Assert.IsFalse(DemoHooks.BotsFrozen(w), "the bots move");
            Assert.AreEqual(0, w.Actors[0].CarryAmount, "nothing carried");
            Assert.AreEqual(0, DemoHooks.CorruptionNumber(w), "no corruption");
            foreach (ClassId c in ClassIds.All) Assert.IsFalse(DemoHooks.EnemyIn(w, c), "no added enemy");
            Assert.IsFalse(DemoHooks.OtherBotsCleared(w), "the match's own bots are back");
            // Not the whole fingerprint: a reset in place keeps the ids of spent bombs and mines, in a normal match too.
            SameState(fresh.Demo, w.Demo, "Demo");
            for (int t = 0; t < 600; t++)
            {
                DemoKit.Run(w, 1);
                DemoKit.Run(fresh, 1);
                for (int i = 0; i < w.ActorCount; i++)
                    if (w.X[i] != fresh.X[i] || w.Z[i] != fresh.Z[i] || w.Actors[i].Hp != fresh.Actors[i].Hp) Assert.Fail($"tick {t}: fighter {i} plays on differently after the restart");
            }
        }
    }
}
