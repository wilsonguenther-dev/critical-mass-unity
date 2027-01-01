// Demo tools: how the computer fighters of a sandbox match carry themselves. Written for five a side: the full game's rules for waiting,
// holding and chasing were tuned at sixteen, where three bodies are a small group; here they are most of the team. Outside a sandbox
// match every hook hands back what it was given.
using System;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;

namespace CriticalMass.Sim.Config
{
    /// <summary>The settings and their numbers (DemoConfig.Bots).</summary>
    public sealed class BotsDemoConfig
    {
        /// <summary>Computer fighters step in: a short wait for company well outside the circle instead of up to ten seconds at its
        /// edge, a fight with whoever is at arm's length, and a step out to an enemy just off the circle.</summary>
        public bool StepIn = true;
        /// <summary>They wait for company between these two distances from the middle of the hill; nearer than that they go on in.</summary>
        public double WaitFrom = 10, WaitTo = 12.5;
        public double WaitSeconds = 2.5;
        /// <summary>This many together are enough to go in.</summary>
        public int WaitGroup = 2;
        /// <summary>A holder goes for an enemy this far outside the circle.</summary>
        public double StepOut = 3;
        /// <summary>On an errand, with an enemy this near: he turns and fights him instead of running on with him at his heels.</summary>
        public double TurnOnChaser = 2.6;
        /// <summary>In reach of each other they circle at this share of a full run, so that blows line up.</summary>
        public double CirclePace = 0.6;

        /// <summary>Against Easy enemies: this many of them, the first in the line-up, play at Normal all the same. 0 = off.</summary>
        public int SharpEnemies = 0;

        public BotsDemoConfig Clone() => (BotsDemoConfig)MemberwiseClone();
    }
}

namespace CriticalMass.Sim.Core
{
    public static partial class DemoHooks
    {
        static bool StepsIn(World w) => w.Demo != null && Cfg(w).Bots.StepIn;

        /// <summary>TeamBrain: how near the hill a bot walks before it waits for company.</summary>
        internal static double WaitRadius(World w, double normal) => StepsIn(w) ? Cfg(w).Bots.WaitTo : normal;

        /// <summary>TeamBrain: how long it waits.</summary>
        internal static double WaitSeconds(World w, double normal) => StepsIn(w) ? Cfg(w).Bots.WaitSeconds : normal;

        /// <summary>TeamBrain: how many go in together.</summary>
        internal static int WaitGroup(World w, int normal) => StepsIn(w) ? Cfg(w).Bots.WaitGroup : normal;

        /// <summary>TeamBrain: a bot already this near walks on in: at the edge of the circle there is nothing to wait for.</summary>
        internal static bool TooNearToWait(World w, double d2) => StepsIn(w) && d2 < Cfg(w).Bots.WaitFrom * Cfg(w).Bots.WaitFrom;

        /// <summary>BotFsm: how much a bot on hill duty wants to fight the enemy it has picked. At arm's length, or for a holder just off
        /// the circle, more than it wants to go on holding (hold), whatever his health, down to where he runs: holding used to win for
        /// anybody who had taken a hit, and the two stood side by side.</summary>
        internal static double HillFight(World w, int id, int enemy, double enemyD2, bool holding, double fight, double hold)
        {
            if (!StepsIn(w) || fight > hold) return fight;
            if (enemyD2 <= BotFsm.UrgentRange * BotFsm.UrgentRange) return hold + 0.01;
            if (!holding) return fight;
            double dx = w.X[enemy] - w.Map.Hill.X, dz = w.Z[enemy] - w.Map.Hill.Z, r = w.Map.Hill.R + Cfg(w).Bots.StepOut;
            return dx * dx + dz * dz <= r * r ? hold + 0.01 : fight;
        }

        /// <summary>BotFsm: the same for one who gathers, carries or walks with a carrier (going = how much he wants to go on).</summary>
        internal static double ErrandFight(World w, double enemyD2, double fight, double going) =>
            StepsIn(w) && fight <= going && enemyD2 <= Cfg(w).Bots.TurnOnChaser * Cfg(w).Bots.TurnOnChaser ? going + 0.01 : fight;

        /// <summary>BotSkill: a few sharper fighters among Easy enemies.</summary>
        internal static BotDifficulty EnemySkill(World w, int id, BotDifficulty d)
        {
            if (d != BotDifficulty.Easy || w.Demo == null || Cfg(w).Bots.SharpEnemies <= 0) return d;
            int first = w.Opts.HumanTeam == TeamId.Azure ? w.ActorCount / 2 : 0;
            return id - first < Cfg(w).Bots.SharpEnemies ? BotDifficulty.Normal : d;
        }

        /// <summary>BotSteer: the step of a fighter who has his enemy in reach, as a share of a full run.</summary>
        internal static double CirclePace(World w, bool inReach) => inReach && StepsIn(w) ? Cfg(w).Bots.CirclePace : 1.0;
    }
}
