using System;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>The new Miner's chop against the sim's attack times: the clip's own hit moment is on screen when the damage lands.</summary>
    public sealed class NewModelsTests
    {
        const string MinerFile = "Assets/_Game/Art/MinerNew/MinerNew.fbx", OldMinerFile = "Assets/_Game/Art/Miner/Miner_Clips.fbx", Chop = "Attack2HChop";
        const double Frame = 1.0 / 60;

        static FeelClip Named(string file) => FeelLook.ClipOf(file, Chop);

        [Test]
        public void TheChopHitsWhenTheSimHits()
        {
            FeelClip c = Named(MinerFile);
            Assert.IsNotNull(c, "the new Miner's chop names its own hit moment");
            World w = DemoKit.Sandbox(77, ClassId.Miner);
            FeelSwing s = w.Config.Depth.Demo.Feel.Swings[(int)ClassId.Miner];
            Assert.AreEqual(c.HitAt, s.WindupSeconds, 1e-9, "the clip was made for this wind-up");
            Assert.AreEqual(c.DoneAt - c.HitAt, s.RecoverySeconds, 0.05 + 1e-9, "and for this follow-through");

            // the real swing of the match: whole ticks, turned back into seconds on the clock
            double hz = w.Config.SimHz, wind = Math.Round(s.WindupSeconds * w.Dur.Pace * hz) / hz / w.Dur.Pace;
            Assert.AreEqual(s.WindupSeconds, wind, Frame, "the sim's hit is within a frame of the wind-up");
            Assert.AreEqual(c.HitAt, FeelBeat.ClipTime(wind, wind, s.RecoverySeconds, c.HoldAt, c.HitAt, c.DoneAt), 1e-9, "on the damage tick the clip shows its hit");
            Assert.Less(FeelBeat.ClipTime(wind - Frame, wind, s.RecoverySeconds, c.HoldAt, c.HitAt, c.DoneAt), c.HitAt - Frame, "one frame earlier the pick is still coming");
        }

        [Test]
        public void ThePickIsHeldBeforeItFallsAndSettlesAfter()
        {
            FeelClip c = Named(MinerFile);
            double before = -1;
            for (double t = 0; t <= 0.75; t += Frame)
            {
                double at = FeelBeat.ClipTime(t, 0.35, 0.25, c.HoldAt, c.HitAt, c.DoneAt);
                Assert.GreaterOrEqual(at, before, "never runs backwards, at " + t);
                Assert.LessOrEqual(at, c.DoneAt + 1e-9);
                before = at;
            }
            Assert.AreEqual(c.HoldAt, FeelBeat.ClipTime(0.25, 0.35, 0.25, c.HoldAt, c.HitAt, c.DoneAt), 1e-9, "held over the shoulder");
            Assert.AreEqual(0, c.PoseShare, "the clip alone: no other wind-up on top of its own");
        }

        [Test]
        public void TheOldMinerIsTimedAsBefore() => Assert.IsNull(Named(OldMinerFile), "no named row: measured on the model, as it was");
    }
}
