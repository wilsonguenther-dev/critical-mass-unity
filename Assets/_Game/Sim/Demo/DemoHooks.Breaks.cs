// Demo tools: what a PLAYER's blow can take down in a sandbox match that it cannot in a normal one, and where anybody's blow
// meets a wall. Three settings, off here and switched on by DemoRules.ApplySandbox. While all are off this block is not in the config fingerprint and no rule reads past the switch.
// Measured: tools/ci/sim-tests-mac.sh --all WallNumbers.
using System;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Sim.Config
{
    /// <summary>The three settings and their numbers (DemoConfig.Breaks).</summary>
    public sealed class BreaksDemoConfig
    {
        /// <summary>A player's swing, and his TNT, also damage the walls and crates of his own side. Computer players never do.</summary>
        public bool OwnWalls = false;
        /// <summary>The share of the damage his own side's walls take (1 = as much as an enemy's).</summary>
        public double OwnWallShare = 0.5;
        /// <summary>A player's swing chips the nearest raised block in front of him, whoever put it there.</summary>
        public bool HitBlocks = false;
        /// <summary>Swings that take one level off a raised block, the same for every class (a Miner's dig still takes one at once).</summary>
        public double BlockHits = 3;
        /// <summary>A swing counts on the nearest wall, crate or raised block as soon as it reaches its face, not only its middle; on others only at the middle.
        /// Everybody's: every class, both sides, computer players too. Fighters, the egg and the kaiju are measured as they always were.</summary>
        public bool TouchFaces = false;

        public bool AnyOn => OwnWalls || HitBlocks || TouchFaces;

        public BreaksDemoConfig Clone() => (BreaksDemoConfig)MemberwiseClone();
    }
}

namespace CriticalMass.Sim.Core
{
    public static partial class DemoHooks
    {
        /// <summary>A person is at the controls of fighter id right now: not a bot, not the idle take-over, not the autoplay of slot 0.</summary>
        static bool Person(World w, int id) => PlayerSeat.Human(w, id) && !(id == 0 && BotBrain.ActorZeroOnAutopilot(w));

        /// <summary>Barricades.DamageBarricadesInArc, BuilderWalls.BlastWalls, Combat.SolidInArc: fighter id's blows count against his own side's walls too.</summary>
        public static bool BreaksOwnWalls(World w, int id) => w.Demo != null && Cfg(w).Breaks.OwnWalls && Person(w, id);

        /// <summary>What such a blow does to them.</summary>
        public static double OwnWallDamage(World w, double damage) => damage * Cfg(w).Breaks.OwnWallShare;

        /// <summary>Demolitions.StructureInArc, the aim help, NearestTouched: a swing counts where it touches.</summary>
        public static bool TouchesFaces(World w) => w.Demo != null && Cfg(w).Breaks.TouchFaces;

        /// <summary>The level of the ground at a place, never below 0: what rises above it stands in the way of a blow from there.</summary>
        public static int GroundUnder(World w, double x, double z) => Math.Max(0, TerrainHeight.LiftAt(w.Map, JsMath.FloorToInt(x), JsMath.FloorToInt(z)));

        /// <summary>
        /// Does a swing from (ax, az) along (fx, fz) touch the square (cx, cz)? The nearest point of the square inside the arc must be within
        /// range, on a side of the square that is turned to him and has open ground before it, and nothing solid may stand between: no wall
        /// and no ground raised above his own. So the next square of the same row counts when its face is in reach, and the one behind a wall,
        /// or one he only meets at the joint of two walls, does not. d = the distance. Plain arithmetic, no allocation.
        /// </summary>
        public static bool Touches(World w, double ax, double az, double fx, double fz, double range, double cosHalf, int cx, int cz, int ground, out double d)
        {
            d = 0;
            double px = Math.Max(cx, Math.Min(cx + 1, ax)), pz = Math.Max(cz, Math.Min(cz + 1, az)), dx = px - ax, dz = pz - az, d2 = dx * dx + dz * dz;
            if (d2 > range * range || d2 <= 1e-12) return false;   // on the square itself: only its middle counts, as always
            d = Math.Sqrt(d2);
            if ((dx * fx + dz * fz) / d >= cosHalf - 1e-9) return Open(w.Map, ax, az, px, pz, cx, cz, ground);
            // his nearest point lies beside the swing: then the nearest point inside it lies on one of the arc's two edges
            double s = Math.Sqrt(Math.Max(0, 1 - cosHalf * cosHalf)), best = double.PositiveInfinity;
            for (int side = -1; side <= 1; side += 2)
            {
                double rx = fx * cosHalf - side * fz * s, rz = fz * cosHalf + side * fx * s;
                if (!Entry(ax, az, rx, rz, cx, cz, out double t, out px, out pz) || t > range || t >= best) continue;
                if (Open(w.Map, ax, az, px, pz, cx, cz, ground)) best = t;
            }
            d = best;
            return best <= range;
        }

        /// <summary>Where the line from (ax, az) along (rx, rz) enters the square, exactly on its side.</summary>
        static bool Entry(double ax, double az, double rx, double rz, int cx, int cz, out double t, out double px, out double pz)
        {
            double tx = ax < cx ? (rx > 0 ? (cx - ax) / rx : double.PositiveInfinity) : ax > cx + 1 ? (rx < 0 ? (cx + 1 - ax) / rx : double.PositiveInfinity) : 0;
            double tz = az < cz ? (rz > 0 ? (cz - az) / rz : double.PositiveInfinity) : az > cz + 1 ? (rz < 0 ? (cz + 1 - az) / rz : double.PositiveInfinity) : 0;
            t = Math.Max(tx, tz);
            px = pz = 0;
            if (double.IsPositiveInfinity(t)) return false;
            px = ax + rx * t;
            pz = az + rz * t;
            if (tx >= tz) { px = ax < cx ? cx : cx + 1; return pz >= cz && pz <= cz + 1; }
            pz = az < cz ? cz : cz + 1;
            return px >= cx && px <= cx + 1;
        }

        /// <summary>The point (px, pz) on the square's edge lies on a side turned to him with open ground before it, and he sees it.</summary>
        static bool Open(MapDef map, double ax, double az, double px, double pz, int cx, int cz, int ground)
        {
            bool free = px == cx && ax < cx && !Solid(map, cx - 1, cz, ground) || px == cx + 1 && ax > cx + 1 && !Solid(map, cx + 1, cz, ground)
                     || pz == cz && az < cz && !Solid(map, cx, cz - 1, ground) || pz == cz + 1 && az > cz + 1 && !Solid(map, cx, cz + 1, ground);
            return free && SegmentClear.Clear(map, ax, az, px + (ax - px) * 1e-6, pz + (az - pz) * 1e-6, cx, cz, ground);
        }

        /// <summary>
        /// Combat, when a swing lands: the one square that counts by its face: of all that fighter id can damage, the nearest his swing touches
        /// (a tie goes to the one he looks at). -1 = none. Every other square counts only when its middle is hit, as in a normal match, so a
        /// blow at stone is never a miss and a wall does not fall all at once. ground = what may stand no higher between (see Touches).
        /// Looks only at the few squares within reach and works out the rest only for those that are solid. No allocation.
        /// </summary>
        public static int NearestTouched(World w, int id, double ax, double az, double fx, double fz, double range, double cosHalf, out int ground)
        {
            ground = int.MaxValue;
            if (!TouchesFaces(w)) return -1;
            ground = GroundUnder(w, ax, az);
            MapDef map = w.Map;
            bool miner = w.Actors[id].Cls == ClassId.Miner, blocks = Cfg(w).Breaks.HitBlocks && TerrainHeight.On(w) && Person(w, id);
            double pick = miner ? w.Config.Abilities.MinerWallBreak.Reach : 0, far = Math.Max(range, pick), best = double.PositiveInfinity, look = 0;
            int x0 = Math.Max(0, JsMath.FloorToInt(ax - far)), x1 = Math.Min(map.Width - 1, JsMath.FloorToInt(ax + far));
            int z0 = Math.Max(0, JsMath.FloorToInt(az - far)), z1 = Math.Min(map.Height - 1, JsMath.FloorToInt(az + far));
            int at = -1;
            for (int cz = z0; cz <= z1; cz++)
            {
                for (int cx = x0; cx <= x1; cx++)
                {
                    int i = cz * map.Width + cx;
                    byte t = map.Cells[i];
                    bool stone = t == Cell.BreakableIntact || t == Cell.BreakableCracked, wall = t == Cell.Barricade || t == Cell.LowWall;
                    if (stone ? !miner : !wall && !(blocks && TerrainHeight.Raised(map, i) && map.Lift[i] > ground)) continue;
                    if (!Touches(w, ax, az, fx, fz, stone ? pick : range, stone ? Abilities.WallBreakCos : cosHalf, cx, cz, ground, out double d) || d > best + 1e-9) continue;
                    double ex = cx + 0.5 - ax, ez = cz + 0.5 - az, dot = (ex * fx + ez * fz) / Math.Sqrt(ex * ex + ez * ez);
                    if (d > best - 1e-9 && dot <= look || wall && !Breakable(w, id, cx, cz)) continue;
                    best = d;
                    look = dot;
                    at = i;
                }
            }
            return at;
        }

        /// <summary>Does a wall or crate stand on square i that fighter id's blows break? own = it is his own side's.</summary>
        public static bool BreaksWallAt(World w, int id, int i, out bool own)
        {
            own = false;
            byte t = w.Map.Cells[i];
            if (t != Cell.Barricade && t != Cell.LowWall || !Breakable(w, id, i % w.Map.Width, i / w.Map.Width)) return false;
            foreach (Barricade b in w.Barricades) if (b.Active && b.Cz * w.Map.Width + b.Cx == i) own = b.Team == w.Actors[id].Team;
            return true;
        }
        public static bool BreaksWallAt(World w, int id, int i) => BreaksWallAt(w, id, i, out _);

        /// <summary>The wall or crate on that square is one fighter id's blows damage.</summary>
        static bool Breakable(World w, int id, int cx, int cz)
        {
            Barricade[] list = w.Barricades;
            for (int s = 0; s < list.Length; s++)
                if (list[s].Active && list[s].Cx == cx && list[s].Cz == cz) return list[s].Hp > 0 && (list[s].Team != w.Actors[id].Team || BreaksOwnWalls(w, id));
            return false;
        }

        static bool Solid(MapDef map, int cx, int cz, int ground)
        {
            if (!MapGrid.InBounds(map, cx, cz)) return true;
            int i = cz * map.Width + cx;
            return SegmentClear.Blocks(map.Cells[i]) || TerrainHeight.Raised(map, i) && map.Lift[i] > ground;
        }

        /// <summary>
        /// Combat, after the walls: a player's swing takes one hit off the nearest raised block whose centre is within reach (if there is none,
        /// the one whose face is: touched, from NearestTouched), inside the arc, higher than the ground he stands on and not behind a wall. The last hit lowers it one level, as TNT does (a body on it
        /// drops, one Terraform Dug event, no team cooldown, nothing to carry), unless that would cut a route: then it stays at its last
        /// hit and says so. The hits left are kept in MapDef.WallHp, which is 0 on every cell that is not a breakable wall
        /// (0 = untouched); TerrainHeight.SetLift clears them. A ladder is no block.
        /// </summary>
        public static void ChipBlock(World w, int id, double ax, double az, double fx, double fz, double range, double cosHalf, int ground = int.MaxValue, int touched = -1)
        {
            if (w.Demo == null || !Cfg(w).Breaks.HitBlocks || !TerrainHeight.On(w) || !Person(w, id)) return;
            MapDef map = w.Map;
            int level = GroundUnder(w, ax, az), at = -1;   // the ground under his middle
            double best = range * range;
            int x0 = Math.Max(0, JsMath.FloorToInt(ax - range)), x1 = Math.Min(map.Width - 1, JsMath.FloorToInt(ax + range));
            int z0 = Math.Max(0, JsMath.FloorToInt(az - range)), z1 = Math.Min(map.Height - 1, JsMath.FloorToInt(az + range));
            for (int cz = z0; cz <= z1; cz++)
            {
                for (int cx = x0; cx <= x1; cx++)
                {
                    int i = cz * map.Width + cx;
                    if (!TerrainHeight.Raised(map, i) || map.Lift[i] <= level) continue;
                    double dx = cx + 0.5 - ax, dz = cz + 0.5 - az, d2 = dx * dx + dz * dz;
                    if (d2 > best || at >= 0 && d2 >= best) continue;
                    if (d2 > 1e-12 && (dx * fx + dz * fz) / Math.Sqrt(d2) < cosHalf - 1e-9) continue;
                    if (Phys.On(w, w.Config.Physics.WallsBlockHits) && !SegmentClear.Clear(map, ax, az, cx + 0.5, cz + 0.5, cx, cz, ground)) continue;
                    best = d2;
                    at = i;
                }
            }
            if (at < 0 && touched >= 0 && TerrainHeight.Raised(map, touched) && map.Lift[touched] > level) at = touched;
            if (at < 0) return;

            int full = Math.Max(1, Math.Min(255, (int)Cfg(w).Breaks.BlockHits));
            int had = map.WallHp[at] > 0 && map.WallHp[at] < full ? map.WallHp[at] : full, left = had - 1;
            double x = at % map.Width + 0.5, z = at / map.Width + 0.5;
            if (left == 0 && !TerrainHeight.KeepsRoutes(w, at, map.Lift[at] - 1))
            {
                map.WallHp[at] = 1;
                World.PushEvent(w, SimEventType.StructureHit, id, PlayerReasons.StructureBlock, x, z, 0, null, DamageCause.Melee, 1.0 / full);
                World.PushEvent(w, SimEventType.Terraform, id, at, x, z, Terraform.RefusedRoute);
                return;
            }
            World.PushEvent(w, SimEventType.StructureHit, id, PlayerReasons.StructureBlock, x, z, 1, null, DamageCause.Melee, left / (double)full);
            if (left > 0) { map.WallHp[at] = (byte)left; return; }
            TerrainHeight.SetLift(w, at, map.Lift[at] - 1);
            w.Depth.Height.Lowered++;
            World.PushEvent(w, SimEventType.Terraform, id, at, x, z, Terraform.Dug);
        }
    }
}
