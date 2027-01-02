using System.Collections.Generic;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The way to the egg: off it changes nothing; on, the dots come with biomass while the egg can be won and stop after two feeds
    /// of his own in a sitting; the egg's mark stands while the egg can be won; and where it would meet the hill's mark, the hill's keeps its place.</summary>
    public sealed class EggTrailTests
    {
        [SetUp]
        public void Fresh() => EggTrail.ForgetSitting();

        [TearDown]
        public void Back()
        {
            EggTrail.Override = null;
            EggTrail.ForgetSitting();
        }

        static HudState State() => new HudState
        {
            HasPlayer = true, Alive = true, Hp = 80, MaxHp = 100, Team = TeamId.Azure, Hill = HillState.Azure, ClockRemaining = 400,
            Kaiju = KaijuState.Egg, KaijuBlocksHill = -1, UntilHatch = 200,
        };

        static World Sandbox()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            return World.CreateWorld(new WorldOptions { Config = cfg, Seed = 7, TeamSize = DemoRules.TeamSize(cfg) });
        }

        // ---- the switch

        [Test]
        public void ItWaitsForTheYesAndOffNothingShows()
        {
            Assert.IsFalse(EggTrail.Default);
            Assert.AreEqual("-eggTrail", EggTrail.Flag);
            EggTrail.Override = false;
            Assert.IsFalse(EggTrail.On);
            Assert.IsFalse(EggTrail.Shows(EggTrail.On, CarryKind.Biomass, 10, true, false, false, 0), "off: no dots");
            Assert.IsFalse(EggTrail.MarkStands(EggTrail.On, State()), "off: the egg's mark is as it was (DemoMarks.KaijuMatters alone)");
            EggTrail.Override = true;
            Assert.IsTrue(EggTrail.On);
        }

        // ---- the dots

        [Test]
        public void TheDotsComeWithBiomassWhileTheEggCanBeWon()
        {
            Assert.IsTrue(EggTrail.Shows(true, CarryKind.Biomass, 1, true, false, false, 0));
            Assert.IsTrue(EggTrail.Shows(true, CarryKind.Biomass, 40, true, false, false, EggTrail.Enough - 1), "one feed: still");
            Assert.IsFalse(EggTrail.Shows(true, CarryKind.Biomass, 0, true, false, false, 0), "empty hands");
            Assert.IsFalse(EggTrail.Shows(true, CarryKind.None, 5, true, false, false, 0), "nothing held");
            Assert.IsFalse(EggTrail.Shows(true, CarryKind.Corruption, 5, true, false, false, 0), "dark crystals are not the egg's food here");
            Assert.IsFalse(EggTrail.Shows(true, CarryKind.Biomass, 5, false, false, false, 0), "knocked out");
        }

        [Test]
        public void TheDotsStopAtTheHatchAtTheWildLockAndAfterTwoFeeds()
        {
            Assert.IsFalse(EggTrail.Shows(true, CarryKind.Biomass, 5, true, true, false, 0), "hatched: nothing eats it any more");
            Assert.IsFalse(EggTrail.Shows(true, CarryKind.Biomass, 5, true, false, true, 0), "locked wild: it cannot be won");
            Assert.AreEqual(2, EggTrail.Enough);
            Assert.IsFalse(EggTrail.Shows(true, CarryKind.Biomass, 5, true, false, false, EggTrail.Enough), "he knows the way");
        }

        [Test]
        public void HisFeedsAreCountedForTheSittingAndNobodyElses()
        {
            World w = Sandbox();
            int head = w.EventHead;
            SimResources.ApplyDelivery(w, w.Actors[0].Team, CarryKind.Biomass, 10, 0, BiomassType.Plant);
            int other = -1;
            for (int i = 1; i < w.ActorCount; i++) if (w.Actors[i].Team == w.Actors[0].Team) { other = i; break; }
            if (other > 0) SimResources.ApplyDelivery(w, w.Actors[other].Team, CarryKind.Biomass, 10, other, BiomassType.Plant);
            SimResources.ApplyDelivery(w, w.Actors[0].Team, CarryKind.Corruption, 5, 0);
            Assert.AreEqual(1, EggTrail.FeedsSince(w, 0, head), "his biomass only: not a friend's, not dark crystals");
            Assert.AreEqual(0, EggTrail.FeedsSince(w, 0, w.EventHead), "nothing new");
            Assert.AreEqual(0, EggTrail.FeedsSince(null, 0, 0));

            EggTrail.CountFeeds(1);
            Assert.IsTrue(EggTrail.Shows(true, CarryKind.Biomass, 5, true, false, false, EggTrail.FedThisSitting));
            EggTrail.CountFeeds(1);
            Assert.IsFalse(EggTrail.Shows(true, CarryKind.Biomass, 5, true, false, false, EggTrail.FedThisSitting), "twice in this sitting");
            EggTrail.ForgetSitting();
            Assert.AreEqual(0, EggTrail.FedThisSitting, "a new sitting starts from nothing");
        }

        // ---- the egg's mark

        [Test]
        public void TheEggsMarkStandsWhileTheEggCanBeWon()
        {
            HudState s = State();
            Assert.IsTrue(EggTrail.MarkStands(true, s), "from the first second, empty hands, hatch far off");
            Assert.IsFalse(DemoMarks.KaijuMatters(s, GuideStep.None, 60), "without the switch it would wait for a load or the last 20 s");
            s.BerserkLocked = true;
            Assert.IsFalse(EggTrail.MarkStands(true, s), "locked wild");
            s.BerserkLocked = false;
            s.Hatched = true;
            Assert.IsTrue(EggTrail.MarkStands(true, s), "the rules have hatched it but it is still an egg on screen");
            s.Kaiju = KaijuState.Azure;
            Assert.IsFalse(EggTrail.MarkStands(true, s), "hatched: the kaiju's own mark rules apply");
            s = State();
            s.NoKaiju = true;
            Assert.IsFalse(EggTrail.MarkStands(true, s), "a match without a kaiju");
            Assert.IsFalse(EggTrail.MarkStands(true, null));
        }

        [Test]
        public void WhereTheTwoMarksMeetTheHillsKeepsItsPlace()
        {
            const float W = 1920f, H = 1080f, K = 1f;
            Vector2 half = HudEdgeMarkers.MarkerHalf;
            Vector2 hill = new Vector2(W - 80f, H * 0.5f);
            var taken = new[] { HudEdgeMarkers.Taken(hill, half, K) };
            Vector2 egg = HudEdgeMarkers.Place(hill, half, W, H, K, 70f, taken, 1);
            Assert.IsTrue(HudEdgeMarkers.Fitted, "there is room further along the edge");
            Assert.IsFalse(HudEdgeMarkers.Box(egg, half, K).Overlaps(HudEdgeMarkers.Box(hill, half, K)), "the egg's moved off the hill's");
            var full = new[] { new Rect(0f, 0f, W, H) };
            HudEdgeMarkers.Place(hill, half, W, H, K, 70f, full, 1);
            Assert.IsFalse(HudEdgeMarkers.Fitted, "no room: the egg's is not shown, the hill's stays");
        }

        // ---- the dot's shape

        [Test]
        public void TheDotIsASolidDiscWithAnEdgeForTheInkLine()
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            EggTrail.Disc(v, t);
            int n = EggTrail.DiscCorners;
            Assert.AreEqual(4 * n + n, v.Count);
            Assert.AreEqual(6 * n + 3 * (n - 2), t.Count);
            foreach (Vector3 p in v)
            {
                Assert.LessOrEqual(new Vector2(p.x, p.z).magnitude, EggTrail.DiscRadius + 1e-4f);
                Assert.That(p.y, Is.InRange(0f, EggTrail.DiscHigh));
            }
            // the top is seen from above: its first triangle turns clockwise there (Unity's front face)
            int c = 4 * n;
            Vector3 a = v[t[6 * n]], b = v[t[6 * n + 1]], d = v[t[6 * n + 2]];
            Assert.AreEqual(c, t[6 * n]);
            Assert.Greater(Vector3.Cross(b - a, d - a).y, 0f, "the top faces up");
        }
    }
}
