using System;
using CriticalMass.Runtime.Hud;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The line follows where he is, and the mark stands where he has to walk. That whoever follows the arrow gets there is played in
    /// Sim.Tests/Demo/FindTheHillTests.</summary>
    public sealed class FindTheHillWordsTests
    {
        [TearDown]
        public void TearDown() => FirstMinutes.Override = null;

        static HudState Far() => new HudState
        {
            HasPlayer = true, Alive = true, Hp = 100, MaxHp = 100, Team = TeamId.Azure, UntilHatch = 200, KaijuBlocksHill = -1, ClockRemaining = 480, OffHill = true,
        };

        /// <summary>In every moment there can be: away from the hill nobody reads that he is on it or is to stand on it, and on the pad nobody is
        /// left without the word that it is the healing spot, unless something else has a better claim to the line.</summary>
        [Test]
        public void AwayFromTheHillNoLineSaysHeIsOnIt([Values] bool jobs)
        {
            FirstMinutes.Override = jobs;
            foreach (GuideStep step in Enum.GetValues(typeof(GuideStep)))
                foreach (ClassId c in ClassIds.All)
                    foreach (HillState h in Enum.GetValues(typeof(HillState)))
                        foreach (KaijuState k in Enum.GetValues(typeof(KaijuState)))
                            for (int bits = 0; bits < 64; bits++)
                            {
                                HudState s = Far();
                                s.Cls = c; s.Hill = h; s.Kaiju = k; s.Hatched = k != KaijuState.Egg;
                                s.OnPad = (bits & 1) != 0; s.Still = (bits & 2) != 0; s.GoalOpen = (bits & 4) != 0; s.NoBulb = (bits & 8) != 0;
                                if ((bits & 16) != 0) { s.Carry = CarryKind.Biomass; s.CarryAmount = 3; }
                                if ((bits & 32) != 0) { s.OffHill = s.OnPad = false; s.BesideHill = true; }
                                string line = DemoHudWords.Line(step, s);
                                StringAssert.DoesNotContain("tand on the hill", line);
                                if (step != GuideStep.Scores || !jobs || s.OffHill || s.BesideHill) StringAssert.DoesNotContain("You are on the hill", line, step + " " + h);
                                if (line == DemoHudWords.HealingSpot) Assert.IsTrue(s.OnPad);
                                if (s.OnPad) Assert.AreNotEqual(DemoHudWords.GoToTheHill, line, "on the pad it says what the pad is");
                            }
        }

        [Test]
        public void TheLineFollowsWhereHeIs()
        {
            HudState s = Far();
            s.OnPad = true;
            Assert.AreEqual("This is your healing spot. The hill is that way", DemoHudWords.Line(GuideStep.Follow, s));
            Assert.IsTrue(DemoHudWords.LeadsToTheHill(DemoHudWords.Line(GuideStep.Follow, s)), "with the metres and the arrow");
            s.OnPad = false;
            Assert.AreEqual("Go to the hill", DemoHudWords.Line(GuideStep.Follow, s));
            Assert.IsTrue(DemoHudWords.LeadsToTheHill(DemoHudWords.Line(GuideStep.Follow, s)));
            s.OffHill = false; s.BesideHill = true;
            Assert.AreEqual("Go to the hill", DemoHudWords.Line(GuideStep.Stand, s), "beside the ring he does not count");
            s.BesideHill = false; s.Hill = HillState.Azure;
            Assert.AreEqual("You are on the hill: your team scores", DemoHudWords.Line(GuideStep.Stand, s));
            Assert.IsFalse(DemoHudWords.LeadsToTheHill(DemoHudWords.Line(GuideStep.Stand, s)));
            s.Hill = HillState.Crimson;
            Assert.AreEqual("Push Crimson off the hill", DemoHudWords.Line(GuideStep.Stand, s));
            s.Kaiju = KaijuState.Berserk; s.Hatched = s.KaijuNear = true;
            Assert.AreEqual(DemoHudWords.KeepOut, DemoHudWords.Line(GuideStep.None, s), "danger first");
        }

        /// <summary>A goal of a class without a mark of its own leads nobody out of his base.</summary>
        [Test]
        public void WhoStandsAboutInHisBaseIsSentOnHisWay()
        {
            foreach (ClassId c in ClassIds.All)
            {
                HudState s = Far();
                s.Cls = c; s.GoalOpen = true;
                string goal = DemoHudWords.Line(GuideStep.None, s);
                Assert.AreNotEqual(DemoHudWords.GoToTheHill, goal);
                s.Still = true;
                string now = DemoHudWords.Line(GuideStep.None, s);
                Assert.AreEqual(GoalMark.Has(DemoAsks.OfClass(c)) ? goal : DemoHudWords.GoToTheHill, now, c.ToString());
            }
        }

        /// <summary>What wins stood only on the results page. Now it is the first thing said, once, and it is gone within ten seconds.</summary>
        [Test]
        public void WhatWinsIsSaidInTheFirstTenSeconds([Values] bool jobs)
        {
            FirstMinutes.Override = jobs;
            Assert.AreEqual("Hold the hill longer than Crimson to win. 8 minutes", DemoHudWords.Wins(TeamId.Azure, 480));
            Assert.AreEqual("Hold the hill longer than Crimson to win. 8 minutes", DemoHudWords.Wins(TeamId.Azure, 473));
            Assert.AreEqual("Hold the hill longer than Azure to win. 1 minute", DemoHudWords.Wins(TeamId.Crimson, 55));
            Assert.AreSame(DemoHudWords.Wins(TeamId.Azure, 480), DemoHudWords.Wins(TeamId.Azure, 479), "built once");
            int said = 0;
            for (double t = 0; t < 60; t += 0.5)
            {
                HudState s = Far();
                s.ClockRemaining = 480 - t;
                s.Wins = DemoHudWords.WinsNow(t, jobs);
                if (DemoHudWords.Line(GuideStep.Follow, s) != DemoHudWords.Wins(TeamId.Azure, 480)) continue;
                said++;
                Assert.Less(t, 11);
            }
            Assert.GreaterOrEqual(said, 8, "long enough to read it");
            HudState d = Far();
            d.Wins = d.KaijuNear = d.Hatched = true; d.Kaiju = KaijuState.Crimson;
            Assert.AreEqual(DemoHudWords.KeepOffCrimson, DemoHudWords.Line(GuideStep.None, d), "danger first");
            d.KaijuNear = false; d.FreePlay = true;
            Assert.AreEqual(DemoHudWords.GoToTheHill, DemoHudWords.Line(GuideStep.None, d), "nobody wins a match without an end");
        }

        [Test]
        public void TheScoreAndTheEggSayWhoDoesWhat()
        {
            HudState s = Far();
            s.Hill = HillState.Crimson;
            Assert.AreEqual("Crimson is on the hill and scores", MatchScreenTwo.Chip(s));
            s.Hill = HillState.Neutral;
            Assert.AreEqual("Nobody is on the hill", MatchScreenTwo.Chip(s));
            s.Hill = HillState.Contested;
            Assert.AreEqual("Both teams are on the hill: no points", MatchScreenTwo.Chip(s));
            Assert.AreEqual("Bring glowing bulbs", DemoHudWords.ForTheEgg(s));
            StringAssert.Contains("glowing bulb", DemoGuide.FeedTheEgg, "the line has the same word");
            s.Carry = CarryKind.Biomass; s.CarryAmount = 2;
            Assert.AreEqual("Bring it your biomass", DemoHudWords.ForTheEgg(s));
            s.BerserkLocked = true;
            Assert.AreEqual("It will hatch wild", DemoHudWords.ForTheEgg(s));
            Assert.AreEqual("Feed it more to win", MatchScreenTwo.FedLine(4, 4));
            Assert.AreEqual("35%", DemoHudWords.Percent(35));
        }

        static readonly Vector2 Me = new Vector2(960f, 540f);

        /// <summary>On every side: it stands exactly where the arrow points, clear of every box with air between, and inside the picture.</summary>
        [Test]
        public void TheMarkStandsWhereTheArrowPointsAndNeverAtABox([Values] bool tv)
        {
            CriticalMass.Runtime.Hud.Style.TvSize.Override = tv;
            try
            {
                var boxes = new Rect[HudEdgeMarkers.MaxPanels];
                int n = 0;
                foreach (DemoBox b in Enum.GetValues(typeof(DemoBox)))
                    if (DemoHudLayout.Shown(b, false)) boxes[n++] = HudEdgeMarkers.ToSpace(DemoHudLayout.Of(b, true, false), 1920f, 1080f, 1f);
                foreach (float size in new[] { DemoHillMark.Big, DemoHillMark.Later })
                    for (int deg = 0; deg < 360; deg += 5)
                    {
                        var dir = new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));
                        Vector2 half = DemoHillMark.Half * size;
                        bool ray = HudEdgeMarkers.OnTheRay(Me, dir, half, 1920f, 1080f, 1f, 70f, boxes, n, out Vector2 at);
                        // at TV size there is no room between him and the line over him: then it stands as near to that side as there is room
                        if (!ray) Assert.IsTrue(tv, deg + " degrees at size " + size);
                        at = HudEdgeMarkers.NearTheRay(Me, dir, half, 1920f, 1080f, 1f, 70f, boxes, n);
                        Assert.Less(Vector2.Angle(at - Me, dir), ray ? 0.5f : 61f, deg + " degrees: another side");
                        Assert.Greater((at - Me).magnitude, 80f, deg + " degrees: on himself");
                        Rect mine = HudEdgeMarkers.Box(at, half, 1f);
                        Assert.IsTrue(mine.xMin >= 0f && mine.yMin >= 0f && mine.xMax <= 1920f && mine.yMax <= 1080f);
                        for (int i = 0; i < n; i++)
                        {
                            float a = tv ? 10f : 30f;
                            Rect air = new Rect(boxes[i].x - a, boxes[i].y - a, boxes[i].width + 2f * a, boxes[i].height + 2f * a);
                            Assert.IsFalse(mine.Overlaps(air), deg + " degrees at size " + size + ": at box " + i);
                        }
                    }
            }
            finally { CriticalMass.Runtime.Hud.Style.TvSize.Override = null; }
        }

        [Test]
        public void TheArrowTurnsWithTheCamera()
        {
            Vector2 north = HillGuide.Flat(Vector3.right, new Vector3(0f, -0.8f, 0.6f), Vector3.up, Vector3.forward);
            Assert.Greater(north.y, 0.99f, "ahead is up");
            Vector2 turned = HillGuide.Flat(Vector3.back, new Vector3(0.6f, -0.8f, 0f), Vector3.up, Vector3.forward);
            Assert.Less(turned.x, -0.99f, "the camera looks east, so north is on the left");
            Vector2 down = HillGuide.Flat(Vector3.right, Vector3.down, Vector3.forward, Vector3.forward);
            Assert.Greater(down.y, 0.99f, "straight from above");
            Color gold = DemoHillMark.Strong(HillState.Neutral);
            Assert.Greater(gold.r - gold.b, 0.5f, "never grey");
            Assert.AreNotEqual(DemoHillMark.Strong(HillState.Azure), DemoHillMark.Strong(HillState.Crimson));
        }
    }
}
