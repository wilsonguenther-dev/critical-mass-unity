using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View.Moments;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The reach line: its arithmetic is the scoring's own, MATCH POINT comes only when the match is out of reach with the
    /// switch on and exactly as today with it off, the words do not flicker, and the small win is the results page's late push.</summary>
    public sealed class ReachLineTests
    {
        const double Hz = 30, Eps = 0.1;

        [TearDown]
        public void Back() => ReachLine.Override = null;

        static World Sandbox()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            return World.CreateWorld(new WorldOptions { Config = cfg, Seed = 7, TeamSize = DemoRules.TeamSize(cfg) });
        }

        // ---- the switch

        [Test]
        public void ItWaitsForTheYes()
        {
            Assert.IsFalse(ReachLine.Default);
            Assert.AreEqual("-reachLine", ReachLine.Flag);
            ReachLine.Override = false;
            Assert.IsFalse(ReachLine.On);
            ReachLine.Override = true;
            Assert.IsTrue(ReachLine.On, "the Editor can flip it in a match");
        }

        // ---- the scoring it stands on

        [Test]
        public void AHillTickGivesAtMostOneTickToOneSideAndNothingWhenEmptyOrContested()
        {
            World w = Sandbox();
            Assert.IsFalse(Comeback.On(w), "the demo has no rally credit, so nothing but a held hill adds to a score");
            Assert.IsTrue(ReachLine.Known(w));
            double dt = 1.0 / w.Config.SimHz;
            w.Match.Time = w.Config.MatchSeconds - 60;   // the hill is open
            w.Kaiju.X = w.Map.Hill.X + 500;               // and no kaiju stands on it
            w.Kaiju.Z = w.Map.Hill.Z + 500;
            for (int i = 0; i < w.ActorCount; i++) { w.X[i] = w.Map.Hill.X + 500; w.Z[i] = w.Map.Hill.Z + 500; }
            double az = w.Match.HillSeconds.Azure, cr = w.Match.HillSeconds.Crimson;
            Hill.HillSystem(w, dt);
            Assert.AreEqual(az, w.Match.HillSeconds.Azure, 1e-12, "empty hill: nobody scores");
            Assert.AreEqual(cr, w.Match.HillSeconds.Crimson, 1e-12, "empty hill: nobody scores");
            int a = -1, c = -1;
            for (int i = 0; i < w.ActorCount; i++)
            {
                if (!w.Actors[i].Alive || MechRules.HillWeight(w, i) != 1) continue;
                if (w.Actors[i].Team == TeamId.Azure && a < 0) a = i;
                if (w.Actors[i].Team == TeamId.Crimson && c < 0) c = i;
            }
            Assume.That(a >= 0 && c >= 0, "one fighter of each side who counts once");
            w.X[a] = w.X[c] = w.Map.Hill.X;
            w.Z[a] = w.Z[c] = w.Map.Hill.Z;
            Hill.HillSystem(w, dt);
            Assert.AreEqual(HillState.Contested, w.Match.HillState);
            Assert.AreEqual(az, w.Match.HillSeconds.Azure, 1e-12, "contested: nobody scores");
            Assert.AreEqual(cr, w.Match.HillSeconds.Crimson, 1e-12, "contested: nobody scores");
            w.X[c] = w.Map.Hill.X + 500;
            Hill.HillSystem(w, dt);
            Assert.AreEqual(az + dt, w.Match.HillSeconds.Azure, 1e-9, "held: one tick to the holder");
            Assert.AreEqual(cr, w.Match.HillSeconds.Crimson, 1e-12);
        }

        // ---- the arithmetic

        /// <summary>(seconds left, gap Azure minus Crimson, who holds now) → out of reach. Who holds does not change the truth:
        /// the bound is the side behind holding every second left; an empty or contested hill only ever gives less.</summary>
        [TestCase(90, 38, HillState.Crimson, false)]
        [TestCase(90, 38, HillState.Neutral, false)]
        [TestCase(90, 150, HillState.Crimson, true)]
        [TestCase(90, -150, HillState.Azure, true)]
        [TestCase(52, 0, HillState.Contested, false)]       // a tie is never out of reach
        [TestCase(0, 0, HillState.Neutral, false)]          // level at the whistle: a draw
        [TestCase(0, 0.05, HillState.Neutral, false)]       // inside the draw margin
        [TestCase(0, 0.2, HillState.Neutral, true)]
        [TestCase(60, 60, HillState.Azure, false)]          // the exact boundary second: holding all 60 draws
        [TestCase(60, 60.09, HillState.Azure, false)]       // ... and inside the draw margin it still draws (60.1 is a hair over it in doubles, as the sim adds)
        [TestCase(60, 60.2, HillState.Azure, true)]
        [TestCase(60, 61, HillState.Neutral, true)]
        [TestCase(59.99, 60.05, HillState.Neutral, false)]  // the whistle's own tick still counts
        [TestCase(30, 29, HillState.Azure, false)]
        [TestCase(30, -31, HillState.Crimson, true)]
        public void OutOfReachIsTheGapAgainstEverySecondLeft(double left, double gap, HillState holds, bool outOfReach)
        {
            Assert.AreEqual(outOfReach, ReachLine.OutOfReach(gap, left, Hz, Eps), $"left {left}, gap {gap}, held by {holds}");
        }

        [Test]
        public void TheSideBehindNeedsTheWholeGapOfHill()
        {
            Assert.AreEqual(38, ReachLine.Needs(38, 1));
            Assert.AreEqual(38, ReachLine.Needs(-37.4, 1));
            Assert.AreEqual(1, ReachLine.Needs(0.6, 1));
            Assert.AreEqual(19, ReachLine.Needs(38, 2), "at double pace a wall second of hill is two points");
            Assert.AreEqual("Crimson needs 38 seconds of hill to tie", ReachLine.NeedsLine(1, 38));
            Assert.AreEqual("Azure needs 75 seconds of hill to tie", ReachLine.NeedsLine(0, 75));
        }

        [Test]
        public void TheWordingDoesNotFlickerWhenTheHillChangesHands()
        {
            int said = -1;
            foreach (double gap in new[] { 0.2, -0.3, 0.9, -0.9, 0.4 }) { said = ReachLine.Behind(said, gap); Assert.AreEqual(-1, said, "level: " + gap); }
            said = ReachLine.Behind(said, 1.0);
            Assert.AreEqual(1, said, "Crimson trails by a second");
            foreach (double gap in new[] { 0.6, 1.4, 0.51 }) { said = ReachLine.Behind(said, gap); Assert.AreEqual(1, said, "still Crimson: " + gap); }
            said = ReachLine.Behind(said, 0.5);
            Assert.AreEqual(-1, said, "level again");
            said = ReachLine.Behind(said, -1.2);
            Assert.AreEqual(0, said, "now Azure trails");
        }

        [Test]
        public void TheLineSaysTheRightThingToEachSide()
        {
            Assert.AreEqual(ReachSay.None, ReachLine.Say(false, false, 1, 1, 0, 0, true), "outside the window");
            Assert.AreEqual(ReachSay.Level, ReachLine.Say(true, false, -1, 1, 0, 0, true));
            Assert.AreEqual(ReachSay.Behind, ReachLine.Say(true, false, 1, 1, 1, 0, true));
            Assert.AreEqual(ReachSay.Behind, ReachLine.Say(true, false, 1, 1, 0, 0, true), "the same truth for both sides");
            Assert.AreEqual(ReachSay.HoldOn, ReachLine.Say(true, true, 1, 1, 0, 0, true), "Azure ahead, out of reach, Azure's player");
            Assert.AreEqual(ReachSay.Wins, ReachLine.Say(true, true, 1, 1, -1, 0, true), "nobody's seat");
            Assert.AreEqual(ReachSay.WinBack, ReachLine.Say(true, true, 1, 1, 1, 0.4, true));
            Assert.AreEqual(ReachSay.WonBackSoFar, ReachLine.Say(true, true, 1, 1, 1, 6, true));
            Assert.AreEqual(ReachSay.WonBack, ReachLine.Say(true, true, 1, 1, 1, 15, true));
            Assert.AreEqual(ReachSay.WonBackLate, ReachLine.Say(true, true, 1, 1, 1, 6, false), "no time left to make it: no promise");
            Assert.AreEqual(ReachSay.Wins, ReachLine.Say(true, true, 1, 1, 1, 0, false));
            Assert.AreEqual("Crimson can't catch up. 40 seconds left", ReachLine.HoldLine(40));
            Assert.AreEqual("Crimson can't be caught now", ReachLine.WinsLine(-1));
            Assert.AreEqual("Cut their lead by 15 seconds", ReachLine.WinBackLine);
            Assert.AreEqual("Lead cut by 6 of 15 seconds", ReachLine.SoFarLine(6));
            Assert.AreEqual("Goal reached", ReachLine.WonLine(17));
            Assert.AreEqual("Goal reached", ReachLine.SoFarLine(15), "never a number above the goal");
            Assert.AreEqual("Tied. Take the hill to win", ReachLine.LevelWords);
            Assert.IsTrue(ReferenceEquals(ReachLine.HoldLine(40), ReachLine.HoldLine(40)), "each line is built once");
        }

        // ---- MATCH POINT

        static int MatchPoints(World w)
        {
            var t = new MomentTriggers();
            t.Observe(w);
            int n = 0;
            for (int i = 0; i < t.Count; i++) if (t.Get(i).Id == MomentId.MatchPoint) n++;
            return n;
        }

        static World Late(double left, double azure, double crimson)
        {
            World w = Sandbox();
            w.Match.Time = w.Config.MatchSeconds - left;
            w.Match.HillSeconds.Azure = azure;
            w.Match.HillSeconds.Crimson = crimson;
            return w;
        }

        [Test]
        public void OffMatchPointIsTodaysLastThirtySecondsWithAnyLead()
        {
            ReachLine.Override = false;
            Assert.AreEqual(1, MatchPoints(Late(25, 105, 100)), "a close match, 25 s left: today it says MATCH POINT");
            Assert.AreEqual(0, MatchPoints(Late(40, 300, 10)), "today: not before 30 s");
            Assert.AreEqual(0, MatchPoints(Late(25, 100, 100)), "today: not level");
        }

        [Test]
        public void OnMatchPointOnlyWhenTrulyOutOfReach()
        {
            ReachLine.Override = true;
            Assert.AreEqual(0, MatchPoints(Late(25, 105, 100)), "catchable: never MATCH POINT, however low the clock");
            Assert.AreEqual(0, MatchPoints(Late(25, 125, 100)), "the boundary: holding all 25 s still draws");
            Assert.AreEqual(1, MatchPoints(Late(25, 126, 100)));
            Assert.AreEqual(1, MatchPoints(Late(80, 10, 200)), "out of reach inside the window: MATCH POINT at once");
            Assert.AreEqual(0, MatchPoints(Late(200, 400, 10)), "before the window the line and MATCH POINT wait");
            World w = Late(80, 10, 200);
            Assert.IsTrue(ReachLine.MatchPoint(w, out int lead));
            Assert.AreEqual(-1, lead, "Crimson is the side ahead");
        }

        [Test]
        public void ItNeedsNoKaijuOnTheField()
        {
            ReachLine.Override = true;
            World w = Late(25, 126, 100);
            w.Config.HatchSeconds = w.Config.MatchSeconds + 60;   // a match with no kaiju at all
            Assert.IsTrue(HudState.NoKaijuIn(w.Config));
            Assert.IsTrue(ReachLine.InWindow(w), "the line's time does not ask for a kaiju");
            Assert.IsTrue(ReachLine.MatchPoint(w, out int lead));
            Assert.AreEqual(1, lead);
            Assert.AreEqual(1, MatchPoints(w), "MATCH POINT with no kaiju");
            World close = Late(25, 105, 100);
            close.Config.HatchSeconds = close.Config.MatchSeconds + 60;
            Assert.IsTrue(ReachLine.InWindow(close));
            Assert.IsFalse(ReachLine.MatchPoint(close, out _), "catchable, no kaiju: no MATCH POINT");
            Assert.AreEqual(ReachSay.WinBack, ReachLine.Say(ReachLine.InWindow(w), true, 1, 1, 1, 0, true), "the small goal shows with no kaiju");
        }

        // ---- the small win is the results page's late push

        [Test]
        public void TheSmallWinIsTheResultsPagesOwnRule()
        {
            const double length = 480;
            Assert.AreEqual(ReachLine.Goal, (int)System.Math.Ceiling(EndStory.LatePushLeast));
            MatchTimeline tl = MatchTimeline.Begin(length);
            double az = 0, cr = 0;
            for (int k = 0; k <= length * Hz; k++)
            {
                double t = k / Hz;
                if (t < 390) az += 1 / Hz * 0.8;                 // Azure far ahead by the last stretch
                else if (t < 410) cr += 1 / Hz;                  // then Crimson holds 20 s of it
                // and after it nobody holds the hill
                tl.Observe(t, az, cr);
            }
            tl.Close(length, az, cr);
            EndFacts f = EndStory.Read(tl, MatchResult.Azure, TeamId.Crimson, az, cr, length, length, false, 0, 0);
            Assert.AreEqual(f.LateWindow, ReachLine.Window(length), 1e-9, "the same window");
            double start = length - ReachLine.Window(length);
            double wonBack = ReachLine.WonBack(ReachLine.LeadThen(tl, start, 1, 0, 0), az - cr);
            Assert.AreEqual(f.LoserWonBackLate, wonBack, 1e-6, "the same seconds won back");
            Assert.AreEqual(ReachLine.Done(wonBack), f.LoserWonBackLate >= EndStory.LatePushLeast, "the same threshold");
            Assert.IsTrue(ReachLine.Done(20 - 1e-9) && !ReachLine.Done(EndStory.LatePushLeast - 1e-6) && ReachLine.Done(EndStory.LatePushLeast));
            Assert.AreEqual(ReachLine.Window(300), System.Math.Min(EndStory.LateMost, EndStory.LateShare * 300), 1e-9, "a shorter match");
        }

        [Test]
        public void TheSmallWinIsNotPromisedWhenTheTimeIsGone()
        {
            Assert.IsTrue(ReachLine.StillPossible(0, 15, Hz));
            Assert.IsFalse(ReachLine.StillPossible(0, 14, Hz));
            Assert.IsTrue(ReachLine.StillPossible(10, 5, Hz));
            Assert.IsTrue(ReachLine.StillPossible(15, 0, Hz), "done stays done");
        }
    }
}
