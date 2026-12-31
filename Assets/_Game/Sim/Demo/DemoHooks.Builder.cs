// Demo tools: what the player's Builder can do in a sandbox match that he cannot do in a normal one.
// The hut is off there, so digging and placing stay the Miner's (Terraform.OwnerClass) and the Builder has his walls and
// blocks. His wall key refused every second press on the same spot ("no ground"), which read as "the Builder can't stack".
using CriticalMass.Sim.Config;

namespace CriticalMass.Sim.Core
{
    public static partial class DemoHooks
    {
        /// <summary>BuilderWalls.Plan, for a WALL aimed at (cx, cz): true = it goes on top as one more block, because the spot is
        /// already raised or carries a short wall of his team. Players only: bots keep the normal rule.</summary>
        public static bool WallStacks(World w, int id, int cx, int cz)
        {
            if (w.Demo == null || !w.Actors[id].IsHuman || !TerrainHeight.On(w)) return false;
            int i = cz * w.Map.Width + cx;
            if (TerrainHeight.IsLiftType(w.Map.Cells[i]) || w.Map.Cells[i] == Cell.Bridge) return w.Map.Lift[i] > 0;
            return WallUnder(w, id, cx, cz) >= 0;
        }

        /// <summary>The barricade slot of the short wall of his team standing on (cx, cz), or -1 (always -1 outside a sandbox match).</summary>
        public static int WallUnder(World w, int id, int cx, int cz)
        {
            if (w.Demo == null || !w.Actors[id].IsHuman || !TerrainHeight.On(w) || w.Map.Cells[cz * w.Map.Width + cx] != Cell.LowWall) return -1;
            Barricade[] list = w.Barricades;
            for (int s = 0; s < list.Length; s++)
                if (list[s].Cx == cx && list[s].Cz == cz && BuilderWalls.SlotKind(w, s) == BuilderWalls.KindShort)
                    return list[s].Team == w.Actors[id].Team ? s : -1;
            return -1;
        }

        /// <summary>The levels a short wall counts for once a block goes on it: the wall itself and the block.</summary>
        public const int LevelsOnAWall = 2;

        /// <summary>0 when a block may go on that short wall now (wood and the waits aside): the block rules, asked of the bare ground
        /// under the wall. The tentative write is undone before returning.</summary>
        public static int WallStackRefusal(World w, int cx, int cz)
        {
            byte[] cells = w.Map.Cells;
            int i = cz * w.Map.Width + cx;
            byte wall = cells[i];
            cells[i] = Cell.Floor;
            try
            {
                int why = TerrainHeight.StackRefusal(w, cx, cz);
                if (why != 0) return why;
                if (w.Config.Depth.TerrainHeight.MaxStack < LevelsOnAWall) return TerrainHeight.RefusedTooHigh;
                return TerrainHeight.KeepsRoutes(w, i, LevelsOnAWall) ? 0 : BuilderWalls.RefusedRoute;
            }
            finally { cells[i] = wall; }
        }

        /// <summary>He himself is what stands in the way of the block he aims at: one step back and it goes.</summary>
        public static bool OwnBodyInTheWay(World w, int id, int cx, int cz)
        {
            if (w.Demo == null) return false;
            double r = w.Config.Depth.Build.ActorClearance + w.Config.Class(w.Actors[id].Cls).Radius;
            double dx = w.X[id] - (cx + 0.5), dz = w.Z[id] - (cz + 0.5);
            return dx * dx + dz * dz < r * r;
        }
    }
}
