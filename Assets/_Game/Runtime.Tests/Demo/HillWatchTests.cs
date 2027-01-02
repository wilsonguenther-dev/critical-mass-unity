using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>Looking at the hill before you come back: off it changes nothing; on, the wait's parts come at their seconds, the glide
    /// stays under its speed, and the line says how the hill stands.</summary>
    public sealed class HillWatchTests
    {
        [TearDown]
        public void Back()
        {
            HillWatch.Override = null;
            HillWatch.Clear();
        }

        static World Sandbox()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            return World.CreateWorld(new WorldOptions { Config = cfg, Seed = 7, TeamSize = DemoRules.TeamSize(cfg) });
        }

        // ---- the switch

        [Test]
        public void ItWaitsForTheYesAndOffThereIsNoLine()
        {
            Assert.IsFalse(HillWatch.Default);
            Assert.AreEqual("-hillWatch", HillWatch.Flag);
            HillWatch.Override = false;
            Assert.IsFalse(HillWatch.On);
            World w = Sandbox();
            w.Match.HillCount.Azure = 2;
            w.Match.HillState = HillState.Azure;
            HillWatch.Read(w, TeamId.Crimson);
            Assert.AreEqual(string.Empty, HillWatch.Line, "off: the board has nothing new to show");
            HillWatch.Override = true;
            Assert.AreEqual("Azure holds the hill: Azure 2", HillWatch.Line, "flipped on in the match: it shows at once");
        }

        // ---- the timeline

        [Test]
        public void OffTheFighterIsWatchedTheWholeWait()
        {
            for (double t = 0; t <= 5; t += 0.25) Assert.AreEqual(HillPhase.Fighter, HillWatch.PhaseAt(false, true, t, 1.2), "at " + t);
        }

        [Test]
        public void OnTheFirstSecondsAreTheFighterThenTheGlideThenTheHill()
        {
            Assert.AreEqual(2.5, HillWatch.FighterSeconds);
            Assert.AreEqual(HillPhase.Fighter, HillWatch.PhaseAt(true, true, 0, 1.2));
            Assert.AreEqual(HillPhase.Fighter, HillWatch.PhaseAt(true, true, 1, 1.2));
            Assert.AreEqual(HillPhase.Fighter, HillWatch.PhaseAt(true, true, 2.49, 1.2));
            Assert.AreEqual(HillPhase.Glide, HillWatch.PhaseAt(true, true, 2.5, 1.2));
            Assert.AreEqual(HillPhase.Glide, HillWatch.PhaseAt(true, true, 3.69, 1.2));
            Assert.AreEqual(HillPhase.Rest, HillWatch.PhaseAt(true, true, 3.71, 1.2));
            Assert.AreEqual(HillPhase.Rest, HillWatch.PhaseAt(true, true, 4.9, 1.2));
            Assert.AreEqual(HillPhase.Fighter, HillWatch.PhaseAt(true, false, 4, 1.2), "no time to arrive: it stays on the fighter");
        }

        [Test]
        public void WithReducedMotionItIsACutAtTheSameSecond()
        {
            var p = new HillPlan();
            p.Decide(0, 0, 20, 0, true, 2.5, 100);
            Assert.IsTrue(p.Leaves);
            Assert.IsTrue(p.Cut);
            Assert.AreEqual(0, p.Seconds);
            p.Point(0, out double x, out double z);
            Assert.AreEqual(20, x, 1e-9, "at the hill in the first frame");
            Assert.AreEqual(0, z, 1e-9);
            Assert.AreEqual(HillPhase.Fighter, HillWatch.PhaseAt(true, p.Leaves, 2.4, p.Seconds));
            Assert.AreEqual(HillPhase.Rest, HillWatch.PhaseAt(true, p.Leaves, 2.5, p.Seconds));
        }

        [Test]
        public void TheWholeGlideFitsTheRealWait()
        {
            double wait = GameConfig.CreateDefault().Respawn.DelaySeconds;
            Assert.LessOrEqual(HillWatch.FighterSeconds + HillWatch.MostSeconds + HillWatch.RestAtLeast, wait - 0.1 + 1e-9, "the longest glide still leaves the line a second, with a frame to spare");
            var p = new HillPlan();
            p.Decide(0, 0, 100, 0, false, wait - HillWatch.FighterSeconds - 0.05, double.PositiveInfinity);
            Assert.IsTrue(p.Leaves);
        }

        // ---- the plan

        [Test]
        public void NearTheHillItStaysFarItCutsCloserThenGlides()
        {
            var p = new HillPlan();
            p.Decide(1, 1, 3, 2, false, 2.5, 100);
            Assert.IsTrue(p.Leaves);
            Assert.IsFalse(p.Cut);
            p.Point(0.5, out double x, out double z);
            Assert.AreEqual(1, x, 1e-9, "on the hill already: the picture does not move");
            Assert.AreEqual(1, z, 1e-9);

            p.Decide(0, 0, 6, 0, false, 2.5, 100);
            Assert.IsFalse(p.Cut, "near: a glide from where it is");
            Assert.AreEqual(HillWatch.Seconds(6), p.Seconds, 1e-9);
            p.Point(0, out x, out _);
            Assert.AreEqual(0, x, 1e-9);
            p.Point(p.Seconds, out x, out _);
            Assert.AreEqual(6, x, 1e-9);

            p.Decide(0, 0, 0, 40, false, 2.5, 100);
            Assert.IsTrue(p.Cut, "far: a cut first");
            Assert.AreEqual(40 - HillWatch.MostTravel, p.FromZ, 1e-9);
            Assert.AreEqual(HillWatch.MostSeconds, p.Seconds, 1e-9);
        }

        [Test]
        public void TooLittleOfTheWaitOrTheMatchLeftItStaysOnTheFighter()
        {
            var p = new HillPlan();
            p.Decide(0, 0, 0, 40, false, 2.3, 100);
            Assert.IsFalse(p.Leaves, "the wait ends before the line can be read");
            p.Decide(0, 0, 0, 40, false, 2.5, 1.5);
            Assert.IsFalse(p.Leaves, "the match ends first");
            p.Decide(0, 0, 0, 40, true, 1.0, 100);
            Assert.IsTrue(p.Leaves, "a cut needs only the time to read");
            p.Reset();
            Assert.IsFalse(p.Decided);
            Assert.IsFalse(p.Leaves);
        }

        [Test]
        public void TheGlideNeverGoesPastItsTopSpeed()
        {
            Assert.AreEqual(0, HillWatch.Ease(0));
            Assert.AreEqual(1, HillWatch.Ease(1));
            Assert.AreEqual(0.5, HillWatch.Ease(0.5), 1e-12);
            var p = new HillPlan();
            const double dt = 1.0 / 240;
            for (double d = HillWatch.StayWithin + 0.5; d <= 60; d += 0.5)
            {
                p.Decide(0, 0, d, 0, false, 2.5, 100);
                Assert.LessOrEqual(p.Seconds, HillWatch.MostSeconds);
                Assert.GreaterOrEqual(p.Seconds, HillWatch.LeastSeconds);
                double was = p.FromX, top = 0;
                for (double t = dt; t <= p.Seconds + dt; t += dt)
                {
                    p.Point(t, out double x, out _);
                    double v = (x - was) / dt;
                    Assert.GreaterOrEqual(v, -1e-9, "it never goes back");
                    if (v > top) top = v;
                    was = x;
                }
                Assert.LessOrEqual(top, HillWatch.TopSpeed + 1e-6, "way " + d);
                Assert.AreEqual(d, was, 1e-9, "it ends on the hill");
            }
            // still at both ends: the first and the last step are tiny
            p.Decide(0, 0, 7, 0, false, 2.5, 100);
            p.Point(dt, out double first, out _);
            Assert.Less(first / dt, 0.01);
        }

        // ---- the words

        [Test]
        public void TheLineSaysHowTheHillStands()
        {
            Assert.AreEqual("Nobody is on the hill", HillWatch.Words(TeamId.Crimson, HillState.Neutral, 0, 0));
            Assert.AreEqual("Your side holds the hill: Crimson 2", HillWatch.Words(TeamId.Crimson, HillState.Crimson, 0, 2));
            Assert.AreEqual("Your side holds the hill: Crimson 3, Azure 1", HillWatch.Words(TeamId.Crimson, HillState.Crimson, 1, 3));
            Assert.AreEqual("Azure holds the hill: Azure 3, Crimson 1", HillWatch.Words(TeamId.Crimson, HillState.Azure, 3, 1));
            Assert.AreEqual("Azure holds the hill: Azure 1, Crimson 1", HillWatch.Words(TeamId.Crimson, HillState.Azure, 1, 1), "a Warrior counts double: the rules' owner, the real bodies");
            Assert.AreEqual("Crimson holds the hill: Crimson 4", HillWatch.Words(TeamId.Azure, HillState.Crimson, 0, 4));
            Assert.AreEqual("Tied, nobody scores: Azure 2, Crimson 2", HillWatch.Words(TeamId.Azure, HillState.Contested, 2, 2));
            Assert.AreEqual("Nobody scores: Crimson 2", HillWatch.Words(TeamId.Azure, HillState.Neutral, 0, 2), "bodies on a hill that does not score");
            Assert.LessOrEqual(HillWatch.Words(TeamId.Crimson, HillState.Crimson, 15, 16).Length, 46, "one line, even with everybody there");
        }

        [Test]
        public void TheLineIsBuiltOnlyWhenTheHillChanges()
        {
            HillWatch.Override = true;
            World w = Sandbox();
            w.Match.HillCount.Azure = 3;
            w.Match.HillCount.Crimson = 1;
            w.Match.HillState = HillState.Azure;
            HillWatch.Read(w, TeamId.Azure);
            string first = HillWatch.Line;
            Assert.AreEqual("Your side holds the hill: Azure 3, Crimson 1", first);
            HillWatch.Read(w, TeamId.Azure);
            Assert.AreSame(first, HillWatch.Line, "nothing changed: the same string");
            w.Match.HillCount.Crimson = 3;
            w.Match.HillState = HillState.Contested;
            HillWatch.Read(w, TeamId.Azure);
            Assert.AreEqual("Tied, nobody scores: Azure 3, Crimson 3", HillWatch.Line, "it follows the hill while the picture rests there");
            HillWatch.Clear();
            Assert.AreEqual(string.Empty, HillWatch.Line);
        }
    }
}
