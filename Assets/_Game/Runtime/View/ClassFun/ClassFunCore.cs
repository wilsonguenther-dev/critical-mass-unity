using System;
using System.Collections.Generic;
using CriticalMass.Sim;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;

namespace CriticalMass.Runtime.View
{
    public enum ClassSign : byte
    {
        /// <summary>Warrior Actor stepped on the hill and it changed for his team; TwoBodiesGone: he stepped off and it changed back.</summary>
        TwoBodies, TwoBodiesGone,
        /// <summary>Actor was hurt by Other's blast; Blast: Actor's blast hurt Count enemies.</summary>
        BlastBody, Blast,
        /// <summary>Healer Other healed Actor, who was nearly gone.</summary>
        Saved,
        /// <summary>Actor fed the egg Count pieces.</summary>
        Fed,
        /// <summary>Builder Other struck Actor from beside his own walls.</summary>
        HomeHit,
    }

    public struct ClassSignal
    {
        public ClassSign Sign;
        public int Actor, Other, Count;
        public double X, Z;
        public TeamId Team;
    }

    /// <summary>
    /// Reads, once a tick, what the rules already did and says which class signs it earns. No drawing, no clock but the match's own
    /// ticks, nothing written to the World.
    /// </summary>
    public sealed class ClassFunCore
    {
        /// <summary>The signs of the tick just read.</summary>
        public readonly List<ClassSignal> Now = new List<ClassSignal>(32);

        const int Long = 1 << 28;
        World _w;
        int _epoch, _tick, _head;
        HillState _hill;
        bool[] _in = Array.Empty<bool>(), _holds;
        int[] _enter, _leave, _shown, _saveTick, _saveBy, _saved;

        /// <summary>Saves that stood the test of time, by Healer.</summary>
        public int SavesOf(int id) => id >= 0 && id < _in.Length ? _saved[id] : 0;

        void Begin(World w)
        {
            int n = w.Actors.Length;
            _w = w;
            _epoch = w.Epoch;
            _head = w.EventHead;
            _hill = w.Match.HillState;
            _in = new bool[n];
            _holds = new bool[n];
            _enter = new int[n];
            _leave = new int[n];
            _shown = new int[n];
            _saveTick = new int[n];
            _saveBy = new int[n];
            _saved = new int[n];
            for (int i = 0; i < n; i++)
            {
                _enter[i] = _leave[i] = _shown[i] = -Long;
                _saveBy[i] = -1;
                // who stands there already did not just step on
                if (i < w.ActorCount) _in[i] = OnHill(w, i);
            }
            ClassFun.Saves = new int[n];
        }

        static bool OnHill(World w, int i)
        {
            if (!w.Actors[i].Alive) return false;
            double dx = w.X[i] - w.Map.Hill.X, dz = w.Z[i] - w.Map.Hill.Z, r = w.Config.Hill.Radius;
            return dx * dx + dz * dz < r * r;
        }

        /// <summary>How good a state of the hill is for a team: theirs, nobody's or both's, ours (pure).</summary>
        public static int Worth(HillState s, TeamId team) =>
            s == HillState.Azure ? (team == TeamId.Azure ? 1 : -1) : s == HillState.Crimson ? (team == TeamId.Crimson ? 1 : -1) : 0;

        static int Ticks(World w, double seconds) => (int)Math.Round(seconds * w.Config.SimHz);

        public void OnTick(World w)
        {
            Now.Clear();
            if (!ReferenceEquals(w, _w) || w.Epoch != _epoch || w.Tick < _tick || w.EventHead < _head || w.Actors.Length != _in.Length) Begin(w);
            _tick = w.Tick;
            int from = Math.Max(_head, w.EventHead - World.EventCapacity);
            for (int k = from; k < w.EventHead; k++) Read(w, w.Events[k % World.EventCapacity]);
            _head = w.EventHead;
            Hill(w);
            Saves(w);
        }

        void Add(ClassSign sign, int actor, int other, int count, double x, double z, TeamId team) =>
            Now.Add(new ClassSignal { Sign = sign, Actor = actor, Other = other, Count = count, X = x, Z = z, Team = team });

        static bool Valid(World w, int id) => id >= 0 && id < w.ActorCount;

        void Read(World w, in SimEvent e)
        {
            switch (e.Type)
            {
                case SimEventType.Hit:
                    if (!Valid(w, e.A) || !Valid(w, e.B) || e.A == e.B || !(e.Value > 0)) return;
                    if (e.Cause == DamageCause.Explosion) Add(ClassSign.BlastBody, e.A, e.B, 1, w.X[e.A], w.Z[e.A], w.Actors[e.B].Team);
                    else if (ClassFun.AtHome(w, e.B)) Add(ClassSign.HomeHit, e.A, e.B, 1, w.X[e.A], w.Z[e.A], w.Actors[e.B].Team);
                    return;
                case SimEventType.Explosion:
                    if (Valid(w, e.A) && e.Value >= 1) Add(ClassSign.Blast, e.A, -1, (int)Math.Round(e.Value), e.X, e.Z, w.Actors[e.A].Team);
                    return;
                case SimEventType.HealLanded:
                {
                    if (!Valid(w, e.A) || !Valid(w, e.B) || e.A == e.B || !(e.Value > 0) || w.Actors[e.B].Cls != ClassId.Healer) return;
                    Actor f = w.Actors[e.A];
                    if (!f.Alive || _saveBy[e.A] >= 0 || !(f.Hp - e.Value < ClassFun.SaveUnder * f.MaxHp)) return;
                    _saveBy[e.A] = e.B;
                    _saveTick[e.A] = w.Tick;
                    Add(ClassSign.Saved, e.A, e.B, 1, w.X[e.A], w.Z[e.A], f.Team);
                    return;
                }
                case SimEventType.DeliverBiomass:
                {
                    int n = (int)Math.Round(e.Value);
                    if (!Valid(w, e.A) || n <= 0) return;
                    // a load of two kinds is two events: one armful, one stream
                    for (int i = 0; i < Now.Count; i++)
                        if (Now[i].Sign == ClassSign.Fed && Now[i].Actor == e.A) { ClassSignal s = Now[i]; s.Count += n; Now[i] = s; return; }
                    Add(ClassSign.Fed, e.A, -1, n, e.X, e.Z, w.Actors[e.A].Team);
                    return;
                }
            }
        }

        void Hill(World w)
        {
            for (int i = 0; i < w.ActorCount; i++)
            {
                bool there = OnHill(w, i);
                if (there != _in[i]) { if (there) _enter[i] = w.Tick; else _leave[i] = w.Tick; }
                _in[i] = there;
            }
            HillState was = _hill, now = w.Match.HillState;
            _hill = now;
            int window = Ticks(w, ClassFun.StepWindow), came = -1, went = -1;
            for (int i = 0; i < w.ActorCount; i++)
            {
                Actor a = w.Actors[i];
                if (a.Cls != ClassId.Warrior) { _holds[i] = false; continue; }
                int better = was == now || was == HillState.Neutral ? 0 : Worth(now, a.Team) - Worth(was, a.Team);
                if (better > 0 && _in[i] && w.Tick - _enter[i] <= window && MechRules.HillWeight(w, i) > 1 && (came < 0 || _enter[i] > _enter[came])) came = i;
                if (better < 0 && !_in[i] && _holds[i] && w.Tick - _leave[i] <= window && (went < 0 || _leave[i] > _leave[went])) went = i;
                if (!_in[i] && w.Tick - _leave[i] > window) _holds[i] = false;
            }
            if (came >= 0 && w.Tick - _shown[came] >= Ticks(w, ClassFun.SameWarriorEvery))
            {
                _shown[came] = w.Tick;
                _holds[came] = true;
                Add(ClassSign.TwoBodies, came, -1, MechRules.HillWeight(w, came), w.X[came], w.Z[came], w.Actors[came].Team);
            }
            if (went >= 0)
            {
                _holds[went] = false;
                Add(ClassSign.TwoBodiesGone, went, -1, 1, w.X[went], w.Z[went], w.Actors[went].Team);
            }
        }

        void Saves(World w)
        {
            int stand = Ticks(w, ClassFun.StillUpSeconds);
            bool over = w.Match.Phase != MatchPhase.Playing;
            for (int i = 0; i < w.ActorCount; i++)
            {
                int by = _saveBy[i];
                if (by < 0) continue;
                if (!w.Actors[i].Alive) { _saveBy[i] = -1; continue; }
                // he still stands when the match ends: that counts as well
                if (!over && w.Tick - _saveTick[i] < stand) continue;
                _saved[by]++;
                ClassFun.Saves[by] = _saved[by];
                _saveBy[i] = -1;
            }
        }
    }
}
