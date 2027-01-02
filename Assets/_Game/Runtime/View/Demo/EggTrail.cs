using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Hud;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Demo
{
    /// <summary>
    /// The switch for the way to the egg, and its rules. On: whenever he carries biomass and the egg can still be won (it has not hatched and
    /// is not locked wild), the lime dots of the guide (GuideGroundView) lead from his feet along the way a fighter can walk to the egg, in
    /// every sandbox match and not only in the first minutes, until he has fed the egg twice in this sitting, so that they never become
    /// wallpaper; and the egg's mark at the edge of the screen stands beside the hill's from the first second the hill's does, not only
    /// while he carries something. The dots are then solid discs with the ink line of every other prop, so that lime reads on the lime of
    /// the grass too. Off: everything exactly as it was; no object is made and nothing is counted. View only: it reads the World and never
    /// writes it. It waits for a yes: <see cref="Default"/> = false. A game started with -eggTrail has it; tests, pictures and the Editor set
    /// <see cref="Override"/>.
    /// </summary>
    public static class EggTrail
    {
        /// <summary>The owners' yes.</summary>
        public const bool Default = false;
        public const string Flag = "-eggTrail";
        /// <summary>Tests, pictures and the Editor: on or off whatever the start line says. The dots read it when a match is made, the mark every frame.</summary>
        public static bool? Override;
        static bool _asked = Default;
        public static bool On => Override ?? _asked;

        /// <summary>After so many feeds of his own in a sitting the dots are not drawn any more: he knows the way.</summary>
        public const int Enough = 2;

        /// <summary>
        /// His feeds of the egg (biomass, held in or thrown in) since the game was started: kept in memory only, in this static, never in the
        /// saved profile; back to 0 when the game starts again (ResetStatics). Counted only while the switch is on.
        /// </summary>
        public static int FedThisSitting { get; private set; }

        public static void CountFeeds(int n)
        {
            if (n > 0) FedThisSitting = FedThisSitting > int.MaxValue - n ? int.MaxValue : FedThisSitting + n;
        }

        /// <summary>Tests: a new sitting.</summary>
        public static void ForgetSitting() => FedThisSitting = 0;

        /// <summary>Can the egg still be won: there is a kaiju in this match, it has not hatched, and it is not locked wild. Pure.</summary>
        public static bool EggOpen(bool noKaiju, bool hatched, bool wildLocked) => !noKaiju && !hatched && !wildLocked;

        /// <summary>Are the dots to the egg on the ground now? Pure.</summary>
        public static bool Shows(bool on, CarryKind carry, int amount, bool alive, bool hatched, bool wildLocked, int fed) =>
            on && alive && amount > 0 && carry == CarryKind.Biomass && EggOpen(false, hatched, wildLocked) && fed < Enough;

        /// <summary>Does the egg's mark stand at the edge whatever he carries? The hill's own mark is placed first, so where the two
        /// would meet the egg's moves along the edge, and where there is no room it is not shown (HudEdgeMarkers.Place). Pure.</summary>
        public static bool MarkStands(bool on, HudState s) =>
            on && s != null && EggOpen(s.NoKaiju, s.Hatched && s.Kaiju != KaijuState.Egg, s.BerserkLocked);

        /// <summary>Feeds of the egg by fighter me among the events from index from to the newest (never further back than the ring holds). Reads only.</summary>
        public static int FeedsSince(World w, int me, int from)
        {
            if (w == null || me < 0 || w.Events == null) return 0;
            int n = 0;
            for (int k = Math.Max(from, w.EventHead - World.EventCapacity); k < w.EventHead; k++)
            {
                SimEvent e = w.Events[k % World.EventCapacity];
                if (e != null && e.Type == SimEventType.DeliverBiomass && e.A == me && e.Value > 0) n++;
            }
            return n;
        }

        // ---- the dot's shape: a low disc with a hard edge, so the prop's ink line shows round it from above

        /// <summary>Corners of the disc; its radius and height before the dot's own size (the ring it replaces is FirstMinutes.RingRadius
        /// plus half its band wide, so a dot keeps its size: about 0.6 u across near his feet).</summary>
        public const int DiscCorners = 14;
        public const float DiscRadius = FirstMinutes.RingRadius + FirstMinutes.RingBand * 0.5f, DiscHigh = 0.22f;

        static Mesh _disc;

        /// <summary>Built once and shared by every dot.</summary>
        public static Mesh DotMesh()
        {
            if (_disc != null) return _disc;
            var v = new List<Vector3>();
            var t = new List<int>();
            Disc(v, t);
            _disc = new Mesh { name = "Egg Trail Dot" };
            _disc.SetVertices(v);
            _disc.SetTriangles(t, 0);
            _disc.RecalculateNormals();
            _disc.RecalculateBounds();
            return _disc;
        }

        /// <summary>The disc as points and triangles, clockwise from outside is the front; every face has its own points, so the edge stays hard. Pure.</summary>
        public static void Disc(List<Vector3> v, List<int> t)
        {
            var top = new Vector3[DiscCorners];
            for (int i = 0; i < DiscCorners; i++)
            {
                float a = -i * Mathf.PI * 2f / DiscCorners, b = -(i + 1) * Mathf.PI * 2f / DiscCorners;   // clockwise from above
                Vector3 P(float ang, float y) => new Vector3(Mathf.Cos(ang) * DiscRadius, y, Mathf.Sin(ang) * DiscRadius);
                int n = v.Count;
                v.Add(P(b, DiscHigh)); v.Add(P(a, DiscHigh)); v.Add(P(a, 0f)); v.Add(P(b, 0f));
                t.Add(n); t.Add(n + 1); t.Add(n + 2);
                t.Add(n); t.Add(n + 2); t.Add(n + 3);
                top[i] = P(a, DiscHigh);
            }
            int c = v.Count;
            v.AddRange(top);
            for (int i = 2; i < DiscCorners; i++) { t.Add(c); t.Add(c + i - 1); t.Add(c + i); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Override = null;
            FedThisSitting = 0;
            _asked = Default || Array.Exists(Environment.GetCommandLineArgs(), a => string.Equals(a, Flag, StringComparison.OrdinalIgnoreCase));
        }
    }
}
