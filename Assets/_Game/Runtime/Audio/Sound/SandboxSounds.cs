using System;
using CriticalMass.Sim.Core;

namespace CriticalMass.Runtime.Audio.Sound
{
    /// <summary>
    /// The sounds only the sandbox has, decoded once a tick next to SoundFeed: biomass thrown, landing and picked up by the
    /// armful, and the corruption ladder. It reads the World and never writes it; no allocation.
    /// </summary>
    public sealed class SandboxSounds
    {
        /// <summary>From this many units a landing is felt in the pad as well as heard.</summary>
        public const int RumbleFrom = 50;
        /// <summary>A heap this big is as heavy as it gets.</summary>
        public const int FullUnits = 200;
        /// <summary>The ladder: a step every ten points, never two notes closer than this, never more than this many to catch up.</summary>
        public const int StepPoints = 10, CatchUp = 3;
        public const double StepGap = 0.2;
        /// <summary>The number must fall this far under a step before the step is given back, so a number resting on one never chatters.</summary>
        const int Slack = 2;

        readonly int[] _thrown = new int[BiomassDemoState.PileCapacity], _land = new int[BiomassDemoState.PileCapacity];
        readonly int[] _units = new int[BiomassDemoState.PileCapacity], _owner = new int[BiomassDemoState.PileCapacity];
        readonly double[] _x = new double[BiomassDemoState.PileCapacity], _z = new double[BiomassDemoState.PileCapacity];
        World _w;
        int _tick, _load, _step, _nextStep;
        int _throwCue = -1, _landCue, _rustleCue, _upCue, _clashCue, _downCue, _crackCue;
        byte[] _cracks = Array.Empty<byte>();

        /// <summary>0 for one unit, 1 for a full heap: each doubling adds the same.</summary>
        public static float Heft(int units) => (float)Math.Min(1.0, Math.Log(Math.Max(1, units), FullUnits));
        /// <summary>A heavier heap is louder and lower.</summary>
        public static float HeftGain(int units) => 0.7f + 0.6f * Heft(units);
        public static float HeftRate(int units) => 1.2f - 0.55f * Heft(units);
        /// <summary>0 under RumbleFrom, then 60 to 140 ms.</summary>
        public static float RumbleMs(int units) => units < RumbleFrom ? 0f : 60f + 80f * Math.Min(1f, (units - RumbleFrom) / (float)(FullUnits - RumbleFrom));

        /// <summary>How much louder the weight layer under a footstep gets with a load (0 = empty hands), and how much lower it plays.</summary>
        public static float StepWeight(int load) => load < 3 ? 0f : 0.45f + 0.9f * Heft(load);

        static readonly int[] Semitones = { 0, 1, 3, 4, 6, 7, 9, 10, 12, 13 };
        /// <summary>The pitch of ladder step 1 to 10: half steps and whole steps in turn, so it never settles.</summary>
        public static float LadderRate(int step) => (float)Math.Pow(2.0, Semitones[Math.Max(1, Math.Min(10, step)) - 1] / 12.0);
        /// <summary>The sour note on top: nothing at first, level with the step at the top.</summary>
        public static float LadderClash(int step) => Math.Max(0f, (step - 2) / 8f);

        public void Reset() => _w = null;

        public void OnTick(World w, ISoundSink sink)
        {
            if (!DemoHooks.On(w)) { _w = null; return; }
            BiomassDemoState s = w.Demo.Biomass;
            bool fresh = !ReferenceEquals(w, _w) || w.Tick < _tick;
            if (_throwCue < 0)
            {
                _throwCue = SoundTable.IndexOf("bio_throw");
                _landCue = SoundTable.IndexOf("bio_land");
                _rustleCue = SoundTable.IndexOf("gather_done");
                _upCue = SoundTable.IndexOf("corrupt_rung");
                _clashCue = SoundTable.IndexOf("corrupt_clash");
                _downCue = SoundTable.IndexOf("corrupt_fall");
                _crackCue = SoundTable.IndexOf("stone_crack");
            }
            _w = w;
            _tick = w.Tick;
            Piles(w, s, sink, fresh);
            int me = LocalSeat.Actor, load = me >= 0 && me < w.ActorCount ? DemoHooks.CarryLoad(w, me) : 0;
            // One unit at a time has its own event (Gather); an armful does not.
            if (!fresh && load > _load + 1) Play(sink, w, _rustleCue, w.X[me], w.Z[me], me, HeftGain(load - _load) + 0.2f, 1.1f - 0.3f * Heft(load - _load), 0f);
            _load = load;
            Ladder(w, sink, fresh);
            Walls(w, sink, fresh);
        }

        /// <summary>A Builder's wall that shows one crack more than a tick ago is heard cracking; the worse it is, the lower.</summary>
        void Walls(World w, ISoundSink sink, bool fresh)
        {
            Barricade[] bs = w.Barricades;
            if (bs == null || w.Walls == null || w.Walls.Kind == null || w.Walls.MaxHp == null) return;
            if (_cracks.Length < bs.Length) { _cracks = new byte[bs.Length]; fresh = true; }
            int n = Math.Min(bs.Length, w.Walls.MaxHp.Length);
            for (int i = 0; i < n; i++)
            {
                if (!BuilderWalls.IsWallSlot(w, i) || !(w.Walls.MaxHp[i] > 0)) { _cracks[i] = 0; continue; }
                Barricade b = bs[i];
                byte stage = (byte)View.WallDamage.DamageLook.Stage(b.Hp / w.Walls.MaxHp[i]);
                if (stage > _cracks[i] && !fresh && b.Hp > 0) Play(sink, w, _crackCue, b.Cx + 0.5, b.Cz + 0.5, -1, 0.75f + 0.12f * stage, CrackRate(stage), 0f);
                _cracks[i] = stage;
            }
        }

        public static float CrackRate(int stage) => 1.24f - 0.13f * stage;

        void Piles(World w, BiomassDemoState s, ISoundSink sink, bool fresh)
        {
            for (int k = 0; k < _thrown.Length; k++)
            {
                int units = s.PileUnits[k];
                // It was in the air and its tick has come: it landed here, even if it joined another heap on that same tick. A pile
                // caught in the air is gone before its tick.
                if (_units[k] > 0 && !fresh)
                {
                    bool same = units > 0 && s.PileThrownTick[k] == _thrown[k] && s.PileLandTick[k] == _land[k];
                    if (w.Tick >= _land[k])
                    {
                        Play(sink, w, _landCue, _x[k], _z[k], _owner[k], HeftGain(_units[k]), HeftRate(_units[k]), RumbleMs(_units[k]));
                        _units[k] = 0;
                    }
                    else if (!same) _units[k] = 0;
                }
                if (fresh) _units[k] = 0;
                if (units <= 0) { _thrown[k] = int.MinValue; continue; }
                if (s.PileThrownTick[k] == _thrown[k] && s.PileLandTick[k] == _land[k]) continue;
                bool leftHands = !fresh && s.PileThrownTick[k] != _thrown[k] && w.Tick - s.PileThrownTick[k] <= 2;
                _thrown[k] = s.PileThrownTick[k];
                _land[k] = s.PileLandTick[k];
                if (fresh) continue;
                if (w.Tick < _land[k])
                {
                    _units[k] = units;
                    _owner[k] = s.PileOwner[k];
                    _x[k] = s.PileX[k];
                    _z[k] = s.PileZ[k];
                    if (leftHands) Play(sink, w, _throwCue, s.PileFromX[k], s.PileFromZ[k], s.PileOwner[k], HeftGain(units), HeftRate(units), 0f);
                }
                // A load dropped at the feet never flies: it is heard where it falls.
                else if (leftHands) Play(sink, w, _landCue, s.PileX[k], s.PileZ[k], s.PileOwner[k], HeftGain(units), HeftRate(units), RumbleMs(units));
            }
        }

        void Ladder(World w, ISoundSink sink, bool fresh)
        {
            if (!DemoHooks.CorruptionOpen(w)) { _step = 0; return; }
            int n = DemoHooks.CorruptionNumber(w), up = n / StepPoints;
            if (fresh) { _step = up; _nextStep = w.Tick; return; }
            int down = Math.Min(DemoHooks.CorruptionMax, n + Slack) / StepPoints;
            int want = up > _step ? up : down < _step ? down : _step;
            if (want == _step || w.Tick < _nextStep) return;
            if (want > _step + CatchUp) _step = want - CatchUp;
            else if (want < _step - CatchUp) _step = want + CatchUp;
            bool rising = want > _step;
            int note = rising ? ++_step : _step--;
            _nextStep = w.Tick + (int)Math.Ceiling(StepGap * w.Config.SimHz);
            float rate = LadderRate(note), clash = LadderClash(note);
            Play(sink, w, rising ? _upCue : _downCue, w.Map.Shrine.X, w.Map.Shrine.Z, LocalSeat.Actor, 0.8f + 0.04f * note, rising ? rate : rate * 0.75f, 0f);
            if (rising && clash > 0f) Play(sink, w, _clashCue, w.Map.Shrine.X, w.Map.Shrine.Z, LocalSeat.Actor, clash, rate, 0f);
        }

        static void Play(ISoundSink sink, World w, int cue, double x, double z, int actor, float gain, float rate, float rumbleMs)
        {
            if (cue < 0) return;
            var r = new SoundRequest { Cue = cue, X = x, Z = z, Own = actor == LocalSeat.Actor, Gain = gain, Rate = rate, Tick = w.Tick, Actor = actor, RumbleMs = rumbleMs };
            sink.Play(in r);
        }
    }
}
