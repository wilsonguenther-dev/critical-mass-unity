using UnityEngine;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// What is left of the grown kaiju where it stands between the third-person lens and the fighter. It never goes as a whole: a round window opens
    /// over him, its lines stay in it, and the rest is there. In a blow there is no window: then his shape shows through it (SeeThrough).
    /// The same sums as CMGrown in CMToonCommon.hlsl. Pure.
    /// </summary>
    public static class GrownWindow
    {
        /// <summary>The window at his distance (u round the middle of him), and what is left of it inside.</summary>
        public const float Radius = 1.05f, MiddleUp = 1.05f, Inside = 0.14f;
        /// <summary>How see-through the rest gets with the window fully open: an enemy's or a wild one stays as it is, our own gives way.</summary>
        public const float Enemy = 0f, Ours = 0.4f;
        /// <summary>Nothing of it right at the lens (u): gone up to the first, there from the second on.</summary>
        public const float LensGone = 0.35f, LensThere = 1f;

        public static float Rest(bool ours, float open) => (ours ? Ours : Enemy) * open;

        /// <summary>1 = as it is, 0 = gone, at the point p of it. rest: how see-through it is outside the window.</summary>
        public static float Left(Vector3 p, Vector3 lens, Vector3 him, float radius, float rest)
        {
            Vector3 to = him - lens, d = p - lens;
            float t = Vector3.Dot(d, to) / Mathf.Max(to.sqrMagnitude, 1e-4f), open = 0f;
            if (radius > 0.02f && t > 0f)
            {
                float off = (d - to * t).magnitude / Mathf.Max(t, 1e-3f);
                open = Mathf.Clamp01((1f - t) * to.magnitude / 0.3f) * (1f - Smooth(0.86f * radius, 0.94f * radius, off));
            }
            return Mathf.Lerp(1f - rest, Inside, open) * Smooth(LensGone, LensThere, d.magnitude);
        }

        static float Smooth(float a, float b, float v) { float t = Mathf.Clamp01((v - a) / (b - a)); return t * t * (3f - 2f * t); }
    }
}
