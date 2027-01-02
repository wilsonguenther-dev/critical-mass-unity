using System;
using System.IO;
using CriticalMass.Runtime.Hud;
using UnityEngine;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// "Automatic" picture quality: the engine side of <see cref="AutoQuality"/> (the rules, tests). It looks at real frames
    /// behind the painted menu (the match behind it is drawn for a moment; the answer is used by the next match), and there it
    /// may only raise the step or confirm it. a1-quality-menu: the step goes DOWN only for frames of a running match
    /// (<see cref="QualityCheck.MatchInPlay"/>, from the match clock's fifth second, <see cref="QualityCheck.CountsFrame"/>):
    /// never for the menu, a loading card (no card looks any more), the results or a pause. The Air once lowered itself to Low
    /// on a second of uneven frames behind the menu and stayed Low on the next start.
    /// A step a running match lowered is remembered (marked in machine-profile.json); a file of the old build under the first guess
    /// is forgotten once (<see cref="QualityCheck.ReadBack"/>); the menu's look may raise the step one step a start (<see cref="QualityCheck.MenuCeiling"/>).
    /// Off when the player chose a level, in safe mode, with -quality, and in measurement runs (-dataDir) without -autoQuality.
    /// Every decision is one "[CM.Quality]" line.
    /// </summary>
    public sealed partial class FrameGovernor
    {
        /// <summary>Lets a -dataDir run use the measuring half too.</summary>
        public const string AutoFlag = "-autoQuality";
        /// <summary>The first loading screen waits at most this long for the looks (each is under a second when it runs well).</summary>
        public const double LoadingLookCapSeconds = 6.0;
        /// <summary>a1 S1 ruling 2: the first match's card, when PLAY came before the menu's check, looks at most this long.</summary>
        public const double FirstCardLookCapSeconds = 2.5;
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
        /// <summary>a1 S1: the highest step seen running well on this machine this start (-1 = none yet), and the step-down
        /// looks taken for the check this start.</summary>
        int _provenStep = -1, _checkLooks;
        /// <summary>a1-quality-menu: the machine's own first guess, the lowest step machine-profile.json may keep (0 until read).</summary>
        int _guessStep;
        string _guessReason = "";
        /// <summary>a1-quality-menu: the menu's look raised the step this start (one step a start).</summary>
        bool _raisedThisStart;
        double _lookFrom = -1;
        readonly FrameSampler _sampler = new FrameSampler();
        readonly SlowWatch _slowMatch = new SlowWatch();

        bool Automatic => QualityCheck.IsAutomatic(_autoReady, _choice, _fixedByRun, SafeMode);

        /// <summary>a1 S1: this start runs the check the new way (a player on a screen, not the editor or a batch run).</summary>
        static bool CheckHere => !Application.isEditor && !Application.isBatchMode;

        /// <summary>a1 S1: the check is still owed on this profile.</summary>
        bool CheckOwed => QualityCheck.Owed(Automatic, _measures, _auto.Checked);

        /// <summary>a1 S1: the scene being built now is a real match of the game flow (not the backdrop behind the menus).</summary>
        static bool MatchBuild => Flow.GameFlow.Enabled && Flow.GameFlow.State == Flow.FlowState.Match;

        /// <summary>a1-quality-menu: no loading card looks any more. Its look could only lower the step, and frames behind a loading
        /// card never lower it now, only a running match does (QualityCheck.CountsFrame). A match while the check is owed is drawn
        /// at the safe step (QualityCheck.StepForScene with no look). LoadingLookDone and LoadingLookShare answer "nothing to look at".</summary>
        bool CardLooksNow => false;

        /// <summary>a1 S1 ruling 2: the longest look this card may take (the short one on the first match of a start).</summary>
        double CardLookCap => QualityCheck.CardLookCapSeconds(CheckHere && Flow.GameFlow.MatchesStarted < 2);

        /// <summary>a1 S1: the step the scene being built is drawn at: the safe step for a match while the check is owed.</summary>
        int WantedStep() => CheckHere ? QualityCheck.StepForScene(_auto.Step, _provenStep, CheckOwed, MatchBuild, CardLooksNow) : _auto.Step;

        /// <summary>The level Automatic stands at now, for the words in Settings.</summary>
        public static int AutomaticLevel => _live != null && _live._autoReady ? AutoQuality.LevelOf(_live._appliedStep >= 0 ? _live._appliedStep : _live._auto.Step) : QualitySettings.GetQualityLevel();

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
            (_guessStep, _guessReason) = AutoQuality.FirstGuess(_facts);
            string text = SafeFile.ReadVersioned(Path.Combine(_dataDir, ProfileFile), ProfileVersion, out string why);
            bool known = text != null && AutoMemory.TryRead(BuildInfo.Parse(text), _facts, out _auto);
            if (!known)
            {
                if (why != null && why != "missing") Debug.LogWarning($"[CM.Governor] {ProfileFile}: {why}; picked defaults again");
                _auto = AutoMemory.Fresh(_facts);
                SaveAutomatic();
            }
            else if (!_auto.Marked)
            {
                // a1-quality-menu: a file of the old build. Under the first guess its step may come from frames behind the menu or a
                // loading card: forgotten, once (the first guess, as on a fresh profile). Rewritten with the mark at once, so a step a
                // running match lowers from now on is kept.
                bool mistake = QualityCheck.OldBuildMistake(_auto, _guessStep);
                int was = _auto.Step;
                _auto = QualityCheck.ReadBack(_auto, _guessStep, _guessReason);
                SaveAutomatic();
                if (mistake) Debug.Log($"[CM.Quality] a step the old build lowered outside a match is forgotten once: step {was + 1} back to step {_auto.Step + 1}, the first guess");
            }
            _provenStep = _auto.Checked ? _auto.Step : -1;   // a1 S1: a check done on an earlier start proved its step
            _autoReady = true;
        }

        /// <summary>Writes the step, with the a1-quality-menu mark: a step a running match lowered is read back at the next start.</summary>
        void SaveAutomatic() => SafeFile.TryWriteAtomic(Path.Combine(_dataDir, ProfileFile), SafeFile.Versioned(ProfileVersion, _auto.Write()), true, out _);

        /// <summary>The one line: the choice and why, nothing personal.</summary>
        void LogAutomatic(string when) =>
            Debug.Log($"[CM.Quality] automatic: {QualitySettings.names[AutoQuality.LevelOf(_auto.Step)]} (step {_auto.Step + 1} of {AutoQuality.Steps}, {when}), because: {_auto.Reason}");

        /// <summary>Draws at the remembered step from now on. Only where nobody sees it: it may rebuild the scenery.</summary>
        void UseAutomaticStep(bool player = false)
        {
            int step = WantedStep();   // a1 S1: the remembered step, or the safe one for a match while the check is owed
            _appliedStep = step;
            _dots = AutoQuality.DotsOf(step);
            _fixedScale = 0f;
            ResetDynamicScale();
            _baseLevel = AutoQuality.LevelOf(step);
            RequestedQuality = QualitySettings.names[_baseLevel];
            _thermalDropped = false;
            SetLevel(_baseLevel, player: player);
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
                SetLevel(QualitySettings.GetQualityLevel(), mayWait: true);   // another setting: a tier still owed keeps waiting
                return;
            }
            _choice = choice;
            if (choice < 0)
            {
                if (!_autoReady) LoadAutomatic();   // safe mode never read it
                _auto.Forget();
                SaveAutomatic();
                UseAutomaticStep(player: true);
                LogAutomatic("chosen again in Settings");
                return;
            }
            _fixedScale = 0f;
            _dots = AutoQuality.DotsForLevel(choice);
            ResetDynamicScale();
            _baseLevel = choice;
            RequestedQuality = QualitySettings.names[choice];
            _thermalDropped = false;
            SetLevel(choice, player: true);
            Debug.Log($"[CM.Quality] the player chose {QualitySettings.names[choice]}");
        }

        /// <summary>The old scene is gone and the next one is not built yet: a waiting step costs nothing here (GameBootstrap.Build, so every restart).</summary>
        public static void BetweenScenes()
        {
            LandBetweenScenes();   // a1-calm-drop: a tier owed since a fight lands before the next world is built
            if (_live == null || !_live.Automatic) return;
            _live.EndMatch();
            // a1 S1: every menu gives the owed check a look (a quiet moment); with the check done, one look a start as before.
            if (_live.CheckOwed && !MatchBuild) _live._menuLooked = false;
            if (_live.WantedStep() != _live._appliedStep || _live._slowMatch.Softer > 0) _live.UseAutomaticStep();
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

        /// <summary>How much of the look behind the loading screen is over, 0 to 1, by its longest time; -1 = none is made
        /// (a1 S1: never on the first match's card).</summary>
        public static float LoadingLookShare
        {
            get
            {
                FrameGovernor g = _live;
                if (g == null || !g.CardLooksNow || !g._focused) return -1f;
                return g._lookFrom < 0 ? 0f : Mathf.Clamp01((float)((Time.realtimeSinceStartupAsDouble - g._lookFrom) / g.CardLookCap));
            }
        }

        /// <summary>
        /// The loading screen asks every frame once the world is warm: true = nothing (more) to look at, the match may
        /// start. A step down is made at once, behind the opaque picture, and looked at again. a1 S1: only on a card that may
        /// finish an owed check (never the first match's: that check is made behind the menu, see QualityCheck).
        /// </summary>
        public static bool LoadingLookDone()
        {
            FrameGovernor g = _live;
            if (g == null || !g.CardLooksNow || !g._focused) return true;
            double now = Time.realtimeSinceStartupAsDouble;
            if (g._lookFrom < 0)
            {
                g._lookFrom = now;
                g._looks = 0;
                g._sampler.Reset();
            }
            g._looking = true;
            bool over = now - g._lookFrom > g.CardLookCap;   // a1 S1 ruling 2: out of time with too few frames = no answer: the step stays, the check stays owed
            if (!over && (FirstRunWarm.Running || !g.EnoughSeen())) return false;
            (int step, string reason) = AutoQuality.Judge(g._auto.Step, g._auto.Step, g._sampler.Look(g.PacedMs()));
            if (!over && step < g._auto.Step && QualityCheck.MayChangeLevel(Flow.GameFlow.LiveMatchView, Menus.LoadingScreen.IsOpen) && ++g._looks <= LoadingLooks)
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
            g._auto.Checked = QualityCheck.Answered(seen);   // a1 S1 ruling 2: no answer in time = still owed
            if (g._auto.Checked) g._provenStep = g._auto.Step;   // a1 S1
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
            if (!_measures || !Automatic || dt <= 0f || !_focused)
            {
                _slowMatch.Rest();   // a1-quality-menu: a frame that does not count starts the open window again
                return;
            }
            double ms = dt * 1000.0;
            bool loading = Menus.LoadingScreen.IsOpen;
            if (loading && _looking)
            {
                _slowMatch.Rest();
                if (FirstRunWarm.Running) return;
                if (_sampler.Frames == 0) _sampledFor = 0;
                _sampler.Add(ms, SessionKeeper.GpuFrameMs);
                _sampledFor += dt;
                return;
            }
            if (!loading && !_menuLooked && LookBehindMenu(ms, dt))
            {
                _slowMatch.Rest();
                return;
            }
            // a1-quality-menu: only a frame of a running match counts, from its clock's fifth second; any other frame (the menu,
            // loading, results, a pause, the first seconds of each match) starts the open window again, so nothing from before
            // can add to a later decision.
            double clock = MatchClock(out bool ended);
            bool inPlay = QualityCheck.MatchInPlay(SessionKeeper.Phase == "match" && Flow.GameFlow.State == Flow.FlowState.Match && Flow.GameFlow.LiveMatchView,
                clock >= 0, ended, loading, _inputPaused || CriticalMass.Runtime.Menu.PauseMenu.AnyOpen, _title || MenuOpen, FirstRunWarm.Running);
            if (!QualityCheck.CountsFrame(inPlay, clock))
            {
                _slowMatch.Rest();
                return;
            }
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

        /// <summary>a1-quality-menu: the sim clock (match seconds, stopped by a pause, 0 again on Play again and Restart) of the real
        /// match the driver runs now, or -1: no world, the backdrop behind the menus, or a replay. ended: the match clock has stopped.</summary>
        static double MatchClock(out bool ended)
        {
            ended = false;
            Flow.FlowDirector fd = Flow.FlowDirector.Current;
            SimDriverBehaviour d = fd != null ? fd.Driver : null;
            if (d == null || d.World == null || d.World.Match == null || d.Request == null || d.Request.Backdrop || d.Request.Replay) return -1;
            ended = d.World.Match.Phase == CriticalMass.Sim.Core.MatchPhase.Ended;
            return d.World.Match.Time;
        }

        /// <summary>
        /// The menu's picture is up and the match behind it is still drawn: a free look (once a start when the check is done,
        /// once a menu while it is owed). a1 S1: this look is the check. Judged here, it only moves the remembered step; the
        /// level changes at the next scene build (BetweenScenes), never on the menu and never in a match.
        /// </summary>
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
            else if (_sampler.Frames < AutoQuality.MinFrames)
            {
                // a1 S1: the picture went (PLAY, or the menu covered its match) before there was enough to judge: the check
                // stays owed for the next quiet moment, and these few frames are not carried into the match.
                if (_sampler.Frames > 0) _sampler.Reset();
                return false;
            }
            _menuLooked = true;
            int frames = _sampler.Frames;
            int before = _auto.Step;
            bool wasChecked = _auto.Checked;
            (int step, string reason) = AutoQuality.Judge(_auto.Step, QualityCheck.MenuCeiling(_auto, _guessStep, _raisedThisStart), _sampler.Look(PacedMs()));
            _sampler.Reset();
            if (!QualityCheck.MenuMayMove(before, step))
            {
                // a1-quality-menu: frames behind the menu never lower the step (33.5 ms once here on the Air, usually 8 to 10); only a
                // running match may. Nothing changes: the check stays as it was.
                Debug.Log($"[CM.Quality] automatic: kept {QualitySettings.names[AutoQuality.LevelOf(before)]} behind the menu ({reason}); only a running match may lower it");
                return true;
            }
            if (step > _auto.Ceiling) _auto.Ceiling = step;   // a1-quality-menu: the one step a start may reopen (MenuCeiling)
            (AutoMemory m, int proven) = QualityCheck.AfterLook(_auto, _provenStep, step, reason, frames, _checkLooks, LoadingLooks);
            if (m.Step > before) _raisedThisStart = true;
            if (m.Step < before) _checkLooks++;
            _auto = m;
            _provenStep = proven;
            if (_auto.Step != before || _auto.Checked != wasChecked) SaveAutomatic();
            LogAutomatic("looked at behind the menu, " + reason + (_auto.Checked ? "" : "; still to be checked"));
            return true;
        }
    }

    /// <summary>
    /// a1-faster-start S1: the automatic quality check, pure so tests can step it. The check is a look at real frames of the
    /// real world behind an opaque picture; until it is done a first match could not know how fast the machine draws. It used
    /// to hold the first match's loading card for up to six seconds. Now it runs behind the menu, where the player waits
    /// anyway, and costs the menu nothing (it only measures frames the menu draws in any case).
    /// <list type="bullet">
    /// <item>Done once per profile: "checked" in machine-profile.json. A second start finds it done and never checks again
    /// (the menu's one look a start stays as before: it may still move the step, exactly as it did).</item>
    /// <item>PLAY before the check is done: the match is drawn at the safe step, the highest step proven on this machine,
    /// or on a fresh profile the lower of the first guess and Low. The first match may look simpler; it does not stutter.</item>
    /// <item>The check finishes only at a quiet moment: the next menu. a1-quality-menu: no loading card looks any more, and the
    /// menu's look may raise or confirm the step, never lower it: only frames of a running match from its fifth second
    /// lower it (SlowWatch, for the next match, remembered), and the menu may raise it one step a start.</item>
    /// <item>The level never changes while a match is live: only when a scene is built or behind an opaque card.</item>
    /// <item>A level chosen in Settings, safe mode, -quality and the fixed levels of films and the look tools are not
    /// Automatic: nothing here touches them. Runs that do not measure never owe a check.</item>
    /// </list>
    /// </summary>
    public static class QualityCheck
    {
        /// <summary>a1-quality-menu: the first seconds of each match, on its own clock, never count (the world is still settling).</summary>
        public const double SettleSeconds = 5.0;

        /// <summary>a1-quality-menu: a match is in play (pure). flowInMatch: the game flow stands in its match and the match is on
        /// screen (not the title, menu, setup or results; no online page over it). realMatch: the driver runs a real match (not the
        /// backdrop behind the menus, not a replay). ended: its clock has stopped. The knocked-out board is not a full page: the
        /// fight stays in view above it, so it is play.</summary>
        public static bool MatchInPlay(bool flowInMatch, bool realMatch, bool ended, bool loading, bool paused, bool menuOrTitle, bool warming) =>
            flowInMatch && realMatch && !ended && !loading && !paused && !menuOrTitle && !warming;

        /// <summary>a1-quality-menu: whether a frame counts for the automatic step down (pure): in play, and from the match clock's
        /// fifth second (match seconds, so a pause does not use them up; a new match starts its clock again).</summary>
        public static bool CountsFrame(bool inPlay, double matchSeconds) => inPlay && matchSeconds >= SettleSeconds;

        /// <summary>a1-quality-menu: what the look behind the menu may do (pure): raise the step or confirm it, never lower it.</summary>
        public static bool MenuMayMove(int step, int judged) => judged >= step;

        /// <summary>a1-quality-menu: the old build's mistake (pure): a file without the mark (AutoMemory.Marked) whose step is under
        /// the machine's own first guess. Only the game lowers that file's step (the player's own pick is another key), and the old
        /// build also lowered it for frames behind the menu or a loading card, so such a step is not trusted.</summary>
        public static bool OldBuildMistake(AutoMemory m, int guessStep) => !m.Marked && m.Step < AutoQuality.Clamp(guessStep);

        /// <summary>a1-quality-menu: what a file read at a start becomes (pure). Marked: as it is (a lowered step was earned in a
        /// running match and is kept). Unmarked and under the first guess: forgotten, once: the first guess, still to be checked,
        /// as a fresh profile, never a ceiling under it. Either way the result is marked, so the next write carries the mark
        /// and it is never forgotten a second time.</summary>
        public static AutoMemory ReadBack(AutoMemory m, int guessStep, string guessReason)
        {
            guessStep = AutoQuality.Clamp(guessStep);
            if (OldBuildMistake(m, guessStep))
            {
                m.Step = guessStep;
                m.Ceiling = Math.Max(AutoQuality.Clamp(m.Ceiling), guessStep);
                m.Checked = false;
                m.Reason = guessReason ?? "";
            }
            m.Marked = true;
            return m;
        }

        /// <summary>a1-quality-menu: the highest step the menu's look may judge (pure). One step up a start: once raised this start,
        /// none more. A ceiling a slow match closed opens by one step, up to the first guess; above the guess only as before
        /// (an open ceiling, the existing rule).</summary>
        public static int MenuCeiling(AutoMemory m, int guessStep, bool raisedThisStart)
        {
            int step = AutoQuality.Clamp(m.Step), ceiling = AutoQuality.Clamp(m.Ceiling);
            if (raisedThisStart) return step;
            return Math.Max(ceiling, Math.Min(step + 1, AutoQuality.Clamp(guessStep)));
        }

        /// <summary>Automatic is on: nothing chose a fixed level (pure).</summary>
        public static bool IsAutomatic(bool ready, int playerChoice, bool fixedByRun, bool safeMode) =>
            ready && playerChoice < 0 && !fixedByRun && !safeMode;

        /// <summary>A check is owed: Automatic, a run that measures, not done on this profile (pure).</summary>
        public static bool Owed(bool automatic, bool measures, bool checkedDone) => automatic && measures && !checkedDone;

        /// <summary>The safe step (pure): the highest proven step (proven -1 = none), else the step itself, the machine's own
        /// first guess. a1 S1 ruling 2: Low only for a machine whose first guess is Low; nobody plays at Low for pressing PLAY early.</summary>
        public static int SafeStep(int step, int proven)
        {
            step = AutoQuality.Clamp(step);
            return proven >= 0 ? Math.Min(step, AutoQuality.Clamp(proven)) : step;
        }

        /// <summary>a1 S1 ruling 2: the longest look a card may take (pure): 2.5 s on the first match of a start, else 6 s as before.</summary>
        public static double CardLookCapSeconds(bool firstMatch) => firstMatch ? FrameGovernor.FirstCardLookCapSeconds : FrameGovernor.LoadingLookCapSeconds;

        /// <summary>a1 S1 ruling 2: a look has an answer only with enough frames (pure); out of time without one, the step stays
        /// and the check stays owed for the next quiet moment.</summary>
        public static bool Answered(int frames) => frames >= AutoQuality.MinFrames;

        /// <summary>The step a new scene is drawn at (pure): the safe step for a real match while the check is owed and its
        /// card will not finish it; else the remembered step (the backdrop behind the menu shows it, so the menu can judge it).</summary>
        public static int StepForScene(int step, int proven, bool owed, bool match, bool cardLooks) =>
            owed && match && !cardLooks ? SafeStep(step, proven) : AutoQuality.Clamp(step);

        /// <summary>Whether a match's loading card may look (pure): only while the check is owed. The first match of a start only
        /// when nothing was ever proven on this machine (PLAY came before the menu's check on a fresh profile: a short look from the
        /// first guess, down only); a step-up still to be proven plays the proven step there instead. Later cards always.
        /// firstCardToo: the editor and batch runs, which keep the old way.</summary>
        public static bool CardMayLook(bool owed, bool match, int matchesStarted, bool firstCardToo, bool neverProven) =>
            owed && match && (firstCardToo || matchesStarted >= 2 || neverProven);

        /// <summary>A quiet moment, where the check may finish (pure): the menu's settling picture, or a card that may look.</summary>
        public static bool QuietMoment(bool menuSettling, bool cardOpen, bool cardMayLook) => menuSettling || (cardOpen && cardMayLook);

        /// <summary>Whether the level may change now (pure): never while a match is live, unless an opaque picture hides it.</summary>
        public static bool MayChangeLevel(bool matchLive, bool opaquePicture) => !matchLive || opaquePicture;

        /// <summary>
        /// What one look decides (pure). frames under MinFrames: cut short, nothing changes (still owed). Judged the same: the
        /// step is proven and the check is done. Better: the step it ran at is proven; the better one is owed a look at the next
        /// quiet moment. Worse: the step goes down (and the steps above it close for good); it is owed a look again, until
        /// maxLooks step-down looks have been taken, as behind the loading card before.
        /// </summary>
        public static (AutoMemory memory, int proven) AfterLook(AutoMemory m, int proven, int judged, string reason, int frames, int looksSoFar, int maxLooks)
        {
            if (frames < AutoQuality.MinFrames) return (m, proven);
            int before = m.Step;
            if (!m.Move(judged, reason))
            {
                m.Checked = true;
                return (m, Math.Max(proven, before));
            }
            if (m.Step > before) return (m, Math.Max(proven, before));
            int p = proven >= 0 ? Math.Min(proven, m.Step) : -1;
            if (looksSoFar + 1 >= maxLooks)
            {
                m.Checked = true;
                p = m.Step;
            }
            return (m, p);
        }
    }
}
