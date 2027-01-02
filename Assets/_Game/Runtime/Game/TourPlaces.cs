using System;
using System.Collections.Generic;
using CriticalMass.Sim;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// Where the camera stops of -tourPart put people (DemoTour.Cameras): ground to dig, ground to blow up, room for a row of fighters,
    /// ground, bridge and edge for the kaiju's slam. Pure: it reads the World and changes nothing. Every list is in the same order on
    /// every run of one map, nearest the hill first, its places well apart, so two builds film the same places.
    /// </summary>
    public static class TourPlaces
    {
        /// <summary>A place to look at, its square, and where the fighter who works on it stands.</summary>
        public readonly struct Spot
        {
            public readonly double X, Z, StandX, StandZ;
            public int Cx => (int)Math.Floor(X);
            public int Cz => (int)Math.Floor(Z);
            public Spot(double x, double z, double standX, double standZ) { X = x; Z = z; StandX = standX; StandZ = standZ; }
        }

        public enum SlamGround { Ground, Bridge, Edge }

        /// <summary>Most places a list holds, and how far apart they are.</summary>
        public const int Most = 8;
        const double Apart = 4;
        const double PadRoom = 5, ShrineRoom = 6, CorruptRoom = 9;   // on the dark island nothing can be judged

        /// <summary>Squares to dig, with him beside or behind the hole as the camera sees it, never before it. up = the way up the screen in
        /// sim units. Floor squares lie on open ground. also: a further test on the square.</summary>
        public static List<Spot> Digs(World w, int me, byte type, double upX, double upZ, Func<int, int, bool> also = null)
        {
            return Pick(w, (x, z, cx, cz) =>
            {
                if (w.Map.Cells[cz * w.Map.Width + cx] != type || (also != null && !also(cx, cz))) return null;
                if (type == Cell.Floor && !(All(w, x, z, 3, t => t == Cell.Floor) && MayGoBack(w, cx, cz))) return null;
                if (Terraform.DigRefusalBeforeRoute(w, cx, cz) != 0) return null;
                if (!Aside(TourRoute.DigStand(w, cx, cz), x, z, upX, upZ, out PointXZ s)) return null;
                return Terraform.DigRefusal(w, cx, cz) == 0 ? new Spot(x, z, s.X, s.Z) : (Spot?)null;
            });
        }

        /// <summary>What is dug here and one square round it may be put back: near the hill the ground may be dug, but nothing built.</summary>
        static bool MayGoBack(World w, int cx, int cz)
        {
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                    if (Terraform.LiftDig(w, cx + dx, cz + dz) && TerrainHeight.StackRefusal(w, cx + dx, cz + dz) == BuilderWalls.RefusedKeepOut) return false;
            return true;
        }

        /// <summary>Open ground for a charge, and a place to throw it from: aside, a throw away, nothing between.</summary>
        public static List<Spot> Craters(World w, double upX, double upZ)
        {
            return Pick(w, (x, z, cx, cz) =>
            {
                if (!All(w, x, z, 3.2, t => t == Cell.Floor) || Terraform.VoidDigRefusal(w, cx, cz) != 0) return null;
                List<PointXZ> from = TourRoute.Around(w, x, z, 3.6, 4.4, (px, pz) => SegmentClear.Clear(w.Map, px, pz, x, z));
                return Aside(from, x, z, upX, upZ, out PointXZ s) ? new Spot(x, z, s.X, s.Z) : (Spot?)null;
            });
        }

        /// <summary>Walls of the map that a Miner breaks, those round the hill or those at the shrine, each with the floor before it that he strikes from and room to
        /// step aside; the side nearest the camera where there is a choice.</summary>
        public static List<Spot> MapWalls(World w, bool shrine, double upX, double upZ)
        {
            MapDef m = w.Map;
            double Far(double x, double z, double px, double pz) => (x - px) * (x - px) + (z - pz) * (z - pz);
            var all = new List<(double D, int Cell, Spot At)>();
            for (int i = 0; i < m.Cells.Length; i++)
            {
                if (m.Cells[i] != Cell.BreakableIntact) continue;
                double x = i % m.Width + 0.5, z = i / m.Width + 0.5, hill = Far(x, z, m.Hill.X, m.Hill.Z), egg = Far(x, z, m.Shrine.X, m.Shrine.Z);
                if (egg < hill != shrine) continue;
                Spot? at = Before(w, x, z, upX, upZ);
                if (at.HasValue) all.Add((shrine ? egg : hill, i, at.Value));
            }
            all.Sort((a, b) => a.D != b.D ? a.D.CompareTo(b.D) : a.Cell.CompareTo(b.Cell));
            var found = new List<Spot>();
            foreach ((double D, int Cell, Spot At) c in all)
                if (found.Count < Most && !found.Exists(f => Near(c.At.X, c.At.Z, f.X, f.Z, Apart))) found.Add(c.At);
            return found;
        }

        /// <summary>So far from the middle of a wall's cell stands who looks at it or strikes it.</summary>
        public const double Stand = 1.15;

        /// <summary>The floor before the cell with this middle, with room to step back and aside; the side nearest the camera where there is a choice.</summary>
        static Spot? Before(World w, double x, double z, double upX, double upZ)
        {
            MapDef m = w.Map;
            double best = double.PositiveInfinity;
            Spot? at = null;
            for (int k = 0; k < 4; k++)
            {
                int dx = k == 0 ? 1 : k == 1 ? -1 : 0, dz = k == 2 ? 1 : k == 3 ? -1 : 0;
                double up = dx * upX + dz * upZ;
                if (up >= best || !All(w, x + dx * 2.5, z + dz * 2.5, 1.6, MapGrid.IsWalkableType) || MapGrid.CellAt(m, (int)Math.Floor(x + dx), (int)Math.Floor(z + dz)) != Cell.Floor) continue;
                best = up;
                at = new Spot(x, z, x + dx * Stand, z + dz * Stand);
            }
            return at;
        }

        /// <summary>The pillars that still stand.</summary>
        public static List<Spot> Pillars(World w, double upX, double upZ)
        {
            var found = new List<Spot>();
            for (int k = 0; w.Map.Decorations != null && k < w.Map.Decorations.Length; k++)
                if (w.Topple.Fallen[k] == Topple.Standing && Before(w, w.Map.Decorations[k].Cx + 0.5, w.Map.Decorations[k].Cz + 0.5, upX, upZ) is Spot s) found.Add(s);
            return found;
        }

        /// <summary>Rock that never breaks, nearest to a wall of the hill that does.</summary>
        public static List<Spot> Rock(World w, double upX, double upZ)
        {
            MapDef m = w.Map;
            var found = new List<(double D, Spot At)>();
            foreach (Spot wall in MapWalls(w, false, upX, upZ))
                for (int cz = wall.Cz - 6; cz <= wall.Cz + 6; cz++)
                    for (int cx = wall.Cx - 6; cx <= wall.Cx + 6; cx++)
                        if (MapGrid.CellAt(m, cx, cz) == Cell.Wall && Before(w, cx + 0.5, cz + 0.5, upX, upZ) is Spot s) found.Add(((cx - wall.Cx) * (cx - wall.Cx) + (cz - wall.Cz) * (cz - wall.Cz), s));
            found.Sort((a, b) => a.D != b.D ? a.D.CompareTo(b.D) : a.At.Cz != b.At.Cz ? a.At.Cz.CompareTo(b.At.Cz) : a.At.Cx.CompareTo(b.At.Cx));
            return found.ConvertAll(f => f.At);
        }

        /// <summary>Middles of a row of n fighters, gap apart along the screen (right = to the right on the screen), all on open floor.</summary>
        public static List<Spot> Rows(World w, int n, double gap, double rightX, double rightZ)
        {
            return Pick(w, (x, z, cx, cz) =>
            {
                for (int k = 0; k < n; k++)
                {
                    PointXZ p = InRow(x, z, k, n, gap, rightX, rightZ);
                    if (!All(w, p.X, p.Z, 1.2, t => t == Cell.Floor)) return null;
                }
                return new Spot(x, z, x, z);
            });
        }

        /// <summary>The k-th of n places in a row around its middle, from left to right on the screen.</summary>
        public static PointXZ InRow(double x, double z, int k, int n, double gap, double rightX, double rightZ)
        {
            double by = (k - (n - 1) * 0.5) * gap;
            return new PointXZ(x + rightX * by, z + rightZ * by);
        }

        /// <summary>Places for the slam: open ground, the middle of a bridge, or ground with the drop close by. At each there is room round him for
        /// those he hits.</summary>
        public static List<Spot> Slams(World w, SlamGround what)
        {
            return Pick(w, (x, z, cx, cz) =>
            {
                byte t = w.Map.Cells[cz * w.Map.Width + cx];
                switch (what)
                {
                    case SlamGround.Ground:
                        if (t != Cell.Floor || !All(w, x, z, 4.2, MapGrid.IsWalkableType)) return null;
                        break;
                    case SlamGround.Bridge:
                        if (t != Cell.Bridge || !All(w, x, z, 1.1, MapGrid.IsWalkableType) || Share(w, x, z, 4, Cell.Void) < 0.35 || Share(w, x, z, 4, Cell.Floor) > 0.1) return null;
                        break;
                    default:
                        if (t != Cell.Floor || !All(w, x, z, 1.6, MapGrid.IsWalkableType) || Share(w, x, z, 4, Cell.Void) < 0.25 || Share(w, x, z, 4, Cell.Bridge) > 0) return null;
                        break;
                }
                return Round(w, x, z, 3).Count == 3 ? new Spot(x, z, x, z) : (Spot?)null;
            });
        }

        /// <summary>The middles of the longer planked bridges, all of them deck for 4 u each way along it.</summary>
        public static List<Spot> Bridges(World w)
        {
            var found = new List<Spot>();
            foreach (CriticalMass.Sim.Maps.BridgeSpan s in CriticalMass.Sim.Maps.BridgeSpans.All)
            {
                double x = (s.X0 + s.X1) * 0.5, z = (s.Z0 + s.Z1) * 0.5;
                bool deck = true;
                for (int k = -4; k <= 4 && deck; k++) deck = MapGrid.CellAt(w.Map, (int)Math.Floor(x + s.Ux * k), (int)Math.Floor(z + s.Uz * k)) == Cell.Bridge;
                if (deck && found.Count < Most) found.Add(new Spot(x, z, x, z));
            }
            return found;
        }

        /// <summary>n places round him that his slam reaches, as far from each other as the ground allows; fewer when there is no room.</summary>
        public static List<PointXZ> Round(World w, double x, double z, int n)
        {
            List<PointXZ> all = TourRoute.Around(w, x, z, 2.3, 4.2, (px, pz) => SegmentClear.Clear(w.Map, x, z, px, pz));
            all.Sort((a, b) =>
            {
                int by = Math.Atan2(a.Z - z, a.X - x).CompareTo(Math.Atan2(b.Z - z, b.X - x));
                return by != 0 ? by : a.X != b.X ? a.X.CompareTo(b.X) : a.Z.CompareTo(b.Z);
            });
            return Even(all, n);
        }

        /// <summary>One team's places in the crowd on the hill: side -1 = west of its middle, +1 = east.</summary>
        public static List<PointXZ> Crowd(World w, int side, int n)
        {
            HillDef h = w.Map.Hill;
            return Even(TourRoute.Around(w, h.X, h.Z, 1, 8, (x, z) => (x - h.X) * side > 0), n);
        }

        /// <summary>n of them, evenly through the list; all of them when there are fewer.</summary>
        static List<PointXZ> Even(List<PointXZ> all, int n)
        {
            if (all.Count <= n) return all;
            var some = new List<PointXZ>(n);
            for (int i = 0; i < n; i++) some.Add(all[i * all.Count / n]);
            return some;
        }

        /// <summary>The place that leaves what lies at (x, z) in full view: to its left or right, or up the screen from it.</summary>
        public static bool Aside(List<PointXZ> places, double x, double z, double upX, double upZ, out PointXZ best)
        {
            best = default;
            double most = double.NegativeInfinity;
            foreach (PointXZ p in places)
            {
                double dx = p.X - x, dz = p.Z - z, nearer = -(dx * upX + dz * upZ), across = Math.Abs(dz * upX - dx * upZ);
                if (nearer > 0.5) continue;   // between the camera and it
                double score = across - Math.Max(0, nearer);
                if (score <= most) continue;
                most = score;
                best = p;
            }
            return most > double.NegativeInfinity;
        }

        /// <summary>Every square whose middle lies within r passes the test.</summary>
        public static bool All(World w, double x, double z, double r, Func<int, bool> ok)
        {
            for (int cz = (int)Math.Floor(z - r); cz <= z + r; cz++)
                for (int cx = (int)Math.Floor(x - r); cx <= x + r; cx++)
                    if (Within(cx, cz, x, z, r) && !ok(MapGrid.CellAt(w.Map, cx, cz))) return false;
            return true;
        }

        static double Share(World w, double x, double z, double r, byte type)
        {
            int all = 0, of = 0;
            for (int cz = (int)Math.Floor(z - r); cz <= z + r; cz++)
                for (int cx = (int)Math.Floor(x - r); cx <= x + r; cx++)
                {
                    if (!Within(cx, cz, x, z, r)) continue;
                    all++;
                    if (MapGrid.CellAt(w.Map, cx, cz) == type) of++;
                }
            return all == 0 ? 0 : of / (double)all;
        }

        static bool Within(int cx, int cz, double x, double z, double r) => (cx + 0.5 - x) * (cx + 0.5 - x) + (cz + 0.5 - z) * (cz + 0.5 - z) <= r * r;

        static bool Near(double x, double z, double px, double pz, double r) => (x - px) * (x - px) + (z - pz) * (z - pz) < r * r;

        static List<Spot> Pick(World w, Func<double, double, int, int, Spot?> at)
        {
            MapDef m = w.Map;
            var cells = new List<(double D, int X, int Z)>();
            for (int cz = 1; cz < m.Height - 1; cz++)
                for (int cx = 1; cx < m.Width - 1; cx++)
                {
                    double x = cx + 0.5, z = cz + 0.5;
                    if (Near(x, z, m.Hill.X, m.Hill.Z, m.Hill.R + 1.5) || Near(x, z, m.Shrine.X, m.Shrine.Z, ShrineRoom)
                        || Near(x, z, m.Pads[0].X, m.Pads[0].Z, PadRoom) || Near(x, z, m.Pads[1].X, m.Pads[1].Z, PadRoom)) continue;
                    if (Array.Exists(w.Nodes, d => d.Kind == NodeKind.Corruption && Near(x, z, d.X, d.Z, CorruptRoom))) continue;
                    if (MapGrid.IsWalkable(m, cx, cz)) cells.Add(((x - m.Hill.X) * (x - m.Hill.X) + (z - m.Hill.Z) * (z - m.Hill.Z), cx, cz));
                }
            cells.Sort((a, b) => a.D != b.D ? a.D.CompareTo(b.D) : a.Z != b.Z ? a.Z.CompareTo(b.Z) : a.X.CompareTo(b.X));
            var found = new List<Spot>();
            foreach ((double D, int X, int Z) c in cells)
            {
                double x = c.X + 0.5, z = c.Z + 0.5;
                if (found.Exists(f => Near(x, z, f.X, f.Z, Apart))) continue;
                Spot? s = at(x, z, c.X, c.Z);
                if (!s.HasValue) continue;
                found.Add(s.Value);
                if (found.Count == Most) break;
            }
            return found;
        }
    }
}
