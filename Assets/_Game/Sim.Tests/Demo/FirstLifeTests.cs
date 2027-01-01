using System;
using System.Collections.Generic;
using CriticalMass.Net;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>The first minute of a player holds a success before a defeat: one enemy at a time, one he can beat; and no health, damage or
    /// speed is touched for it.</summary>
    public sealed class FirstLifeTests
    {
        const int Hz = 30;

        static World Match(int m, BotMix mix, ClassId? cls = null) => World.CreateWorld(Options(m, mix, cls));

        static WorldOptions Options(int m, BotMix mix, ClassId? cls)
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            cfg.Depth.Demo.Bots.Play(mix);
            return new WorldOptions
            {
                Seed = 1000 + 77 * m, TeamSize = DemoRules.TeamSize(cfg), HumanTeam = TeamId.Azure, HumanClass = cls ?? (ClassId)(m % 5), Config = cfg,
                BotDifficulty = BotDifficulty.Easy, AllyBotDifficulty = BotDifficulty.Normal,
            };
        }

        /// <summary>A person who walks to the hill, stays there and swings at whoever is near, every other time too late.</summary>
        static void Play(World w, int seconds, Action<World> each)
        {
            InputFrame me = DemoKit.Still();
            BotFields ways = BotBrain.GetBotsState(w).Fields;
            DemoKit.Run(w, seconds * Hz, me, x =>
            {
                double tx = x.Map.Hill.X - x.X[0], tz = x.Map.Hill.Z - x.Z[0];
                me.MoveX = me.MoveZ = 0;
                if (tx * tx + tz * tz > 9 && BotFields.FlowStepAt(ways, x, BotFields.FieldHill, x.X[0], x.Z[0], out FlowStep step)) { me.MoveX = step.X; me.MoveZ = step.Z; }
                double closest = 9;
                me.Attack = false;
                for (int i = x.ActorCount / 2; i < x.ActorCount; i++)
                {
                    if (!x.Actors[i].Alive || DemoHooks.Benched(x, i) || Way2(x, i) > closest) continue;
                    closest = Way2(x, i);
                    me.AimX = x.X[i];
                    me.AimZ = x.Z[i];
                    me.Attack = x.Tick % 30 < 2;
                }
                each(x);
            });
        }

        static double Way2(World w, int i) => (w.X[i] - w.X[0]) * (w.X[i] - w.X[0]) + (w.Z[i] - w.Z[0]) * (w.Z[i] - w.Z[0]);

        [Test]
        public void TheSettingsBeforeStayToChoose()
        {
            BotsDemoConfig third = new BotsDemoConfig(), now = new BotsDemoConfig(), hard = new BotsDemoConfig(), gentle = new BotsDemoConfig();
            third.Play(BotMix.BalancedThird);
            now.Play(BotMix.Balanced);
            hard.Play(BotMix.Hard);
            gentle.Play(BotMix.Gentle);
            Assert.AreEqual((0.0, 0.0, 0.0, 0.0, 0, false, false), (third.FirstLife, third.ScoutFarmer, third.MeetBack, third.LetGoNear, third.FirstFriends, third.ScoutStays, third.MeetOwners));
            Assert.AreEqual((15.0, 8.0, 12.0, true, -12.5, 2.0, 4.0, 3.0, 0.0), (third.CallBehind, third.ScoutAfter, third.LetGoAfter, third.VisitRound, third.FollowFrom, third.FollowStep, third.FollowBack, third.FollowEvery, third.FollowAfter));
            Assert.Greater(now.FirstLife, 0);
            Assert.Greater(gentle.FirstLife, 0);
            Assert.AreEqual(0, hard.FirstLife, "Hard is hard from the first second");
            Assert.AreEqual((0, 0.0, 0.0), (hard.FirstFriends, hard.MeetBack, hard.ScoutFarmer));
            now.Play(BotMix.BalancedThird);
            foreach (System.Reflection.FieldInfo f in typeof(BotsDemoConfig).GetFields()) Assert.AreEqual(f.GetValue(third), f.GetValue(now), f.Name + " after another setting");
        }

        /// <summary>Steps of the first life in which two or more of them fight him: a fighter thinks a few times a second, so not quite none.</summary>
        [Test]
        public void OneEnemyAtATimeFightsHim()
        {
            double[] share = new double[2];
            for (int arm = 0; arm < 2; arm++)
            {
                int crowd = 0, some = 0;
                for (int m = 0; m < 15; m++)
                {
                    bool over = false;
                    World w = Match(m, arm == 0 ? BotMix.BalancedThird : BotMix.Balanced);
                    BotsState st = BotBrain.GetBotsState(w);
                    int head = w.EventHead;
                    Play(w, 60, x =>
                    {
                        for (; head < x.EventHead; head++) { SimEvent e = x.Events[head % World.EventCapacity]; over |= e.Type == SimEventType.Death && e.B == 0; }
                        if (over || !x.Actors[0].Alive) return;
                        int n = 0;
                        for (int i = x.ActorCount / 2; i < x.ActorCount; i++)
                            if (x.Actors[i].Alive && !DemoHooks.Benched(x, i) && x.Actors[i].AiState == AiState.Fight && st.Target[i] == 0 && Way2(x, i) <= 16) n++;
                        if (n > 0) some++;
                        if (n > 1) crowd++;
                    });
                }
                share[arm] = crowd / (double)Math.Max(1, some);
            }
            Console.WriteLine($"[first life] of the time somebody fights him, two or more, before | now: {100 * share[0]:0} | {100 * share[1]:0} %");
            Assert.LessOrEqual(share[1], 0.05);
            Assert.Less(share[1], share[0] * 0.25);
        }

        [Test]
        public void ASuccessComesBeforeADefeat()
        {
            int[] first = new int[2];
            double[] down = new double[2];
            const int n = 30;
            for (int arm = 0; arm < 2; arm++)
            {
                var fell = new List<double>();
                for (int m = 0; m < n; m++)
                {
                    double won = 999, lost = 999;
                    World w = Match(m, arm == 0 ? BotMix.BalancedThird : BotMix.Balanced);
                    int head = w.EventHead;
                    Play(w, 120, x =>
                    {
                        for (; head < x.EventHead; head++)
                        {
                            SimEvent e = x.Events[head % World.EventCapacity];
                            if (e.Type != SimEventType.Death) continue;
                            if (e.A == 0) lost = Math.Min(lost, x.Match.Time);
                            else if (e.B == 0) won = Math.Min(won, x.Match.Time);
                        }
                    });
                    if (won < lost) first[arm]++;
                    fell.Add(lost);
                }
                fell.Sort();
                down[arm] = fell[n / 2];
            }
            Console.WriteLine($"[first life] of {n} who stand on the hill and swing, a knock-out before a defeat, before | now: {first[0]} | {first[1]}; first defeat after {down[0]:0} | {down[1]:0} s (the middle one)");
            Assert.GreaterOrEqual(first[1], n * 0.7);
            Assert.Greater(first[1], first[0]);
            Assert.Greater(down[1], down[0] + 10);
        }

        /// <summary>It ends: by the clock, or at the third knock-out.</summary>
        [Test]
        public void ItIsOverAfterAMinuteOrThreeKnockOuts()
        {
            World w = Match(0, BotMix.Balanced);
            DemoKit.Run(w, Hz, DemoKit.Still());
            Assert.IsTrue(DemoHooks.FirstLife(w));
            World.PushEvent(w, SimEventType.Death, 11, 0, 0, 0, 0);
            DemoKit.Run(w, 1, DemoKit.Still());
            World.PushEvent(w, SimEventType.Death, 12, 0, 0, 0, 0);
            World.PushEvent(w, SimEventType.Death, 13, 0, 0, 0, 0);
            DemoKit.Run(w, 1, DemoKit.Still());
            Assert.IsFalse(DemoHooks.FirstLife(w), "three knock-outs");
            w = Match(0, BotMix.Balanced);
            DemoKit.Run(w, 59 * Hz, DemoKit.Still());
            Assert.IsTrue(DemoHooks.FirstLife(w));
            DemoKit.Run(w, 2 * Hz, DemoKit.Still());
            Assert.IsFalse(DemoHooks.FirstLife(w), "a minute");
            World h = Match(0, BotMix.Hard);
            DemoKit.Run(h, Hz, DemoKit.Still());
            Assert.IsFalse(DemoHooks.FirstLife(h));
        }

        /// <summary>Both sides start level; the seat of the player himself is never touched; later his friends are what they were.</summary>
        [Test]
        public void HisFriendsStartLevelWithTheEnemies()
        {
            World w = Match(1, BotMix.Balanced);
            DemoKit.Run(w, Hz);
            Assert.AreEqual(BotDifficulty.Normal, BotSkill.Of(w, 0), "the player's own seat");
            for (int i = 1; i < w.ActorCount; i++) if (!DemoHooks.Benched(w, i)) Assert.AreEqual(BotDifficulty.Easy, BotSkill.Of(w, i), "fighter " + i);
            DemoKit.Run(w, 150 * Hz);
            for (int i = 0; i < w.ActorCount / 2; i++) if (!DemoHooks.Benched(w, i)) Assert.AreEqual(BotDifficulty.Normal, BotSkill.Of(w, i), "friend " + i);
        }

        /// <summary>Back from a knock-out while the hill is theirs: how often somebody is there for him on the way, still 12 u from the middle.</summary>
        [Test]
        public void SomebodyMeetsHimOnTheWayBack()
        {
            double[] share = new double[2];
            for (int arm = 0; arm < 2; arm++)
            {
                int ways = 0, met = 0;
                for (int m = 0; m < 12; m++)
                {
                    World w = Match(m, arm == 0 ? BotMix.BalancedThird : BotMix.Balanced);
                    bool was = true, back = false;
                    Play(w, 240, x =>
                    {
                        bool up = x.Actors[0].Alive;
                        if (up && !was) back = true;
                        was = up;
                        if (!up) back = false;
                        double hx = x.X[0] - x.Map.Hill.X, hz = x.Z[0] - x.Map.Hill.Z, d2 = hx * hx + hz * hz;
                        if (!back || d2 > 484) return;   // from 22 u on
                        if (x.Match.HillState != HillState.Crimson) { if (d2 > 400) back = false; return; }
                        bool there = false;
                        for (int i = x.ActorCount / 2; i < x.ActorCount && !there; i++) there = x.Actors[i].Alive && !DemoHooks.Benched(x, i) && Way2(x, i) <= 64;
                        if (!there && d2 > 144) return;
                        back = false;
                        ways++;
                        if (there) met++;
                    });
                }
                share[arm] = met / (double)Math.Max(1, ways);
                Console.WriteLine($"[first life] {(arm == 0 ? "before" : "now")}: back from a knock-out to a hill that is theirs, {met} of {ways} times somebody met him on the way");
            }
            Assert.Greater(share[1], share[0] + 0.1);
        }

        /// <summary>A Farmer who comes to the egg with his first load finds an enemy there or sees one come.</summary>
        [Test]
        public void AFarmersFirstFoodIsFoughtFor()
        {
            int[] soon = new int[2];
            for (int arm = 0; arm < 2; arm++)
            {
                for (int m = 0; m < 15; m++)
                {
                    World w = Match(m, arm == 0 ? BotMix.BalancedThird : BotMix.Balanced, ClassId.Farmer);
                    double first = 99, at = 15 + m % 5 * 3;   // a quick one comes after 15 s, a slow one after 27
                    DemoKit.Run(w, 60 * Hz, DemoKit.Still(), x =>
                    {
                        if (x.Match.Time >= 5 && first > 90 && x.Actors[0].Alive) { x.X[0] = x.Match.Time < at ? 24 : 53; x.Z[0] = x.Match.Time < at ? 16 : 8; }
                        for (int i = x.ActorCount / 2; i < x.ActorCount && first > 90; i++)
                            if (x.Actors[i].Alive && !DemoHooks.Benched(x, i) && Way2(x, i) <= 64) first = x.Match.Time;
                    });
                    if (first <= at + 2) soon[arm]++;
                }
            }
            Console.WriteLine($"[first life] a Farmer at the egg with his first food after 15 to 27 s: an enemy near him within 2 s, before | now: {soon[0]} | {soon[1]} of 15");
            Assert.GreaterOrEqual(soon[1], 10);
            Assert.GreaterOrEqual(soon[1], soon[0]);
        }

        [Test]
        public void TheSameMatchTwiceIsTheSameMatch()
        {
            World a = Match(3, BotMix.Balanced), b = Match(3, BotMix.Balanced);
            DemoKit.Run(a, 120 * Hz);
            DemoKit.Run(b, 120 * Hz);
            Assert.AreEqual(StateHash.Of(a), StateHash.Of(b));
        }
    }
}
