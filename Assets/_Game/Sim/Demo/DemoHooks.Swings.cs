// Demo tools: SWINGS LAND. An enemy who was within reach when the swing began cannot simply walk out of it. Off until the owners have
// felt it (-swingsLand, or the line on the demo panel). While it is off this block is not in the config fingerprint and nothing moves.
// Measured: tools/ci/sim-tests-mac.sh --all SwingsLand.
using System;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Sim.Config
{
    /// <summary>The setting and its numbers (DemoConfig.Swings).</summary>
    public sealed class SwingsDemoConfig
    {
        /// <summary>During a wind-up the feet keep up with the enemy who was within reach at the press. Every fighter of both teams has it.</summary>
        public bool SwingsLand = false;
        /// <summary>How fast the feet may be while keeping up, as a share of the class's own walking speed (the walk itself counts).</summary>
        public double Pace = 1;
        /// <summary>The farthest the feet carry him in one swing beyond his own walk (sim units; a body is about 0.9 wide).</summary>
        public double MaxStep = 0.6;
        /// <summary>He stops this far inside his reach, so that the blow does not miss by a hair (sim units).</summary>
        public double Inside = 0.1;

        public SwingsDemoConfig Clone() => (SwingsDemoConfig)MemberwiseClone();
    }
}

namespace CriticalMass.Sim.Core
{
    public static partial class DemoHooks
    {
        /// <summary>
        /// BeginStep, before anybody walks: every fighter in a wind-up whose enemy is about to walk out of reach takes the part of his own
        /// walk that the wind-up took away. The blow itself is untouched: same reach, same arc, same damage, same tick. A dodge, a jump, a
        /// hard push and a wall still beat it, and his own feet do when he walks away from the enemy.
        /// </summary>
        static void SwingsStep(World w, double dt)
        {
            SwingsDemoConfig c = Cfg(w).Swings;
            FeelDemoState s = w.Demo.Feel;
            if (!c.SwingsLand) return;
            for (int i = 0; i < w.ActorCount; i++)
            {
                Actor a = w.Actors[i];
                if (!a.Alive || !a.SwingPending || w.Tick > a.SwingTick + a.SwingWindup) { s.SwingAt[i] = -1; continue; }
                if (w.Tick == a.SwingTick + 1)
                {
                    s.SwingAt[i] = SwungAt(w, i, a);
                    s.SwingStep[i] = 0;
                }
                int j = s.SwingAt[i];
                if (j < 0 || a.HitStunTicks > 0 || a.AirLen > 0 || Dodge.Active(w, i)) continue;
                Actor t = w.Actors[j];
                if (!t.Alive || Dodge.Active(w, j) || t.AirLen > 0) { s.SwingAt[i] = -1; continue; }
                ClassConfig row = w.Config.Class(a.Cls);
                double dx = w.X[j] - w.X[i], dz = w.Z[j] - w.Z[i], d = Math.Sqrt(dx * dx + dz * dz);
                if (d < 1e-6) continue;
                double ux = dx / d, uz = dz / d, mine = w.Vx[i] * ux + w.Vz[i] * uz, his = w.Vx[j] * ux + w.Vz[j] * uz;
                InputFrame f = w.Inputs[i];
                if (f.MoveX * ux + f.MoveZ * uz < -0.3) continue;   // he wants to get away
                double pace = row.MoveSpeed * c.Pace * BiomassSpeedScale(w, i);   // a load and a Farmer's roots slow these feet too
                if (a.SlowTimer > 0) pace *= w.Config.Abilities.FarmerRoots.SlowMultiplier;
                double gap = d + (his - mine) * dt - (row.AttackRange + w.Config.Class(t.Cls).Radius - c.Inside);
                double step = Math.Min(Math.Min(gap, (pace - Math.Max(0, mine)) * dt), c.MaxStep - s.SwingStep[i]);
                if (!(step > 1e-6) || !SameFloor(w, w.X[i], w.Z[i], w.X[i] + ux * (step + 0.3), w.Z[i] + uz * (step + 0.3))) continue;
                Collide.MoveActor(w, i, ux * step, uz * step, false, true);
                s.SwingStep[i] += step;
            }
        }

        /// <summary>The nearest enemy the blow would hit if it landed now (the blow's own shape), or -1.</summary>
        static int SwungAt(World w, int i, Actor a)
        {
            ClassConfig row = w.Config.Class(a.Cls);
            double fx = JsMath.Cos(a.SwingFacing), fz = JsMath.Sin(a.SwingFacing), half = row.AttackArcDeg / 2 * Math.PI / 180, best = double.PositiveInfinity;
            int at = -1;
            for (int j = 0; j < w.ActorCount; j++)
            {
                Actor t = w.Actors[j];
                if (!t.Alive || t.Team == a.Team) continue;
                double dx = w.X[j] - w.X[i], dz = w.Z[j] - w.Z[i], d2 = dx * dx + dz * dz, r = w.Config.Class(t.Cls).Radius, reach = row.AttackRange + r;
                if (d2 > reach * reach || d2 >= best) continue;
                double d = Math.Sqrt(d2);
                if (d2 > 1e-12 && (dx * fx + dz * fz) / d < Combat.WidenedCos(half, r, d) - 1e-9) continue;
                if (Phys.On(w, w.Config.Physics.WallsBlockHits) && !SegmentClear.Clear(w.Map, w.X[i], w.Z[i], w.X[j], w.Z[j])) continue;
                best = d2;
                at = j;
            }
            return at;
        }

        /// <summary>The feet never carry anybody over an edge: walkable floor of the same height where he would stand.</summary>
        static bool SameFloor(World w, double x0, double z0, double x1, double z1)
        {
            MapDef m = w.Map;
            int ax = JsMath.FloorToInt(x0), az = JsMath.FloorToInt(z0), bx = JsMath.FloorToInt(x1), bz = JsMath.FloorToInt(z1);
            if (ax == bx && az == bz) return true;
            if (bx < 0 || bz < 0 || bx >= m.Width || bz >= m.Height) return false;
            return m.Cells[bz * m.Width + bx] == m.Cells[az * m.Width + ax]
                && (!TerrainHeight.On(w) || TerrainHeight.LiftAt(m, ax, az) == TerrainHeight.LiftAt(m, bx, bz));
        }
    }
}
