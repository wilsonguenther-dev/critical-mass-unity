// Demo tools: what a PLAYER's blow can take down in a sandbox match that it cannot in a normal one. Two settings, off here and
// switched on by DemoRules.ApplySandbox. While both are off this block is not in the config fingerprint and no rule reads past the switch.
// Measured: tools/ci/sim-tests-mac.sh --all WallNumbers.
using System;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Sim.Config
{
    /// <summary>The two settings and their numbers (DemoConfig.Breaks).</summary>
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

        public bool AnyOn => OwnWalls || HitBlocks;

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

        /// <summary>
        /// Combat, after the walls: a player's swing takes one hit off the nearest raised block whose centre is within reach, inside the
        /// arc, higher than the ground he stands on and not behind a wall. The last hit lowers it one level, as TNT does (a body on it
        /// drops, one Terraform Dug event, no team cooldown, nothing to carry), unless that would cut a route: then it stays at its last
        /// hit and says so. The hits left are kept in MapDef.WallHp, which is 0 on every cell that is not a breakable wall
        /// (0 = untouched); TerrainHeight.SetLift clears them. A ladder is no block.
        /// </summary>
        public static void ChipBlock(World w, int id, double ax, double az, double fx, double fz, double range, double cosHalf)
        {
            if (w.Demo == null || !Cfg(w).Breaks.HitBlocks || !TerrainHeight.On(w) || !Person(w, id)) return;
            MapDef map = w.Map;
            int level = Math.Max(0, TerrainHeight.LiftAt(map, JsMath.FloorToInt(ax), JsMath.FloorToInt(az))), at = -1;   // the ground under his middle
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
                    if (Phys.On(w, w.Config.Physics.WallsBlockHits) && !SegmentClear.Clear(map, ax, az, cx + 0.5, cz + 0.5, cx, cz)) continue;
                    best = d2;
                    at = i;
                }
            }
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
