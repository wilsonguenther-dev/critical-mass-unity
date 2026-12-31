using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;

namespace CriticalMass.Runtime.View
{
    /// <summary>
    /// What a knocked-over pillar leaves on the grid, and planks put back into a bridge. Same mesh, same material and vertex
    /// colours as the rest of the changed terrain; every shape comes from the cell's own hash, so it is the same on every client.
    /// <list type="bullet">
    /// <item>FALLEN: a cell that became Wall during the match (the pillar's block side). A bed of cracked stone fills the cell;
    /// on it lie the pillar's drums (down the middle of the strip) and broken drums and boulders (its sides), pale on top, with
    /// moss. Nothing leaves the cell, and nothing in it is lower than a fighter's waist: what you see is what blocks.</item>
    /// <item>RAMP: a cell that was void and is a bridge no builder made (the pillar's ramp side): broken slabs, flat on top.</item>
    /// <item>PATCH: a hole in a bridge that was filled again: boards, not a tuft of grass under the planks.</item>
    /// </list>
    /// </summary>
    public sealed partial class TerrainEditMesh
    {
        /// <summary>The bed's top above the ground, lowest and highest; and the least and most a fallen cell reaches up.</summary>
        public const float BedLow = 0.52f, BedHigh = 0.68f, FallenLow = 1.05f, FallenHigh = 1.6f;
        /// <summary>A ramp slab's depth, and the most its edge is broken in from the cell's.</summary>
        public const float SlabDepth = 0.34f, SlabBreak = 0.09f;
        public const int MaxTrisPerFallenCell = 420, MaxTrisPerRampCell = 120;

        /// <summary>Cells drawn as the fallen pillar, as its ramp and as patched planks in the last Build.</summary>
        public int FallenCells, RampCells, PatchCells;

        /// <summary>The ground view paints a filled cell like the ground round it: only crumbs of earth are drawn on it here.</summary>
        public bool GroundPainted;
        /// <summary>Set by the chunk view: this bridge cell has its own model (a builder's bridge). Null: none has.</summary>
        public System.Predicate<int> OwnDeck;

        // The pillar's own colours (PillarModel), so the pieces read as the column that stood there.
        static readonly Color32 Drum = C(190, 176, 146), DrumLight = C(214, 202, 172), DrumShade = C(150, 137, 114), DrumCut = C(112, 102, 88), DrumCrack = C(66, 60, 56),
            Moss = C(134, 168, 70), MossDark = C(108, 140, 58), Board = C(154, 98, 58), BoardDark = C(98, 62, 40);

        /// <summary>This cell turned into a wall during the match.</summary>
        public static bool IsFallen(byte pristine, byte current) => current == Cell.Wall && pristine != Cell.Wall;

        /// <summary>This cell was void and is a bridge now. The view must still ask whether a builder's bridge draws it.</summary>
        public static bool IsRamp(byte pristine, byte current, int lift) => current == Cell.Bridge && pristine == Cell.Void && lift <= 0;

        byte Was(int cx, int cz) => !In(cx, cz) ? Cell.Void : _pr != null ? _pr[cz * _w + cx] : _cells[cz * _w + cx];
        bool Fallen(int cx, int cz) => In(cx, cz) && IsFallen(Was(cx, cz), Cur(cx, cz));
        bool Ramp(int cx, int cz) => In(cx, cz) && IsRamp(Was(cx, cz), Cur(cx, cz), LiftOf(cx, cz)) && (OwnDeck == null || !OwnDeck(cz * _w + cx));

        /// <summary>The strip this cell is part of runs along x (else along z): the longer run of cells of its kind.</summary>
        bool AlongX(int cx, int cz, int kind)
        {
            bool Same(int x, int z) => kind == 0 ? Fallen(x, z) : kind == 1 ? Ramp(x, z) : Was(x, z) == Cell.Bridge;
            int run = 0;
            for (int k = 1; k <= 6 && Same(cx + k, cz); k++) run++;
            for (int k = 1; k <= 6 && Same(cx - k, cz); k++) run++;
            for (int k = 1; k <= 6 && Same(cx, cz + k); k++) run--;
            for (int k = 1; k <= 6 && Same(cx, cz - k); k++) run--;
            return run >= 0;
        }

        // ------------------------------------------------------------------------------------------------ the wall

        void FallenWall(int cx, int cz)
        {
            FallenCells++;
            double g = H(cx, cz), bed = Bed(cx, cz);
            // The bed: cracked stone from edge to edge, its sides shown only where the strip ends.
            var mid = SimSpace.ToWorld(cx + 0.5, (g + bed) * 0.5, cz + 0.5);
            BevelTopStone(cx, cz, bed, StoneBevel, Jit(DrumShade, cx, cz, 902), Jit(Drum, cx, cz, 903), mid);
            for (int s = 0; s < 4; s++)
            {
                if (Fallen(cx + DX[s], cz + DZ[s]))
                {
                    double low = Bed(cx + DX[s], cz + DZ[s]) - StoneBevel;   // the next bed is lower: close the step
                    if (low < bed - StoneBevel - 1e-4) Step(cx, cz, s, bed - StoneBevel, low - 0.04);
                    continue;
                }
                bool open = !TerrainEdits.Land(Cur(cx + DX[s], cz + DZ[s]));
                Rough(cx, cz, s, bed - StoneBevel, open ? g - 0.2 : g - ShortSink, mid);
            }
            bool x = AlongX(cx, cz, 0);
            int px = x ? 0 : 1, pz = x ? 1 : 0;   // across the strip
            bool middle = Fallen(cx + px, cz + pz) && Fallen(cx - px, cz - pz);
            float pick = Hash01(cx, cz, 911);
            double turned = 0.9 * (Hash01(cx, cz, 912) - 0.5);
            if (middle) LyingDrum(cx, cz, bed, x, 0.43, 0.16 * turned);
            else if (pick < 0.27f) BrokenDrum(cx, cz, bed);
            else if (pick < 0.62f) LyingDrum(cx, cz, bed, pick < 0.45f ? x : !x, 0.37, turned);
            else Boulders(cx, cz, bed);
        }

        double Bed(int cx, int cz) => H(cx, cz) + BedLow + (BedHigh - BedLow) * Hash01(cx, cz, 901);

        /// <summary>One plain face on a side of the cell, from y0 down to y1.</summary>
        void Step(int cx, int cz, int s, double y0, double y1)
        {
            double ax = s == 1 ? cx + 1 : cx, az = s == 3 ? cz + 1 : cz, bx = s == 0 ? cx : cx + 1, bz = s == 2 ? cz : cz + 1;
            QuadSim(ax, y0, az, bx, y0, bz, bx, y1, bz, ax, y1, az, DX[s], 0, DZ[s], Jit(DrumShade, cx, cz, 905 + s), 0f, default);
        }

        /// <summary>A side of the bed: two big broken blocks of unlike height and shade, not a laid wall.</summary>
        void Rough(int cx, int cz, int s, double y0, double y1, Vector3 mid)
        {
            double ax = s == 1 ? cx + 1 : cx, az = s == 3 ? cz + 1 : cz, bx = s == 0 ? cx : cx + 1, bz = s == 2 ? cz : cz + 1;
            double up = 0.30 + 0.40 * Hash01(cx, cz, 881 + s), down = up + 0.22 * (Hash01(cx, cz, 885 + s) - 0.5);
            const double gap = 0.018;
            QuadSim(ax, y0, az, ax + (bx - ax) * (up - gap), y0, az + (bz - az) * (up - gap), ax + (bx - ax) * (down - gap), y1, az + (bz - az) * (down - gap), ax, y1, az,
                DX[s], 0, DZ[s], Jit(DrumShade, cx, cz, 889 + s), 1f, mid);
            QuadSim(ax + (bx - ax) * (up + gap), y0, az + (bz - az) * (up + gap), bx, y0, bz, bx, y1, bz, ax + (bx - ax) * (down + gap), y1, az + (bz - az) * (down + gap),
                DX[s], 0, DZ[s], Jit(Drum, cx, cz, 893 + s), 1f, mid);
            QuadSim(ax + (bx - ax) * (up - gap), y0, az + (bz - az) * (up - gap), ax + (bx - ax) * (up + gap), y0, az + (bz - az) * (up + gap),
                ax + (bx - ax) * (down + gap), y1, az + (bz - az) * (down + gap), ax + (bx - ax) * (down - gap), y1, az + (bz - az) * (down - gap), DX[s], 0, DZ[s], DrumCrack, 0f, default);
        }

        /// <summary>A drum on its side, half sunk in the bed: fluted, both ends cut, one patch of moss or a crack along its back.</summary>
        void LyingDrum(int cx, int cz, double bed, bool alongX, double r, double tilt)
        {
            double cos = System.Math.Cos(tilt), sin = System.Math.Sin(tilt), dip = 0.16 * (Hash01(cx, cz, 921) - 0.5), flat = System.Math.Sqrt(1 - dip * dip);
            double ax = (alongX ? cos : sin) * flat, az = (alongX ? sin : cos) * flat;
            double y = bed + r * (0.50 + 0.22 * Hash01(cx, cz, 920));
            // Along it (dipping a little at one end), level across it, and up from both.
            double bx = -az / flat, bz = ax / flat;
            Frame(cx + 0.5, y, cz + 0.5, ax, dip, az, bx, 0, bz, -bz * dip, flat, bx * dip);
            double half = 0.47 - 0.12 * System.Math.Abs(sin);
            Row(0, -half, r * 0.90, DrumShade); Row(1, -half + 0.07, r, Jit(DrumLight, cx, cz, 922)); Row(2, half - 0.09, r * 0.99, DrumShade); Row(3, half, r * 0.88, DrumShade);
            Turn(cx, cz, 20, 4, 0.055, 0.02, 0, 930, DrumCut, DrumCut);
            if (Hash01(cx, cz, 923) < 0.5) MossPatch(cx, cz, 0.05 - 0.4 * Hash01(cx, cz, 924), 0.22 + 0.16 * Hash01(cx, cz, 922), r, 925);
            if (Hash01(cx, cz, 928) < 0.6) CrackOver(cx, cz, -0.32 + 0.55 * Hash01(cx * 7 + cz, cz * 5 + cx, 4926), r, 927);
        }

        /// <summary>A drum still upright, its top broken off on a slant.</summary>
        void BrokenDrum(int cx, int cz, double bed)
        {
            double yaw = 6.283 * Hash01(cx, cz, 941), r = 0.42 + 0.04 * Hash01(cx, cz, 942), high = 0.72 + 0.14 * Hash01(cx, cz, 943);
            double c = System.Math.Cos(yaw), s = System.Math.Sin(yaw), lean = 0.10 + 0.12 * Hash01(cx, cz, 946), up = System.Math.Sqrt(1 - lean * lean);
            Frame(cx + 0.5 - c * lean * 0.3, bed - 0.10, cz + 0.5 - s * lean * 0.3, c * lean, up, s * lean, c * up, -lean, s * up, -s, 0, c);
            Row(0, 0, r * 0.94, DrumShade); Row(1, 0.07, r, Jit(Drum, cx, cz, 944)); Row(2, high - 0.07, r, Jit(DrumLight, cx, cz, 945)); Row(3, high, r * 0.88, DrumLight);
            Turn(cx, cz, 16, 4, 0.05, 0.03, 0.30, 950, DrumLight, DrumShade);
            if (Hash01(cx, cz, 947) < 0.6) CapPatch(cx, cz, high, r * 0.50, 0.30, 961);
        }

        /// <summary>One big boulder and a smaller one against it.</summary>
        void Boulders(int cx, int cz, double bed)
        {
            double yaw = 6.283 * Hash01(cx, cz, 971), side = Hash01(cx, cz, 972) < 0.5f ? -1 : 1;
            for (int k = 0; k < 2; k++)
            {
                double a = yaw + k * 2.1, c = System.Math.Cos(a), s = System.Math.Sin(a);
                double r = k == 0 ? 0.37 : 0.25, high = k == 0 ? 0.62 + 0.16 * Hash01(cx, cz, 973) : 0.34 + 0.1 * Hash01(cx, cz, 974);
                double ox = side * (k == 0 ? -0.12 : 0.25), oz = k == 0 ? -0.10 : 0.23;
                Frame(cx + 0.5 + ox, bed - 0.08, cz + 0.5 + oz, 0, 1, 0, c, 0, s, -s, 0, c);
                Row(0, 0, r * 1.02, DrumShade); Row(1, high * 0.55, r, Jit(Drum, cx, cz, 975 + k)); Row(2, high, r * 0.70, DrumLight);
                Turn(cx, cz, k == 0 ? 7 : 6, 3, 0, 0.10, 0.16, 980 + k * 7, DrumLight, DrumShade);
                if (k == 0 && Hash01(cx, cz, 979) < 0.5) CapPatch(cx, cz, high, r * 0.45, 0.16, 985);
            }
        }

        // ------------------------------------------------------------------------------------------------ the ramp

        /// <summary>Broken slabs of the same stone, their tops level with the ground they join.</summary>
        void RampSlabs(int cx, int cz)
        {
            RampCells++;
            double top = H(cx, cz);
            bool x = AlongX(cx, cz, 1);
            if (Hash01(cx, cz, 1000) < 0.4) x = !x;   // some cells split the other way: broken, not laid
            double cut = 0.34 + 0.32 * Hash01(cx, cz, 1001), lean = 0.34 * (Hash01(cx, cz, 1002) - 0.5);
            for (int k = 0; k < 2; k++)
            {
                double a0 = k == 0 ? 0 : cut + 0.012, a1 = k == 0 ? cut - 0.012 : 1;   // along the strip
                double drop = 0.025 * Hash01(cx, cz, 1003 + k);
                if (k == 0) drop = 0;
                Color32 up = Jit(Hash01(cx, cz, 1005 + k) < 0.5f ? DrumLight : Drum, cx, cz, 1007 + k), low = Jit(DrumShade, cx, cz, 1009 + k);
                // Broken in only where nothing joins on.
                double b0 = Ramp(cx - (x ? 0 : 1), cz - (x ? 1 : 0)) ? 0.012 : SlabBreak * Hash01(cx, cz, 1011 + k);
                double b1 = 1 - (Ramp(cx + (x ? 0 : 1), cz + (x ? 1 : 0)) ? 0.012 : SlabBreak * Hash01(cx, cz, 1013 + k));
                double s0 = k == 0 ? 0 : lean, s1 = k == 0 ? lean : 0;
                var centre = x ? SimSpace.ToWorld(cx + (a0 + a1) * 0.5, top - SlabDepth * 0.5, cz + 0.5) : SimSpace.ToWorld(cx + 0.5, top - SlabDepth * 0.5, cz + (a0 + a1) * 0.5);
                Slab(cx, cz, x, a0 + s0, a1 + s1, a1 - s1, a0 - s0, b0, b1, top - drop, SlabDepth + 0.12 * Hash01(cx, cz, 1015 + k), up, low, centre);
            }
            // A little moss, painted on.
            Frame(cx + 0.35 + 0.3 * Hash01(cx, cz, 1024), top, cz + 0.35 + 0.3 * Hash01(cx, cz, 1025), 0, 1, 0, 1, 0, 0, 0, 0, 1);
            if (Hash01(cx, cz, 1021) < 0.45) CapPatch(cx, cz, 0, 0.16 + 0.10 * Hash01(cx, cz, 1022), 0, 1023);
        }

        /// <summary>A flat stone: its top's four corners (along at the near and far side, across b0 to b1), a bevel, four sides, a keel.</summary>
        void Slab(int cx, int cz, bool x, double n0, double n1, double f1, double f0, double b0, double b1, double top, double deep, Color32 up, Color32 low, Vector3 centre)
        {
            const double bev = 0.03;
            double lo = top - deep;
            double X(double a, double b) => Clamp(cx, x ? cx + a : cx + b);
            double Z(double a, double b) => Clamp(cz, x ? cz + b : cz + a);
            Face(X(n0 + bev, b0 + bev), top, Z(n0 + bev, b0 + bev), X(n1 - bev, b0 + bev), top, Z(n1 - bev, b0 + bev), X(f1 - bev, b1 - bev), top, Z(f1 - bev, b1 - bev),
                X(f0 + bev, b1 - bev), top, Z(f0 + bev, b1 - bev), up, 1f, centre);
            for (int s = 0; s < 4; s++)
            {
                double a0 = s == 0 ? n0 : s == 1 ? n1 : s == 2 ? f1 : f0, a1 = s == 0 ? n1 : s == 1 ? f1 : s == 2 ? f0 : n0;
                double w0 = s == 0 || s == 1 ? b0 : b1, w1 = s == 1 || s == 2 ? b1 : b0;
                double In1(double a) => a + (a < (n0 + f1) * 0.5 ? bev : -bev);
                double In2(double b) => b + (b < 0.5 ? bev : -bev);
                double iy = top - bev;
                Face(X(a0, w0), iy, Z(a0, w0), X(a1, w1), iy, Z(a1, w1), X(In1(a1), In2(w1)), top, Z(In1(a1), In2(w1)), X(In1(a0), In2(w0)), top, Z(In1(a0), In2(w0)), low, 1f, centre);
                Face(X(a0, w0), iy, Z(a0, w0), X(a1, w1), iy, Z(a1, w1), X(In1(a1), In2(w1)), lo, Z(In1(a1), In2(w1)), X(In1(a0), In2(w0)), lo, Z(In1(a0), In2(w0)), low, 1f, centre);
            }
        }

        // ------------------------------------------------------------------------------------------------ the planks

        /// <summary>A bridge square put back: boards laid across the bridge on two bearers, level with the deck.</summary>
        void Planks(int cx, int cz)
        {
            PatchCells++;
            double top = H(cx, cz) - 0.03;   // a hair under the kit's own boards, which may still run over this square
            bool x = AlongX(cx, cz, 2);
            for (int k = 0; k < 4; k++)
            {
                double a0 = k * 0.25 + 0.012, a1 = (k + 1) * 0.25 - 0.012, y = top - 0.02 * Hash01(cx, cz, 1041 + k);
                Plank(cx, cz, x, a0, a1, 0.0, 1.0, y, y - 0.09, Jit(Board, cx, cz, 1045 + k));
            }
            Plank(cx, cz, x, 0, 1, 0.16, 0.28, top - 0.10, top - 0.24, BoardDark);
            Plank(cx, cz, x, 0, 1, 0.72, 0.84, top - 0.10, top - 0.24, BoardDark);
        }

        void Plank(int cx, int cz, bool x, double a0, double a1, double b0, double b1, double y1, double y0, Color32 col)
        {
            double x0 = cx + (x ? a0 : b0), x1 = cx + (x ? a1 : b1), z0 = cz + (x ? b0 : a0), z1 = cz + (x ? b1 : a1);
            Vector3 c = SimSpace.ToWorld((x0 + x1) * 0.5, (y0 + y1) * 0.5, (z0 + z1) * 0.5);
            Color32 side = BoardDark;
            QuadSim(x0, y1, z0, x1, y1, z0, x1, y1, z1, x0, y1, z1, 0, 1, 0, col, 1f, c);
            QuadSim(x0, y0, z0, x0, y1, z0, x0, y1, z1, x0, y0, z1, -1, 0, 0, side, 1f, c);
            QuadSim(x1, y0, z0, x1, y1, z0, x1, y1, z1, x1, y0, z1, 1, 0, 0, side, 1f, c);
            QuadSim(x0, y0, z0, x1, y0, z0, x1, y1, z0, x0, y1, z0, 0, 0, -1, side, 1f, c);
            QuadSim(x0, y0, z1, x1, y0, z1, x1, y1, z1, x0, y1, z1, 0, 0, 1, side, 1f, c);
        }

        /// <summary>Earth put back into the ground: the painted ground is back on top, a few crumbs of it lie about.</summary>
        void Crumbs(int cx, int cz)
        {
            BlockCells++;
            double g = H(cx, cz);
            for (int k = 0; k < 4; k++)
            {
                double x = cx + 0.12 + 0.76 * Hash01(cx, cz, 1061 + k), z = cz + 0.12 + 0.76 * Hash01(cx, cz, 1071 + k), s = 0.035 + 0.045 * Hash01(cx, cz, 1081 + k);
                Lump(x, g - 0.005, z, s, s * 0.8, Jit(k == 3 ? Pebble : FreshEarth, cx, cz, 1091 + k));
            }
        }

        // ------------------------------------------------------------------------------------------------ a turned stone

        // The frame of the stone being made: its foot or middle, its axis (a) and the two directions across it (b, c).
        double _ox, _oy, _oz, _ax, _ay, _az, _bx1, _by1, _bz1, _cx1, _cy1, _cz1;
        readonly double[] _rowAt = new double[4], _rowR = new double[4];
        readonly Color32[] _rowC = new Color32[4];

        void Frame(double ox, double oy, double oz, double ax, double ay, double az, double bx, double by, double bz, double cx, double cy, double cz)
        {
            _ox = ox; _oy = oy; _oz = oz; _ax = ax; _ay = ay; _az = az; _bx1 = bx; _by1 = by; _bz1 = bz; _cx1 = cx; _cy1 = cy; _cz1 = cz;
        }

        void Row(int k, double at, double r, Color32 col) { _rowAt[k] = at; _rowR[k] = r; _rowC[k] = col; }

        static double Clamp(int cell, double v) => v < cell ? cell : v > cell + 1 ? cell + 1 : v;

        /// <summary>A point of the frame: t along the axis, u and v across it; never outside the cell.</summary>
        void At(int cx, int cz, double t, double u, double v, out double x, out double y, out double z)
        {
            x = Clamp(cx, _ox + _ax * t + _bx1 * u + _cx1 * v);
            y = _oy + _ay * t + _by1 * u + _cy1 * v;
            z = Clamp(cz, _oz + _az * t + _bz1 * u + _cz1 * v);
        }

        void Rim(int cx, int cz, int row, int rows, int j, int sides, double flute, double rough, double slant, int salt, out double x, out double y, out double z)
        {
            j %= sides;
            double a = j * 2 * System.Math.PI / sides, c = System.Math.Cos(a), s = System.Math.Sin(a);
            double r = _rowR[row] - (j % 2 == 0 ? 0 : flute) - rough * Hash01(cx * 16 + j, cz * 4 + row / 2, salt);
            // The slant grows from the foot (none) to the broken top (all of it).
            double t = _rowAt[row] - slant * (0.5 + 0.5 * c) * row / (rows - 1);
            At(cx, cz, t, c * r, s * r, out x, out y, out z);
        }

        /// <summary>The rows joined up and both ends closed; every face looks away from the stone's middle.</summary>
        void Turn(int cx, int cz, int sides, int rows, double flute, double rough, double slant, int salt, Color32 end, Color32 start)
        {
            double tm = (_rowAt[0] + _rowAt[rows - 1]) * 0.5;
            At(cx, cz, tm, 0, 0, out double mx, out double my, out double mz);
            Vector3 centre = SimSpace.ToWorld(mx, my, mz);
            for (int k = 0; k + 1 < rows; k++)
                for (int j = 0; j < sides; j++)
                {
                    Rim(cx, cz, k, rows, j, sides, flute, rough, slant, salt, out double ax, out double ay, out double az);
                    Rim(cx, cz, k, rows, j + 1, sides, flute, rough, slant, salt, out double bx, out double by, out double bz);
                    Rim(cx, cz, k + 1, rows, j + 1, sides, flute, rough, slant, salt, out double dx, out double dy, out double dz);
                    Rim(cx, cz, k + 1, rows, j, sides, flute, rough, slant, salt, out double ex, out double ey, out double ez);
                    Face(ax, ay, az, bx, by, bz, dx, dy, dz, ex, ey, ez, _rowC[k], 1f, centre);
                }
            for (int e = 0; e < 2; e++)
            {
                int row = e == 0 ? 0 : rows - 1;
                if (e == 0 && _ay > 0.5) continue;   // the foot of an upright stone stands in the bed
                At(cx, cz, _rowAt[row] - (e == 0 ? 0 : slant * 0.5), 0, 0, out double hx, out double hy, out double hz);
                for (int j = 0; j < sides; j += 2)
                {
                    Rim(cx, cz, row, rows, j, sides, flute, rough, slant, salt, out double ax, out double ay, out double az);
                    Rim(cx, cz, row, rows, j + 1, sides, flute, rough, slant, salt, out double bx, out double by, out double bz);
                    Rim(cx, cz, row, rows, System.Math.Min(j + 2, sides), sides, flute, rough, slant, salt, out double dx, out double dy, out double dz);
                    Face(hx, hy, hz, ax, ay, az, bx, by, bz, dx, dy, dz, e == 0 ? start : end, 1f, centre);
                }
            }
        }

        /// <summary>Moss over the back of a lying drum, a hair off the stone.</summary>
        void MossPatch(int cx, int cz, double at, double len, double r, int salt)
        {
            double q = r + 0.014, half = 0.5 + 0.2 * Hash01(cx, cz, salt);
            for (int k = 0; k < 2; k++)
            {
                double a0 = System.Math.PI * 0.5 + (k == 0 ? -half : 0), a1 = a0 + half, ragged = 0.07 * Hash01(cx, cz, salt + 1 + k);
                At(cx, cz, at + (k == 0 ? ragged : 0), System.Math.Cos(a0) * q, System.Math.Sin(a0) * q, out double ax, out double ay, out double az);
                At(cx, cz, at + (k == 0 ? 0 : ragged), System.Math.Cos(a1) * q, System.Math.Sin(a1) * q, out double bx, out double by, out double bz);
                At(cx, cz, at + len - (k == 0 ? 0 : ragged), System.Math.Cos(a1) * q, System.Math.Sin(a1) * q, out double dx, out double dy, out double dz);
                At(cx, cz, at + len - (k == 0 ? ragged : 0), System.Math.Cos(a0) * q, System.Math.Sin(a0) * q, out double ex, out double ey, out double ez);
                Face(ax, ay, az, bx, by, bz, dx, dy, dz, ex, ey, ez, k == 0 ? Moss : MossDark, 0f, Below(cx, cz));
            }
        }

        /// <summary>A dark crack zigzagging over the back of a lying drum.</summary>
        void CrackOver(int cx, int cz, double at, double r, int salt)
        {
            const int steps = 4;
            double q = r + 0.010;
            for (int k = 0; k < steps; k++)
            {
                double a0 = 0.55 + k * 0.5, a1 = a0 + 0.5, t0 = at + (k % 2 == 0 ? 0 : 0.07) , t1 = at + (k % 2 == 0 ? 0.07 : 0), w = 0.018 + 0.012 * Hash01(cx, cz, salt + k);
                At(cx, cz, t0 - w, System.Math.Cos(a0) * q, System.Math.Sin(a0) * q, out double ax, out double ay, out double az);
                At(cx, cz, t0 + w, System.Math.Cos(a0) * q, System.Math.Sin(a0) * q, out double bx, out double by, out double bz);
                At(cx, cz, t1 + w, System.Math.Cos(a1) * q, System.Math.Sin(a1) * q, out double dx, out double dy, out double dz);
                At(cx, cz, t1 - w, System.Math.Cos(a1) * q, System.Math.Sin(a1) * q, out double ex, out double ey, out double ez);
                Face(ax, ay, az, bx, by, bz, dx, dy, dz, ex, ey, ez, DrumCrack, 0f, Below(cx, cz));
            }
        }

        /// <summary>Moss on the top of an upright stone (or, with no slant, on a slab): an uneven six-sided patch.</summary>
        void CapPatch(int cx, int cz, double top, double r, double slant, int salt)
        {
            if (r < 0.05) return;
            void P(int j, out double x, out double y, out double z)
            {
                double a = j * System.Math.PI / 3, k = r * (0.45 + 0.55 * Hash01(cx * 8 + j % 6, cz, salt));
                double u = System.Math.Cos(a) * k + r * 0.35 * (Hash01(cx, cz, salt + 7) - 0.5) * 2, v = System.Math.Sin(a) * k * 0.8 + r * 0.5 * (Hash01(cx, cz, salt + 8) - 0.5) * 2;
                // On the slanted top: its height falls with u by the slant over the stone's own width.
                At(cx, cz, top - slant * 0.5 - (slant > 0 ? slant * 0.5 * u / System.Math.Max(0.2, _rowR[2]) : 0) + 0.016, u, v, out x, out y, out z);
            }
            P(0, out double ax, out double ay, out double az); P(1, out double bx, out double by, out double bz); P(2, out double dx, out double dy, out double dz);
            P(3, out double ex, out double ey, out double ez); P(4, out double fx, out double fy, out double fz); P(5, out double gx, out double gy, out double gz);
            Face(ax, ay, az, bx, by, bz, dx, dy, dz, ex, ey, ez, Moss, 0f, Below(cx, cz));
            Face(ax, ay, az, ex, ey, ez, fx, fy, fz, gx, gy, gz, MossDark, 0f, Below(cx, cz));
        }

        /// <summary>A point well under the cell: what lies on a stone looks away from it.</summary>
        Vector3 Below(int cx, int cz) => SimSpace.ToWorld(cx + 0.5, H(cx, cz) - 4, cz + 0.5);

        /// <summary>A flat face from four corners in order, looking away from 'centre' (world space).</summary>
        void Face(double ax, double ay, double az, double bx, double by, double bz, double cx, double cy, double cz, double dx, double dy, double dz, Color32 col, float line, Vector3 centre)
        {
            Vector3 a = SimSpace.ToWorld(ax, ay, az), b = SimSpace.ToWorld(bx, by, bz), c = SimSpace.ToWorld(cx, cy, cz), d = SimSpace.ToWorld(dx, dy, dz);
            Vector3 n = Vector3.Cross(c - a, d - b);
            if (n.sqrMagnitude < 1e-12f) return;
            n = n.normalized;
            if (Vector3.Dot(n, (a + b + c + d) * 0.25f - centre) < 0f) n = -n;
            QuadSim(ax, ay, az, bx, by, bz, cx, cy, cz, dx, dy, dz, n.x, n.y, -n.z, col, line, centre);
        }
    }
}
