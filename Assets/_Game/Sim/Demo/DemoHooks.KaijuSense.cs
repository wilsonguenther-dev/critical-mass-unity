// Demo tools: what the computer fighters do about the other side's kaiju. Before this, one or two of five left the hill for it all the
// time it was up, hit it from the side away from the hill, and that alone decided the second half (docs/demo/SECOND-HALF.md has the numbers).
// Now they keep the hill. Both sides the same. On in every sandbox match; fingerprinted only while it is on; the old way: -kaijuHunt.
using System;
using CriticalMass.Sim.Config;

namespace CriticalMass.Sim.Config
{
    /// <summary>The setting and its numbers (DemoConfig.KaijuSense).</summary>
    public sealed class KaijuSenseDemoConfig
    {
        /// <summary>The side without the kaiju keeps the hill and goes for the kaiju only when it is worth it.</summary>
        public bool On = false;
        /// <summary>It is worth hitting while no enemy stands on the hill and this many of them are within NearIt of it ...</summary>
        public int Enough = 3;
        public double NearIt = 8;
        /// <summary>... or it has no more than this share of its health left ...</summary>
        public double NearlyDown = 0.3;
        /// <summary>... or a person on their side is hitting it: then those within Join of it help.</summary>
        public double Join = 14;
        /// <summary>At most this many hit it at once; the others keep the hill.</summary>
        public int Hitters = 3;
        /// <summary>They hit it from the hill's side, and from inside the circle when it can be reached from there.</summary>
        public bool FromTheHill = true;
        /// <summary>Everybody steps out of its slam and its claw, not only who hunts it.</summary>
        public bool StepOut = true;

        public bool AnyOn => On;

        public KaijuSenseDemoConfig Clone() => (KaijuSenseDemoConfig)MemberwiseClone();
    }
}

namespace CriticalMass.Sim.Core
{
    public static partial class DemoHooks
    {
        static bool KaijuSense(World w) => w.Demo != null && Cfg(w).KaijuSense.On;

        /// <summary>TeamBrain.PickKiteSquad: who of team goes for the kaiju that is up against them. False: the setting is off, pick as ever.
        /// desired is all hill when this is called.</summary>
        internal static bool KaijuHitters(World w, int team, int[] ids, int count, byte[] desired)
        {
            if (!KaijuSense(w)) return false;
            KaijuSenseDemoConfig c = Cfg(w).KaijuSense;
            bool person = false;
            int near = 0;
            for (int i = 0; i < w.ActorCount; i++)
            {
                Actor a = w.Actors[i];
                if ((int)a.Team != team || !a.Alive || Benched(w, i)) continue;
                if (ToKaiju(w, i) <= c.NearIt) near++;
                if (a.IsHuman && w.KaijuNav.HitBy[i] > 0) person = true;
            }
            if (Bots.TeamBrain.HillBodies(Bots.BotBrain.GetBotsState(w), team == 0 ? TeamId.Crimson : TeamId.Azure) > 0) near = 0;
            bool falling = w.Kaiju.Hp <= w.Kaiju.MaxHp * c.NearlyDown;
            if (!person && !falling && near < c.Enough) return true;
            double within = person || falling ? c.Join : c.NearIt;
            for (int n = 0; n < c.Hitters; n++)
            {
                int best = -1;
                double least = within;
                for (int k = 0; k < count; k++)
                {
                    Actor a = w.Actors[ids[k]];
                    if (desired[k] == Bots.BotsState.RoleFightKaiju || a.Cls == ClassId.Healer || a.CarryAmount > 0) continue;
                    double d = ToKaiju(w, ids[k]);
                    if (d <= least) { least = d; best = k; }
                }
                if (best < 0) break;
                desired[best] = (byte)Bots.BotsState.RoleFightKaiju;
            }
            return true;
        }

        /// <summary>BotFsm: from how far somebody who was sent to it still goes there. One who comes back to life at home goes to the hill.</summary>
        internal static double GoesForItFrom(World w, double normal) => KaijuSense(w) ? Math.Min(normal, Cfg(w).KaijuSense.Join) : normal;

        static double ToKaiju(World w, int id)
        {
            double dx = w.X[id] - w.Kaiju.X, dz = w.Z[id] - w.Kaiju.Z;
            return Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>TeamBrain.KitePoint: from where a fighter hits it. ox, oz: the way from the hill's middle to the kaiju, l long.</summary>
        public static bool HitsFromTheHill(World w, double ox, double oz, double l, double reach, ref double px, ref double pz)
        {
            if (!KaijuSense(w) || !Cfg(w).KaijuSense.FromTheHill) return false;
            double r = Math.Max(0, l - reach * 0.75), inside = w.Config.Hill.Radius - InsideTheCircle;
            if (r > inside && l - inside <= reach - 0.1) r = inside;
            px = w.Map.Hill.X + ox / l * r;
            pz = w.Map.Hill.Z + oz / l * r;
            return true;
        }

        const double InsideTheCircle = 0.5;

        /// <summary>BotSteer: this one steps out of the kaiju's blows, whatever he is doing.</summary>
        internal static bool StepsOutOfIt(World w) => KaijuSense(w) && Cfg(w).KaijuSense.StepOut;
    }
}
