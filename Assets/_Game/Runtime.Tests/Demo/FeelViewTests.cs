using System.Linq;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The drawing side of the sandbox attack feel that needs no scene: its switch, the hit star, the panel row.</summary>
    public sealed class FeelViewTests
    {
        static World Make(bool sandbox)
        {
            GameConfig cfg = GameConfig.CreateDefault();
            if (sandbox) DemoRules.ApplySandbox(cfg);
            return World.CreateWorld(new WorldOptions { Seed = 3, TeamSize = 5, Config = cfg });
        }

        [TearDown]
        public void Off() => HitFeelDemo.OnTick(Make(false));

        [Test]
        public void TheHitStarIsSmallerAndShorterOnlyInASandboxMatch()
        {
            HitFeelDemo.OnTick(Make(false));
            float size = HitFeelTuning.BurstSize(1, true, 20);
            double life = HitFeelTuning.BurstLife(1, true);
            HitFeelDemo.OnTick(Make(true));
            Assert.IsTrue(HitFeelDemo.Active);
            Assert.AreEqual(size * FeelLook.BurstSizeShare, HitFeelTuning.BurstSize(1, true, 20), 1e-4);
            Assert.AreEqual(life * FeelLook.BurstLifeShare, HitFeelTuning.BurstLife(1, true), 1e-6);
        }

        [Test]
        public void SteeringHelpIsOffAndTheBoardHasNoRowForIt()
        {
            HitFeelDemo.OnTick(Make(true));
            Assert.IsFalse(HitFeelDemo.SteeringHelp);
            DemoPanelRows.Build();
            Assert.IsFalse(DemoPanelRows.All.Any(r => r.Section == "FEEL"));
        }
    }
}
