using System;
using CriticalMass.Net;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>The kaiju wakes up before it fights (DemoConfig.Waking, off).</summary>
    public sealed class WakingTests
    {
        static World Match(int seed, bool on) => DemoKit.Sandbox(seed, ClassId.Warrior, c => { c.Depth.Demo.Waking.On = on; c.Depth.Demo.Bots.Play(BotMix.Balanced); }, BotDifficulty.Normal);

        static World Hatched(int seed, bool on)
        {
            World w = Match(seed, on);
            while (!w.Match.Hatched) DemoKit.Run(w, 1);
            return w;
        }

        [Test]
        public void ItIsOffAndThenNothingOfItIsInAnyFingerprint()
        {
            Assert.IsFalse(new DemoConfig().Waking.On);
            World w = DemoKit.Sandbox();
            Assert.IsNull(w.Demo.Waking, "nothing is made, so nothing is hashed");
            Assert.IsTrue(DemoHooks.KaijuAwake(w));
            Assert.IsNaN(DemoHooks.GrowingFor(w, 0));
            GameConfig a = GameConfig.CreateDefault(), b = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(a);
            DemoRules.ApplySandbox(b);
            b.Depth.Demo.Waking.Seconds = 1;
            Assert.AreEqual(ConfigHash.Of(a), ConfigHash.Of(b), "off: its numbers are in no fingerprint");
            b.Depth.Demo.Waking.On = true;
            Assert.AreNotEqual(ConfigHash.Of(a), ConfigHash.Of(b), "on: they are");
            World normal = DemoKit.Normal(4242, c => c.Depth.Demo.Waking.On = true);
            Assert.IsTrue(DemoHooks.KaijuAwake(normal), "no normal match has it");
        }

        [TestCase(3)] [TestCase(7)] [TestCase(11)] [TestCase(23)]
        public void WhileItWakesItNeitherStrikesNorChases(int seed)
        {
            World w = Hatched(seed, true);
            WakingDemoConfig c = w.Config.Depth.Demo.Waking;
            double hatch = w.Match.Time, x0 = w.Kaiju.X, z0 = w.Kaiju.Z, grew = -1;
            int calm = 0;
            bool struckLast = false;
            DemoKit.Run(w, 20 * 30, null, x =>
            {
                Kaiju k = x.Kaiju;
                double since = x.Match.Time - hatch, step = Math.Sqrt((k.X - k.PrevX) * (k.X - k.PrevX) + (k.Z - k.PrevZ) * (k.Z - k.PrevZ));
                if (x.Demo.Waking.GrowsFrom >= 0 && grew < 0) grew = x.Demo.Waking.GrowsFrom - hatch;
                if (DemoHooks.KaijuAwake(x)) return;
                calm++;
                // A blow begun before its time to grow still lands, and the growing up waits for it.
                bool strikes = k.TelegraphIn > 0 || k.MeleeWindupIn > 0, struck = struckLast;
                struckLast = strikes;
                if (!strikes && !struck) Assert.AreEqual(-1, k.TargetId, "it goes for nobody, " + since);
                if (since < c.Seconds) Assert.IsFalse(k.TelegraphIn > 0 || k.MeleeWindupIn > 0, "no blow, " + since);
                if (x.Demo.Waking.GrowsFrom >= 0) Assert.IsFalse(k.TelegraphIn > 0 || k.MeleeWindupIn > 0, "no blow while it grows, " + since);
                if (since < c.Stands - 0.1) Assert.Less(Math.Sqrt((k.X - x0) * (k.X - x0) + (k.Z - z0) * (k.Z - z0)), 1.5, "it stands where it came out (people may push it)");
            });
            Assert.GreaterOrEqual(grew, c.GrowsAt - 0.05);
            Assert.Less(grew, c.GrowsAt + 3, "it grows up soon after its time");
            Assert.Greater(calm, 9 * 30);
            Assert.IsTrue(DemoHooks.KaijuAwake(w), "then it is awake");
        }

        [Test]
        public void ItsFirstStepsAfterTheRoarAreUnsureAndItStrikesWhenTheyAreFirm()
        {
            int walked = 0;
            foreach (int seed in new[] { 3, 7, 11 })
            {
                World w = Hatched(seed, true);
                WakingDemoConfig c = w.Config.Depth.Demo.Waking;
                double was = 0, before = 0;
                DemoKit.Run(w, 20 * 30, null, x =>
                {
                    Kaiju k = x.Kaiju;
                    double firm = DemoHooks.KaijuFirm(x, x.Match.Time), step = Math.Sqrt((k.X - k.PrevX) * (k.X - k.PrevX) + (k.Z - k.PrevZ) * (k.Z - k.PrevZ)) * x.Config.SimHz;
                    if (k.KoIn > 0 || x.Demo.Waking.GrowsFrom < 0) return;
                    Assert.GreaterOrEqual(firm, was);
                    was = firm;
                    if (DemoHooks.KaijuAwake(x)) Assert.AreEqual(1, firm, "it strikes only when it is seen awake");
                    else Assert.Less(before, 1, "and from that tick on");
                    before = firm;
                    if (firm > 0 && firm < 1 && step > 0.5) walked++;
                    if (firm > 0 && firm < 1) Assert.Less(step, x.Config.Kaiju.MoveSpeed * (c.Pace + (1 - c.Pace) * firm) + 2.5, "slow (people may push it)");
                });
                Assert.AreEqual(1, was, "awake in the end");
            }
            Assert.Greater(walked, 30, "it does walk");
            Assert.IsNaN(DemoHooks.KaijuFirm(DemoKit.Sandbox(), 0), "no rule, no number");
        }

        [Test]
        public void KnockedOutBeforeItHasChangedItBeginsAgainWhenItIsUp()
        {
            World w = Hatched(7, true);
            WakingDemoConfig c = w.Config.Depth.Demo.Waking;
            while (w.Demo.Waking.GrowsFrom < 0) DemoKit.Run(w, 1);
            DemoKit.Run(w, 15);
            w.Kaiju.KoIn = 4;
            w.Kaiju.Hp = 0;
            DemoKit.Run(w, 30);
            Assert.Less(w.Demo.Waking.GrowsFrom, 0);
            while (w.Kaiju.KoIn > 0) DemoKit.Run(w, 1);
            double up = w.Match.Time;
            DemoKit.Run(w, 2);
            Assert.IsFalse(DemoHooks.KaijuAwake(w), "it gets up and does not strike before it has grown");
            DemoKit.Run(w, 45);
            Assert.AreEqual(up + c.AfterKo, w.Demo.Waking.GrowsFrom, 0.15);
        }
    }
}
