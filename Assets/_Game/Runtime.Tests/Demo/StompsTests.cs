using CriticalMass.Net;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Hud;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>-stompLate, -stompCrowd, -stompWide, -stompThrow and -noStomps: nothing of it is in a sandbox match by itself.</summary>
    public sealed class StompsTests
    {
        [TearDown]
        public void Back() => Stomps.LateOverride = Stomps.CrowdOverride = Stomps.WideOverride = Stomps.ThrowOverride = null;

        [Test]
        public void TheStartLineDecidesAndOffIsTodaysMatch()
        {
            Assert.IsFalse(Stomps.Default);
            foreach (string flag in new[] { Stomps.LateFlag, Stomps.CrowdFlag, Stomps.WideFlag, Stomps.ThrowFlag })
            {
                Assert.IsFalse(Stomps.Asked(new[] { "game" }, flag));
                Assert.IsTrue(Stomps.Asked(new[] { "game", flag.ToUpperInvariant() }, flag));
                Assert.IsFalse(Stomps.Asked(new[] { flag, Stomps.OffFlag }, flag));
            }
            Assert.IsFalse(Stomps.Asked(new[] { Stomps.LateFlag }, Stomps.WideFlag), "each alone");
            GameConfig plain = GameConfig.CreateDefault(), other = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(plain);
            DemoRules.ApplySandbox(other);
            Stomps.LateOverride = Stomps.CrowdOverride = Stomps.WideOverride = Stomps.ThrowOverride = false;
            Stomps.ApplyTo(other);
            Assert.AreEqual(ConfigHash.Of(plain), ConfigHash.Of(other));
            Stomps.LateOverride = Stomps.CrowdOverride = Stomps.WideOverride = Stomps.ThrowOverride = true;
            Stomps.ApplyTo(other);
            Assert.IsTrue(other.Depth.Demo.Stomp.LateEyes);
            Assert.IsTrue(other.Depth.Demo.Stomp.AtCrowd);
            Assert.IsTrue(other.Depth.Demo.Stomp.Throw);
            Assert.AreEqual(Stomps.WideRing, other.Kaiju.SlamRadius);
        }

        [Test]
        public void TheModeAppliesItToASandboxMatch()
        {
            GameConfig off = GameConfig.CreateDefault(), on = GameConfig.CreateDefault();
            Stomps.LateOverride = false;
            new MatchRules { Sandbox = true }.ApplyTo(off);
            Stomps.LateOverride = true;
            new MatchRules { Sandbox = true }.ApplyTo(on);
            Assert.IsFalse(off.Depth.Demo.Stomp.LateEyes);
            Assert.IsTrue(on.Depth.Demo.Stomp.LateEyes);
        }
    }
}
