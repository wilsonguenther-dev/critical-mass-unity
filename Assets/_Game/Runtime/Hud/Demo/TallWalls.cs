using System;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// The second press on a short wall raises the whole piece to a tall one, which only the builder's own side clears with a jump (the rule and its numbers: TallWallsDemoConfig).
    /// A rule of the match, so the owners and their client decide: <see cref="Default"/> = false. A game started with -tallWalls has it. The demo
    /// match reads it once, when it is made.
    /// </summary>
    public static class TallWalls
    {
        public const bool Default = false;
        public const string Flag = "-tallWalls";
        /// <summary>Tests and pictures: on or off whatever the start line says.</summary>
        public static bool? Override;
        static bool _asked = Default;
        public static bool On => Override ?? _asked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Override = null;
            _asked = Default || Array.Exists(Environment.GetCommandLineArgs(), a => string.Equals(a, Flag, StringComparison.OrdinalIgnoreCase));
        }
    }
}
