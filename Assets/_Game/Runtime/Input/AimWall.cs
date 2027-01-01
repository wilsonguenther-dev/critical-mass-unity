using System;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Runtime.Input
{
    /// <summary>
    /// Does the player point at something his blow can take down? Then the aim help leaves his aim alone: he means the wall, not the enemy
    /// beside it. Only what this fighter can really damage counts (a wall or crate he may break, a raised block, cracked stone for a Miner);
    /// rock nobody can break does not. Reads the world, changes nothing, allocates nothing. No UnityEngine: the measuring tools use it too.
    /// </summary>
    public static class AimWall
    {
        const double Step = 0.05;

        /// <summary>The first solid cell on the line from fighter id along (ux, uz) is breakable for him and near enough for the blow (the rules
        /// measure to the cell's centre; in a sandbox match to its face, where this line meets it).</summary>
        public static bool Ahead(World w, int id, double ux, double uz, double reach, out int cx, out int cz)
        {
            cx = cz = -1;
            double l = Math.Sqrt(ux * ux + uz * uz);
            if (w == null || w.Map == null || w.Map.Cells == null || id < 0 || id >= w.ActorCount || !(l > 1e-9)) return false;
            ux /= l; uz /= l;
            MapDef m = w.Map;
            double ox = w.X[id], oz = w.Z[id];
            int own = Index(m, ox, oz), last = own;
            if (own < 0) return false;
            int level = m.Lift != null ? Math.Max(0, (int)m.Lift[own]) : 0;
            for (double d = Step; d <= reach; d += Step)
            {
                int i = Index(m, ox + ux * d, oz + uz * d);
                if (i < 0) return false;
                if (i == last) continue;
                last = i;
                if (i == own) continue;
                int x = i % m.Width, z = i / m.Width;
                bool breaks = Breaks(w, id, i, x, z, level, out bool solid);
                if (!solid) continue;
                double dx = x + 0.5 - ox, dz = z + 0.5 - oz;
                if (!breaks || dx * dx + dz * dz > reach * reach && !DemoHooks.TouchesFaces(w)) return false;
                cx = x; cz = z;
                return true;
            }
            return false;
        }

        /// <summary>Can fighter id's blow damage cell i? solid = a blow stops there either way.</summary>
        public static bool Breaks(World w, int id, int i, int x, int z, int level, out bool solid)
        {
            MapDef m = w.Map;
            byte t = m.Cells[i];
            solid = true;
            if (t == Cell.Barricade || t == Cell.LowWall)
            {
                if (DemoHooks.BreaksOwnWalls(w, id)) return true;
                Barricade[] list = w.Barricades;
                for (int s = 0; s < list.Length; s++)
                    if (list[s].Active && list[s].Cx == x && list[s].Cz == z) return list[s].Team != w.Actors[id].Team;
                return false;
            }
            if (t == Cell.BreakableIntact || t == Cell.BreakableCracked) return w.Actors[id].Cls == ClassId.Miner;
            if (t == Cell.Wall) return false;
            solid = m.Lift != null && TerrainHeight.Raised(m, i) && m.Lift[i] > level;
            return solid && w.Demo != null && DemoHooks.Cfg(w).Breaks.HitBlocks;
        }

        static int Index(MapDef m, double x, double z)
        {
            int cx = (int)Math.Floor(x), cz = (int)Math.Floor(z);
            return cx < 0 || cz < 0 || cx >= m.Width || cz >= m.Height ? -1 : cz * m.Width + cx;
        }
    }
}
