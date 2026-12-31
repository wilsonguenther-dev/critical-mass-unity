using System;

namespace CriticalMass.Sim.Core
{
    // Sandbox match: nobody trembles against the hatched kaiju.
    public static partial class DemoHooks
    {
        /// <summary>He counts as touching the body within this much of contact (u); the body counts as standing below this step (u a tick).</summary>
        const double SteadySlack = 0.1, SteadyBodyStep = 0.03;

        /// <summary>Two who press side by side lean on each other this deep (u) before the push between them counts again.</summary>
        const double SteadyLean = 0.12;

        /// <summary>
        /// A fighter who walks into the standing kaiju beside a wall was slid along the body on one tick and back on the next, for as long as
        /// he kept walking: 4 to 6 cm to and fro, 15 times a second, once for 22 seconds. One of the two steps always goes against his own
        /// walking. So at the end of the tick: whoever touches a body that stands, and was carried backwards although nothing hit him, stays
        /// where he was. That spot was free a tick ago; when somebody else stands in it now, the push is right and he goes.
        /// </summary>
        public static void SteadyAtKaiju(World w)
        {
            if (!On(w) || !w.Match.Hatched) return;
            Kaiju k = w.Kaiju;
            if (k.State == KaijuState.Egg || !Phys.On(w, w.Config.Physics.SolidKaiju)) return;
            double bx = k.X - k.PrevX, bz = k.Z - k.PrevZ;
            if (bx * bx + bz * bz > SteadyBodyStep * SteadyBodyStep) return;
            double body = w.Config.Physics.KaijuBodyRadius;
            for (int i = 0; i < w.ActorCount; i++)
            {
                Actor a = w.Actors[i];
                if (!a.Alive || !a.Moving || a.AirLen > 0 || a.StandUp > 0 || a.HitStunTicks > 0 || a.KVx != 0 || a.KVz != 0) continue;
                double px = w.PrevX[i], pz = w.PrevZ[i], dx = w.X[i] - px, dz = w.Z[i] - pz;
                double step2 = dx * dx + dz * dz;
                if (step2 < 1e-10 || step2 > 0.04) continue;   // still, or put somewhere (KaijuPinStepMax is 0.2 u)
                if (dx * w.Inputs[i].MoveX + dz * w.Inputs[i].MoveZ >= 0 || dx * w.Vx[i] + dz * w.Vz[i] >= 0) continue;   // his own way
                double r = Collide.ActorRadius(w, i), reach = body + r + SteadySlack;
                double kx = px - k.X, kz = pz - k.Z, d2 = kx * kx + kz * kz;
                if (d2 > reach * reach || d2 < body * body) continue;
                if (Dodge.Active(w, i) || !SpotStillFree(w, i, px, pz, r)) continue;
                w.X[i] = px;
                w.Z[i] = pz;
            }
        }

        static bool SpotStillFree(World w, int id, double x, double z, double r)
        {
            if (!Collide.FootprintClear(w, id, x, z)) return false;
            if (w.Map.Lift != null && TerrainHeight.LevelAt(w.Map, x, z, r) != TerrainHeight.ActorLevel(w, id)) return false;
            for (int j = 0; j < w.ActorCount; j++)
            {
                if (j == id || !w.Actors[j].Alive || w.Actors[j].AirLen > 0) continue;
                double dx = w.X[j] - x, dz = w.Z[j] - z, rr = r + Collide.ActorRadius(w, j) - SteadyLean;
                if (dx * dx + dz * dz < rr * rr) return false;
            }
            return true;
        }
    }
}
