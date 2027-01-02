using System.Collections.Generic;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Player;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.View.Affordance;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The sandbox match screen: one message at a time, no box on another, helpers only while they are of use, and the
    /// kaiju box after the hatch.</summary>
    public sealed class DemoHudTests
    {
        float _now;

        double _pace = 1;

        [SetUp]
        public void SetUp()
        {
            DemoHud.Override = true;
            _pace = CriticalMass.Runtime.Flow.MatchSpeed.DisplayPace;
            CriticalMass.Runtime.Flow.MatchSpeed.DisplayPace = 1;   // a match played in this Editor before leaves its own
            DemoMessages.Clear();
            _now = 1000f;
            DemoMessages.Tick(_now, false);
        }

        [TearDown]
        public void TearDown()
        {
            DemoMessages.Clear();
            CriticalMass.Runtime.Flow.MatchSpeed.DisplayPace = _pace;
            DemoHud.Override = null;
            MatchScreenTwo.Override = null;
            FirstMinutes.Override = null;
            MenuLook.WoodMatch = false;
        }

        void Wait(float seconds, bool held = false)
        {
            for (float t = 0f; t < seconds - 1e-4f; t += 0.1f) DemoMessages.Tick(_now += 0.1f, held);
        }

        // ---- one place, one message, most urgent first

        [Test]
        public void TheKaijuPushesATipAsideAndTheTipComesBack()
        {
            DemoMessages.Say("MINER: DIG WITH E", Urgency.Tip, 5f);
            Wait(0.5f);
            DemoMessages.Say("THE EGG IS CORRUPTED", Urgency.Alarm, 3f);
            Assert.AreEqual("The egg is corrupted", DemoMessages.Text, "the alarm does not wait");
            Wait(3.2f);
            StringAssert.StartsWith("Miner", DemoMessages.Text, "the tip had time left");
            Wait(6f);
            Assert.IsNull(DemoMessages.Text, "then the goal line shows");
        }

        [Test]
        public void ATipNeverCoversNews()
        {
            DemoMessages.Say("CRIMSON TOOK THE HILL", Urgency.News, 3f);
            DemoMessages.Say("MINER: DIG WITH E", Urgency.Tip, 4f);
            Assert.AreEqual("Crimson took the hill", DemoMessages.Text);
            Assert.AreEqual(1, DemoMessages.WaitingCount);
            Wait(3.2f);
            StringAssert.StartsWith("Miner", DemoMessages.Text);
        }

        [Test]
        public void EqualsTakeTurnsAndTheMostUrgentGoesFirst()
        {
            DemoMessages.Say("One", Urgency.News, 4f);
            DemoMessages.Say("Tip", Urgency.Tip, 3f);
            DemoMessages.Say("Two", Urgency.News, 3f);
            Wait(1f);
            Assert.AreEqual("One", DemoMessages.Text, "a line can be read before the next one comes");
            Wait(DemoMessages.BannerGap - 1.5f);
            Assert.AreNotEqual("Two", DemoMessages.Text, "one banner in eight seconds");
            Wait(0.8f);
            Assert.AreEqual("Two", DemoMessages.Text);
        }

        [Test]
        public void TheSameNewsIsNotSaidTwiceAndAnAnswerDoesNotCostABannerItsPlace()
        {
            DemoMessages.Say(DemoHudWords.KaijuDown, Urgency.Alarm, 4f);
            Wait(1f);
            Assert.AreEqual("The kaiju is down", DemoMessages.Text);
            Wait(5f);
            DemoMessages.Say("The kaiju is down", Urgency.News, 3f);   // the voice, six seconds later
            Assert.AreEqual(0, DemoMessages.WaitingCount);
            Wait(5f);
            Assert.IsNull(DemoMessages.Text);
            DemoMessages.Say("The kaiju chose Azure", Urgency.News, 5f);
            Wait(1f);
            DemoMessages.Say("Too far", Urgency.Answer, 1.8f);
            Assert.AreEqual("Too far", DemoMessages.Text, "an answer comes at once");
            Wait(2f);
            Assert.AreEqual("The kaiju chose Azure", DemoMessages.Text, "and the news comes back");
        }

        [Test]
        public void BannersNeverComeCloserThanEightSeconds()
        {
            int seen = DemoMessages.Version;
            float last = float.NegativeInfinity;
            for (int i = 0; i < 600; i++)
            {
                if (i % 7 == 0) DemoMessages.Say("News " + i, i % 14 == 0 ? Urgency.Alarm : Urgency.News, 2f);
                Wait(0.1f);
                if (DemoMessages.Version == seen) continue;
                seen = DemoMessages.Version;
                if (DemoMessages.Text == null) continue;
                Assert.GreaterOrEqual(_now - last, DemoMessages.BannerGap - 0.11f);
                last = _now;
            }
            Assert.Greater(last, 0f);
        }

        [Test]
        public void TheEggsLastTenSecondsHaveTheLineToThemselves()
        {
            Assert.IsFalse(DemoGuide.WarnNow(true, 10.1));
            Assert.IsTrue(DemoGuide.WarnNow(true, 10));
            Assert.IsFalse(DemoGuide.WarnNow(true, 7.9), "the box says 8: ten is not true any more");
            Assert.IsFalse(DemoGuide.WarnNow(false, 10));
            DemoMessages.KeepFree = true;
            DemoMessages.Say("Fern got the first knock-out", Urgency.News, 3f);
            Wait(1f);
            Assert.IsNull(DemoMessages.Text, "it waits");
            DemoMessages.KeepFree = false;
            DemoMessages.Say(DemoGuide.EggWarning, Urgency.Alarm, DemoGuide.EggWarningSeconds);
            Assert.AreEqual(DemoGuide.EggWarning, DemoMessages.Text);
            DemoMessages.Drop(DemoGuide.EggWarning);
            Assert.IsNull(DemoMessages.Text);
        }

        [Test]
        public void OldNewsAndSmallNotesAreDropped()
        {
            DemoMessages.Say("Alarm", Urgency.Alarm, 6f);
            DemoMessages.Say("Note", Urgency.Note, 3f);
            Assert.AreEqual(0, DemoMessages.WaitingCount, "a note never waits");
            DemoMessages.Say("Tip", Urgency.Tip, 3f);
            Wait(6.2f);
            Assert.IsNull(DemoMessages.Text, "the tip waited too long to be of use");
        }

        [Test]
        public void TheSameWordsAgainDoNotBlinkAndTooManyDropTheLeastUrgent()
        {
            DemoMessages.Say("Alarm", Urgency.Alarm, 6f);
            int v = DemoMessages.Version;
            DemoMessages.Say("Alarm", Urgency.Alarm, 6f);
            Assert.AreEqual(v, DemoMessages.Version);
            DemoMessages.Say("Tip", Urgency.Tip, 3f);
            for (int i = 0; i < DemoMessages.Waiting; i++) DemoMessages.Say("News " + i, Urgency.News, 3f);
            Assert.AreEqual(DemoMessages.Waiting, DemoMessages.WaitingCount);
            Wait(1.6f);
            StringAssert.StartsWith("Alarm", DemoMessages.Text, "news does not cut an alarm short");
        }

        [Test]
        public void AFullScreenMomentUsesNothingUp()
        {
            DemoMessages.Say("Alarm", Urgency.Alarm, 3f);
            Wait(10f, true);
            Assert.AreEqual("Alarm", DemoMessages.Text);
            Wait(3.2f);
            Assert.IsNull(DemoMessages.Text);
        }

        [Test]
        public void BannersKnowTheirPlace()
        {
            Assert.AreEqual(Urgency.Alarm, DemoMessages.UrgencyOf(new BannerSpec { Headline = "THE EGG IS CORRUPTED", Style = BannerStyle.Corruption, Priority = 2 }));
            Assert.AreEqual(Urgency.News, DemoMessages.UrgencyOf(new BannerSpec { Headline = "HILL LOST", Priority = 3 }));
            Assert.AreEqual(Urgency.Tip, DemoMessages.UrgencyOf(new BannerSpec { Headline = "YOU ARE AZURE", Priority = 1 }));
        }

        // ---- no box on another, at both sizes

        static readonly DemoBox[] All =
        {
            DemoBox.Score, DemoBox.Line, DemoBox.Kaiju, DemoBox.Load, DemoBox.Player, DemoBox.Map, DemoBox.Tag, DemoBox.Prompt, DemoBox.Frozen, DemoBox.Wood,
        };

        static List<Rect> Boxes(float k, bool hot, bool panel)
        {
            var l = new List<Rect>();
            foreach (DemoBox b in All)
                if (DemoHudLayout.Shown(b, panel)) { Rect r = DemoHudLayout.Of(b, hot, panel); l.Add(new Rect(r.x * k, r.y * k, r.width * k, r.height * k)); }
            if (panel) { Rect p = DemoHudLayout.PanelBoard; l.Add(new Rect(p.x * k, p.y * k, p.width * k, p.height * k)); }
            return l;
        }

        [Test]
        public void NoBoxTouchesAnotherOrTheOpenPanel([Values(1280, 1920)] int w, [Values(false, true)] bool hot, [Values(false, true)] bool panel)
        {
            float h = w * 9f / 16f;
            List<Rect> all = Boxes(HudLayout.Scale(w, h), hot, panel);
            for (int i = 0; i < all.Count; i++)
            {
                Assert.IsTrue(all[i].xMin >= 0f && all[i].yMin >= 0f && all[i].xMax <= w && all[i].yMax <= h, "off the screen: " + all[i]);
                for (int j = i + 1; j < all.Count; j++) Assert.IsFalse(all[i].Overlaps(all[j]), all[i] + " and " + all[j]);
            }
        }

        [Test]
        public void EdgeMarkersKeepClearOfEveryBoxAndEachOther([Values(1280, 1920)] int w, [Values(false, true)] bool panel)
        {
            float h = w * 9f / 16f, k = HudLayout.Scale(w, h);
            List<Rect> boxes = Boxes(k, true, panel);
            var panels = new Rect[boxes.Count + 8];
            for (int i = 0; i < boxes.Count; i++) panels[i] = new Rect(boxes[i].x, h - boxes[i].yMax, boxes[i].width, boxes[i].height);   // y up
            for (int a = 0; a < 72; a++)
            {
                float t = a * Mathf.PI / 36f;
                var want = new Vector2(w * 0.5f + Mathf.Cos(t) * w, h * 0.5f + Mathf.Sin(t) * w);
                int n = boxes.Count;
                for (int m = 0; m < 4; m++)   // four things in the same direction
                {
                    Vector2 at = HudEdgeMarkers.Place(want, HudEdgeMarkers.MarkerHalf, w, h, k, 0f, panels, n);
                    Rect r = HudEdgeMarkers.Box(at, HudEdgeMarkers.MarkerHalf, k);
                    for (int i = 0; i < n; i++) Assert.IsFalse(r.Overlaps(panels[i]), "marker " + m + " toward " + a * 5 + " degrees: " + r + " on " + panels[i]);
                    panels[n++] = r;
                }
            }
        }

        // ---- only while it is of use

        [Test]
        public void TheDiggingMarksShowOnlyWhileTheToolWorksHere()
        {
            Assert.IsFalse(TerrainAffordanceView.UsableNow(null, ClassId.Miner, false));
            Assert.IsFalse(TerrainAffordanceView.UsableNow(new AffTarget(), ClassId.Miner, false), "nothing in front of the Miner");
            Assert.IsFalse(TerrainAffordanceView.UsableNow(new AffTarget { Has = true }, ClassId.Miner, false), "the other team's ground");
            Assert.IsFalse(TerrainAffordanceView.UsableNow(new AffTarget { Has = true, Valid = true }, ClassId.Miner, true), "in a fight");
            Assert.IsTrue(TerrainAffordanceView.UsableNow(new AffTarget { Has = true, Valid = true }, ClassId.Miner, false));
            Assert.IsTrue(TerrainAffordanceView.UsableNow(new AffTarget { Has = true }, ClassId.Builder, false), "a Builder lines the piece up");
        }

        [Test]
        public void TheMapAndItsTagMakeRoomForThePanel()
        {
            Assert.IsTrue(DemoHudLayout.Shown(DemoBox.Map, false));
            Assert.IsFalse(DemoHudLayout.Shown(DemoBox.Map, true));
            foreach (bool panel in new[] { false, true }) Assert.IsFalse(DemoHudLayout.Shown(DemoBox.Tag, panel), "a presenter's key is on no player's screen");
            Assert.IsFalse(DemoHudLayout.Shown(DemoBox.Frozen, false));
            Assert.IsTrue(DemoHudLayout.Shown(DemoBox.Frozen, true));
            Assert.IsTrue(DemoHudLayout.Shown(DemoBox.Kaiju, true));
        }

        // ---- the number belongs to the fighter who was hit

        [Test]
        public void ADamageNumberStandsClearAboveTheBarAndTheName()
        {
            const float top = 590f;   // the upper edge of the bar, or of the name when it shows
            foreach (float size in new[] { 32f, 34f, DamageNumbers.DemoHardSize })
                foreach (float rise in new[] { 0f, 40f, 400f })
                    for (int stack = 0; stack < 3; stack++)
                    {
                        Vector2 p = DamageNumbers.OverHead(600f, top, size, rise, stack);
                        Assert.GreaterOrEqual(p.y - size * 0.5f, top + DamageNumbers.DemoAir - 0.01f, "never on the bar or the name");
                        Assert.LessOrEqual(p.y - size * 0.5f, top + 50f, "never so far that it belongs to nobody");
                        Assert.LessOrEqual(Mathf.Abs(p.x - 600f), DamageNumbers.DemoSide);
                    }
            Assert.AreEqual("38!", DemoHudWords.HardHit(38));
        }

        /// <summary>A swing of 20 and one of 23 are both plain swings: one look. The big pink one means something: from behind or on an
        /// opening, 40 or more, or the knock-out. It is the same letters, bigger.</summary>
        [Test]
        public void TwoPlainSwingsLookTheSameAndAHardHitMeansSomething()
        {
            DemoHud.Override = true;
            try
            {
                Assert.AreEqual(DamageNumbers.ColourFor(DamageNumbers.Kind.Hit), DamageNumbers.ColourFor(DamageNumbers.Kind.Heavy));
                Assert.AreEqual(DamageNumbers.SizeFor(DamageNumbers.Kind.Hit, false), DamageNumbers.SizeFor(DamageNumbers.Kind.Heavy, false));
                Assert.IsFalse(DamageNumbers.Hard(DamageNumbers.Kind.Heavy), "heavy starts at 20, in the middle of everybody's swing");
                foreach (DamageNumbers.Kind k in new[] { DamageNumbers.Kind.Crit, DamageNumbers.Kind.Critical })
                {
                    Assert.IsTrue(DamageNumbers.Hard(k), k.ToString());
                    Assert.AreEqual(DemoHudLook.Hard, DamageNumbers.ColourFor(k));
                    Assert.Greater(DamageNumbers.SizeFor(k, false), DamageNumbers.SizeFor(DamageNumbers.Kind.Hit, false));
                }
            }
            finally { DemoHud.Override = null; }
        }

        [Test]
        public void BarsTellTheTeamsApartByShapeToo()
        {
            Assert.AreEqual(ShapeKind.Slant, HealthBars.DemoShape(true));
            Assert.AreEqual(ShapeKind.RoundRect, HealthBars.DemoShape(false));
        }

        // ---- the markers on the screen's edge

        /// <summary>A panel's place comes from the canvas, so a camera that kicks this frame cannot move it.</summary>
        [Test]
        public void APanelsPlaceIsReadFromTheCanvas()
        {
            Rect canvas = new Rect(-960f, -540f, 1920f, 1080f);
            // the player card, at 1280 x 720
            Rect r = HudKeepOut.OnScreen(new Vector2(-936f, -516f), new Vector2(-388f, -392f), canvas, new Vector2(1280f, 720f));
            Assert.AreEqual(16f, r.xMin, 0.01f);
            Assert.AreEqual(16f, r.yMin, 0.01f);
            Assert.AreEqual(548f / 1.5f, r.width, 0.01f);
            Assert.AreEqual(124f / 1.5f, r.height, 0.01f);
        }

        /// <summary>Five markers that all want the same spot, anywhere round the edge: each finds its own, off every box.</summary>
        [Test]
        public void MarkersKeepOffEveryBoxAndOffEachOther([Values(1280, 1920)] int width, [Values] bool panel)
        {
            float k = width / HudLayout.RefW, w = width, h = HudLayout.RefH * k;
            var boxes = new List<Rect>();
            foreach (DemoBox b in All)
            {
                if (!DemoHudLayout.Shown(b, panel)) continue;
                Rect box = DemoHudLayout.Of(b, true, panel);
                if (b == DemoBox.Prompt) box = new Rect(box.x - DemoHudLayout.PromptAir, box.y, box.width + 2f * DemoHudLayout.PromptAir, box.height);
                boxes.Add(HudEdgeMarkers.ToSpace(box, w, h, k));
            }
            Rect board = HudEdgeMarkers.ToSpace(DemoHudLayout.PanelBoard, w, h, k);
            if (panel) boxes.Add(board);
            float free = panel ? HudEdgeMarkers.FreeWidth(w, k) : w;
            if (panel) Assert.AreEqual(board.xMin, free, 0.5f);
            for (int step = 0; step < 72; step++)
            {
                float a = step * Mathf.PI / 36f;
                Vector2 want = new Vector2(w * 0.5f + Mathf.Cos(a) * w * 0.6f, h * 0.5f + Mathf.Sin(a) * h * 0.6f);
                var all = new List<Rect>(boxes);
                var placed = new List<Rect>();
                for (int m = 0; m < 5; m++)
                {
                    Vector2 at = HudEdgeMarkers.Place(want, HudEdgeMarkers.MarkerHalf, free, h, k, 70f * k, all.ToArray(), all.Count);
                    Rect me = HudEdgeMarkers.Box(at, HudEdgeMarkers.MarkerHalf, k);
                    foreach (Rect box in boxes) Assert.IsFalse(me.Overlaps(box), "marker " + m + " at " + at + " on " + box);
                    foreach (Rect other in placed) Assert.IsFalse(me.Overlaps(other), "two markers at " + at);
                    Assert.IsTrue(me.xMin >= -0.5f && me.yMin >= -0.5f && me.xMax <= w + 0.5f && me.yMax <= h + 0.5f, "marker " + m + " leaves the screen at " + at);
                    placed.Add(me);
                    all.Add(HudEdgeMarkers.Taken(at, HudEdgeMarkers.MarkerHalf, k));
                }
            }
        }

        [Test]
        public void EveryDistanceWearsTheSameLetters()
        {
            var root = new GameObject("Root", typeof(RectTransform));
            try
            {
                UnityEngine.UI.Text a = CriticalMass.Runtime.Menu.MenuUi.Label(root.transform, "A", CMTokens.Mono, 24, Color.white, TextAnchor.MiddleCenter, 0f, 0f, 80f, 26f, "55 m", 2.5f);
                UnityEngine.UI.Text b = DemoHudUi.Words(root.transform, "B", CMTokens.Ui, DemoHudUi.DistancePx, DemoHudLook.Cream, TextAnchor.MiddleCenter, 0f, 0f, 88f, "47 m");
                Assert.AreNotEqual(b.font, a.font);
                DemoHudUi.AsDistance(a);
                Assert.AreEqual(b.font, a.font);
                Assert.AreEqual(b.color, a.color);
            }
            finally { Object.DestroyImmediate(root); }
        }

        // ---- a crowd: names for the few that matter

        [Test]
        public void InACrowdOnlyTheTargetAndTheNearestAreNamed()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            World w = World.CreateWorld(new WorldOptions { Config = cfg, Seed = 7, TeamSize = 6 });
            int me = 0, named = 0, enemies = 0, near = 0;
            for (int i = 0; i < w.ActorCount; i++)
            {
                w.X[i] = w.X[me];
                w.Z[i] = w.Z[me];
                if (w.Actors[i].Team == w.Actors[me].Team) continue;
                enemies++;
                w.X[i] += 1.0 + 0.5 * enemies;
                if (enemies <= 2) near |= 1 << i;
            }
            for (int i = 0; i < w.ActorCount; i++)
                if (w.Actors[i].Team != w.Actors[me].Team && CrowdTags.NameShown(w, me, i)) named |= 1 << i;
            Assert.AreEqual(6, enemies);
            Assert.AreEqual(near, named, "the two nearest; nobody is being fought yet");
        }

        // ---- the words, and the built screen

        [Test]
        public void ANewClassDropsTheOldClassesTip()
        {
            DemoMessages.Say("Demolitionist: throw a bomb with F", Urgency.Tip, 5f);
            Wait(1f);
            DemoMessages.Say("Crimson took the hill", Urgency.News, 3f);
            DemoMessages.DropTips();
            Assert.AreEqual("Crimson took the hill", DemoMessages.Text, "news is about everybody");
            Assert.AreEqual(1, DemoMessages.WaitingCount, "said in the last moment: it may be about the new class");
            Wait(1f);
            DemoMessages.DropTips();
            Assert.AreEqual(0, DemoMessages.WaitingCount);
            Wait(4f);
            DemoMessages.Say("Builder: pick with Q", Urgency.Tip, 5f);
            Wait(1f);
            DemoMessages.DropTips();
            Assert.IsNull(DemoMessages.Text);
        }

        [Test]
        public void BigMomentsArePlainSentencesOrSilent()
        {
            foreach (CriticalMass.Runtime.View.Moments.MomentId id in System.Enum.GetValues(typeof(CriticalMass.Runtime.View.Moments.MomentId)))
            {
                string s = DemoHudWords.Moment(id, KaijuState.Azure);
                if (s != null) StringAssert.DoesNotContain("erserk", s);
            }
            Assert.IsNull(DemoHudWords.Moment(CriticalMass.Runtime.View.Moments.MomentId.Overcharged, KaijuState.Azure));
            Assert.AreEqual("The kaiju chose Azure", DemoHudWords.Moment(CriticalMass.Runtime.View.Moments.MomentId.Hatch, KaijuState.Azure));
            Assert.AreEqual("It's wild and frightened. Get clear!", DemoHudWords.Moment(CriticalMass.Runtime.View.Moments.MomentId.Hatch, KaijuState.Berserk));
            Assert.AreEqual(DemoHudWords.WildEgg, DemoHudWords.Moment(CriticalMass.Runtime.View.Moments.MomentId.Berserk, KaijuState.Berserk, false));
        }

        [Test]
        public void AShortPromptKeepsTheThrowKeys()
        {
            var root = new GameObject("Root", typeof(RectTransform));
            try
            {
                var go = new GameObject("View");
                go.transform.SetParent(root.transform, false);
                DemoHudView v = go.AddComponent<DemoHudView>();
                v.Build(root.transform);
                v.SetPrompt(3, "FEED THE EGG", "Interact", 5, -1f);
                StringAssert.Contains("Feed the egg", v.PromptLine);
                StringAssert.Contains("throw 5", v.PromptLine);
                StringAssert.Contains("throw all", v.PromptLine);
                Assert.Less(v.Box(DemoBox.Prompt).sizeDelta.x, DemoHudLayout.PromptMax, "it all fits");
                v.SetPrompt(3, "FEED THE EGG", "Interact", -1, -1f);
                StringAssert.DoesNotContain("throw", v.PromptLine);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void TheHillsMarkSaysHillAndIsBiggerForTheFirstMinute()
        {
            Assert.AreEqual("HILL", DemoHillMark.Word);
            Assert.Greater(DemoHillMark.SizeAt(0), 1.3f);
            Assert.Greater(DemoHillMark.SizeAt(59.9), 1.3f);
            Assert.AreEqual(DemoHillMark.Later, DemoHillMark.SizeAt(60));
            Assert.Greater(DemoHillMark.Later, 1f, "it is the one mark everybody needs");
            Assert.AreEqual(DemoHillMark.Big, DemoHillMark.SizeAt(200, false), "he has not been there yet");
            // Bigger or not, it finds a place on the edge that is clear of every box, and the next marker keeps clear of it.
            var boxes = new Rect[HudEdgeMarkers.MaxPanels];
            foreach (bool panel in new[] { false, true })
            foreach (float size in new[] { DemoHillMark.Big, DemoHillMark.Later, 1f })
            {
                int n = 0;
                foreach (DemoBox b in System.Enum.GetValues(typeof(DemoBox)))
                    if (DemoHudLayout.Shown(b, panel)) boxes[n++] = HudEdgeMarkers.ToSpace(DemoHudLayout.Of(b, true, panel), 1920f, 1080f, 1f);
                float free = panel ? HudEdgeMarkers.FreeWidth(1920f, 1f) : 1920f;
                Vector2 half = HudEdgeMarkers.MarkerHalf * size;
                foreach (Vector2 want in new[] { new Vector2(60, 60), new Vector2(960, 1060), new Vector2(1900, 540), new Vector2(20, 900), new Vector2(1800, 1070) })
                {
                    Vector2 hill = HudEdgeMarkers.Place(want, half, free, 1080f, 1f, 70f, boxes, n);
                    Rect mine = HudEdgeMarkers.Box(hill, half, 1f);
                    for (int i = 0; i < n; i++) Assert.IsFalse(mine.Overlaps(boxes[i]), want + " at size " + size + " sits on box " + i);
                    boxes[n] = HudEdgeMarkers.Taken(hill, half, 1f);
                    Vector2 young = HudEdgeMarkers.Place(want, HudEdgeMarkers.MarkerHalf, free, 1080f, 1f, 70f, boxes, n + 1);
                    Assert.IsFalse(mine.Overlaps(HudEdgeMarkers.Box(young, HudEdgeMarkers.MarkerHalf, 1f)), "the young kaiju's marker is on the hill's");
                }
            }
        }

        [Test]
        public void TheEggBoxSaysWhoIsWinningItAndTheHatchSaysWhoItChose()
        {
            Assert.AreEqual("Nobody has fed it yet", DemoHudWords.Fed(KaijuState.Egg, false, 0, 0));
            Assert.AreEqual("Azure has fed it more", DemoHudWords.Fed(KaijuState.Egg, false, 12, 5));
            Assert.AreEqual("Crimson has fed it more", DemoHudWords.Fed(KaijuState.Egg, false, 5, 5.5));
            Assert.AreEqual("Both have fed it the same", DemoHudWords.Fed(KaijuState.Egg, false, 5, 5));
            Assert.AreEqual("The kaiju chose Crimson", DemoHudWords.Fed(KaijuState.Crimson, true, 5, 9));
            Assert.AreEqual("The kaiju chose nobody", DemoHudWords.Fed(KaijuState.Neutral, true, 5, 5));
            Assert.AreEqual("The kaiju went wild", DemoHudWords.Fed(KaijuState.Berserk, true, 9, 5));
            // The box never disagrees with the hatch itself.
            foreach ((double a, double c) in new[] { (0d, 0d), (3d, 0d), (0d, 3d), (4d, 4d) })
            {
                var m = new MatchState { Allegiance = new PerTeam() };
                m.Allegiance.Azure = a;
                m.Allegiance.Crimson = c;
                KaijuState k = CriticalMass.Sim.Core.Kaiju.ResolveHatch(m);
                string fed = DemoHudWords.Fed(KaijuState.Egg, false, a, c), chose = DemoHudWords.Chose(k);
                foreach (string team in new[] { "Azure", "Crimson" }) Assert.AreEqual(fed.Contains(team), chose.Contains(team), fed + " / " + chose);
            }
        }

        [Test]
        public void TheKaijuBoxSaysWhoItFightsForAfterTheHatch()
        {
            Assert.AreEqual("Egg opens", DemoHudWords.Kaiju(KaijuState.Egg, false));
            Assert.AreEqual("Fights for Azure", DemoHudWords.Kaiju(KaijuState.Azure, true));
            Assert.AreEqual("Fights for Crimson", DemoHudWords.Kaiju(KaijuState.Crimson, true));
            Assert.AreEqual("Fights everyone", DemoHudWords.Kaiju(KaijuState.Berserk, true));
            Assert.AreEqual("Fights for nobody", DemoHudWords.Kaiju(KaijuState.Neutral, true));
            Assert.AreEqual("", DemoHudWords.Note(KaijuState.Berserk, true, 100), "its first line says it");
            Assert.AreNotEqual(DemoHudWords.KaijuIcon(KaijuState.Egg, false, false), DemoHudWords.KaijuIcon(KaijuState.Azure, true, false), "a head, not an egg");
            Assert.AreEqual("17:12", DemoHudWords.Clock(1032));
            Assert.AreEqual("0:09", DemoHudWords.Clock(8.2));
            Assert.AreEqual("8 sec", DemoHudWords.Sec(8));
        }

        static HudState State(KaijuState kaiju, bool hatched) => new HudState
        {
            ClockRemaining = 520, ScoreAzure = 152, ScoreCrimson = 139, Hill = HillState.Azure, HillShareAzure = 0.5f, UntilHatch = hatched ? 0 : 72,
            HasPlayer = true, Alive = true, Team = TeamId.Azure, Cls = ClassId.Farmer, Hp = 84, MaxHp = 100, Kaiju = kaiju, Hatched = hatched,
        };

        static string Shown(RectTransform box)
        {
            string s = "";
            foreach (UnityEngine.UI.Text t in box.GetComponentsInChildren<UnityEngine.UI.Text>(false)) s += t.text + "|";
            return s;
        }

        [Test]
        public void TheBuiltScreenShowsTheHatchedKaijuAndDrawsNothingTwice([Values] bool two)
        {
            MatchScreenTwo.Override = two;
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            World w = World.CreateWorld(new WorldOptions { Config = cfg, Seed = 7, TeamSize = 2 });
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.SetCorruption, 35));
            SimStep.Step(w);
            var root = new GameObject("Root", typeof(RectTransform));
            try
            {
                var go = new GameObject("View");
                go.transform.SetParent(root.transform, false);
                DemoHudView v = go.AddComponent<DemoHudView>();
                v.Build(root.transform);
                w.Match.Time = MatchScreenTwo.QuietSeconds + 1;   // the egg box and the news are there
                v.Apply(w, State(KaijuState.Egg, false), false, false, 0.016f);
                StringAssert.Contains("Egg opens|1:12|", Shown(v.Box(DemoBox.Kaiju)));
                v.Apply(w, State(KaijuState.Azure, true), false, false, 0.016f);
                string box = Shown(v.Box(DemoBox.Kaiju));
                StringAssert.Contains(two ? "It fights for your team" : "Fights for Azure", box);
                StringAssert.DoesNotContain("35", box, "its corruption can change nothing any more");
                StringAssert.DoesNotContain(DemoHudWords.Corruption, box);
                StringAssert.DoesNotContain("chose", box, "said once");
                StringAssert.DoesNotContain("hatched", box, "said once");
                StringAssert.DoesNotContain("1:12", box, "nothing left to count down");
                Assert.AreEqual(DemoHudWords.Goal(State(KaijuState.Azure, true).Hill, State(KaijuState.Azure, true).Team, false), v.LineWords);

                HudState still = State(KaijuState.Azure, true);
                v.Apply(w, still, false, false, 0.016f);
                int before = v.Changes;
                for (int i = 0; i < 60; i++) v.Apply(w, still, false, false, 0.016f);
                Assert.AreEqual(before, v.Changes, "a frame in which nothing changed changes nothing on the screen");

                DemoMessages.Say("THE EGG IS CORRUPTED", Urgency.Alarm, 3f);
                v.Apply(w, still, false, false, 0.016f);
                Assert.AreEqual("The egg is corrupted", v.LineWords, "the message takes the goal's place");
                v.Apply(w, still, true, false, 0.016f);
                Assert.IsFalse(v.Box(DemoBox.Tag).gameObject.activeSelf);
                Assert.LessOrEqual(HudLayout.RefW * 0.5f + v.Box(DemoBox.Line).sizeDelta.x * 0.5f, DemoHudLayout.PanelBoard.x);
            }
            finally { Object.DestroyImmediate(root); }
        }

        // ---- the YOU tag, the chip over it, and the first prompt

        [Test]
        public void TheYouTagShrinksAfterTheFirstTenSecondsAndStaysOnTheHead()
        {
            Assert.AreEqual(1f, DemoHudView.YouSizeAt(0));
            Assert.AreEqual(1f, DemoHudView.YouSizeAt(9.9));
            Assert.AreEqual(0.8f, DemoHudView.YouSizeAt(11), 1e-4f);
            Assert.AreEqual(0.8f, DemoHudView.YouSizeAt(400), 1e-4f);
            WithView((v, w) =>
            {
                var head = new Vector2(900f, 500f);
                v.PlaceYou(true, head, TeamId.Azure, false);
                Rect big = DemoHudView.YouRect;
                v.PlaceYou(true, head, TeamId.Azure, false, 0.8f);
                Rect small = DemoHudView.YouRect;
                Assert.AreEqual(big.width * 0.8f, small.width, 0.01f);
                Assert.AreEqual(big.height * 0.8f, small.height, 0.01f);
                Assert.AreEqual(head.x, small.center.x, 0.01f);
                Assert.IsTrue(small.Contains(head), "its point is still the head");
            });
        }

        [Test]
        public void TheChipOverTheTagGrowsAtTvSize()
        {
            WithView((v, w) =>
            {
                try
                {
                    CriticalMass.Runtime.Hud.Style.TvSize.Override = true;
                    var head = new Vector2(900f, 500f);
                    DemoHudView.State(null);
                    v.PlaceYou(true, head, TeamId.Azure, false, 1f);
                    Rect alone = DemoHudView.YouRect;
                    DemoHudView.State(DemoHudWords.GetReady);
                    v.PlaceYou(true, head, TeamId.Azure, false, 1f);
                    Assert.AreEqual(alone.yMax + DemoHudView.StateAir + DemoHudView.StateH * DemoHudView.StateZoom, DemoHudView.YouRect.yMax, 0.01f);
                    Assert.AreEqual(alone.yMin, DemoHudView.YouRect.yMin, 0.01f, "nothing comes nearer to the fighter");
                }
                finally
                {
                    DemoHudView.State(null);
                    CriticalMass.Runtime.Hud.Style.TvSize.Override = null;
                }
            });
        }

        [Test]
        public void WhatHappensToMeIsSaidOverTheTagAndNeverOnMyBody()
        {
            WithView((v, w) =>
            {
                foreach (float size in new[] { 1f, DemoHudView.YouSmall })
                {
                    var head = new Vector2(900f, 500f);
                    v.PlaceYou(true, head, TeamId.Azure, false, size);
                    Rect alone = DemoHudView.YouRect;
                    Assert.AreEqual("", v.StateWords);
                    DemoHudView.State(DemoHudWords.Stunned, 0.5f);
                    v.PlaceYou(true, head, TeamId.Azure, false, size);
                    Assert.AreEqual("Stunned", v.StateWords);
                    Assert.AreEqual(alone.yMin, DemoHudView.YouRect.yMin, 0.01f, "nothing comes nearer to the fighter");
                    Assert.AreEqual(alone.yMax + DemoHudView.StateAir + DemoHudView.StateH, DemoHudView.YouRect.yMax, 0.01f, "names and numbers keep off the chip too");
                    Assert.LessOrEqual(DemoHudView.StateH, 36f, "a small chip");
                    DemoHudView.State(null);
                    v.PlaceYou(true, head, TeamId.Azure, false, size);
                    Assert.AreEqual("", v.StateWords);
                    Assert.AreEqual(alone, DemoHudView.YouRect);
                }
            });
        }

        [Test]
        public void ATeammateBehindMyTagLosesHisNameAndOneBesideItKeepsHis()
        {
            var you = new Rect(-46f, -18f, 92f, 76f);
            Rect Name(float x, float y) => new Rect(x - 40f, y - 13f, 80f, 26f);
            Assert.IsTrue(DemoHudView.HidesName(you, Name(20f, 40f), new Vector2(20f, 10f)), "under the tag");
            Assert.IsTrue(DemoHudView.HidesName(you, Name(20f, 110f), new Vector2(20f, 70f)), "his head is behind the tag, his name above it");
            Assert.IsFalse(DemoHudView.HidesName(you, Name(-130f, 60f), new Vector2(-130f, 30f)), "beside it");
            Assert.IsFalse(DemoHudView.HidesName(you, Name(0f, 190f), new Vector2(0f, 160f)), "well behind me");
        }

        [Test]
        public void HowToLookAroundIsSaidForTheDeviceInHisHand()
        {
            WithView((v, w) =>
            {
                foreach (string words in new[] { CriticalMass.Runtime.Camera.CameraTurnHint.WithMouse, CriticalMass.Runtime.Camera.CameraTurnHint.WithStick, CriticalMass.Runtime.Camera.CameraTurnHint.WithKeys })
                {
                    v.SetPrompt(10, words, null, -1, -1f);
                    StringAssert.Contains(words, v.PromptLine);
                    Assert.LessOrEqual(v.Box(DemoBox.Prompt).sizeDelta.x, DemoHudLayout.PromptMax);
                }
                Assert.AreEqual("Look around with Comma Period", v.PromptLine);
            });
        }

        /// <summary>The jump and the dash stand on the one prompt like every other key, with the key of the device in his hand.</summary>
        [Test]
        public void AMoveIsNamedLikeEveryOtherKey([Values] bool tv)
        {
            CriticalMass.Runtime.Hud.Style.TvSize.Override = tv;
            try
            {
                WithView((v, w) =>
                {
                    v.SetPrompt(14, MoveHints.JumpWords, "Jump", -1, -1f);
                    Assert.AreEqual(CriticalMass.Runtime.Input.InputGlyphs.ForAction("Jump").Words + " jump over it", v.PromptLine);
                    v.SetPrompt(14, MoveHints.DashWords, "Dodge", -1, -1f);
                    Assert.AreEqual(CriticalMass.Runtime.Input.InputGlyphs.ForAction("Dodge").Words + " dash to get there faster", v.PromptLine);
                    v.SetPrompt(14, MoveHints.DodgeWords, "Dodge", -1, -1f);
                    Assert.AreEqual(CriticalMass.Runtime.Input.InputGlyphs.ForAction("Dodge").Words + " dash to dodge", v.PromptLine);
                    v.SetPrompt(15, MoveHints.HitWords, "Attack", -1, -1f);
                    Assert.AreEqual("In reach: " + CriticalMass.Runtime.Input.InputGlyphs.ForAction("Attack").Words + " hit now", v.PromptLine);
                    Assert.LessOrEqual(v.Box(DemoBox.Prompt).sizeDelta.x, DemoHudLayout.PromptMax);
                    v.SetPrompt(14, MoveHints.DashWords, "Dodge", -1, -1f);
                    Assert.Greater(CriticalMass.Runtime.Input.InputGlyphs.ForAction("Dodge").Words.Length, 0);
                    Assert.Less(v.Box(DemoBox.Prompt).sizeDelta.x, 520f, "a key and a reason, not a sentence");
                });
            }
            finally { CriticalMass.Runtime.Hud.Style.TvSize.Override = null; }
        }

        /// <summary>"My panel shows only the crowbar and the plate; the TNT with its wait is nowhere on it": he threw, and learned of the wait from the
        /// refusal, twice, with two reds standing together.</summary>
        [Test]
        public void TheWaitOfTheTntCountsOnTheCard([Values] bool low)
        {
            WithView((v, w) =>
            {
                HudState s = State(KaijuState.Egg, false);
                s.Cls = w.Actors[0].Cls = ClassId.Demolitions;
                s.HasPlayer = s.Alive = true;
                s.MaxHp = 120;
                s.Hp = low ? 24 : 120;
                RectTransform card = v.Box(DemoBox.Player);
                T Part<T>(string name) where T : Graphic => System.Array.Find(card.GetComponentsInChildren<T>(true), g => g.name == name);
                w.Demolitions.TntReadyTick[0] = w.Tick;
                v.Apply(w, s, false, false, 0.016f);
                Text seconds = Part<Text>("Dig Seconds"), lowWord = Part<Text>("Low"), health = Part<Text>("Health");
                RawImage bomb = Part<RawImage>("Dig");
                bool Seen(Graphic g) => g.enabled && g.gameObject.activeInHierarchy;   // the card hides a part by its object
                Assert.IsFalse(Seen(bomb) || Seen(seconds), "ready: the prompt says F, and the card is as it was");
                Vector2 lowAt = lowWord.rectTransform.anchoredPosition;

                w.Demolitions.TntReadyTick[0] = w.Tick + (int)(2.5 * w.Config.SimHz);
                v.Apply(w, s, false, false, 0.016f);
                Assert.IsTrue(Seen(bomb) && Seen(seconds));
                Assert.AreEqual("3", seconds.text, "the seconds the refusal would say");
                Rect at = In(card, bomb.rectTransform);
                foreach (string name in new[] { "Attack", "Skill" }) Assert.IsFalse(at.Overlaps(In(card, Part<RawImage>(name).rectTransform)), name);
                Assert.Less(In(card, health.rectTransform).xMin + health.preferredWidth, at.xMin, "clear of the health");
                if (low)
                {
                    Rect word = In(card, lowWord.rectTransform);
                    Assert.Less(word.xMax, at.xMin);
                    Assert.Less(In(card, health.rectTransform).xMin + health.preferredWidth, word.xMax - lowWord.preferredWidth, "and the warning between the two");
                }

                w.Demolitions.TntReadyTick[0] = w.Tick;
                v.Apply(w, s, false, false, 0.016f);
                Assert.IsFalse(Seen(bomb) || Seen(seconds));
                Assert.AreEqual(lowAt, lowWord.rectTransform.anchoredPosition);
            });
        }

        static Rect In(RectTransform box, RectTransform part)
        {
            var c = new Vector3[4];
            part.GetWorldCorners(c);
            Vector3 a = box.InverseTransformPoint(c[0]), b = box.InverseTransformPoint(c[2]);
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        /// <summary>The corner that waits for the owners: both keys from the first second, and the seconds until he can dash again.</summary>
        [Test]
        public void TheCornerShowsBothKeysAndCountsTheDash()
        {
            WithView((v, w) => Assert.IsNull(v.Box(DemoBox.Moves), "off: nothing new is even built"));
            MovesCorner.Override = true;
            try
            {
                WithView((v, w) =>
                {
                    HudState s = State(KaijuState.Egg, false);
                    v.Apply(w, s, false, false, 0.016f);
                    Assert.IsTrue(v.Box(DemoBox.Moves).gameObject.activeSelf);
                    string At() => "|" + string.Join("|", System.Array.ConvertAll(v.Box(DemoBox.Moves).GetComponentsInChildren<Text>(false), t => t.text)) + "|";
                    StringAssert.Contains("|Jump|", At());
                    StringAssert.Contains("|Dash|", At());
                    StringAssert.DoesNotContain("|3|", At());
                    w.Dodges.Ensure(w);
                    w.Dodges.Ready[0] = w.Tick + (int)(3 * w.Config.SimHz);
                    v.Apply(w, s, false, false, 0.016f);
                    StringAssert.Contains("|3|", At());
                });
            }
            finally { MovesCorner.Override = null; }
        }

        [Test]
        public void HowToWalkIsSaidOnceAtTheStartAndNeverAfterAReturn([Values] bool look)
        {
            FirstMinutes.Override = look;
            Assert.IsTrue(DemoHudWords.MoveDue(0, DemoHudWords.GoToTheHill));
            Assert.IsTrue(DemoHudWords.MoveDue(1, null));
            Assert.IsFalse(DemoHudWords.MoveDue(1, "Move with W A S D to the hill"), "the line at the top says it already");
            Assert.IsFalse(DemoHudWords.MoveDue(DemoHudWords.MoveSeconds, null));
            Assert.Less(DemoHudWords.MoveSeconds, 8, "nobody is knocked out and back again by then");
            WithView((v, w) =>
            {
                v.Apply(w, State(KaijuState.Egg, false), false, false, 0.016f);
                // With the first minutes on, the line at the top has just said who he is; without them nothing else does, so this line says it.
                string start = look ? "Move with" : "You are on team Azure. Move with";
                StringAssert.StartsWith(start, v.PromptLine, "who he is, said once");
                Assert.Greater(v.PromptLine.Length, start.Length, "and the keys");
                Assert.LessOrEqual(v.Box(DemoBox.Prompt).sizeDelta.x, DemoHudLayout.PromptMax);
                w.Match.Time = 100;
                v.Apply(w, State(KaijuState.Egg, false), false, false, 0.016f);
                Assert.IsFalse(v.Box(DemoBox.Prompt).gameObject.activeSelf);
            });
        }

        // ---- the two looks of the match

        [Test]
        public void OneSwitchTurnsTheMatchBoxesToWoodAndBack([Values] bool wood)
        {
            MenuLook.WoodMatch = wood;
            WithView((v, w) =>
            {
                Transform all = v.Box(DemoBox.Score).parent;
                int plates = all.GetComponentsInChildren<BoldShape>(true).Length, painted = 0;
                foreach (Image i in all.GetComponentsInChildren<Image>(true))
                    if (i.sprite != null && i.sprite.name.StartsWith("hud-tray", System.StringComparison.Ordinal)) painted++;
                if (wood) { Assert.AreEqual(0, plates); Assert.Greater(painted, 4); }
                else { Assert.AreEqual(0, painted); Assert.Greater(plates, 7); }
                foreach (BoldShape s in all.GetComponentsInChildren<BoldShape>(true)) Assert.Less(s.Slope, BoldShape.Lean, s.name + " leans less than a menu");
            });
        }

        [Test]
        public void TheYouSignIsTheSameInBothLooks()
        {
            Color bold = DemoHudLook.Dark, sign = DemoHudLook.You;
            MenuLook.WoodMatch = true;
            Assert.AreEqual(bold, DemoHudLook.Dark);
            Assert.AreEqual(sign, DemoHudLook.You);
        }

        [Test]
        public void DangerIsAnOrangeRingRoundABoxAndNewsIsGold([Values] bool two)
        {
            MatchScreenTwo.Override = two;
            var root = new GameObject("Root", typeof(RectTransform));
            try
            {
                var t = new DemoTray(root.transform, 340f, 146f, 18f);
                Color calm = t.Plate.Paint.Edge;
                t.Alarm(true);
                Assert.Greater(t.Plate.Frame, 0f);
                Assert.AreEqual(BoldLook.Danger, t.Plate.Paint.Edge);
                t.Alarm(false);
                Assert.AreEqual(0f, t.Plate.Frame);
                Assert.AreEqual(calm, t.Plate.Paint.Edge);
            }
            finally { Object.DestroyImmediate(root); }
            foreach (Urgency level in new[] { Urgency.News, Urgency.Alarm })
            {
                DemoMessages.Clear();
                DemoMessages.Say("LOOK HERE", level, 3f);
                WithView((v, w) =>
                {
                    w.Match.Time = MatchScreenTwo.QuietSeconds + 1;   // before that only an alarm is shown
                    v.Apply(w, State(KaijuState.Egg, true), false, false, 0.016f);
                    BoldShape paper = null;
                    foreach (BoldShape s in v.Box(DemoBox.Score).parent.GetComponentsInChildren<BoldShape>(true)) if (s.name == "Paper") paper = s;
                    Assert.AreEqual(level == Urgency.Alarm, paper.Frame > 0f, level.ToString());
                    Assert.AreEqual(level == Urgency.Alarm ? BoldLook.Danger : BoldLook.Gold.Edge, paper.Paint.Edge, level.ToString());
                });
            }
        }

        [Test]
        public void ABoxKeepsItsPlaceWhateverItsLean([Values(0f, BoldLook.MatchLean, BoldShape.Lean)] float lean)
        {
            var into = new List<Vector2>();
            BoldShape.Outline(new Rect(0f, 0f, 200f, 100f), 0f, into, lean);
            float d = BoldShape.Out(100f, lean);
            Assert.AreEqual(4, into.Count);
            CollectionAssert.AreEquivalent(new[] { new Vector2(-d, 0f), new Vector2(200f - d, 0f), new Vector2(200f + d, 100f), new Vector2(d, 100f) }, into);
        }

        /// <summary>A label that was emptied or set while hidden knew only its words from before: it was set again every frame, and stayed empty
        /// when the same words came back.</summary>
        [Test]
        public void WordsThatWentAwayComeBackAndAHiddenLabelIsSetOnce([Values] bool two)
        {
            MatchScreenTwo.Override = two;
            WithView((v, w) =>
            {
                w.Match.Time = MatchScreenTwo.QuietSeconds + 1;
                HudState s = State(KaijuState.Egg, false), none = State(KaijuState.Egg, false);
                none.NoHill = true;
                v.Apply(w, s, false, false, 0.016f);
                StringAssert.Contains("152|", Shown(v.Box(DemoBox.Score)));
                v.Apply(w, none, false, false, 0.016f);
                StringAssert.DoesNotContain("152|", Shown(v.Box(DemoBox.Score)), "no hill, no score");
                v.Apply(w, s, false, false, 0.016f);
                StringAssert.Contains("152|", Shown(v.Box(DemoBox.Score)), "the same score is there again");
                foreach (HudState still in new[] { s, none, State(KaijuState.Azure, true) })
                {
                    v.Apply(w, still, false, false, 0.016f);
                    v.Apply(w, still, false, false, 0.016f);
                    int before = v.Changes;
                    for (int i = 0; i < 20; i++) v.Apply(w, still, false, false, 0.016f);
                    Assert.AreEqual(before, v.Changes, "nothing changed");
                }
            });
        }

        /// <summary>One of three newcomers thought the wrong side led, and one could not read his health while it was orange.</summary>
        [Test]
        public void MyScoreHasMyNameBesideItOnlyWithItsSwitchAndMyHealthKeepsItsColour([Values] TeamId mine, [Values] bool on)
        {
            if (on) YourNumber.Set(true); else YourNumber.ResetForTests();   // off is how the game starts
            try { WithView((v, w) =>
            {
                w.Match.Time = MatchScreenTwo.QuietSeconds + 1;
                HudState s = State(KaijuState.Egg, false);
                s.Team = mine;
                s.HasPlayer = s.Alive = true;
                s.MaxHp = 100; s.Hp = 12;
                v.Apply(w, s, false, false, 0.016f);
                UnityEngine.UI.Text Find(DemoBox b, string name) { foreach (UnityEngine.UI.Text t in v.Box(b).GetComponentsInChildren<UnityEngine.UI.Text>(true)) if (t.name == name) return t; return null; }
                UnityEngine.UI.Text me = Find(DemoBox.Score, "Mine");
                Assert.AreEqual(on, me != null, "the box the owners approved has no word there");
                if (on)
                {
                Assert.AreEqual(DemoHudWords.You, me.text);
                Assert.IsTrue(me.gameObject.activeInHierarchy);
                Vector3 own = Find(DemoBox.Score, "Score " + (mine == TeamId.Azure ? 0 : 1)).transform.position, other = Find(DemoBox.Score, "Score " + (mine == TeamId.Azure ? 1 : 0)).transform.position;
                Assert.Less((me.transform.position - own).magnitude, (me.transform.position - other).magnitude, "beside my number");
                }
                Assert.IsTrue(Find(DemoBox.Player, "Low").gameObject.activeInHierarchy, "the word warns");
                Assert.AreEqual(DemoHudLook.Cream, Find(DemoBox.Player, "Health").color, "and the number is read");
            }); }
            finally { YourNumber.ResetForTests(); }
        }

        static void WithView(System.Action<DemoHudView, World> look)
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            World w = World.CreateWorld(new WorldOptions { Config = cfg, Seed = 7, TeamSize = 2 });
            var root = new GameObject("Root", typeof(RectTransform));
            try
            {
                var go = new GameObject("View");
                go.transform.SetParent(root.transform, false);
                DemoHudView v = go.AddComponent<DemoHudView>();
                v.Build(root.transform);
                look(v, w);
                v.PlaceYou(false, default, TeamId.Azure, false);
            }
            finally
            {
                DemoHudView.State(null);
                Object.DestroyImmediate(root);
            }
        }
    }
}
