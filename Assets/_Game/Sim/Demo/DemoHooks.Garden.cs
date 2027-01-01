// Demo tools: a player who is a Farmer works alone at the bushes, away from the fight. Somebody comes for him there, but he can get away, a
// friend comes to help, and the place where he was knocked out is left alone for a while. Only whom the fighters choose; no number of a fight.
using System;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;

namespace CriticalMass.Sim.Core
{
    public static partial class DemoHooks
    {
        /// <summary>The player is a Farmer, on his feet and not at the hill.</summary>
        static bool Gardens(World w) => w.Actors[0].Cls == ClassId.Farmer && w.Actors[0].Alive && !ByTheHill(w);

        /// <summary>He was knocked out here a moment ago: this enemy has other things to do, unless the player strikes him and is not nearly beaten.</summary>
        public static bool Spared(World w, int id)
        {
            if (w.Demo == null) return false;
            BotsDemoConfig k = Cfg(w).Bots;
            BotsDemoState s = w.Demo.Bots;
            if (!(k.FarmerSpare > 0) || s.DownTick == World.NeverTick || w.Tick - s.DownTick >= k.FarmerSpare * w.Config.SimHz || !Gardens(w)) return false;
            double dx = w.X[0] - s.DownX, dz = w.Z[0] - s.DownZ;
            if (dx * dx + dz * dz > k.FarmerSpareNear * k.FarmerSpareNear) return false;
            return s.Struck != id || w.Tick - s.StruckTick >= 2 * w.Config.SimHz || w.Actors[0].Hp < 0.4 * w.Actors[0].MaxHp;
        }

        static void GardenStep(World w)
        {
            BotsDemoConfig k = Cfg(w).Bots;
            BotsDemoState s = w.Demo.Bots;
            if (k.FarmerSpare > 0)
            {
                if (!w.Actors[0].Alive && !s.Down) { s.DownX = w.X[0]; s.DownZ = w.Z[0]; s.DownTick = w.Tick; }
                s.Down = !w.Actors[0].Alive;
            }
            if (!(k.FarmerRuns > 0) || w.Match.Time >= k.FarmerCare || !Gardens(w)) { s.Runs = 0; s.RunWay = 0; return; }
            BotsState st = BotBrain.GetBotsState(w);
            int at = -1;
            for (int i = 1; i < w.ActorCount; i++)
                if (IsEnemy(w, i) && Fights(w, i) && w.Actors[i].AiState == AiState.Fight && st.Target[i] == 0 && Way(w, i) <= k.LetGoNear && (at < 0 || Way(w, i) < Way(w, at))) at = i;
            if (at < 0) { s.Runs = 0; s.RunWay = 0; return; }
            double way = Way(w, at);
            if (way > 3 && s.RunWay > 0 && way > s.RunWay - 1.5 / w.Config.SimHz) s.Runs++;   // he gets away, or nearly
            else if (s.Runs > 0) s.Runs--;
            s.RunWay = way;
            if (s.Runs < k.FarmerRuns * w.Config.SimHz) return;
            s.Chase[at] = -(int)(k.LetGoRest * w.Config.SimHz);
            s.Runs = 0;
        }

        /// <summary>BotFsm: an enemy is at the Farmer and was seen there: the nearest friend with free hands goes to help.</summary>
        internal static bool HelpsHim(World w, int id, out int foe)
        {
            foe = -1;
            if (w.Demo == null || id == 0 || w.Actors[id].Team != w.Actors[0].Team) return false;
            BotsDemoConfig k = Cfg(w).Bots;
            if (!(k.FarmerHelp > 0) || w.Match.Time >= k.FarmerCare || !Gardens(w) || !CanHelp(w, id)) return false;
            if (w.Demo.Bots.SeenTick == World.NeverTick || w.Tick - w.Demo.Bots.SeenTick > w.Config.SimHz) return false;
            for (int i = 1; i < w.ActorCount; i++)
                if (IsEnemy(w, i) && Fights(w, i) && Way(w, i) <= 10 && (foe < 0 || Way(w, i) < Way(w, foe))) foe = i;
            if (foe < 0) return false;
            double mine = HelpWay(w, id, foe);
            if (mine > k.FarmerHelp) return false;
            for (int j = 1; j < w.ActorCount; j++)
            {
                if (j == id || w.Actors[j].Team != w.Actors[0].Team || !CanHelp(w, j)) continue;
                double way = HelpWay(w, j, foe);
                if (way < mine || (way == mine && j < id)) return false;
            }
            return true;
        }

        static bool CanHelp(World w, int i) =>
            w.Actors[i].Alive && !Benched(w, i) && w.Actors[i].CarryAmount == 0 && w.Actors[i].Cls != ClassId.Healer && w.Actors[i].Hp >= 0.5 * w.Actors[i].MaxHp;

        /// <summary>One who is already on his way counts as 6 u nearer.</summary>
        static double HelpWay(World w, int i, int foe) =>
            Way(w, i) - (w.Actors[i].AiState == AiState.Fight && BotBrain.GetBotsState(w).Target[i] == foe ? 6 : 0);

        /// <summary>BotSteer: the field to walk along on the way to help.</summary>
        internal static int WayToHelp(World w, int id, int t, int normal)
        {
            if (!HelpsHim(w, id, out int foe) || foe != t) return normal;
            LooksFor(w, out _, out _, out int field);
            return field;
        }
    }
}
