using System;
using CriticalMass.Sim.Config;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// Three ways to make the grown kaiju's stomp hit somebody, for the owners to try, each alone or together, all off:
    /// -stompLate: the computer fighters notice the warning as late as a person and jump it right every other time (StompDemoConfig.LateEyes);
    /// -stompCrowd: the foot comes down where most enemies stand, up to 3 from the kaiju (StompDemoConfig.AtCrowd);
    /// -stompWide: the ring is 6 wide instead of 5 (KaijuConfig.SlamRadius).
    /// -noStomps turns all three off whatever else is asked. The demo match reads them once, when it is made.
    /// </summary>
    public static class Stomps
    {
        public const bool Default = false;
        public const string LateFlag = "-stompLate", CrowdFlag = "-stompCrowd", WideFlag = "-stompWide", OffFlag = "-noStomps";
        public const double WideRing = 6;
        /// <summary>Tests and pictures: on or off whatever the start line says.</summary>
        public static bool? LateOverride, CrowdOverride, WideOverride;
        static bool _late = Default, _crowd = Default, _wide = Default;
        public static bool Late => LateOverride ?? _late;
        public static bool Crowd => CrowdOverride ?? _crowd;
        public static bool Wide => WideOverride ?? _wide;

        /// <summary>What a start line asks for; the off flag wins. Pure.</summary>
        public static bool Asked(string[] args, string flag) => !Has(args, OffFlag) && (Default || Has(args, flag));

        static bool Has(string[] args, string flag) => Array.Exists(args, a => string.Equals(a, flag, StringComparison.OrdinalIgnoreCase));

        /// <summary>Into a sandbox match's own config, after its rules.</summary>
        public static void ApplyTo(GameConfig cfg)
        {
            cfg.Depth.Demo.Stomp.LateEyes = Late;
            cfg.Depth.Demo.Stomp.AtCrowd = Crowd;
            if (Wide) cfg.Kaiju.SlamRadius = WideRing;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            LateOverride = CrowdOverride = WideOverride = null;
            string[] args = Environment.GetCommandLineArgs();
            _late = Asked(args, LateFlag);
            _crowd = Asked(args, CrowdFlag);
            _wide = Asked(args, WideFlag);
        }
    }
}
