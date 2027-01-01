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
    /// <para>In Unity the matches take a quarter of an hour, so they are in Parts parts, one fixture each, one in every shard. The limit is for
    /// the sum of all of them: judged by whichever part ends last when they run in one process, and by tools/ci/editmode_shards.py from the
    /// "[crowd part]" lines when they ran on different machines. One part alone is 15 matches and may have bad luck: up to PartSlack times the limit.</para>
    /// </summary>
    public abstract class CrowdSeen
    {
        const int Matches = 120, Parts = 8, FirstSeed = 1, MatchTicks = 3600, StuckTicks = 5;
        const double OnScreen = 18, Deep = 0.25, SeenAMinute = 0.5, KaijuAMinute = 0.1, PartSlack = 2;

        readonly int _part;
        protected CrowdSeen(int part) { _part = part; }

        sealed class Seen
        {
            public double Minutes, Stuck, Tremble, Worst;
            public int StuckPairs, TrembleFlags, KaijuFlags, MatchesOverOldDepth, MatchesOverOldFlags;
            public double StuckRate => Stuck / Minutes;
            public double TrembleRate => Tremble / Minutes;
            public double KaijuRate => KaijuFlags / Minutes;
        }

        static readonly Seen[] Done = new Seen[Parts];

        static Seen Watch(int firstSeed, int matches, Action<GameConfig> fault)
        {
            var seen = new Seen();
            InputFrame frame = SimInput.EmptyInput();
            for (int m = 0; m < matches; m++)
            {
                GameConfig cfg = GameConfig.CreateDefault();
                cfg.HatchSeconds = 30;
                fault?.Invoke(cfg);
                World w = World.CreateWorld(new WorldOptions { Seed = firstSeed + m, TeamSize = 16, HumanTeam = TeamId.Azure, HumanClass = ClassId.Warrior, Config = cfg });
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
        public void APlayerSeldomSeesFightersStuckOrTrembling()
        {
            int size = Matches / Parts;
            Seen s = Watch(FirstSeed + (_part - 1) * size, size, null);
            Done[_part - 1] = s;
            Console.WriteLine(FormattableString.Invariant($"[crowd part] {_part}/{Parts} minutes {s.Minutes:R} stuck {s.Stuck:R} {SeenAMinute:R} trembling {s.Tremble:R} {SeenAMinute:R} kaiju {s.KaijuFlags} {KaijuAMinute:R}"));
            Console.WriteLine($"[crowd seen] part {_part}, a minute on one player's screen: stuck {s.StuckRate:0.000}, trembling {s.TrembleRate:0.000}, the Kaiju {s.KaijuRate:0.000}. The old questions: " +
                              $"a tick over 0.25 u in {s.MatchesOverOldDepth} of {size} matches, worst {s.Worst:0.00} u; a trembling fighter in {s.MatchesOverOldFlags}");
            Judge(s, PartSlack);

            var all = new Seen();
            foreach (Seen p in Done)
            {
                if (p == null) return;   // the other parts run later, or on other machines: the shard check adds them up
                all.Minutes += p.Minutes;
                all.Stuck += p.Stuck;
                all.Tremble += p.Tremble;
                all.KaijuFlags += p.KaijuFlags;
            }
            Console.WriteLine($"[crowd seen] all {Matches} matches, a minute on one player's screen: stuck {all.StuckRate:0.000} and trembling {all.TrembleRate:0.000} (limit {SeenAMinute}), the Kaiju {all.KaijuRate:0.000} (limit {KaijuAMinute})");
            Judge(all, 1);
        }

        static void Judge(Seen s, double slack)
        {
            Assert.LessOrEqual(s.StuckRate, SeenAMinute * slack, "two fighters stuck in one another");
            Assert.LessOrEqual(s.TrembleRate, SeenAMinute * slack, "a fighter trembles");
            Assert.LessOrEqual(s.KaijuRate, KaijuAMinute * slack, "the Kaiju trembles");
        }

        /// <summary>With a fault that was once in the game put back, the same count is over the same limit, and over the limit of one part.</summary>
        protected static void GoesRed(string fault, bool stuck, bool tremble, Action<GameConfig> put)
        {
            Seen s = Watch(FirstSeed, 12, put);
            Console.WriteLine($"[crowd seen] {fault}: stuck {s.StuckRate:0.000}, trembling {s.TrembleRate:0.000}, the Kaiju {s.KaijuRate:0.000} a minute");
            if (stuck) Assert.Greater(s.StuckRate, SeenAMinute * PartSlack * 1.5);
            if (tremble) Assert.Greater(s.TrembleRate, SeenAMinute * PartSlack * 1.5);
        }
    }

    public sealed class CrowdSeen1Tests : CrowdSeen
    {
        public CrowdSeen1Tests() : base(1) { }
        [Test, Timeout(1800000)] public void RedWithAllCrowdRulesOff() => GoesRed("all crowd rules off", true, true, c => c.Depth.PhysicsFeel.Enabled = false);
    }

    public sealed class CrowdSeen2Tests : CrowdSeen
    {
        public CrowdSeen2Tests() : base(2) { }
        [Test, Timeout(1800000)] public void RedWhenTeammatesWalkThroughEachOther() => GoesRed("teammates walk through each other", true, false, c => c.Depth.PhysicsFeel.AllyPassInGapsOnly = false);
    }

    public sealed class CrowdSeen3Tests : CrowdSeen
    {
        public CrowdSeen3Tests() : base(3) { }
        [Test, Timeout(1800000)] public void RedWithHalfThePushApart() => GoesRed("half the push apart", true, false, c => c.Physics.SeparationMaxStep *= 0.5);
    }

    public sealed class CrowdSeen4Tests : CrowdSeen
    {
        public CrowdSeen4Tests() : base(4) { }
        [Test, Timeout(1800000)] public void RedWhenBotsTurnOnTheSpot() => GoesRed("bots turn on the spot", false, true, c => c.Depth.PhysicsFeel.BotNoSnapReversal = false);
    }

    public sealed class CrowdSeen5Tests : CrowdSeen { public CrowdSeen5Tests() : base(5) { } }
    public sealed class CrowdSeen6Tests : CrowdSeen { public CrowdSeen6Tests() : base(6) { } }
    public sealed class CrowdSeen7Tests : CrowdSeen { public CrowdSeen7Tests() : base(7) { } }
    public sealed class CrowdSeen8Tests : CrowdSeen { public CrowdSeen8Tests() : base(8) { } }
}
