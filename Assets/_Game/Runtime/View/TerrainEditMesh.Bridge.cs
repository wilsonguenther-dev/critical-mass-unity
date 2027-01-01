using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Maps;
using UnityEngine;

namespace CriticalMass.Runtime.View
{
    /// <summary>
    /// A bridge square dug out and put back. The scenery shader cuts the deck itself (DugBridges); this draws what the cut leaves:
    /// <list type="bullet">
    /// <item>HOLE: the torn ends of the deck's own boards reaching in from every side that still carries, each split in two with
    /// pale fresh wood where it broke, two snapped beams along the bridge, the cut deck's edge, and below it a dark drop: walls
    /// that go from wood to near black, and a floor so dark that the square reads as a hole against the bright sky under a
    /// bridge. A few splinters lie on the boards round it.</item>
    /// <item>MENDED: new, paler boards laid across the bridge over the hole, a little uneven, two nails at each end, two bearers.</item>
    /// </list>
    /// Boards follow the bridge's own direction (BridgeSpans), so a slanted bridge breaks along its own boards. Nothing reaches
    /// further into the hole than <see cref="StubMost"/> or further out of it than the ragged edge: the square stays the square
    /// the Sim opened.
    /// </summary>
    public sealed partial class TerrainEditMesh
    {
        /// <summary>A torn board's shortest and longest reach into the hole (u), its width and how far it starts under the deck beside it.</summary>
        public const float StubLeast = 0.08f, StubMost = 0.25f, BoardWide = 0.25f, StubRoot = 0.14f;
        /// <summary>The drop: deep in the middle of a bridge, shallow at its open side (a deep one would show under the deck from outside).</summary>
        public const float DropDeep = 0.9f, DropShallow = 0.36f;
        /// <summary>HitLooks2: no drop and no floor, only the cut edge of the deck, this deep (5 pixels at 1080 from the match camera).</summary>
        public const float CutEdge = 0.12f;
        public const int MaxTrisPerBridgeHole = 420, MaxTrisPerMendedSquare = 170;

        /// <summary>Bridge squares drawn as a hole, their torn boards, and the squares mended, in the last Build.</summary>
        public int BridgeHoles, TornBoards;

        static readonly Color32 Fresh = C(236, 192, 130), FreshSide = C(196, 144, 88), NewBoard = C(214, 164, 104), Nail = C(74, 66, 62),
            CutDeck = C(112, 72, 46), Under = C(82, 56, 44), Dark = C(44, 34, 42), Bottom = C(20, 18, 30);

        /// <summary>The spans are the island map's: any other map is read cell by cell.</summary>
        const int MapWide = 112;
        double _ux, _uz, _vx, _vz;   // along the bridge and across it (sim)

        /// <summary>Along the bridge at a cell: the painted span that passes nearest, else the longer run of bridge cells.</summary>
        void BridgeWay(int cx, int cz)
        {
            double best = 2.6, x = cx + 0.5, z = cz + 0.5;
            bool found = false;
            if (_w == MapWide)
                for (int i = 0; i < BridgeSpans.All.Count; i++)
                {
                    BridgeSpan s = BridgeSpans.All[i];
                    double t = System.Math.Max(0, System.Math.Min(s.Len, (x - s.X0) * s.Ux + (z - s.Z0) * s.Uz));
                    double dx = x - s.X0 - s.Ux * t, dz = z - s.Z0 - s.Uz * t, d = System.Math.Sqrt(dx * dx + dz * dz);
                    if (d >= best) continue;
                    best = d; _ux = s.Ux; _uz = s.Uz; found = true;
                }
            if (!found) { bool along = AlongX(cx, cz, 2); _ux = along ? 1 : 0; _uz = along ? 0 : 1; }
            _vx = -_uz; _vz = _ux;
        }

        DugBridges.State BridgeAt(int cx, int cz) => In(cx, cz) ? DugBridges.Of(Was(cx, cz), Cur(cx, cz)) : DugBridges.State.Whole;

        /// <summary>Something to stand on (or to break off from) at a cell.</summary>
        bool Carries(int cx, int cz) => Cur(cx, cz) == Cell.Bridge || TerrainEdits.Land(Cur(cx, cz));

        /// <summary>Not open to the sky at its side: every cell round it is, or was, bridge or land.</summary>
        double DropOf(int cx, int cz)
        {
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
                if (Was(cx + dx, cz + dz) != Cell.Bridge && !TerrainEdits.Land(Was(cx + dx, cz + dz))) return DropShallow;
            return DropDeep;
        }

        /// <summary>
        /// The part of the line (middle of the cell + a along (ax, az)) that lies in the cell, running in direction (bx, bz):
        /// from b0 to b1. False when it misses the cell.
        /// </summary>
        static bool Across(double a, double ax, double az, double bx, double bz, out double b0, out double b1)
        {
            b0 = -2; b1 = 2;
            return Slab1(a * ax, bx, ref b0, ref b1) && Slab1(a * az, bz, ref b0, ref b1) && b1 - b0 > 1e-6;
        }

        static bool Slab1(double at, double dir, ref double b0, ref double b1)
        {
            if (System.Math.Abs(dir) < 1e-9) return System.Math.Abs(at) < 0.5;
            double p = (-0.5 - at) / dir, q = (0.5 - at) / dir;
            b0 = System.Math.Max(b0, System.Math.Min(p, q));
            b1 = System.Math.Min(b1, System.Math.Max(p, q));
            return b1 > b0;
        }

        void BridgeHole(int cx, int cz)
        {
            BridgeHoles++;
            BridgeWay(cx, cz);
            double top = H(cx, cz), mx = cx + 0.5, mz = cz + 0.5;
            Drop(cx, cz, top);
            // The torn boards: they lie across the bridge.
            for (int k = -3; k <= 3; k++)
            {
                double a = (k + 0.5 * ((cx + cz) & 1)) * BoardWide;
                if (!Across(a, _ux, _uz, _vx, _vz, out double b0, out double b1) || b1 - b0 < 0.2) continue;
                Stub(cx, cz, mx + _ux * a + _vx * b0, mz + _uz * a + _vz * b0, _vx, _vz, _ux, _uz, top, b1 - b0, k * 2 + 20, false);
                Stub(cx, cz, mx + _ux * a + _vx * b1, mz + _uz * a + _vz * b1, -_vx, -_vz, _ux, _uz, top, b1 - b0, k * 2 + 21, false);
            }
            // The beams under them, along the bridge, snapped a little further in.
            for (int k = -1; k <= 1; k += 2)
            {
                double b = k * 0.27;
                if (!Across(b, _vx, _vz, _ux, _uz, out double a0, out double a1) || a1 - a0 < 0.4) continue;
                Stub(cx, cz, mx + _vx * b + _ux * a0, mz + _vz * b + _uz * a0, _ux, _uz, _vx, _vz, top - 0.13, a1 - a0, k + 50, true);
                Stub(cx, cz, mx + _vx * b + _ux * a1, mz + _vz * b + _uz * a1, -_ux, -_uz, _vx, _vz, top - 0.13, a1 - a0, k + 53, true);
            }
            // Splinters on the deck beside it.
            for (int s = 0; s < 4; s++)
            {
                int nx = cx + DX[s], nz = cz + DZ[s];
                if (Cur(nx, nz) != Cell.Bridge || Hash01(cx, cz, 1201 + s) < 0.3) continue;
                double x = mx + DX[s] * 0.68 + (DX[s] == 0 ? (Hash01(cx, cz, 1211 + s) - 0.5) * 0.7 : 0);
                double z = mz + DZ[s] * 0.68 + (DZ[s] == 0 ? (Hash01(cx, cz, 1211 + s) - 0.5) * 0.7 : 0);
                double t = Hash01(cx, cz, 1221 + s) * System.Math.PI, c = System.Math.Cos(t), n = System.Math.Sin(t);
                Timber(x, z, c, n, 0.05 + 0.06 * Hash01(cx, cz, 1231 + s), 0.022, H(nx, nz) + 0.035, 0.03, s % 2 == 0 ? Fresh : FreshSide, FreshSide);
            }
        }

        /// <summary>
        /// One torn board (or beam) coming in from the hole's edge at (ex, ez) in direction (dx, dz), its width along (wx, wz): two
        /// halves of different length, each narrowing and dipping a little, with pale fresh wood at the break.
        /// </summary>
        void Stub(int cx, int cz, double ex, double ez, double dx, double dz, double wx, double wz, double top, double room, int salt, bool beam)
        {
            int nx = (int)System.Math.Floor(ex - dx * 0.06), nz = (int)System.Math.Floor(ez - dz * 0.06);
            if (nx == cx && nz == cz || !Carries(nx, nz)) return;
            TornBoards++;
            double half = beam ? 0.075 : BoardWide * 0.5 - 0.012, thick = beam ? 0.13 : 0.075;
            double lift = beam ? 0 : 0.016;   // a hair over the deck: it covers the cut's own edge
            Color32 old = Jit(beam ? BoardDark : Board, cx, cz, 1240 + salt);
            double long0 = StubLeast + (StubMost - StubLeast) * Hash01(cx, cz, 1260 + salt), long1 = StubLeast + (StubMost - StubLeast) * Hash01(cx, cz, 1280 + salt);
            if (beam) { long0 = System.Math.Min(StubMost, long0 + 0.1); long1 = System.Math.Min(StubMost, long1 + 0.1); }
            double most = room * 0.36;
            for (int h = 0; h < 2; h++)
            {
                double len = System.Math.Min(most, h == 0 ? long0 : long1);
                double w0 = h == 0 ? -half : 0, w1 = h == 0 ? 0 : half;
                double tip = (h == 0 ? 0.62 : 0.38) + 0.2 * (Hash01(cx, cz, 1300 + salt + h) - 0.5), wt = w0 + (w1 - w0) * tip;
                double q = 0.045, dip = 0.02 + 0.05 * Hash01(cx, cz, 1320 + salt + h), y0 = top + lift, y1 = y0 - dip;
                double bodyEnd = System.Math.Max(0.02, len - 0.09);
                // a: the root's two corners, b: where the old skin ends, c: the point of the break
                double ax = ex - dx * StubRoot + wx * w0, az = ez - dz * StubRoot + wz * w0, bx = ex - dx * StubRoot + wx * w1, bz = ez - dz * StubRoot + wz * w1;
                double cx0 = ex + dx * bodyEnd + wx * w0, cz0 = ez + dz * bodyEnd + wz * w0, cx1 = ex + dx * (bodyEnd - q) + wx * w1, cz1 = ez + dz * (bodyEnd - q) + wz * w1;
                double t0x = ex + dx * len + wx * (wt - 0.02), t0z = ez + dz * len + wz * (wt - 0.02), t1x = ex + dx * len + wx * (wt + 0.02), t1z = ez + dz * len + wz * (wt + 0.02);
                Vector3 mid = SimSpace.ToWorld(ex, top - thick * 0.5, ez);
                QuadSim(ax, y0, az, bx, y0, bz, cx1, y1, cz1, cx0, y1, cz0, 0, 1, 0, old, 1f, mid);
                QuadSim(cx0, y1, cz0, cx1, y1, cz1, t1x, y1 - 0.012, t1z, t0x, y1 - 0.012, t0z, 0, 1, 0, Fresh, 1f, mid);
                // the two broken faces (they look into the hole and to the side) and the board's outer edge
                QuadSim(cx0, y1, cz0, t0x, y1 - 0.012, t0z, t0x, y1 - thick, t0z, cx0, y1 - thick, cz0, dx * 0.6 - wx * 0.6, 0.5, dz * 0.6 - wz * 0.6, FreshSide, 1f, mid);
                QuadSim(cx1, y1, cz1, t1x, y1 - 0.012, t1z, t1x, y1 - thick, t1z, cx1, y1 - thick, cz1, dx * 0.6 + wx * 0.6, 0.5, dz * 0.6 + wz * 0.6, FreshSide, 1f, mid);
                double sx = h == 0 ? ax : bx, sz = h == 0 ? az : bz, fx = h == 0 ? cx0 : cx1, fz = h == 0 ? cz0 : cz1, o = h == 0 ? -1 : 1;
                QuadSim(sx, y0, sz, fx, y1, fz, fx, y1 - thick, fz, sx, y0 - thick, sz, wx * o, 0.2, wz * o, BoardDark, 1f, mid);
            }
        }

        /// <summary>The drop under the hole: the cut deck, then wood going to black, and a near-black floor. No lines on it.</summary>
        void Drop(int cx, int cz, double top)
        {
            const double e = 0.11;   // just past the ragged cut, under the boards that stay
            double deep = DropOf(cx, cz), yf = top - deep;
            bool w = Holds(cx, cz, 0), o = Holds(cx, cz, 1), n = Holds(cx, cz, 2), s = Holds(cx, cz, 3);
            // An open side has no wall, and the floor stays back from it, so nothing hangs out under the bridge.
            double x0 = cx + (w ? -e : OpenBack(cx, cz, 0)), x1 = cx + 1 - (o ? -e : OpenBack(cx, cz, 1));
            double z0 = cz + (n ? -e : OpenBack(cx, cz, 2)), z1 = cz + 1 - (s ? -e : OpenBack(cx, cz, 3));
            bool open = HitLooks2.On;   // through a bridge one sees the sky
            if (!open) QuadSim(x0, yf, z0, x1, yf, z0, x1, yf, z1, x0, yf, z1, 0, 1, 0, Bottom, 0f, default);
            for (int k = 0; k < 4; k++)
            {
                if (!Holds(cx, cz, k)) continue;
                double ax = k == 1 ? x1 : x0, bx = k == 0 ? x0 : x1, az = k == 3 ? z1 : z0, bz = k == 2 ? z0 : z1;
                double y = top - 0.015;
                if (open)
                {
                    double ym = top - 0.07, ye = top - CutEdge;
                    QuadSim(ax, y, az, bx, y, bz, bx, ym, bz, ax, ym, az, -DX[k] * 0.5, 0.6, -DZ[k] * 0.5, CutDeck, 0f, default);
                    QuadSim(ax, ym, az, bx, ym, bz, bx, ye, bz, ax, ye, az, -DX[k] * 0.5, 0.6, -DZ[k] * 0.5, Dark, 0f, default);
                    continue;
                }
                for (int band = 0; band < 3; band++)
                {
                    double d = band == 0 ? 0.13 : band == 1 ? System.Math.Min(0.3, deep) : deep, yb = top - d;
                    if (yb >= y - 1e-4) continue;
                    QuadSim(ax, y, az, bx, y, bz, bx, yb, bz, ax, yb, az, -DX[k] * 0.5, 0.6, -DZ[k] * 0.5, band == 0 ? CutDeck : band == 1 ? Under : Dark, 0f, default);
                    y = yb;
                }
            }
        }

        /// <summary>Side s of a hole has something that carries: it gets a wall.</summary>
        bool Holds(int cx, int cz, int s) => Carries(cx + DX[s], cz + DZ[s]);
        /// <summary>How far the floor stays back from a side without one: none where the next square is a hole too.</summary>
        double OpenBack(int cx, int cz, int s) => BridgeAt(cx + DX[s], cz + DZ[s]) == DugBridges.State.Hole ? 0 : 0.16;

        /// <summary>A bridge square put back: new boards across the bridge, proud of the old deck by less than a finger.</summary>
        void MendedBridge(int cx, int cz)
        {
            PatchCells++;
            BridgeWay(cx, cz);
            double top = H(cx, cz), mx = cx + 0.5, mz = cz + 0.5;
            for (int k = -3; k <= 3; k++)
            {
                double a = (k + 0.5 * ((cx + cz) & 1)) * BoardWide, b0 = 9, b1 = -9;
                for (int e = -1; e <= 1; e++)   // both edges and the middle: the boards cover the square's corners as well
                    if (Across(a + e * BoardWide * 0.49, _ux, _uz, _vx, _vz, out double p, out double q)) { b0 = System.Math.Min(b0, p); b1 = System.Math.Max(b1, q); }
                if (b1 - b0 < 0.12) continue;
                b0 -= 0.1 + 0.05 * Hash01(cx, cz, 1340 + k); b1 += 0.1 + 0.05 * Hash01(cx, cz, 1350 + k);
                double mid = (b0 + b1) * 0.5, y = top + 0.022 + 0.022 * Hash01(cx, cz, 1360 + k);
                double lean = (Hash01(cx, cz, 1370 + k) - 0.5) * 0.05, bx = _vx + _ux * lean, bz = _vz + _uz * lean;
                Timber(mx + _ux * a + _vx * mid, mz + _uz * a + _vz * mid, bx, bz, (b1 - b0) * 0.5, BoardWide * 0.5 - 0.014, y, 0.085, Jit(NewBoard, cx, cz, 1380 + k), FreshSide);
                for (int s = -1; s <= 1; s += 2)
                {
                    double nb = mid + s * ((b1 - b0) * 0.5 - 0.07), nx = mx + _ux * a + _vx * nb, nz = mz + _uz * a + _vz * nb, r = 0.017;
                    QuadSim(nx - r, y + 0.004, nz - r, nx + r, y + 0.004, nz - r, nx + r, y + 0.004, nz + r, nx - r, y + 0.004, nz + r, 0, 1, 0, Nail, 0f, default);
                }
            }
            for (int k = -1; k <= 1; k += 2)
                Timber(mx + _vx * k * 0.27, mz + _vz * k * 0.27, _ux, _uz, 0.56, 0.06, top - 0.07, 0.13, BoardDark, BoardDark);
        }

        /// <summary>A lying timber: middle (x, z), along (dx, dz) with half length l and half width w, its top at y, t thick. 10 triangles.</summary>
        void Timber(double x, double z, double dx, double dz, double l, double w, double y, double t, Color32 col, Color32 side)
        {
            double lx = dx * l, lz = dz * l, wx = -dz * w, wz = dx * w, yb = y - t;
            Vector3 c = SimSpace.ToWorld(x, y - t * 0.5, z);
            double ax = x - lx - wx, az = z - lz - wz, bx = x + lx - wx, bz = z + lz - wz, cx = x + lx + wx, cz = z + lz + wz, ex = x - lx + wx, ez = z - lz + wz;
            QuadSim(ax, y, az, bx, y, bz, cx, y, cz, ex, y, ez, 0, 1, 0, col, 1f, c);
            QuadSim(ax, y, az, bx, y, bz, bx, yb, bz, ax, yb, az, dz, 0, -dx, side, 1f, c);
            QuadSim(ex, y, ez, cx, y, cz, cx, yb, cz, ex, yb, ez, -dz, 0, dx, side, 1f, c);
            QuadSim(ax, y, az, ex, y, ez, ex, yb, ez, ax, yb, az, -dx, 0, -dz, side, 1f, c);
            QuadSim(bx, y, bz, cx, y, cz, cx, yb, cz, bx, yb, bz, dx, 0, dz, side, 1f, c);
        }
    }
}
