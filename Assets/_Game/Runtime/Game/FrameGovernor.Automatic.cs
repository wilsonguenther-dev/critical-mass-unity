using System.IO;
using CriticalMass.Runtime.Hud;
using UnityEngine;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// "Automatic" picture quality: the engine side of <see cref="AutoQuality"/> (the rules, tests). It looks at real frames in
    /// three places a player cannot see a change in: behind the painted menu (the match behind it is drawn for a moment; the
    /// answer is used by the next match), behind the first loading screen (down only, at once), and after a slow match.
    /// Off when the player chose a level, in safe mode, with -quality, and in measurement runs (-dataDir) without -autoQuality.
    /// Every decision is one "[CM.Quality]" line.
    /// </summary>
    public sealed partial class FrameGovernor
    {
        /// <summary>Lets a -dataDir run use the measuring half too.</summary>
        public const string AutoFlag = "-autoQuality";
        /// <summary>The first loading screen waits at most this long for the looks (each is under a second when it runs well).</summary>
        public const double LoadingLookCapSeconds = 6.0;
        /// <summary>Looks behind one loading screen: enough to walk from Medium down to the lightest step.</summary>
        public const int LoadingLooks = 4;

        static FrameGovernor _live;
        static int? _told;

        AutoMemory _auto;
        MachineFacts _facts;
        bool _autoReady, _fixedByRun, _measures, _menuLooked, _playing, _processorSlow, _looking;
        /// <summary>The player's level, or -1 = Automatic.</summary>
        int _choice = -1;
        /// <summary>Above 0: this render scale, whatever the screen (safe mode, -quality runs). Else the scale follows _dots.</summary>
        float _fixedScale;
        double _dots = AutoQuality.DotsOf(AutoQuality.HighStep);
        int _appliedStep = -1, _looks;
        double _lookFrom = -1;
        readonly FrameSampler _sampler = new FrameSampler();
        readonly SlowWatch _slowMatch = new SlowWatch();

        bool Automatic => _autoReady && _choice < 0 && !_fixedByRun && !SafeMode;

        /// <summary>The level Automatic stands at now, for the words in Settings.</summary>
        public static int AutomaticLevel => _live != null && _live._autoReady ? AutoQuality.LevelOf(_live._auto.Step) : QualitySettings.GetQualityLevel();

        /// <summary>Settings: the player picked a level, or -1 for Automatic. Used on the next frame.</summary>
        public static void ChooseQuality(int level)
        {
            _told = level;
            Reapply();
        }

        /// <summary>The remembered step, or a first guess (written down at once).</summary>
        void LoadAutomatic()
        {
            _live = this;
            _facts = new MachineFacts(SystemInfo.graphicsDeviceName, SystemInfo.graphicsMemorySize, SystemInfo.systemMemorySize, SystemInfo.processorCount);
            _measures = !GamePaths.Isolated && !AutoplayArgs.Current.Autoplay || GamePaths.HasFlag(AutoFlag);
            string text = SafeFile.ReadVersioned(Path.Combine(_dataDir, ProfileFile), ProfileVersion, out string why);
            bool known = text != null && AutoMemory.TryRead(BuildInfo.Parse(text), _facts, out _auto);
            if (!known)
            {
                if (why != null && why != "missing") Debug.LogWarning($"[CM.Governor] {ProfileFile}: {why}; picked defaults again");
                _auto = AutoMemory.Fresh(_facts);
                SaveAutomatic();
            }
            _autoReady = true;
        }

        void SaveAutomatic() => SafeFile.TryWriteAtomic(Path.Combine(_dataDir, ProfileFile), SafeFile.Versioned(ProfileVersion, _auto.Write()), true, out _);

        /// <summary>The one line: the choice and why, nothing personal.</summary>
        void LogAutomatic(string when) =>
            Debug.Log($"[CM.Quality] automatic: {QualitySettings.names[AutoQuality.LevelOf(_auto.Step)]} (step {_auto.Step + 1} of {AutoQuality.Steps}, {when}), because: {_auto.Reason}");

        /// <summary>Draws at the remembered step from now on. Only where nobody sees it: it may rebuild the scenery.</summary>
        void UseAutomaticStep()
        {
            _appliedStep = _auto.Step;
            _dots = AutoQuality.DotsOf(_auto.Step);
            _fixedScale = 0f;
            ResetDynamicScale();
            _baseLevel = AutoQuality.LevelOf(_auto.Step);
            RequestedQuality = QualitySettings.names[_baseLevel];
            _thermalDropped = false;
            SetLevel(_baseLevel);
        }

        void ResetDynamicScale()
        {
            _dynScale = 1f;
            _dynSinceChange = 100.0;
            _dynCalm = 0;
        }

        /// <summary>Settings changed something: a new quality choice is taken over, everything else is applied again.</summary>
        void ReapplyQuality(bool own)
        {
            int choice = _told ?? (own ? CmPrefs.GetInt(PrefQuality, -1) : -1);
            if (choice >= QualitySettings.names.Length) choice = -1;
            if (choice == _choice || _fixedByRun)
            {
                SetLevel(QualitySettings.GetQualityLevel());
                return;
            }
            _choice = choice;
            if (choice < 0)
            {
                if (!_autoReady) LoadAutomatic();   // safe mode never read it
                _auto.Forget();
                SaveAutomatic();
                UseAutomaticStep();
                LogAutomatic("chosen again in Settings");
                return;
            }
            _fixedScale = 0f;
            _dots = AutoQuality.DotsForLevel(choice);
            ResetDynamicScale();
            _baseLevel = choice;
            RequestedQuality = QualitySettings.names[choice];
            _thermalDropped = false;
            SetLevel(choice);
            Debug.Log($"[CM.Quality] the player chose {QualitySettings.names[choice]}");
        }

        /// <summary>The old scene is gone and the next one is not built yet: a waiting step costs nothing here (GameBootstrap.Build, so every restart).</summary>
        public static void BetweenScenes()
        {
            if (_live == null || !_live.Automatic) return;
            _live.EndMatch();
            if (_live._auto.Step != _live._appliedStep || _live._slowMatch.Softer > 0) _live.UseAutomaticStep();
            _live._slowMatch.NewMatch();
        }

        /// <summary>A match that ran slowly lowers the step for the next one.</summary>
        void EndMatch()
        {
            if (!_playing) return;
            _playing = false;
            if (!_measures || !_slowMatch.MatchWasSlow || (_processorSlow && _auto.Step <= AutoQuality.LowStep)) return;
            if (_auto.Move(_auto.Step - 1, _slowMatch.Reason)) { SaveAutomatic(); LogAutomatic("for the next match"); }
        }

        /// <summary>He may close the game right after a slow match: it still counts.</summary>
        void OnApplicationQuit() => EndMatch();

        /// <summary>How much of the look behind the loading screen is over, 0 to 1, by its longest time; -1 = none is made.</summary>
        public static float LoadingLookShare
        {
            get
            {
                FrameGovernor g = _live;
                if (g == null || !g._measures || !g.Automatic || g._auto.Checked || !g._focused) return -1f;
                return g._lookFrom < 0 ? 0f : Mathf.Clamp01((float)((Time.realtimeSinceStartupAsDouble - g._lookFrom) / LoadingLookCapSeconds));
            }
        }

        /// <summary>
        /// The first loading screen asks every frame once the world is warm: true = nothing (more) to look at, the match may
        /// start. A step down is made at once, behind the opaque picture, and looked at again.
        /// </summary>
        public static bool LoadingLookDone()
        {
            FrameGovernor g = _live;
            if (g == null || !g._measures || !g.Automatic || g._auto.Checked || !g._focused) return true;
            double now = Time.realtimeSinceStartupAsDouble;
            if (g._lookFrom < 0)
            {
                g._lookFrom = now;
                g._looks = 0;
                g._sampler.Reset();
            }
            g._looking = true;
            bool over = now - g._lookFrom > LoadingLookCapSeconds;
            if (!over && (FirstRunWarm.Running || !g.EnoughSeen())) return false;
            (int step, string reason) = AutoQuality.Judge(g._auto.Step, g._auto.Step, g._sampler.Look(g.PacedMs()));
            if (!over && step < g._auto.Step && ++g._looks <= LoadingLooks)
            {
                bool otherLevel = AutoQuality.LevelOf(step) != AutoQuality.LevelOf(g._auto.Step);
                g._auto.Move(step, reason);
                g.UseAutomaticStep();
                g._sampler.Reset();
                if (otherLevel) FirstRunWarm.Begin();   // the new level's own shaders, still behind the picture
                return false;
            }
            int seen = g._sampler.Frames;
            g._looking = false;
            g._sampler.Reset();
            g._lookFrom = -1;
            g._auto.Move(step, reason);          // out of time or looks: the last answer is used by the next match
            g._auto.Checked = seen >= AutoQuality.MinFrames;
            g.SaveAutomatic();
            g.LogAutomatic("looked at behind the loading screen, " + reason);
            return true;
        }

        /// <summary>40 frames, or a second's worth once there are enough to judge.</summary>
        bool EnoughSeen() => _sampler.Full || (_sampler.Frames >= AutoQuality.MinFrames && _sampledFor >= 1.0);
        double _sampledFor;

        double PacedMs()
        {
            double hz = _seenHz > 20 ? _seenHz : 60.0;
            return 1000.0 * (AppliedVSync > 0 ? AppliedVSync / hz : AppliedTarget > 0 ? 1.0 / AppliedTarget : 1.0 / hz);
        }

        /// <summary>Once a frame: feeds whichever look is open.</summary>
        void TickAutomatic(float dt)
        {
            if (!_measures || !Automatic || dt <= 0f || !_focused) return;
            double ms = dt * 1000.0;
            bool loading = Menus.LoadingScreen.IsOpen;
            if (loading && _looking)
            {
                if (FirstRunWarm.Running) return;
                if (_sampler.Frames == 0) _sampledFor = 0;
                _sampler.Add(ms, SessionKeeper.GpuFrameMs);
                _sampledFor += dt;
                return;
            }
            if (!loading && !_menuLooked && LookBehindMenu(ms, dt)) return;
            bool play = !loading && SessionKeeper.Phase == "match" && Flow.GameFlow.State == Flow.FlowState.Match && !_title && !_inputPaused && !MenuOpen && !FirstRunWarm.Running;
            if (!play) return;
            if (!_playing)
            {
                _playing = true;
                _slowMatch.NewMatch();
            }
            _processorSlow = SessionKeeper.GpuFrameMs > 0 && SessionKeeper.GpuFrameMs < ms * 0.5;
            if (!_slowMatch.Feed(ms, !_processorSlow)) return;
            double drawn = (double)Screen.width * Screen.height * AppliedRenderScale * AppliedRenderScale;
            _dots = System.Math.Max(AutoQuality.DotsOf(0), drawn * SlowWatch.SofterShare);
            ApplyPixels();
            Debug.Log($"[CM.Quality] softer picture for the rest of this match (render scale {AppliedRenderScale:0.00}), because: {_slowMatch.Reason}");
        }

        /// <summary>The menu's picture is up and the match behind it is still drawn: a free look, once a start.</summary>
        bool LookBehindMenu(double ms, float dt)
        {
            bool open = Flow.MenuCover.Settling;
            if (open)
            {
                if (_sampler.Frames == 0) _sampledFor = 0;
                _sampler.Add(ms, SessionKeeper.GpuFrameMs);
                _sampledFor += dt;
                if (!_sampler.Full) return true;
            }
            else if (_sampler.Frames < AutoQuality.MinFrames) return false;
            _menuLooked = true;
            (int step, string reason) = AutoQuality.Judge(_auto.Step, _auto.Ceiling, _sampler.Look(PacedMs()));
            _sampler.Reset();
            if (_auto.Move(step, reason)) SaveAutomatic();
            LogAutomatic("looked at behind the menu, " + reason);
            return true;
        }
    }
}
