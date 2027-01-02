using System;
using CriticalMass.Sim.Config;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// Critical blows in a sandbox match, as the full game has them: a weapon that hits somebody in the middle of his own swing, right after he missed, or from behind takes
    /// a quarter more (CombatFeelConfig.CritEnabled, CombatFeel.CritKindOf). Never by chance. <see cref="Default"/> = false: DemoRules.ApplySandbox leaves them out.
    /// A game started with -crits has them, one with -noCrits has not, whatever the default is. The demo match reads it once, when it is made; words, numbers and
    /// sounds follow the match's own events.
    /// </summary>
    public static class Crits
    {
        public const bool Default = false;
        public const string Flag = "-crits", OffFlag = "-noCrits";
        /// <summary>Tests and pictures: on or off whatever the start line says.</summary>
        public static bool? Override;
        static bool _asked = Default;
        public static bool On => Override ?? _asked;

        /// <summary>What a start line asks for; the off flag wins. Pure.</summary>
        public static bool Asked(string[] args) => !Has(args, OffFlag) && (Default || Has(args, Flag));

        static bool Has(string[] args, string flag) => Array.Exists(args, a => string.Equals(a, flag, StringComparison.OrdinalIgnoreCase));

        /// <summary>Into a sandbox match's own config, after its rules.</summary>
        public static void ApplyTo(GameConfig cfg) => cfg.Depth.CombatFeel.CritEnabled = On;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Override = null;
            _asked = Asked(Environment.GetCommandLineArgs());
        }
    }
}
