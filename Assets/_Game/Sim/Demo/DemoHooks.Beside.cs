// Demo tools: nobody stands beside the player with nothing to do. An enemy who has him in reach and has not struck for a moment strikes now, or
// springs back a step and comes again with a blow; one who is a step too far runs that step. In the player's first life two do not strike him together. And a hurt friend does not walk away in the moment a fight with the player begins.
// Only when they strike and where they step: no number of a fight is touched, and every blow keeps its wind-up.
using System;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Sim.Core
{
    public static partial class DemoHooks
    {
        const int SaltFeint = 905;
        /// <summary>An enemy in sight within this distance of the player comes at him, u.</summary>
        const double ComesFrom = 14, AtHim = 9;

        /// <summary>BeginStep: how long each enemy has been beside the player without a blow, and who comes at the player.</summary>
        static void BesideStep(World w)
        {
            BotsDemoConfig k = Cfg(w).Bots;
            BotsDemoState s = w.Demo.Bots;
            if (k.StayWith > 0) FoeStep(w);
            if (!(k.Patience > 0)) return;
            BotsState st = BotBrain.GetBotsState(w);
            Actor p = w.Actors[0];
            for (int i = 1; i < w.ActorCount; i++)
            {
                Actor a = w.Actors[i];
                if (a.Team == p.Team) continue;
                if (!a.Alive || !p.Alive || Benched(w, i) || a.AiState != AiState.Fight || st.Target[i] != 0) { s.Beside[i] = s.StepBack[i] = 0; s.Feinted[i] = false; continue; }
                if (a.SwingPending || a.HitStunTicks > 0) { s.Beside[i] = s.StepBack[i] = 0; s.Feinted[i] = false; continue; }
                if (s.StepBack[i] > 0) { s.StepBack[i]--; continue; }
                if (p.SpawnProtect > 0 || Way(w, i) > w.Config.Class(a.Cls).AttackRange * (k.StepsUp ? 1.5 : 1) + (k.StepsUp ? 0 : 0.5)) { s.Beside[i] = 0; continue; }
                int near = ++s.Beside[i], enough = (int)(k.Patience * w.Config.SimHz);
                if (near < enough || (s.Feinted[i] ? !LetsOneStrike(w, i) && a.Cls != ClassId.Healer : near != enough)) continue;   // who has to wait for another one keeps moving, and so does a Healer: her presses mend
                if (a.Cls != ClassId.Healer && BotSkill.Roll(w, i, SaltFeint, w.Tick) >= (FirstLife(w) ? k.FeintsFirst : k.Feints)) continue;
                s.StepBack[i] = (int)(k.FeintSeconds * w.Config.SimHz);
                s.Beside[i] = 0;
                s.Feinted[i] = true;
            }
        }

        /// <summary>BotSteer: he has hesitated long enough, or has just sprung back: the next blow is not held.</summary>
        internal static bool Impatient(World w, int id, int target) =>
            target == 0 && w.Demo != null && Cfg(w).Bots.Patience > 0 && w.Actors[id].Team != w.Actors[0].Team
            && (w.Demo.Bots.Feinted[id] || w.Demo.Bots.Beside[id] >= (int)(Cfg(w).Bots.Patience * w.Config.SimHz));

        /// <summary>BotSteer: he springs back a step, his face to the player.</summary>
        public static bool StepsBack(World w, int id, int target) => target == 0 && w.Demo != null && w.Demo.Bots.StepBack[id] > 0;

        /// <summary>BotSteer: he is at the player, but d is too far for his blow: he runs the last step.</summary>
        internal static bool RunsUp(World w, int id, int target, double d, double range) =>
            target == 0 && d > range && w.Demo != null && Cfg(w).Bots.StepsUp && w.Actors[id].Team != w.Actors[0].Team;

        /// <summary>BotSteer: it is the player's first life, this enemy's blow would reach him, and another one is striking him or has just done so: this one waits.</summary>
        internal static bool LetsOneStrike(World w, int id)
        {
            if (w.Demo == null || !(Cfg(w).Bots.SecondWaits > 0) || !IsEnemy(w, id) || !FirstLife(w) || !w.Actors[0].Alive || !CouldHit(w, id)) return false;
            BotsDemoState s = w.Demo.Bots;
            if (s.Struck > 0 && s.Struck != id && w.Tick - s.StruckTick < Cfg(w).Bots.SecondWaits * w.Config.SimHz) return true;
            for (int i = 1; i < w.ActorCount; i++)
                if (i != id && IsEnemy(w, i) && w.Actors[i].Alive && (w.Actors[i].SwingPending || w.Tick - w.Actors[i].SwingTick <= w.Dur.AttackWindup[(int)w.Actors[i].Cls] + 2 || (i < id && w.Inputs[i].Attack && w.Actors[i].AttackCd <= 0)) && CouldHit(w, i)) return true;   // his blow lands now, or he begins it in this very step
            return false;
        }

        /// <summary>His blow, begun now, could reach the player: he is after him, or stands near with his face to him.</summary>
        static bool CouldHit(World w, int id)
        {
            Actor a = w.Actors[id];
            double d = Way(w, id), range = w.Config.Class(a.Cls).AttackRange;
            if (BotBrain.GetBotsState(w).Target[id] == 0) return d <= range + 2;   // he walks on while he winds up
            return d <= range + 1.2 && (w.X[0] - w.X[id]) * JsMath.Cos(a.Facing) + (w.Z[0] - w.Z[id]) * JsMath.Sin(a.Facing) >= 0;
        }

        /// <summary>Since when an enemy the player can see has been at him, away from the hill; three seconds without one end it.</summary>
        static void FoeStep(World w)
        {
            BotsDemoState s = w.Demo.Bots;
            int foe = w.Actors[0].Alive && !ByTheHill(w) ? FoeAt(w) : -1;
            if (foe < 0) return;
            if (s.FoeLast == World.NeverTick || w.Tick - s.FoeLast > 3 * w.Config.SimHz) s.FoeSince = w.Tick;
            s.FoeLast = w.Tick;
        }

        /// <summary>The nearest enemy fighter within ComesFrom of the player with nothing between them, or within AtHim (the stones round the egg hide nobody); -1 nobody.</summary>
        static int FoeAt(World w)
        {
            int foe = -1;
            for (int i = 1; i < w.ActorCount; i++)
                if (IsEnemy(w, i) && Fights(w, i) && Way(w, i) <= ComesFrom && (foe < 0 || Way(w, i) < Way(w, foe)) && (Way(w, i) <= AtHim || SegmentClear.Clear(w.Map, w.X[i], w.Z[i], w.X[0], w.Z[0]))) foe = i;
            return foe;
        }

        /// <summary>BotFsm: a fight with the player begins and this friend is beside him: he stays for its first seconds, unless he is nearly dead.</summary>
        public static bool StaysWithHim(World w, int id, out int foe)
        {
            foe = -1;
            if (w.Demo == null || id == 0 || !(Cfg(w).Bots.StayWith > 0) || w.Actors[id].Team != w.Actors[0].Team) return false;
            BotsDemoConfig k = Cfg(w).Bots;
            BotsDemoState s = w.Demo.Bots;
            Actor a = w.Actors[id];
            if (s.FoeLast == World.NeverTick || w.Tick - s.FoeLast > w.Config.SimHz || w.Tick - s.FoeSince > k.StayWith * w.Config.SimHz) return false;
            if (a.Cls == ClassId.Healer || a.Hp < k.StayLife * a.MaxHp || a.CarryAmount > 0 || Way(w, id) > 12 || Benched(w, id)) return false;
            foe = FoeAt(w);
            return foe >= 0;
        }
    }
}
