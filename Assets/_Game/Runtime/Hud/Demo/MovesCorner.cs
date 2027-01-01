using System;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// The switch for the jump and the dash with their keys beside the swing and the skill, from the first second, with the seconds until he can dash
    /// again. It waits for the owners' yes, because it adds a box to the match screen they approved: <see cref="Default"/> = true is the yes. A game
    /// started with -movesCorner has it. Its place is DemoBox.Moves; the match screen reads the switch when it is built. Off: MoveHints alone names them.
    /// </summary>
    public static class MovesCorner
    {
        public const bool Default = false;
        public const string Flag = "-movesCorner";
        /// <summary>Tests and pictures: on or off whatever the start line says.</summary>
        public static bool? Override;
        static bool _asked = Default;
        public static bool On => Override ?? _asked;

        public const string Jump = "Jump", Dash = "Dash";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Override = null;
            _asked = Default || Array.Exists(Environment.GetCommandLineArgs(), a => string.Equals(a, Flag, StringComparison.OrdinalIgnoreCase));
        }
    }
}
