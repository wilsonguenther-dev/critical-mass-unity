using System;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// A TNT hurts nearly as much at its edge as in its middle, looks it, and goes off after 1.1 s instead of 1.5 (the rule and its numbers: BigBangDemoConfig). A rule of the match, so
    /// the owners decide: <see cref="Default"/> = false. A game started with -bigBang has it. The demo match reads it once, when it is made; the
    /// picture asks the match (DemoHooks.BigBang), so the two never differ.
    /// </summary>
    public static class BigBang
    {
        public const bool Default = false;
        public const string Flag = "-bigBang";
        /// <summary>Tests and pictures: on or off whatever the start line says.</summary>
        public static bool? Override;
        static bool _asked = Default;
        public static bool On => Override ?? _asked;

        /// <summary>A hit of a TNT from here on is a hard hit, with the big number: more than any plain swing takes (26).</summary>
        public const double HardFrom = 30;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Override = null;
            _asked = Default || Array.Exists(Environment.GetCommandLineArgs(), a => string.Equals(a, Flag, StringComparison.OrdinalIgnoreCase));
        }
    }
}
