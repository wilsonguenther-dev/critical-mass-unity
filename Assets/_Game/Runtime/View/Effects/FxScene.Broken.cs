using System;
using UnityEngine;

namespace CriticalMass.Runtime.View.Effects
{
    /// <summary>
    /// What a stomp that throws breaks out of the ground (-stompThrow): flat, chipped pieces of the paving, turf and clods from grass, splinters from a bridge. They hop
    /// up as the ring passes, turn in the air, come down flat and sink into the ground. They share the pool of the thrown stones; nothing is allocated. The world's own
    /// rubble (RubblePool) is whole pieces of a wall, an object each, and lies for twenty seconds; of it these have the colours.
    /// </summary>
    public sealed partial class FxScene
    {
        /// <summary>Chunk.Type of such a piece, and Chunk.Mat of one with grass on it (only these are drawn with it).</summary>
        public const byte TypeBroken = 2, TurfPiece = 8;
        /// <summary>The longest side from and to (u): most are small, one in BrokenBigEvery is big. With the line round it none is longer than 0.35 or thicker than 0.12.</summary>
        public const float BrokenSmall = 0.11f, BrokenSmallTo = 0.19f, BrokenBig = 0.24f, BrokenBigTo = 0.32f, BrokenThin = 0.045f, BrokenThick = 0.094f;
        public const int BrokenBigEvery = 7;
        /// <summary>In the air from and to, all gone this long after the blow, and how long the sinking takes (s wall).</summary>
        public const double BrokenAir = 0.2, BrokenAirTo = 0.42, BrokenGone = 1.45, BrokenSinks = 0.35;
        /// <summary>It lies this far over the ground, so that no crack is drawn across it (u).</summary>
        const float BrokenRest = 0.03f;

        /// <summary>One piece at (x, z), after the blow at t by delay (s wall); away is the way out from the foot.</summary>
        void AddBroken(double t, double delay, double x, double z, float away, uint seed, uint k)
        {
            GroundStuff stuff = StuffAt(_map, x, z);
            bool big = k % BrokenBigEvery == 0;
            ref Chunk c = ref _chunks[_nc++ % MaxChunks];
            c.Born = t + S(delay);
            c.Life = S(BrokenGone - delay - 0.25 * R01(seed, k + 340));
            c.Type = TypeBroken;
            c.Mat = stuff == GroundStuff.Grass && R01(seed, k + 360) < 0.5f ? TurfPiece : ChunkOf(stuff);
            c.Seed = Hash(seed, k, 0x5Bu);
            c.Size = 0.5f * (big ? Mathf.Lerp(BrokenBig, BrokenBigTo, R01(seed, k + 380)) : Mathf.Lerp(BrokenSmall, BrokenSmallTo, R01(seed, k + 380)));
            c.High = 0.5f * Mathf.Lerp(BrokenThin, BrokenThick, (big ? 0.5f : 0f) + 0.5f * R01(seed, k + 400));
            float air = (float)S(BrokenAir + (BrokenAirTo - BrokenAir) * R01(seed, k + 420)), way = away + 1.2f * (R01(seed, k + 440) - 0.5f);
            float far = 0.12f + 0.5f * R01(seed, k + 460);   // u until it lands
            double dx = Math.Cos(way) * far, dz = Math.Sin(way) * far;
            double y0 = RestAt(x, z), y1 = RestAt(x + dx, z + dz);
            if (!IsGround(x + dx * 1.3, z + dz * 1.3) || !IsGround(x + dx, z + dz) || Math.Abs(y1 - y0) > CrackStep) { dx = dz = 0; y1 = y0; }   // never over an edge or into a wall
            float vy = ((float)(y1 - y0) + 0.5f * G * air * air) / air;
            c.P0 = W(x, y0 + c.High, z);
            c.V = W(dx / air, 0, dz / air) + Vector3.up * vy;
            c.TLand = air;
            c.GroundY = (float)y1;
            c.Land = 0;
            float turn = R01(seed, k + 480) * Mathf.PI * 2f;
            c.Axis = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
            c.Spin = (float)((6 + 9 * R01(seed, k + 500)) / S(1));
            c.Done = false;
        }

        double RestAt(double x, double z) => Ground(x, z) + DiscLift(x, z, 0) - SwingTelegraph.GroundLift + BrokenRest;

        /// <summary>It turns until it lies, and its turning ends flat; at the end it sinks by its own thickness and shrinks.</summary>
        void DrawBroken(in Chunk c, float age, FxMeshBuilder solid)
        {
            float fly = Mathf.Min(age, c.TLand), lain = age - fly;
            Vector3 p = c.P0 + c.V * fly + Vector3.down * (0.5f * G * fly * fly);
            p += new Vector3(c.V.x, 0f, c.V.z) * (0.3f * c.TLand * (1f - Mathf.Exp(-4f * lain / c.TLand)));   // a short slide
            float gone = Mathf.Clamp01(1f - (float)((c.Life - age) / S(BrokenSinks))), k = 1f - 0.6f * gone * gone;
            p.y -= gone * gone * (2f * c.High + 2f * BrokenRest);
            if (InWall(p)) return;
            Quaternion rot = Quaternion.AngleAxis(Mathf.Rad2Deg * c.Spin * (c.TLand - fly), c.Axis) * Quaternion.Euler(0f, 360f * R01(c.Seed, 3), 0f);
            BrokenColours(c.Mat, R01(c.Seed, 5), out Color32 top, out Color32 side, out Color32 under);
            solid.Slab(p, rot, c.Size * k, c.Mat == 1 ? 0.3f : 0.75f + 0.25f * R01(c.Seed, 7), c.High * k, c.Seed, StoneLine(PieceLine(p), c.High * k), top, side, under, Navy);
        }

        /// <summary>The paving as it lies there (the walls' stone has its colour, 182 165 131 on the screen), each piece a little different and none brighter than it.</summary>
        public static void BrokenColours(byte mat, float tone, out Color32 top, out Color32 side, out Color32 under)
        {
            if (mat == TurfPiece) { top = Mix(GrassMid, BushMid, tone, 1f); side = Mix(DirtMid, DirtDark, 0.35f, 1f); under = DirtDark; return; }
            ChunkColours(mat == 4 ? WallStone : mat, out Color32 l, out side, out under);
            top = Mix(l, side, 0.15f + 0.6f * tone, 1f);
            side = Mix(side, under, 0.35f, 1f);
        }
    }
}
