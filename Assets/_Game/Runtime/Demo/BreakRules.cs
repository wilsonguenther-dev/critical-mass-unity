using CriticalMass.Runtime.Game;
using CriticalMass.Sim.Config;

namespace CriticalMass.Runtime.Demo
{
    /// <summary>
    /// The two settings of DemoHooks.Breaks as the game starts with them: -ownWalls (a player's blows also break his own side's walls) and
    /// -hitBlocks (they take raised blocks down). Both off without the flag. Only a sandbox match reads them. Started with either, the
    /// demo panel has a line for each to turn them on and off in the match; without, the panel is as it was.
    /// </summary>
    public static class BreakRules
    {
        public const string OwnWallsFlag = "-ownWalls", HitBlocksFlag = "-hitBlocks";

        static bool? _own, _blocks;
        public static bool OwnWalls => _own ?? (_own = GamePaths.HasFlag(OwnWallsFlag)).Value;
        public static bool HitBlocks => _blocks ?? (_blocks = GamePaths.HasFlag(HitBlocksFlag)).Value;
        /// <summary>Somebody is trying them out: the panel has their lines.</summary>
        public static bool Offered => OwnWalls || HitBlocks;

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
