using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The sandbox match's faster walk (DemoRules.WalkPace), as drawn: the legs speed up with the ground.</summary>
    public sealed class WalkPaceViewTests
    {
        /// <summary>The animator turns metres walked into steps (Locomotion.Advance), and only a limit on the clip's rate can break that:
        /// past it the feet would slide. Every class on every one of its running clips stays under it, so one cycle of legs covers
        /// exactly one stride of ground, as in a normal match.</summary>
        [Test]
        public void TheLegsKeepUpWithTheGround()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            double fastest = 0;
            foreach (ClassId c in ClassIds.All) fastest = System.Math.Max(fastest, cfg.Class(c).MoveSpeed);
            Assert.Less(fastest, FootPlant.MaxSpeed, "past this the feet are let go as in a dodge");
            foreach (ClassStrides.Row r in ClassStrides.Rows)
            {
                if (r.Clip == ArtMapping.Walk || r.Clip == ArtMapping.WalkBack) continue;   // the slow band: nobody at full speed is in it
                const double dt = 1.0 / 60;
                double phase = Locomotion.Advance(0, fastest * dt, r.GroundSpeed * r.Length, r.Length, dt);
                Assert.AreEqual(fastest * dt, phase * r.GroundSpeed * r.Length, 1e-6, r.Source + " " + r.Clip + " slides");
            }
        }
    }
}
