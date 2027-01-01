using System;
using CriticalMass.Runtime.Audio.Sound;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Runtime.View.Effects;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The big hatch: its clock as plain functions, and that the hatch is the old one while the switch is off.</summary>
    public sealed class HatchMomentTests
    {
        const double Arrive = HatchStory.Arrives, Never = double.PositiveInfinity, Frame = 1 / 60.0;

        [SetUp] public void Off() => HatchMoment.Set(false);
        [TearDown] public void Back() => HatchMoment.ResetForTests();

        [Test]
        public void ItWaitsForTheYesAndOffChangesNothing()
        {
            Assert.IsFalse(HatchMoment.Default);
            Assert.IsTrue(FilmLooks.Asked(new[] { "Game", "-demoTour", "-tourPart", "hatch-moment", "-hatchMoment" }, FilmLooks.Hatch));
            Assert.IsFalse(FilmLooks.Asked(new[] { "Game", "-hatchMoment" }, FilmLooks.Hatch), "a player's start is never changed");
            Assert.AreEqual(HatchWalk.OutSeconds, HatchWalk.Out);
            Assert.AreEqual(HatchWalk.LeavesAt, HatchWalk.Leaves);
            Assert.AreEqual(HatchWalk.ArrivesAt, HatchWalk.Arrives);
            Assert.AreEqual(0.35f, HatchMix.Roar);
            Assert.AreEqual(-0.15f, HatchMix.Breath);
            Assert.AreEqual(KaijuAnimator.HatchClipLands, KaijuAnimator.HatchClipTime(HatchWalk.OutSeconds), 1e-9);
        }

        [Test]
        public void TheEggStirsMoreAndMore()
        {
            int early = 0, late = 0;
            for (int i = 0; i < HatchStory.StirCount; i++)
            {
                if (HatchStory.StirAt(i) > HatchStory.CountFrom) early++; else late++;
                if (i == 0) continue;
                double gap = HatchStory.StirAt(i - 1) - HatchStory.StirAt(i);
                Assert.Greater(gap, HatchStory.StirLength(i - 1), "one stir is over before the next: " + i);
                Assert.Greater(HatchStory.Strength(i), HatchStory.Strength(i - 1));
            }
            Assert.GreaterOrEqual(late / HatchStory.CountFrom, 2 * early / (HatchStory.StirFrom - HatchStory.CountFrom), "twice as often in the last ten seconds");
            Assert.AreEqual(-1, HatchStory.Stir(31));
            Assert.AreEqual(-1, HatchStory.Stir(double.NaN));
            Assert.AreEqual(0, HatchStory.Count(10.01));
            Assert.AreEqual(10, HatchStory.Count(10));
            Assert.AreEqual(1, HatchStory.Count(0.2));
            Assert.AreEqual(0, HatchStory.Count(0));
        }

        [Test]
        public void NothingJumpsBeforeTheBreak()
        {
            float light = 0, hop = 0;
            double crack = 0, beats = 0;
            for (double left = HatchStory.StirFrom; left > 0; left -= Frame)
            {
                double c = HatchStory.Cracks(left);
                Assert.Less(Math.Abs(c - crack), 0.5, "cracks at " + left);
                if (left > HatchStory.Breath) Assert.GreaterOrEqual(c, crack - 1e-9, "a crack never closes before the breath");
                Assert.That(HatchStory.Light(left), Is.InRange(0f, 1f));
                Assert.Less(Mathf.Abs(HatchStory.Light(left) - light), 0.45f, "light at " + left);
                Assert.GreaterOrEqual(HatchStory.Beats(left), beats - 1e-9);
                HatchStory.Rock(left, out float deg, out _, out float h);
                Assert.LessOrEqual(Mathf.Abs(deg), HatchStory.RockDeg);
                Assert.Less(Mathf.Abs(h - hop), 0.03f);
                crack = c; light = HatchStory.Light(left); beats = HatchStory.Beats(left); hop = h;
            }
            Assert.That(beats, Is.InRange(28, 50), "slow enough for a big heart, all in all");
        }

        [Test]
        public void ItHoldsItsBreath()
        {
            for (double left = HatchStory.Breath; left > 0; left -= Frame)
            {
                HatchStory.Rock(left, out float deg, out _, out float hop);
                Assert.AreEqual(0f, deg);
                Assert.AreEqual(0f, hop);
            }
            Assert.Less(HatchStory.Light(0.38), 0.1f, "almost dark");
            Assert.Less(HatchStory.Cracks(0.38), HatchStory.Cracks(0.75) - 1, "the shell draws in");
            Assert.AreEqual(1f, HatchStory.Light(0), 1e-6f);
            Assert.AreEqual(4.5, HatchStory.Cracks(HatchStory.Opens), 1e-6, "the burst goes on from the last crack");
            EggStory.Moment opens = HatchStory.Egg(0, 99, false), after = HatchStory.EggAfter(0);
            Assert.AreEqual(EggStory.Burst, opens.Clip);
            Assert.AreEqual(after.Seconds, opens.Seconds, 1e-9, "no jump at the hatch");
            Assert.Greater(EggStory.HeartSize(after), 1.1f, "the heart is at its biggest");
        }

        [Test]
        public void TheButtonPlaysTheLastSecondsInItsOwnTime()
        {
            Assert.AreEqual(6, HatchStory.Pressed(HatchShot.LeadSeconds), 1e-9);
            double last = 7;
            for (double r = HatchShot.LeadSeconds; r >= 0; r -= 0.01) { double l = HatchStory.Pressed(r); Assert.LessOrEqual(l, last); last = l; }
            Assert.AreEqual(0.4, HatchStory.Pressed(0.4), 1e-9, "the breath keeps its pace");
        }

        [Test]
        public void HeHeavesHimselfOutLooksRoarsAndLeaves()
        {
            HatchMoment.Set(true);
            Assert.AreEqual(0f, HatchWalk.Lift(HatchStory.Landed, Never), 1e-4f);
            Assert.Greater(HatchWalk.Lift(0.42, Never), HatchWalk.Lift(0.62, Never), "he hangs by his weight on the rim");
            Assert.Greater(HatchWalk.Lift(0.9, Never), 0.8f, "then he is over it");
            float was = 0;
            for (double t = 0; t < HatchStory.Arrives; t += Frame)
            {
                float y = HatchWalk.Lift(t, Never);
                Assert.GreaterOrEqual(y, 0f);
                Assert.Less(Mathf.Abs(y - was), 0.16f, "at " + t);
                was = y;
                Assert.LessOrEqual(KaijuAnimator.HatchGrowth(KaijuAnimator.HatchClipTime(t)), 1f);
            }
            Assert.AreEqual(KaijuAnimator.HatchClipLands, KaijuAnimator.HatchClipTime(HatchStory.Landed), 1e-9);
            Assert.Less(HatchStory.Look(1.2) * HatchStory.Look(1.5), 0, "one side, then the other");
            Assert.AreEqual(0f, HatchStory.Look(HatchStory.Roars), "ahead for the roar");
            Assert.Less(HatchStory.Landed, HatchStory.Roars);
            Assert.Less(HatchStory.Roars, HatchStory.Leaves);
            Assert.Greater(HatchMix.VoiceAt, HatchMix.Roar + 0.5f, "the voice waits for the roar");
            Assert.Greater(HatchShot.After, ArtMapping.HatchlingSeconds + GrowingUp.RoarAt + GrowingUp.RoarHeard, "HATCH NOW still sees him arrive and grow up");
        }

        [TestCase(0.03)] [TestCase(0.4)] [TestCase(1.3)] [TestCase(3.0)]
        public void ABlowStillNeverComesFromWhereHeIsNot(double sees)
        {
            HatchMoment.Set(true);
            double there = HatchWalk.Arrival(sees);
            Assert.LessOrEqual(there, sees + HatchWalk.HurrySeconds + 1e-9);
            Assert.AreEqual(1, HatchWalk.Way(there, sees), 1e-9);
            Assert.AreEqual(0f, HatchWalk.Lift(there, sees), 1e-5f);
            Assert.GreaterOrEqual(HatchWalk.Clock(there, sees), Math.Min(there, HatchStory.Landed) - 1e-9, "up and at his full size");
            Assert.AreEqual(HatchWalk.Lift(sees, Never), HatchWalk.Lift(sees + 1e-6, sees), 1e-3f, "he goes on from where he is");
        }

        [Test]
        public void WhoStrikesTheEmptyPlaceBringsHimThere()
        {
            Assert.IsFalse(HatchStory.Struck(0.5, 1900, 2000), "he is not out yet");
            Assert.IsTrue(HatchStory.Struck(1.2, 1900, 2000));
            Assert.IsFalse(HatchStory.Struck(1.2, 2000, 2000));
        }

        [Test]
        public void HeStumblesLessAndLessUntilHeIsAwake()
        {
            float most(double a, double b)
            {
                float m = 0;
                for (double t = a; t < b; t += Frame) { HatchStory.Stumble(t, 1, out float s, out float f); m = Mathf.Max(m, Mathf.Max(Mathf.Abs(s), f)); }
                return m;
            }
            Assert.Greater(most(3, 4.5), 15f);
            Assert.Greater(most(4.5, 6), 9f, "still seen once he walks the lawn");
            Assert.Less(most(Arrive, HatchStory.Awake), 26f, "his hands stay near the ground");
            Assert.Less(most(7, 8), 4f);
            HatchStory.Stumble(HatchStory.Awake, 1, out float side, out float ahead);
            Assert.AreEqual(0f, side);
            Assert.AreEqual(0f, ahead);
        }

        [Test]
        public void TheAirReachesTheNearOnesFirstAndHardest()
        {
            Assert.Less(HatchStory.AirAt(2), HatchStory.AirAt(6));
            Assert.Greater(HatchStory.AirTip(2), HatchStory.AirTip(6));
            Assert.AreEqual(0f, HatchStory.AirTip(HatchStory.AirReach));
            Assert.IsTrue(HatchStory.Looked(0));
            Assert.IsFalse(HatchStory.Looked(-3));
            Assert.IsFalse(HatchStory.Looked(double.NaN));
        }

        [Test]
        public void TheLeadIsNewsOnlyWhenItChangesHands()
        {
            var w = new LeadNews.Watch();
            Assert.IsNull(w.Step(0.5, 1));
            Assert.IsNull(w.Step(5, 10), "the first lead is nobody's loss");
            Assert.IsNull(w.Step(0, 20), "level");
            Assert.IsNull(w.Step(3, 21), "the same side again");
            Assert.AreEqual(TeamId.Crimson, w.Step(-1, 30));
            Assert.IsNull(w.Step(1, 34), "too soon");
            Assert.IsNull(w.Step(-2, 36), "and back again: nothing to say");
            Assert.IsNull(w.Step(2, 39.9));
            Assert.AreEqual(TeamId.Azure, w.Step(2, 40));
            Assert.AreEqual("Azure takes the lead", LeadNews.Words(TeamId.Azure));
            Assert.LessOrEqual(DemoMessages.BannerGap, LeadNews.Every);
        }

        [Test]
        public void TheRingAndTheLightSayWhoFedItMore()
        {
            Assert.AreEqual(-1f, FxScene.EggShare(0, 0));
            Assert.AreEqual(0.75f, FxScene.EggShare(30, 10), 1e-6f);
            Assert.AreEqual(0f, FxScene.EggShare(0, 10), 1e-6f);
            var seen = new System.Collections.Generic.HashSet<Color32>();
            foreach (KaijuState s in new[] { KaijuState.Neutral, KaijuState.Azure, KaijuState.Crimson, KaijuState.Berserk }) Assert.IsTrue(seen.Add(FxScene.EggColour(s)), s + " has its own colour");
        }
    }

    /// <summary>The colours of the egg, with the real looks (Unity reads them).</summary>
    public sealed class HatchEggColourTests
    {
        /// <summary>The egg's picture has no mask, so without this mark the shader left its lime seams as they were, whoever it leaned to.</summary>
        [Test]
        public void TheSeamsOfTheEggTakeTheColourToo()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, "_Game", "Art", "Shaders");
            StringAssert.Contains("if (_KaijuLookGlow.a > 1.5h) cyan = max(cyan, CMToonKaijuLime(b.rgb));", System.IO.File.ReadAllText(System.IO.Path.Combine(dir, "CMToonCommon.hlsl")));
            Assert.Greater(PaintedEgg.SeamsToo, 1.5f);
            foreach (KaijuLook look in new[] { KaijuLook.Azures, KaijuLook.Crimson, KaijuLook.Nobodys, KaijuLook.Painted })
                Assert.LessOrEqual(look.Glow.w, 1f, "nobody else's lime is touched: the crown and the eyes stay");
        }
    }
}
