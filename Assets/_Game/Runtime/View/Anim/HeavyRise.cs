using System;
using CriticalMass.Runtime.View.Art;
using UnityEngine;

namespace CriticalMass.Runtime.View.Anim
{
    /// <summary>
    /// How the grown kaiju gets up for the first time: heavy and half asleep. It lifts one fist and puts it down wrong, too far in; its weight goes that
    /// way; the other fist flies forward and catches it; then it gets both fists and both feet under it, one after the other, and lifts its head last.
    /// The clip gives the body's height (GrowingUp.Low). Here the body is moved over its limbs and each limb is bent back to its own
    /// place, so a fist or foot that stands on the ground does not move on it. u: seconds since it has its new body. View only, pure but for Apply.
    /// Tried on the model itself with Art/_source~/new_models/heavy_rise.py.
    /// </summary>
    public static class HeavyRise
    {
        /// <summary>The wrong fist is down and the weight goes; the other fist has caught it; it pushes itself up again.</summary>
        public const double Slips = 0.80, Caught = 0.98, Lifts = 1.14;

        /// <summary>Left, up, forward in the body's own size: left foot, right foot, left fist, right fist, lying on its chest and standing.</summary>
        static readonly Vector3[] Lying = { new Vector3(0.933f, 0.415f, -1.261f), new Vector3(-0.933f, 0.414f, -1.091f), new Vector3(1.916f, 0.524f, 0.965f), new Vector3(-1.916f, 0.524f, 0.795f) };
        static readonly Vector3[] Standing = { new Vector3(0.699f, 0.415f, -1.167f), new Vector3(-0.699f, 0.415f, -0.998f), new Vector3(1.682f, 0.524f, 0.684f), new Vector3(-1.682f, 0.524f, 0.515f) };
        static readonly Vector3 Wrong = new Vector3(-0.30f, 0f, 0.45f), Catch = new Vector3(0.42f, 0f, 0.72f);

        /// <summary>When each of them is in the air: the left fist goes wrong, the right one catches; left fist and right foot, right fist and left foot.</summary>
        public const double LeftFistWrong = 0.60, RightFistCatches = 0.84, LeftFistHome = 1.14, RightFootHome = 1.22, RightFistHome = 1.38, LeftFootHome = 1.48;
        const double FistSeconds = 0.20, CatchSeconds = Caught - RightFistCatches, FootSeconds = 0.16;

        /// <summary>Where limb i (left foot, right foot, left fist, right fist) is: on the ground, or in one of its steps.</summary>
        public static Vector3 Goal(int i, double u)
        {
            Vector3 a = Lying[i], b = Standing[i];
            if (i == 0) return Step(a, b, LeftFootHome, FootSeconds, u, 0.16f);
            if (i == 1) return Step(a, b, RightFootHome, FootSeconds, u, 0.16f);
            Vector3 middle = a + (i == 2 ? Wrong : Catch);
            if (i == 2) return u < LeftFistHome ? Step(a, middle, LeftFistWrong, FistSeconds, u, 0.55f) : Step(middle, b, LeftFistHome, FistSeconds, u, 0.45f);
            return u < RightFistHome ? Step(a, middle, RightFistCatches, CatchSeconds, u, 0.5f) : Step(middle, b, RightFistHome, FistSeconds, u, 0.4f);
        }

        static Vector3 Step(Vector3 from, Vector3 to, double at, double seconds, double u, float lift)
        {
            double t = Clamp01((u - at) / seconds);
            Vector3 p = from + (to - from) * (float)Ease(t);
            p.y += t > 0 && t < 1 ? lift * (float)Math.Sin(Math.PI * t) : 0f;
            return p;
        }

        /// <summary>0 level .. 1: how far its weight hangs over the fist that went wrong. Fast down, a little further as the other one takes it, slowly back.</summary>
        public static float Tip(double u)
        {
            if (!(u > Slips)) return 0f;
            double t = Clamp01((u - Slips) / (Caught - Slips));
            if (t < 1) return (float)(t * t);
            double c = Clamp01((u - Caught) / (Lifts - Caught));
            return (float)((1 + 0.12 * Math.Sin(Math.PI * c) - 0.15 * c) * (1 - Ease((u - Lifts) / 0.5)));
        }

        /// <summary>0 .. 1: how heavily its head hangs. It comes up last.</summary>
        public static float Droop(double u) => (float)(Ease(u / 0.3) * (1 - Ease((u - 1.40) / 0.4)));

        /// <summary>Fists that have come down on the ground so far: the wrong one, the one that catches it, and both again under it.</summary>
        public static int Thuds(double u) => u >= RightFistHome + FistSeconds ? 4 : u >= LeftFistHome + FistSeconds ? 3 : u >= Caught ? 2 : u >= Slips ? 1 : 0;

        /// <summary>After the clip is on the bones. share: how much of the rise is in the picture.</summary>
        public static void Apply(ModelView m, LimbPlanter limbs, double u, float share)
        {
            limbs.Keep();
            Quaternion front = limbs.Facing;
            Vector3 side = front * Vector3.right, ahead = front * Vector3.forward;
            float size = m.BaseScale.y > 0 ? m.Transform.localScale.y / m.BaseScale.y : 1f, tip = Tip(u) * share, droop = Droop(u) * share;
            Transform hips = m.Bone("Hips");
            if (hips != null) hips.position += front * new Vector3(-0.30f, -0.05f, 0.20f) * (tip * size);
            Turn(m.Bone("Chest"), ahead, 24f * tip);
            Turn(m.Bone("Chest"), side, 6f * tip);
            Turn(m.Bone("Neck"), side, 14f * droop);
            Turn(m.Bone("Head"), side, 20f * droop);
            Turn(m.Bone("Head"), ahead, 10f * tip);
            for (int i = 0; i < 4; i++) limbs.Reach(i, Goal(i, u), share);
        }

        static void Turn(Transform b, Vector3 axis, float deg)
        {
            if (b != null && Mathf.Abs(deg) > 1e-3f) b.rotation = Quaternion.AngleAxis(deg, axis) * b.rotation;
        }

        static double Clamp01(double v) => v > 0 ? v < 1 ? v : 1 : 0;
        static double Ease(double v) { v = Clamp01(v); return v * v * (3 - 2 * v); }
    }
}
