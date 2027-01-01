using System.Collections.Generic;
using UnityEngine;

namespace CriticalMass.Runtime.View.Atmosphere
{
    /// <summary>
    /// Where the world beyond the map stands (Backdrop2), in Unity world space: fixed tables and an own seed, the same in every match.
    /// Bearings are degrees from east toward north, distances from the middle of the map. Everything lies outside the map; what the match
    /// camera can see (about 16 u past an edge) is in <see cref="Close"/> and lower than the ground people stand on.
    /// </summary>
    public static class Backdrop2Layout
    {
        public const uint Seed = 0xBD02u;
        /// <summary>Nothing of <see cref="Far"/> comes nearer to the map than this, u: the match camera never frames it.</summary>
        public const float FarFrom = 24f;

        public static readonly Color Window = BeyondMesh.Hex("#FFD79A", 1f), Brook = BeyondMesh.Hex("#A9C4D6"), Quartz = BeyondMesh.Hex("#EDE3C4", 1f),
            Cliff = BeyondMesh.Hex("#C0AC8C", BackdropShapes.Raw), Deep = BeyondMesh.Hex("#A08C78", BackdropShapes.Raw), Deepest = BeyondMesh.Hex("#7E7272", BackdropShapes.Raw),
            Basalt = BeyondMesh.Hex("#8E8284"), BasaltTop = BeyondMesh.Hex("#AEA3A0"),
            Meadow = BeyondMesh.Hex("#A6C65C"), MeadowDark = BeyondMesh.Hex("#78A04A"), Dry = BeyondMesh.Hex("#B4B57A"), DryDark = BeyondMesh.Hex("#8C9058"),
            Crown = BeyondMesh.Hex("#7FA659"), CrownDark = BeyondMesh.Hex("#5B8548"), Autumn = BeyondMesh.Hex("#C7A45E"), AutumnDark = BeyondMesh.Hex("#A07F48"),
            OldStone = BeyondMesh.Hex("#BDB39C"), OldStoneTop = BeyondMesh.Hex("#D3CAB3"), Slate = BeyondMesh.Hex("#8A90A0"), Clay = BeyondMesh.Hex("#AD8F78"),
            Plaster = BeyondMesh.Hex("#D2C9B5"), PlasterWarm = BeyondMesh.Hex("#C2B4A2");

        static float R(ref uint s) => WorldBeyondLayout.R(ref s);

        // ------------------------------------------------------------------------------------------- just past the edge

        /// <summary>The land just past the edge: seen from above at the rim of the picture, and from the ground over the edge. It is drawn by
        /// World Beyond in its own paint and line. The feet of its falls are added to fallFeet when given (the mist stands there).</summary>
        public static List<BeyondFeature> Close(BeyondMesh m, int level, int mapW, int mapH, List<Vector3> fallFeet = null)
        {
            Backdrop2.Tier b = Backdrop2.For(level);
            var f = new List<BeyondFeature>();
            float W = mapW, H = mapH;
            int ball = b.Low ? 0 : 1, balls = b.Low ? 1 : 3;
            m.Band = 0f; m.Team = 0f;
            void Land(string name, Vector3 c, float r, float depth, uint seed, float squash = 1f, bool dry = false)
            {
                BackdropShapes.Isle(m, c, r, depth, b.Spokes, b.Rings, seed, squash, dry ? Dry : Meadow, dry ? DryDark : MeadowDark);
                f.Add(new BeyondFeature { Name = name, Centre = c, Radius = r * 1.05f, Band = 0 });
            }
            void Tree(Vector3 c, float r, float bearing, float from, float h, uint seed, bool autumn = false) =>
                BackdropShapes.Tree(m, BackdropShapes.On(c, r, 1f, bearing, from), h, balls, ball, seed, autumn ? Autumn : Crown, autumn ? AutumnDark : CrownDark);

            // North-west: the old watch tower, its top gone, and what fell from it.
            var tower = new Vector3(-3.2f, -5f, 2.9f);
            Land("watch tower", tower, 3.5f, 7f, 11);
            m.Tower(tower + new Vector3(0.5f, 0.1f, 0.4f), 1.2f, 4.6f, b.Low ? 6 : 8, 12u, BeyondMesh.WallStone, BeyondMesh.WallCap, null, true, BeyondMesh.Window, false);
            BackdropShapes.Stone(m, tower + new Vector3(-1.7f, 0f, -1.1f), 24f, 1.1f, 0.6f, 0.8f, OldStone, OldStoneTop, 10f);
            BackdropShapes.Stone(m, tower + new Vector3(1.5f, 0f, -1.9f), -35f, 0.8f, 0.5f, 0.6f, OldStone, OldStoneTop, -8f);
            // North: the spring.
            var spring = new Vector3(W * 0.5f - 13f, -4.4f, 8.8f);
            Land("spring", spring, 3.7f, 7f, 21);
            Vector3 lip = spring + new Vector3(0.5f, -0.05f, -3.5f);
            BackdropShapes.Stone(m, spring + new Vector3(0.3f, 0.02f, -1.9f), 0f, 1.5f, 0.16f, 3.1f, BeyondMesh.Water, BeyondMesh.Water);
            m.Fall(lip, new Vector3(0.1f, 0f, -1f), Vector3.right, 1.3f, -10.6f, b.Low ? 4 : 8);
            if (fallFeet != null) fallFeet.Add(new Vector3(lip.x + 0.2f, -10.2f, lip.z - 1.6f));
            Tree(spring, 3.7f, 1.9f, 0.55f, 2.3f, 22);
            if (!b.Low) Tree(spring, 3.7f, 0.5f, 0.58f, 1.7f, 23);
            // South-west: the stones somebody set up long ago, pale crystal grown at their feet.
            var stones = new Vector3(-8f, -3.6f, -H * 0.72f);
            Land("standing stones", stones, 3.5f, 6.5f, 31);
            for (int k = 0; k < 5; k++)
            {
                float a = k * 1.257f + 0.4f;
                BackdropShapes.Column(m, BackdropShapes.On(stones, 3.5f, 1f, a, 0.52f) + Vector3.down * 0.1f, 0.34f, k == 3 ? 0.8f : 1.9f + 0.35f * (k % 3), 5, 32u + (uint)k, OldStone, OldStoneTop);
                if (k % 2 == 0) m.Spike(BackdropShapes.On(stones, 3.5f, 1f, a + 0.35f, 0.46f), new Vector3(Mathf.Cos(a) * 0.4f, 1f, Mathf.Sin(a) * 0.4f), 0.75f, 0.13f, Quartz);
            }
            // West and north-east: the first roofs of each side's own country. Plain colours: a roof out here says nothing about a match.
            var west = new Vector3(-10f, -4f, -H * 0.5f + 11f);
            Land("western farm", west, 5.2f, 9f, 41, 0.85f);
            BackdropShapes.House(m, west + new Vector3(-0.8f, 0.2f, 1.2f), 70f, 1.9f, 1.5f, 2.6f, Plaster, Slate);
            BackdropShapes.House(m, west + new Vector3(1.9f, 0.15f, -1.4f), -15f, 1.5f, 1.2f, 2.0f, Plaster, Slate);
            Tree(west, 4.6f, 3.6f, 0.60f, 2.8f, 42);
            if (!b.Low) { Tree(west, 4.6f, 5.0f, 0.62f, 2.1f, 43); Tree(west, 4.6f, 1.6f, 0.66f, 2.0f, 44); }
            var east = new Vector3(W - 8f, -3.8f, 12.8f);
            Land("eastern terraces", east, 5.6f, 9f, 51, 0.85f, true);
            for (int k = 0; k < (b.Low ? 3 : 6); k++)
                BackdropShapes.Column(m, east + new Vector3(-2.6f + (k % 3) * 1.15f, 0f, 1.1f + (k / 3) * 1.05f), 0.66f, 3.4f - 0.7f * (k % 3) - 0.5f * (k / 3), 6, 52u + (uint)k, Basalt, BasaltTop);
            BackdropShapes.House(m, east + new Vector3(1.5f, 0.15f, -1.0f), 25f, 1.8f, 1.4f, 2.4f, PlasterWarm, Clay);
            Tree(east, 5.0f, 0.5f, 0.62f, 2.4f, 58, true);
            if (!b.Low) Tree(east, 5.0f, 4.2f, 0.60f, 1.9f, 59, true);
            // North-middle: an arch of the old people, half of it down.
            var arch = new Vector3(W * 0.5f + 4.5f, -4.6f, 12.6f);
            Land("fallen arch", arch, 4.8f, 8f, 61);
            OldArch(m, arch + new Vector3(-0.4f, 0.1f, 0.3f), new Vector3(1f, 0f, -0.25f).normalized, 1.5f, 2.2f, 0.42f, b.Low ? 4 : 7, 0.66f);
            BackdropShapes.Stone(m, arch + new Vector3(2.6f, 0.05f, -1.3f), 50f, 0.9f, 0.6f, 0.7f, OldStone, OldStoneTop, 14f);
            Tree(arch, 4.8f, 2.5f, 0.60f, 2.3f, 62);

            // Small pieces that broke off, and three broad islands low in the haze at the open corners.
            Vector4[] bits =   // share of the map (x, sim z), height, radius
            {
                new Vector4(-0.09f, 0.62f, -5.2f, 2.9f), new Vector4(0.22f, -0.08f, -3.2f, 2.1f), new Vector4(0.74f, -0.10f, -2.9f, 2.3f), new Vector4(1.06f, 0.14f, -3.1f, 2.5f),
                new Vector4(1.10f, 0.70f, -5.4f, 3.2f), new Vector4(-0.07f, 0.90f, -3.3f, 2.2f), new Vector4(0.36f, -0.22f, -5.8f, 3.0f), new Vector4(1.05f, 0.44f, -3.6f, 1.9f),
            };
            for (int k = 0; k < bits.Length && (!b.Low || k < 4); k++)
            {
                Vector4 a = bits[k];
                float x = a.x * W, z = -a.y * H, r = a.w;
                if (x < 0f) x -= r + 2f; else if (x > W) x += r + 2f;
                if (z > 0f) z += r + 2f; else if (z < -H) z -= r + 2f;
                var c = new Vector3(x, a.z, z);
                Land("islet", c, r, r * (1.5f + 0.2f * (k % 3)), 100u + (uint)k);
                if (k % 2 == 0) Tree(c, r, k * 1.7f, 0.30f, 1.5f + 0.25f * (k % 3), 110u + (uint)k);
                else BackdropShapes.Column(m, BackdropShapes.On(c, r, 1f, k, 0.35f), 0.28f, 0.9f, 5, 120u + (uint)k, OldStone, OldStoneTop);
            }
            m.Band = 0.45f;
            Vector4[] broad = { new Vector4(-3.8f, -H - 3.8f, 8f, -8.0f), new Vector4(W + 3.4f, -H - 3.4f, 7f, -8.8f), new Vector4(W + 3.8f, 3.8f, 7.5f, -8.3f) };
            for (int k = 0; k < broad.Length; k++)
            {
                Vector4 a = broad[k];
                // Out past the corner by more than its own rim.
                var c = new Vector3(a.x < 0f ? a.x - a.z * 0.5f : a.x + a.z * 0.5f, a.w, a.y > 0f ? a.y + a.z * 0.5f : a.y - a.z * 0.5f);
                Land("broad island", c, a.z * 0.92f, 9f, 900u + (uint)k, 0.85f);
                for (int t = 0; t < (b.Low ? 2 : 4); t++) Tree(c, a.z * 0.85f, t * 1.9f + k, 0.30f + 0.1f * t, 2.4f + 0.4f * (t % 3), 910u + (uint)(k * 8 + t));
            }
            m.Band = 0f;
            return f;
        }

        // ------------------------------------------------------------------------------------------- the horizon

        /// <summary>Everything a camera on the ground sees behind the map: one mesh, its own shader. Returns what stands where.</summary>
        public static List<BeyondFeature> Far(BeyondMesh m, int level, int mapW, int mapH)
        {
            Backdrop2.Tier b = Backdrop2.For(level);
            var f = new List<BeyondFeature>();
            float W = mapW, H = mapH;
            var mid = new Vector3(W * 0.5f, 0f, -H * 0.5f);
            Vector3 At(float bearing, float dist, float y)
            {
                float a = bearing * Mathf.Deg2Rad;
                return mid + new Vector3(Mathf.Cos(a) * dist * 1.12f, y, Mathf.Sin(a) * dist);   // the map is wider than deep
            }
            void Note(string name, Vector3 c, float r, int band) => f.Add(new BeyondFeature { Name = name, Centre = c, Radius = r * 1.05f, Band = band });
            m.Team = 0f;

            // One landmark for each side of the sky: whoever looks up knows which way they face.
            m.Band = Backdrop2.AirFirst;
            Ring(m, b, At(92f, 124f, -1f), mid); Note("the great ring", At(92f, 124f, -1f), 19f, 0);
            Bowl(m, b, At(268f, 122f, -1f), mid); Note("the running bowl", At(268f, 122f, -1f), 16f, 0);
            WestTown(m, b, At(178f, 126f, 1f)); Note("the western town", At(178f, 126f, 1f), 18f, 0);
            EastTown(m, b, At(2f, 126f, 1f)); Note("the eastern town", At(2f, 126f, 1f), 18f, 0);

            // Bearing, distance, height of the grass, radius; what stands on it: 0 trees, 1 a fall, 2 stones, 3 a peak, 4 an arch.
            Plain(m, b, f, First, b.First, 1, Backdrop2.AirFirst, At);
            m.Band = Backdrop2.AirSecond;
            WaterBridge(m, b, At(228f, 205f, 9f), mid); Note("the broken water bridge", At(228f, 205f, 9f), 34f, 1);
            Plain(m, b, f, Second, b.Second, 2, Backdrop2.AirSecond, At);
            Plain(m, b, f, Third, b.Third, 3, Backdrop2.AirThird, At);

            // Clouds, from the sea up. They go round the middle of the map, so they never come over it, and never all at one pace.
            uint s = Seed;
            for (int k = 0; k < b.Swells; k++)
            {
                float a = (k + 0.7f * R(ref s)) * 360f / b.Swells, wide = 34f + 40f * R(ref s), d = 105f + wide * 0.5f + 190f * (k % 3) / 3f + 40f * R(ref s);
                Cloud(m, At(a, d, -12.6f), mid, wide, 7f + 6f * R(ref s), 2 + b.Round, b.Round, 300u + (uint)k, 0.0011f + 0.0004f * (k % 3), Mathf.Lerp(0.18f, 0.55f, (d - 120f) / 220f));
            }
            for (int k = 0; k < b.Drifts; k++)
            {
                float a = (k + 0.8f * R(ref s)) * 360f / b.Drifts + 20f, d = 165f + 150f * R(ref s), wide = 32f + 44f * R(ref s);
                Cloud(m, At(a, d, 20f + d * (0.05f + 0.16f * R(ref s))), mid, wide, wide * (0.24f + 0.10f * R(ref s)), b.Low ? 3 : 6, b.Round, 400u + (uint)k, 0.0022f + 0.0006f * (k % 2), Mathf.Lerp(0.20f, 0.48f, (d - 165f) / 150f));
            }
            for (int k = 0; k < b.Banks; k++)
            {
                float a = (k + 0.6f * R(ref s)) * 360f / b.Banks, wide = 130f + 90f * R(ref s);
                Cloud(m, At(a, 375f, -20f), mid, wide, 38f + 44f * R(ref s), b.Low ? 4 : 7, 1, 500u + (uint)k, 0.0007f, Backdrop2.AirBanks);
            }
            m.Band = 0.45f;
            for (int k = 0; k * 5 < b.Birds; k++)
                BackdropShapes.Birds(m, mid + new Vector3(k == 0 ? 90f : -120f, 30f + 9f * k, k == 0 ? 150f : -140f), 55f + 10f * k, 5, k == 0 ? 0.050f : -0.042f, 600u + (uint)k);
            m.Band = 0f;
            BackdropShapes.Dome(m, b.Low ? 16 : 24);
            return f;
        }

        static readonly float[][] First =
        {
            new[] { 47f, 118f, -4f, 12f, 3f }, new[] { 137f, 122f, 1f, 12f, 1f }, new[] { 318f, 118f, 0f, 12f, 1f }, new[] { 212f, 124f, -5f, 13f, 2f },
            new[] { 66f, 142f, 7f, 8f, 0f }, new[] { 292f, 145f, 6f, 9f, 4f }, new[] { 158f, 150f, -5f, 11f, 0f }, new[] { 24f, 150f, 9f, 8f, 0f },
        };

        static readonly float[][] Second =
        {
            new[] { 34f, 205f, 6f, 21f, 3f }, new[] { 110f, 200f, 2f, 22f, 1f }, new[] { 152f, 215f, 17f, 18f, 2f }, new[] { 196f, 212f, 4f, 22f, 3f }, new[] { 306f, 210f, 9f, 21f, 1f },
            new[] { 75f, 222f, 20f, 15f, 0f }, new[] { 343f, 200f, 1f, 19f, 2f }, new[] { 255f, 224f, 21f, 15f, 0f }, new[] { 12f, 228f, 24f, 14f, 3f }, new[] { 282f, 200f, 0f, 18f, 4f },
        };

        static readonly float[][] Third =
        {
            new[] { 20f, 325f, 10f, 44f, 3f }, new[] { 84f, 335f, 4f, 50f, 3f }, new[] { 145f, 330f, 24f, 36f, 3f }, new[] { 187f, 340f, 6f, 46f, 3f }, new[] { 246f, 335f, 26f, 34f, 3f }, new[] { 301f, 330f, 5f, 48f, 3f },
            new[] { 56f, 350f, 36f, 26f, 0f }, new[] { 118f, 345f, 2f, 36f, 4f }, new[] { 168f, 350f, 40f, 24f, 0f }, new[] { 221f, 350f, 3f, 42f, 3f }, new[] { 274f, 345f, 42f, 24f, 0f }, new[] { 332f, 350f, 22f, 32f, 3f }, new[] { 354f, 345f, 2f, 36f, 2f },
        };

        static void Plain(BeyondMesh m, in Backdrop2.Tier b, List<BeyondFeature> f, float[][] table, int count, int depth, float air, System.Func<float, float, float, Vector3> at)
        {
            m.Band = air;
            for (int k = 0; k < count && k < table.Length; k++)
            {
                float[] q = table[k];
                Vector3 c = at(q[0], q[1], q[2]);
                float r = q[3], squash = 0.84f + 0.05f * (k % 4);
                uint seed = (uint)(depth * 1000 + k);
                bool dry = k % 4 == 3;
                int spokes = Mathf.Max(8, b.Spokes - (depth == 3 ? 2 : 0));
                BackdropShapes.Isle(m, c, r, r * (1.05f + 0.16f * (k % 3)), spokes, b.Rings, seed, squash, dry ? Dry : Meadow, dry ? DryDark : MeadowDark);
                f.Add(new BeyondFeature { Name = "island", Centre = c, Radius = r * 1.1f, Band = depth - 1 });
                int trees = depth == 3 ? b.Trees / 2 : b.Trees;
                bool plain = b.Low || depth == 3;   // the far trees are one plain ball
                switch ((int)q[4])
                {
                    case 1:
                        // Toward the map, or nobody would see it.
                        Vector3 way = new Vector3(56f, 0f, -36f) - c; way.y = 0f; way.Normalize();
                        var side = new Vector3(-way.z, 0f, way.x);
                        m.Fall(c + way * (r * 0.90f) + Vector3.down * 0.1f, way, side, r * 0.24f, Backdrop2.SeaY - 1f, b.Low ? 4 : 8);
                        BackdropShapes.Stone(m, c + way * (r * 0.55f) + Vector3.up * (r * 0.012f), Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, r * 0.24f, r * 0.03f, r * 0.72f, Brook, Brook);
                        Grove(m, c, r, squash, trees, seed, dry, plain, way);
                        break;
                    case 2:
                        for (int j = 0; j < 5; j++)
                            BackdropShapes.Column(m, BackdropShapes.On(c, r, squash, j * 1.05f + k, 0.42f), r * 0.075f, r * (j == 2 ? 0.20f : 0.46f + 0.10f * (j % 3)), 5, seed + (uint)j, OldStone, OldStoneTop);
                        Grove(m, c, r, squash, trees / 2, seed, dry, plain, default);
                        break;
                    case 3:
                        Peak(m, BackdropShapes.On(c, r, squash, k * 2f, 0.16f) + Vector3.down * r * 0.05f, r * 0.56f, r * (0.44f + 0.12f * (k % 3)), b.Low ? 6 : 9, seed, dry ? Dry : Meadow);
                        Peak(m, BackdropShapes.On(c, r, squash, k * 2f + 2.6f, 0.42f) + Vector3.down * r * 0.05f, r * 0.34f, r * 0.30f, b.Low ? 5 : 7, seed + 7u, dry ? Dry : Meadow);
                        Grove(m, c, r, squash, trees / 2, seed, dry, plain, default);
                        break;
                    case 4:
                        Vector3 to = new Vector3(56f, 0f, -36f) - c; to.y = 0f; to.Normalize();
                        OldArch(m, c + Vector3.up * (r * 0.03f), new Vector3(-to.z, 0f, to.x), r * 0.34f, r * 0.42f, r * 0.095f, b.Low ? 5 : 8, 1f);
                        Grove(m, c, r, squash, trees / 2, seed, dry, plain, to);
                        break;
                    default:
                        Grove(m, c, r, squash, trees + 1, seed, dry, plain, default);
                        break;
                }
            }
        }

        static void Cloud(BeyondMesh m, Vector3 foot, Vector3 mid, float wide, float high, int lumps, int round, uint seed, float turn, float air)
        {
            m.Band = air;
            Vector3 d = foot - mid; d.y = 0f;
            BackdropShapes.CloudBody(m, foot, new Vector3(-d.z, 0f, d.x), wide, high, lumps, round, seed, turn);
        }

        // ------------------------------------------------------------------------------------------- what stands on the land

        /// <summary>Trees in one or two loose groups, none in 'free' (the way a fall runs).</summary>
        static void Grove(BeyondMesh m, Vector3 top, float r, float squash, int count, uint seed, bool dry, bool low, Vector3 free)
        {
            uint s = seed * 7919u | 1u;
            float heart = R(ref s) * 6.28f;
            for (int k = 0; k < count; k++)
            {
                float a = heart + (k % 2 == 0 ? 0f : 2.7f) + (R(ref s) - 0.5f) * 1.5f, from = 0.34f + 0.40f * R(ref s);
                if (free != default && Mathf.Cos(a) * free.x + Mathf.Sin(a) * free.z > 0.75f) a += 1.6f;
                bool autumn = dry && k % 2 == 0;
                BackdropShapes.Tree(m, BackdropShapes.On(top, r * 0.9f, squash, a, from), r * (0.24f + 0.13f * R(ref s)), low ? 1 : 2, low ? 0 : 1, seed * 31u + (uint)k, autumn ? Autumn : Crown, autumn ? AutumnDark : CrownDark);
            }
        }

        /// <summary>A broad hill: grass on its foot, rock above, a blunt top a little off its middle.</summary>
        static void Peak(BeyondMesh m, Vector3 foot, float r, float h, int n, uint seed, Color grass)
        {
            uint s = seed * 2654435761u | 1u;
            float[] up = { 0f, 0.42f, 0.80f }, wide = { 1f, 0.72f, 0.40f };
            var g = new Vector3[3, n];
            var lean = new Vector3(R(ref s) - 0.5f, 0f, R(ref s) - 0.5f) * r * 0.6f;
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < n; j++)
                {
                    float a = (j + 0.35f * (i % 2)) * Mathf.PI * 2f / n, w = r * wide[i] * (0.78f + 0.44f * R(ref s));
                    g[i, j] = foot + lean * up[i] + new Vector3(Mathf.Cos(a) * w, h * up[i] * (0.84f + 0.32f * R(ref s)), Mathf.Sin(a) * w);
                }
            Vector3 tip = foot + lean + Vector3.up * h, inside = foot + Vector3.up * h * 0.2f;
            for (int j = 0; j < n; j++)
            {
                int k = (j + 1) % n;
                for (int i = 0; i < 2; i++)
                {
                    Color c = i == 0 ? Color.Lerp(grass, Cliff, 0.15f + 0.35f * R(ref s)) : Color.Lerp(Deep, Cliff, 0.4f + 0.5f * R(ref s));
                    BackdropShapes.Facet(m, g[i, j], g[i, k], g[i + 1, k], c, inside);
                    BackdropShapes.Facet(m, g[i, j], g[i + 1, k], g[i + 1, j], Color.Lerp(c, Deep, 0.12f), inside);
                }
                BackdropShapes.Facet(m, g[2, j], g[2, k], tip, OldStoneTop, inside);
            }
        }

        /// <summary>An arch of set stones between two posts. half: half its opening, post: height of a post; done: how much of the curve still stands.</summary>
        static void OldArch(BeyondMesh m, Vector3 foot, Vector3 along, float half, float post, float thick, int stones, float done)
        {
            Vector3 up = Vector3.up, deep = Vector3.Cross(along, up);
            float mid = half + thick;
            foreach (float sd in new[] { -1f, 1f })
            {
                float h = sd > 0f && done < 1f ? post * 0.62f : post;
                BackdropShapes.Block(m, foot + along * (sd * mid) + up * (h * 0.5f), along * thick, up * (h * 0.5f), deep * (thick * 1.25f), OldStone, OldStoneTop);
            }
            for (int k = 0; k < stones; k++)
            {
                if ((k + 1f) / stones > done) break;
                float a = Mathf.PI * (1f - (k + 0.5f) / stones);
                Vector3 o = along * Mathf.Cos(a) + up * Mathf.Sin(a), t = along * -Mathf.Sin(a) + up * Mathf.Cos(a);
                BackdropShapes.Block(m, foot + up * post + o * mid, o * (thick * (k % 2 == 0 ? 1.05f : 0.95f)), t * (Mathf.PI * (mid + thick) / stones * 0.49f), deep * (thick * 1.2f), BackdropShapes.Shade(OldStone, k % 2 == 0 ? 1.06f : 0.90f), OldStoneTop);
            }
        }

        static Vector3 Facing(Vector3 c, Vector3 mid)
        {
            Vector3 d = mid - c; d.y = 0f;
            return d.normalized;
        }

        /// <summary>North, past the egg: a ring of set stones as tall as a keep, a piece of it gone, water still running out under it. The
        /// people before the two towns built it; the shrine of the egg is their work too.</summary>
        static void Ring(BeyondMesh m, in Backdrop2.Tier b, Vector3 c, Vector3 mid)
        {
            const float Wide = 17f, Big = 11.5f;
            Vector3 way = Facing(c, mid), side = new Vector3(-way.z, 0f, way.x), up = Vector3.up;
            BackdropShapes.Isle(m, c, Wide, 24f, b.Spokes, b.Rings, 701u, 0.9f, Meadow, MeadowDark);
            int n = b.Low ? 14 : 22;
            Vector3 heart = c + up * (Big * 0.86f);
            uint s = 702u;
            for (int k = 0; k < n; k++)
            {
                float a = (k + 0.5f) * Mathf.PI * 2f / n, deg = a * Mathf.Rad2Deg;
                if (deg > 28f && deg < 76f) continue;   // the piece that is gone
                Vector3 o = side * Mathf.Cos(a) + up * Mathf.Sin(a), t = side * -Mathf.Sin(a) + up * Mathf.Cos(a);
                float thick = Big * (k % 4 == 0 ? 0.19f : 0.15f) * (0.96f + 0.08f * R(ref s));
                BackdropShapes.Block(m, heart + o * Big, o * thick, t * (Mathf.PI * (Big + thick) / n * 0.985f), way * (Big * (k % 4 == 0 ? 0.17f : 0.13f)), BackdropShapes.Shade(OldStone, k % 4 == 0 ? 1.10f : 0.86f + 0.16f * R(ref s)), o.y > 0.55f ? Meadow : OldStoneTop);
            }
            BackdropShapes.Stone(m, c + side * 10.5f + way * 5f, 30f, 4.0f, 2.6f, 3.0f, OldStone, OldStoneTop, 16f);
            BackdropShapes.Stone(m, c + side * 6.5f + way * 9f, -20f, 2.6f, 1.5f, 2.0f, OldStone, OldStoneTop, -10f);
            BackdropShapes.Stone(m, c + way * 7.6f + up * 0.1f, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, 4.2f, 0.5f, 15f, Brook, Brook);
            m.Fall(c + way * (Wide * 0.90f), way, side, 4.4f, Backdrop2.SeaY - 1f, b.Low ? 5 : 10);
            for (int k = 0; k < (b.Low ? 2 : 5); k++)
                m.Spike(c + side * (-8f + 0.9f * k) + way * (3f + (k % 2) * 1.2f), side * (0.3f * (k - 2)) + up * 1.2f, 2.0f + 0.7f * (k % 3), 0.42f, Quartz);
            Grove(m, c, Wide, 0.9f, b.Trees, 703u, false, b.Low, way);
        }

        /// <summary>South: a stone bowl on four legs, large enough to feed something very large, and it still runs over.</summary>
        static void Bowl(BeyondMesh m, in Backdrop2.Tier b, Vector3 c, Vector3 mid)
        {
            const float Wide = 15f, Big = 8.5f, Leg = 9f;
            Vector3 way = Facing(c, mid), side = new Vector3(-way.z, 0f, way.x), up = Vector3.up;
            BackdropShapes.Isle(m, c, Wide, 22f, b.Spokes, b.Rings, 711u, 0.95f, Meadow, MeadowDark);
            BackdropShapes.Column(m, c, 9.4f, 1.3f, b.Low ? 8 : 12, 712u, OldStone, OldStoneTop);
            BackdropShapes.Column(m, c + up * 1.2f, 7.6f, 1.1f, b.Low ? 8 : 12, 713u, OldStone, OldStoneTop);
            for (int k = 0; k < 4; k++)
            {
                float a = 0.785f + k * 1.5708f;
                BackdropShapes.Column(m, c + up * 2f + (side * Mathf.Cos(a) + way * Mathf.Sin(a)) * 4.6f, 1.15f, Leg - 1.2f, 6, 714u + (uint)k, OldStone, OldStoneTop);
            }
            int seg = b.Low ? 10 : 18;
            m.Lathe(c + up * (Leg + Big * 0.62f), new[] { 0f, 0.55f, 0.35f, -0.9f, -Big * 0.34f, -Big * 0.56f }, new[] { Big * 0.86f, Big * 0.90f, Big, Big * 0.97f, Big * 0.74f, Big * 0.40f },
                new[] { Brook, OldStoneTop, OldStoneTop, OldStone, OldStone, BeyondMesh.RockBand }, seg, 719u, 0.015f, true, -Big * 0.60f, BeyondMesh.RockBand);
            m.Fall(c + way * (Wide * 0.88f), way, side, 3.2f, Backdrop2.SeaY - 1f, b.Low ? 4 : 7);
            foreach (float turn in new[] { -0.42f, 0.95f })
            {
                Vector3 o = (way * Mathf.Cos(turn) + side * Mathf.Sin(turn)).normalized;
                m.Fall(c + up * (Leg + Big * 0.66f) + o * (Big * 0.99f), o, new Vector3(-o.z, 0f, o.x), turn < 0f ? 2.6f : 1.6f, c.y, b.Low ? 5 : 9);
            }
            Grove(m, c, Wide, 0.95f, b.Trees, 720u, false, b.Low, way);
        }

        /// <summary>West, behind Azure: a tidy town on a terrace, a tall thin tower, a small island with its own house.</summary>
        static void WestTown(BeyondMesh m, in Backdrop2.Tier b, Vector3 c)
        {
            const float Wide = 16f;
            BackdropShapes.Isle(m, c, Wide, 25f, b.Spokes, b.Rings, 731u, 0.95f, Meadow, MeadowDark);
            BackdropShapes.Column(m, c + new Vector3(-2.5f, 0f, 0f), 8.6f, 3.0f, b.Low ? 8 : 12, 732u, BeyondMesh.WallStone, Meadow);
            m.Tower(c + new Vector3(-4.5f, 2.6f, 2.0f), 1.9f, 17f, b.Low ? 6 : 10, 733u, Plaster, BeyondMesh.WallCap, Slate, false, Window, true);
            Vector3[] homes = { new Vector3(0.5f, 2.9f, -3.5f), new Vector3(-6.5f, 2.9f, -4.0f), new Vector3(1.6f, 2.9f, 3.4f), new Vector3(8.6f, 0.4f, -1.0f), new Vector3(7.2f, 0.4f, 6.2f), new Vector3(6.4f, 0.4f, -7.6f) };
            for (int k = 0; k < homes.Length && (!b.Low || k < 4); k++)
                BackdropShapes.House(m, c + homes[k], 20f + 63f * k, 3.2f + 0.5f * (k % 2), 2.9f, 4.4f + 0.7f * (k % 3), Plaster, Slate);
            Grove(m, c, Wide, 0.95f, b.Trees, 734u, false, b.Low, Vector3.right);
            Vector3 small = c + new Vector3(6f, -5f, -27f);
            BackdropShapes.Isle(m, small, 7f, 12f, b.Spokes, b.Rings, 735u, 0.9f, Meadow, MeadowDark);
            BackdropShapes.House(m, small + new Vector3(0f, 0.3f, 0f), 75f, 3.0f, 2.6f, 4.0f, Plaster, Slate);
        }

        /// <summary>East, behind Crimson: a loud town in steps of dark stone, its houses on the steps, autumn trees.</summary>
        static void EastTown(BeyondMesh m, in Backdrop2.Tier b, Vector3 c)
        {
            const float Wide = 16.5f;
            BackdropShapes.Isle(m, c, Wide, 24f, b.Spokes, b.Rings, 741u, 0.95f, Dry, DryDark);
            int n = b.Low ? 7 : 13;
            for (int k = 0; k < n; k++)
            {
                float a = k * 2.4f, d = 1.55f * Mathf.Sqrt(k) * 1.25f, h = 17f - 1.25f * k * (b.Low ? 1.7f : 1f);
                BackdropShapes.Column(m, c + new Vector3(4.2f + Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d), b.Low ? 2.0f : 1.6f, Mathf.Max(1.6f, h), 6, 742u + (uint)k, Basalt, BasaltTop);
            }
            Vector3[] homes = { new Vector3(-6.5f, 0.5f, -3.5f), new Vector3(-7.5f, 0.5f, 3.5f), new Vector3(-2.5f, 0.6f, 8.0f), new Vector3(-1.5f, 0.6f, -8.5f), new Vector3(-10.8f, 0.3f, 0.4f) };
            for (int k = 0; k < homes.Length && (!b.Low || k < 3); k++)
                BackdropShapes.House(m, c + homes[k], 100f - 41f * k, 3.4f, 2.7f + 0.5f * (k % 2), 4.6f, PlasterWarm, Clay);
            Grove(m, c, Wide, 0.95f, b.Trees, 756u, true, b.Low, Vector3.left);
            Vector3 small = c + new Vector3(-5f, 7f, 27f);
            BackdropShapes.Isle(m, small, 6.5f, 12f, b.Spokes, b.Rings, 757u, 0.9f, Dry, DryDark);
            BackdropShapes.Column(m, small + new Vector3(0.6f, 0.1f, 0f), 1.5f, 6.5f, 6, 758u, Basalt, BasaltTop);
            BackdropShapes.Column(m, small + new Vector3(-1.9f, 0.1f, 1.1f), 1.3f, 4.0f, 6, 759u, Basalt, BasaltTop);
        }

        /// <summary>South-west, further out: a bridge that carried water from one island to the next. Its middle is down, and the water that
        /// still comes falls into the clouds there.</summary>
        static void WaterBridge(BeyondMesh m, in Backdrop2.Tier b, Vector3 c, Vector3 mid)
        {
            Vector3 way = Facing(c, mid), side = new Vector3(-way.z, 0f, way.x), up = Vector3.up;
            const float Step = 12f, Post = 11f, Thick = 1.5f;
            foreach (float sd in new[] { -1f, 1f })
                BackdropShapes.Isle(m, c + side * (sd * 28f), 21f, 24f + 4f * sd, b.Spokes, b.Rings, sd < 0f ? 761u : 762u, 0.8f, Meadow, MeadowDark);
            for (int k = -3; k < 3; k++)
            {
                if (k == -1 || k == 0) continue;   // down
                OldArch(m, c + side * ((k + 0.5f) * Step) + up * 0.3f, side, Step * 0.5f - Thick, Post, Thick * 0.62f, b.Low ? 3 : 6, 1f);
                BackdropShapes.Block(m, c + side * ((k + 0.5f) * Step) + up * (Post + Step * 0.5f + 0.9f), side * (Step * 0.5f), up * 0.9f, way * 1.9f, OldStone, Brook);
            }
            m.Fall(c - side * Step + up * (Post + Step * 0.5f + 1.6f), side, way, 3.0f, Backdrop2.SeaY - 1f, b.Low ? 6 : 12);
            for (int k = 0; k < 3; k++) BackdropShapes.Stone(m, c + side * (14.5f + 2.6f * k) + way * (5f - 1.5f * k), 35f * k, 3f, 1.8f, 2.2f, OldStone, OldStoneTop, 12f - 9f * k);
            Grove(m, c - side * 28f, 21f, 0.8f, b.Trees / 2, 763u, false, b.Low, way);
            Grove(m, c + side * 28f, 21f, 0.8f, b.Trees / 2, 764u, false, b.Low, way);
        }
    }
}
