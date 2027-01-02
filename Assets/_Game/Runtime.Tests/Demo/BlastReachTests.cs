using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.View.Affordance;
using CriticalMass.Runtime.View.Effects;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>What a TNT draws ends where a TNT hurts.</summary>
    public sealed class BlastReachTests
    {
        static readonly double Blast = new GameConfig().Abilities.DemolitionsTnt.BlastRadius;

        /// <summary>The outermost line of the dust ring over its 0.3 s, for a ring that runs to end(r).</summary>
        static float Widest(float r, System.Func<float, float> end)
        {
            float widest = 0;
            for (int k = 0; k <= 30; k++)   // FxScene's own ring: it eases out, and its line gets thinner
            {
                float t = k / 30f, e = 1f - (1f - t) * (1f - t) * (1f - t);
                widest = Mathf.Max(widest, Mathf.Lerp(0.3f * r, end(r), e) + 0.5f * (1f - 0.6f * t) * 0.5f + 0.05f);
            }
            return widest;
        }

        [Test]
        public void TheDustEndsWhereTheLastBodyIsTouched()
        {
            GameConfig c = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(c);
            double least = 9, most = 0;
            foreach (ClassId cls in new[] { ClassId.Warrior, ClassId.Farmer, ClassId.Builder, ClassId.Demolitions, ClassId.Miner, ClassId.Healer })
            {
                least = System.Math.Min(least, c.Class(cls).Radius);
                most = System.Math.Max(most, c.Class(cls).Radius);
            }
            Assert.AreEqual(most, FxScene.BlastBody, 1e-6, "the widest body");
            float end = Widest((float)Blast, FxScene.TntDustRing);
            Assert.LessOrEqual(end, Blast + most + 0.05, "no dust over somebody who was not hurt");
            Assert.GreaterOrEqual(end, Blast + least, "nobody is hurt outside it");
            Assert.Greater(Widest((float)Blast, r => 1.7f * r), Blast + most + 0.8, "as it was: most of a step too far");
        }

        [Test]
        public void WithTheBigBangTheFireStaysInsideTheRingAndEveryHitOfItIsAHardOne()
        {
            Assert.IsFalse(BigBang.Default);
            GameConfig c = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(c);
            Assert.IsFalse(c.Depth.Demo.BigBang.On);
            float plain = 0, widest = 0;
            for (int k = 0; k <= 60; k++) plain = Mathf.Max(plain, FxScene.FireballCoreRadius((float)Blast, k / 100f) * FxScene.FireballHalfK);
            widest = plain * FxScene.BigFireball;
            Assert.LessOrEqual(widest, Blast);
            Assert.Greater(widest, 0.75 * Blast, "most of the way to the edge");
            foreach (ClassId cls in new[] { ClassId.Warrior, ClassId.Farmer, ClassId.Builder, ClassId.Demolitions, ClassId.Miner, ClassId.Healer })
                Assert.Greater(BigBang.HardFrom, c.Class(cls).AttackDamage, "more than a plain swing of " + cls);
            Assert.Less(BigBang.HardFrom, c.Depth.CombatFeel.TntDamage * c.Depth.Demo.BigBang.EdgeShare, "the edge counts too");
            Assert.Greater(BigBang.HardFrom, c.Depth.CombatFeel.TntDamage * c.Physics.BlastEdgeDamageShare, "without it the edge is a plain hit");
        }

        [Test]
        public void TheRedRingIsTheRulesCircle()
        {
            Assert.AreEqual(Blast, GrenadeRead.RingRadius(new GameConfig().Abilities.DemolitionsTnt), 1e-6);
        }
    }
}
