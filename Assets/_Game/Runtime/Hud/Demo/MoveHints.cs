using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud.Interact;
using CriticalMass.Runtime.Menu;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    public enum MoveHint { None, Jump, Dash, Hit }

    /// <summary>
    /// When the prompt names a move: at the moment it helps, one at a time, until he does it or ReadSeconds are over; then once more when it helps
    /// again, and never a third time. Who has done it once knows it. The blow has the same rules, but it takes the place of the other two: an enemy within reach does not
    /// wait. Pure: no World and no engine, so its rules are tested as they are.
    /// </summary>
    public sealed class MoveLessons
    {
        public const int Times = 2;
        /// <summary>How long it stands at most; how long after the low wall is behind him; how long after an enemy has left my
        /// reach; the pause before the same one again, and before the other one.</summary>
        public const double ReadSeconds = 6, LeaveSeconds = 2, GoneSeconds = 1, AgainAfter = 45, PauseSeconds = 3;
        /// <summary>It must have helped for this long: brushing past a stone is no moment.</summary>
        public const double SureSeconds = 0.15;

        readonly int[] _shown = new int[4];
        readonly bool[] _done = new bool[4];
        readonly double[] _sure = new double[4], _endedAt = new double[4];
        double _clock, _for, _away, _lastEnd, _room;

        public MoveLessons() => Forget();

        public MoveHint Now { get; private set; }
        /// <summary>It is the dash's turn, but a dash pressed now would be refused: its words are away until there is room again.</summary>
        public bool Waits { get; private set; }
        public int Shown(MoveHint m) => _shown[(int)m];
        public bool Done(MoveHint m) => _done[(int)m];
        /// <summary>It may still be shown to this player.</summary>
        public bool Left(MoveHint m) => !_done[(int)m] && _shown[(int)m] < Times;

        /// <summary>The next player has done nothing yet.</summary>
        public void Forget()
        {
            Stop();
            for (int i = 0; i < 4; i++) { _shown[i] = 0; _done[i] = false; _sure[i] = 0; _endedAt[i] = double.NegativeInfinity; }
            _clock = _for = _away = 0;
            _lastEnd = double.NegativeInfinity;
        }

        /// <summary>He did it: its words go at once and do not come back.</summary>
        public void Did(MoveHint m)
        {
            _done[(int)m] = true;
            if (Now == m) Stop();
        }

        /// <summary>Takes the words away; they count as shown.</summary>
        public void Stop()
        {
            if (Now == MoveHint.None) return;
            _endedAt[(int)Now] = _lastEnd = _clock;
            Now = MoveHint.None;
            Waits = false;
        }

        WatchGap _gap;

        /// <summary>At the start of a frame. Nobody has asked for a while, or it is another match: what was on is over, and what helped then must help anew.</summary>
        public void See(World w)
        {
            if (!_gap.Lost(w)) return;
            Stop();
            System.Array.Clear(_sure, 0, _sure.Length);
            _room = _away = 0;
        }

        /// <summary>One frame. dashReady: a dash pressed now has room. free: nothing with a better claim wants the prompt; start: and nothing is about to. hitLands: a blow pressed now lands on somebody.</summary>
        public MoveHint Step(bool free, bool start, bool jumpHelps, bool dashHelps, double dt, bool hitLands = false, bool dashReady = true)
        {
            _clock += dt;
            _room = dashReady ? _room + dt : 0;
            bool jump = Sure(MoveHint.Jump, jumpHelps, dt), dash = Sure(MoveHint.Dash, dashHelps && dashReady, dt), hit = Sure(MoveHint.Hit, hitLands, dt) && Due(MoveHint.Hit);
            if (hit && free && start && Now != MoveHint.Hit)
            {
                Stop();
                Begin(MoveHint.Hit);
                return Now;
            }
            if (Now != MoveHint.None)
            {
                Waits = Now == MoveHint.Dash && (!dashReady || (Waits && _room < SureSeconds));
                if (!Waits) _for += dt;
                _away = Waits || (Now == MoveHint.Jump && !jumpHelps) || (Now == MoveHint.Hit && !hitLands) ? _away + dt : 0;
                if (!free || _for >= ReadSeconds || _away >= (Now == MoveHint.Hit ? GoneSeconds : LeaveSeconds)) Stop();
            }
            else if (free && start && _clock - _lastEnd >= PauseSeconds)
            {
                if (jump && Due(MoveHint.Jump)) Begin(MoveHint.Jump);
                else if (dash && Due(MoveHint.Dash)) Begin(MoveHint.Dash);
            }
            return Waits ? MoveHint.None : Now;
        }

        bool Sure(MoveHint m, bool helps, double dt) => (_sure[(int)m] = helps ? _sure[(int)m] + dt : 0) >= SureSeconds;
        bool Due(MoveHint m) => Left(m) && _clock - _endedAt[(int)m] >= AgainAfter;

        void Begin(MoveHint m)
        {
            Now = m;
            _shown[(int)m]++;
            _for = _away = 0;
        }
    }

    /// <summary>
    /// The jump and the dash on the one prompt (DemoHudView.ApplyPrompt), for whoever has not used them: somebody played seven of eight minutes
    /// without knowing that he had them. Jump when he runs at something low; dash on a free stretch of the way to the hill in the first seconds, or when the first enemy
    /// comes near; the blow when one lands (somebody who could play pressed 120 of 196 with nobody within reach), until he has hit somebody. Remembered between launches, but in the demo only until somebody goes back to the title.
    /// </summary>
    public static class MoveHints
    {
        public const string JumpKey = "cm.hint.jump", DashKey = "cm.hint.dash", HitKey = "cm.hint.hit";
        public const string JumpWords = "jump over it", DashWords = "dash to get there faster", DodgeWords = "dash to dodge";
        /// <summary>Before and behind the key: "In reach: [key] hit now".</summary>
        public const string ReachWords = "In reach:", HitWords = "hit now";
        /// <summary>For so long a free stretch is reason enough for the first time; the second time it always is.</summary>
        public const double WaySeconds = 40;
        /// <summary>The way to the hill must be at least this long, in metres: nobody is told to dash past it.</summary>
        public const double WayLeft = 6;

        static readonly MoveLessons Lessons = new MoveLessons();
        static bool _read;
        static World _world;
        static int _tick;
        static bool _jump, _dash, _ready, _hit, _foe;

        public static MoveHint Now => Lessons.Now;
        /// <summary>What the prompt says behind the key.</summary>
        public static string Words => Lessons.Now == MoveHint.Hit ? HitWords : Lessons.Now == MoveHint.Dash ? (_foe ? DodgeWords : DashWords) : JumpWords;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Forget()
        {
            Lessons.Forget();
            _read = false;
            _world = null;
            _jump = _dash = _ready = _hit = _foe = false;
        }

        /// <summary>One frame of a match: what the prompt should name now.</summary>
        internal static MoveHint Step(World w, int me, bool free, bool start, double dt)
        {
            if (!_read)
            {
                _read = true;
                if (!Demo.DemoBuild.On)   // the demo is handed from one person to the next
                {
                    if (CmPrefs.GetInt(JumpKey, 0) != 0) Lessons.Did(MoveHint.Jump);
                    if (CmPrefs.GetInt(DashKey, 0) != 0) Lessons.Did(MoveHint.Dash);
                    if (CmPrefs.GetInt(HitKey, 0) != 0) Lessons.Did(MoveHint.Hit);
                }
            }
            Lessons.See(w);
            if (w != _world) { _world = w; _tick = -1; }
            if (me < 0 || me >= w.ActorCount) { Lessons.Stop(); return MoveHint.None; }
            if (w.Tick != _tick)   // it only thinks when the match has moved on
            {
                _tick = w.Tick;
                if (w.Actors[me].AirLen > 0) Did(MoveHint.Jump, JumpKey);
                if (Dodge.Active(w, me)) Did(MoveHint.Dash, DashKey);
                _jump = Lessons.Left(MoveHint.Jump) && MoveCues.JumpHelps(w, me);
                bool foe = Lessons.Left(MoveHint.Dash) && EnemyNear(w, me);
                if (Lessons.Now != MoveHint.Dash || foe) _foe = foe;   // the reason stays the one it came with, until an enemy is the better one
                _dash = Lessons.Left(MoveHint.Dash) && (foe || (OnTheWay(w.Match.Time, Lessons.Shown(MoveHint.Dash)) && HillGuide.Has && HillGuide.Metres > WayLeft
                    && MoveCues.DashHelps(w, me, HillGuide.X, HillGuide.Z)));
                _ready = (_dash || Lessons.Now == MoveHint.Dash) && MoveCues.DashReady(w, me);
                _hit = Lessons.Left(MoveHint.Hit) && InReach.Foe(w, me) >= 0;
            }
            return Lessons.Step(free, start, _jump, _dash, dt, _hit, _ready);
        }

        /// <summary>A blow of his has landed on an enemy (PlayerHud, which reads the hits): he knows how.</summary>
        public static void HitSomebody() => Did(MoveHint.Hit, HitKey);

        /// <summary>Is a free stretch a reason at this moment? Pure.</summary>
        public static bool OnTheWay(double matchTime, int shown) => shown > 0 || matchTime < WaySeconds;

        /// <summary>An enemy he can see is a few steps away, and he could dash now: there is room where he would go. Pure: only reads.</summary>
        public static bool EnemyNear(World w, int me)
        {
            if (!MoveCues.DashReady(w, me)) return false;
            for (int i = 0; i < w.ActorCount; i++)
            {
                if (w.Actors[i].Team == w.Actors[me].Team || !MapRules.Visible(w, i, me)) continue;
                double dx = w.X[i] - w.X[me], dz = w.Z[i] - w.Z[me];
                if (dx * dx + dz * dz <= MoveCues.EnemyNear * MoveCues.EnemyNear) return true;
            }
            return false;
        }

        static void Did(MoveHint m, string key)
        {
            if (Lessons.Done(m)) return;
            Lessons.Did(m);
            CmPrefs.SetInt(key, 1);
            CmPrefs.Save();
        }
    }
}
