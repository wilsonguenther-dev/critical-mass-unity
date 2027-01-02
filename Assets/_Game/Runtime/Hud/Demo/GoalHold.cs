using CriticalMass.Sim.Core;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// The goal line changed five times in five seconds at a bulb, because a fight on the far side of the island came and went. What has happened (he picked something up, stepped
    /// into the ring, the kaiju is near, the guide goes on, a fight begins) changes the line at once. What only wavers (a fight is over, the hill slips, a bulb is at hand, a
    /// friend is hurt) changes it when the line before has stood for HoldSeconds. Pure.
    /// </summary>
    public sealed class GoalHold
    {
        public const float HoldSeconds = 3f, LeastSeconds = 3f;
        public const string BiomassIs = "at biomass to pick it up";
        /// <summary>The line that says what biomass is stood about 1 s once, then "Go to the hill" took it (three classes). It stands LeastSeconds even when something
        /// happens; only a fight, the kaiju near, a knock-out or the egg that has opened (nothing left to carry it to) take it sooner. Pure.</summary>
        public static bool MustStand(string shown, float shownFor, HudState s) =>
            shown != null && shownFor < LeastSeconds && shown.IndexOf(BiomassIs, System.StringComparison.Ordinal) >= 0 && s.Alive && !s.Hatched && !s.InAFight && !s.KaijuNear;

        WatchGap _gap;
        long _facts;
        bool _fight;
        float _for;

        public string Shown { get; private set; }

        /// <summary>One frame. line: what is right now; what comes back is what stands on the screen.</summary>
        public string Step(World w, HudState s, GuideStep step, string line, float dt)
        {
            long facts = Facts(s, step);
            bool now = _gap.Lost(w) || Shown == null || facts != _facts || (s.InAFight && !_fight);
            _facts = facts;
            _fight = s.InAFight;
            _for += dt;
            if (line != Shown && MustStand(Shown, _for, s)) return Shown;
            if (line != Shown && (now || _for >= HoldSeconds)) _for = 0f;
            else if (line != Shown) return Shown;
            return Shown = line;
        }

        /// <summary>Everything that has happened, in one number: while it is the same, nothing has.</summary>
        static long Facts(HudState s, GuideStep step)
        {
            long f = (long)step;
            void Put(long v, int bits) => f = (f << bits) | (v & ((1L << bits) - 1));
            void Is(bool b) => Put(b ? 1 : 0, 1);
            Put((int)s.Cls, 3); Put((int)s.Team, 1); Put((int)s.Hill, 2); Put(s.KaijuBlocksHill + 1, 2); Put(s.HillOpensIn, 6); Put(s.Wins ? 1 + (int)s.ClockRemaining : 0, 10);
            Put((int)s.Kaiju, 2); Put((int)s.Loose, 2); Put((int)s.Carry, 2); Put(s.CarryAmount <= 0 ? 0 : s.CarryAmount < DemoHudWords.WorthTheWalk ? 1 : 2, 2);
            Is(s.HasPlayer); Is(s.Alive); Is(s.OffHill); Is(s.BesideHill); Is(s.OnPad); Is(s.KaijuNear); Is(s.WildOnHill); Is(s.KaijuDownFor > 0); Is(s.AtEgg); Is(s.NoBulb); Is(s.Hatched); Is(s.Ended);
            return f;
        }
    }
}
