using System;
using System.Collections.Generic;
using CriticalMass.Net;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using CriticalMass.Sim.Tests.PlayerSeat;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>The other side is there: nobody turns his back on an enemy beside him, they come back to a lost hill together, and they look
    /// for a player who has been alone, knowing only what one of them has seen.</summary>
    public sealed class RedsPresentTests
    {
        const int Hz = 30;

        static Action<GameConfig> As(BotMix mix) => k => k.Depth.Demo.Bots.Play(mix);

        [Test]
        public void TheEarlierBalancedStaysToChooseAndHasNothingOfThis()
        {
            BotsDemoConfig none = GameConfig.CreateDefault().Depth.Demo.Bots, before = none.Clone(), now = none.Clone();
            Assert.IsFalse(none.FightOn || none.Regroup || none.VisitBySight);
            before.Play(BotMix.BalancedBefore);
            now.Play(BotMix.Balanced);
            Assert.IsTrue(now.FightOn && now.Regroup && now.VisitBySight && now.VisitAfter > 0);
            var moved = new List<string>();
            foreach (System.Reflection.FieldInfo f in typeof(BotsDemoConfig).GetFields())
                if (!Equals(f.GetValue(none), f.GetValue(before))) moved.Add(f.Name);
            CollectionAssert.AreEquivalent(new[] { "FollowMost", "FollowFrom", "FollowStep", "FollowBack", "FollowEvery", "EggFights" }, moved);
            Assert.AreEqual((5, -20.0, 5.0, 6.0, 8.0), (before.FollowMost, before.FollowFrom, before.FollowStep, before.FollowBack, before.FollowEvery));
            now.Play(BotMix.BalancedBefore);
            foreach (System.Reflection.FieldInfo f in typeof(BotsDemoConfig).GetFields()) Assert.AreEqual(f.GetValue(before), f.GetValue(now), f.Name + " after another setting");
        }

        /// <summary>Forty-eight duels of the stand-in player against a computer fighter: damage the computer deals in a second, and the share of
        /// the time the player is out of its reach.</summary>
        static (double damage, double far) Duels(ClassId them, bool on, ClassId me)
        {
            const int n = 48;
            double taken = 0, seconds = 0;
            long ticks = 0, far = 0;
            for (int k = 0; k < n; k++)
            {
                Seat s = PlayerSeatRig.Duel(me, them, TargetMode.RealBot, PlayerSeatRig.AngleOf(k, n), k, 6, tweak: c =>
                {
                    DemoRules.ApplySandbox(c);
                    c.Depth.Demo.Bots.FightOn = on;
                });
                DuelResult r = PlayerSeatRig.Play(s, stop: q =>
                {
                    World w = q.W;
                    double dx = w.X[q.Me] - w.X[q.Them], dz = w.Z[q.Me] - w.Z[q.Them], reach = w.Config.Class(them).AttackRange + w.Config.Class(me).Radius;
                    ticks++;
                    if (dx * dx + dz * dz > reach * reach) far++;
                    return false;
                });
                taken += r.Taken;
                seconds += r.Seconds;
            }
            return (taken / seconds, far / (double)ticks);
        }

        [TestCase(ClassId.Demolitions)]
        [TestCase(ClassId.Miner)]
        public void AFighterSeesTheFightThrough(ClassId them)
        {
            (double damage, double far) a = Duels(them, false, ClassId.Farmer), b = Duels(them, true, ClassId.Farmer);
            Console.WriteLine($"[reds present] computer {them} against a Farmer, before | now: damage a second {a.damage:0.0} | {b.damage:0.0}, out of reach {100 * a.far:0} | {100 * b.far:0}%");
            Assert.Greater(b.damage, a.damage * 1.12);
            Assert.Less(b.far, a.far);
        }

        /// <summary>A hill held by three of the player's side; the enemies named are put in place, the others are down.</summary>
        static World LostHill(out BotsState st, params int[] enemies)
        {
            World w = DemoKit.Sandbox(1000, tweak: As(BotMix.Balanced));
            DemoKit.Run(w, 1);
            st = BotBrain.GetBotsState(w);
            HillDef hill = w.Map.Hill;
            int half = w.ActorCount / 2;
            for (int i = 0; i < w.ActorCount; i++)
            {
                w.Actors[i].Alive = i < 3 || Array.IndexOf(enemies, i) >= 0;
                w.X[i] = (float)(i < 3 ? hill.X : w.Map.Pads[i < half ? 0 : 1].X);
                w.Z[i] = (float)hill.Z;
                w.Actors[i].AiState = AiState.ToHill;
                st.Job[i] = TeamBrain.JobHill;
                st.Rally[i] = TeamBrain.RallyNone;
            }
            return w;
        }

        static void Think(World w, BotsState st, double at)
        {
            w.Match.Time = at;
            TeamBrain.Tick(w, st);
        }

        [Test]
        public void TheyComeBackTogetherAndNobodyWaitsForEver()
        {
            World w = LostHill(out BotsState st, 11, 12, 13);
            BotsDemoConfig k = DemoHooks.Cfg(w).Bots;
            float ring = (float)(w.Map.Hill.X + 12);
            Think(w, st, 100);
            Assert.AreEqual(TeamBrain.RallyStage, st.Rally[11]);
            Think(w, st, 109.97);
            w.X[11] = ring;
            Think(w, st, 110);
            w.X[12] = ring;
            Think(w, st, 111);
            Assert.AreEqual(TeamBrain.RallyStage, st.Rally[11], "two of three are there: they wait for the third");
            w.X[13] = ring;
            Think(w, st, 112);
            foreach (int i in new[] { 11, 12, 13 }) Assert.AreEqual(TeamBrain.RallyGo, st.Rally[i], "together");

            w = LostHill(out st, 11, 12, 13);
            Think(w, st, 100);
            Think(w, st, 109.97);
            w.X[11] = ring;
            Think(w, st, 110);
            Think(w, st, 110 + k.RegroupSeconds - 0.1);
            Assert.AreEqual(TeamBrain.RallyStage, st.Rally[11], "the wait begins where he waits, not at his own base");
            Think(w, st, 110 + k.RegroupSeconds + 0.1);
            Assert.AreEqual(TeamBrain.RallyGo, st.Rally[11]);
        }

        [Test]
        public void WhileThePlayersSideIsBehindTheyEaseOff()
        {
            World w = LostHill(out BotsState st, 11, 12, 13);
            Assert.IsTrue(DemoHooks.FightsOn(w, 11, 4, false));
            w.Match.HillSeconds.Crimson = 5;
            Assert.IsFalse(DemoHooks.FightsOn(w, 11, 4, false));
            Assert.IsTrue(DemoHooks.FightsOn(w, 1, 4, false), "his own side does not");
            DemoHooks.Cfg(w).Bots.Play(BotMix.Hard);
            Assert.IsTrue(DemoHooks.FightsOn(w, 11, 4, false), "nor do they at Hard");
            Assert.IsFalse(DemoHooks.FightsOn(w, 1, 4, false));
        }

        /// <summary>No cheating: whoever goes for the player goes to him while one of them sees him, then to where he was seen last, then to a bush
        /// on his side, never near his base; and nobody is sent while he is at home or has not been seen since he came to life.</summary>
        [Test]
        public void TheyKnowOnlyWhatOneOfThemSees()
        {
            int seen = 0, last = 0, bush = 0;
            for (int m = 0; m < 6; m++)
            {
                World w = DemoKit.Sandbox(1000 + 77 * m, (ClassId)m, As(BotMix.Balanced));
                BotsDemoConfig k = DemoHooks.Cfg(w).Bots;
                PadDef pad = w.Map.Pads[0];
                double lastX = 0, lastZ = 0;
                int at = -1, born = 0;
                // BeginStep looks before anybody moves: the places of the step before
                var px = new double[w.ActorCount];
                var pz = new double[w.ActorCount];
                var up = new bool[w.ActorCount];
                bool had = false, sees = false;   // judged with the walls of that moment too
                DemoKit.Run(w, 300 * Hz, null, x =>
                {
                    if (had)
                    {
                        if (!up[0]) { at = -1; born = x.Tick; }
                        if (sees) { lastX = px[0]; lastZ = pz[0]; at = x.Tick; }
                        double hx = px[0] - pad.X, hz = pz[0] - pad.Z;
                        for (int i = x.ActorCount / 2; i < x.ActorCount; i++)
                        {
                            if (!DemoHooks.VisitsPlayer(x, i)) continue;
                            if (at < 0)   // not since he came to life: after a while one looks at the egg, a guess that has nothing to do with where he is
                            {
                                // ... or, after a knock-out, at the place before the hill where everybody comes along who comes back
                                double wx = pad.X - x.Map.Hill.X, wz = pad.Z - x.Map.Hill.Z, wd = Math.Sqrt(wx * wx + wz * wz);
                                bool looked = DemoHooks.LooksForPlayer(x, i, out double gx, out double gz, out _);
                                bool way = born > 0 && looked && Math.Abs(gx - x.Map.Hill.X - wx / wd * k.MeetBack) + Math.Abs(gz - x.Map.Hill.Z - wz / wd * k.MeetBack) < 0.01;
                                double wait = x.Actors[0].Cls == ClassId.Farmer ? k.ScoutFarmer : k.ScoutAfter;
                                if (!way) Assert.Greater(x.Tick - born, wait * Hz - 3, "nobody has seen him yet");
                                at = way ? born : born + (int)(wait * Hz);
                                if (!way && born == 0 && x.Actors[0].Cls == ClassId.Farmer) at -= (int)(k.SightMemory * Hz);   // his first food: from the egg on to the bushes at once; after a knock-out never
                                lastX = way ? gx : x.Map.Shrine.X;
                                lastZ = way ? gz : x.Map.Shrine.Z;
                            }
                            Assert.Greater(Math.Sqrt(hx * hx + hz * hz), pad.R + 5, "he is at home");
                            bool looks = DemoHooks.LooksForPlayer(x, i, out double lx, out double lz, out _);
                            if (!looks) { seen++; Assert.LessOrEqual(x.Tick - at, 1, "only while one of them sees him"); continue; }
                            if (Math.Abs(lx - lastX) + Math.Abs(lz - lastZ) < 0.01) { last++; continue; }
                            bush++;
                            Assert.Greater(x.Tick - at, k.SightMemory * Hz - 2);
                            Assert.IsTrue(Array.Exists(x.Nodes, b => b.X == lx && b.Z == lz), "a bush");
                            Assert.Greater(Math.Sqrt((lx - pad.X) * (lx - pad.X) + (lz - pad.Z) * (lz - pad.Z)), 20, "not round his base");
                        }
                    }
                    for (int i = 0; i < x.ActorCount; i++) { px[i] = x.X[i]; pz[i] = x.Z[i]; up[i] = x.Actors[i].Alive; }
                    sees = false;
                    for (int i = x.ActorCount / 2; i < x.ActorCount && up[0] && !sees; i++)
                    {
                        double dx = px[i] - px[0], dz = pz[i] - pz[0];
                        sees = up[i] && !DemoHooks.Benched(x, i) && dx * dx + dz * dz <= k.SightRange * k.SightRange && SegmentClear.Clear(x.Map, px[i], pz[i], px[0], pz[0]);
                    }
                    had = true;
                });
            }
            Console.WriteLine($"[reds present] steps of a visit, six matches: he is seen {seen}, where he was last {last}, at the bushes {bush}");
            Assert.Greater(seen, 300);
            Assert.Greater(last, 300);
        }

        /// <summary>A person who walks to the hill, stays there and swings at whoever is near: a computer in his seat would look for the enemy.
        /// Seconds on his feet and out of his base without an enemy within 8 u: the longest of each match, the middle one of
        /// them; and how many stretches of more than 15 s there are in a match.</summary>
        static (double longest, double over) Alone(BotMix mix, int from, int n)
        {
            var longest = new List<double>();
            int over = 0;
            for (int m = from; m < from + n; m++)
            {
                World w = DemoKit.Sandbox(1000 + 77 * m, (ClassId)(m % 6), As(mix));
                PadDef pad = w.Map.Pads[0];
                double alone = 0, most = 0;
                InputFrame me = DemoKit.Still();
                BotFields ways = BotBrain.GetBotsState(w).Fields;
                DemoKit.Run(w, 480 * Hz, me, x =>
                {
                    double tx = x.Map.Hill.X - x.X[0], tz = x.Map.Hill.Z - x.Z[0];
                    me.MoveX = me.MoveZ = 0;
                    if (tx * tx + tz * tz > 9 && BotFields.FlowStepAt(ways, x, BotFields.FieldHill, x.X[0], x.Z[0], out FlowStep step))
                    {
                        me.MoveX = step.X;
                        me.MoveZ = step.Z;
                    }
                    double closest = 16;
                    me.Attack = false;
                    for (int i = x.ActorCount / 2; i < x.ActorCount; i++)
                    {
                        double ex = x.X[i] - x.X[0], ez = x.Z[i] - x.Z[0], e2 = ex * ex + ez * ez;
                        if (!x.Actors[i].Alive || DemoHooks.Benched(x, i) || e2 > closest) continue;
                        closest = e2;
                        me.AimX = x.X[i];
                        me.AimZ = x.Z[i];
                        me.Attack = x.Tick % 15 < 2;
                    }
                    bool near = !x.Actors[0].Alive;
                    for (int i = x.ActorCount / 2; i < x.ActorCount && !near; i++)
                    {
                        double dx = x.X[i] - x.X[0], dz = x.Z[i] - x.Z[0];
                        near = x.Actors[i].Alive && !DemoHooks.Benched(x, i) && dx * dx + dz * dz <= 64;
                    }
                    double hx = x.X[0] - pad.X, hz = x.Z[0] - pad.Z;
                    if (near) alone = 0;
                    else if (hx * hx + hz * hz > 144)
                    {
                        if (alone <= 15 && alone + 1.0 / Hz > 15) over++;
                        most = Math.Max(most, alone += 1.0 / Hz);
                    }
                });
                longest.Add(most);
            }
            longest.Sort();
            return (longest[n / 2], over / (double)n);
        }

        /// <summary>Forty whole matches in two parts, for the slow machines; every part has to hold by itself. Ten matches were too few: of sixteen such parts one or two
        /// miss whatever the enemies do, of eight parts of twenty none does.
        /// Each takes about 210 s, and twice that on the slowest machine, so the usual 180 s are not enough.</summary>
        [Test, Timeout(600000)]
        public void ThePlayerIsNotAloneForLong([Values(0, 20)] int from)
        {
            (double longest, double over) before = Alone(BotMix.BalancedBefore, from, 20), now = Alone(BotMix.Balanced, from, 20);
            Console.WriteLine($"[reds present] without an enemy near, 20 matches from {from}, before | now: longest of the middle match {before.longest:0.0} | {now.longest:0.0} s, " +
                              $"stretches over 15 s a match {before.over:0.00} | {now.over:0.00}");
            Assert.Less(now.over, before.over * 0.8);
            Assert.LessOrEqual(now.longest, before.longest);
        }

        [Test]
        public void HardPutsSomeOfThemAtHardAndOnlyThat()
        {
            World w = DemoKit.Sandbox(1000, tweak: As(BotMix.Hard));
            int half = w.ActorCount / 2, hardest = 0;
            DemoKit.Run(w, 300 * Hz, null, x =>
            {
                x.Match.HillSeconds.Azure = Math.Max(x.Match.HillSeconds.Azure, x.Match.HillSeconds.Crimson + 60);
                int hard = 0;
                for (int i = 0; i < x.ActorCount; i++)
                {
                    if (BotSkill.Of(x, i) == BotDifficulty.Hard) { hard++; Assert.GreaterOrEqual(i, half); }
                    Assert.LessOrEqual(x.Demo.Bots.Sharp[i], 2);
                }
                hardest = Math.Max(hardest, hard);
            });
            Assert.AreEqual(5, hardest);
            World off = DemoKit.Sandbox(1000);
            for (int i = 0; i < w.ActorCount; i++) Assert.AreEqual(off.Actors[i].MaxHp, w.Actors[i].MaxHp);
        }

        [Test]
        public void TheSameMatchTwiceIsTheSameMatch()
        {
            World a = DemoKit.Sandbox(1154, tweak: As(BotMix.Balanced)), b = DemoKit.Sandbox(1154, tweak: As(BotMix.Balanced));
            DemoKit.Run(a, 200 * Hz);
            DemoKit.Run(b, 200 * Hz);
            Assert.AreEqual(StateHash.Of(a), StateHash.Of(b));
        }
    }
}
