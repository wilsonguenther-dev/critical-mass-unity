using System;
using CriticalMass.Runtime.Game;
using CriticalMass.Sim.Config;

namespace CriticalMass.Runtime.Demo
{
    /// <summary>
    /// How hard the other side plays in a sandbox match (BotsDemoConfig.Play). Balanced unless the game is started with -reds gentle,
    /// -reds hard, -reds off (always Easy) or -reds balancedBefore (Balanced as the first newcomers played it)
    /// or -reds balancedSecond, -reds balancedThird, -reds balancedFourth (the three after it). Any other word means Balanced and says so in the log.
    /// </summary>
    public static class RedsPlay
    {
        public const string Flag = "-reds";
        public const BotMix Usual = BotMix.Balanced;

        static BotMix? _mix;
        public static BotMix Mix => _mix ?? (_mix = Read(Environment.GetCommandLineArgs())).Value;

        /// <summary>Tests and pictures; null = what the start line says.</summary>
        public static void Set(BotMix? mix) => _mix = mix;
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => Set(null);

        public static BotMix Read(string[] args)
        {
            int at = args == null ? -1 : Array.FindIndex(args, a => string.Equals(a, Flag, StringComparison.OrdinalIgnoreCase));
            if (at < 0) return Usual;
            string word = at + 1 < args.Length ? args[at + 1] : "";
            foreach (BotMix m in new[] { BotMix.Off, BotMix.Gentle, BotMix.Balanced, BotMix.Hard, BotMix.BalancedBefore, BotMix.BalancedSecond, BotMix.BalancedThird, BotMix.BalancedFourth })
                if (string.Equals(word, m.ToString(), StringComparison.OrdinalIgnoreCase)) return m;
            UnityEngine.Debug.LogWarning("[RedsPlay] " + Flag + " needs off, gentle, balanced, hard, balancedBefore, balancedSecond, balancedThird or balancedFourth, not '" + word + "': " + Usual);
            return Usual;
        }

        /// <summary>Into a sandbox match's own config, after its rules.</summary>
        public static void ApplyTo(GameConfig cfg)
        {
            if (Mix != BotMix.Off) cfg.Depth.Demo.Bots.Play(Mix);
        }
    }
}
