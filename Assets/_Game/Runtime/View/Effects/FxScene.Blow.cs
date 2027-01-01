using UnityEngine;

namespace CriticalMass.Runtime.View.Effects
{
    /// <summary>
    /// HitLooks2: a hit that shows which way it went, and the slam of the viewer's own kaiju.
    /// </summary>
    public sealed partial class FxScene
    {
        /// <summary>Burst kinds of a blow. Their Tan is the blow's direction.</summary>
        public const byte BlowLight = 6, BlowHeavy = 7;
        /// <summary>The splash, on each side of the blow's line: the angle of each streak off it (degrees), its length and its width (shares
        /// of the burst's size). Nothing lies on the line itself, where the victim stands.</summary>
        static readonly float[] BlowDeg = { 40f, 66f, 98f, 130f }, BlowLong = { 1.3f, 0.95f, 0.6f, 0.4f }, BlowWide = { 0.1f, 0.09f, 0.08f, 0.07f };
        /// <summary>A critical hit's splash is no larger than this (u), or it hides the fighter.</summary>
        public const float BlowMost = 1.5f;
        const float BlowInk = 0.035f, BlowRoot = 0.16f;

        /// <summary>Which way a blow goes, for a burst.</summary>
        static Vector3 BlowWay(double dirX, double dirZ)
        {
            Vector3 d = W(dirX, 0, dirZ);
            return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.right;
        }

        /// <summary>
        /// Streaks that open like a V from the point of contact the way the blow goes, longest beside its line, and for the first half a
        /// bright flat star across it. They run out and let go of the middle; with reduced motion they stand and fade. At most 36 triangles.
        /// </summary>
        static void DrawBlow(FxMeshBuilder air, Vector3 p, Vector3 way, Vector3 side, float size, bool heavy, float t, float fade, bool calm)
        {
            float u = calm ? 1f : 1f - Mathf.Clamp01(t / 0.3f), run = calm ? 1f : 1f - u * u * u * 0.7f, gone = calm ? 0f : Mathf.Clamp01((t - 0.3f) / 0.7f);
            int n = heavy ? 4 : 3;
            for (int pass = 0; pass < 2; pass++)
            {
                float ink = pass == 0 ? BlowInk : 0f;
                Color32 col = pass == 0 ? A(Navy, fade) : A(SparkWhite, fade);
                for (int k = 0; k < n; k++)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float a = BlowDeg[k] * Mathf.Deg2Rad, cos = Mathf.Cos(a), sin = Mathf.Sin(a) * s;
                        float tip = size * BlowLong[k] * run, root = Mathf.Lerp(size * BlowRoot, tip, gone * 0.7f);
                        Streak(air, p, way * cos + side * sin, side * cos - way * sin, root, tip, size * BlowWide[k] * (1f - 0.5f * gone), ink, col);
                    }
                float flat = size * 0.42f * (1f - Mathf.Clamp01(t / 0.5f));
                if (flat > 0.02f) Streak(air, p, side, way, -flat, flat, flat * 0.34f, ink, pass == 0 ? col : A(SparkMid, fade), 0.5f);
            }
        }

        /// <summary>A kite along d from a to b, widest (w to each side along x) at a share of the way.</summary>
        static void Streak(FxMeshBuilder m, Vector3 p, Vector3 d, Vector3 x, float a, float b, float w, float ink, Color32 col, float widest = 0.3f)
        {
            if (!m.Room(4, 6)) return;
            Vector3 mid = p + d * Mathf.Lerp(a, b, widest);
            int v = m.V(p + d * (a - ink), col);
            m.V(mid + x * (w + ink), col);
            m.V(p + d * (b + ink * 2f), col);
            m.V(mid - x * (w + ink), col);
            m.T(v, v + 1, v + 2);
            m.T(v, v + 2, v + 3);
        }

        public const int SpareDashes = 16;

        /// <summary>
        /// The slam of a kaiju who fights for the viewer: the same circle, thin and broken, in his side's colour. The dashes light up one
        /// after the other as the blow comes near. Nothing is filled and nothing pulses. 192 triangles; the warning has 448.
        /// </summary>
        static void DrawSlamThatSpares(FxMeshBuilder ground, Vector3 c, float r, float p, Color32 side)
        {
            for (int k = 0; k < SpareDashes; k++)
            {
                float a = k * Mathf.PI * 2f / SpareDashes, b = a + Mathf.PI * 2f / SpareDashes * 0.45f;
                bool lit = (k + 1f) / SpareDashes <= p;
                ground.Ring(c, Vector3.right, Vector3.forward, r - 0.14f, r + 0.03f, a - 0.006f, b + 0.006f, 3, A(Navy, lit ? 0.7f : 0.35f));
                ground.Ring(c, Vector3.right, Vector3.forward, r - 0.11f, r, a, b, 3, A(side, lit ? 0.95f : 0.45f));
            }
        }
    }
}
