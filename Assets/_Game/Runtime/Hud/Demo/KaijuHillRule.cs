using System;
using CriticalMass.Sim.Config;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// A team gets no points while its own kaiju stands on the hill it holds (the rule: DemoConfig.KaijuStopsHillScore). On in every sandbox match. To
    /// compare: a game started with -kaijuHillScores is without it. The demo match reads it once, when it is made; the words that explain the rule before
    /// it matters (DemoGuide.Chose) ask here too. What is so at this moment is never asked here but of the match (Comeback.KaijuBlocking, by HillSays).
    /// </summary>
    public static class KaijuHillRule
    {
        public const bool Default = true;
        /// <summary>Starts without the rule.</summary>
        public const string OffFlag = "-kaijuHillScores";
        /// <summary>Tests and pictures: on or off whatever the start line says.</summary>
        public static bool? Override;
        static bool _asked = Default;
        public static bool On => Override ?? _asked;

        /// <summary>Into a sandbox match's own config, after its rules.</summary>
        public static void ApplyTo(GameConfig cfg) => cfg.Depth.Demo.KaijuStopsHillScore = On;

        /// <summary>May seconds on the hill have counted for nothing in a match with these rules: then nobody may say that the side with more points held it longer.</summary>
        public static bool Counts(GameConfig cfg) => cfg != null && cfg.Depth != null && cfg.Depth.Demo != null && cfg.Depth.Demo.On && cfg.Depth.Demo.KaijuStopsHillScore;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Override = null;
            _asked = Default && !Array.Exists(Environment.GetCommandLineArgs(), a => string.Equals(a, OffFlag, StringComparison.OrdinalIgnoreCase));
        }
    }
}
