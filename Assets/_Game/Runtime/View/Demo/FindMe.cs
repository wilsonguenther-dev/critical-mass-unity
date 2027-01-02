using CriticalMass.Runtime.Game;
using CriticalMass.Sim.Core;
using CriticalMass.Runtime.Hud.Interact;
using UnityEngine;

namespace CriticalMass.Runtime.View.Demo
{
    /// <summary>
    /// The player stands out more while he is in a crowd, and only then: his ring and the YOU sign are larger, and the line round the fighters beside him is thicker. It waits for
    /// the owners' yes; a yes is one line: <see cref="Default"/> = true. View only. It grows and goes back slowly and never blinks.
    /// </summary>
    public static class FindMe
    {
        /// <summary>The owners' yes.</summary>
        public const bool Default = false;

        static bool? _on;
        public static bool On => _on ?? (_on = Default || FilmLooks.Asked(FilmLooks.Me)).Value;
        /// <summary>Tests and pictures.</summary>
        public static void Set(bool on) => _on = on;

        /// <summary>With him so many fighters make a crowd, this close to him (u). It is over when one of them is this much further off, so it does not come and go.</summary>
        public const int Crowd = 4;
        public const double Comes = 3.5, Goes = 4.5;
        /// <summary>Seconds until it is all there, and until it is gone.</summary>
        public const float In = 0.35f, Out = 0.8f;
        /// <summary>His ring is this much larger and its line with it; the sign over his head this large, where it is 0.8 in a match; the line round the others, px at 1080p (3 without).</summary>
        public const float RingGrows = 1.3f, SignAt = 1.15f, LinePx = 4.2f;

        /// <summary>He is in a crowd; was: he was a moment ago. Whom the fog hides does not count: he would give himself away. Pure.</summary>
        public static bool InACrowd(World w, int me, bool was)
        {
            if (w == null || me < 0 || me >= w.ActorCount || !w.Actors[me].Alive) return false;
            int n = 1;
            for (int i = 0; i < w.ActorCount && n < Crowd; i++) if (i != me && Beside(w, me, i, was ? Goes : Comes)) n++;
            return n >= Crowd;
        }

        static bool Beside(World w, int me, int i, double far)
        {
            if (!w.Actors[i].Alive || DemoHooks.Benched(w, i) || !MapRules.Visible(w, i, me)) return false;
            double dx = w.X[i] - w.X[me], dz = w.Z[i] - w.Z[me];
            return dx * dx + dz * dz <= far * far;
        }

        /// <summary>How much of it there is after dt seconds, 0 to 1. Pure.</summary>
        public static float Ease(float now, bool crowd, float dt) => Mathf.Clamp01(now + (crowd ? dt / In : -dt / Out));

        static World _w;
        static int _frame = -1;
        static bool _crowd;
        static float _share;

        /// <summary>How much of it there is in this frame; 0 without the switch.</summary>
        public static float Share(World w)
        {
            if (!On || w == null) return 0f;
            if (_frame == Time.frameCount && ReferenceEquals(w, _w)) return _share;
            if (!ReferenceEquals(w, _w)) { _share = 0f; _crowd = false; }
            _w = w;
            _frame = Time.frameCount;
            _crowd = InACrowd(w, LocalSeat.Actor, _crowd);
            return _share = Ease(_share, _crowd, Time.unscaledDeltaTime);
        }

        /// <summary>Does fighter i beside him wear the thicker line now?</summary>
        public static bool Lined(World w, int i) => i != LocalSeat.Actor && Share(w) > 0f && _crowd && Beside(w, LocalSeat.Actor, i, Goes);

        public static float Ring(float share) => Mathf.Lerp(1f, RingGrows, share);
        public static float Sign(float size, float share) => Mathf.Lerp(size, Mathf.Max(size, SignAt), share);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetForTests()
        {
            _on = null;
            _w = null;
            _frame = -1;
            _crowd = false;
            _share = 0f;
        }
    }
}
