// Demo tools: a Builder's wall that stops somebody. Off by default; while it is off this block is not in the config fingerprint and no rule reads
// past the switch. In a sandbox match the hut is off, so every wall is a short one and a jump clears it. With the rule on, the second press on a
// short wall raises the WHOLE piece to a tall one (BuildConfig.TallHp, TallLifeTicks, both presses together cost CostTallWall). Before, the second
// press raised only the square he looked at. What was measured: docs/demo/WALLS-THAT-STOP.md.
using System;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Sim.Config
{
    /// <summary>The switch and its numbers (DemoConfig.TallWalls).</summary>
    public sealed class TallWallsDemoConfig
    {
        /// <summary>The second press on a short wall makes the whole piece a tall one, which only the builder's own side clears with a jump.</summary>
        public bool On = false;
        /// <summary>He means the wall when he aims this near to the middle of one of its squares (from above, the top of a wall lies over the ground behind it).</summary>
        public double RaiseReach = 1.25;
        /// <summary>A wall may close off a corner of so many squares with nobody in it; a bigger piece of ground never.</summary>
        public int PocketCells = 3;
        /// <summary>A computer player walks round a tall wall when that is at most so many squares longer than straight on; else it breaks an enemy's.</summary>
        public double BotBreakCells = 12;
        /// <summary>A computer Builder raises his own short wall while an enemy is this near on its other side.</summary>
        public double BotRaiseEnemyRange = 8;
        /// <summary>And has at most so many tall ones standing.</summary>
        public int BotTallMost = 1;

        public bool AnyOn => On;

        public TallWallsDemoConfig Clone() => (TallWallsDemoConfig)MemberwiseClone();
    }
}

namespace CriticalMass.Sim.Core
{
    public static partial class DemoHooks
    {
        /// <summary>The rule is on in this match.</summary>
        public static bool TallWalls(World w) => w.Demo != null && Cfg(w).TallWalls.On;

        /// <summary>The fighter Collide moves or tries out now; read only inside that call, never state.</summary>
        internal static int Mover = -1;

        /// <summary>A tall wall stops the other side only: the builder's own side still goes over it with a jump, as over a short one. Without that the
        /// player shut his own four friends out of the hill at the first narrow place (measured: 2 of them stuck in every match).</summary>
        public static bool HopsTall(World w, int id, int cx, int cz)
        {
            if (id < 0 || !TallWalls(w) || !MapGrid.InBounds(w.Map, cx, cz) || w.Map.Cells[cz * w.Map.Width + cx] != Cell.Barricade) return false;
            Barricade[] list = w.Barricades;
            for (int s = list.Length - 1; s >= 0; s--)
                if (list[s].Active && list[s].Cx == cx && list[s].Cz == cz) return list[s].Team == w.Actors[id].Team && BuilderWalls.SlotKind(w, s) == BuilderWalls.KindTall;
            return false;
        }

        /// <summary>A tall wall of his own side stands under the straight line of this flight: the view lifts the jump over it.</summary>
        public static bool HopsTallBetween(World w, int id, double x0, double z0, double x1, double z1)
        {
            if (!TallWalls(w)) return false;
            double dx = x1 - x0, dz = z1 - z0;
            int n = 1 + (int)(Math.Sqrt(dx * dx + dz * dz) * 4);
            for (int i = 0; i <= n; i++) if (HopsTall(w, id, JsMath.FloorToInt(x0 + dx * i / n), JsMath.FloorToInt(z0 + dz * i / n))) return true;
            return false;
        }

        // scratch of the two searches; never state
        static int[] _reach = new int[0], _queue = new int[0];
        static int _stamp;
        static World _pocketWorld;
        static long _pocketKey;
        static int _pocketGrid, _pocketTick;
        static bool _pocketAnswer;

        /// <summary>
        /// Would raising these squares take ground away from everybody: more than PocketCells squares, or any square somebody stands on, that
        /// can be reached from the hill now and could not be any more? A short wall counts as a way (a jump clears it), a tall one does not.
        /// Asked every frame by the preview, so the last answer is kept for the tick.
        /// </summary>
        public static bool CutsGround(World w, int[] squares, int n)
        {
            long key = n;
            for (int k = 0; k < n; k++) key = key * 16384 + squares[k];
            if (_pocketWorld == w && _pocketGrid == w.GridVersion && _pocketKey == key && _pocketTick == w.Tick) return _pocketAnswer;
            MapDef map = w.Map;
            int size = map.Width * map.Height, hill = JsMath.FloorToInt(map.Hill.Z) * map.Width + JsMath.FloorToInt(map.Hill.X);
            if (_reach.Length < size) { _reach = new int[size]; _queue = new int[size]; _stamp = 0; }
            int before = Flood(map, hill, null, 0), a = _stamp;
            int closed = 0;
            for (int k = 0; k < n; k++) if (_reach[squares[k]] == a) closed++;
            // who stands on ground that is reached now
            int standing = 0;
            for (int i = 0; i < w.ActorCount; i++) if (w.Actors[i].Alive && Reached(w, i, a)) standing++;
            int after = Flood(map, hill, squares, n), b = _stamp;
            int still = 0;
            for (int i = 0; i < w.ActorCount; i++) if (w.Actors[i].Alive && Reached(w, i, b)) still++;
            bool cut = before - closed - after > Cfg(w).TallWalls.PocketCells || still < standing;
            _pocketWorld = w;
            _pocketGrid = w.GridVersion;
            _pocketKey = key;
            _pocketTick = w.Tick;
            _pocketAnswer = cut;
            return cut;
        }

        /// <summary>Can somebody walk or jump from here to the hill? A tall wall is no way, a short one is (tests, the numbers of a match).</summary>
        public static bool ReachesHill(World w, double x, double z)
        {
            MapDef map = w.Map;
            int size = map.Width * map.Height, cx = JsMath.FloorToInt(x), cz = JsMath.FloorToInt(z);
            if (_reach.Length < size) { _reach = new int[size]; _queue = new int[size]; _stamp = 0; }
            Flood(map, JsMath.FloorToInt(map.Hill.Z) * map.Width + JsMath.FloorToInt(map.Hill.X), null, 0);
            return MapGrid.InBounds(map, cx, cz) && _reach[cz * map.Width + cx] == _stamp;
        }

        static bool Reached(World w, int i, int stamp)
        {
            int cx = JsMath.FloorToInt(w.X[i]), cz = JsMath.FloorToInt(w.Z[i]);
            return MapGrid.InBounds(w.Map, cx, cz) && _reach[cz * w.Map.Width + cx] == stamp;
        }

        /// <summary>Marks every square that can be walked or jumped to from start with a new stamp; shut = squares counted as closed.</summary>
        static int Flood(MapDef map, int start, int[] shut, int n)
        {
            _stamp++;
            int head = 0, tail = 0;
            _reach[start] = _stamp;
            _queue[tail++] = start;
            while (head < tail)
            {
                int c = _queue[head++], cx = c % map.Width;
                for (int k = 0; k < 4; k++)
                {
                    int x = cx + (k == 0 ? 1 : k == 1 ? -1 : 0), i = c + (k == 0 ? 1 : k == 1 ? -1 : k == 2 ? map.Width : -map.Width);
                    if (x < 0 || x >= map.Width || i < 0 || i >= map.Width * map.Height || _reach[i] == _stamp) continue;
                    byte t = map.Cells[i];
                    if (!MapGrid.IsWalkableType(t) && t != Cell.LowWall) continue;
                    if (map.Lift != null && TerrainHeight.EdgeExtra(map, c, i) < 0) continue;
                    bool closed = false;
                    for (int q = 0; q < n && !closed; q++) closed = shut[q] == i;
                    if (closed) continue;
                    _reach[i] = _stamp;
                    _queue[tail++] = i;
                }
            }
            return tail;
        }

        // ------------------------------------------------------------------------------------------------ computer players

        const int Look = 14, Side = Look * 2 + 1;
        static readonly int[] WayLong = new int[Side * Side], WayQueue = new int[Side * Side];

        /// <summary>
        /// A computer player's step runs into the tall wall at square hit. Goal: the square he is going to. Answers what to do: 1 = walk round,
        /// (dx, dz) is the way; 2 = the way round is more than BotBreakCells longer, or there is none: break it; 0 = there is no way round near
        /// here. Looks at the squares within 14 of him only, and keeps nothing.
        /// </summary>
        public static int TallWallStep(World w, int id, int goal, out double dx, out double dz)
        {
            dx = dz = 0;
            MapDef map = w.Map;
            int bx = JsMath.FloorToInt(w.X[id]), bz = JsMath.FloorToInt(w.Z[id]), gx = goal % map.Width, gz = goal / map.Width;
            int ox = bx - Look, oz = bz - Look;
            if (gx < ox || gz < oz || gx >= ox + Side || gz >= oz + Side) return 2;
            Array.Fill(WayLong, int.MaxValue);
            int head = 0, tail = 0, me = Look * Side + Look, from = (gz - oz) * Side + gx - ox;
            WayLong[from] = 0;
            WayQueue[tail++] = from;
            while (head < tail && WayLong[me] == int.MaxValue)
            {
                int c = WayQueue[head++], lx = c % Side, lz = c / Side;
                for (int k = 0; k < 4; k++)
                {
                    int x = lx + (k == 0 ? 1 : k == 1 ? -1 : 0), z = lz + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (x < 0 || z < 0 || x >= Side || z >= Side || WayLong[z * Side + x] != int.MaxValue || !MapGrid.InBounds(map, ox + x, oz + z)) continue;
                    int i = (oz + z) * map.Width + ox + x;
                    byte t = map.Cells[i];
                    if (!MapGrid.IsWalkableType(t) && t != Cell.LowWall) continue;
                    if (map.Lift != null && TerrainHeight.EdgeExtra(map, i, (oz + lz) * map.Width + ox + lx) < 0) continue;
                    WayLong[z * Side + x] = WayLong[c] + 1;
                    WayQueue[tail++] = z * Side + x;
                }
            }
            if (WayLong[me] == int.MaxValue) return 2;
            int straight = Math.Abs(gx - bx) + Math.Abs(gz - bz);
            int answer = WayLong[me] - straight > Cfg(w).TallWalls.BotBreakCells ? 2 : 1;
            // the farthest square of the way he can walk to in a straight line
            double r = w.Config.Class(w.Actors[id].Cls).Radius;
            int at = me;
            for (int s = 0; s < 8; s++)
            {
                int next = -1, lx = at % Side, lz = at / Side;
                for (int k = 0; k < 4; k++)
                {
                    int x = lx + (k == 0 ? 1 : k == 1 ? -1 : 0), z = lz + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (x < 0 || z < 0 || x >= Side || z >= Side || WayLong[z * Side + x] >= WayLong[at]) continue;
                    next = z * Side + x;
                    break;
                }
                if (next < 0) break;
                at = next;
                double tx = ox + at % Side + 0.5, tz = oz + at / Side + 0.5;
                if (s > 0 && !BotSteer.WideLineClear(map, w.X[id], w.Z[id], tx, tz, r, 0)) break;
                dx = tx - w.X[id];
                dz = tz - w.Z[id];
            }
            double l = Math.Sqrt(dx * dx + dz * dz);
            if (l < 1e-6) return answer == 1 ? 0 : 2;
            dx /= l;
            dz /= l;
            return answer;
        }

        /// <summary>
        /// Should computer Builder id raise his own short wall `piece` now? Only when somebody is coming at it from its other side and he
        /// has no tall one yet. (mx, mz) = its middle; (nx, nz) = the way across it.
        /// </summary>
        public static bool BotRaises(World w, int id, double mx, double mz, double nx, double nz)
        {
            double far = Cfg(w).TallWalls.BotRaiseEnemyRange, mine = (w.X[id] - mx) * nx + (w.Z[id] - mz) * nz;
            for (int j = 0; j < w.ActorCount; j++)
            {
                Actor o = w.Actors[j];
                if (!o.Alive || j == id) continue;
                double dx = w.X[j] - mx, dz = w.Z[j] - mz, across = dx * nx + dz * nz, d2 = dx * dx + dz * dz;
                if (across * mine >= 0 || d2 > far * far) continue;
                if (o.Team != w.Actors[id].Team && w.Vx[j] * dx + w.Vz[j] * dz < 0) return true;
            }
            return false;
        }
    }
}
