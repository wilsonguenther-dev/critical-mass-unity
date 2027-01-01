using System;
using CriticalMass.Runtime.Camera;
using UnityEngine;

namespace CriticalMass.Runtime.View.Demo
{
    /// <summary>
    /// The picture of HATCH NOW holds two: the kaiju and the player's own fighter, who can be hit in it. The middle of the picture goes from the
    /// kaiju toward him only as far as he needs to be clear of every box of the screen. Pure; places are Unity world places on the ground.
    /// </summary>
    public static class HatchFrame
    {
        /// <summary>Where his feet may be, shares of the screen from its left and its lower edge. The small map, the health box, the presenter's panel and
        /// the line of news are outside of it, also in their largest size, and his body and his tag have room over it.</summary>
        public const float Left = 0.30f, Right = 0.68f, Low = 0.35f, High = 0.60f;
        /// <summary>The kaiju is still in the picture with its feet here; it is tall, so they may stand on the lower edge.</summary>
        public const float Side = 0.12f, Foot = 0f, Top = 0.84f;
        /// <summary>How fast the picture follows (1/s); who is this far away is let go (m).</summary>
        public const float Follow = 6f, LetGo = 30f;

        /// <summary>Where a place is on the screen, 0..1 from the lower left, when the match camera looks from this side at a point that is d away from it.</summary>
        public static Vector2 Seen(Vector3 d, float yaw, float aspect)
        {
            double y = yaw * Math.PI / 180, p = GameplayCamera.PitchDeg * Math.PI / 180, t = Math.Tan(GameplayCamera.FovDeg * Math.PI / 360);
            double right = d.x * Math.Cos(y) - d.z * Math.Sin(y), far = d.x * Math.Sin(y) + d.z * Math.Cos(y);
            double depth = Math.Max(1, GameplayCamera.Distance + far * Math.Cos(p) - d.y * Math.Sin(p)), up = far * Math.Sin(p) + d.y * Math.Cos(p);
            return new Vector2((float)(0.5 + 0.5 * right / (depth * t * aspect)), (float)(0.5 + 0.5 * up / (depth * t)));
        }

        public static bool Clear(Vector2 at) => at.x >= Left && at.x <= Right && at.y >= Low && at.y <= High;

        static Vector3 Between(Vector3 it, Vector3 him, float share) => it + (him - it) * share;

        /// <summary>The least share of the way from the kaiju to him at which he is clear of the boxes (0: he is so already).</summary>
        public static float Share(Vector3 it, Vector3 him, float yaw, float aspect)
        {
            if (Clear(Seen(him - it, yaw, aspect))) return 0f;
            float no = 0f, yes = 1f;
            for (int i = 0; i < 12; i++)
            {
                float mid = (no + yes) * 0.5f;
                if (Clear(Seen(him - Between(it, him, mid), yaw, aspect))) yes = mid; else no = mid;
            }
            return yes;
        }

        /// <summary>He belongs in this picture: from the moment both have room in it until he is far away. was: he did in the last one.</summary>
        public static bool Keeps(bool was, Vector3 it, Vector3 him, float share, float yaw, float aspect)
        {
            if (was) { Vector3 d = him - it; return d.x * d.x + d.z * d.z < LetGo * LetGo; }
            Vector2 k = Seen(it - Between(it, him, share), yaw, aspect);
            return k.x >= Side && k.x <= 1f - Side && k.y >= Foot && k.y <= Top;
        }
    }
}
