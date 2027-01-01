using System;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// The kaiju is on its feet for the last minute (the rule and its numbers: LastActDemoConfig). A rule of the match, so it waits for the
    /// owners' yes: <see cref="Default"/> = false. A game started with -lastAct has it. The demo match reads it once, when it is made.
    /// </summary>
    public static class LastAct
    {
        public const bool Default = false;
        public const string Flag = "-lastAct";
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
