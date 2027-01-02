using System;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Runtime.View.Effects;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The young kaiju grows up in the light, goes round people, and nothing on the screen is written over anything else.</summary>
    public sealed class HatchBeautyTests
    {
        const double Frame = 1 / 60.0, Never = double.PositiveInfinity, Young = 0.44;

        [SetUp] public void On() => HatchMoment.Set(true);
        [TearDown] public void Back() => HatchMoment.ResetForTests();

        static World Match(int seed)
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            return World.CreateWorld(new WorldOptions { Seed = seed, TeamSize = DemoRules.TeamSize(cfg), HumanTeam = TeamId.Azure, HumanClass = ClassId.Warrior, Config = cfg, BotDifficulty = BotDifficulty.Easy });
        }

        /// <summary>Brightenings in the worst second: from a low to a high that is at least a tenth of full light above it.</summary>
        static int Worst(Func<double, float> light, double from, double to)
        {
            var ups = new System.Collections.Generic.List<double>();
            float low = light(from), high = low;
            bool up = false;
            for (double t = from; t <= to; t += Frame)
            {
                float l = light(t);
                if (up) { if (l > high) high = l; else if (l < high - 0.1f) { up = false; low = l; } }
                else if (l < low) low = l;
                else if (l > low + 0.1f) { up = true; high = l; ups.Add(t); }
            }
            int worst = 0;
            for (int i = 0; i < ups.Count; i++) { int n = 0; for (int j = i; j < ups.Count && ups[j] < ups[i] + 1; j++) n++; worst = Math.Max(worst, n); }
            return worst;
        }

        [Test]
        public void TheLightNeverFlashesMoreThanThreeTimesASecond()
        {
            Assert.LessOrEqual(Worst(t => t < 0 ? HatchStory.Light(-t) : HatchStory.LightAfter(t), -HatchStory.StirFrom, 3), 3, "the egg");
            Assert.AreEqual(1, Worst(t => GrowingUp.Light(t, false), -2, 3), "growing up is one brightening");
            for (double t = -2; t < 3; t += Frame) Assert.LessOrEqual(GrowingUp.Light(t, true), 0.4f, "half the light and no peak for who asked for it");
        }

        [Test]
        public void WhoAskedForNoFlashesSeesTheEggGlowWithoutABeat()
        {
            float was = 0;
            for (double left = HatchStory.StirFrom; left > 0; left -= Frame)
            {
                float l = HatchStory.Shown(left, double.NaN, true);
                Assert.GreaterOrEqual(l, was);
                Assert.LessOrEqual(l, 0.45f);
                was = l;
            }
            Assert.LessOrEqual(HatchStory.Shown(double.NaN, 0, true), 0.45f);
            Assert.AreEqual(1f, HatchStory.Shown(double.NaN, 0, false), 1e-6f);
        }

        /// <summary>The names the code sets are the names the shader reads, and the light is off without a hatch.</summary>
        [Test]
        public void TheShaderTakesTheLightOfTheHatch()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, "_Game", "Art", "Shaders");
            string common = System.IO.File.ReadAllText(System.IO.Path.Combine(dir, "CMToonCommon.hlsl"));
            StringAssert.Contains("float4 _CMHatchAt;", common);
            StringAssert.Contains("float4 _CMHatchGlow;", common);
            StringAssert.Contains("if (_KaijuLookGlow.a > 1.5h) k = max(k, CMToonKaijuLime(c));", common);
            StringAssert.Contains("if (_CMHatchGlow.w > 0.0 && selfLit < 0.5h)", System.IO.File.ReadAllText(System.IO.Path.Combine(dir, "CMToon.shader")));
        }

        [Test]
        public void TheOneBodyTakesOverFromTheOtherInTheBrightestFrame()
        {
            float most = 0;
            for (double t = -2; t < 3; t += Frame) most = Mathf.Max(most, GrowingUp.Light(t, false));
            Assert.Greater(GrowingUp.Light(-Frame / 2, false), 0.97f * most);
            Assert.Greater(GrowingUp.Light(Frame, false), 0.97f * most);
            Assert.AreEqual(1f, GrowingUp.Curl(-Frame), "curled up");
            Assert.AreEqual(1f, GrowingUp.Low(Frame), "and lying down");
            Assert.AreEqual((float)Young, GrowingUp.Size(0, (float)Young), 1e-6f, "as big as it was");
            Assert.Less(GrowingUp.Size(Frame, (float)Young), Young + 0.01);
            Assert.AreEqual(1f, GrowingUp.Size(GrowingUp.Over, (float)Young), 1e-4f);
            Assert.AreEqual(0f, GrowingUp.Low(GrowingUp.Up), 1e-4f);
            Assert.Greater(GrowingUp.Low(1.05), GrowingUp.Low(0.75) + 0.1f, "it sinks back once: it is not awake yet");
            for (int i = 1; i < GrowingUp.Crystals; i++) Assert.Less(GrowingUp.Crystal(i, -1.1 + 0.13 * (i - 1)), 1f, "one after the other");
            for (int i = 0; i < GrowingUp.Crystals; i++) Assert.AreEqual(1f, GrowingUp.Crystal(i, -0.3), "all of them are lit before the light breaks out");
        }

        /// <summary>The rules' body goes its own way at `speed`; a blow lands at blowAt (seconds after the hatch).</summary>
        static GrowingUp Run(double until, double speed, double blowAt, Action<GrowingUp, double, Vector3> each = null)
        {
            var g = new GrowingUp();
            for (double t = 0; t < until; t += Frame)
            {
                double blowIn = blowAt - t;
                var at = new Vector3(0, 0, (float)(speed * t));
                g.Step(100, 100 + t, t > 0 ? Frame : 0, at, blowIn > -0.6 && blowIn < 1, blowIn >= 0 && HatchWalk.MustBeThere(false, blowIn), false);
                each?.Invoke(g, t, at);
            }
            return g;
        }

        [Test]
        public void ItGrowsUpWhenItsTimeHasCome()
        {
            double grew = double.NaN;
            Run(14, 0, Never, (g, t, at) => { if (g.Now) grew = t; Assert.AreEqual(0f, (g.At - at).magnitude, 1e-4f); });
            Assert.AreEqual(ArtMapping.HatchlingSeconds, grew, 0.05);
            var late = new GrowingUp();
            late.Step(100, 200, 0, Vector3.zero, false, false, false);
            Assert.IsTrue(late.Grown);
            Assert.IsNaN(late.U, "who joins later sees no light");
        }

        [Test]
        public void ABlowComesFirstAndFromWhereItIs()
        {
            double grew = double.NaN;
            Run(14, 0, 7.4, (g, t, at) => { if (g.Now) grew = t; });
            Assert.AreEqual(8.0 + GrowingUp.Charge, grew, 0.1, "it strikes, then it grows up");
            for (double blow = 7.9; blow < 10; blow += 0.15)
                Run(14, 3, blow, (g, t, at) =>
                {
                    Assert.LessOrEqual((g.At - at).magnitude, GrowingUp.MostBehind + 0.11f, "never far behind");
                    if (t >= blow - 0.09 && t < blow) Assert.Less((g.At - at).magnitude, 0.3f, "it is there when it strikes, blow at " + blow + " at " + t);
                });
        }

        [Test]
        public void KnockedOutItWaitsUntilItIsUp()
        {
            var g = new GrowingUp();
            for (double t = 0; t < 20; t += Frame)
            {
                bool down = t > 7.5 && t < 15;
                g.Step(100, 100 + t, t > 0 ? Frame : 0, Vector3.zero, false, false, down);
                if (t < 15) Assert.IsFalse(g.Grown);
            }
            Assert.IsTrue(g.Grown);
        }

        [Test]
        public void HeGoesRoundWhoStandsInHisWay()
        {
            World w = Match(7);
            for (int i = 0; i < w.ActorCount; i++) { w.X[i] = 3 + i; w.Z[i] = 90; }
            double sx = w.Map.Shrine.X, sz = w.Map.Shrine.Z;
            var egg = new Vector3((float)sx, 1.5f, (float)-sz);
            var rules = new Vector3((float)sx, 0f, (float)-(sz + 15));
            foreach (double dz in new[] { 4.5, 6.0, 9.0, 11.0 })
                foreach (double dx in new[] { -0.6, 0.0, 0.5 })
                {
                    w.X[0] = sx + dx; w.Z[0] = sz + dz;
                    var walk = new HatchWalk();
                    float nearest = 99;
                    Vector3 was = egg;
                    for (double t = 0; t < HatchStory.Arrives; t += Frame)
                    {
                        walk.Step(w, 100, 100 + t, egg, rules, false, p => 0f);
                        if (!walk.Away) break;
                        Assert.AreEqual(t < HatchStory.Leaves, HatchWalk.OnPedestal(w), "the arch stays while he stands there, " + t);
                        Vector3 me = SimSpace.ToWorld(w.X[0], 0, w.Z[0]), d = walk.At - me;
                        float flat = new Vector2(d.x, d.z).magnitude;
                        nearest = Mathf.Min(nearest, Mathf.Max(flat, walk.At.y > 1.5f ? 9f : 0f));
                        Assert.Less((walk.At - was).magnitude, 0.6f, "he never jumps from one place to another, " + t + " for " + dx + ", " + dz);
                        was = walk.At;
                    }
                    // Right behind the leg of the arch there is no more room than that: he brushes past him.
                    Assert.Greater(nearest, dz < 5 ? 0.9f : 1.3f, "past or over him at " + dx + ", " + dz);
                }
        }

        [Test]
        public void ThePiecesFlyOutAndAreBackInTheirPlacesWhenTheyLand()
        {
            Assert.AreEqual(1f, HatchStory.ShardsOut(0));
            Assert.Greater(HatchStory.ShardsOut(0.2), 1.4f);
            Assert.AreEqual(1f, HatchStory.ShardsOut(0.8));
            Assert.GreaterOrEqual(HatchStory.Leaves - 0.4, 3.0, "he is clearly seen for three seconds");
            Assert.LessOrEqual(HatchStory.Leaves, 4.0);
            Assert.AreEqual(1f, EggStory.CrumblesAt(0f), "what lies on the pedestal stays");
            Assert.AreEqual(0f, EggStory.CrumblesAt(-1.2f), "what fell on the paving before the hatch is gone: it looked like a hole");
            Assert.Less(FxScene.StoneLine(0.035f, 0.04f), 0.011f, "a small stone is a stone, not a frame");
            Assert.AreEqual(0.035f, FxScene.StoneLine(0.035f, 0.2f));
            Assert.AreEqual(0.035f, FxScene.LineAt(16f), 1e-6f);
            foreach (float m in new[] { 0.5f, 1f, 2f, 5f, 10f }) Assert.AreEqual(0.035f / 16f, FxScene.LineAt(m) / m, 1e-5f, "as wide on the screen at " + m + " m as at 16");
        }

        static float Lum(Color32 c)
        {
            float l(byte b) { float v = b / 255f; return v <= 0.04045f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f); }
            return 0.2126f * l(c.r) + 0.7152f * l(c.g) + 0.0722f * l(c.b);
        }

        [Test]
        public void TheWildLightIsLighterThanItsGroundNotOnlyAnotherPurple()
        {
            float light = Lum(FxScene.EggLight(KaijuState.Berserk)), ground = Lum(FxScene.EggColour(KaijuState.Berserk));
            Assert.Greater((light + 0.05f) / (ground + 0.05f), 3f, "the usual least for a shape on its ground");
            foreach (KaijuState s in new[] { KaijuState.Azure, KaijuState.Crimson, KaijuState.Neutral }) Assert.AreEqual(FxScene.EggColour(s), FxScene.EggLight(s));
        }

        // ---------------------------------------------------------------- the texts

        [Test]
        public void TheWordsOfTheEggBoxDoNotTouch()
        {
            Assert.Less(100f + DemoHudView.EggWordsW, 322f - DemoHudView.EggTimeW, "Hatches in | 10 sec");
            Assert.LessOrEqual(DemoHudView.EggNumberY, 118f - 4f, "inside the box");
            Assert.Greater(DemoHudView.EggNumberY - 0.72f * DemoHudView.EggNumberPx, DemoHudView.TugTop + 6f, "under the two-colour bar");
        }

        [Test]
        public void TheMessageAndMyTagAreNeverWrittenOverEachOther()
        {
            var line = new Rect(700, 880, 500, 50);
            for (float x = 500; x < 1400; x += 50)
                for (float y = 760; y < 1000; y += 7)
                {
                    Vector2 at = DemoHudView.UnderLine(new Vector2(x, y), 58f, 46f, line);
                    Assert.AreEqual(x, at.x);
                    Assert.LessOrEqual(at.y, y);
                    Assert.LessOrEqual(y - at.y, 78f, "it stays by its fighter");
                    var tag = new Rect(at.x - 46f, at.y, 92f, 58f);
                    if (at.y != y) Assert.IsFalse(tag.Overlaps(line));
                    else if (y < line.yMin + 20f) Assert.IsFalse(tag.Overlaps(line) && y + 58f - line.yMin <= 20f);
                }
            Assert.AreEqual(new Vector2(900, 850), DemoHudView.UnderLine(new Vector2(900, 850), 58f, 46f, default), "no line, no change");
        }

        [Test]
        public void TheNameLineStandsOverTheCrestAndTheHillsMarkKeepsOffIt()
        {
            Vector2 crest = new Vector2(900, 500), bar = KaijuMoments.OverCrest(crest);
            Rect r = KaijuMoments.BarArea(bar, 1f);
            Assert.GreaterOrEqual(r.yMin, crest.y, "its lowest letter is over the crest");
            Assert.IsTrue(DemoHillMark.UnderLine(new Rect(r.center.x, r.center.y, 60, 44), r));
            Assert.IsFalse(DemoHillMark.UnderLine(new Rect(r.xMax + 5, r.center.y, 60, 44), r));
            Assert.IsFalse(DemoHillMark.UnderLine(new Rect(0, 0, 60, 44), default), "no kaiju, no change");
        }
    }
}
