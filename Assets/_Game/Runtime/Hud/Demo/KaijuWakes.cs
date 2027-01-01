using System;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// The kaiju wakes up before it fights: for its first seconds and while it grows up it neither strikes nor chases (the rule and its numbers:
    /// WakingDemoConfig). A rule of the match, so it waits for the owners' yes: <see cref="Default"/> = false. A game started with
    /// -kaijuWakes has it. The demo match reads it once, when it is made.
    /// </summary>
    public static class KaijuWakes
    {
        public const bool Default = false;
        public const string Flag = "-kaijuWakes";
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
