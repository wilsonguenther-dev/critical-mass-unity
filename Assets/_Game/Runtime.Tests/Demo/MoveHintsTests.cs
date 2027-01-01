using System.Collections.Generic;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Style;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The jump and the dash are named when they help, twice at most, and never to somebody who has used them; the corner that waits for the
    /// owners covers nothing at any size.</summary>
    public sealed class MoveHintsTests
    {
        const double Dt = 1.0 / 60;

        [SetUp]
        public void SetUp() => TvSize.Override = false;

        [TearDown]
        public void TearDown()
        {
            TvSize.Override = null;
            MovesCorner.Override = null;
            EggRace.Override = null;
        }

        /// <summary>Plays so many seconds; gives back for how long something stood there.</summary>
        static double Play(MoveLessons l, double seconds, bool jump, bool dash, bool free = true, bool start = true)
        {
            int n = 0;
            for (double t = 0; t < seconds; t += Dt) if (l.Step(free, start, jump, dash, Dt) != MoveHint.None) n++;
            return n * Dt;
        }

        [Test]
        public void ItStandsSixSecondsComesOnceMoreAndNeverAThirdTime([Values(MoveHint.Jump, MoveHint.Dash)] MoveHint m)
        {
            var l = new MoveLessons();
            bool jump = m == MoveHint.Jump;
            Assert.AreEqual(MoveLessons.ReadSeconds, Play(l, 30, jump, !jump), 0.1, "the moment lasts, the words do not");
            Assert.AreEqual(1, l.Shown(m));
            Assert.AreEqual(MoveLessons.ReadSeconds, Play(l, 60, jump, !jump), 0.1, "once more, later");
            Assert.AreEqual(2, l.Shown(m));
            Assert.AreEqual(0, Play(l, 1000, jump, !jump), 0.001, "never a third time");
            Assert.AreEqual(2, l.Shown(m));
        }

        [Test]
        public void ItGoesAtOnceWhenHeDoesItAndNeverComesBack()
        {
            var l = new MoveLessons();
            Play(l, 1, true, false);
            Assert.AreEqual(MoveHint.Jump, l.Now);
            l.Did(MoveHint.Jump);
            Assert.AreEqual(MoveHint.None, l.Now);
            Assert.AreEqual(0, Play(l, 500, true, false), 0.001, "also in the next match");
            Assert.Greater(Play(l, 5, false, true), 1, "the dash is still news");
            l.Did(MoveHint.Dash);
            l.Forget();
            Assert.Greater(Play(l, 1, true, false), 0.5, "the next player at the title knows neither");
        }

        [Test]
        public void WhoFindsItByHimselfIsNeverTold()
        {
            var l = new MoveLessons();
            l.Did(MoveHint.Dash);
            l.Did(MoveHint.Jump);
            Assert.AreEqual(0, Play(l, 300, true, true), 0.001);
        }

        [Test]
        public void OneAtATimeWithAPauseBetweenAndTheLowWallFirst()
        {
            var l = new MoveLessons();
            var order = new List<MoveHint>();
            double gap = 0, least = double.MaxValue;
            for (double t = 0; t < 30; t += Dt)
            {
                MoveHint was = l.Now, now = l.Step(true, true, true, true, Dt);
                if (now == MoveHint.None) { gap += Dt; continue; }
                if (was != now) { Assert.AreEqual(MoveHint.None, was, "never from one straight to the other"); if (order.Count > 0) least = System.Math.Min(least, gap); order.Add(now); }
                gap = 0;
            }
            CollectionAssert.AreEqual(new[] { MoveHint.Jump, MoveHint.Dash }, order);
            Assert.Greater(least, MoveLessons.PauseSeconds - 0.1);
        }

        [Test]
        public void AnythingWithABetterClaimKeepsItAwayAndTakesItsPlace()
        {
            var l = new MoveLessons();
            Assert.AreEqual(0, Play(l, 20, true, true, false), 0.001, "he feeds the egg, lies on the ground, or the kaiju hatches");
            Assert.AreEqual(0, Play(l, 20, true, true, true, false), 0.001, "the key for the view is about to come");
            Assert.AreEqual(0, l.Shown(MoveHint.Jump) + l.Shown(MoveHint.Dash), "and nothing is used up");
            Play(l, 1, true, false);
            Assert.AreEqual(MoveHint.None, l.Step(false, true, true, false, Dt));
            Assert.AreEqual(1, l.Shown(MoveHint.Jump), "it was there: it counts");
        }

        /// <summary>Low things lie only at the nest, so most players never ran at one and never heard of the jump.</summary>
        [Test]
        public void OnAFreeRunTheJumpIsNamedOnceAndTheSecondTimeWhereItHelps()
        {
            var l = new MoveLessons();
            Assert.AreEqual(MoveHint.None, l.Step(true, false, false, false, 1, true), "another hint is about to come");
            Assert.AreEqual(MoveHint.Jump, l.Step(true, true, false, false, Dt, true));
            Assert.IsTrue(l.InPassing);
            Assert.AreEqual(MoveLessons.ReadSeconds, Play(l, 30, false, false), 0.1, "he may stop running and still read it");
            int n = 0;
            for (double t = 0; t < 200; t += Dt) if (l.Step(true, true, false, false, Dt, true) != MoveHint.None) n++;
            Assert.AreEqual(0, n, "a free run is no reason for a second time");
            Assert.Greater(Play(l, 5, true, false), 1, "a low wall is");
            Assert.IsFalse(l.InPassing);

            l.Forget();
            l.Step(true, true, false, false, 1, true);
            Assert.IsTrue(l.InPassing);
            l.Step(true, true, true, false, Dt, true);
            Assert.AreEqual(MoveHint.Jump, l.Now);
            Assert.IsFalse(l.InPassing, "now there is one before him, and the words say: over it");
            l.Forget();
            Assert.AreEqual(MoveHint.Dash, l.Step(true, true, false, true, 1, true), "the dash helps now, the jump can wait");
        }

        [Test]
        public void ItGoesSoonAfterTheWallIsBehindHimAndBrushingPastIsNoMoment()
        {
            var l = new MoveLessons();
            Assert.AreEqual(0, Play(l, 0.1, true, false), 0.001);
            Assert.AreEqual(0, Play(l, 5, false, false), 0.001);
            Play(l, 1, true, false);
            Assert.AreEqual(MoveLessons.LeaveSeconds, Play(l, 10, false, false), 0.1);
        }

        [Test]
        public void TheWayToTheHillCountsInTheFirstSecondsAndForTheSecondTime()
        {
            Assert.IsTrue(MoveHints.OnTheWay(10, 0));
            Assert.IsFalse(MoveHints.OnTheWay(MoveHints.WaySeconds, 0), "from then on the first enemy brings it");
            Assert.IsTrue(MoveHints.OnTheWay(200, 1));
        }

        [Test]
        public void TheKeyForTheViewKeepsItsSeconds()
        {
            Assert.IsTrue(ViewHintGate.ComesSoon(ViewHintGate.FirstAt - 0.1, false));
            Assert.IsFalse(ViewHintGate.ComesSoon(ViewHintGate.FirstAt - 0.1, true), "a controller has no such key");
            Assert.IsFalse(ViewHintGate.ComesSoon(ViewHintGate.FirstAt - 4, false));
            Assert.IsFalse(ViewHintGate.ComesSoon(ViewHintGate.FirstAt, false), "then it is there itself");
        }

        /// <summary>The blow: the first time one would land, for six seconds at most; it goes soon after the enemy has gone, comes back once, and never for somebody who has hit.</summary>
        [Test]
        public void TheBlowIsNamedWhenItLandsAndNeverToWhoHasHitSomebody()
        {
            static double Reach(MoveLessons l, double seconds, bool lands, bool start = true)
            {
                int n = 0;
                for (double t = 0; t < seconds; t += Dt) if (l.Step(true, start, false, false, Dt, false, lands) == MoveHint.Hit) n++;
                return n * Dt;
            }
            var l = new MoveLessons();
            Assert.AreEqual(0, Reach(l, 5, true, false), 0.001, "another hint is about to come");
            Assert.AreEqual(1, Reach(l, 1, true), 0.05, "he is within reach");
            Assert.AreEqual(MoveLessons.GoneSeconds, Reach(l, 10, false), 0.1, "he is gone: the words are not true any more");
            Assert.AreEqual(0, Reach(l, 20, true), 0.001, "not again at once");
            Reach(l, MoveLessons.AgainAfter, false);
            Assert.AreEqual(MoveLessons.ReadSeconds, Reach(l, 30, true), 0.1, "once more, later");
            Assert.AreEqual(0, Reach(l, 500, true), 0.001, "never a third time");
            l = new MoveLessons();
            Reach(l, 1, true);
            l.Did(MoveHint.Hit);
            Assert.AreEqual(MoveHint.None, l.Now, "he has hit somebody");
            Assert.AreEqual(0, Reach(l, 500, true), 0.001);
        }

        [Test]
        public void TheBlowDoesNotWaitForTheDash()
        {
            var l = new MoveLessons();
            Assert.Greater(Play(l, 1, false, true), 0.5);
            Assert.AreEqual(MoveHint.Dash, l.Now);
            for (double t = 0; t <= MoveLessons.SureSeconds + Dt; t += Dt) l.Step(true, true, false, true, Dt, false, true);
            Assert.AreEqual(MoveHint.Hit, l.Now, "an enemy within reach is more urgent than the dash");
            l.Did(MoveHint.Hit);
            Assert.IsTrue(l.Left(MoveHint.Dash), "the dash comes once more");
        }

        // ---- the mark on the enemy a blow would land on (waits for the owners)

        [Test]
        public void TheMarkInTheWorldWaitsForTheOwners()
        {
            Assert.IsFalse(InReach.Default);
            Assert.AreEqual("-inReach", InReach.Flag);
            Assert.AreEqual(-1, InReach.Marked(null, 0));
            Assert.AreEqual(InReach.PopPx, InReach.LineAt(0, false));
            Assert.AreEqual(InReach.LinePx, InReach.LineAt(InReach.PopSeconds, false));
            Assert.AreEqual(InReach.LinePx, InReach.LineAt(0, true), "REDUCE MOTION: it is simply there");
            Color red = InReach.LineColour(new Color(0.8f, 0.1f, 0.2f, 1f)), blue = InReach.LineColour(new Color(0.1f, 0.7f, 0.9f, 1f));
            Assert.Greater(red.r, red.b + 0.2f, "still one of the red ones");
            Assert.Greater(blue.b, blue.r + 0.2f);
        }

        // ---- all four moves in the corner (waits for the owners)

        [Test]
        public void TheCornerWaitsForTheOwners()
        {
            Assert.IsFalse(MovesCorner.Default);
            Assert.AreEqual("-movesCorner", MovesCorner.Flag);
            MovesCorner.Override = false;
            foreach (bool panel in new[] { false, true }) Assert.IsFalse(DemoHudLayout.Shown(DemoBox.Moves, panel));
        }

        static readonly Vector2[] Screens =
        {
            new Vector2(1024, 768), new Vector2(1280, 720), new Vector2(1280, 800), new Vector2(1366, 768), new Vector2(1920, 1080), new Vector2(2560, 1080), new Vector2(3440, 1440), new Vector2(3840, 2160),
        };

        [Test]
        public void TheCornerCoversNothingAtAnySize([Values] bool tv, [Values] bool panel, [Values] bool hot, [Values] bool race)
        {
            MovesCorner.Override = true;
            TvSize.Override = tv;
            EggRace.Override = race;
            foreach (Vector2 screen in Screens)
            {
                float k = HudLayout.Scale(screen.x, screen.y);
                Rect mine = HudEdgeMarkers.ToSpace(DemoHudLayout.Of(DemoBox.Moves, hot, panel), screen.x, screen.y, k);
                Assert.IsTrue(mine.xMin >= 0 && mine.yMin >= 0 && mine.xMax <= screen.x && mine.yMax <= screen.y, screen + ": " + mine);
                foreach (DemoBox b in System.Enum.GetValues(typeof(DemoBox)))
                {
                    if (b == DemoBox.Moves || !DemoHudLayout.Shown(b, panel)) continue;
                    Rect r = HudEdgeMarkers.ToSpace(DemoHudLayout.Of(b, hot, panel), screen.x, screen.y, k);
                    Assert.IsFalse(mine.Overlaps(r), screen + ": on " + b + " " + mine + " " + r);
                }
                if (panel) Assert.IsFalse(mine.Overlaps(HudEdgeMarkers.ToSpace(DemoHudLayout.PanelBoard, screen.x, screen.y, k)), screen + ": under the demo board");
            }
            if (panel) return;
            foreach (bool upper in new[] { false, true }) Assert.IsFalse(MascotGuide.DemoSeat(upper).Overlaps(DemoHudLayout.Of(DemoBox.Moves, hot, false)), "on the guide's seat");
        }
    }
}
