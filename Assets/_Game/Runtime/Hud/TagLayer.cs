using System;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// The name tags, the stun chip and the damage chevrons on canvases of their own, each written only when a value changed
    /// (DepthHud, MechanicsHud). OFF by default: off, the HUDs build and write exactly as before (no extra canvas, the same writes
    /// every frame), so one build measures both with and without <c>-tagLayer</c> (docs/LOW-TIER-COST-LEDGER.md).
    /// Read when a HUD is built; a change of <see cref="Override"/> takes effect at the next build.
    /// </summary>
    public static class TagLayer
    {
        /// <summary>The owners' yes (on only after the measurement wins).</summary>
        public const bool Default = false;
        public const string Flag = "-tagLayer";
        /// <summary>Tests, pictures and the Editor: on or off whatever the start line says.</summary>
        public static bool? Override;
        static bool _asked = Default;
        public static bool On => Override ?? _asked;

        /// <summary>Pure (tests): is the switch on the start line (any case)?</summary>
        public static bool Asked(string[] args) =>
            args != null && Array.Exists(args, a => string.Equals(a, Flag, StringComparison.OrdinalIgnoreCase));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Override = null;
            _asked = Default || Asked(Environment.GetCommandLineArgs());
        }
    }
}
