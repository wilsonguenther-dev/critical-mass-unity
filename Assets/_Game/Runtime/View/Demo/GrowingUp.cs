using System;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Demo
{
    /// <summary>
    /// How the young kaiju becomes the grown one while HatchMoment is on, view only. It stops and curls up, its crystals light up from the
    /// tail to the head, light breaks out between its plates, and in the brightest moment of that light the grown one lies there as it
    /// did: curled, as big, turned the same way. It is heavy and half asleep: it pushes itself up, puts one fist down wrong, the weight goes, it catches
    /// itself on the other, gets its fists and feet under it one after the other, lifts its head last, and roars (Anim/HeavyRise).
    /// <para>The rules know nothing of this: for them it has walked and struck since the hatch. So a blow comes first. While it strikes, the
    /// change waits (up to Patience); a blow that comes in the middle is shown in full; and when the rules walk on while it is curled, it
    /// stays behind by no more than MostBehind and catches up, at once when a blow is about to land.</para>
    /// Everything counts from the moment of the change: u below 0 before it, above 0 after it.
    /// </summary>
    public sealed class GrowingUp
    {
        /// <summary>The crystals start; it stands still; it is curled.</summary>
        public const double Charge = 1.3, StopsAt = -0.95, CurledAt = -0.6;
        /// <summary>It is on its feet; its roar clip starts; that roar is heard so long after; the light and the dust are over.</summary>
        public const double Up = 1.8, RoarAt = 1.8, RoarHeard = 1.0, Over = 4.35;
        /// <summary>Seconds it waits for a blow of its own to be over.</summary>
        public const double Patience = 3;
        /// <summary>Metres it may be behind the rules' place; how long it takes to catch up, calmly and for a blow.</summary>
        public const float MostBehind = 3.6f;
        public const double CatchUp = 1.8;
        public const int Crystals = 7;

        // ---------------------------------------------------------------- plain functions of u

        /// <summary>0..1: the light. It swells once, is full as the one body takes over from the other, and goes. flat: for who asked for no
        /// flashes, less than half of it and no peak.</summary>
        public static float Light(double u, bool flat)
        {
            if (!(u > -Charge) || u >= 1.2) return 0f;
            if (flat) return (float)(0.4 * Ease((u + Charge) / 1.1) * (1 - Ease(u / 1.2)));
            return u < 0.1 ? (float)(0.5 * Ease((u + Charge) / 1.1) + 0.5 * Ease((u + 0.2) / 0.2)) : (float)(1 - Ease((u - 0.1) / 1.1));
        }

        /// <summary>0..1: crystal i (0 the tip of the tail, the last one the head) has lit up.</summary>
        public static float Crystal(int i, double u) => (float)Clamp01((u + Charge - 0.13 * i) / 0.16);
        /// <summary>0..1: it flares as it comes on.</summary>
        public static float Flare(int i, double u)
        {
            double t = u + Charge - 0.13 * i;
            return t <= 0 ? 0f : (float)(Clamp01(t / 0.08) * (0.45 + 0.55 * Math.Exp(-5 * t)) * (1 - Ease((u - 0.2) / 0.7)));
        }

        /// <summary>0..1: how far it is curled up.</summary>
        public static float Curl(double u) => u >= 0 ? 0f : (float)Ease((u - StopsAt) / (CurledAt - StopsAt));

        /// <summary>1 flat on its chest .. 0 on its feet: it pushes up half the way, its weight goes as the fist slips, and then it gets there.</summary>
        public static float Low(double u)
        {
            if (!(u > 0.12)) return 1f;
            if (u < Anim.HeavyRise.Slips) return (float)(1 - 0.55 * Ease((u - 0.12) / 0.5));
            double slip = Clamp01((u - Anim.HeavyRise.Slips) / (Anim.HeavyRise.Caught - Anim.HeavyRise.Slips));
            return (float)((0.45 + 0.11 * slip * slip) * (1 - Ease((u - Anim.HeavyRise.Lifts) / 0.56)));
        }

        /// <summary>Its size from the young one's (share) to its own, 1, inside the light: nothing grows any more once its fists take the weight.</summary>
        public static float Size(double u, float young)
        {
            if (!(u > 0)) return young;
            return (float)(young + (1 - young) * Ease(u / 0.6));
        }

        static double Clamp01(double v) => v > 0 ? v < 1 ? v : 1 : 0;
        static double Ease(double v) { v = Clamp01(v); return v * v * (3 - 2 * v); }

        // ---------------------------------------------------------------- this match's

        double _hatch = double.NaN, _at = double.NaN;
        bool _known, _held, _let;
        Vector3 _pin, _behind, _drawn;
        float _letAt;

        /// <summary>Seconds from the change; NaN while none is near and for one that was missed.</summary>
        public double U { get; private set; } = double.NaN;
        public bool Grown { get; private set; }
        /// <summary>It is curled, or pushing itself up.</summary>
        public bool Held => _held;
        /// <summary>Where it is drawn, how fast that moves, and whether that is not the rules' place.</summary>
        public Vector3 At => _drawn;
        public double Speed { get; private set; }
        public bool Behind => _behind.sqrMagnitude > 1e-4f;
        /// <summary>The change happened in this frame.</summary>
        public bool Now { get; private set; }

        /// <summary>One picture. rules: where the rules have it; busy: it winds up, slams, or has just struck; hurry: HatchWalk.MustBeThere;
        /// down: it is knocked out or getting up. age: with the waking rule on, the seconds since the rules let it begin to grow up (below 0: not
        /// yet); the picture then keeps their time. NaN without that rule: the picture finds its own moment.</summary>
        public void Step(double hatchTime, double simTime, double dSim, Vector3 rules, bool busy, bool hurry, bool down, double age = double.NaN)
        {
            Now = false;
            if (!hatchTime.Equals(_hatch))
            {
                _hatch = hatchTime;
                _at = U = double.NaN;
                _known = Grown = _held = _let = false;
                _behind = Vector3.zero;
                _drawn = rules;
            }
            double since = simTime - hatchTime;
            bool ruled = !double.IsNaN(age);
            if (!_known)
            {
                _known = true;
                if (ruled ? age >= Charge : !(since < ArtMapping.HatchlingSeconds)) { Grown = true; _at = double.NegativeInfinity; }   // who joins later sees it grown
            }
            if (!Grown)
            {
                if (simTime < _at - Charge || down) _at = double.NaN;   // the clock went back; it was knocked out: later, when it is up
                if (ruled) _at = age >= 0 && !down ? simTime - age + Charge : double.NaN;
                else if (double.IsNaN(_at) && !down && since >= ArtMapping.HatchlingSeconds - Charge && (!busy || since >= ArtMapping.HatchlingSeconds - Charge + Patience)) _at = simTime + Charge;
                if (simTime >= _at) { Grown = Now = true; }
            }
            U = double.IsInfinity(_at) ? double.NaN : simTime - _at;
            if (U > Over) U = double.NaN;
            Place(rules, dSim, hurry || down);
        }

        void Place(Vector3 rules, double dSim, bool hurry)
        {
            bool near = U >= StopsAt && U < Up;
            if (!near) _let = false;
            if (hurry && near) _let = true;
            Vector3 was = _drawn;
            bool held = near && !_let;
            if (held)
            {
                if (!_held) _pin = rules - _behind;
                Vector3 d = _pin - rules;
                d.y = 0;
                if (d.magnitude > MostBehind) { held = false; _let = true; }
                _behind = rules - _pin;
                _behind.y = 0;
            }
            if (!held)
            {
                if (_held) _letAt = _behind.magnitude;
                float a = _behind.magnitude, rate = hurry ? Mathf.Max(_letAt, a) / (float)HatchWalk.HurrySeconds : Mathf.Max(1f, _letAt / (float)CatchUp);
                if (a > MostBehind * 2f) _behind = Vector3.zero;   // the rules put it somewhere else
                else _behind = Vector3.MoveTowards(_behind, Vector3.zero, rate * (float)dSim);
            }
            _held = held;
            _drawn = rules - _behind;
            if (dSim > 0)
            {
                Vector3 m = _drawn - was;
                Speed = Math.Sqrt(m.x * m.x + m.z * m.z) / dSim;
            }
        }

        // ---------------------------------------------------------------- what the light needs (one kaiju, one match)

        static World _in;
        static double _u = double.NaN;
        static Vector3 _mid;
        static float _wide;
        static readonly Vector3[] Spot = new Vector3[Crystals];
        static readonly string[] Bones = { "Tail6", "Tail4", "Tail2", "Hips", "Chest", "Neck", "Head" };

        /// <summary>The body as it was posed this frame: where its light comes from. wide: its size, 1 = the grown one.</summary>
        public static void Shines(World w, double u, ModelView m, float wide)
        {
            _in = double.IsNaN(u) ? null : w;
            _u = u;
            if (_in == null) return;
            _wide = wide;
            _mid = m.Transform.position + Vector3.up * (2.1f * wide);
            for (int i = 0; i < Spot.Length; i++)
            {
                Transform b = m.Bone(Bones[i]);
                Spot[i] = b != null ? b.position + Vector3.up * (0.9f * wide) : _mid;
            }
        }

        /// <summary>False when nothing grows up in this match now.</summary>
        public static bool Shining(World w, out double u, out Vector3 mid, out float wide)
        {
            u = _u; mid = _mid; wide = _wide;
            return w != null && ReferenceEquals(_in, w);
        }

        public static Vector3 CrystalAt(int i) => Spot[i];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetForTests() { _in = null; _u = double.NaN; }
    }
}
