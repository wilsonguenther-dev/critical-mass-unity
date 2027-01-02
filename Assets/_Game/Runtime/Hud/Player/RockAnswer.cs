using System;
using CriticalMass.Runtime.Game;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Runtime.Hud.Player
{
    /// <summary>
    /// The demo's answer to blows at dark stone, which nobody can break: at the second one how to get past it, the same words not again for
    /// 20 seconds, and nothing with an enemy beside him, for then the blow was meant for somebody.
    /// The rules name such a stone only when its middle is in reach, while a crate or a cracked wall counts where the weapon touches it. So a
    /// Miner a step from the wall (0.7 of his 1.5) struck it for seconds and heard nothing; Touched finds the stone he sees himself hit.
    /// Only reads the World.
    /// </summary>
    public sealed class RockAnswer
    {
        /// <summary>For a Miner with a cracked wall beside the dark one: that is the piece he is looking for.</summary>
        public const string LightStones = "Hit the cracked wall";

        public const int AgainTicks = 90;   // 3 s from one blow to the next: still the same try
        public const double SamePlace = 2, EnemyNear = 3, LightNear = 3, QuietSeconds = 20;

        double _x, _z;
        int _tick = -1, _saidTick = -1;
        string _said;

        public void Clear() { _tick = _saidTick = -1; _said = null; }

        /// <summary>Fighter me struck the dark stone at (x, z), low = he could jump over it: what to say, or null.</summary>
        public string Blow(World w, int me, double x, double z, bool low)
        {
            if (w == null || me < 0 || me >= w.ActorCount) return null;
            bool again = _tick >= 0 && w.Tick - _tick is > 0 and < AgainTicks && Math.Abs(x - _x) <= SamePlace && Math.Abs(z - _z) <= SamePlace;
            if (Fights(w, me)) { _tick = -1; return null; }
            (_x, _z, _tick) = (x, z, w.Tick);
            if (!again) return null;
            string word = !low && w.Actors[me].Cls == ClassId.Miner && DemoAsks.HillWallNear(w, me, LightNear) ? LightStones : ActionTags.SolidAnswer(ActionTags.CantBreak, low, true, false);
            if (word == _said && w.Tick >= _saidTick && w.Tick - _saidTick < QuietSeconds * w.Config.SimHz) return null;
            (_said, _saidTick) = (word, w.Tick);
            return word;
        }

        static bool Fights(World w, int me)
        {
            for (int i = 0; i < w.ActorCount; i++)
            {
                if (!w.Actors[i].Alive || w.Actors[i].Team == w.Actors[me].Team) continue;
                double dx = w.X[i] - w.X[me], dz = w.Z[i] - w.Z[me];
                if (dx * dx + dz * dz <= EnemyNear * EnemyNear) return true;
            }
            return false;
        }

        /// <summary>The nearest dark stone that a swing of fighter me along (fx, fz) touches, by the measure the rules use for what can be broken.</summary>
        public static bool Touched(World w, int me, double fx, double fz, out double x, out double z)
        {
            x = z = 0;
            if (w == null || w.Map == null || me < 0 || me >= w.ActorCount || !DemoHooks.TouchesFaces(w)) return false;
            ClassConfig c = w.Config.Class(w.Actors[me].Cls);
            double ax = w.X[me], az = w.Z[me], r = c.AttackRange, cos = Math.Cos(c.AttackArcDeg * Math.PI / 360), best = double.PositiveInfinity;
            int ground = DemoHooks.GroundUnder(w, ax, az);
            for (int cz = Math.Max(0, (int)Math.Floor(az - r)); cz <= Math.Min(w.Map.Height - 1, (int)Math.Floor(az + r)); cz++)
                for (int cx = Math.Max(0, (int)Math.Floor(ax - r)); cx <= Math.Min(w.Map.Width - 1, (int)Math.Floor(ax + r)); cx++)
                {
                    if (w.Map.Cells[cz * w.Map.Width + cx] != Cell.Wall || !DemoHooks.Touches(w, ax, az, fx, fz, r, cos, cx, cz, ground, out double d) || d >= best) continue;
                    (best, x, z) = (d, cx + 0.5, cz + 0.5);
                }
            return !double.IsInfinity(best);
        }
    }
}
