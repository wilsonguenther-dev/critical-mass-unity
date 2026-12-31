using System;
using System.Collections.Generic;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// Where the whole-match film's player walks and stands. Reads the match, never writes it: the answers become key presses
    /// (DemoTour.WholeMatch). No UnityEngine here, so the route can be played against the rules without the engine.
    /// </summary>
    public sealed class TourRoute
    {
        readonly List<PointXZ> _goals = new List<PointXZ>();
        FlowField _field;
        int _version = -1;
        int _stuckTick;
        double _stuckX, _stuckZ;
        int _sideUntil = -1, _side = 1;

        /// <summary>The walk has goals it can reach from here.</summary>
        public bool Possible { get; private set; }

        public void Start(World w, int me, List<PointXZ> goals)
        {
            _goals.Clear();
            _goals.AddRange(goals);
            _version = -1;
            _sideUntil = -1;
            _stuckTick = w.Tick;
            _stuckX = w.X[me];
            _stuckZ = w.Z[me];
            Refresh(w);
            double d = DistanceAt(w, me);
            Possible = _goals.Count > 0 && !double.IsPositiveInfinity(d);
        }

        void Refresh(World w)
        {
            if (_version == w.GridVersion && _field != null) return;
            _version = w.GridVersion;
            _field = FlowField.ComputeFlowField(w.Map, _goals, _field);
        }

        double DistanceAt(World w, int me)
        {
            int cx = (int)Math.Floor(w.X[me]), cz = (int)Math.Floor(w.Z[me]);
            if (cx < 0 || cz < 0 || cx >= w.Map.Width || cz >= w.Map.Height) return double.PositiveInfinity;
            double best = _field.Dist[cz * w.Map.Width + cx];
            if (!double.IsPositiveInfinity(best)) return best;
            // Standing with the middle over an edge: the best square beside it.
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = cx + dx, nz = cz + dz;
                    if (nx < 0 || nz < 0 || nx >= w.Map.Width || nz >= w.Map.Height) continue;
                    best = Math.Min(best, _field.Dist[nz * w.Map.Width + nx]);
                }
            return best;
        }

        /// <summary>
        /// The way to press the keys now, in sim x and z (not normalised). True when he stands on a goal square. jump: he has not
        /// got anywhere for half a second and should hop and step aside.
        /// </summary>
        public bool Step(World w, int me, out double dx, out double dz, out bool jump)
        {
            jump = false;
            Refresh(w);
            double x = w.X[me], z = w.Z[me];
            int cx = (int)Math.Floor(x), cz = (int)Math.Floor(z), W = w.Map.Width;
            bool inside = cx >= 0 && cz >= 0 && cx < W && cz < w.Map.Height;
            double here = inside ? _field.Dist[cz * W + cx] : double.PositiveInfinity, tx, tz;
            if (here <= 0)
            {
                dx = cx + 0.5 - x;
                dz = cz + 0.5 - z;
                if (dx * dx + dz * dz < 0.3 * 0.3) { dx = dz = 0; return true; }
                return false;
            }
            if (FlowField.SampleFlowDir(_field, w.Map, x, z, out double fx, out double fz))
            {
                tx = cx + 0.5 + Math.Sign(fx);
                tz = cz + 0.5 + Math.Sign(fz);
            }
            else
            {
                tx = x; tz = z;
                double best = double.PositiveInfinity;
                for (int oz = -1; oz <= 1; oz++)
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        int nx = cx + ox, nz = cz + oz;
                        if (nx < 0 || nz < 0 || nx >= W || nz >= w.Map.Height || !(_field.Dist[nz * W + nx] < best)) continue;
                        best = _field.Dist[nz * W + nx];
                        tx = nx + 0.5;
                        tz = nz + 0.5;
                    }
            }
            dx = tx - x;
            dz = tz - z;
            if (w.Tick - _stuckTick >= 15)
            {
                double mx = x - _stuckX, mz = z - _stuckZ;
                if (mx * mx + mz * mz < 0.3 * 0.3 && w.Tick >= _sideUntil) { _side = -_side; _sideUntil = w.Tick + 12; jump = true; }
                _stuckTick = w.Tick;
                _stuckX = x;
                _stuckZ = z;
            }
            if (w.Tick < _sideUntil)
            {
                double t = dx;
                dx = dx * 0.4 - dz * _side;
                dz = dz * 0.4 + t * _side;
            }
            return false;
        }

        // ---------------------------------------------------------------- places

        /// <summary>Middles of the walkable squares between near and far from a point that also pass the test.</summary>
        public static List<PointXZ> Around(World w, double x, double z, double near, double far, Func<double, double, bool> also = null)
        {
            var list = new List<PointXZ>();
            for (int cz = (int)Math.Floor(z - far); cz <= z + far; cz++)
                for (int cx = (int)Math.Floor(x - far); cx <= x + far; cx++)
                {
                    double px = cx + 0.5, pz = cz + 0.5, d = Math.Sqrt((px - x) * (px - x) + (pz - z) * (pz - z));
                    if (d < near || d > far || !MapGrid.IsWalkable(w.Map, cx, cz) || (also != null && !also(px, pz))) continue;
                    list.Add(new PointXZ(px, pz));
                }
            return list;
        }

        /// <summary>The standing pillar nearest the player, or -1.</summary>
        public static int Pillar(World w, int me)
        {
            DecorationDef[] all = w.Map.Decorations;
            int best = -1;
            double bestD = double.PositiveInfinity;
            for (int k = 0; all != null && k < all.Length; k++)
            {
                if (w.Topple.Fallen[k] != Topple.Standing) continue;
                double dx = all[k].Cx + 0.5 - w.X[me], dz = all[k].Cz + 0.5 - w.Z[me], d = dx * dx + dz * dz;
                if (d < bestD) { bestD = d; best = k; }
            }
            return best;
        }

        /// <summary>Where to stand so that a hit pushes pillar k the wanted way (Topple.Ramp or Topple.Block).</summary>
        public static List<PointXZ> PillarStand(World w, int k, int mode)
        {
            DecorationDef d = w.Map.Decorations[k];
            CellDir push = Topple.Dir(d, mode);
            double bx = d.Cx + 0.5, bz = d.Cz + 0.5;
            return Around(w, bx, bz, 0.9, 1.9, (x, z) =>
            {
                double vx = bx - x, vz = bz - z, len = Math.Sqrt(vx * vx + vz * vz);
                return Topple.ModeFor(d, x, z) == mode && (vx * push.Dx + vz * push.Dz) / len > 0.85;
            });
        }

        /// <summary>The ground at the far end of a pillar that fell as a ramp.</summary>
        public static List<PointXZ> RampEnd(World w, int k)
        {
            DecorationDef d = w.Map.Decorations[k];
            double len = w.Config.Abilities.Topple.LengthCells;
            return Around(w, d.Cx + 0.5 + d.Ramp.Dx * (len + 2), d.Cz + 0.5 + d.Ramp.Dz * (len + 2), 0, 1.5);
        }

        /// <summary>How many squares of the strip where pillar k fell are of this type.</summary>
        public static int Strip(World w, int k, int mode, byte type)
        {
            var cells = new int[Topple.FootprintMax(w.Config)];
            DecorationDef d = w.Map.Decorations[k];
            int n = Topple.Footprint(w.Config, w.Map, d, Topple.Dir(d, mode), cells), c = 0;
            for (int i = 0; i < n; i++) if (w.Map.Cells[cells[i]] == type) c++;
            return c;
        }

        /// <summary>The nearest node of a kind that has something left, or -1.</summary>
        public static int Node(World w, int me, NodeKind kind)
        {
            int best = -1;
            double bestD = double.PositiveInfinity;
            for (int i = 0; i < w.Nodes.Length; i++)
            {
                ResourceNode n = w.Nodes[i];
                if (n.Kind != kind || n.Charges <= 0) continue;
                double dx = n.X - w.X[me], dz = n.Z - w.Z[me], d = dx * dx + dz * dz;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        /// <summary>The nearest living enemy who is not on his own start pad (nobody can be hurt there), or -1.</summary>
        public static int Enemy(World w, int me)
        {
            int best = -1;
            double bestD = double.PositiveInfinity;
            TeamId mine = w.Actors[me].Team;
            for (int i = 0; i < w.ActorCount; i++)
            {
                if (w.Actors[i].Team == mine || !w.Actors[i].Alive) continue;
                PadDef pad = w.Map.Pads[(int)w.Actors[i].Team];
                double px = w.X[i] - pad.X, pz = w.Z[i] - pad.Z;
                if (px * px + pz * pz < 16) continue;
                double dx = w.X[i] - w.X[me], dz = w.Z[i] - w.Z[me], d = dx * dx + dz * dz;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        /// <summary>The nearest bridge square the player may dig, that he can stand beside. False: none.</summary>
        public static bool BridgeSquare(World w, int me, out int cx, out int cz)
        {
            var all = new List<(double D, int X, int Z)>();
            for (int z = 0; z < w.Map.Height; z++)
                for (int x = 0; x < w.Map.Width; x++)
                    if (w.Map.Cells[z * w.Map.Width + x] == Cell.Bridge)
                        all.Add(((x + 0.5 - w.X[me]) * (x + 0.5 - w.X[me]) + (z + 0.5 - w.Z[me]) * (z + 0.5 - w.Z[me]), x, z));
            all.Sort((a, b) => a.D != b.D ? a.D.CompareTo(b.D) : a.Z != b.Z ? a.Z.CompareTo(b.Z) : a.X.CompareTo(b.X));
            for (int i = 0; i < all.Count && i < 80; i++)
            {
                (cx, cz) = (all[i].X, all[i].Z);
                if (all[i].D > 9 && Terraform.DigRefusal(w, cx, cz) == 0 && DigStand(w, cx, cz).Count >= 3) return true;
            }
            cx = cz = -1;
            return false;
        }

        /// <summary>Level ground for the Builder's film: two walls of three squares in a row along z, and he two units beside them. Side: +1 = the
        /// walls stand to his +x, -1 = to his -x.</summary>
        public readonly struct WallPlace
        {
            public readonly int Cx, Cz, Side;
            public WallPlace(int cx, int cz, int side) { Cx = cx; Cz = cz; Side = side; }
            public double WallX => Cx + 0.5;
            public double StandX => Cx + 0.5 - 2 * Side;
            /// <summary>The middle of wall k (0 or 1), and where he stands for it.</summary>
            public double WallZ(int k) => Cz + 0.5 + 3 * k;
            public double StandZ(int k) => WallZ(k);
        }

        /// <summary>Every such place where the rules allow both walls and nothing is raised, dug or in the way (KeepsWays aside).</summary>
        public static IEnumerable<WallPlace> WallPlaces(World w, int me, int side)
        {
            bool Level(int x, int z) => x >= 0 && z >= 0 && x < w.Map.Width && z < w.Map.Height && w.Map.Cells[z * w.Map.Width + x] == Cell.Floor
                                        && (w.Map.Lift == null || w.Map.Lift[z * w.Map.Width + x] == 0);
            for (int cz = 0; cz < w.Map.Height; cz++)
                for (int cx = 0; cx < w.Map.Width; cx++)
                {
                    bool ok = true;
                    for (int dz = -2; dz <= 5 && ok; dz++)
                        for (int k = -1; k <= 3 && ok; k++) ok = Level(cx - side * k, cz + dz);
                    for (int dz = -1; dz <= 4 && ok; dz++) ok = BuilderWalls.CellRefusal(w, cx, cz + dz, w.Config.Depth.Build.HillKeepout, me) == 0;
                    if (ok) yield return new WallPlace(cx, cz, side);
                }
        }

        /// <summary>Both teams can still walk everywhere with these two walls up.</summary>
        public static bool KeepsWays(World w, in WallPlace p) => BuilderWalls.RouteOk(w, p.Cx, p.Cz, 0, 1, 3) && BuilderWalls.RouteOk(w, p.Cx, p.Cz + 3, 0, 1, 3);

        /// <summary>Where to stand to dig a square without standing on it.</summary>
        public static List<PointXZ> DigStand(World w, int cx, int cz) => Around(w, cx + 0.5, cz + 0.5, 1.3, 1.75);

        /// <summary>The next bridge square (or square of this type) to dig from where he stands: beside one already dug, in reach and allowed. False: none.</summary>
        public static bool NextSquare(World w, int me, List<(int X, int Z)> dug, out int cx, out int cz, byte type = Cell.Bridge)
        {
            double reach = w.Config.Abilities.MinerTerraform.Reach;
            foreach ((int X, int Z) d in dug)
                for (int k = 0; k < 4; k++)
                {
                    cx = d.X + (k == 0 ? 1 : k == 1 ? -1 : 0);
                    cz = d.Z + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (cx < 0 || cz < 0 || cx >= w.Map.Width || cz >= w.Map.Height || w.Map.Cells[cz * w.Map.Width + cx] != type) continue;
                    if (Terraform.CircleHitsCell(w.X[me], w.Z[me], reach, cx, cz) && Terraform.DigRefusal(w, cx, cz) == 0) return true;
                }
            cx = cz = -1;
            return false;
        }
    }
}
