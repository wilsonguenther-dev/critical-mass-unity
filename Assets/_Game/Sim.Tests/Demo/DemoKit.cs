using System;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>Sandbox worlds for the demo lanes' tests, built from the same rules the game uses (DemoRules.ApplySandbox).</summary>
    public static class DemoKit
    {
        /// <summary>A sandbox match as PLAY starts it: Easy enemy bots, Normal allies. tweak runs after the sandbox rules.</summary>
        public static World Sandbox(int seed = 4242, ClassId cls = ClassId.Warrior, Action<GameConfig> tweak = null, BotDifficulty enemy = BotDifficulty.Easy)
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            tweak?.Invoke(cfg);
            return Create(cfg, seed, DemoRules.TeamSize(cfg), cls, enemy);
        }

        /// <summary>A normal match of the same size: what a demo switch that is off must leave alone.</summary>
        public static World Normal(int seed = 4242, Action<GameConfig> tweak = null)
        {
            GameConfig cfg = GameConfig.CreateDefault();
            tweak?.Invoke(cfg);
            return Create(cfg, seed, DemoRules.FightersPerTeam, ClassId.Warrior);
        }

        static World Create(GameConfig cfg, int seed, int teamSize, ClassId cls, BotDifficulty enemy = BotDifficulty.Easy) => World.CreateWorld(new WorldOptions
        {
            Seed = seed, TeamSize = teamSize, HumanTeam = TeamId.Azure, HumanClass = cls, Config = cfg,
            BotDifficulty = enemy,
        });

        /// <summary>A person's frame with nothing pressed, aiming ahead.</summary>
        public static InputFrame Still()
        {
            InputFrame f = SimInput.EmptyInput();
            f.AimX = double.NaN;
            f.AimZ = double.NaN;
            return f;
        }

        /// <summary>n ticks. human = the player's frame every tick; null = a bot plays the player too.</summary>
        public static void Run(World w, int n, InputFrame human = null, Action<World> eachTick = null)
        {
            InputFrame scratch = SimInput.EmptyInput();
            for (int t = 0; t < n && w.Match.Phase != MatchPhase.Ended; t++)
            {
                MatchTick.Advance(w, human, scratch);
                eachTick?.Invoke(w);
            }
        }
    }
}
