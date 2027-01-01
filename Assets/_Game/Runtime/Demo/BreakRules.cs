using CriticalMass.Runtime.Game;
using CriticalMass.Sim.Config;

namespace CriticalMass.Runtime.Demo
{
    /// <summary>
    /// The two settings of DemoHooks.Breaks as the game starts with them. Every sandbox match has both (DemoRules.ApplySandbox): a player's
    /// blows also break his own side's walls, and take raised blocks down. To compare: -noOwnWalls and -noHitBlocks start without them, and
    /// then the demo panel has a line for each to turn them on and off in the match. Without a flag the panel has no such lines.
    /// </summary>
    public static class BreakRules
    {
        public const string NoOwnWallsFlag = "-noOwnWalls", NoHitBlocksFlag = "-noHitBlocks";

        static bool? _own, _blocks;
        public static bool OwnWalls => _own ?? (_own = !GamePaths.HasFlag(NoOwnWallsFlag)).Value;
        public static bool HitBlocks => _blocks ?? (_blocks = !GamePaths.HasFlag(NoHitBlocksFlag)).Value;
        /// <summary>Somebody compares: the panel has their lines.</summary>
        public static bool Offered => !OwnWalls || !HitBlocks;

        /// <summary>Tests and pictures; null = what the start flags say.</summary>
        public static void Set(bool? own, bool? blocks) { _own = own; _blocks = blocks; }
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => Set(null, null);

        /// <summary>Into a sandbox match's own config, after its rules.</summary>
        public static void ApplyTo(GameConfig cfg)
        {
            cfg.Depth.Demo.Breaks.OwnWalls = OwnWalls;
            cfg.Depth.Demo.Breaks.HitBlocks = HitBlocks;
        }
    }
}
