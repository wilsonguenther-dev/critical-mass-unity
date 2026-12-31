using System.Collections.Generic;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Player;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.View.Affordance;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The sandbox match screen: one message at a time, no box on another, helpers only while they are of use, and the
    /// kaiju box after the hatch.</summary>
    public sealed class DemoHudTests
    {
        float _now;

        [SetUp]
        public void SetUp()
        {
            DemoHud.Override = true;
            DemoMessages.Clear();
            _now = 1000f;
            DemoMessages.Tick(_now, false);
        }

        [TearDown]
        public void TearDown()
        {
            DemoMessages.Clear();
            DemoHud.Override = null;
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
            Wait(0.7f);
            Assert.AreEqual("Two", DemoMessages.Text);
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
            Assert.IsFalse(DemoHudLayout.Shown(DemoBox.Tag, true));
            Assert.IsTrue(DemoHudLayout.Shown(DemoBox.Kaiju, true));
        }

        // ---- the number belongs to the fighter who was hit

        [Test]
        public void ADamageNumberStaysOnTheBodyUnderTheHealthBar()
        {
            Vector2 chest = new Vector2(600f, 500f), head = new Vector2(600f, 590f);
            foreach (float rise in new[] { 0f, 40f, 400f })
                for (int stack = 0; stack < 3; stack++)
                {
                    Vector2 p = DamageNumbers.OverBody(chest, head, 34f, rise, stack);
                    Assert.LessOrEqual(Mathf.Abs(p.x - chest.x), 40f);
                    Assert.GreaterOrEqual(p.y, chest.y - 1f);
                    Assert.LessOrEqual(p.y + 17f, head.y - 30f);
                }
            Assert.AreEqual("38!", DemoHudWords.HardHit(38));
        }

        [Test]
        public void BarsTellTheTeamsApartByShapeToo()
        {
            Assert.AreEqual(ShapeKind.Slant, HealthBars.DemoShape(true));
            Assert.AreEqual(ShapeKind.RoundRect, HealthBars.DemoShape(false));
        }

        // ---- the words, and the built screen

        [Test]
        public void TheKaijuBoxSaysWhoItFightsForAfterTheHatch()
        {
            Assert.AreEqual("Hatches in", DemoHudWords.Kaiju(KaijuState.Egg, false));
            Assert.AreEqual("Fights for Azure", DemoHudWords.Kaiju(KaijuState.Azure, true));
            Assert.AreEqual("Fights for Crimson", DemoHudWords.Kaiju(KaijuState.Crimson, true));
            Assert.AreEqual("Fights everyone", DemoHudWords.Kaiju(KaijuState.Berserk, true));
            Assert.AreEqual("It turned on everyone", DemoHudWords.Note(KaijuState.Berserk, true, 100));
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
        public void TheBuiltScreenShowsTheHatchedKaijuAndDrawsNothingTwice()
        {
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
                v.Apply(w, State(KaijuState.Egg, false), false, false, 0.016f);
                StringAssert.Contains("Hatches in|1:12|", Shown(v.Box(DemoBox.Kaiju)));
                v.Apply(w, State(KaijuState.Azure, true), false, false, 0.016f);
                string box = Shown(v.Box(DemoBox.Kaiju));
                StringAssert.Contains("Fights for Azure", box);
                StringAssert.Contains("35", box, "the corruption number stays");
                StringAssert.DoesNotContain("1:12", box, "nothing left to count down");
                Assert.AreEqual("Goal: hold the hill", v.LineWords);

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
    }
}
