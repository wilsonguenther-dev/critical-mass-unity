// Demo tools: the kaiju is there for the last minute of a sandbox match. Off by default; while it is off this block is not in the
// config fingerprint and a knocked-out kaiju stays down as long as ever. Measured with tools/data/last-act.sh, 240 seeds against even
// computer enemies, 15 seconds down at the least, also inside the last minute: the side ahead at 1:00 won 78 in 100 (80 without).
using System;
using CriticalMass.Sim.Config;

namespace CriticalMass.Sim.Config
{
    /// <summary>The switch and its numbers (DemoConfig.LastAct).</summary>
    public sealed class LastActDemoConfig
    {
        /// <summary>A kaiju knocked out late in the match gets up in time for the last act.</summary>
        public bool On = false;
        /// <summary>Seconds before the whistle at which it is on its feet again.</summary>
        public double Seconds = 60;
        /// <summary>It is down at least this long, so that knocking it out is always worth something.</summary>
        public double LeastDown = 15;
        /// <summary>Knocked out inside the last act it is down for LeastDown too; false: for as long as ever, which is past the whistle.</summary>
        public bool Inside = true;

        public bool AnyOn => On;

        public LastActDemoConfig Clone() => (LastActDemoConfig)MemberwiseClone();
    }
}

namespace CriticalMass.Sim.Core
{
    public static partial class DemoHooks
    {
        /// <summary>Kaiju.DamageKaiju, as it goes down: how long it stays down. Known from the start, so the clock on the screen never jumps.</summary>
        public static double KoFor(World w, double seconds) =>
            w.Demo == null || w.Demo.BoardOpened ? seconds : LastActDown(Cfg(w).LastAct, seconds, w.Config.MatchSeconds - w.Match.Time);

        /// <summary>Pure: seconds down for a knock-out that lasts seconds, with left seconds on the match clock.</summary>
        public static double LastActDown(LastActDemoConfig c, double seconds, double left)
        {
            if (!c.On || !(left > 0) || left - seconds >= c.Seconds) return seconds;   // off, or up in time by itself
            if (!c.Inside && left <= c.Seconds) return seconds;
            return Math.Min(seconds, Math.Max(c.LeastDown, left - c.Seconds));
        }

        /// <summary>It is knocked out and the whistle comes before it gets up.</summary>
        public static bool DownToTheEnd(World w) =>
            w.Match.Hatched && w.Kaiju.KoIn > 0 && !FreePlay(w) && w.Kaiju.KoIn >= w.Config.MatchSeconds - w.Match.Time;
    }
}
