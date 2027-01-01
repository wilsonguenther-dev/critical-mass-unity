using System;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// The hill opens DemoRules.HillOpensAfter seconds after the start, so that no point falls before a newcomer could have walked there.
    /// A rule of the match, so it waits for the owners' yes: <see cref="Default"/> = true. A game started with -hillOpens has it.
    /// The demo match reads it once, when it is made (PlayModes); the words below are only said in a match that has it.
    /// </summary>
    public static class HillOpens
    {
        public const bool Default = false;
        public const string Flag = "-hillOpens";
        /// <summary>Tests and pictures: on or off whatever the start line says.</summary>
        public static bool? Override;
        static bool _asked = Default;
        public static bool On => Override ?? _asked;

        static readonly string[] Lines = new string[100];

        /// <summary>What to say while it is closed; each second's words are built once.</summary>
        public static string In(int seconds)
        {
            int i = Mathf.Clamp(seconds, 1, Lines.Length - 1);
            return Lines[i] ??= "The hill opens in " + i;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Override = null;
            _asked = Default || Array.Exists(Environment.GetCommandLineArgs(), a => string.Equals(a, Flag, StringComparison.OrdinalIgnoreCase));
            if (_asked) for (int i = 1; i <= DemoRules.HillOpensAfter; i++) In(i);
        }
    }
}
