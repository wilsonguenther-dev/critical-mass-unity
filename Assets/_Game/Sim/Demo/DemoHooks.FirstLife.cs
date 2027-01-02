// Demo tools: the first minute of a player who may never have played. Only whom the enemies choose and how early they play at their best;
// health, damage, speed and aim of everybody stay as they are. Off in Hard and outside a sandbox match.
using System;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;

namespace CriticalMass.Sim.Core
{
    public static partial class DemoHooks
    {
        /// <summary>The player has not knocked out anybody yet, and the match is young: one enemy at a time fights him.</summary>
        public static bool FirstLife(World w) =>
            w.Demo != null && Cfg(w).Bots.FirstLife > 0 && w.Match.Time < Cfg(w).Bots.FirstLife && w.Demo.Bots.KnockOuts < Cfg(w).Bots.FirstEnough
            && (!w.Demo.Bots.FirstDone || w.Tick - w.Demo.Bots.DoneTick < Cfg(w).Bots.FirstBreath * Slow(w));

        static bool FirstEasy(World w) =>
            FirstLife(w) && (!w.Demo.Bots.FirstDone || w.Tick - w.Demo.Bots.DoneTick < Cfg(w).Bots.FirstEasy * Slow(w));

        /// <summary>Steps a second, by the share of the breath he gets.</summary>
        static double Slow(World w)
        {
            BotsDemoConfig k = Cfg(w).Bots;
            double at = w.Demo.Bots.DoneTick / (double)w.Config.SimHz;
            return w.Config.SimHz * Math.Max(0, Math.Min(1, (at - k.FirstQuick) / Math.Max(0.01, k.FirstSlow - k.FirstQuick)));
        }

        /// <summary>BotSkill: the player's friends start level with the enemies.</summary>
        internal static BotDifficulty FriendSkill(World w, int id, BotDifficulty d) =>
            id > 0 && d == BotDifficulty.Normal && w.Demo != null && Cfg(w).Bots.FirstLife > 0 && !w.Demo.Bots.Awake[id] && Nth(w, id) <= Cfg(w).Bots.FirstFriends ? BotDifficulty.Easy : d;

        /// <summary>His place among the player's computer friends, from 1.</summary>
        static int Nth(World w, int id)
        {
            int n = 0;
            for (int i = 1; i <= id; i++) if (w.Actors[i].Team == w.Actors[0].Team) n++;
            return n;
        }

        static void WakeFriends(World w)
        {
            if (Cfg(w).Bots.FirstFriends <= 0 || FirstEasy(w)) return;
            for (int i = 0; i < w.ActorCount; i++)
                if (!w.Demo.Bots.Awake[i] && w.Actors[i].Team == w.Actors[0].Team && Unseen(w, i, Cfg(w).Bots.FollowUnseen)) w.Demo.Bots.Awake[i] = true;
        }

        /// <summary>This enemy looks for somebody else: another one is with the player.</summary>
        public static bool LeavesHim(World w, int id) =>
            w.Actors[id].Team != w.Actors[0].Team && (Spared(w, id) || (FirstLife(w) && w.Demo.Bots.One != id && (w.Demo.Bots.One > 0 || w.Demo.Bots.Sharp[id] > 0)));

        static void FirstLifeStep(World w)
        {
            BotsDemoConfig k = Cfg(w).Bots;
            if (!(k.FirstLife > 0)) return;
            BotsDemoState s = w.Demo.Bots;
            WakeFriends(w);
            GardenStep(w);
            bool first = FirstLife(w);
            for (int e = Math.Max(s.EventsRead, w.EventHead - World.EventCapacity); e < w.EventHead; e++)
            {
                SimEvent ev = w.Events[e % World.EventCapacity];
                if (ev.Type == SimEventType.Hit && ev.A == 0 && IsEnemy(w, ev.B)) { s.Struck = ev.B; s.StruckTick = w.Tick; }
                if (first && ev.Type == SimEventType.Death && ev.B == 0 && IsEnemy(w, ev.A) && ++s.KnockOuts == 1) { s.FirstDone = true; s.DoneTick = w.Tick; }
            }
            s.EventsRead = w.EventHead;
            if (!FirstLife(w) || !w.Actors[0].Alive) { s.One = -1; return; }

            double now = s.One > 0 && Fights(w, s.One) ? Way(w, s.One) : double.PositiveInfinity;
            if (now > k.FirstNear + 2) s.One = -1;
            // whoever has just struck him goes on with it, if the other one is not at him already
            if (s.Struck > 0 && s.Struck != s.One && w.Tick - s.StruckTick < 2 * w.Config.SimHz && now > 3.5 && Fights(w, s.Struck) && Way(w, s.Struck) <= 5) { s.One = s.Struck; return; }
            if (now <= 5) return;
            double best = s.One > 0 ? Worth(w, s.One) - 2 : double.PositiveInfinity;
            for (int i = 1; i < w.ActorCount; i++)
            {
                if (i == s.One || !IsEnemy(w, i) || !Fights(w, i) || s.Sharp[i] > 0 || Way(w, i) > k.FirstNear) continue;
                double v = Worth(w, i);
                if (v >= best) continue;
                best = v;
                s.One = i;
            }
        }

        static bool IsEnemy(World w, int i) => i > 0 && i < w.ActorCount && w.Actors[i].Team != w.Actors[0].Team;

        static bool Fights(World w, int i) => w.Actors[i].Alive && !Benched(w, i) && w.Actors[i].Cls != ClassId.Healer;

        static double Way(World w, int i)
        {
            double dx = w.X[i] - w.X[0], dz = w.Z[i] - w.Z[0];
            return Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>The nearest, and of two as near the one who is easier to beat.</summary>
        static double Worth(World w, int i)
        {
            Actor a = w.Actors[i];
            return Way(w, i) + 4 * a.Hp / a.MaxHp + (a.Cls == ClassId.Warrior ? 4 : 0) + 4 * w.Demo.Bots.Sharp[i];
        }
    }
}
