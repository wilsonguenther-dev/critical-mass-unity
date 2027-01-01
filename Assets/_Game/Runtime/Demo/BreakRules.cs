using CriticalMass.Runtime.Game;
using CriticalMass.Sim.Config;

namespace CriticalMass.Runtime.Demo
{
    /// <summary>
    /// The settings of DemoHooks.Breaks as the game starts with them. Every sandbox match has them all (DemoRules.ApplySandbox): a player's
    /// blows also break his own side's walls, and take raised blocks down. To compare: -noOwnWalls and -noHitBlocks start without them, and
    /// then the demo panel has a line for each to turn them on and off in the match. Without a flag the panel has no such lines.
    /// The third, a swing counts on a wall where it touches it, has -noWallTouch and no line.
    /// </summary>
    public static class BreakRules
    {
        public const string NoOwnWallsFlag = "-noOwnWalls", NoHitBlocksFlag = "-noHitBlocks", NoWallTouchFlag = "-noWallTouch";

        static bool? _own, _blocks, _touch;
        public static bool OwnWalls => _own ?? (_own = !GamePaths.HasFlag(NoOwnWallsFlag)).Value;
        public static bool HitBlocks => _blocks ?? (_blocks = !GamePaths.HasFlag(NoHitBlocksFlag)).Value;
        public static bool WallTouch => _touch ?? (_touch = !GamePaths.HasFlag(NoWallTouchFlag)).Value;
        /// <summary>Somebody compares: the panel has their lines.</summary>
        public static bool Offered => !OwnWalls || !HitBlocks;

        /// <summary>Tests and pictures; null = what the start flags say.</summary>
        public static void Set(bool? own, bool? blocks, bool? touch = null) { _own = own; _blocks = blocks; _touch = touch; }
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => Set(null, null);

        /// <summary>Into a sandbox match's own config, after its rules.</summary>
        public static void ApplyTo(GameConfig cfg)
        {
            cfg.Depth.Demo.Breaks.OwnWalls = OwnWalls;
            cfg.Depth.Demo.Breaks.HitBlocks = HitBlocks;
            cfg.Depth.Demo.Breaks.TouchFaces = WallTouch;
        }
    }
}
