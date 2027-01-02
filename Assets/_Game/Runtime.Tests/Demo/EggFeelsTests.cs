using CriticalMass.Runtime.Audio.Sound;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Config;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>Feeding the egg that answers: off it changes nothing; on, its sums stay in their bounds and its sounds exist.</summary>
    public sealed class EggFeelsTests
    {
        [TearDown] public void Back() => EggFeels.Override = null;

        [Test]
        public void ItWaitsForTheYesAndOffTheEggKeepsItsSize()
        {
            Assert.IsFalse(EggFeels.Default);
            Assert.AreEqual("-eggFeels", EggFeels.Flag);
            EggFeels.Override = false;
            Assert.IsFalse(EggFeels.On);
            Assert.AreEqual(Vector3.one, EggFeels.Shape(0f, 0f, 0f), "nothing grown and nothing pushed: its own size");
            Assert.AreEqual(Vector3.one, EggFeels.Shape(0f, EggFeels.KickMost, EggFeels.KickSeconds), "the squash is over");
        }

        [Test]
        public void TheSquashGoesInThenSettles()
        {
            float amp = EggFeels.KickOwn;
            Vector3 hit = EggFeels.Shape(0f, amp, 0f);
            Assert.Less(hit.y, 1f, "down as it goes in");
            Assert.Greater(hit.x, 1f, "and out");
            Assert.AreEqual(0f, EggFeels.Squash(amp, EggFeels.KickSeconds), 1e-6f);
            for (float t = 0f; t < EggFeels.KickSeconds; t += 0.01f) Assert.LessOrEqual(Mathf.Abs(EggFeels.Squash(amp, t)), amp + 1e-6f);
            Assert.AreEqual(0f, EggFeels.Squash(amp, -0.1f));
            Vector3 grown = EggFeels.Shape(EggFeels.Grows, 0f, 1f);
            Assert.AreEqual(1f + EggFeels.Grows, grown.y, 1e-5f, "it keeps its growth");
        }

        [Test]
        public void TheNoteRisesWithTheHatchAndTheLastStretchIsKnown()
        {
            float last = 0f;
            for (float p = 0f; p <= 1f; p += 0.05f)
            {
                float n = EggFeels.Note(p);
                Assert.GreaterOrEqual(n, last, "never lower for a later load");
                last = n;
            }
            Assert.Greater(EggFeels.Note(1f), EggFeels.Note(0f) * 1.9f, "more than an octave from the first to the last");
            Assert.LessOrEqual(EggFeels.Note(1f), 3f, "a pitch a voice can play");
            Assert.AreEqual(0f, EggFeels.Progress(double.PositiveInfinity, 240), "held: no hatch is coming");
            Assert.AreEqual(0f, EggFeels.Progress(double.NaN, 240));
            Assert.AreEqual(0.5f, EggFeels.Progress(120, 240), 1e-5f);
            Assert.IsTrue(EggFeels.Near(12));
            Assert.IsFalse(EggFeels.Near(double.PositiveInfinity));
            Assert.IsFalse(EggFeels.Near(double.NaN));
            Assert.IsFalse(EggFeels.Near(EggFeels.NearSeconds + 1));
        }

        [Test]
        public void PiecesGrowWithTheLoadAndStayCapped()
        {
            Assert.AreEqual(0, EggFeels.Pieces(0, true, false));
            Assert.GreaterOrEqual(EggFeels.Pieces(1, true, false), 2, "his own load always shows");
            Assert.GreaterOrEqual(EggFeels.Pieces(1, false, false), 1);
            Assert.LessOrEqual(EggFeels.Pieces(500, true, false), EggFeels.OwnMost);
            Assert.LessOrEqual(EggFeels.Pieces(500, false, false), EggFeels.OtherMost);
            Assert.Greater(EggFeels.Pieces(8, true, false), EggFeels.Pieces(2, true, false));
            Assert.LessOrEqual(EggFeels.Pieces(500, true, true), (EggFeels.OwnMost + 1) / 2, "Low picture: half");
            Assert.Greater(EggFeels.Kick(10, true), EggFeels.Kick(10, false), "his own load pushes harder");
            Assert.LessOrEqual(EggFeels.Kick(1000, true), EggFeels.KickMost);
            Assert.AreEqual(0f, EggFeels.Share(0, 0));
            Assert.AreEqual(0.25f, EggFeels.Share(1, 3), 1e-5f);
        }

        [Test]
        public void BothSidesRingsAreTheSameButForTheirColour()
        {
            // the integrator saw Crimson's ring thin and gone after half a second, Azure's strong
            EggFeels.RingLook azure = EggFeels.Ring(TeamId.Azure), crimson = EggFeels.Ring(TeamId.Crimson);
            Assert.AreEqual(azure.Band, crimson.Band, "width");
            Assert.AreEqual(azure.Reach, crimson.Reach, "how far it runs out");
            Assert.AreEqual(azure.Bright, crimson.Bright, "brightness");
            Assert.AreEqual(azure.Halo, crimson.Halo, "halo");
            Assert.AreEqual(azure.Strength, crimson.Strength, "strength");
            Assert.AreEqual(azure.Seconds, crimson.Seconds, "the flash's time");
            Assert.AreEqual(azure.TallySeconds, crimson.TallySeconds, "the ring round the egg's time");
            Assert.GreaterOrEqual(crimson.TallySeconds, 1.5f, "it stays well past half a second");
            Assert.AreNotEqual(CriticalMass.Runtime.Hud.Style.CMTokens.Team(TeamId.Azure), CriticalMass.Runtime.Hud.Style.CMTokens.Team(TeamId.Crimson), "the hue is the side's");
        }

        [Test]
        public void ItsThreeSoundsAreInTheTable()
        {
            foreach (string id in new[] { "egg_grow", "egg_near", "egg_full" })
            {
                int i = SoundTable.IndexOf(id);
                Assert.GreaterOrEqual(i, 0, id);
                Assert.AreEqual(0f, SoundTable.Cues[i].PitchJitter, id + ": its pitch is the egg's, never chance");
                Assert.IsNotNull(SynthRecipes.Find(SoundTable.Cues[i].Synth[0]), id);
            }
        }
    }
}
