using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Effects
{
    /// <summary>
    /// Dust in the colour of the ground it comes from (GroundKinds), drawn as soft painted puffs: two merged lobes that thin out
    /// to nothing at their edge, the lower one in shade, and a light touch at the upper left where the world's light comes from. No
    /// line round it and no hard white spot. And the bridge's own answer to a dig: splinters, wood dust, boards that drop back in.
    /// </summary>
    public sealed partial class FxScene
    {
        /// <summary>A puff at its thickest (share), feet less than a blow, and how flat it is.</summary>
        public const float DustAlpha = 0.66f, FootDustAlpha = 0.5f, DustFlat = 0.82f;
        public const byte PuffFoot = 9;
        /// <summary>Boards or stones dropping into a square that is put back: how many places at once, pieces each, and how long it takes (s wall).</summary>
        public const int MaxLays = 8, LayPieces = 4, CostLay = LayPieces * 48;
        public const double LaySeconds = 0.3, LayStagger = 0.055;

        public static readonly Color32 DustGrass = new Color32(204, 203, 156, 255), DustEarth = new Color32(202, 166, 124, 255), DustStone = new Color32(228, 215, 186, 255),
            DustWood = new Color32(216, 178, 130, 255), DustSpoilt = new Color32(176, 142, 200, 255);
        // The world's own warm stone, and turf.
        public static readonly Color32 SlabLight = new Color32(222, 210, 180, 255), SlabMid = new Color32(180, 167, 138, 255), SlabDark = new Color32(122, 111, 92, 255);
        public static readonly Color32 NewWoodLight = new Color32(236, 192, 130, 255), NewWoodMid = new Color32(206, 156, 98, 255), NewWoodDark = new Color32(142, 98, 60, 255);
        public static readonly Color32 SpoiltLight = new Color32(168, 128, 198, 255), SpoiltMid = new Color32(116, 82, 146, 255), SpoiltDark = new Color32(70, 46, 98, 255);

        private struct Lay { public double Born; public Vector3 P; public byte Mat; public Vector3 Along; public uint Seed; }
        private readonly Lay[] _lays = new Lay[MaxLays];
        private int _nl;

        private void InitLays() { for (int i = 0; i < MaxLays; i++) _lays[i].Born = double.NegativeInfinity; }

        /// <summary>The dust of a stuff.</summary>
        public static Color32 DustOf(GroundStuff s)
        {
            switch (s)
            {
                case GroundStuff.Grass: return DustGrass;
                case GroundStuff.Earth: return DustEarth;
                case GroundStuff.Wood: return DustWood;
                case GroundStuff.Spoilt: return DustSpoilt;
                default: return DustStone;
            }
        }

        /// <summary>The pieces of a stuff (Chunk.Mat): 1 wood, 2 earth, 4 the world's stone, 5 corrupted ground.</summary>
        public static byte ChunkOf(GroundStuff s)
        {
            switch (s)
            {
                case GroundStuff.Wood: return 1;
                case GroundStuff.Stone: return 4;
                case GroundStuff.Spoilt: return 5;
                default: return 2;
            }
        }

        /// <summary>The colour a puff gets: plain dust takes the ground's, anything else (foam, smoke, wood) keeps its own.</summary>
        private Color32 PuffColour(Vector3 p, Color32 col, byte kind)
        {
            bool plain = kind <= 2 || kind == PuffFoot;
            if (!plain || !Same(col, DustLight) && !Same(col, DustMid)) return col;
            return DustOf(GroundKinds.At(_map, SimX(p), SimZ(p)));
        }

        private static bool Same(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b;

        private static Color32 Mix(Color32 a, Color32 b, float k, float alpha) =>
            new Color32((byte)(a.r + (b.r - a.r) * k), (byte)(a.g + (b.g - a.g) * k), (byte)(a.b + (b.b - a.b) * k), (byte)(255f * Mathf.Clamp01(alpha)));

        private static readonly Color32 DustSun = new Color32(255, 247, 226, 255), DustShade = new Color32(74, 62, 78, 255);

        /// <summary>One puff: 15 + 15 + 9 = 39 vertices, 55 triangles.</summary>
        private void DrawDust(FxMeshBuilder air, Vector3 p, Vector3 right, Vector3 up, float sz, Color32 col, float alpha, uint seed)
        {
            up *= DustFlat;
            float turn = R01(seed, 1) < 0.5f ? -1f : 1f;
            SoftLobe(air, p + (right * (0.42f * turn) - up * 0.22f) * sz, right, up, sz * 0.72f, Mix(col, DustShade, 0.22f, alpha * 0.85f), seed + 3);
            SoftLobe(air, p, right, up, sz, Mix(col, DustSun, 0.12f, alpha), seed + 11);
            Color32 lit = Mix(col, DustSun, 0.62f, alpha * 0.7f);
            Fan(air, p + (up - right) * (sz * 0.24f), right, up, sz * 0.5f, 8, lit, A(lit, 0f), seed + 29);
        }

        /// <summary>A round shape with a full middle and an edge that thins out to nothing, a little uneven. 15 vertices, 21 triangles.</summary>
        private static void SoftLobe(FxMeshBuilder g, Vector3 c, Vector3 right, Vector3 up, float r, Color32 col, uint seed)
        {
            const int n = 7;
            if (!g.Room(n * 2 + 1, n * 9)) return;
            Color32 none = A(col, 0f);
            int o = g.V(c, col);
            for (int k = 0; k < n; k++)
            {
                float a = (k + 0.35f * R01(seed, (uint)k)) * Mathf.PI * 2f / n, w = r * (0.88f + 0.24f * R01(seed, (uint)k + 9));
                Vector3 d = (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * w;
                g.V(c + d * 0.55f, col);
                g.V(c + d, none);
            }
            for (int k = 0; k < n; k++)
            {
                int i = o + 1 + k * 2, j = o + 1 + (k + 1) % n * 2;
                g.T(o, i, j);
                g.T(i, i + 1, j + 1);
                g.T(i, j + 1, j);
            }
        }

        private static void Fan(FxMeshBuilder g, Vector3 c, Vector3 right, Vector3 up, float r, int n, Color32 mid, Color32 edge, uint seed)
        {
            if (!g.Room(n + 1, n * 3)) return;
            int o = g.V(c, mid);
            for (int k = 0; k < n; k++)
            {
                float a = k * Mathf.PI * 2f / n, w = r * (0.85f + 0.3f * R01(seed, (uint)k));
                g.V(c + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * w, edge);
            }
            for (int k = 0; k < n; k++) g.T(o, o + 1 + k, o + 1 + (k + 1) % n);
        }

        /// <summary>
        /// A dig hits the CELL. Out come pieces and dust of the stuff that was there: splinters and wood dust from a bridge (some
        /// fall through the hole), slabs from the fallen pillar's ramp, stone from paving, earth from grass. Put back, the pieces
        /// come the other way: they drop in one after another and settle with a low puff. (X, Z) = the cell's centre.
        /// </summary>
        private void SpawnDig(ref FxEvent e, World w, double t, uint seed)
        {
            double h = Ground(e.X, e.Z);
            Vector3 c = W(e.X, h + 0.05, e.Z);
            bool own = e.A == LocalSeat.Actor, calm = FeelGate.ReduceMotion;
            GroundStuff s = DigStuff(e.X, e.Z);
            bool bridge = s == GroundStuff.Wood;
            Color32 dust = DustOf(s);
            byte mat = ChunkOf(s);
            if ((int)e.Value == 1)
            {
                int n = (own ? 9 : 6) / (calm ? 2 : 1);
                Vector3 way = DigWay(ref e, w);
                bool thrown = way != Vector3.zero;
                ForgetScars(CellIndex(e.X, e.Z));
                for (int k = 0; k < n; k++)
                    AddPiece(t, c + Vector3.up * 0.15f, 0.42f, seed, (uint)k, mat, bridge ? 0.72f : 0.6f, (k % 3 == 0 ? 0.35f : 0.8f) * (thrown ? 0.55f : 1f), way * (1.5f + 0.25f * (k % 4)), thrown && !bridge ? 3 : 1.6);
                for (int k = 0; k < 4; k++) AddPuff(t, c + Vector3.up * 0.12f, seed, (uint)(k + 40), own ? 0.42f : 0.34f, dust, 1);
                if (!bridge) Crumble(t, e.X, e.Z, mat, seed, own ? 5 : 3);
                if (bridge) return;   // the hole itself is there on this frame (DugBridges): no mark over it
                AddBurst(t, c + Vector3.up * 0.3f, own ? 0.6f : 0.45f, 0, seed, Vector3.zero, S(0.16));
                AddRing(t, c, 0.5f, 0.5f, 0.08f, S(DigMarkSeconds), DigEarth, 6);
                return;
            }
            if (!calm) AddLay(t, W(e.X, h, e.Z), bridge ? (byte)6 : mat, seed);
            double down = calm ? 0 : S(LaySeconds);
            for (int k = 0; k < 4; k++)
            {
                float a = (k + 0.5f) * Mathf.PI * 0.5f;
                AddPuff(t + down * (0.7 + 0.1 * k), c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.42f, seed, (uint)(k + 40), 0.26f, dust, PuffFoot);
            }
            if (!bridge) AddRing(t, c + Vector3.up * 0.02f, 0.5f, 0.5f, 0.08f, S(0.6), DigRim, 6);
        }

        /// <summary>What a dug or placed cell was made of. The fallen pillar's ramp is void again by now: its neighbours tell.</summary>
        private GroundStuff DigStuff(double x, double z)
        {
            GroundStuff s = GroundKinds.At(_map, x, z);
            if (s != GroundStuff.Nothing) return s;
            for (int k = 0; k < 4; k++)
            {
                double nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), nz = z + (k == 2 ? 1 : k == 3 ? -1 : 0);
                int cx = (int)System.Math.Floor(nx), cz = (int)System.Math.Floor(nz);
                if (cx < 0 || cz < 0 || cx >= _map.Width || cz >= _map.Height) continue;
                int i = cz * _map.Width + cx;
                if (TerrainEditMesh.IsRamp(TerrainEdits.Pristine(_map, i), _map.Cells[i], 0)) return GroundStuff.Stone;
            }
            return GroundStuff.Earth;
        }

        private void AddLay(double t, Vector3 p, byte mat, uint seed)
        {
            ref Lay l = ref _lays[_nl++ % MaxLays];
            l.Born = t; l.P = p; l.Mat = mat; l.Seed = seed;
            float a = R01(seed, 71) * Mathf.PI;
            l.Along = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        }

        /// <summary>The pieces of a square being put back, on their way down (solid layer; the ground mesh shows them once they lie).</summary>
        private void BuildLays(double now, FxMeshBuilder solid)
        {
            for (int i = 0; i < MaxLays; i++)
            {
                ref Lay l = ref _lays[i];
                double age = now - l.Born;
                if (age < 0 || age >= S(LaySeconds + LayStagger * LayPieces)) continue;
                ChunkColours(l.Mat, out Color32 li, out Color32 mi, out Color32 da);
                Vector3 side = Vector3.Cross(Vector3.up, l.Along);
                bool board = l.Mat == 6 || l.Mat == 1;
                for (int k = 0; k < LayPieces; k++)
                {
                    float u = (float)((age - S(LayStagger * k)) / S(LaySeconds));
                    if (u < 0f || u >= 1f) continue;
                    float drop = 1f - u * u, tilt = drop * (k % 2 == 0 ? 24f : -20f);
                    Vector3 p = l.P + side * ((k - 1.5f) * 0.25f) + Vector3.up * (0.06f + 0.95f * drop);
                    Quaternion q = Quaternion.LookRotation(l.Along) * Quaternion.Euler(tilt, 0f, tilt * 0.4f);
                    Vector3 half = board ? new Vector3(0.1f, 0.035f, 0.46f) : new Vector3(0.12f, 0.1f, 0.2f);
                    solid.Chunk(p, q, half, Mathf.Min(0.025f, PieceLine(p)), li, mi, da, Navy);
                }
            }
        }

        /// <summary>How thick the navy line of a thrown piece is, u. In the high view 0.035; seen from beside him the same line would be a dozen
        /// pixels wide on a stone at his feet, so there it narrows with the distance.</summary>
        static float PieceLine(Vector3 p) => CriticalMass.Runtime.Camera.ViewCull.On ? LineAt((p - CriticalMass.Runtime.Camera.ViewCull.CamPos).magnitude) : LineFar;
        const float LineFar = 0.035f;

        /// <summary>The line of a thrown piece so many metres from the lens: as wide on the screen right before it as across the square. It used to stop
        /// narrowing at 5 metres, so a stone at his feet had a line five times as thick as the wall beside it (pure).</summary>
        public static float LineAt(float metres) => LineFar * Mathf.Clamp(metres / 16f, 0.02f, 1f);

        /// <summary>The stones of the walls that break, in the colours they have standing there.</summary>
        public static readonly Color32 WallStoneLight = new Color32(186, 168, 132, 255), WallStoneMid = new Color32(158, 145, 114, 255), WallStoneDark = new Color32(116, 107, 84, 255);
        const byte WallStone = 7;

        /// <summary>Inside a wall that still stands. A chip of a cracked wall starts in its middle: it is seen when it comes out, not stuck in the stone.</summary>
        bool InWall(Vector3 p)
        {
            double x = SimX(p), z = SimZ(p);
            byte c = CellAt(x, z);
            return (c == Cell.Wall || c == Cell.BreakableIntact || c == Cell.BreakableCracked) && p.y < Ground(x, z) + 1.5;
        }

        /// <summary>The dark edge of a small piece is never more than a quarter of it: wider, a pale chip looked like an empty frame (pure).</summary>
        public static float StoneLine(float line, float half) => Mathf.Min(line, 0.25f * half);

        private static void ChunkColours(byte mat, out Color32 l, out Color32 m, out Color32 d)
        {
            switch (mat)
            {
                case 1: l = NewWoodLight; m = WoodMid; d = WoodDark; break;   // torn wood is pale where it broke
                case 2: l = DirtLight; m = DirtMid; d = DirtDark; break;
                case 3: l = WoodDark; m = ScorchOuter; d = ScorchInner; break;
                case 4: l = SlabLight; m = SlabMid; d = SlabDark; break;
                case 5: l = SpoiltLight; m = SpoiltMid; d = SpoiltDark; break;
                case 6: l = NewWoodLight; m = NewWoodMid; d = NewWoodDark; break;
                case WallStone: l = WallStoneLight; m = WallStoneMid; d = WallStoneDark; break;
                default: l = RockLight; m = RockMid; d = RockDark; break;
            }
        }
    }
}
