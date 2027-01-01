// Demo tools: the hatched kaiju wakes up before it fights. Off by default; while it is off this block is not in the config fingerprint,
// World.Demo.Waking is null and the kaiju walks and strikes from the hatch tick on, as ever. Measured with tools/data/waking.sh.
//
// It has two calm times. After the hatch it stands where it came out and then stumbles toward the hill, slowly. Later it grows up: it stops and
// stands until that is over, and its first steps after it are unsure, each firmer than the last, until it is awake. In both it picks no target and begins no blow; a blow that is already in the air still lands, and the
// growing up waits for it. Everything else is as it was: it can be hit, knocked out, passed and pushed.
using System;
using CriticalMass.Sim.Config;

namespace CriticalMass.Sim.Config
{
    /// <summary>The switch and its numbers (DemoConfig.Waking).</summary>
    public sealed class WakingDemoConfig
    {
        /// <summary>A young kaiju neither strikes nor chases while it wakes and while it grows up.</summary>
        public bool On = false;
        /// <summary>Seconds from the hatch in which it is calm; for the first Stands of them it does not leave its place.</summary>
        public double Seconds = 5, Stands = 3.4;
        /// <summary>Share of its walking speed at which it stumbles along until then.</summary>
        public double Pace = 0.5;
        /// <summary>Seconds from the hatch at which it begins to grow up; how long that takes, from the first light to the end of the roar; and how
        /// far into it the one body takes over from the other.</summary>
        public double GrowsAt = 6.7, GrowSeconds = 5.65, ChangesAt = 1.3;
        /// <summary>Seconds after that in which it walks unsurely and still fights nobody: from Pace up to its full speed.</summary>
        public double Unsure = 4;
        /// <summary>It begins that long after a blow of its own, and that long after it got up from a knock-out.</summary>
        public double AfterBlow = 0.6, AfterKo = 1.0;

        public bool AnyOn => On;

        public WakingDemoConfig Clone() => (WakingDemoConfig)MemberwiseClone();
    }
}

namespace CriticalMass.Sim.Core
{
    /// <summary>World.Demo.Waking: null unless the rule is on, so nothing of it is hashed in any other match.</summary>
    public sealed class WakingDemoState
    {
        /// <summary>Match time of the hatch and of the beginning of its growing up; below 0 = not yet.</summary>
        public double HatchedAt = -1, GrowsFrom = -1;
        /// <summary>It does not begin to grow up before this match time.</summary>
        public double BusyUntil;
        /// <summary>It neither strikes nor chases in this tick.</summary>
        public bool Calm;

        public void Reset()
        {
            HatchedAt = GrowsFrom = -1;
            BusyUntil = 0;
            Calm = false;
        }
    }

    public static partial class DemoHooks
    {
        /// <summary>The kaiju is awake enough to fight (true in every match without the rule).</summary>
        public static bool KaijuAwake(World w) => w.Demo == null || w.Demo.Waking == null || !w.Demo.Waking.Calm;

        /// <summary>For the picture: seconds since it began to grow up, alpha of a tick on; -1 before that; NaN in a match without the rule.</summary>
        public static double GrowingFor(World w, double alpha)
        {
            WakingDemoState s = w.Demo != null ? w.Demo.Waking : null;
            return s == null ? double.NaN : s.GrowsFrom < 0 ? -1 : Math.Max(0, w.Match.Time - s.GrowsFrom + alpha / w.Config.SimHz);
        }

        /// <summary>How firmly the grown one walks at this match time: 0 until its roar is over, 1 from the moment it can strike. NaN in a match without
        /// the rule. The picture's walk is made of this number, so what is seen is what can hit.</summary>
        public static double KaijuFirm(World w, double time)
        {
            WakingDemoState s = w.Demo != null ? w.Demo.Waking : null;
            if (s == null) return double.NaN;
            if (s.GrowsFrom < 0) return 0;
            WakingDemoConfig c = Cfg(w).Waking;
            double t = time - s.GrowsFrom - c.GrowSeconds;
            return t <= 0 ? 0 : t >= c.Unsure ? 1 : t / c.Unsure;
        }

        /// <summary>Kaiju.KaijuStep, every tick after the hatch, also while it is down: which time it is now.</summary>
        internal static void WakingClock(World w)
        {
            WakingDemoState s = w.Demo != null ? w.Demo.Waking : null;
            if (s == null) return;
            WakingDemoConfig c = Cfg(w).Waking;
            Kaiju k = w.Kaiju;
            double now = w.Match.Time;
            if (s.HatchedAt < 0) s.HatchedAt = now;
            bool down = k.KoIn > 0;
            if (down)
            {
                s.BusyUntil = now + c.AfterKo;
                if (s.GrowsFrom >= 0 && now < s.GrowsFrom + c.ChangesAt) s.GrowsFrom = -1;   // knocked out before it had changed: again, when it is up
            }
            else if (k.TelegraphIn > 0 || k.MeleeWindupIn > 0) s.BusyUntil = now + c.AfterBlow;
            double since = now - s.HatchedAt;
            bool due = s.GrowsFrom < 0 && since >= c.GrowsAt;
            if (due && !down && now >= s.BusyUntil) { s.GrowsFrom = now; due = false; }
            s.Calm = !down && (since < c.Seconds || due || (s.GrowsFrom >= 0 && KaijuFirm(w, now) < 1));
        }
    }

    public sealed partial class Kaiju
    {
        /// <summary>KaijuStep, once no blow of its own is in the air: true while it is calm, and then this is its whole tick.</summary>
        static bool Wakes(World w, double dt)
        {
            if (DemoHooks.KaijuAwake(w)) return false;
            Kaiju k = w.Kaiju;
            WakingDemoState s = w.Demo.Waking;
            WakingDemoConfig c = w.Config.Depth.Demo.Waking;
            k.TargetId = -1;
            double since = w.Match.Time - s.HatchedAt;
            double firm = since < c.Seconds ? 0 : DemoHooks.KaijuFirm(w, w.Match.Time);
            if (since < c.Seconds ? since < c.Stands : firm <= 0) return true;
            double gx = k.State == KaijuState.Neutral ? w.KaijuNav.HomeX : w.Map.Hill.X, gz = k.State == KaijuState.Neutral ? w.KaijuNav.HomeZ : w.Map.Hill.Z;
            double dx = gx - k.X, dz = gz - k.Z, stop = k.State == KaijuState.Neutral ? HomeStop : HillStop;
            if (dx * dx + dz * dz > stop * stop) WalkToward(w, gx, gz, dt * (c.Pace + (1 - c.Pace) * firm));
            return true;
        }
    }
}
