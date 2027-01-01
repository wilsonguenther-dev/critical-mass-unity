using System;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Runtime.View.Effects
{
    /// <summary>
    /// What a swing that hurt nobody ran into. The rules name the walls a player cannot break, and only for a player; a raised block,
    /// a tree, a crate on the ground or a crystal they do not name at all, so the swing looked like a miss in the middle of a stone.
    /// Reads the world, changes nothing. Three lines are walked from the fighter, the middle one first; no allocation.
    /// </summary>
    public static class SolidAhead
    {
        /// <summary>FxEvent.B of a StructureHit the view found itself (the rules' own kinds end at PlayerReasons.StructureSolid).</summary>
        public const int Nothing = 0, Pillar = 20, Block = 21, Tree = 22, Wood = 23, Stone = 24, Crystal = 25;

        public const double Step = 0.2, First = 0.3, Past = 0.2, SideDeg = 24;

        /// <summary>True for a kind the rules know nothing of: no health, no words, only an answer.</summary>
        public static bool ViewOnly(int kind) => kind >= Pillar;

        /// <summary>Nothing, PlayerReasons.StructureSolid (a wall of any sort), or one of the kinds above; (x, z) = the cell's centre.</summary>
        public static int Find(World w, byte[] props, int id, double dirX, double dirZ, double reach, out double x, out double z)
        {
            x = z = 0;
            if (w == null || w.Map == null || w.Map.Cells == null || id < 0 || id >= w.ActorCount) return Nothing;
            double l = Math.Sqrt(dirX * dirX + dirZ * dirZ);
            if (!(l > 1e-6)) return Nothing;
            dirX /= l; dirZ /= l;
            double cos = Math.Cos(SideDeg * Math.PI / 180), sin = Math.Sin(SideDeg * Math.PI / 180);
            for (int line = 0; line < 3; line++)
            {
                double s = line == 0 ? 0 : line == 1 ? sin : -sin, c = line == 0 ? 1 : cos;
                int kind = Walk(w, props, id, dirX * c - dirZ * s, dirX * s + dirZ * c, reach, out x, out z);
                if (kind != Nothing) return kind;
            }
            return Nothing;
        }

        static int Walk(World w, byte[] props, int id, double dx, double dz, double reach, out double x, out double z)
        {
            MapDef m = w.Map;
            x = z = 0;
            double ox = w.X[id], oz = w.Z[id];
            int own = Index(m, ox, oz), last = own, level = own >= 0 && m.Lift != null ? m.Lift[own] : 0;
            for (double d = First; d <= reach + Past; d += Step)
            {
                int i = Index(m, ox + dx * d, oz + dz * d);
                if (i < 0 || i == last) continue;
                last = i;
                if (i == own) continue;
                byte t = m.Cells[i];
                int kind = t == Cell.Wall || t == Cell.Barricade || t == Cell.LowWall || t == Cell.BreakableIntact || t == Cell.BreakableCracked ? PlayerReasons.StructureSolid
                    : m.Lift != null && TerrainHeight.IsLiftType(t) && m.Lift[i] > Math.Max(0, level) ? Block
                    : props != null && i < props.Length ? props[i] : Nothing;
                if (kind == Nothing) continue;
                x = i % m.Width + 0.5;
                z = i / m.Width + 0.5;
                return kind;
            }
            return Nothing;
        }

        static int Index(MapDef m, double x, double z)
        {
            int cx = (int)Math.Floor(x), cz = (int)Math.Floor(z);
            return cx < 0 || cz < 0 || cx >= m.Width || cz >= m.Height ? -1 : cz * m.Width + cx;
        }

        /// <summary>Per map cell the solid thing the dressing stands there. Built once, with the foliage.</summary>
        public static byte[] Props(WorldPlan plan, MapDef map)
        {
            if (plan == null || map == null) return null;
            var mask = new byte[map.Width * map.Height];
            foreach (WorldPlacement p in plan.Placements)
            {
                int kind = KindOf(p.Piece), i = Index(map, p.SimX, p.SimZ);
                if (kind != Nothing && i >= 0) mask[i] = (byte)kind;
            }
            return mask;
        }

        /// <summary>The kind of a dressing piece by its name; Nothing for what a weapon goes through or over.</summary>
        public static int KindOf(string piece)
        {
            if (piece == null) return Nothing;
            if (Has(piece, "env_tree_")) return Tree;
            if (Has(piece, "env_crystal_")) return Crystal;
            if (Has(piece, "cm_dress_crate") || Has(piece, "cm_dress_barrel") || Has(piece, "cm_dress_stakes") || Has(piece, "cm_dress_weapon_rack") || Has(piece, "env_stump") ||
                Has(piece, "env_woodpile") || Has(piece, "env_fence") || Has(piece, "env_sign") || Has(piece, "env_lantern_post")) return Wood;
            if (Has(piece, "env_boulder") || Has(piece, "env_ruin_block") || Has(piece, "env_ruin_stub") || Has(piece, "env_ruin_arch") || Has(piece, "env_ruin_altar") ||
                Has(piece, "env_kaiju_") || Has(piece, "cm_dress_blocks")) return Stone;
            return Nothing;
        }

        static bool Has(string s, string start) => s.StartsWith(start, StringComparison.Ordinal);
    }

    /// <summary>A body that steps down into a hole, or off a block, gives at the knees for a moment. Drawn only; still with Reduced motion.</summary>
    public static class StepDip
    {
        public const double Seconds = 0.26;
        public const float Deep = 0.13f;
        const int Size = 64;
        static readonly double[] At = New(), Much = new double[Size], Lasts = new double[Size];

        static double[] New() { var a = new double[Size]; for (int i = 0; i < Size; i++) a[i] = double.NegativeInfinity; return a; }

        /// <summary>Actor id came down by `drop` units at match time t; the dip lasts that much match time.</summary>
        public static void Start(int id, double t, double drop, double lasts = Seconds)
        {
            if (id < 0 || id >= Size) return;
            At[id] = t;
            Much[id] = Math.Min(1, drop / 0.9);
            Lasts[id] = lasts;
        }

        /// <summary>What his height is multiplied with at time t: 1 when nothing happens.</summary>
        public static float Scale(int id, double t, bool still)
        {
            if (still || id < 0 || id >= Size) return 1f;
            double u = (t - At[id]) / Lasts[id];
            return u > 0 && u < 1 ? 1f - Deep * (float)((0.6 + 0.4 * Much[id]) * Math.Sin(Math.PI * Math.Sqrt(u))) : 1f;
        }

        public static void Clear() { for (int i = 0; i < Size; i++) At[i] = double.NegativeInfinity; }
    }
}
