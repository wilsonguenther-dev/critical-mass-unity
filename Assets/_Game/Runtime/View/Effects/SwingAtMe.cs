using System;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Effects
{
    /// <summary>
    /// The blow that is coming at me stands alone. In the demo a swing that will reach the local fighter is drawn orange and at full
    /// strength, and a line of the same colour goes round whoever swings it. A swing that will not (a friend's, an enemy's at somebody else)
    /// has no shape on the ground, and my own gives way while an orange one is up: each swing used to draw three pale lines (the edge
    /// of its reach on the ground, the growing edge inside it, and an arc at chest height), so three enemies and I made a knot of twelve.
    /// The look only: who is hit is the sim's. -paleSwings starts the game with the look from before, to compare.
    /// </summary>
    public static class SwingAtMe
    {
        public const string PaleFlag = "-paleSwings";
        /// <summary>Tests and pictures: on or off whatever the start line says.</summary>
        public static bool? Override;
        static bool _asked = true;
        public static bool On => HitFeelDemo.Active && (Override ?? _asked);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Override = null;
            _asked = !Array.Exists(Environment.GetCommandLineArgs(), a => string.Equals(a, PaleFlag, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>What an enemy's weapon arm keeps of its streak when his swing is not for me; a friend's the same.</summary>
        public const float OthersArm = 0.5f;
        /// <summary>Somebody else's miss: the pale streak it leaves, as a share of mine.</summary>
        public const float OthersWhiff = 0.15f;
        /// <summary>My own shape on the ground goes and comes back in this time (s).</summary>
        public const float OwnFade = 0.1f;
        /// <summary>The orange wedge's leading edge (u); the quiet one's is SwingTelegraph.LeadW.</summary>
        public const float LeadW = 0.16f;
        /// <summary>The light line on that edge (u). With the dark rim it shows the wedge to somebody who does not see the orange.</summary>
        public const float CoreW = 0.06f;
        /// <summary>The line round the one who swings at me: its colour and width (px), as wide as the line round my own fighter in third person.</summary>
        public static readonly Color LineColour = new Color(1f, 0.74f, 0.2f, 1f);
        public const float LinePx = 4.5f;
        /// <summary>What is left of my YOU sign in third person while a swing is aimed at me: he stands right behind it.</summary>
        public const float YouShare = 0.25f;

        /// <summary>The true shape of the swing i has begun: how far it reaches from his middle (u) and half its arc (radians).</summary>
        public static void Shape(World w, int i, out float reach, out float half)
        {
            if (B17.MovesRead.HeavySwing(w, i, out reach, out half)) return;
            reach = (float)HitFeelTuning.SimReach(w.Config, w.Actors[i].Cls);
            half = (float)HitFeelTuning.DrawnHalfArc(w.Config, w.Actors[i].Cls);
        }

        /// <summary>i is winding up a swing that reaches me where we both stand now. Pure on the world.</summary>
        public static bool Reaches(World w, int i, int me)
        {
            if (w == null || me < 0 || me >= w.ActorCount || i < 0 || i >= w.ActorCount || i == me) return false;
            Actor a = w.Actors[i], m = w.Actors[me];
            if (!a.Alive || !m.Alive || a.Team == m.Team || !a.SwingPending || a.SwingWindup <= 0 || a.SwingTick + a.SwingWindup <= w.Tick) return false;
            Shape(w, i, out float reach, out float half);
            double dx = w.X[me] - w.X[i], dz = w.Z[me] - w.Z[i];
            if (dx * dx + dz * dz > (double)reach * reach) return false;
            return Math.Abs(Math.IEEERemainder(Math.Atan2(dz, dx) - a.SwingFacing, Math.PI * 2)) <= half;
        }

        public static bool Any(World w, int me)
        {
            if (w == null) return false;
            for (int i = 0; i < w.ActorCount; i++) if (Reaches(w, i, me)) return true;
            return false;
        }

        /// <summary>How much of a swing's shape on the ground is drawn. own = what my own has left just now (1 with no orange one up).</summary>
        public static float GroundShare(bool on, bool atMe, bool mine, float own) => !on || atMe ? 1f : mine ? own : 0f;
    }
}
