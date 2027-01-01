using System;
using CriticalMass.Sim.Core;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>Why the line under the score says what it says. None: one team is alone there, or nobody, or both and nobody scores.</summary>
    public enum ChipWhy { None, More, Double, Blocked }

    /// <summary>What the line under the score says. Who: 0 nobody scores, 1 Azure, 2 Crimson, 3 both are there and nobody scores.</summary>
    public readonly struct ChipSay : IEquatable<ChipSay>
    {
        public readonly int Who;
        public readonly ChipWhy Why;
        public ChipSay(int who, ChipWhy why) { Who = who; Why = why; }
        public bool Equals(ChipSay o) => Who == o.Who && Why == o.Why;
        /// <summary>What the ring shows too: who is there, or that a kaiju stops the points. A line that says another one is untrue.</summary>
        public int Side => Why == ChipWhy.Blocked ? 4 : Who;
        /// <summary>The team that gets the points: 1 Azure, 2 Crimson, 0 nobody.</summary>
        public int Scores => Who == 3 ? 0 : Who;
    }

    /// <summary>
    /// The line under the score stands long enough to be read: in a fight on the hill it changed 44 times in 121 seconds, 17 of them within a second.
    /// What holds for HoldSeconds is only why a team scores (more heads, a Warrior, alone), and a new reason must itself have been so for SureSeconds. Who scores is never
    /// held here: the ring and the goal line say it as well, and the three would contradict one another. Its flicker is calmed for all of them together (HillCalm). Pure.
    /// </summary>
    public sealed class ChipHold
    {
        public const float HoldSeconds = 2f, SureSeconds = 0.25f;

        ChipSay _next;
        bool _any;
        float _age, _sure;

        /// <summary>What the line says now.</summary>
        public ChipSay Shown { get; private set; }

        WatchGap _gap;
        bool _late, _opens;

        /// <summary>One frame of a match. A new match, the first look after a pause, the hill that opens, the last seconds and the end do not wait.</summary>
        public ChipSay Step(World match, HudState s, float dt)
        {
            bool late = MatchScreenTwo.Late(s), opens = s.HillOpensIn > 0, turn = _gap.Lost(match) || late != _late || opens != _opens;
            _late = late;
            _opens = opens;
            return Step(MatchScreenTwo.Say(s), turn || opens || s.Ended || s.NoHill, dt);
        }

        /// <summary>One frame. now: what is so; atOnce: it must not wait (the hill opens, the last seconds begin, the match is over).</summary>
        public ChipSay Step(ChipSay now, bool atOnce, float dt)
        {
            _age += dt;
            if (!_any || atOnce || now.Side != Shown.Side) return Show(now);
            if (now.Equals(Shown)) { _sure = 0f; _next = now; return Shown; }
            _sure = now.Equals(_next) ? _sure + dt : 0f;
            _next = now;
            return _age >= HoldSeconds && _sure >= SureSeconds ? Show(now) : Shown;
        }

        ChipSay Show(ChipSay now)
        {
            if (!_any || !now.Equals(Shown)) _age = 0f;
            _any = true;
            _sure = 0f;
            _next = now;
            return Shown = now;
        }
    }
}
