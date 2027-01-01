using System.Collections.Generic;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.View.Effects;
using UnityEngine;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// A kaiju between the third-person lens and the fighter, or so near the lens that it fills the picture, goes see-through as a whole, as the egg
    /// does (StoneGhost): the young one that walks about, and the hatched one. Only the third-person view asks for it: never the view from above,
    /// never while the hatch is shown. GroundView says how much, the model wears it (ModelView.SeeThrough). Its shadow stays. View only.
    /// </summary>
    public static class BodyGhost
    {
        public const int Young = 0, Hatched = 1;
        /// <summary>Between the pieces that go (PieceGhost) and see-through stone.</summary>
        public const int Queue = 3890;
        /// <summary>The lens this near its side (u) is in it: its crystals stand out further than its body.</summary>
        public const double LensIn = 0.6;

        static readonly int BodyId = Shader.PropertyToID("_CMGhostBody");
        static readonly float[] Amount = new float[2], Held = new float[2];
        static readonly Vector2[] Facing = { Vector2.right, Vector2.right };
        static readonly Dictionary<Material, Material[]>[] Sets = { new Dictionary<Material, Material[]>(), new Dictionary<Material, Material[]>() };

        public static float AmountOf(int who) => Amount[who];
        /// <summary>What its model wears now: the shader's _Ghost, 0 = as it is.</summary>
        public static int ModeOf(int who) => Amount[who] > 0f ? 5 + who : 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() { Sets[0].Clear(); Sets[1].Clear(); Off(); }

        /// <summary>Does it stand in the way? Between the lens and his chest or head, round the lens itself, or before him and filling the picture
        /// (gone: it is see-through already and comes back a little later). One that he faces never goes. Pure.</summary>
        public static bool Hides(double lx, double ly, double lz, double px, double py, double pz, in SeeThroughCylinder c, double vfov, double aspect, bool gone)
        {
            double dx = c.X - lx, dz = c.Z - lz, sx = px - lx, sz = pz - lz, far = System.Math.Sqrt(sx * sx + sz * sz);
            double reach = c.R + LensIn + (gone ? 0.3 : 0.0);
            if (dx * dx + dz * dz < reach * reach && ly > c.Y0 - LensIn && ly < c.Y1 + LensIn) return true;
            if (far < 1e-3 || (dx * sx + dz * sz) / far > far - (gone ? 0.0 : 0.3)) return false;   // its middle is behind him
            return GroundCollision.Crosses(lx, ly, lz, px, py + 1.0, pz, 0.0, c) || GroundCollision.Crosses(lx, ly, lz, px, py + 1.8, pz, 0.0, c)
                   || GroundCollision.ViewShare(lx, ly, lz, px, py + 1.8, pz, c, vfov, aspect) > (gone ? GroundView.CrownClears : GroundView.CrownFills);
        }

        /// <summary>The shape of each, in parts of its height, measured on the two models: how far forward and to the side of its middle, radius, top.
        /// Chest, head, two arms, hips, tail, end of the tail: the tail of the young one ends 3 u behind its middle.</summary>
        static readonly (double Fwd, double Side, double R, double Top)[][] Parts =
        {
            new[] { (.12, 0, .36, .84), (.42, 0, .16, .82), (.12, .40, .16, .68), (.12, -.40, .16, .68), (-.24, 0, .29, .66), (-.50, 0, .15, .67), (-.74, 0, .14, .56) },
            new[] { (.06, 0, .36, .84), (.33, 0, .15, .82), (.06, .38, .16, .72), (.06, -.38, .16, .72), (-.22, 0, .24, .71), (-.38, 0, .16, .58), (-.54, 0, .12, .43) },
        };
        /// <summary>The points of him that are looked at (height over his feet, to the side, u).</summary>
        static readonly (double Up, double Side)[] Him = { (0.5, 0), (0.8, 0.3), (0.8, -0.3), (1.2, 0), (1.8, 0) };

        /// <summary>Does any part of it, an arm or the tail as well, lie between the lens and him? Hides knows only the round middle: a young one that
        /// stood across the picture hid him with its tail and stayed solid. (x, y, z) = its feet, (fx, fz) = where it looks, h = its height;
        /// a part further off than he is hides nothing. Pure.</summary>
        public static bool Covers(int who, double lx, double ly, double lz, double px, double py, double pz, double x, double y, double z, double fx, double fz, double h, bool gone)
        {
            double sx = px - lx, sz = pz - lz, far = System.Math.Sqrt(sx * sx + sz * sz), more = gone ? 0.15 : 0.0;
            if (far < 1e-3) return false;
            sx /= far;
            sz /= far;
            foreach ((double fwd, double side, double r, double top) in Parts[who])
            {
                double cx = x + (fx * fwd - fz * side) * h, cz = z + (fz * fwd + fx * side) * h;
                if ((cx - lx) * sx + (cz - lz) * sz > far + 0.3 + more) continue;
                var part = new SeeThroughCylinder { X = cx, Z = cz, R = r * h + more, Y0 = y, Y1 = y + top * h + more };
                foreach ((double up, double to) in Him)
                    if (GroundCollision.Crosses(lx, ly, lz, px - sz * to, py + up, pz + sx * to, 0.0, part)) return true;
            }
            return false;
        }

        /// <summary>Where its model looks as it is drawn (sim x, z); the views of the two say it.</summary>
        public static Vector2 Looks(int who) => Facing[who];
        public static void Turned(int who, Quaternion world)
        {
            Vector3 f = world * Vector3.forward;
            Facing[who] = new Vector2(f.x, -f.z).normalized;   // world z = -sim z
        }

        /// <summary>Once a frame from the third-person view.</summary>
        public static void Want(int who, bool hides, float dt)
        {
            Amount[who] = StoneGhost.Ease(Amount[who], ref Held[who], hides, dt, FeelGate.ReduceMotion);
            Shader.SetGlobalVector(BodyId, new Vector4(Amount[0], Amount[1], 0f, 0f));
        }

        /// <summary>At once: another view, another picture.</summary>
        public static void Off()
        {
            for (int i = 0; i < 2; i++) Amount[i] = Held[i] = 0f;
            Shader.SetGlobalVector(BodyId, Vector4.zero);
        }

        /// <summary>What a part of the model wears in place of its own materials: its depth, then its colours, blended.</summary>
        public static Material[] SetOf(Material[] own, int mode)
        {
            var s = new Material[own.Length == 1 ? 2 : own.Length];
            for (int i = 0; i < own.Length; i++)
            {
                if (own[i] == null || !own[i].HasProperty("_Ghost")) return own;
                Dictionary<Material, Material[]> sets = Sets[mode - 5];
                if (!sets.TryGetValue(own[i], out Material[] two) || two[0] == null)
                {
                    sets[own[i]] = two = new[] { new Material(own[i]), new Material(own[i]) };
                    PieceGhost.Pair(two[0], two[1], mode, Queue);
                }
                if (own.Length == 1) return new[] { two[0], two[1] };
                s[i] = two[1];   // several kinds of matter: no room for the depth
            }
            return s;
        }
    }
}
