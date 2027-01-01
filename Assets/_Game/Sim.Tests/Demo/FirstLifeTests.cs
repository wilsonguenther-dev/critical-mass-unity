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
            foreach (BotsDemoConfig old in new[] { third, hard }) Assert.AreEqual((0.0, 0.0, 0.0, 0.0), (old.FarmerCare, old.FarmerRuns, old.FarmerHelp, old.FarmerSpare));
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

        /// <summary>Back from a knock-out to a hill that is theirs: he stands 22 u before it, slow as somebody who looks round first. How often an enemy
        /// is with him within eight seconds.</summary>
        [Test]
        public void SomebodyMeetsHimOnTheWayBack()
        {
            int[] met = new int[2];
            for (int arm = 0; arm < 2; arm++)
                for (int m = 0; m < 15; m++)
                {
                    World w = Match(m, arm == 0 ? BotMix.BalancedThird : BotMix.Balanced);
                    DemoKit.Run(w, 65 * Hz, DemoKit.Still());
                    Damage.ApplyDamage(w, 0, 10000, 11, w.X[0] + 1, w.Z[0]);
                    Assert.IsFalse(w.Actors[0].Alive);
                    double back = -1;
                    bool near = false;
                    DemoKit.Run(w, 60 * Hz, DemoKit.Still(), x =>
                    {
                        if (!x.Actors[0].Alive || near) return;
                        x.X[0] = 34;
                        x.Z[0] = 38;
                        if (back < 0) { if (x.Match.HillState == HillState.Crimson) back = x.Match.Time; else return; }
                        if (x.Match.Time > back + 8) return;
                        for (int i = x.ActorCount / 2; i < x.ActorCount && !near; i++) near = x.Actors[i].Alive && !DemoHooks.Benched(x, i) && Way2(x, i) <= 64;
                    });
                    if (near) met[arm]++;
                }
            Console.WriteLine($"[first life] back from a knock-out, an enemy with him within 8 s, before | now: {met[0]} | {met[1]} of 15");
            Assert.Greater(met[1], met[0]);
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

        /// <summary>A Farmer stands at his bush from second 25 on; the first time somebody is at him he is knocked out there. Back at the same bush, he is
        /// not knocked out again within a minute of it.</summary>
        [Test]
        public void NoSecondDefeatAtTheSameBushWithinAMinute()
        {
            int[] again = new int[2];
            for (int arm = 0; arm < 2; arm++)
                for (int m = 0; m < 12; m++)
                {
                    WorldOptions o = Options(m, BotMix.Balanced, ClassId.Farmer);
                    if (arm == 0) o.Config.Depth.Demo.Bots.FarmerSpare = 0;
                    World w = World.CreateWorld(o);
                    int down = -1;
                    bool was = true;
                    DemoKit.Run(w, 170 * Hz, DemoKit.Still(), x =>
                    {
                        bool up = x.Actors[0].Alive;
                        if (was && !up)
                        {
                            if (down >= 0 && x.Tick - down <= 60 * Hz) again[arm]++;
                            down = x.Tick;
                        }
                        was = up;
                        if (!up || x.Match.Time < 25) return;
                        x.X[0] = 31;
                        x.Z[0] = 22.5f;
                        if (down < 0 && x.Match.Time > 70) Damage.ApplyDamage(x, 0, 10000, 11, 32, 22.5f);
                    });
                }
            Console.WriteLine($"[first life] a Farmer who stands at his bush, second knock-outs there within a minute, 12 matches, before | now: {again[0]} | {again[1]}");
            Assert.AreEqual(0, again[1]);
            Assert.Greater(again[0], 0);
        }

        /// <summary>It is his quarrel if he strikes: that one may strike back, until he is nearly beaten; the others stay away.</summary>
        [Test]
        public void WhomHeStrikesThereStrikesBack()
        {
            World w = Match(1, BotMix.Balanced, ClassId.Farmer);
            DemoKit.Run(w, Hz, DemoKit.Still());
            BotsDemoState s = w.Demo.Bots;
            w.X[0] = 31; w.Z[0] = 22.5f;
            Assert.IsFalse(DemoHooks.Spared(w, 11), "never knocked out");
            s.DownX = 31; s.DownZ = 22.5; s.DownTick = w.Tick;
            Assert.IsTrue(DemoHooks.Spared(w, 11));
            s.Struck = 11; s.StruckTick = w.Tick;
            Assert.IsFalse(DemoHooks.Spared(w, 11));
            Assert.IsTrue(DemoHooks.Spared(w, 12));
            w.Actors[0].Hp = w.Actors[0].MaxHp * 0.3f;
            Assert.IsTrue(DemoHooks.Spared(w, 11));
            w.X[0] = (float)w.Map.Hill.X; w.Z[0] = (float)w.Map.Hill.Z;
            Assert.IsFalse(DemoHooks.Spared(w, 12), "never at the hill");
            w.X[0] = 31; w.Z[0] = 22.5f;
            s.DownTick = w.Tick - 71 * Hz;
            Assert.IsFalse(DemoHooks.Spared(w, 12), "a minute and a bit");
        }

        /// <summary>The Farmer stands at the bushes before the egg. Within ten seconds of an enemy being at him: is a friend within 10 u?</summary>
        [Test]
        public void AFriendComesToHelpTheFarmer()
        {
            int[] came = new int[2];
            for (int arm = 0; arm < 2; arm++)
                for (int m = 0; m < 15; m++)
                {
                    WorldOptions o = Options(m, BotMix.Balanced, ClassId.Farmer);
                    if (arm == 0) o.Config.Depth.Demo.Bots.FarmerHelp = 0;
                    World w = World.CreateWorld(o);
                    double at = -1;
                    bool friend = false;
                    DemoKit.Run(w, 90 * Hz, DemoKit.Still(), x =>
                    {
                        if (x.Match.Time < 12 || !x.Actors[0].Alive) return;
                        x.X[0] = 40;
                        x.Z[0] = 22.5f;
                        for (int i = 1; i < x.ActorCount; i++)
                        {
                            if (!x.Actors[i].Alive || DemoHooks.Benched(x, i)) continue;
                            if (i >= x.ActorCount / 2) { if (at < 0 && Way2(x, i) <= 64) at = x.Match.Time; }
                            else if (at >= 0 && x.Match.Time <= at + 10 && Way2(x, i) <= 100) friend = true;
                        }
                    });
                    if (friend) came[arm]++;
                }
            Console.WriteLine($"[first life] an enemy at the Farmer, a friend with him within 10 s, before | now: {came[0]} | {came[1]} of 15");
            Assert.Greater(came[1], came[0]);
        }

        /// <summary>He runs home as soon as an enemy is within 5 u: how often that one gives up, by the rule for runners alone.</summary>
        [Test]
        public void WhoRunsGetsAway()
        {
            int[] up = new int[2];
            for (int arm = 0; arm < 2; arm++)
                for (int m = 0; m < 15; m++)
                {
                    WorldOptions o = Options(m, BotMix.Balanced, ClassId.Farmer);
                    if (arm == 0) o.Config.Depth.Demo.Bots.FarmerRuns = 0;
                    World w = World.CreateWorld(o);
                    InputFrame me = DemoKit.Still();
                    double at = -1;
                    bool gave = false;
                    BotFields ways = BotBrain.GetBotsState(w).Fields;
                    DemoKit.Run(w, 90 * Hz, me, x =>
                    {
                        me.MoveX = me.MoveZ = 0;
                        if (x.Match.Time < 12 || !x.Actors[0].Alive) return;
                        if (at < 0) { x.X[0] = 40; x.Z[0] = 22.5f; }
                        for (int i = x.ActorCount / 2; i < x.ActorCount; i++)
                        {
                            if (!x.Actors[i].Alive || DemoHooks.Benched(x, i)) continue;
                            if (at < 0 && Way2(x, i) <= 25) at = x.Match.Time;
                            if (at >= 0 && x.Match.Time <= at + 8 && DemoHooks.LetsGo(x, i)) gave = true;
                        }
                        if (at < 0) return;
                        var pad = x.Map.Pads[0];
                        double dx = pad.X - x.X[0], dz = pad.Z - x.Z[0], d = Math.Sqrt(dx * dx + dz * dz);
                        if (d > 2) { me.MoveX = (float)(dx / d); me.MoveZ = (float)(dz / d); }
                    });
                    if (gave) up[arm]++;
                }
            Console.WriteLine($"[first life] the Farmer runs: the one behind him gives up within 8 s, before | now: {up[0]} | {up[1]} of 15");
            Assert.Greater(up[1], up[0]);
        }

        [Test]
        public void TheSameMatchTwiceIsTheSameMatch()
        {
            World a = Match(3, BotMix.Balanced, ClassId.Farmer), b = Match(3, BotMix.Balanced, ClassId.Farmer);
            DemoKit.Run(a, 120 * Hz);
            DemoKit.Run(b, 120 * Hz);
            Assert.AreEqual(StateHash.Of(a), StateHash.Of(b));
        }
    }
}
