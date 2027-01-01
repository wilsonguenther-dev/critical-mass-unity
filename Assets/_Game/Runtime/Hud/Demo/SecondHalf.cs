using System;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// A kaiju that the other side knocks out stays down for longer, so that nobody has it (the rule and its numbers: SecondHalfDemoConfig). A rule of the
    /// match, so the owners and their client decide: <see cref="Default"/> = false. A game started with -secondHalf has it. The demo match reads
    /// it once, when it is made.
    /// </summary>
    public static class SecondHalf
    {
        public const bool Default = false;
        public const string Flag = "-secondHalf";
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
