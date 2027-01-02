using CriticalMass.Runtime.Camera;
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
            ViewZoom.Watch(1);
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

        // ---- the framing: the whole hill clear of the board (the integrator saw the board cover its lower half)

        static readonly int[,] Sizes = { { 1280, 720 }, { 1920, 1080 }, { 2560, 1080 }, { 3440, 1440 } };

        [Test]
        public void TheWholeHillAndItsFightersClearTheBoardAtEverySize()
        {
            double r = GameConfig.CreateDefault().Hill.Radius;
            foreach (double boardTop in new[] { HillFrame.BoardTopRef, 478.0, HillFrame.BoardTopTvRef })
                for (int i = 0; i < Sizes.GetLength(0); i++)
                {
                    double w = Sizes[i, 0], h = Sizes[i, 1], aspect = w / h;
                    HillFrame.Band(w, h, boardTop, out double top, out double bottom);
                    string at = w + "x" + h + " board at " + boardTop;
                    Assert.IsTrue(HillFrame.Solve(aspect, top, bottom, r, GameplayCamera.Distance, true, out double c, out double back), at);
                    Assert.LessOrEqual(back, HillFrame.MostBack + 1e-9, at);
                    HillFrame.Span(c, r, GameplayCamera.Distance * back, aspect, out double hillTop, out double hillBottom, out double side);
                    Assert.Less(hillBottom, bottom - HillFrame.Margin + 1e-6, "the hill's lowest point is over the board: " + at);
                    Assert.Greater(hillTop, top + HillFrame.Margin - 1e-6, "and under the top panels: " + at);
                    Assert.Less(side, 1.0, "and inside the sides: " + at);
                    Assert.Less(hillBottom * h, boardTop * h / 1080.0 + 0.5, "in pixels too: " + at);
                }
        }

        [Test]
        public void TheBoardIsTheSameShareOfTheHeightAtEverySize()
        {
            HillFrame.Band(1920, 1080, HillFrame.BoardTopRef, out double top, out double bottom);
            for (int i = 0; i < Sizes.GetLength(0); i++)
            {
                HillFrame.Band(Sizes[i, 0], Sizes[i, 1], HillFrame.BoardTopRef, out double t, out double b);
                Assert.AreEqual(top, t, 1e-9);
                Assert.AreEqual(bottom, b, 1e-9);
            }
        }

        [Test]
        public void WithoutTheCamerasHookItOnlyMovesTheHillUp()
        {
            HillFrame.Band(1920, 1080, HillFrame.BoardTopRef, out double top, out double bottom);
            bool fits = HillFrame.Solve(16.0 / 9, top, bottom, 6, GameplayCamera.Distance, false, out double c, out double back);
            Assert.AreEqual(1, back, "it does not stand back by itself");
            Assert.IsFalse(fits, "at the match's own distance the hill is taller than the room over the board");
            HillFrame.Span(c, 6, GameplayCamera.Distance, 16.0 / 9, out double t, out double b, out _);
            Assert.AreEqual((top + bottom) * 0.5, (t + b) * 0.5, 1e-4, "its middle is in the middle of the free part");
            Assert.Greater(c, CameraFollowTarget.WatchNearer, "higher than where it stood before");
        }

        [Test]
        public void StandingBackIsCalmAndSettlesOnce()
        {
            var p = new HillPlan();
            const double dt = 1.0 / 240;
            for (double back = 1.1; back <= HillFrame.MostBack + 1e-9; back += 0.2)
            {
                p.Decide(0, 0, 6, 0, false, 2.5 - 0.05, 100, back);
                Assert.IsTrue(p.Leaves, "back " + back);
                Assert.LessOrEqual(p.Seconds, HillWatch.MostSeconds);
                Assert.AreEqual(1, p.BackAt(0), 1e-12);
                Assert.AreEqual(back, p.BackAt(p.Seconds), 1e-9);
                double was = 1;
                for (double t = dt; t <= p.Seconds + dt; t += dt)
                {
                    double now = p.BackAt(t);
                    Assert.GreaterOrEqual(now, was - 1e-12, "it only goes back, never in and out");
                    Assert.LessOrEqual(System.Math.Log(now / was) / dt, HillWatch.PullRate + 1e-3, "back " + back + " at " + t);
                    was = now;
                }
            }
            p.Decide(0, 0, 1, 0, false, 2.5, 100, 2);
            Assert.Greater(p.Seconds, 0, "near the hill it still glides when it stands back");
            p.Decide(0, 0, 20, 0, true, 2.5, 100, 2);
            Assert.IsTrue(p.Cut);
            Assert.AreEqual(2, p.BackAt(0), 1e-12, "reduced motion: at once");
            p.Reset();
            Assert.AreEqual(1, p.Back);
        }

        // ---- the words

        [Test]
        public void TheLineSaysHowTheHillStands()
        {
            Assert.AreEqual("Nobody is on the hill", HillWatch.Words(TeamId.Crimson, HillState.Neutral, 0, 0));
            Assert.AreEqual("Your team holds the hill: Crimson 2", HillWatch.Words(TeamId.Crimson, HillState.Crimson, 0, 2));
            Assert.AreEqual("Your team holds the hill: Crimson 3, Azure 1", HillWatch.Words(TeamId.Crimson, HillState.Crimson, 1, 3));
            Assert.AreEqual("Azure holds the hill: Azure 3, Crimson 1", HillWatch.Words(TeamId.Crimson, HillState.Azure, 3, 1));
            Assert.AreEqual("Azure holds the hill: Azure 1, Crimson 1", HillWatch.Words(TeamId.Crimson, HillState.Azure, 1, 1), "a Warrior counts double: the rules' owner, the real bodies");
            Assert.AreEqual("Crimson holds the hill: Crimson 4", HillWatch.Words(TeamId.Azure, HillState.Crimson, 0, 4));
            Assert.AreEqual("Even: nobody scores: Azure 2, Crimson 2", HillWatch.Words(TeamId.Azure, HillState.Contested, 2, 2));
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
            Assert.AreEqual("Your team holds the hill: Azure 3, Crimson 1", first);
            HillWatch.Read(w, TeamId.Azure);
            Assert.AreSame(first, HillWatch.Line, "nothing changed: the same string");
            w.Match.HillCount.Crimson = 3;
            w.Match.HillState = HillState.Contested;
            HillWatch.Read(w, TeamId.Azure);
            Assert.AreEqual("Even: nobody scores: Azure 3, Crimson 3", HillWatch.Line, "it follows the hill while the picture rests there");
            HillWatch.Clear();
            Assert.AreEqual(string.Empty, HillWatch.Line);
        }

        // ---- the picture of the hill

        [Test]
        public void OnlyWhoTheBoardCountsIsShownAndOnlyWhileThePictureIsThere()
        {
            World w = Sandbox();
            int inside = w.ActorCount - 1, rim = w.ActorCount - 2;
            w.Actors[inside].Alive = w.Actors[rim].Alive = true;   // the sandbox's other places stand empty
            double r = w.Config.Hill.Radius;
            w.X[inside] = w.Map.Hill.X + r * 0.5;
            w.Z[inside] = w.Map.Hill.Z;
            w.X[rim] = w.Map.Hill.X + r;
            w.Z[rim] = w.Map.Hill.Z;
            HillWatch.Override = true;
            Assert.IsFalse(HillWatch.Shows(w, inside), "the picture is still on the fighter");
            HillWatch.Read(w, TeamId.Azure);
            Assert.IsTrue(HillWatch.AtHill);
            Assert.IsTrue(HillWatch.Shows(w, inside));
            Assert.IsFalse(HillWatch.Shows(w, rim), "on the line is not in the ring, as the score counts");
            Assert.IsFalse(HillWatch.Shows(w, w.ActorCount), "nobody");
            w.Actors[inside].Alive = false;
            Assert.IsFalse(HillWatch.Shows(w, inside), "knocked out: not counted, not shown");
            w.Actors[inside].Alive = true;
            HillWatch.Override = false;
            Assert.IsFalse(HillWatch.Shows(w, inside), "off: as before");
            HillWatch.Override = true;
            HillWatch.Clear();
            Assert.IsFalse(HillWatch.Shows(w, inside), "the wait is over");
        }

        [Test]
        public void TheShadowsReachAsFarAsThePictureAndAreGivenBack()
        {
            UnityEngine.Rendering.RenderPipelineAsset asset = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            System.Reflection.PropertyInfo reach = asset != null ? asset.GetType().GetProperty("shadowDistance") : null;   // this assembly does not know the pipeline's own types
            if (reach == null) Assert.Ignore("no render pipeline with shadows here");
            float Now() => (float)reach.GetValue(asset);
            ViewZoom.Watch(1);
            float was = Now();
            try
            {
                ViewZoom.Watch(1.75);
                Assert.AreEqual(was * 1.75f, Now(), 1e-3f);
                ViewZoom.Watch(1.75);
                Assert.AreEqual(was * 1.75f, Now(), 1e-3f, "asked twice it is not twice as far");
                ViewZoom.Watch(1);
                Assert.AreEqual(was, Now(), 0f, "the wait is over");
                ViewZoom.Watch(1.75);
                ViewZoom.Leave();
                Assert.AreEqual(was, Now(), 0f, "the camera goes, with the match or the scene");
                ViewZoom.Watch(0.5);
                Assert.AreEqual(was, Now(), 0f, "never nearer");
            }
            finally
            {
                ViewZoom.Watch(1);
                reach.SetValue(asset, was);
            }
        }
    }
}
