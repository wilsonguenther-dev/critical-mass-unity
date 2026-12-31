using System;

namespace CriticalMass.Runtime.Audio.Sound
{
    /// <summary>
    /// What the painted kaiju says between his big moments, and when: the baby peeps, the grown one yawns and mumbles while he
    /// wakes up, hums when he is awake, and whispers to himself when corruption has him. It plays nothing itself: KaijuAnimator
    /// asks once a frame and plays the cue it names. Plain numbers, no engine calls, no garbage.
    /// </summary>
    public sealed class KaijuVoice
    {
        public const string Roar = "kaiju_roar", RoarWild = "kaiju_roar_wild", BabyRoar = "baby_roar", Peep = "baby_peep",
            Wake = "kaiju_wake", Groggy = "kaiju_groggy", Mutter = "kaiju_mutter", Murmur = "kaiju_murmur";

        /// <summary>Seconds after the hatch when the baby peeps (its roar is at HatchMix.Roar).</summary>
        static readonly double[] Peeps = { 1.7, 3.4, 5.2, 7.0 };
        /// <summary>The yawn, this long after the grown one first stands there; the mumbles after it; the hum and the whisper when awake.</summary>
        public const double YawnAt = 0.4, MumbleGap = 2.6, HumGap = 7, HumMore = 5, WhisperGap = 5, WhisperMore = 3;
        /// <summary>From this much corruption in his moves on he whispers instead of humming.</summary>
        public const double Doubts = 0.35;
        /// <summary>He says nothing until this long after he was busy (a roar, a blow, a knock-out).</summary>
        const double Quiet = 1.2;

        double _last = double.NaN, _next, _since;
        bool _grown, _yawned;
        uint _said;

        public void Reset() { _last = double.NaN; _grown = _yawned = false; _said = 0; }

        /// <summary>The roar of this body. The corrupted one is the same throat, doubled.</summary>
        public static string RoarOf(bool baby, bool wild) => wild ? RoarWild : baby ? BabyRoar : Roar;

        /// <summary>The cue to play now, or null. t: match seconds; sinceHatch: for the baby; awake and doubt: 0 to 1, for the grown
        /// one; busy: a big sound of his own is on, or he is down.</summary>
        public string Step(double t, bool baby, double sinceHatch, double awake, double doubt, bool busy)
        {
            if (t < _last) Reset();
            _last = t;
            if (baby)
            {
                _grown = _yawned = false;
                double was = _since;
                _since = sinceHatch;
                if (busy || was > sinceHatch) return null;
                foreach (double at in Peeps) if (was < at && sinceHatch >= at && sinceHatch < at + 0.5) return Peep;
                return null;
            }
            if (!_grown) { _grown = true; _next = t + YawnAt; }
            if (busy) { _next = Math.Max(_next, t + Quiet); return null; }
            if (t < _next) return null;
            _said++;
            float u = SoundSynth.Unit(0x51A7u + _said, 3);
            if (awake < 1)
            {
                _next = t + MumbleGap;
                if (_yawned) return Groggy;
                _yawned = true;
                return Wake;
            }
            bool doubts = doubt >= Doubts;
            _next = t + (doubts ? WhisperGap + WhisperMore * u : HumGap + HumMore * u);
            return doubts ? Murmur : Mutter;
        }
    }

    /// <summary>Stones grinding while a body of rock turns: one grind for every so many degrees, louder the faster he turns. Pure.</summary>
    public struct TurnGrind
    {
        /// <summary>Degrees of turning that make one grind, the least time between two, and how slow a turn makes none (degrees a second).</summary>
        public const double Each = 35, Gap = 0.4, Slowest = 12;
        double _turned, _wait;

        /// <summary>turned: degrees in the last dt seconds. True = play one now, at this gain.</summary>
        public bool Step(double turned, double dt, out float gain)
        {
            gain = 0f;
            if (!(dt > 0)) return false;
            turned = Math.Abs(turned);
            double speed = turned / dt;
            _wait -= dt;
            if (speed < Slowest) { _turned = Math.Max(0, _turned - Each * dt); return false; }
            // The first bit of a turn is heard at once: it starts half way.
            if (_turned <= 0) _turned = Each * 0.5;
            _turned += turned;
            if (_turned < Each || _wait > 0) return false;
            _turned = 1e-3;
            _wait = Gap;
            gain = (float)(0.45 + 0.55 * Math.Min(1, speed / 180));
            return true;
        }
    }

    /// <summary>How a kaiju's size (0 to 1, 1 = grown) is heard in his feet and his joints: bigger is louder and lower.</summary>
    public static class RockWeight
    {
        public static float Gain(float size) => 0.12f + 0.88f * size;
        public static float Rate(float size) => 1f + 0.95f * (1f - size);
    }
}
