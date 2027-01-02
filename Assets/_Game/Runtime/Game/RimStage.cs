using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Input;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// Where -tourPart edge-fall stages the leap: places at the rim where a held key keeps him leaning out over the sky. Most rims do not: pushed at a
    /// slant he walks along them (Collide.Round), and a single key near a bridge is steered onto it (MoveAssist.LaneSteer). So he is sent straight at a
    /// flat piece of the rim, from above with two keys, and whether he is held there is looked at before the film begins. Reads the World only (tests).
    /// </summary>
    public static class RimStage
    {
        /// <summary>A place to stand, the two keys that send him out from above (right, up: -1 or 1), and the way they send him.</summary>
        public struct Spot
        {
            public double X, Z, Ux, Uz;
            public int Right, Up;
        }

        /// <summary>The key pairs, up the screen first. The camera looks along a diagonal of the map, so two keys walk along one of its axes.</summary>
        static readonly (int Right, int Up)[] Pairs = { (-1, 1), (1, 1), (1, -1), (-1, -1) };

        /// <summary>Places to try, the best first: rim with the same rim two squares to either side, then one. At most each for every pair of keys.</summary>
        public static List<Spot> Spots(World w, bool[] sky, int each = 4)
        {
            var spots = new List<Spot>();
            double reach = Jump.AirTicks(w.Config) * w.Config.Class(w.Actors[0].Cls).MoveSpeed / w.Config.SimHz + 0.5, keep = w.Config.Hill.Radius + 2;
            HillDef hill = w.Map.Hill;
            bool Sky(double x, double z) => SkyAt(w, sky, x, z);
            bool Ground(double x, double z) => GroundAt(w, x, z);
            for (int aside = 2; aside >= 1; aside--)
                foreach ((int right, int up) in Pairs)
                {
                    double ux = right * HumanInputState.ScreenRightX + up * HumanInputState.ScreenUpX, uz = right * HumanInputState.ScreenRightZ + up * HumanInputState.ScreenUpZ;
                    double l = Math.Sqrt(ux * ux + uz * uz);
                    ux /= l;
                    uz /= l;
                    int side = aside;
                    foreach ((int cx, int cz) in TourChecks.FirstOpen((int)Math.Floor(hill.X), (int)Math.Floor(hill.Z), Math.Max(w.Map.Width, w.Map.Height), each, 4, (x, z) =>
                    {
                        double px = x + 0.5, pz = z + 0.5;
                        if ((px - hill.X) * (px - hill.X) + (pz - hill.Z) * (pz - hill.Z) <= keep * keep) return false;
                        if (HumanInputState.NearBridge(px, pz) || MoveAssist.LaneSteer(px, pz, ux, uz, out _, out _)) return false;
                        for (int k = -side; k <= side; k++) if (!TourChecks.Rim(Sky, Ground, px - uz * k, pz + ux * k, ux, uz, reach)) return false;
                        return true;
                    }))
                        spots.Add(new Spot { X = cx + 0.5, Z = cz + 0.5, Ux = ux, Uz = uz, Right = right, Up = up });
                }
            return spots;
        }

        /// <summary>Open sky as the rule counts it (EdgeDemoState.OpenSky when the match began, and empty now), with and without the rule. Off the map is sky.</summary>
        public static bool SkyAt(World w, bool[] sky, double x, double z)
        {
            int cx = (int)Math.Floor(x), cz = (int)Math.Floor(z);
            if (!MapGrid.InBounds(w.Map, cx, cz)) return true;
            int c = cz * w.Map.Width + cx;
            return c < sky.Length && sky[c] && w.Map.Cells[c] == Cell.Void;
        }

        /// <summary>Level ground to walk on, and no bridge.</summary>
        public static bool GroundAt(World w, double x, double z)
        {
            int cx = (int)Math.Floor(x), cz = (int)Math.Floor(z);
            if (!MapGrid.InBounds(w.Map, cx, cz)) return false;
            int c = cz * w.Map.Width + cx;
            return MapGrid.IsWalkableType(w.Map.Cells[c]) && w.Map.Cells[c] != Cell.Bridge && (w.Map.Lift == null || w.Map.Lift[c] == 0);
        }

        /// <summary>
        /// He pushes, the rim holds him, and a jump now finds nowhere to land and ends over open sky: what the first of the two presses of a leap needs (the sums of
        /// DemoHooks.LeapHolds), asked in the run without the rule as well, so both runs stand in the same place.
        /// </summary>
        public static bool LeansOut(World w, bool[] sky, int id)
        {
            Actor a = w.Actors[id];
            if (!a.Alive || a.AirLen > 0 || a.StandUp > 0) return false;
            double vx = w.Vx[id], vz = w.Vz[id], v = Math.Sqrt(vx * vx + vz * vz), dt = SimStep.Dt(w.Config), step = v * dt;
            if (v < 0.5 * w.Config.Class(a.Cls).MoveSpeed) return false;
            Collide.SweepActor(w, id, w.X[id], w.Z[id], vx * dt, vz * dt, false, out double x, out double z);
            if ((x - w.X[id]) * vx / v + (z - w.Z[id]) * vz / v >= 0.45 * step) return false;   // he walks on
            if (Jump.PlanJump(w, id, vx, vz, dt) != 0) return false;   // he would land somewhere
            x = w.X[id];
            z = w.Z[id];
            for (int k = Jump.AirTicks(w.Config); k > 0; k--) Collide.SweepActor(w, id, x, z, vx * dt, vz * dt, true, out x, out z);
            return SkyAt(w, sky, x, z);
        }
    }
}
