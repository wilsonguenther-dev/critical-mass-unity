using System;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Core;

namespace CriticalMass.Runtime.Audio.Sound
{
    /// <summary>
    /// The mix of the egg's great moment, as plain functions of t = seconds from the break (negative = before it; NaN = no hatch
    /// near). Everything else makes room: the crowd and the score sink before the break, one held breath of near silence, then
    /// the crack, the roar and the landing alone, and only then the announcer.
    /// </summary>
    public static class HatchMix
    {
        /// <summary>The knocks start this long before a hatch nobody pressed for.</summary>
        public const float Knocks = 6f;
        /// <summary>The room starts sinking; the held breath; the roar; the feet land; the voice may speak; the crowd starts back.</summary>
        public static float Dip => Big ? -1.6f : -1.3f;
        public static float Breath => Big ? -0.5f : -0.15f;
        public static float Roar => Big ? (float)HatchStory.Roars : 0.35f;
        public static float Land => Big ? (float)HatchStory.Landed : 0.65f;
        public static float VoiceAt => Big ? 2.7f : 1.8f;
        public static float Back => Big ? 3.4f : 2.5f;
        public const float BackOver = 0.7f;
        static bool Big => HatchMoment.Now;
        /// <summary>No new spoken line inside this many seconds before the break, and one already running is gone by the breath.</summary>
        public const float VoiceStop = -2.5f, VoiceFade = 0.35f;
        public const float CrowdFloor = 0.35f, MusicFloor = 0.4f, BreathFloor = 0.05f;
        /// <summary>Berserk: every other world sound is out for this long from the roar.</summary>
        public const float WildGap = 0.3f;
        /// <summary>The hatch line is kept fresh this long while an earlier line's cooldown runs out.</summary>
        public const float VoiceKeep = 9f;

        /// <summary>
        /// How loud the hatch's own sounds are. At full level the shell, the roar and the sting came to -7 LUFS in a match of -18, flattened
        /// by the limiter. So together they are about -11: still 7 dB over the match around them, and under the limiter, where the roar
        /// lies on the sting too.
        /// </summary>
        public const float ShellLevel = 0.56f, LandLevel = 0.71f, RoarLevel = 0.5f, StingLevel = 0.6f;

        public static bool Active(double t) => t >= -Knocks && t < Back + BackOver;

        /// <summary>The level of the world's other sounds.</summary>
        public static float World(double t, bool berserk) =>
            berserk && t >= Roar && t < Roar + WildGap ? 0f : Sink(t, CrowdFloor);

        /// <summary>The level of the player's own sounds: they sink too, but less, so a fight stays readable.</summary>
        public static float Own(double t, bool berserk) => 1f - 0.6f * (1f - World(t, berserk));

        /// <summary>The level of the score (the hatch sting is outside it).</summary>
        public static float Music(double t) => Sink(t, MusicFloor);

        /// <summary>The berserk loop waits for the roar, then rises.</summary>
        public static float Loop(double t) => !(t < Back + BackOver) ? 1f : t < Roar + WildGap ? 0f : Clamp01((t - Roar - WildGap) / 0.8);

        /// <summary>No new spoken line now.</summary>
        public static bool VoiceWaits(double t) => t > VoiceStop && t < VoiceAt;

        /// <summary>The level of a line already being spoken.</summary>
        public static float Voice(double t) => VoiceWaits(t) ? 1f - Clamp01((t - (Breath - VoiceFade)) / VoiceFade) : 1f;

        /// <summary>Seconds to the next knock with this many seconds left: 0.9 s at six, 0.12 s at the end.</summary>
        public static float KnockGap(double left) => 0.12f + 0.78f * Clamp01(left / Knocks);

        static float Sink(double t, float floor)
        {
            if (!(t > Dip) || t >= Back + BackOver) return 1f;
            if (t < Breath - 0.15) return Lerp(1f, floor, (t - Dip) / (Breath - 0.15 - Dip));
            if (t < Breath) return Lerp(floor, BreathFloor, (t - Breath + 0.15) / 0.15);
            if (t < 0) return BreathFloor;
            if (t < 0.1) return Lerp(BreathFloor, floor, t / 0.1);
            return t < Back ? floor : Lerp(floor, 1f, (t - Back) / BackOver);
        }

        static float Clamp01(double v) => v > 0 ? v < 1 ? (float)v : 1f : 0f;
        static float Lerp(float a, float b, double u) => a + (b - a) * Clamp01(u);
    }

    /// <summary>Where the match stands against its hatch. Reads the World, writes nothing; the director, the score and the announcer
    /// all ask Shared, so they agree.</summary>
    public sealed class HatchClock
    {
        public static readonly HatchClock Shared = new HatchClock();

        World _w;
        int _lastTick, _breakTick = -1;
        bool _was;

        /// <summary>Seconds from the break, negative before it, NaN when no hatch is near.</summary>
        public double T { get; private set; } = double.NaN;
        /// <summary>It came out wild.</summary>
        public bool Berserk { get; private set; }

        /// <summary>buttonLeft: seconds until a pressed hatch (NaN = nobody pressed).</summary>
        public double Read(World w, double alpha, double buttonLeft)
        {
            if (w == null || w.Kaiju == null) { _w = null; return T = double.NaN; }
            HatchMoment.See(w);
            bool hatched = w.Match.Hatched && w.Kaiju.State != KaijuState.Egg;
            if (!ReferenceEquals(w, _w) || w.Tick < _lastTick) { _w = w; _was = hatched; _breakTick = -1; Berserk = false; }
            _lastTick = w.Tick;
            if (hatched && !_was) { _breakTick = w.Tick; Berserk = w.Kaiju.State == KaijuState.Berserk; }
            if (!hatched) _breakTick = -1;
            _was = hatched;
            if (_breakTick >= 0)
            {
                double since = (w.Tick - _breakTick + alpha) / w.Config.SimHz;
                return T = since < HatchMix.VoiceKeep ? since : double.NaN;
            }
            double left = double.PositiveInfinity;
            if (!hatched && w.Match.Phase == MatchPhase.Playing)
            {
                if (!DemoHooks.HoldKaiju(w)) left = w.Config.HatchSeconds - w.Match.Time;
                if (buttonLeft < left) left = buttonLeft;
            }
            return T = left <= HatchMix.Knocks ? -Math.Max(0.001, left) : double.NaN;
        }

        public static double Now(World w, double alpha) => Shared.Read(w, alpha, HatchShot.SecondsLeft);
    }
}
