using CriticalMass.Runtime.Flow;
using CriticalMass.Sim.Core;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// Who has the hill, as the whole screen says it: the ring on the ground, the flag over it, the crown, the map, the line under the score and the goal line. One source,
    /// because they contradicted one another for two seconds at a time. A change is shown at once. Only when the hill flickers, three changes or more within FlipWindow, does
    /// the next one wait, for all of them together, until it has stood for SteadySeconds; and nothing untrue stands longer than UntrueSeconds. Pure.
    /// </summary>
    public sealed class HillCalm
    {
        public const double FlipWindow = 1, SteadySeconds = 0.35, UntrueSeconds = 1;

        double _now = double.NaN, _untrue, _last = double.NegativeInfinity, _second = double.NegativeInfinity, _third = double.NegativeInfinity;
        HillState _hill;
        int _blocks;

        public HillState Hill { get; private set; }
        /// <summary>The team whose own kaiju stops its points there, or -1 (Comeback.KaijuBlocking).</summary>
        public int Blocks { get; private set; } = -1;

        /// <summary>One look. now: real seconds of the match. plain: nothing waits (the match is over). A clock that stands, runs back or leaps is another match or a picture: then it is shown as it is.</summary>
        public void Step(HillState hill, int blocks, double now, bool plain = false)
        {
            bool same = hill == _hill && blocks == _blocks;
            if (now == _now && same) return;
            if (plain || !(now > _now && now - _now < 1)) { Start(hill, blocks, now); return; }
            _now = now;
            if (!same) { _hill = hill; _blocks = blocks; _third = _second; _second = _last; _last = now; }
            if (hill == Hill && blocks == Blocks) { _untrue = now; return; }
            if (now - _third < FlipWindow && now - _last < SteadySeconds && now - _untrue < UntrueSeconds) return;
            _untrue = now;
            Hill = hill;
            Blocks = blocks;
        }

        void Start(HillState hill, int blocks, double now)
        {
            _now = _untrue = now;
            _last = _second = _third = double.NegativeInfinity;
            Hill = _hill = hill;
            Blocks = _blocks = blocks;
        }
    }

    /// <summary>HillCalm for the match on the screen. Whoever asks first in a tick takes the look, and all others get the same answer.</summary>
    public static class HillSays
    {
        static World _w;
        static HillCalm _calm = new HillCalm();

        public static void Read(World w, out HillState hill, out int blocks)
        {
            if (w != _w) { _w = w; _calm = new HillCalm(); }
            _calm.Step(w.Match.HillState, Comeback.KaijuBlocking(w), MatchSpeed.ToReal(w.Match.Time), w.Match.Phase == MatchPhase.Ended);
            hill = _calm.Hill;
            blocks = _calm.Blocks;
        }

        public static HillState Hill(World w)
        {
            Read(w, out HillState hill, out _);
            return hill;
        }

        /// <summary>Whose colour the hill wears: of the side that gets points from it. In a sandbox match it is nobody's while a side's own kaiju stops its points,
        /// or the ring would promise what does not come.</summary>
        public static HillState Colour(World w)
        {
            Read(w, out HillState hill, out int blocks);
            return blocks >= 0 && DemoHooks.On(w) ? HillState.Neutral : hill;
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _w = null;
    }
}
