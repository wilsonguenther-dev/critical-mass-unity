using System;
using System.Collections.Generic;
using CriticalMass.Net;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>The first two minutes: every seat meets somebody soon, and a strong start of one side wakes up the other.</summary>
    public sealed class FirstTwoMinutesTests
    {
        const int Hz = 30;

        static Action<GameConfig> As(BotMix mix) => k => k.Depth.Demo.Bots.Play(mix);

        [Test]
        public void TheSettingsBeforeStayToChoose()
        {
            BotsDemoConfig first = new BotsDemoConfig(), second = new BotsDemoConfig(), now = new BotsDemoConfig();
            first.Play(BotMix.BalancedBefore);
            second.Play(BotMix.BalancedSecond);
            now.Play(BotMix.Balanced);
            Assert.AreEqual((0.0, 0.0, 60.0), (first.CallBehind, first.ScoutAfter, first.FollowAfter));
            Assert.AreEqual((0.0, 0.0, 60.0), (second.CallBehind, second.ScoutAfter, second.FollowAfter));
            Assert.AreEqual((10, 10.0, 2.5, 6.0, 5.0, 4.0, 3.0, 6.0), (second.FollowMost, second.FollowFrom, second.FollowStep, second.FollowBack, second.FollowEvery, second.VisitAfter, second.VisitRest, second.VisitStay));
            Assert.IsTrue(second.FightOn && second.Regroup && second.VisitBySight);
            Assert.IsFalse(first.VisitRound || second.VisitRound);
            Assert.AreEqual((0.0, 0.0), (first.LetGoAfter, second.LetGoAfter));
            Assert.IsTrue(now.VisitRound && now.LetGoAfter > 0);
            Assert.Greater(now.CallBehind, 0);
            Assert.Greater(now.ScoutAfter, 0);
            now.Play(BotMix.BalancedBefore);
            foreach (System.Reflection.FieldInfo f in typeof(BotsDemoConfig).GetFields()) Assert.AreEqual(f.GetValue(first), f.GetValue(now), f.Name + " after another setting");
        }

        /// <summary>Both sides by the same rule: behind by CallBehind everybody comes, until it is half of that; never after the hatch.</summary>
        [TestCase(TeamId.Azure)]
        [TestCase(TeamId.Crimson)]
        public void TheSideThatIsBehindComesToTheHill(TeamId behind)
        {
            World w = DemoKit.Sandbox(1000, tweak: As(BotMix.Balanced));
            BotsState st = BotBrain.GetBotsState(w);
            double call = DemoHooks.Cfg(w).Bots.CallBehind;
            DemoKit.Run(w, 5 * Hz);
            Assert.Greater(Feeders(w, st, behind), 0, "somebody feeds the egg at the start");
            TeamId ahead = behind == TeamId.Azure ? TeamId.Crimson : TeamId.Azure;
            void Hold(double lead, int seconds) => DemoKit.Run(w, seconds * Hz, null, x => { x.Match.HillSeconds[behind] = 20; x.Match.HillSeconds[ahead] = 20 + lead; });
            Hold(call - 1, 2);
            Assert.IsFalse(w.Demo.Bots.Called[(int)behind]);
            Hold(call + 1, 12);
            Assert.IsTrue(w.Demo.Bots.Called[(int)behind]);
            Assert.IsFalse(w.Demo.Bots.Called[(int)ahead], "only the side that is behind");
            Assert.LessOrEqual(Feeders(w, st, behind), DemoHooks.Cfg(w).Bots.CallLeaves, "they left the egg");
            Hold(call / 2 + 1, 2);
            Assert.IsTrue(w.Demo.Bots.Called[(int)behind], "not at the first point");
            Hold(call / 2 - 1, 2);
            Assert.IsFalse(w.Demo.Bots.Called[(int)behind]);
            w.Match.Hatched = true;
            Hold(call + 20, 1);
            Assert.IsFalse(w.Demo.Bots.Called[(int)behind], "after the hatch there is no egg to leave");
        }

        static int Feeders(World w, BotsState st, TeamId team)
        {
            int n = 0;
            for (int i = 1; i < w.ActorCount; i++)
                if (w.Actors[i].Team == team && w.Actors[i].Alive && !DemoHooks.Benched(w, i) && st.Role[i] == BotsState.RoleKaiju && w.Actors[i].CarryAmount == 0) n++;
            return n;
        }

        /// <summary>A person who stands at the bush nearest the egg from the fifth second on, and whom nobody has seen: one of them comes to look.
        /// Nobody came before.</summary>
        [Test]
        public void TheOneNobodyHasSeenIsLookedFor()
        {
            var met = new List<double>[] { new List<double>(), new List<double>() };
            for (int arm = 0; arm < 2; arm++)
                for (int m = 0; m < 15; m++)
                {
                    World w = DemoKit.Sandbox(1000 + 77 * m, ClassId.Farmer, As(arm == 0 ? BotMix.BalancedSecond : BotMix.Balanced));
                    double first = 99;
                    DemoKit.Run(w, 60 * Hz, DemoKit.Still(), x =>
                    {
                        if (x.Match.Time < 5) return;
                        if (first > 90 && x.Actors[0].Alive) { x.X[0] = 31; x.Z[0] = 22.5f; }
                        for (int i = x.ActorCount / 2; i < x.ActorCount && first > 90; i++)
                        {
                            double dx = x.X[i] - x.X[0], dz = x.Z[i] - x.Z[0];
                            if (x.Actors[i].Alive && !DemoHooks.Benched(x, i) && dx * dx + dz * dz <= 64) first = x.Match.Time;
                        }
                    });
                    met[arm].Add(first);
                }
            met[0].Sort();
            met[1].Sort();
            Console.WriteLine($"[first two minutes] alone at a bush, the first enemy after, before | now: {met[0][7]:0} | {met[1][7]:0} s (the middle one of 15; 99 = nobody within a minute)");
            Assert.Less(met[1][7], met[0][7]);
            Assert.LessOrEqual(met[1][7], 32);
        }

        /// <summary>A start of 35 points ahead after a minute and a half: the rule before, the exception since the enemies follow the score from the
        /// start; with the first life, which keeps them at Easy for a while, still less than half as often as before.</summary>
        [Test]
        public void AStrongStartWakesUpTheOtherSide([Values(BotMix.BalancedThird, BotMix.Balanced)] BotMix mix)
        {
            int[] far = new int[2];
            const int n = 24;
            for (int arm = 0; arm < 2; arm++)
                for (int m = 0; m < n; m++)
                {
                    World w = DemoKit.Sandbox(1000 + 77 * m, (ClassId)(m % 6), As(arm == 0 ? BotMix.BalancedSecond : mix));
                    DemoKit.Run(w, 90 * Hz);
                    if (Math.Abs(w.Match.HillSeconds.Azure - w.Match.HillSeconds.Crimson) >= 35) far[arm]++;
                }
            Console.WriteLine($"[first two minutes] 35 points apart after 90 s, of {n} matches, before | {mix}: {far[0]} | {far[1]}");
            if (mix == BotMix.BalancedThird) Assert.LessOrEqual(far[1], n / 6);
            Assert.Less(far[1], far[0] * 0.5);
        }

        [Test]
        public void NobodyIsFasterTougherOrHitsHarder()
        {
            World on = DemoKit.Sandbox(1077, tweak: As(BotMix.Balanced)), off = DemoKit.Sandbox(1077);
            DemoKit.Run(on, 120 * Hz);
            foreach (ClassId c in (ClassId[])Enum.GetValues(typeof(ClassId)))
            {
                ClassConfig a = on.Config.Class(c), b = off.Config.Class(c);
                foreach (System.Reflection.FieldInfo f in typeof(ClassConfig).GetFields())
                    if (f.FieldType.IsValueType) Assert.AreEqual(f.GetValue(b), f.GetValue(a), c + " " + f.Name);
            }
            for (int i = 0; i < on.ActorCount; i++) if (on.Actors[i].Cls == off.Actors[i].Cls) Assert.AreEqual(off.Actors[i].MaxHp, on.Actors[i].MaxHp);
        }

        [Test]
        public void TheSameMatchTwiceIsTheSameMatch()
        {
            World a = DemoKit.Sandbox(1231, ClassId.Farmer, As(BotMix.Balanced)), b = DemoKit.Sandbox(1231, ClassId.Farmer, As(BotMix.Balanced));
            DemoKit.Run(a, 120 * Hz);
            DemoKit.Run(b, 120 * Hz);
            Assert.AreEqual(StateHash.Of(a), StateHash.Of(b));
        }
    }
}
