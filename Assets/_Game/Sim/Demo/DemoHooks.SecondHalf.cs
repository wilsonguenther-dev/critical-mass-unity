// Demo tools: the second half of a sandbox match. Off by default; while it is off this block is not in the config fingerprint and the kaiju
// belongs to the side that fed the egg more until the whistle. What the kaiju is worth and what this rule changes: docs/demo/SECOND-HALF.md.
using System;
using CriticalMass.Sim.Config;

namespace CriticalMass.Sim.Config
{
    /// <summary>The switch and its number (DemoConfig.SecondHalf).</summary>
    public sealed class SecondHalfDemoConfig
    {
        /// <summary>A side's kaiju that the other side knocks out gets up wild: then nobody has it.</summary>
        public bool On = false;
        /// <summary>Every blow takes this share of its damage off a side's kaiju, so losing it is not a matter of a moment.</summary>
        public double Takes = 0.5;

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

        static bool OfASide(World w) => w.Kaiju.State == KaijuState.Azure || w.Kaiju.State == KaijuState.Crimson;

        /// <summary>Kaiju.DamageKaiju, once the blow counts: what it takes off the kaiju.</summary>
        public static double KaijuBlow(World w, double amount) => SecondHalf(w) && OfASide(w) ? amount * Cfg(w).SecondHalf.Takes : amount;

        /// <summary>Kaiju.KaijuStep, as it gets up. Only the other side can knock out a side's kaiju.</summary>
        internal static void AtGetUp(World w)
        {
            if (SecondHalf(w) && OfASide(w)) w.Kaiju.State = KaijuState.Berserk;
        }

        /// <summary>Kaiju.SelectTarget: the side a wild one likes to go for, -1 none. One that was knocked wild goes for whoever is nearest.</summary>
        internal static int WildGrudge(World w, int side) => SecondHalf(w) && !w.Match.BerserkLocked ? -1 : side;
    }
}
