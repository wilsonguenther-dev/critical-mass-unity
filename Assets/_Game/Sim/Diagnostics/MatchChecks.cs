// The part of the match check list that needs only the rules, so that a headless match runs it too: a fighter who wants to walk and
// does not get anywhere, two enemies beside each other and nobody swings, a fighter off the ground. The checks that need the drawn
// game are in Runtime/Game/Data/MatchWatch.cs. A pure observer (see MatchRecord).
using System;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Sim.Diagnostics
{
    /// <summary>Feeds MatchRecord.Flag when something lasts too long, once, and MatchRecord.FlagOver when it ends.</summary>
    public sealed class MatchChecks
    {
        public const string Stuck = "stuck", StandOff = "stand-off", OffGround = "off-ground";
        /// <summary>Walking for this long without leaving a circle of this size is being stuck.</summary>
        public const double StuckSeconds = 5, StuckRadius = 0.75;
        /// <summary>Two enemies this close, with nothing between them, for this long and neither did a thing.</summary>
        public const double StandOffSeconds = 2, StandOffMetres = 3;
        public const double OffGroundSeconds = 0.5;
        /// <summary>A pause in the walking shorter than this does not count as having stopped.</summary>
        const double PauseSeconds = 0.5;

        int _n;
        double _hz;
        double[] _ax, _az;              // where the walk that goes nowhere began
        int[] _from, _rest, _act, _off;  // its tick; ticks without asking to walk; last tick he did something; ticks off the ground
        bool[] _stuck, _offTold;
        int[,] _near;                   // the tick the two came together, 0 = they are apart
        bool[,] _told;

        /// <summary>The fighter asks to walk: a player's keys or a bot's choice, whatever the ground makes of it. Pure.</summary>
        public static bool WantsToWalk(World w, int id)
        {
            InputFrame f = w.Inputs[id];
            return f.MoveX * f.MoveX + f.MoveZ * f.MoveZ > 0.3 * 0.3;
        }

        public void Begin(World w)
        {
            _n = w.ActorCount;
            _hz = w.Config.SimHz;
            _ax = new double[_n];
            _az = new double[_n];
            _from = new int[_n];
            _rest = new int[_n];
            _act = new int[_n];
            _off = new int[_n];
            _stuck = new bool[_n];
            _offTold = new bool[_n];
            _near = new int[_n, _n];
            _told = new bool[_n, _n];
            for (int i = 0; i < _n; i++) { _from[i] = _act[i] = w.Tick; _ax[i] = w.X[i]; _az[i] = w.Z[i]; }
        }

        /// <summary>Everything that counts as doing something in a fight.</summary>
        public void Event(World w, SimEvent e)
        {
            switch (e.Type)
            {
                case SimEventType.Ability when e.Value < 0: return;   // refused: nothing happened
                case SimEventType.AttackStart: case SimEventType.AttackContact: case SimEventType.Ability: case SimEventType.TntThrown:
                case SimEventType.HealCast: case SimEventType.Dodge: case SimEventType.Lunge: case SimEventType.HeavyRelease: case SimEventType.Feint:
                case SimEventType.Respawn:
                    Act(w, e.A);
                    return;
                case SimEventType.Hit:
                    Act(w, e.A);
                    Act(w, e.B);
                    return;
            }
        }

        void Act(World w, int id)
        {
            if (id >= 0 && id < _n) _act[id] = w.Tick;
        }

        static bool Here(World w, int i) => w.Actors[i].Alive && !DemoHooks.Benched(w, i);

        public void Tick(World w, MatchRecord to)
        {
            bool still = DemoHooks.BotsFrozen(w) || w.Match.Phase == MatchPhase.Ended;
            for (int i = 0; i < _n; i++)
            {
                Actor a = w.Actors[i];
                bool here = !still && Here(w, i), can = here && a.HitStunTicks <= 0 && a.StandUp <= 0;
                Walk(w, to, i, can);
                Ground(w, to, i, can && a.AirLen == 0);
            }
            for (int i = 0; i < _n; i++)
                for (int j = i + 1; j < _n; j++)
                    if (w.Actors[i].Team != w.Actors[j].Team) Pair(w, to, i, j, !still);
        }

        void Walk(World w, MatchRecord to, int i, bool can)
        {
            _rest[i] = can && WantsToWalk(w, i) ? 0 : _rest[i] + 1;
            double dx = w.X[i] - _ax[i], dz = w.Z[i] - _az[i];
            // A fighter who swings is fighting, not stuck.
            bool on = can && _rest[i] <= PauseSeconds * _hz && dx * dx + dz * dz <= StuckRadius * StuckRadius && _act[i] < w.Tick;
            if (!on)
            {
                if (_stuck[i]) to.FlagOver(Stuck, i, -1, (w.Tick - _from[i]) / _hz);
                _stuck[i] = false;
                _ax[i] = w.X[i];
                _az[i] = w.Z[i];
                _from[i] = w.Tick;
                return;
            }
            if (_stuck[i] || w.Tick - _from[i] < StuckSeconds * _hz) return;
            _stuck[i] = true;
            to.Flag(Stuck, i, -1, w.X[i], w.Z[i], "walks for " + (int)StuckSeconds + " seconds and gets nowhere, on his way to: " + w.Actors[i].AiState);
        }

        void Ground(World w, MatchRecord to, int i, bool standing)
        {
            bool off = standing && !MapGrid.IsWalkableType(MapGrid.CellAt(w.Map, w.X[i], w.Z[i]));
            _off[i] = off ? _off[i] + 1 : 0;
            if (!off && _offTold[i]) { _offTold[i] = false; to.FlagOver(OffGround, i, -1, OffGroundSeconds); }
            if (!off || _offTold[i] || _off[i] < OffGroundSeconds * _hz) return;
            _offTold[i] = true;
            to.Flag(OffGround, i, -1, w.X[i], w.Z[i], "stands where there is no ground to stand on");
        }

        void Pair(World w, MatchRecord to, int i, int j, bool on)
        {
            double dx = w.X[i] - w.X[j], dz = w.Z[i] - w.Z[j];
            on = on && Here(w, i) && Here(w, j) && dx * dx + dz * dz <= StandOffMetres * StandOffMetres && w.Actors[i].SpawnProtect <= 0 && w.Actors[j].SpawnProtect <= 0
                && SegmentClear.Clear(w.Map, w.X[i], w.Z[i], w.X[j], w.Z[j]);
            if (on && _near[i, j] == 0) _near[i, j] = w.Tick;
            int since = Math.Max(_near[i, j], Math.Max(_act[i], _act[j]));
            if (_told[i, j])
            {
                if (on && _act[i] < w.Tick && _act[j] < w.Tick) return;
                int from = Began(i, j);
                to.FlagOver(StandOff, i, j, (w.Tick - from) / _hz);
                _told[i, j] = false;
            }
            if (!on) { _near[i, j] = 0; return; }
            if (w.Tick - since < StandOffSeconds * _hz) return;
            _told[i, j] = true;
            _near[j, i] = since;   // the other half of the table keeps when it began
            to.Flag(StandOff, i, j, (w.X[i] + w.X[j]) / 2, (w.Z[i] + w.Z[j]) / 2,
                "two enemies " + Math.Sqrt(dx * dx + dz * dz).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " m apart for " + (int)StandOffSeconds + " seconds and nobody swings");
        }

        int Began(int i, int j) => _near[j, i];

        /// <summary>The match is over: whatever still goes on ends here.</summary>
        public void Finish(MatchRecord to)
        {
            int now = (int)Math.Round(to.Now * _hz);
            for (int i = 0; i < _n; i++)
            {
                if (_stuck[i]) to.FlagOver(Stuck, i, -1, (now - _from[i]) / _hz);
                for (int j = i + 1; j < _n; j++) if (_told[i, j]) to.FlagOver(StandOff, i, j, (now - Began(i, j)) / _hz);
            }
        }
    }
}
