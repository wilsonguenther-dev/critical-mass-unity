// Demo tools: getting along walls, round corners and over the low stones in a sandbox match. Off here, switched on by
// DemoRules.ApplySandbox; while all of it is off this block is not in the config fingerprint and no rule reads past the switch.
using System;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Grid;
using CriticalMass.Sim.Maps;

namespace CriticalMass.Sim.Config
{
    /// <summary>The settings and their numbers (DemoConfig.Slide). Lengths in world units; a lean is the sine of the angle off "straight at the wall".</summary>
    public sealed class SlideDemoConfig
    {
        /// <summary>A walking player slides along every wall he does not run straight at, and round the corners he brushes (Collide.RoundWall).</summary>
        public bool Players = false;
        /// <summary>The same for computer players. Off: they find their way round walls already. Over 60 whole matches it saved them nothing
        /// (33.5 and 33.3 s a match spent held up, all 11 or so of them together) and moved the result (hill 298:149 to 271:174).</summary>
        public bool Computers = false;
        /// <summary>A jump goes over the hip-high stones round the egg's nest.</summary>
        public bool JumpStones = false;

        /// <summary>Less lean than this (4 degrees) is straight at the wall: he stops, as he should.</summary>
        public double LeanFrom = 0.07;
        /// <summary>At this lean (15 degrees) he keeps KeepGood of his pace, and from LeanFull (45 degrees) on Keep.</summary>
        public double LeanGood = 0.26, LeanFull = 0.707;
        public double KeepGood = 0.6, Keep = 0.92;
        /// <summary>The least he keeps on the short way round a corner or out of a stair of a round wall.</summary>
        public double KeepRound = 0.45;
        /// <summary>A corner this near is only brushed (half a body): he goes round it even when he leans a little (BrushMaxLean, 20 degrees) the other way.</summary>
        public double BrushReach = 0.55, BrushMaxLean = 0.342;
        /// <summary>Straight at it (less lean than LeanFrom) a corner this near is gone round, the nearer one first: a post he runs at with the middle of his body.</summary>
        public double StraightReach = 1.05;
        /// <summary>The longest stair of a round wall he is led out of against his lean.</summary>
        public double NotchReach = 2.05;
        /// <summary>How far along the wall he looks to judge where it leads.</summary>
        public double Look = 3.5;
        /// <summary>At a ledge he can climb he climbs unless he leans more than this (30 degrees).</summary>
        public double ClimbLean = 0.5;

        /// <summary>The fastest a fighter may leave the ground to get over those stones (units a second): a loaded one, or one who jumps
        /// from a standing push against them, has too little pace of his own to land on the other side.</summary>
        public double StoneJumpSpeed = 6.5;

        public bool AnyOn => Players || Computers || JumpStones;

        public SlideDemoConfig Clone() => (SlideDemoConfig)MemberwiseClone();
    }
}

namespace CriticalMass.Sim.Core
{
    public static partial class DemoHooks
    {
        /// <summary>Collide.MoveActor, an own walking step: fighter id goes round what stops him.</summary>
        public static bool SlidesRound(World w, int id)
        {
            if (w.Demo == null) return false;
            SlideDemoConfig c = Cfg(w).Slide;
            return Person(w, id) ? c.Players : c.Computers;
        }

        /// <summary>Collide.CellBlocks, in the air: this cell is one of the hip-high stones round the egg's nest, and a jump goes over it.
        /// Landing on one stays impossible (Jump.PlanJump lands on clear ground only).</summary>
        public static bool JumpsStone(World w, int cx, int cz) =>
            w.Demo != null && Cfg(w).Slide.JumpStones && w.Map.Width == SkybreakBasinMap.MapWidth && SkybreakBasinMap.OnYardRing(cx, cz);

        /// <summary>A stone of the nest's ring stands under the straight line from (x0, z0) to (x1, z1). The view lifts such a jump over it.</summary>
        public static bool StonesBetween(World w, double x0, double z0, double x1, double z1)
        {
            if (w.Demo == null || !Cfg(w).Slide.JumpStones) return false;
            double dx = x1 - x0, dz = z1 - z0;
            int n = 1 + (int)(Math.Sqrt(dx * dx + dz * dz) * 4);
            for (int i = 0; i <= n; i++)
            {
                int cx = JsMath.FloorToInt(x0 + dx * i / n), cz = JsMath.FloorToInt(z0 + dz * i / n);
                if (JumpsStone(w, cx, cz) && !MapGrid.IsWalkable(w.Map, cx, cz)) return true;
            }
            return false;
        }

        /// <summary>Jump.StartJump: a jump at the nest's stones whose own pace would not land beyond them leaves the ground just fast
        /// enough to do so, up to StoneJumpSpeed, turned a little if it must be. True = (vx, vz) changed. Any other jump is left alone.</summary>
        internal static bool StoneSpring(World w, int id, double dt, ref double vx, ref double vz)
        {
            if (w.Demo == null || !Cfg(w).Slide.JumpStones) return false;
            double speed = Math.Sqrt(vx * vx + vz * vz);
            if (speed < 0.5) return false;
            double most = Cfg(w).Slide.StoneJumpSpeed;
            int full = Jump.AirTicks(w.Config);
            double reach = Math.Max(speed, most) * dt * full / speed;
            if (!StonesBetween(w, w.X[id], w.Z[id], w.X[id] + vx * reach, w.Z[id] + vz * reach)) return false;
            if (Jump.PlanJump(w, id, vx, vz, dt) == full && StonesBetween(w, w.X[id], w.Z[id], w.X[id] + vx * dt * full, w.Z[id] + vz * dt * full)) return false;
            // Straight on first, then turned by as little as lands him: 20, then 40 degrees to either side.
            for (int turn = 0; turn < 5; turn++)
            {
                double cos = turn == 0 ? 1 : Collide.AsideCos[(turn - 1) / 2], sin = turn == 0 ? 0 : Collide.AsideSin[(turn - 1) / 2] * (turn % 2 == 0 ? -1 : 1);
                double ux = (vx * cos - vz * sin) / speed, uz = (vx * sin + vz * cos) / speed;
                for (double s = Math.Max(1, speed); s < most + 0.25; s += 0.25)
                {
                    double v = Math.Max(speed, Math.Min(s, most)), tx = ux * v, tz = uz * v;
                    if (!StonesBetween(w, w.X[id], w.Z[id], w.X[id] + tx * dt * full, w.Z[id] + tz * dt * full) || Jump.PlanJump(w, id, tx, tz, dt) != full) continue;
                    vx = tx;
                    vz = tz;
                    return true;
                }
            }
            return false;
        }
    }
}
