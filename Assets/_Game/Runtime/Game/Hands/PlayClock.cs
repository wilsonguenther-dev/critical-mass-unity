using System;
using CriticalMass.Runtime.Game;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// The arithmetic of a clock that can stand still: the real time goes on, this one does not. Pure (PlayClockTests).
    /// Frame() is called once for each drawn frame with the engine's own unscaled time.
    /// </summary>
    public sealed class HeldTime
    {
        /// <summary>The first frame after a stop lasts this long, whatever the stop was.</summary>
        public const double Step = 1.0 / 60;
        /// <summary>A frozen frame lasts almost nothing: not zero, because view code divides by the frame time.</summary>
        public const double FrozenStep = 1e-7;

        double _raw;
        bool _begun, _resumed;

        /// <summary>This clock's time, seconds; the same as the engine's until the first stop.</summary>
        public double Now { get; private set; }
        /// <summary>How long this frame lasted on this clock.</summary>
        public double Dt { get; private set; }
        /// <summary>How far the engine's clock has run ahead during the stops.</summary>
        public double Skipped => _raw - Now;
        /// <summary>Frames are drawn, but nothing moves (the free camera).</summary>
        public bool Frozen { get; private set; }

        public void Freeze() => Frozen = true;
        public void Thaw() { Frozen = false; _resumed = true; }
        /// <summary>The main loop stood still until now: the next frame is an ordinary one.</summary>
        public void Resume() => _resumed = true;

        public void Frame(double raw)
        {
            double real = _begun ? Math.Max(0, raw - _raw) : 0;
            if (!_begun) Now = raw;
            _begun = true;
            _raw = raw;
            Dt = Frozen ? FrozenStep : _resumed ? Step : real;
            if (!Frozen) _resumed = false;
            Now += Dt;
        }
    }

    /// <summary>
    /// The clock the whole view reads (through CriticalMass.Runtime.Time below). Normally it IS the engine's clock. In a -hands run
    /// (PlayerHands) the game stands still between two commands; the engine's unscaled clock would jump ahead by the whole pause and
    /// every banner, hint, held key and idle rule would think the player had been away. This one goes on where it stopped.
    /// </summary>
    public static class PlayClock
    {
        /// <summary>A -hands run: the clock below is in use.</summary>
        public static bool On { get; private set; }
        static HeldTime _held = new HeldTime();
        static int _frame = -1;
        static double _lastReal;
        static volatile bool _standing;
        static int _main;
        static float _scale = 1f;

        public static HeldTime Held => _held;
        public static bool Frozen => On && _held.Frozen;

        public static void TurnOn()
        {
            _held = new HeldTime();
            _frame = -1;
            _lastReal = 0;
            _standing = false;
            _main = System.Threading.Thread.CurrentThread.ManagedThreadId;
            On = true;
            Sync();
        }

        public static void TurnOff()
        {
            if (Frozen) Thaw();
            On = false;
        }

        /// <summary>Once a frame, by whoever asks first. Main thread, never from FixedUpdate (the game has none).</summary>
        static void Sync()
        {
            int f = UnityEngine.Time.frameCount;
            if (f == _frame) return;
            _frame = f;
            _standing = false;
            _held.Frame(UnityEngine.Time.unscaledTimeAsDouble);
        }

        public static double Now { get { Sync(); return _held.Now; } }
        public static double Dt { get { Sync(); return _held.Dt; } }

        /// <summary>Time since start without the stops; any thread.</summary>
        public static double Real
        {
            get
            {
                if (System.Threading.Thread.CurrentThread.ManagedThreadId == _main) Sync();
                double v = _held.Frozen || _standing ? _lastReal : Math.Max(_lastReal, UnityEngine.Time.realtimeSinceStartupAsDouble - _held.Skipped);
                _lastReal = v;
                return v;
            }
        }

        /// <summary>The main loop is about to stand still: no frame and no time until Resume, then one ordinary frame.</summary>
        public static void Stop()
        {
            _ = Real;
            _standing = true;
        }

        public static void Resume()
        {
            _held.Resume();
            UnityEngine.Time.captureDeltaTime = (float)HeldTime.Step;   // the engine's scaled time takes the same step; FrameDone undoes it
        }

        /// <summary>At the end of the first frame after a stop: the engine's own frame times again.</summary>
        public static void FrameDone()
        {
            if (!_held.Frozen && UnityEngine.Time.captureDeltaTime > 0f) UnityEngine.Time.captureDeltaTime = 0f;
        }

        /// <summary>From the next frame on, frames are drawn and nothing moves: no scaled time either (particles, animators, shaders).</summary>
        public static void Freeze()
        {
            if (!On || _held.Frozen) return;
            Sync();
            _ = Real;
            _scale = UnityEngine.Time.timeScale;
            UnityEngine.Time.timeScale = 0f;
            UnityEngine.Time.captureDeltaTime = 0f;
            _held.Freeze();
        }

        public static void Thaw()
        {
            if (!_held.Frozen) return;
            _held.Thaw();
            UnityEngine.Time.timeScale = _scale;
        }

        /// <summary>The game's own slow motion, kept aside while everything is frozen.</summary>
        public static float Scale
        {
            get => _held.Frozen ? _scale : UnityEngine.Time.timeScale;
            set { if (_held.Frozen) _scale = value; else UnityEngine.Time.timeScale = value; }
        }
    }

    /// <summary>Whether the game counts as the window in front. A -hands run is played by a program: another window on that computer
    /// must not pause it or drop its keys.</summary>
    public static class WindowFocus
    {
        public static bool Now => PlayClock.On || UnityEngine.Application.isFocused;
        /// <summary>A focus message from the system that this run does not listen to.</summary>
        public static bool Ignored => PlayClock.On;
    }
}

namespace CriticalMass.Runtime
{
    /// <summary>
    /// What "Time" means in every file of this assembly: a name in an enclosing namespace comes before one from a using line, so no
    /// file had to change. Each member is the engine's own unless a -hands run has its clock on (PlayClock): one check of a bool.
    /// Write UnityEngine.Time only where the computer's real time is wanted.
    /// </summary>
    internal static class Time
    {
        public static float unscaledTime => PlayClock.On ? (float)PlayClock.Now : UnityEngine.Time.unscaledTime;
        public static double unscaledTimeAsDouble => PlayClock.On ? PlayClock.Now : UnityEngine.Time.unscaledTimeAsDouble;
        public static float unscaledDeltaTime => PlayClock.On ? (float)PlayClock.Dt : UnityEngine.Time.unscaledDeltaTime;
        public static float realtimeSinceStartup => PlayClock.On ? (float)PlayClock.Real : UnityEngine.Time.realtimeSinceStartup;
        public static double realtimeSinceStartupAsDouble => PlayClock.On ? PlayClock.Real : UnityEngine.Time.realtimeSinceStartupAsDouble;
        public static float deltaTime => PlayClock.Frozen ? (float)HeldTime.FrozenStep : UnityEngine.Time.deltaTime;
        public static float timeScale { get => PlayClock.Scale; set => PlayClock.Scale = value; }

        public static float time => UnityEngine.Time.time;
        public static double timeAsDouble => UnityEngine.Time.timeAsDouble;
        public static float timeSinceLevelLoad => UnityEngine.Time.timeSinceLevelLoad;
        public static int frameCount => UnityEngine.Time.frameCount;
        public static int renderedFrameCount => UnityEngine.Time.renderedFrameCount;
        public static float smoothDeltaTime => UnityEngine.Time.smoothDeltaTime;
        public static float fixedTime => UnityEngine.Time.fixedTime;
        public static bool inFixedTimeStep => UnityEngine.Time.inFixedTimeStep;
        public static float fixedDeltaTime { get => UnityEngine.Time.fixedDeltaTime; set => UnityEngine.Time.fixedDeltaTime = value; }
        public static float maximumDeltaTime { get => UnityEngine.Time.maximumDeltaTime; set => UnityEngine.Time.maximumDeltaTime = value; }
        public static float captureDeltaTime { get => UnityEngine.Time.captureDeltaTime; set => UnityEngine.Time.captureDeltaTime = value; }
        public static int captureFramerate { get => UnityEngine.Time.captureFramerate; set => UnityEngine.Time.captureFramerate = value; }
    }
}
