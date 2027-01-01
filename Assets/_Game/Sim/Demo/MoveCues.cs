// Demo tools: when would a jump or a dash help a player right now? The match screen names the key at that moment (MoveHints). It only reads the
// World, so it is in no fingerprint and the no-Unity tests can play it.
using System;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Sim.Core
{
    public static class MoveCues
    {
        /// <summary>From his edge to the low thing he runs at, in units: near enough that the key is the next thing he wants.</summary>
        public const double Near = 0.8;
        /// <summary>So much free ground lies before him when a dash is offered on his way: a whole dash and a bit.</summary>
        public const double FreeAhead = 4.5;
        /// <summary>An enemy this near is a reason to dash.</summary>
        public const double EnemyNear = 6;
        /// <summary>No enemy is nearer than this while he reads what a jump is for.</summary>
        public const double Calm = 10;

        /// <summary>He runs at a short wall or a stone of the nest's ring, and a jump pressed now lands him on the other side (Jump.StartJump's own sum).</summary>
        public static bool JumpHelps(World w, int id)
        {
            Actor a = w.Actors[id];
            if (!a.Alive || a.StandUp > 0 || a.AirLen > 0 || a.HitStunTicks > 0 || Dodge.Active(w, id) || MovesHooks.JumpLocked(w, id)) return false;
            if (!Heading(w, id, out double ux, out double uz)) return false;
            double x = w.X[id], z = w.Z[id], vx = w.Vx[id], vz = w.Vz[id], dt = SimStep.Dt(w.Config);
            if (!LowAhead(w, x, z, ux, uz, Collide.ActorRadius(w, id) + Near)) return false;
            DemoHooks.StoneSpring(w, id, dt, ref vx, ref vz);
            int air = Jump.PlanJump(w, id, vx, vz, dt);
            double lx = x, lz = z;
            for (int k = 0; k < air; k++) Collide.SweepActor(w, id, lx, lz, vx * dt, vz * dt, true, out lx, out lz);
            return air > 0 && LowBetween(w, x, z, lx, lz);
        }

        /// <summary>He may dash, and runs towards (toX, toZ) with a dash of free ground before him.</summary>
        public static bool DashHelps(World w, int id, double toX, double toZ)
        {
            if (!Dodge.On(w) || !Dodge.CanStart(w, id) || !Heading(w, id, out double ux, out double uz)) return false;
            double x = w.X[id], z = w.Z[id], dx = toX - x, dz = toZ - z, d = Math.Sqrt(dx * dx + dz * dz);
            return (d <= 0.1 || ux * dx + uz * dz >= 0.7 * d) && FreeWay(w, id, ux, uz);
        }

        /// <summary>He runs on free ground with nobody to fight near him: the time to read a word about a jump. On the way from a base to the hill there is nothing low at
        /// all, so whoever never passes the nest would not hear of it.</summary>
        public static bool FreeRun(World w, int id)
        {
            Actor a = w.Actors[id];
            return a.Alive && a.StandUp <= 0 && a.AirLen <= 0 && a.HitStunTicks <= 0 && !Dodge.Active(w, id) && !MovesHooks.JumpLocked(w, id)
                && Heading(w, id, out double ux, out double uz) && FreeWay(w, id, ux, uz) && !Foe(w, id, Calm);
        }

        static bool Foe(World w, int id, double near)
        {
            for (int i = 0; i < w.ActorCount; i++)
            {
                if (!w.Actors[i].Alive || w.Actors[i].Team == w.Actors[id].Team) continue;
                double dx = w.X[i] - w.X[id], dz = w.Z[i] - w.Z[id];
                if (dx * dx + dz * dz <= near * near) return true;
            }
            return false;
        }

        static bool FreeWay(World w, int id, double ux, double uz)
        {
            for (double s = 0.5; s <= FreeAhead; s += 0.5) if (!Collide.FootprintClear(w, id, w.X[id] + ux * s, w.Z[id] + uz * s)) return false;
            return true;
        }

        /// <summary>The way he runs: his hand and his feet agree, and he is not just starting. False when he stands.</summary>
        static bool Heading(World w, int id, out double ux, out double uz)
        {
            double mx = w.Inputs[id].MoveX, mz = w.Inputs[id].MoveZ, m = Math.Sqrt(mx * mx + mz * mz), vx = w.Vx[id], vz = w.Vz[id], v = Math.Sqrt(vx * vx + vz * vz);
            ux = uz = 0;
            if (!(m > 0.3) || !(v > 1)) return false;
            ux = vx / v;
            uz = vz / v;
            return ux * mx + uz * mz > 0.7 * m;
        }

        /// <summary>What a jump goes over and a walk does not (Collide.CellBlocks), without the holes in the ground.</summary>
        static bool Low(World w, int cx, int cz) =>
            MapGrid.InBounds(w.Map, cx, cz) && !MapGrid.IsWalkable(w.Map, cx, cz) && (w.Map.Cells[cz * w.Map.Width + cx] == Cell.LowWall || DemoHooks.JumpsStone(w, cx, cz));

        /// <summary>The first thing in his way, no further than reach, is low.</summary>
        static bool LowAhead(World w, double x, double z, double ux, double uz, double reach)
        {
            for (double s = 0.1; s <= reach; s += 0.1)
            {
                int cx = JsMath.FloorToInt(x + ux * s), cz = JsMath.FloorToInt(z + uz * s);
                if (!MapGrid.IsWalkable(w.Map, cx, cz)) return Low(w, cx, cz);
            }
            return false;
        }

        static bool LowBetween(World w, double x0, double z0, double x1, double z1)
        {
            double dx = x1 - x0, dz = z1 - z0;
            int n = 1 + (int)(Math.Sqrt(dx * dx + dz * dz) * 8);
            for (int i = 0; i <= n; i++) if (Low(w, JsMath.FloorToInt(x0 + dx * i / n), JsMath.FloorToInt(z0 + dz * i / n))) return true;
            return false;
        }
    }
}
