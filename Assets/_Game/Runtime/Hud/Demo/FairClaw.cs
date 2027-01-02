using System;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// Whom the grown kaiju has stunned it does not hit again before he could do something about it (the rule and its number: FairClawDemoConfig).
    /// A rule of the match, so the owners decide: <see cref="Default"/> = false. A game started with -fairClaw has it. The demo match reads it
    /// once, when it is made.
    /// </summary>
    public static class FairClaw
    {
        public const bool Default = false;
        public const string Flag = "-fairClaw";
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
