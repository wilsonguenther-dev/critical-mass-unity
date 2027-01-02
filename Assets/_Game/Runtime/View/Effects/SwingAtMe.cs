using System;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Sim.Config;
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
        /// <summary>hunt 3 (U5): it does not bring back the old word placement (a word beside a tag keeps its side, WorldWords).</summary>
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
        /// <summary>The line round the one who swings at me: its colour and width (px), as wide as the line round my own fighter in third person.</summary>
        public static readonly Color LineColour = new Color(1f, 0.74f, 0.2f, 1f);
        /// <summary>hunt 3 (G3): with the colour-blind team setting on, Crimson is amber (#FFB000), next to the orange: the warning turns
        /// the dark vermilion #D55E00 (the wedge with a cream leading edge, SwingTelegraph.Warning), only under that setting.</summary>
        public static readonly Color32 ColourSafeWarn = new Color32(0xD5, 0x5E, 0x00, 255);
        /// <summary>The line's colour under the setting in force now.</summary>
        public static Color Line => CriticalMass.Runtime.Hud.Style.CMTokens.ColourBlindTeams ? (Color)ColourSafeWarn : LineColour;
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
            // hunt 3 (G5): a blow that cannot hurt him is not orange, by the sim's own checks: his protection just back on his pad
            // (Damage.Apply deals 0), a wall between (Combat.ResolveSwing, WallsBlockHits, SegmentClear), a bot in the passive window.
            if (m.SpawnProtect > 0) return false;
            if (DemoHooks.JustArrived(w, me)) return false;   // brought in this very tick in a sandbox match: Damage.Apply deals 0 (Damage.cs:98)
            if (!a.IsHuman && m.IsHuman && w.Match.Time < w.Config.Bots.PassiveSeconds) return false;
            if (Phys.On(w, w.Config.Physics.WallsBlockHits) && !CriticalMass.Sim.Grid.SegmentClear.Clear(w.Map, w.X[i], w.Z[i], w.X[me], w.Z[me])) return false;
            // hunt 3 (G1): the sim's own reach and arc, not the drawn ones: close in, its arc widens by asin(r / d) at his real distance
            SimShape(w, i, out double range, out double arcDeg);
            return SimArcHolds(range, arcDeg * 0.5 * Math.PI / 180, Phys.On(w, w.Config.Physics.ArcCoversBody), w.Config.Class(m.Cls).Radius,
                w.X[me] - w.X[i], w.Z[me] - w.Z[i], a.SwingFacing);
        }

        /// <summary>hunt 3 (G1): the reach (u, from the swinger's middle to the target's) and the arc (degrees) the sim's
        /// Combat.ResolveSwing uses for i's swing: a light weapon's row, else the class row; a heavy swing's own shape (MovesHooks, the
        /// same read the drawn heavy wedge makes). Read-only; a combo step changes the damage only.</summary>
        public static void SimShape(World w, int i, out double range, out double arcDeg)
        {
            ClassId cls = w.Actors[i].Cls;
            if (B17.MovesRead.HeavySwing(w, i, out _, out _))
            {
                MovesHooks.OffenceHeavyShape(w, cls, out range, out arcDeg);
                return;
            }
            LightWeapon lw = LightWeapons.Of(w, cls);
            range = lw != null ? lw.Range : w.Config.Class(cls).AttackRange;
            arcDeg = lw != null ? lw.ArcDeg : w.Config.Class(cls).AttackArcDeg;
        }

        /// <summary>hunt 3 (G1): Combat.ResolveSwing's reach and arc test, line for line (pure): within range + the target's radius r,
        /// and, unless on top of him, the angle off the facing inside the half arc, widened by Combat.WidenedCos when the arc covers the
        /// body (ArcCoversBody). dx, dz: from the swinger to the target.</summary>
        public static bool SimArcHolds(double range, double halfRad, bool body, double r, double dx, double dz, double facing)
        {
            double reach = range + r;
            double d2 = dx * dx + dz * dz;
            if (d2 > reach * reach) return false;
            if (d2 <= 1e-12) return true;
            double dot = (dx * JsMath.Cos(facing) + dz * JsMath.Sin(facing)) / Math.Sqrt(d2);
            return dot >= (body ? Combat.WidenedCos(halfRad, r, Math.Sqrt(d2)) : JsMath.Cos(halfRad)) - 1e-9;
        }

        /// <summary>demo/swing-at-me-3: half the angle (radians) of the wedge drawn at me, at this distance from his middle. Close in the sim takes
        /// me by my body, not by my middle, so a blow at his shoulder is a hit: there the wedge is as wide as the blow and a body more, so that I stand
        /// inside it and not on its edge. Toward the rim it is the plain wedge (least) again. View only: who is hit is Reaches' answer.</summary>
        public static float HalfAt(World w, int i, int me, float distance, float least, float rim)
        {
            if (!Phys.On(w, w.Config.Physics.ArcCoversBody)) return least;
            SimShape(w, i, out _, out double arcDeg);
            double r = w.Config.Class(w.Actors[me].Cls).Radius, body = distance <= r ? Math.PI * 0.5 : Math.Asin(r / distance);
            double near = Math.Min(1.0, Math.Max(0.0, (rim - distance) / (rim * (1.0 - FullTo))));
            return Mathf.Max(least, (float)Math.Min(Math.PI, arcDeg * 0.5 * Math.PI / 180 + body * (1.0 + near)));
        }
        /// <summary>Up to this share of the rim's distance the wedge has the whole body more.</summary>
        public const float FullTo = 0.6f;
        /// <summary>The orange wedge is laid in this many rings from his feet outward, each as wide as HalfAt says.</summary>
        public const int Rings = 10;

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
