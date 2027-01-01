// Demo tools: the second half of a sandbox match. Off by default; while it is off this block is not in the config fingerprint and the kaiju
// belongs to the side that fed the egg more until the whistle. What the kaiju is worth and what these rules change: docs/demo/SECOND-HALF.md.
using System;
using CriticalMass.Sim.Config;

namespace CriticalMass.Sim.Config
{
    /// <summary>Whose a kaiju is when it gets up after a knock-out.</summary>
    public enum KaijuGetsUp { Same, Wild, OtherSide }

    /// <summary>The switch and its numbers (DemoConfig.SecondHalf).</summary>
    public sealed class SecondHalfDemoConfig
    {
        /// <summary>The side without the kaiju can take it out of the other side's hands.</summary>
        public bool On = false;
        /// <summary>Knocked out by the other side, it gets up as: still theirs, nobody's (it goes for both), or that side's.</summary>
        public KaijuGetsUp GetsUp = KaijuGetsUp.Wild;
        /// <summary>One that went wild this way goes for whoever is nearest; true: rather for the side that fed the egg more, as one that hatched wild does.</summary>
        public bool Grudge = false;
        /// <summary>Hit by this many of them within PhysicsConfig.KaijuHitMemorySeconds ...</summary>
        public int TogetherCount = 2;
        /// <summary>... every blow on a side's kaiju takes this many times as much off it.</summary>
        public double Together = 1;
        /// <summary>It is down for this long instead of KaijuConfig.KoSeconds.</summary>
        public double DownSeconds = 60;

        public bool AnyOn => On;

        public SecondHalfDemoConfig Clone() => (SecondHalfDemoConfig)MemberwiseClone();
    }
}

namespace CriticalMass.Sim.Core
{
    public static partial class DemoHooks
    {
        /// <summary>The rule is on in this match. Free play shows the kaiju the board gave, so it has no such rule.</summary>
        public static bool SecondHalf(World w) => w.Demo != null && Cfg(w).SecondHalf.On && !w.Demo.BoardOpened;

        /// <summary>Kaiju.DamageKaiju, once the blow counts: what it takes off a side's kaiju.</summary>
        public static double KaijuBlow(World w, double amount)
        {
            if (!SecondHalf(w) || SimEnumMap.TeamOf(w.Kaiju.State) == null) return amount;
            SecondHalfDemoConfig c = Cfg(w).SecondHalf;
            int hitters = 0;
            for (int i = 0; i < w.ActorCount; i++) if (w.KaijuNav.HitBy[i] > 0 && w.Actors[i].Alive) hitters++;
            return hitters >= c.TogetherCount ? amount * c.Together : amount;
        }

        /// <summary>Kaiju.SelectTarget: the side a wild one likes to go for, -1 none.</summary>
        internal static int WildGrudge(World w, int side) => SecondHalf(w) && !w.Match.BerserkLocked && !Cfg(w).SecondHalf.Grudge ? -1 : side;

        /// <summary>Kaiju.KaijuStep, as it gets up: whose it is now. Only the other side can knock out a side's kaiju.</summary>
        static KaijuState GetsUpAs(KaijuState was, KaijuGetsUp rule)
        {
            if (rule == KaijuGetsUp.Same || was != KaijuState.Azure && was != KaijuState.Crimson) return was;
            if (rule == KaijuGetsUp.Wild) return KaijuState.Berserk;
            return was == KaijuState.Azure ? KaijuState.Crimson : KaijuState.Azure;
        }

        public static void AtGetUp(World w)
        {
            if (SecondHalf(w)) w.Kaiju.State = GetsUpAs(w.Kaiju.State, Cfg(w).SecondHalf.GetsUp);
        }
    }
}
