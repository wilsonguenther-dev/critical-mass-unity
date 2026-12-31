// Demo tools: what the goal line of a player's first sandbox match says next. It reads the match and never writes it, so it is
// not part of the match's state or fingerprint; it lives beside the rules so that the no-Unity tests can play it.
using System;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Sim.Core
{
    /// <summary>The one thing worth telling the player now. None = the ordinary goal line about the hill.</summary>
    public enum GuideStep
    {
        None,
        Pillar, Follow, Stand, Gather, Throw, Feed,
        /// <summary>Who the kaiju chose.</summary>
        Hatch,
        /// <summary>Become a Miner and dig a bridge away; DigNow = he is one already.</summary>
        Dig, DigNow,
        HoldToTheEnd,
        /// <summary>The second match: the demo board, corruption up, then hatch; BoardHatch = the corruption is up already.</summary>
        Board, BoardHatch,
    }

    /// <summary>
    /// The guided first match. Nothing locks: every step is remembered as done from the first tick, whenever the player does it,
    /// and a step that is done or has waited long enough is passed over. All times are match time, so a frozen match waits too.
    /// </summary>
    public sealed class GuidedMatch
    {
        /// <summary>The pillar line gives up at this moment of the match; the next three this long after they came up.</summary>
        public const double PillarUntil = 40, StandWait = 40, GatherWait = 45;
        /// <summary>This much scoring on the hill counts as having understood it.</summary>
        public const double StandDone = 10;
        /// <summary>"The egg hatches in 10".</summary>
        public const double EggWarning = 10;
        /// <summary>How long the hatch line stays; when after the hatch the digging line comes, and how long it stays.</summary>
        public const double HatchShown = 20, DigAfter = 60, DigWait = 60;
        /// <summary>The last stretch of the match.</summary>
        public const double EndStretch = 90;

        public GuideStep Step { get; private set; }

        /// <summary>The guide has done its work: the egg hatched or the match is over. The next match is then the second one.</summary>
        public bool Over { get; private set; }

        /// <summary>Goes up by one when the player should be told that the egg hatches in EggWarning seconds.</summary>
        public int Warnings { get; private set; }

        World _world;
        bool _second;
        int _head, _tick, _at;
        double _since, _hatchedAt;
        bool _pillar, _arrived, _stood, _thrown, _fed, _dug, _warned;
        bool[] _bridge = Array.Empty<bool>();
        static readonly GuideStep[] Order = { GuideStep.Pillar, GuideStep.Follow, GuideStep.Stand, GuideStep.Gather, GuideStep.Feed };

        /// <summary>True when w is not the match this guide is following (another one, or the same one started again).</summary>
        public bool IsNew(World w) => w != _world || w.Tick < _tick;

        public void Begin(World w, bool second)
        {
            _world = w;
            _second = second;
            _head = w.EventHead;
            _tick = w.Tick;
            _at = 0;
            _since = 0;
            _hatchedAt = -1;
            _pillar = _arrived = _stood = _thrown = _fed = _dug = _warned = false;
            Over = false;
            Step = GuideStep.None;
            byte[] cells = w.Map.Cells;
            if (_bridge.Length != cells.Length) _bridge = new bool[cells.Length];
            for (int i = 0; i < cells.Length; i++) _bridge[i] = cells[i] == Cell.Bridge;
        }

        /// <summary>Looks at the match as it is now (any number of ticks later) and decides the step for fighter me.</summary>
        public void Tick(World w, int me)
        {
            _tick = w.Tick;
            if (me < 0 || me >= w.ActorCount) { Step = GuideStep.None; return; }
            See(w, me);
            double now = w.Match.Time;
            if (w.Match.Hatched && _hatchedAt < 0) _hatchedAt = now;
            if (w.Match.Hatched || w.Match.Phase == MatchPhase.Ended) Over = true;
            if (w.Match.Phase == MatchPhase.Ended) Step = GuideStep.None;
            else if (_second) Step = w.Match.Hatched ? GuideStep.None : DemoHooks.CorruptionNumber(w) >= DemoHooks.CorruptionMax ? GuideStep.BoardHatch : GuideStep.Board;
            else Step = w.Match.Hatched ? AfterTheHatch(w, me, now) : BeforeTheHatch(w, me, now);
        }

        void See(World w, int me)
        {
            Actor a = w.Actors[me];
            int head = w.EventHead;
            if (head - _head > World.EventCapacity) _head = head - World.EventCapacity;
            for (; _head < head; _head++)
            {
                SimEvent e = w.Events[_head % World.EventCapacity];
                if (e.A != me) continue;
                if (e.Type == SimEventType.Topple) _pillar |= e.Value > 0;
                else if (e.Type == SimEventType.DeliverBiomass) _fed |= e.Value > 0;
                else if (e.Type == SimEventType.Terraform) _dug |= e.Value == Terraform.Dug && e.B >= 0 && e.B < _bridge.Length && _bridge[e.B];
            }
            HillDef hill = w.Map.Hill;
            double dx = w.X[me] - hill.X, dz = w.Z[me] - hill.Z, r = w.Config.Hill.Radius;
            _arrived |= a.Alive && dx * dx + dz * dz < r * r;
            _stood |= a.HillSeconds >= StandDone;
            if (_thrown || w.Demo == null) return;
            BiomassDemoState piles = w.Demo.Biomass;
            for (int k = 0; k < BiomassDemoState.PileCapacity; k++) if (piles.PileUnits[k] > 0 && piles.PileOwner[k] == me) { _thrown = true; return; }
        }

        GuideStep BeforeTheHatch(World w, int me, double now)
        {
            if (!_warned && w.Config.HatchSeconds - now <= EggWarning)
            {
                _warned = true;
                Warnings++;
            }
            for (; _at < Order.Length && Passed(w, me, Order[_at], now); _at++) _since = now;
            if (_at >= Order.Length) return GuideStep.None;
            return Order[_at] == GuideStep.Gather && Holds(w, me) ? GuideStep.Throw : Order[_at];
        }

        /// <summary>Done, or it has waited long enough. A player who fed the egg has learned to carry: he is not sent back to a bush.</summary>
        bool Passed(World w, int me, GuideStep s, double now)
        {
            switch (s)
            {
                case GuideStep.Pillar: return _pillar || now >= PillarUntil || Pillar(w, me) < 0;
                case GuideStep.Follow: return _arrived;
                case GuideStep.Stand: return _stood || now - _since >= StandWait;
                case GuideStep.Gather: return _thrown || _fed || now - _since >= GatherWait;
                default: return _fed;
            }
        }

        GuideStep AfterTheHatch(World w, int me, double now)
        {
            double since = now - _hatchedAt;
            if (since < HatchShown) return GuideStep.Hatch;
            if (!DemoHooks.FreePlay(w) && w.Config.MatchSeconds - now <= EndStretch) return GuideStep.HoldToTheEnd;
            if (_dug || since < DigAfter || since >= DigAfter + DigWait) return GuideStep.None;
            return w.Actors[me].Cls == ClassId.Miner ? GuideStep.DigNow : GuideStep.Dig;
        }

        static bool Holds(World w, int me) => w.Actors[me].Carry == CarryKind.Biomass && w.Actors[me].CarryAmount > 0;

        // ---------------------------------------------------------------- where it is

        /// <summary>The nearest place to do the step at. False for a step without one, and for the hill and the egg, which have
        /// their own marks on screen all match long.</summary>
        public bool Place(World w, int me, out double x, out double z)
        {
            x = z = 0;
            if (me < 0 || me >= w.ActorCount) return false;
            double best = double.PositiveInfinity;
            switch (Step)
            {
                case GuideStep.Pillar:
                    int k = Pillar(w, me);
                    if (k < 0) return false;
                    x = w.Map.Decorations[k].Cx + 0.5;
                    z = w.Map.Decorations[k].Cz + 0.5;
                    return true;
                case GuideStep.Gather:
                    foreach (ResourceNode n in w.Nodes)
                        if (n.Kind == NodeKind.Biomass && n.Charges > 0) Nearer(w, me, n.X, n.Z, ref best, ref x, ref z);
                    return best < double.PositiveInfinity;
                case GuideStep.Dig:
                case GuideStep.DigNow:
                    for (int i = 0; i < _bridge.Length; i++)
                        if (_bridge[i] && w.Map.Cells[i] == Cell.Bridge) Nearer(w, me, i % w.Map.Width + 0.5, i / w.Map.Width + 0.5, ref best, ref x, ref z);
                    return best < double.PositiveInfinity;
                default:
                    return false;
            }
        }

        static void Nearer(World w, int me, double nx, double nz, ref double best, ref double x, ref double z)
        {
            double dx = nx - w.X[me], dz = nz - w.Z[me], d = dx * dx + dz * dz;
            if (d >= best) return;
            best = d;
            x = nx;
            z = nz;
        }

        /// <summary>The standing pillar nearest the player, or -1.</summary>
        static int Pillar(World w, int me)
        {
            DecorationDef[] all = w.Map.Decorations;
            int best = -1;
            double bestD = double.PositiveInfinity;
            for (int k = 0; all != null && k < all.Length; k++)
            {
                if (w.Topple.Fallen[k] != Topple.Standing) continue;
                double dx = all[k].Cx + 0.5 - w.X[me], dz = all[k].Cz + 0.5 - w.Z[me], d = dx * dx + dz * dz;
                if (d < bestD) { bestD = d; best = k; }
            }
            return best;
        }
    }
}
