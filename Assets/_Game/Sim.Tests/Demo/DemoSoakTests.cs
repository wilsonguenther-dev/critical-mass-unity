using System;
using CriticalMass.Net;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>
    /// Bot matches on the exact mix of switches a sandbox match uses, whole clock, start to whistle. Nobody had run this mix
    /// before. A match passes when nothing throws, every number stays finite, the egg hatches on the clock, both teams keep
    /// fighting and scoring all the way through, no living fighter freezes for good, and it ends at the whistle.
    /// </summary>
    public sealed class DemoSoakTests
    {
        const int Hz = 30;
        /// <summary>A living fighter with somewhere to be (not fighting, not on the hill, not feeding) that stays inside 1 u this long is stuck.
        /// Measured, five a side, seeds 6 to 9, 11 and 13: the normal game's worst is 26.1 s (seed 11) and the sandbox's 19.7 s (seed 8).
        /// Most of the sandbox's are the Kaiju standing in the narrow way out of a base with bots pressed around it; they get free by
        /// themselves, and the normal game does it too. So this catches a fighter that never gets free, not that crowd.</summary>
        const int StuckSeconds = 30;
        /// <summary>The longest stretch with no hit anywhere before the match counts as stalled.</summary>
        const int QuietSeconds = 60;

        static void Soak(int seed)
        {
            World w = DemoKit.Sandbox(seed);
            int n = w.ActorCount, head = 0, hits = 0, deaths = 0, delivers = 0, lastHit = 0, longestQuiet = 0, hatchTick = -1, worstStill = 0;
            string worst = "nobody";
            var ax = new double[n]; var az = new double[n]; var since = new int[n];
            int limit = (int)(w.Config.MatchSeconds * Hz) + Hz;
            double hillHalf = -1;
            DemoKit.Run(w, limit, null, x =>
            {
                for (; head < x.EventHead; head++)
                {
                    SimEventType t = x.Events[head % x.Events.Length].Type;
                    if (t == SimEventType.Hit) { hits++; longestQuiet = Math.Max(longestQuiet, x.Tick - lastHit); lastHit = x.Tick; }
                    else if (t == SimEventType.Death) deaths++;
                    else if (t == SimEventType.DeliverBiomass) delivers++;
                }
                if (hatchTick < 0 && x.Match.Hatched) hatchTick = x.Tick;
                if (hillHalf < 0 && x.Match.Time >= x.Config.MatchSeconds / 2) hillHalf = x.Match.HillSeconds.Azure + x.Match.HillSeconds.Crimson;
                double hr = x.Config.Hill.Radius + 6;
                for (int i = 0; i < n; i++)
                {
                    if (!double.IsFinite(x.X[i]) || !double.IsFinite(x.Z[i]) || !double.IsFinite(x.Actors[i].Hp)) Assert.Fail($"seed {seed} tick {x.Tick}: fighter {i} is not finite");
                    Actor a = x.Actors[i];
                    double dx = x.X[i] - ax[i], dz = x.Z[i] - az[i];
                    double hx = x.X[i] - x.Map.Hill.X, hz = x.Z[i] - x.Map.Hill.Z;
                    double kx = x.X[i] - x.Map.Shrine.X, kz = x.Z[i] - x.Map.Shrine.Z;
                    bool atWork = hx * hx + hz * hz < hr * hr || kx * kx + kz * kz < 36 || a.SwingTick > x.Tick - Hz || a.GatherProgress > 0;
                    if (!a.Alive || atWork || dx * dx + dz * dz > 1) { ax[i] = x.X[i]; az[i] = x.Z[i]; since[i] = x.Tick; }
                    else if (x.Tick - since[i] > worstStill)
                    {
                        worstStill = x.Tick - since[i];
                        worst = $"{a.Team} {a.Cls} {i} at ({x.X[i]:F1}, {x.Z[i]:F1}) until {x.Tick / Hz} s, {a.AiState}, wanted ({x.Inputs[i].MoveX:F2}, {x.Inputs[i].MoveZ:F2}), carrying {a.CarryAmount}, hill at ({x.Map.Hill.X:F0}, {x.Map.Hill.Z:F0}), hatched {x.Match.Hatched}";
                    }
                }
            });
            longestQuiet = Math.Max(longestQuiet, w.Tick - lastHit);
            double hill = w.Match.HillSeconds.Azure + w.Match.HillSeconds.Crimson;
            Console.WriteLine($"[demo soak] seed {seed}: {w.Tick} ticks, {w.Match.Winner}, hill {w.Match.HillSeconds.Azure:F0}/{w.Match.HillSeconds.Crimson:F0} s, hits {hits}, " +
                              $"knock-outs {deaths}, deliveries {delivers}, hatch at {hatchTick / (double)Hz:F0} s, instability {w.Match.Instability:F0}, wild {w.Match.BerserkLocked}, " +
                              $"longest quiet {longestQuiet / Hz} s (limit {QuietSeconds}), longest still {worstStill / Hz} s (limit {StuckSeconds}): {worst}, fingerprint 0x{StateHash.Of(w):X16}");
            Assert.AreEqual(MatchPhase.Ended, w.Match.Phase, "the match ends");
            Assert.AreEqual(w.Config.MatchSeconds, w.Tick / (double)Hz, 1.0, "at the whistle");
            Assert.AreEqual(w.Config.HatchSeconds, hatchTick / (double)Hz, 1.0, "the egg hatches on the clock");
            Assert.Greater(delivers, 0, "somebody feeds the egg");
            Assert.Greater(deaths, 0, "somebody is knocked out");
            Assert.Greater(hillHalf, 0, "the hill scores in the first half");
            Assert.Greater(hill, hillHalf + 1, "and in the second");
            Assert.LessOrEqual(longestQuiet, QuietSeconds * Hz, "the fighting never stops");
            Assert.LessOrEqual(worstStill, StuckSeconds * Hz, "no fighter is stuck");
        }

        [Test]
        public void AWholeSandboxMatchPlaysToTheWhistle() => Soak(1);

        [Category("Slow")]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        [TestCase(8)]
        [TestCase(9)]
        [TestCase(10)]
        [TestCase(11)]
        [TestCase(12)]
        [TestCase(13)]
        public void MoreWholeSandboxMatchesPlayToTheWhistle(int seed) => Soak(seed);
    }
}
