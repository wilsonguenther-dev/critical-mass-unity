using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Demo.Rows;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Player;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Onboarding;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Runtime.View.Moments;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The match screen says what a player needs, once, in words he can read.</summary>
    public class ClearScreenTests
    {
        [TearDown]
        public void Put()
        {
            ContestedHill.Set(false);
            AimAssist.Clear();
        }

        [Test]
        public void APresentersWordsStandOnlyBesideHisOpenTools()
        {
            Assert.IsFalse(RosterKeys.BadgeDue(true, false, false), "a player never reads of frozen bots");
            Assert.IsTrue(RosterKeys.BadgeDue(true, true, false));
            Assert.IsFalse(RosterKeys.BadgeDue(false, true, false));
            Assert.IsFalse(RosterKeys.BadgeDue(true, true, true), "nor on the loading screen");
            Assert.IsFalse(JuvenileHud.MarksDue(true, false), "the young kaiju is no goal: a player meets it, nothing points at it");
            Assert.IsTrue(JuvenileHud.MarksDue(true, true));
            Assert.IsFalse(JuvenileHud.MarksDue(false, true), "none in this match");
            Assert.IsFalse(JuvenileHud.HintDue(true, false));
            Assert.IsTrue(JuvenileHud.HintDue(true, true));
            Assert.IsFalse(JuvenileHud.HintDue(false, true));
        }

        [Test]
        public void ThereIsNoMatchPointInAMatchTheClockEnds()
        {
            foreach (KaijuState k in System.Enum.GetValues(typeof(KaijuState))) Assert.IsNull(DemoHudWords.Moment(MomentId.MatchPoint, k));
        }

        [Test]
        public void ALoadSaysHowSlowItMakesHimOnlyWhenHeFeelsIt()
        {
            Assert.AreEqual("", DemoHudWords.Pace(1));
            Assert.AreEqual("", DemoHudWords.Pace(0.9));
            Assert.AreEqual("Slows you", DemoHudWords.Pace(0.76));
            Assert.AreEqual("Slows you", DemoHudWords.Pace(0.6));
            Assert.AreEqual("Very slow", DemoHudWords.Pace(0.5));
            Assert.AreEqual("Slows you", DemoHudWords.Pace(0.5, true), "no room for the long words");
        }

        [Test]
        public void AKeyInASentenceIsWrittenAsAWord()
        {
            Assert.AreEqual("left click", TrialText.Plain("LEFT CLICK"));
            Assert.AreEqual("mouse 5", TrialText.Plain("MOUSE 5"));
            Assert.AreEqual("wheel", TrialText.Plain("WHEEL"));
            Assert.AreEqual("Space", TrialText.Plain("SPACE"));
            Assert.AreEqual("D-pad up", TrialText.Plain("D-PAD UP"));
            foreach (string key in new[] { "F", "RT", "F1", "" }) Assert.AreEqual(key, TrialText.Plain(key));
        }

        [Test]
        public void OnlyMyOwnKaijuChangesTheColourOfMyShape()
        {
            foreach (KaijuState k in System.Enum.GetValues(typeof(KaijuState)))
            {
                Assert.AreEqual(k == KaijuState.Azure, SeeThrough.NeedsOwnColour(k, TeamId.Azure, true), "Azure, " + k);
                Assert.AreEqual(k == KaijuState.Crimson, SeeThrough.NeedsOwnColour(k, TeamId.Crimson, true), "Crimson, " + k);
                Assert.IsFalse(SeeThrough.NeedsOwnColour(k, TeamId.Azure, false), "a wall covers him");
            }
            Color team = CMTokens.Azure.Color;
            (Color fill, Color edge, float solid) = SeeThrough.Look(team, 0f);
            Assert.AreEqual(team, fill, "behind a wall: as it was");
            Assert.AreEqual(CMTokens.WarmCream.Color, edge);
            Assert.AreEqual(0.62f, solid, 1e-6f);
            (fill, edge, solid) = SeeThrough.Look(team, 1f);
            Color.RGBToHSV(team, out float a, out _, out _);
            Color.RGBToHSV(fill, out float b, out _, out float bright);
            Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(a * 360f, b * 360f)), 90f, "nothing like the crystals");
            Color.RGBToHSV(edge, out _, out _, out float dark);
            Assert.Greater(bright - dark, 0.6f, "a dark line round a light shape");
            Assert.Greater(solid, SeeThrough.Solid);
        }

        /// <summary>In third person "1 more hit" with its bar lay over YOU and my own bar; the sign is as large at TV size, with a chip over it larger.</summary>
        [Test]
        public void TheBarOfTheWallIStrikeStepsOverMyTag()
        {
            foreach (float high in new[] { 74f, 130f })
            {
                var you = new Rect(914f, 560f, 92f, high);
                var on = new Vector2(960f, 580f);
                Vector2 up = View.Affordance.TerrainAffordanceView.ClearOfYou(on, 120f, you, false);
                Assert.AreEqual(on.x, up.x);
                Assert.GreaterOrEqual(up.y - 12f, you.yMax + 4f, "the words too");
                Assert.AreEqual(up, View.Affordance.TerrainAffordanceView.ClearOfYou(on, 120f, you, true), "and stays there");
                var above = new Vector2(960f, you.yMax + 20f);
                Assert.AreEqual(above, View.Affordance.TerrainAffordanceView.ClearOfYou(above, 120f, you, false), "from above it has its own place already");
                var left = new Vector2(780f, 580f);
                Assert.AreNotEqual(left, View.Affordance.TerrainAffordanceView.ClearOfYou(left, 120f, you, false), "its words reach the tag");
                Assert.AreEqual(left, View.Affordance.TerrainAffordanceView.ClearOfYou(left, 0f, you, false), "without words it does not");
                Assert.AreEqual(on, View.Affordance.TerrainAffordanceView.ClearOfYou(on, 120f, default, false), "no tag");
            }
        }

        [Test]
        public void HisBarStepsOverMyTag()
        {
            var at = new Vector2(1000f, 600f);
            Assert.AreEqual(at, KaijuMoments.ClearOfYou(at, default), "no tag");
            Assert.AreEqual(at, KaijuMoments.ClearOfYou(at, new Rect(1400f, 560f, 80f, 60f)), "beside it");
            var you = new Rect(960f, 560f, 80f, 60f);
            Vector2 up = KaijuMoments.ClearOfYou(at, you);
            Assert.AreEqual(at.x, up.x);
            Assert.AreEqual(up, KaijuMoments.ClearOfYou(up, you), "there it stays");
            Assert.Greater(up.y, you.yMax);
        }

        [Test]
        public void TheContestedRingWaitsForAYes()
        {
            Assert.IsFalse(ContestedHill.Default);
            Assert.IsFalse(ContestedHill.Parse(new[] { "game" }));
            Assert.IsTrue(ContestedHill.Parse(new[] { "game", "-contestedHill" }));
            ContestedHill.Set(true);
            Assert.IsTrue(ContestedHill.Shown);
        }

        [Test]
        public void NoFrameStaysRoundNobody()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            World w = World.CreateWorld(new WorldOptions { Config = cfg, Seed = 7, TeamSize = 2 });
            int me = LocalSeat.Actor, foe = -1;
            for (int i = 0; i < w.ActorCount; i++) if (w.Actors[i].Team != w.Actors[me].Team) { foe = i; break; }
            var root = new GameObject("Root", typeof(RectTransform));
            var eye = new GameObject("Eye");
            try
            {
                UnityEngine.Camera cam = eye.AddComponent<UnityEngine.Camera>();
                Vector3 at = PxProject.Actor(w, foe, 1, 1f);
                eye.transform.position = at + new Vector3(0f, 12f, -12f);
                eye.transform.LookAt(at);
                var m = new HitMarker((RectTransform)root.transform);
                void Tick() => m.Tick(w, me, 1, cam, 1f, 0.016f);
                AimAssist.LockTarget = foe;
                AimAssist.HittableTarget = -1;
                Tick();
                Assert.IsTrue(m.LockBracket.gameObject.activeSelf, "he is aimed at");
                AimAssist.LockTarget = -1;
                Tick();
                Assert.IsFalse(m.LockBracket.gameObject.activeSelf, "nobody is aimed at");
                AimAssist.LockTarget = foe;
                Tick();
                AimAssist.HittableTarget = foe;
                Tick();
                Assert.IsFalse(m.LockBracket.gameObject.activeSelf, "one frame, not two");
                Assert.IsTrue(m.HittableBracket.gameObject.activeSelf);
                AimAssist.Clear();
                Tick();
                Assert.IsFalse(m.LockBracket.gameObject.activeSelf || m.HittableBracket.gameObject.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(eye);
            }
        }

        [Test]
        public void TheSmallestWordsOfTheMatchScreen()
        {
            const int floor = 26;
            Assert.GreaterOrEqual(DemoHudView.LineWordsPx, floor, "the goal and the prompt");
            Assert.GreaterOrEqual(DemoHudUi.DistancePx, floor, "the marks on the screen's edge");
            Assert.GreaterOrEqual(CarryWeightHud.CarriedPx, floor, "a load beside a bar");
            Assert.LessOrEqual(DemoHudUi.MarkFarY, 2f * HudEdgeMarkers.MarkerHalf.y, "inside the marker's box");
            Assert.Greater(DemoHudUi.MarkFarY - DemoHudUi.MarkNameY, DemoHudUi.DistancePx * 0.72f, "two lines, not one on the other");
        }
    }
}
