using System;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Sim.Bots
{
    /// <summary>
    /// The demo match: a computer fighter on the hill guards it. He keeps his eyes on the nearest enemy, and when one is close
    /// his next post is a step or two to the side of where he stands, at the depth that suits his class: the Warrior between
    /// the hill and the enemy, the Healer behind the others. Nothing is stored: both read the world, and the side and the
    /// depth come out of the post the hold has just drawn, so no draw is added. Off outside the demo.
    /// </summary>
    public static class HillWatch
    {
        /// <summary>An enemy this close to a holder is one to step for, and to keep facing while walking.</summary>
        public const double Near = 14;
        /// <summary>How far in front of the hill's middle (toward the enemy) each class stands.</summary>
        static double Depth(ClassId c)
        {
            switch (c)
            {
                case ClassId.Warrior: return 3.4;
                case ClassId.Miner: return 2.4;
                case ClassId.Farmer: return 1.8;
                case ClassId.Demolitions: return 0.2;
                case ClassId.Builder: return -0.6;
                default: return -2.6;   // Healer
            }
        }

        /// <summary>How long his sidestep is: light classes go further.</summary>
        static double Step(ClassId c)
        {
            switch (c)
            {
                case ClassId.Warrior: return 1.8;
                case ClassId.Healer: return 2.6;
                case ClassId.Demolitions: return 2.8;
                default: return 2.2;
            }
        }

        /// <summary>The nearest enemy on his feet within range, or -1. The one he faces already wins a near tie, so his head does
        /// not go to and fro between two.</summary>
        static int Nearest(World w, int id, double range)
        {
            Actor a = w.Actors[id];
            double x = w.X[id], z = w.Z[id], fx = JsMath.Cos(a.Facing), fz = JsMath.Sin(a.Facing);
            int best = -1;
            double bestScore = double.PositiveInfinity;
            for (int j = 0; j < w.ActorCount; j++)
            {
                Actor t = w.Actors[j];
                if (!t.Alive || t.Team == a.Team) continue;
                double dx = w.X[j] - x, dz = w.Z[j] - z, d = Math.Sqrt(dx * dx + dz * dz);
                if (d > range) continue;
                double score = d > 1e-6 ? d * (1.15 - 0.15 * (dx * fx + dz * fz) / d) : 0;
                if (score >= bestScore) continue;
                bestScore = score;
                best = j;
            }
            return best;
        }

        /// <summary>A holder has just drawn a new post: he walks to it. Still "settled" on the old one, he took the new one for a
        /// shove off the old, and the hold moved the post to his feet: he stood where he was until somebody hit him. With an
        /// enemy near, the post becomes a sidestep; otherwise it stays as drawn.
        /// The full game keeps its old hold for now: its duels are fought on the hill and tuned against it.</summary>
        public static void NewPost(World w, BotsState st, int id)
        {
            if (!w.Config.Depth.Demo.On) return;
            st.Settled[id] = 0;
            int e = Nearest(w, id, Near);
            if (e < 0) return;
            HillDef hill = w.Map.Hill;
            double ux = w.X[e] - hill.X, uz = w.Z[e] - hill.Z, far = Math.Sqrt(ux * ux + uz * uz);
            if (far < 2) return;   // he is in the middle of it: no front to stand at
            ux /= far;
            uz /= far;
            double drawnX = st.PostX[id] - hill.X, drawnZ = st.PostZ[id] - hill.Z;
            double r = BotFields.HoldRadius(w.Config);
            ClassId cls = w.Actors[id].Cls;
            double along = Depth(cls) + 0.2 * (drawnX * ux + drawnZ * uz);
            double across = (w.X[id] - hill.X) * -uz + (w.Z[id] - hill.Z) * ux;
            double side = drawnX * -uz + drawnZ * ux >= 0 ? 1 : -1;
            if (Math.Abs(across + side * Step(cls)) > r * 0.8) side = -side;   // at the end of his beat: back the other way
            across += side * Step(cls);
            double l = Math.Sqrt(along * along + across * across);
            double k = l > r ? r / l : 1;
            st.PostX[id] = JsMath.F32(hill.X + (along * ux - across * uz) * k);
            st.PostZ[id] = JsMath.F32(hill.Z + (along * uz + across * ux) * k);
        }

        /// <summary>Where a holder with nothing to hit looks: at the nearest enemy, wherever that is, while he stands; only at a
        /// near one while he walks.</summary>
        public static bool Look(World w, int id, bool walking, out double x, out double z)
        {
            x = z = double.NaN;
            if (!w.Config.Depth.Demo.On) return false;
            int e = Nearest(w, id, walking ? Near : double.PositiveInfinity);
            if (e < 0) return false;
            x = w.X[e];
            z = w.Z[e];
            return true;
        }
    }
}
