// The match record: what happened in one match, as plain lines of text, the same for a headless match, a played one and a filmed one.
// Format and tools: tools/data/README.md. Read by tools/data/match_report.py.
//
// A pure observer, like PlayerSeatLog: it reads the World after a tick and never writes it, so the StateHash of a match is the same
// with and without it (Sim.Tests/Diagnostics/MatchRecordTests). No Unity types, no clock, no files: the caller gives it a sink.
// Nothing about a person or a computer goes in: fighters are numbers, times are match times. Not constructed, it costs nothing.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using CriticalMass.Sim.Maps;

namespace CriticalMass.Sim.Diagnostics
{
    /// <summary>Writes one match, one line an event (tab between fields), and everybody's place four times a second.</summary>
    public sealed class MatchRecord
    {
        public const int FormatVersion = 1;
        public const double PlacesPerSecond = 4;

        readonly IPlayerSeatLogSink _out;
        readonly StringBuilder _b = new StringBuilder(1024), _frames = new StringBuilder(256);
        readonly List<KeyValuePair<string, double>> _parts = new List<KeyValuePair<string, double>>();
        World _w;
        int _epoch, _head, _every, _framesAt;
        bool _ended;
        string[] _who = Array.Empty<string>();
        int[] _load = Array.Empty<int>(), _thrown = Array.Empty<int>();
        bool[] _air = Array.Empty<bool>(), _given = Array.Empty<bool>();
        double[] _healed = Array.Empty<double>();

        /// <summary>headless, played or filmed.</summary>
        public string Source = "headless";
        /// <summary>The build's version and commit; never a name or a path.</summary>
        public string Build = "";
        /// <summary>The fighter whose match it is: the player's, or the one in his place when a bot plays it.</summary>
        public int Player;
        /// <summary>A person or a program is at the keys; false = a bot plays him.</summary>
        public bool PlayedByHand;
        public int Lines { get; private set; }
        /// <summary>The checks that need only the rules (stuck, a stand-off, off the ground). Null: not run.</summary>
        public MatchChecks Checks;

        public MatchRecord(IPlayerSeatLogSink sink) => _out = sink ?? throw new ArgumentNullException(nameof(sink));

        // ---------------------------------------------------------------- lines

        static string N(double v, string format) => double.IsNaN(v) || double.IsInfinity(v) ? "0" : v.ToString(format, CultureInfo.InvariantCulture);

        /// <summary>A field never holds the two signs that part fields and lines. Pure (tests).</summary>
        public static string Clean(string s) => string.IsNullOrEmpty(s) ? "" : s.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');

        MatchRecord F(string s) { _b.Append('\t').Append(s); return this; }
        MatchRecord F(int v) { _b.Append('\t').Append(v.ToString(CultureInfo.InvariantCulture)); return this; }
        MatchRecord F(double v, string format = "0.##") { _b.Append('\t').Append(N(v, format)); return this; }
        MatchRecord Start(string kind) { _b.Clear().Append(kind); return this; }
        MatchRecord At(string kind) => Start(kind).F(Now, "0.00");
        void End() { _out.WriteLine(_b.ToString()); Lines++; }

        /// <summary>Seconds since the match began, by ticks: a clock that is held does not stop it.</summary>
        public double Now => _w == null ? 0 : _w.Tick / _w.Config.SimHz;

        void Head(string key, string value) => Start("head").F(key).F(Clean(value)).End();
        void Place(string what, double x, double z, double r, string name) => Start("place").F(what).F(x).F(z).F(r).F(name).End();

        // ---------------------------------------------------------------- the match

        /// <summary>The first lines. Observe calls it by itself for a world it has not seen.</summary>
        public void Begin(World w)
        {
            _w = w;
            _epoch = w.Epoch;
            _head = w.EventHead;
            _ended = false;
            _every = Math.Max(1, (int)Math.Round(w.Config.SimHz / PlacesPerSecond));
            int n = w.X.Length;
            _who = new string[n];
            _load = new int[n];
            _air = new bool[n];
            _given = new bool[n];
            _healed = new double[n];
            _thrown = w.Demo != null ? (int[])w.Demo.Biomass.PileThrownTick.Clone() : Array.Empty<int>();
            _frames.Clear();

            MapDef m = w.Map;
            Start("cm-match").F(FormatVersion).End();
            Head("source", Source);
            Head("build", Build);
            Head("seed", w.Opts.Seed.ToString(CultureInfo.InvariantCulture));
            Head("player", Player.ToString(CultureInfo.InvariantCulture));
            Head("by-hand", PlayedByHand ? "1" : "0");
            Head("rules", w.Demo != null ? "demo" : "normal");
            Head("ticks-a-second", N(w.Config.SimHz, "0.##"));
            Head("match-seconds", N(w.Config.MatchSeconds, "0.##"));
            Head("hatch-seconds", N(w.Config.HatchSeconds, "0.##"));
            Head("doing", string.Join(",", Enum.GetNames(typeof(AiState))));
            Head("map-size", m.Width + "x" + m.Height);
            for (int row = 0; row < m.Height; row++)
            {
                Start("map").F(row);
                _b.Append('\t');
                for (int cx = 0; cx < m.Width; cx++) _b.Append((char)('0' + m.Cells[row * m.Width + cx]));
                End();
            }
            Place("hill", m.Hill.X, m.Hill.Z, w.Config.Hill.Radius, "the hill");
            Place("egg", m.Shrine.X, m.Shrine.Z, m.Shrine.SolidR, "the egg");
            for (int i = 0; i < m.Pads.Length; i++) Place("pad", m.Pads[i].X, m.Pads[i].Z, m.Pads[i].R, ((TeamId)i) + " pad");
            for (int i = 0; i < m.BiomassNodes.Length; i++) Place("bush", m.BiomassNodes[i].X, m.BiomassNodes[i].Z, 2, "bush " + (i + 1));
            for (int i = 0; i < m.CorruptionNodes.Length; i++) Place("crystal", m.CorruptionNodes[i].X, m.CorruptionNodes[i].Z, 2, "dark crystal " + (i + 1));
            for (int i = 0; m.Decorations != null && i < m.Decorations.Length; i++)
                Place("pillar", m.Decorations[i].Cx + 0.5, m.Decorations[i].Cz + 0.5, 1, "pillar " + (i + 1));
            for (int i = 0; i < BridgeSpans.All.Count; i++)
            {
                BridgeSpan s = BridgeSpans.All[i];
                Place("bridge", (s.X0 + s.X1) / 2, (s.Z0 + s.Z1) / 2, s.Len / 2, "bridge " + BridgeSpans.Name(i));
            }
            Who();
            Places();
            Score();
            Checks?.Begin(w);
        }

        /// <summary>After every tick.</summary>
        public void Observe(World w)
        {
            if (w == null) return;
            if (w != _w || w.Epoch != _epoch) Begin(w);
            if (_ended) return;
            Who();
            Array.Clear(_given, 0, _given.Length);
            for (_head = Math.Max(_head, w.EventHead - World.EventCapacity); _head < w.EventHead; _head++) Event(w.Events[_head % World.EventCapacity]);
            Quiet();
            Checks?.Tick(w, this);
            if (Due(w.Tick, w.Config.SimHz)) Places();
            if (w.Tick % (int)w.Config.SimHz == 0) { Score(); Healed(); }
            if (w.Match.Phase == MatchPhase.Ended) Finish();
        }

        /// <summary>The last line; also for a match that was left early. Twice is once.</summary>
        public void Finish()
        {
            if (_w == null || _ended) return;
            Checks?.Finish(this);
            Healed();
            Frames();
            Places();
            Score();
            _ended = true;
            At("end").F(_w.Match.Winner.ToString()).F(_w.Match.HillSeconds.Azure).F(_w.Match.HillSeconds.Crimson).F(_w.Match.Phase == MatchPhase.Ended ? "whistle" : "left").End();
        }

        /// <summary>Is this the tick for a line of places? 30 ticks a second do not divide by four: 7 or 8 ticks by turns. Pure (tests).</summary>
        public static bool Due(int tick, double hz) => Math.Floor(tick * PlacesPerSecond / hz) != Math.Floor((tick - 1) * PlacesPerSecond / hz);

        // ---------------------------------------------------------------- what happened

        void Line(string what, int who, int other, double x, double z, double amount, string more) =>
            At("ev").F(what).F(who).F(other).F(x, "0.#").F(z, "0.#").F(amount).F(more).End();

        void Event(SimEvent e)
        {
            switch (e.Type)
            {
                case SimEventType.Heal:          // one a tick while the fountain heals: added up, one line a second
                case SimEventType.HealLanded:
                    if (e.A >= 0 && e.A < _healed.Length) _healed[e.A] += e.Value;
                    if (e.Type == SimEventType.Heal) return;
                    break;
                case SimEventType.Gather:
                case SimEventType.SourceGather:
                case SimEventType.Handoff:
                    if (e.A >= 0 && e.A < _given.Length) _given[e.A] = true;
                    break;
                case SimEventType.BodyShove:     // one a tick beside the kaiju
                case SimEventType.Knock:
                case SimEventType.MeatPop:
                    return;
            }
            string more = e.Cause != DamageCause.None ? e.Cause.ToString() : e.Bio.HasValue ? e.Bio.Value.ToString() : "";
            Checks?.Event(_w, e);
            Line(e.Type.ToString(), e.A, e.B, e.X, e.Z, e.Value, more);
        }

        /// <summary>What the rules tell nobody: a jump, a throw, a load taken from the ground.</summary>
        void Quiet()
        {
            for (int i = 0; i < _w.ActorCount; i++)
            {
                Actor a = _w.Actors[i];
                bool air = a.Alive && a.AirLen > 0;
                if (air && !_air[i]) Line("Jump", i, -1, _w.X[i], _w.Z[i], 0, "");
                _air[i] = air;
                int load = a.CarryAmount + a.CarryMeat;
                if (load > _load[i] && !_given[i] && a.Alive) Line("PickUp", i, -1, _w.X[i], _w.Z[i], load - _load[i], a.Carry.ToString());
                _load[i] = load;
            }
            BiomassDemoState piles = _w.Demo?.Biomass;
            for (int k = 0; piles != null && k < _thrown.Length; k++)
            {
                int t = piles.PileThrownTick[k];
                if (t != _thrown[k] && piles.PileUnits[k] > 0 && piles.PileOwner[k] >= 0)
                    Line("Throw", piles.PileOwner[k], -1, piles.PileX[k], piles.PileZ[k], piles.PileUnits[k], "");
                _thrown[k] = t;
            }
        }

        void Healed()
        {
            for (int i = 0; i < _w.ActorCount; i++)
            {
                if (_healed[i] < 0.5) continue;
                Line("Healed", i, -1, _w.X[i], _w.Z[i], _healed[i], "");
                _healed[i] = 0;
            }
        }

        /// <summary>Who is in the match: a line at the start and whenever a class changes or somebody comes or goes.</summary>
        void Who()
        {
            for (int i = 0; i < _w.ActorCount; i++)
            {
                Actor a = _w.Actors[i];
                string now = DemoHooks.Benched(_w, i) ? null : a.Cls.ToString();
                if (now == _who[i]) continue;
                At("who").F(i).F(a.Team.ToString()).F(now ?? "").F(now != null ? "in" : "out").End();
                _who[i] = now;
            }
        }

        /// <summary>One fighter a field: number,x,z,health,doing,load,marks. Marks: w asks to walk, a in the air, s stunned or down,
        /// p cannot be hurt yet, x knocked out.</summary>
        void Places()
        {
            At("pos");
            for (int i = 0; i < _w.ActorCount; i++)
            {
                if (_who[i] == null) continue;
                Actor a = _w.Actors[i];
                _b.Append('\t').Append(i).Append(',').Append(N(_w.X[i], "0.#")).Append(',').Append(N(_w.Z[i], "0.#")).Append(',')
                    .Append(N(a.Alive ? a.Hp : 0, "0")).Append(',').Append((int)a.AiState).Append(',');
                int load = a.CarryAmount + a.CarryMeat;
                if (load > 0) _b.Append(a.Carry == CarryKind.Corruption ? 'c' : 'b').Append(load);
                _b.Append(',');
                if (!a.Alive) { _b.Append('x'); continue; }
                if (MatchChecks.WantsToWalk(_w, i)) _b.Append('w');
                if (a.AirLen > 0) _b.Append('a');
                if (a.HitStunTicks > 0 || a.StandUp > 0) _b.Append('s');
                if (a.SpawnProtect > 0) _b.Append('p');
            }
            End();
        }

        void Score()
        {
            MatchState m = _w.Match;
            At("now").F(m.Time).F(m.HillSeconds.Azure).F(m.HillSeconds.Crimson).F(m.HillState.ToString()).F(m.Allegiance.Azure).F(m.Allegiance.Crimson).F(m.Instability);
            JuvenileDemoState young = _w.Demo?.Juvenile;
            if (_w.Kaiju == null) F("None").F(0).F(0).F(0);
            else if (!m.Hatched && young != null && young.Present) F("Young").F(young.X, "0.#").F(young.Z, "0.#").F(0);
            else F(_w.Kaiju.State.ToString()).F(_w.Kaiju.X, "0.#").F(_w.Kaiju.Z, "0.#").F(_w.Kaiju.KoIn > 0 ? 0 : _w.Kaiju.Hp, "0");
            End();
        }

        // ---------------------------------------------------------------- what the drawing side adds

        /// <summary>One drawn frame, in real milliseconds. Written in bundles of a quarter second.</summary>
        public void Frame(double ms)
        {
            if (_w == null || _ended) return;
            if (_frames.Length > 0) _frames.Append(',');
            else _framesAt = _w.Tick;
            _frames.Append(N(ms, "0.#"));
            if (_w.Tick - _framesAt >= _every || _frames.Length > 400) Frames();
        }

        void Frames()
        {
            if (_frames.Length == 0) return;
            Start("frame").F(_framesAt / _w.Config.SimHz, "0.00").F(_frames.ToString()).End();
            _frames.Clear();
        }

        /// <summary>A slow frame and the parts of the game that took most of it.</summary>
        public void Slow(double ms, IEnumerable<KeyValuePair<string, double>> parts)
        {
            if (_w == null || _ended) return;
            _parts.Clear();
            _parts.AddRange(parts);
            _parts.Sort((a, b) => b.Value.CompareTo(a.Value));
            At("slow").F(ms, "0.#");
            for (int i = 0; i < 3 && i < _parts.Count && _parts[i].Value >= 0.5; i++) F(Clean(_parts[i].Key)).F(_parts[i].Value, "0.#");
            End();
        }

        /// <summary>A check found something. height: of the ground there, for the free camera. words: what it is, in plain words.</summary>
        public void Flag(string check, int who, int other, double x, double z, string words)
        {
            if (_w == null || _ended) return;
            At("flag").F(Clean(check)).F(who).F(other).F(x, "0.#").F(Ground(_w.Map, x, z), "0.#").F(z, "0.#").F(Clean(words)).End();
        }

        /// <summary>It is over: how long it lasted in all.</summary>
        public void FlagOver(string check, int who, int other, double seconds)
        {
            if (_w == null || _ended) return;
            At("over").F(Clean(check)).F(who).F(other).F(seconds, "0.#").End();
        }

        /// <summary>The height of the ground as the view draws it (Runtime/GroundHeight without the rope bridges).</summary>
        public static double Ground(MapDef m, double x, double z)
        {
            int cx = Math.Max(0, Math.Min(m.Width - 1, (int)Math.Floor(x))), cz = Math.Max(0, Math.Min(m.Height - 1, (int)Math.Floor(z))), i = cz * m.Width + cx;
            return m.Height01[i] + (m.Lift != null ? m.Lift[i] * m.LiftStepU : 0);
        }
    }
}
