using CriticalMass.Net;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Hud;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>-crits and -noCrits: critical blows in a sandbox match, which is without them by itself.</summary>
    public sealed class CritsTests
    {
        [TearDown]
        public void Back() => Crits.Override = null;

        static GameConfig Rules()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            new MatchRules { Sandbox = true }.ApplyTo(cfg);
            return cfg;
        }

        [Test]
        public void TheStartLineDecidesAndOffIsTodaysMatch()
        {
            Assert.IsFalse(Crits.Default);
            Assert.IsFalse(Crits.Asked(new[] { "game" }));
            Assert.IsTrue(Crits.Asked(new[] { "game", "-CRITS" }));
            Assert.IsFalse(Crits.Asked(new[] { "-crits", "-noCrits" }));
            GameConfig plain = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(plain);
            Assert.IsFalse(plain.Depth.CombatFeel.CritEnabled);
            Crits.ApplyTo(plain);
            Assert.IsFalse(plain.Depth.CombatFeel.CritEnabled);
            Assert.IsTrue(GameConfig.CreateDefault().Depth.CombatFeel.CritEnabled, "the full game keeps its own");
            Crits.Override = true;
            Crits.ApplyTo(plain);
            Assert.IsTrue(plain.Depth.CombatFeel.CritEnabled);
        }

        [Test]
        public void TheModeAppliesItToASandboxMatch()
        {
            Crits.Override = false;
            GameConfig off = Rules();
            Crits.Override = true;
            GameConfig on = Rules();
            Assert.IsFalse(off.Depth.CombatFeel.CritEnabled);
            Assert.IsTrue(on.Depth.CombatFeel.CritEnabled);
            Assert.AreNotEqual(ConfigHash.Of(off), ConfigHash.Of(on));
        }
    }
}
