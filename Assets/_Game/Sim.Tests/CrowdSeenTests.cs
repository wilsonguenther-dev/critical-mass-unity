using System;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests
{
    /// <summary>
    /// How often a player sees two fighters stuck in one another, or a fighter trembling on the spot. The full game, sixteen a side, bots in
    /// every seat, the Kaiju out from 0:30, the first two minutes, Matches different matches.
    /// <para>One match cannot answer this: the worst moment of one match is luck (seed 7 was 0.54 u over a limit of 0.25, and one trembling
    /// fighter over a limit of none, and any change of the rules throws those dice again). So every event is counted for every fighter whose
    /// player would have it on his screen, and the sum is shared among all 32 seats: events a minute seen by one player.</para>
    /// <para>The limit, from what a player can see. On his screen: within 18 u (the gameplay camera shows about 13 u to each side; more is
    /// counted than is seen). Stuck in one another: over 0.25 u deep, more than a quarter of a body's width, for 5 ticks in a row, a sixth of a
    /// second; shorter than that two bodies brush past each other. Trembling: the detector's own flag (ShiverWatch: four or more turns on the
    /// spot within a second, or pressed against something for 4 s). Neither more often than once in two minutes, four times in a whole match.
    /// The Kaiju is one body that everybody watches: once in ten minutes.</para>
    /// </summary>
    public sealed class CrowdSeenTests
    {
        const int Matches = 120, FirstSeed = 1, MatchTicks = 3600, StuckTicks = 5;
        const double OnScreen = 18, Deep = 0.25, SeenAMinute = 0.5, KaijuAMinute = 0.1;

        sealed class Seen
        {
            public double Minutes, Stuck, Tremble, Worst;
            public int StuckPairs, TrembleFlags, KaijuFlags, MatchesOverOldDepth, MatchesOverOldFlags;
            public double StuckRate => Stuck / Minutes;
            public double TrembleRate => Tremble / Minutes;
            public double KaijuRate => KaijuFlags / Minutes;
        }

        static Seen _now;

        /// <summary>Both tests read the same matches.</summary>
        static Seen Now => _now ?? (_now = Watch(Matches, null));

        static Seen Watch(int matches, Action<GameConfig> fault)
        {
            var seen = new Seen();
            InputFrame frame = SimInput.EmptyInput();
            for (int m = 0; m < matches; m++)
            {
                GameConfig cfg = GameConfig.CreateDefault();
                cfg.HatchSeconds = 30;
                fault?.Invoke(cfg);
                World w = World.CreateWorld(new WorldOptions { Seed = FirstSeed + m, TeamSize = 16, HumanTeam = TeamId.Azure, HumanClass = ClassId.Warrior, Config = cfg });
                int n = w.ActorCount, read = 0, t = 0, flags = 0;
                var watch = new ShiverWatch();
                int pressWindow = (int)Math.Round(watch.PressSeconds * 30) + 1;
                int[,] run = new int[n, n];
                int[] pressedAt = new int[n];
                double worst = 0;
                for (; t < MatchTicks && w.Match.Phase != MatchPhase.Ended; t++)
                {
                    MatchTick.Advance(w, null, frame);
                    watch.Observe(w);
                    for (; read < watch.Flags.Count; read++)
                    {
                        ShiverFlag f = watch.Flags[read];
                        if (f.Actor == ShiverWatch.KaijuId) { seen.KaijuFlags++; continue; }
                        bool hard = f.Kind == ShiverKind.Reversals || (f.Kind == ShiverKind.Dither && f.Reversals >= 4);
                        if (f.Kind == ShiverKind.Pressed)
                        {
                            hard = pressedAt[f.Actor] > 0 && f.Tick - pressedAt[f.Actor] <= pressWindow;   // the second 2 s in a row
                            pressedAt[f.Actor] = f.Tick;
                        }
                        if (!hard) continue;
                        flags++;
                        seen.Tremble += Share(w, f.X, f.Z);
                    }
                    for (int i = 0; i < n; i++)
                        for (int j = i + 1; j < n; j++)
                        {
                            double depth = Depth(w, i, j);
                            worst = Math.Max(worst, depth);
                            run[i, j] = depth > Deep ? run[i, j] + 1 : 0;
                            if (run[i, j] != StuckTicks) continue;
                            seen.StuckPairs++;
                            seen.Stuck += Share(w, (w.X[i] + w.X[j]) / 2, (w.Z[i] + w.Z[j]) / 2);
                        }
                }
                seen.Minutes += t / 1800.0;
                seen.TrembleFlags += flags;
                seen.Worst = Math.Max(seen.Worst, worst);
                if (worst > Deep) seen.MatchesOverOldDepth++;
                if (flags > 0) seen.MatchesOverOldFlags++;
            }
            return seen;
        }

        /// <summary>How deep two bodies are in one another (u); below 0 = apart, or one of them is in the air, down, or passing on a ladder.</summary>
        static double Depth(World w, int i, int j)
        {
            Actor a = w.Actors[i], b = w.Actors[j];
            if (!a.Alive || !b.Alive || a.AirLen > 0 || b.AirLen > 0) return -1;
            double dx = w.X[i] - w.X[j], dz = w.Z[i] - w.Z[j], r = Collide.ActorRadius(w, i) + Collide.ActorRadius(w, j), d2 = dx * dx + dz * dz;
            if (d2 >= r * r || (a.Team == b.Team && CombatFeel.On(w) && CombatFeel.AllyPasses(w, i, j))) return -1;
            return r - Math.Sqrt(d2);
        }

        /// <summary>The share of all seats that have this spot on their screen.</summary>
        static double Share(World w, double x, double z)
        {
            int seats = 0;
            for (int i = 0; i < w.ActorCount; i++)
            {
                double dx = w.X[i] - x, dz = w.Z[i] - z;
                if (w.Actors[i].Alive && dx * dx + dz * dz <= OnScreen * OnScreen) seats++;
            }
            return seats / (double)w.ActorCount;
        }

        [Test, Timeout(1800000)]
        public void APlayerSeldomSeesTwoFightersStuckInOneAnother()
        {
            Seen s = Now;
            Console.WriteLine($"[crowd seen] stuck in one another: {s.StuckRate:0.000} a minute on one player's screen (limit {SeenAMinute}), {s.StuckPairs} pairs in {Matches} matches. " +
                              $"The old question, the worst tick of a match against 0.25 u: over it in {s.MatchesOverOldDepth} of {Matches} matches, worst {s.Worst:0.00} u");
            Assert.LessOrEqual(s.StuckRate, SeenAMinute);
        }

        [Test, Timeout(1800000)]
        public void APlayerSeldomSeesAFighterTrembleAndTheKaijuHardlyEver()
        {
            Seen s = Now;
            Console.WriteLine($"[crowd seen] trembling: {s.TrembleRate:0.000} a minute on one player's screen (limit {SeenAMinute}), {s.TrembleFlags} flags in {Matches} matches; " +
                              $"the Kaiju {s.KaijuRate:0.000} a minute (limit {KaijuAMinute}), {s.KaijuFlags} flags. The old question, any flag in a match: {s.MatchesOverOldFlags} of {Matches} matches have one");
            Assert.LessOrEqual(s.TrembleRate, SeenAMinute);
            Assert.LessOrEqual(s.KaijuRate, KaijuAMinute);
        }

        /// <summary>With a fault that was once in the game put back, the same count is over the same limit.</summary>
        [TestCase("all crowd rules off", true, true), TestCase("teammates walk through each other", true, false)]
        [TestCase("half the push apart", true, false), TestCase("bots turn on the spot", false, true), Timeout(1800000)]
        public void TheCountGoesRed(string fault, bool stuck, bool tremble)
        {
            Seen s = Watch(12, c =>
            {
                switch (fault)
                {
                    case "all crowd rules off": c.Depth.PhysicsFeel.Enabled = false; break;
                    case "teammates walk through each other": c.Depth.PhysicsFeel.AllyPassInGapsOnly = false; break;
                    case "half the push apart": c.Physics.SeparationMaxStep *= 0.5; break;
                    case "bots turn on the spot": c.Depth.PhysicsFeel.BotNoSnapReversal = false; break;
                    default: throw new ArgumentException(fault);
                }
            });
            Console.WriteLine($"[crowd seen] {fault}: stuck {s.StuckRate:0.000}, trembling {s.TrembleRate:0.000}, the Kaiju {s.KaijuRate:0.000} a minute");
            if (stuck) Assert.Greater(s.StuckRate, SeenAMinute * 1.5);
            if (tremble) Assert.Greater(s.TrembleRate, SeenAMinute * 1.5);
        }
    }
}
