using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.View;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The line follows where he is, and the mark stands where he has to walk. That whoever follows the arrow gets there is played in
    /// Sim.Tests/Demo/FindTheHillTests.</summary>
    public sealed class FindTheHillWordsTests
    {
        [TearDown]
        public void TearDown() => CriticalMass.Runtime.Hud.Style.TvSize.Override = FirstMinutes.Override = HillTrail.Override = null;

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
            Assert.AreEqual("You heal on this pad. The hill is that way", DemoHudWords.Line(GuideStep.Follow, s));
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
            Assert.AreEqual("Fight Crimson off the hill", DemoHudWords.Line(GuideStep.Stand, s));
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
            Assert.AreEqual("Most hill time wins. Feed the egg: its kaiju helps you", DemoHudWords.Wins(TeamId.Azure, 480));
            Assert.AreEqual("Most hill time wins. Feed the egg: its kaiju helps you", DemoHudWords.Wins(TeamId.Azure, 473));
            Assert.AreEqual("Most hill time wins. Feed the egg: its kaiju helps you", DemoHudWords.Wins(TeamId.Crimson, 55));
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
            Assert.AreEqual(DemoHudWords.HitCrimsons, DemoHudWords.Line(GuideStep.None, d), "danger first");
            d.KaijuNear = false; d.FreePlay = true;
            Assert.AreEqual(DemoHudWords.GoToTheHill, DemoHudWords.Line(GuideStep.None, d), "nobody wins a match without an end");
        }

        /// <summary>Both teams stood in the ring, and once nobody scored and once Crimson did: nobody said why.</summary>
        [Test]
        public void WhoScoresWithBothTeamsInTheRingIsSaid()
        {
            HudState s = Far();
            void Ring(HillState h, int azure, int crimson, int countedAzure, int countedCrimson)
            {
                s.Hill = h; s.OnHillAzure = azure; s.OnHillCrimson = crimson; s.CountedAzure = countedAzure; s.CountedCrimson = countedCrimson;
            }
            Ring(HillState.Crimson, 2, 3, 2, 3);
            Assert.AreEqual("More Crimson there: fight them off", MatchScreenTwo.Chip(s));
            Ring(HillState.Azure, 2, 1, 3, 1);
            Assert.AreEqual("Your team has more there: it scores", MatchScreenTwo.Chip(s));
            Ring(HillState.Azure, 1, 1, 2, 1);
            Assert.AreEqual("Warriors count as two: your team scores", MatchScreenTwo.Chip(s), "as many heads, and still they score");
            Ring(HillState.Crimson, 3, 2, 3, 4);
            Assert.AreEqual("Warriors count as two: Crimson scores", MatchScreenTwo.Chip(s));
            Ring(HillState.Contested, 2, 1, 2, 2);
            Assert.AreEqual("Even on the hill: nobody scores", MatchScreenTwo.Chip(s));
            Ring(HillState.Azure, 3, 0, 4, 0);
            Assert.AreEqual("Your team holds the hill and scores", MatchScreenTwo.Chip(s), "alone there is nothing to explain");
            s.ClockRemaining = 20; s.ScoreAzure = 5;
            Ring(HillState.Azure, 2, 1, 2, 1);
            Assert.AreEqual("Your team leads by 5. Hill: your team", MatchScreenTwo.Chip(s), "at the end who leads goes first");
        }

        [Test]
        public void WildIsExplainedWhenItMoves()
        {
            Assert.LessOrEqual(DemoHudWords.WildMeans.Length, DemoHudWords.BringIt.Length, "it stands in the same place");
            var n = new WildNews();
            double t = 0;
            bool Say(int number, bool shown = true) => n.Step(number, shown, t += 0.5);
            for (int i = 0; i < 20; i++) Assert.IsFalse(Say(0), "nothing has moved");
            for (int i = 0; i < 20; i++) Assert.IsFalse(Say(1, false), "he cannot see it");
            int said = 0;
            for (int i = 0; i < 60; i++) if (Say(1 + i / 20)) said++;
            Assert.That(said * 0.5, Is.InRange(6, WildNews.ReadSeconds), "once, long enough to read");
            Assert.IsTrue(Say(31), "a load of crystals");
            for (int i = 0; i < 30; i++) Say(31);
            Assert.IsFalse(Say(33));
            t = 0;
            Assert.IsTrue(Say(1), "the next match");
        }

        [Test]
        public void TheScoreAndTheEggSayWhoDoesWhat()
        {
            HudState s = Far();
            s.Hill = HillState.Crimson;
            Assert.AreEqual("Crimson holds the hill: fight them off", MatchScreenTwo.Chip(s));
            s.Hill = HillState.Neutral;
            Assert.AreEqual("Nobody is on the hill: take it", MatchScreenTwo.Chip(s));
            s.Hill = HillState.Contested;
            Assert.AreEqual("Even on the hill: nobody scores", MatchScreenTwo.Chip(s));
            Assert.AreEqual("Bring it biomass", DemoHudWords.ForTheEgg(s));
            StringAssert.Contains("biomass", DemoGuide.FeedTheEgg, "the line has the same word");
            s.Carry = CarryKind.Biomass; s.CarryAmount = 2;
            Assert.AreEqual("Bring it your biomass", DemoHudWords.ForTheEgg(s));
            s.BerserkLocked = true;
            Assert.AreEqual("It will attack all", DemoHudWords.ForTheEgg(s));
            Assert.AreEqual("Feed it more to win", MatchScreenTwo.FedLine(4, 4));
            Assert.AreEqual("35%", DemoHudWords.Percent(35));
        }

        static readonly Vector2 Me = new Vector2(960f, 540f);

        /// <summary>On every side: it stands where the arrow points or a little beside it, clear of every box with air between, and inside the picture.</summary>
        [Test]
        public void TheMarkStandsOnTheSideTheArrowPointsToAndNeverAtABox([Values] bool tv)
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
                        Vector2 at = HudEdgeMarkers.NearTheRay(Me, dir, half, 1920f, 1080f, 1f, 70f, boxes, n);
                        float off = Vector2.Angle(at - Me, dir);
                        Assert.LessOrEqual(off, tv ? 60.5f : HudEdgeMarkers.EdgeTurn + 0.5f, deg + " degrees: another side");
                        if (HudEdgeMarkers.OnTheRay(Me, dir, half, 1920f, 1080f, 1f, 70f, boxes, n, out _, 0.99f)) Assert.Less(off, 0.5f, deg + " degrees: nothing is in its way");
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

        /// <summary>Where a height over his feet is drawn on a 1920 x 1080 screen by the camera that follows him (px from the bottom left), and px per u there.</summary>
        static Vector2 Seen(double lift, double pitch, double distance, double pivot, double fov, out float perU)
        {
            double p = pitch * Math.PI / 180, back = distance * Math.Cos(p), down = lift - pivot - distance * Math.Sin(p);
            double depth = back * Math.Cos(p) - down * Math.Sin(p);
            perU = (float)(540 / Math.Tan(fov * Math.PI / 360) / depth);
            return new Vector2(960f, 540f + (float)(back * Math.Sin(p) + down * Math.Cos(p)) * perU);
        }

        /// <summary>The hill on every side of him, in both views, with and without the boxes and at TV size: the mark is never on his own body, at no box, and inside
        /// the picture; and it stands on his side of the hill, so the arrow on it leads on and not back over him.</summary>
        [Test]
        public void TheMarkIsNeverOnTheFighterHimself([Values] bool third, [Values] bool tv, [Values] bool prompt, [Values(50, 65, 90)] int fov, [Values(-10, 5, 14, 30, 50)] int pitch)
        {
            CriticalMass.Runtime.Hud.Style.TvSize.Override = tv;
            try
            {
                double tip = third ? pitch : CriticalMass.Runtime.Camera.GameplayCamera.PitchDeg, far = third ? CriticalMass.Runtime.Camera.FollowCamera.ThirdDistance : CriticalMass.Runtime.Camera.GameplayCamera.Distance,
                    pivot = third ? CriticalMass.Runtime.Camera.FollowCamera.ThirdPivotHeight : 0, lens = third ? fov : CriticalMass.Runtime.Camera.GameplayCamera.FovDeg;
                Vector2 feet = Seen(0, tip, far, pivot, lens, out float perU), head = Seen(DemoHillMark.BodyHigh, tip, far, pivot, lens, out _), chest = Seen(1, tip, far, pivot, lens, out _);
                var boxes = new Rect[HudEdgeMarkers.MaxPanels];
                int n = 0;
                Rect him = boxes[n++] = DemoHillMark.BodyBox(feet, head, DemoHillMark.BodyWide * perU, Mathf.Sin((float)tip * Mathf.Deg2Rad));
                foreach (DemoBox b in Enum.GetValues(typeof(DemoBox)))
                    if (DemoHudLayout.Shown(b, false) && (prompt || b != DemoBox.Prompt)) boxes[n++] = HudEdgeMarkers.ToSpace(DemoHudLayout.Of(b, true, false), 1920f, 1080f, 1f);
                foreach (float size in new[] { DemoHillMark.Big, DemoHillMark.Later })
                    for (int deg = 0; deg < 360; deg++)
                    {
                        string where = deg + " degrees at size " + size;
                        var dir = new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));
                        int side = 0;
                        Vector2 half = DemoHillMark.Half * size, at = HudEdgeMarkers.NearTheRay(chest, dir, half, 1920f, 1080f, 1f, 70f, boxes, n, 0, ref side);
                        Rect mine = HudEdgeMarkers.Box(at, half, 1f);
                        Assert.IsTrue(mine.xMin >= 0f && mine.yMin >= 0f && mine.xMax <= 1920f && mine.yMax <= 1080f, where + ": out of the picture");
                        Assert.AreEqual(him, boxes[0], "his body is still in the list");
                        for (int i = 0; i < n; i++) Assert.IsFalse(mine.Overlaps(boxes[i]), where + (i == 0 ? ": on himself" : ": at box " + i));
                        // at his shoulder only where the boxes leave no room lower down on that side of him
                        if (Vector2.Angle(at - chest, dir) > 91f)
                            for (float x = half.x; x <= 1920f - half.x; x += 12f)
                                for (float y = half.y; y <= 1080f - half.y; y += 12f)
                                    Assert.IsFalse(Vector2.Angle(new Vector2(x, y) - chest, dir) < 60f && Clear(new Vector2(x, y), half, boxes, n), where + ": there is room at " + x + ", " + y);
                    }
            }
            finally { CriticalMass.Runtime.Hud.Style.TvSize.Override = null; }
        }

        static bool Clear(Vector2 p, Vector2 half, Rect[] boxes, int n)
        {
            Rect r = HudEdgeMarkers.Box(p, half + new Vector2(36f, 36f), 1f);
            if (p.x < 102f || p.y < 118f || p.x > 1818f || p.y > 962f) return false;
            for (int i = 0; i < n; i++) if (r.Overlaps(boxes[i])) return false;
            return true;
        }

        /// <summary>The kaiju anywhere round him, small, grown and as large as it is from behind him, and the hill on every side: in its moment the mark is never on its
        /// head or chest, and off all of it wherever that leaves a place; after the moment never on head and chest while there is a place.</summary>
        [Test]
        public void TheMarkIsNeverOnTheKaijusHeadAndChest([Values] bool strict, [Values(150, 320, 620)] int wide, [Values(-500, -200, 0, 300, 600)] int beside, [Values(-250, 0, 200)] int up)
        {
            CriticalMass.Runtime.Hud.Style.TvSize.Override = false;
            try
            {
                var boxes = new Rect[HudEdgeMarkers.MaxPanels];
                Vector2 me = new Vector2(960f, 540f);
                boxes[0] = DemoHillMark.BodyBox(new Vector2(960f, 505f), new Vector2(960f, 575f), 28f, 0.8f);
                int n = 2;
                foreach (DemoBox b in Enum.GetValues(typeof(DemoBox)))
                    if (DemoHudLayout.Shown(b, false) && b != DemoBox.Prompt) boxes[n++] = HudEdgeMarkers.ToSpace(DemoHudLayout.Of(b, true, false), 1920f, 1080f, 1f);
                var whole = new Rect(960f + beside - wide * 0.5f, 540f + up - wide * 0.6f, wide, wide * 1.2f);
                var face = Rect.MinMaxRect(whole.xMin, whole.yMin + whole.height * DemoHillMark.ChestFrom, whole.xMax, whole.yMax);
                Vector2 half = DemoHillMark.Half * DemoHillMark.Later;
                int hidden = 0, onLegs = 0;
                for (int deg = 0; deg < 360; deg += 3)
                {
                    var dir = new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));
                    int side = 0;
                    Vector2? last = null;
                    bool shown = HudEdgeMarkers.OffTheKaiju(me, dir, half, 1920f, 1080f, 1f, 70f, boxes, n, 0, 1, whole, face, strict, ref side, ref last, out Vector2 at);
                    Assert.AreEqual(face, boxes[1], "the other marks keep off head and chest");
                    if (!shown) { hidden++; continue; }
                    Rect mine = HudEdgeMarkers.Box(at, half, 1f);
                    Assert.IsFalse(mine.Overlaps(face), deg + " degrees: on head or chest");
                    if (strict && mine.Overlaps(whole)) onLegs++;
                }
                Assert.AreEqual(0, hidden, "there is room for it beside the kaiju");
                Assert.AreEqual(0, onLegs, "and off its legs as well");
            }
            finally { CriticalMass.Runtime.Hud.Style.TvSize.Override = null; }
        }

        /// <summary>It fills the picture: in its moment the mark is put away, later it may stand there. And while it sways the mark does not leap from one side to the other.</summary>
        [Test]
        public void TheMarkGivesWayToAKaijuThatFillsThePictureAndDoesNotLeap()
        {
            var boxes = new Rect[HudEdgeMarkers.MaxPanels];
            boxes[0] = HudEdgeMarkers.Nowhere;
            Vector2 half = DemoHillMark.Half * DemoHillMark.Later, me = new Vector2(960f, 540f);
            var all = new Rect(0f, 0f, 1920f, 1080f);
            int side = 0;
            Vector2? last = null;
            Assert.IsFalse(HudEdgeMarkers.OffTheKaiju(me, Vector2.up, half, 1920f, 1080f, 1f, 70f, boxes, 2, 0, 1, all, all, true, ref side, ref last, out _));
            Assert.IsTrue(HudEdgeMarkers.OffTheKaiju(me, Vector2.up, half, 1920f, 1080f, 1f, 70f, boxes, 2, 0, 1, all, all, false, ref side, ref last, out _));
            last = null;
            Vector2 before = Vector2.zero;
            for (int f = 0; f < 240; f++)
            {
                float sway = 25f * Mathf.Sin(f * 0.2f);
                var kaiju = new Rect(760f + sway, 640f, 400f, 440f);
                Assert.IsTrue(HudEdgeMarkers.OffTheKaiju(me, Vector2.up, half, 1920f, 1080f, 1f, 70f, boxes, 2, 0, 1, kaiju, kaiju, true, ref side, ref last, out Vector2 at));
                Assert.IsFalse(HudEdgeMarkers.Box(at, half, 1f).Overlaps(kaiju));
                if (f > 0) Assert.Less((at - before).magnitude, 200f, "frame " + f);
                before = at;
            }
        }

        /// <summary>The hill straight behind him in third person: beside his legs, low, and it does not jump from side to side while he sways.</summary>
        [Test]
        public void BehindHimTheMarkKeepsItsSide()
        {
            CriticalMass.Runtime.Hud.Style.TvSize.Override = false;
            Vector2 feet = Seen(0, 14, 4.4, 2.2, 65, out float perU), head = Seen(DemoHillMark.BodyHigh, 14, 4.4, 2.2, 65, out _), chest = Seen(1, 14, 4.4, 2.2, 65, out _);
            var boxes = new Rect[HudEdgeMarkers.MaxPanels];
            boxes[0] = DemoHillMark.BodyBox(feet, head, DemoHillMark.BodyWide * perU, 0.24f);
            boxes[1] = HudEdgeMarkers.ToSpace(DemoHudLayout.Of(DemoBox.Prompt, true, false), 1920f, 1080f, 1f);
            Vector2 half = DemoHillMark.Half * DemoHillMark.Big;
            var others = new[] { boxes[1] };
            Assert.IsTrue(HudEdgeMarkers.Box(HudEdgeMarkers.NearTheRay(chest, Vector2.down, half, 1920f, 1080f, 1f, 70f, others, 1), half, 1f).Overlaps(boxes[0]), "without his body in the list it lies on his legs");
            foreach (int start in new[] { -40, 40 })
            {
                int side = 0;
                Vector2 Put(float lean) => HudEdgeMarkers.NearTheRay(chest, new Vector2(Mathf.Sin(lean * Mathf.Deg2Rad), -Mathf.Cos(lean * Mathf.Deg2Rad)), half, 1920f, 1080f, 1f, 70f, boxes, 2, 0, ref side);
                Put(start);
                int kept = side;
                Assert.AreEqual(Math.Sign(start), kept, "on the side the hill is on");
                Vector2 rest = Put(0f);
                Assert.Less(rest.y, chest.y, "low, beside his legs");
                for (int i = 0; i < 60; i++)
                {
                    Vector2 at = Put(12f * Mathf.Sin(i * 0.7f));
                    Assert.AreEqual(kept, side, "it jumped over him");
                    Assert.Less((at - rest).magnitude, 1f, "it is at rest while he sways");
                }
                Put(-start);
                Assert.AreEqual(-kept, side, "the hill is on the other side now");
            }
        }

        [Test]
        public void TheWayInTheWorldWaitsForAYesAndForTheLine()
        {
            HillTrail.Override = null;
            Assert.IsFalse(HillTrail.Default, "the owners see pictures first");
            Assert.IsTrue(HillTrail.Due(true, true, true, true, true));
            Assert.IsFalse(HillTrail.Due(false, true, true, true, true), "off");
            Assert.IsFalse(HillTrail.Due(true, true, true, false, true), "he has been there and is not lost");
            Assert.IsFalse(HillTrail.Due(true, true, true, true, false), "the line sends him somewhere else, or warns him");
            var map = new MapDef { Width = 60, Height = 60, Cells = new byte[3600], Hill = new HillDef { X = 30, Z = 30 } };
            for (int i = 0; i < map.Cells.Length; i++) map.Cells[i] = Cell.Floor;
            HillTrailView.BannerSpot(map, 7, out double bx, out double bz);
            Assert.AreEqual(30, bx, 0.01);
            Assert.AreEqual(22.2, bz, 0.01, "behind the ring");
            Assert.Greater(SimSpace.ToWorld(bx, 0, bz).z, SimSpace.ToWorld(30, 0, 30).z, "that is up on the screen");
            map.Cells[22 * 60 + 30] = 0;
            HillTrailView.BannerSpot(map, 7, out bx, out bz);
            Assert.AreNotEqual(30, bx, "not over a gap");
            Assert.AreEqual(7.8, Math.Sqrt((bx - 30) * (bx - 30) + (bz - 30) * (bz - 30)), 0.01);
            Assert.AreEqual(0f, HillTrailView.HeadSize(0f));
            Assert.AreEqual(1f, HillTrailView.HeadSize(8f));
            Assert.AreEqual(0f, HillTrailView.HeadSize(HillTrailView.First + HillTrailView.Heads * HillTrailView.Gap), 1e-4f, "nothing pops at the end");
        }

        /// <summary>Every face looks outwards: a shape that is inside out shows only its ink line.</summary>
        [Test]
        public void TheShapesAreNotInsideOut()
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            HillTrailView.HeadMesh(v, t);
            int up = 0;
            for (int i = 0; i < t.Count; i += 3)
            {
                Vector3 n = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                Assert.Greater(n.magnitude, 1e-4f);
                Assert.Greater(n.y, -1e-4f, "nothing looks into the ground");
                if (n.y > 1e-3f) up++;
            }
            Assert.AreEqual(4, up, "two strokes of two triangles");
            v.Clear(); t.Clear();
            HillTrailView.PoleMesh(v, t);
            for (int i = 0; i < t.Count; i += 3)
            {
                Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]], n = Vector3.Cross(b - a, c - a), mid = (a + b + c) / 3f;
                Assert.Greater(Vector3.Dot(n, new Vector3(mid.x, 0f, mid.z)) + Mathf.Max(0f, n.y), 0f, "the pole's sides look away from its middle");
            }
            v.Clear(); t.Clear();
            HillTrailView.ClothMesh(v, t);
            Assert.AreEqual(0, t.Count % 12);
            Vector3 first = Vector3.Cross(v[t[1]] - v[t[0]], v[t[2]] - v[t[0]]);
            Assert.Greater(first.y, 0f, "its front looks at the sky");
            Assert.Less(first.z, 0f, "and at the camera");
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
