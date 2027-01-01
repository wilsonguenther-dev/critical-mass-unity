using System;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Menu;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CriticalMass.Runtime.Flow
{
    /// <summary>Where the player is in the game flow (DG-01).</summary>
    public enum FlowState
    {
        /// <summary>The flow is not running (editor, tests, capture tools): Boot goes straight into a match.</summary>
        Off,
        Title,
        Menu,
        Setup,
        Match,
        Results,
    }

    /// <summary>What the player picked in match setup.</summary>
    [Serializable]
    public struct MatchSetupChoice
    {
        public TeamId Team;
        public ClassId Class;
        /// <summary>Players per team: 16 or 5.</summary>
        public int TeamSize;
        /// <summary>Sim seconds per wall second: 0.75 (Relaxed), 1 (Standard) or 2 (Fast); see MatchSpeed.</summary>
        public double Pace;
        /// <summary>DG-21 (U-058): the enemy team's bots. Normal is today's bots bit for bit.</summary>
        public CriticalMass.Sim.Core.BotDifficulty BotDifficulty;
        /// <summary>Home lobby: the mode this setup came from (Custom = match setup and today's rules bit for bit).</summary>
        public MatchMode Mode;
        /// <summary>px lane F: the duel's enemy class / the range dummy's class (other modes ignore it).</summary>
        public ClassId EnemyClass;
        /// <summary>px lane F: what the range dummy does (other modes ignore it).</summary>
        public RangeDummy Dummy;

        public static MatchSetupChoice Default => new MatchSetupChoice
        {
            Team = TeamId.Azure,
            Class = ClassId.Warrior,
            TeamSize = 16,
            Pace = MatchSpeed.DefaultPace,   // from GameConfig.DefaultSpeed; Standard while the sim constant is still 2
            BotDifficulty = CriticalMass.Sim.Core.BotDifficulty.Normal,
        };
    }

    /// <summary>
    /// The match the next SimDriverBehaviour creates (GameBootstrap hands it to the driver before Awake). The world is
    /// created from it through the sim's own WorldOptions path (World.CreateWorld); nothing under Sim changes.
    /// </summary>
    public sealed class MatchRequest
    {
        public int Seed;
        public TeamId Team;
        public ClassId Class;
        public int TeamSize;
        public double Pace;
        /// <summary>DG-21: the bots on the team the human does not play (allies stay Normal; backdrops stay Normal).</summary>
        public CriticalMass.Sim.Core.BotDifficulty BotDifficulty;
        /// <summary>true: the bot match behind the title and the menus (actor 0 on autopilot, never recorded).</summary>
        public bool Backdrop;
        /// <summary>Home lobby: the mode the match was started from (QuickDemo and the results read it).</summary>
        public MatchMode Mode;
        /// <summary>Home lobby: the mode's match settings, applied to this world's own fresh config (default: none).</summary>
        public MatchRules Rules;
        /// <summary>
        /// b13-replay: this "match" is a saved replay played back (Replay.ReplayPlayback.Pending holds it): the driver builds
        /// the world from the replay's own starting conditions and feeds its recorded inputs; it is never recorded again.
        /// </summary>
        public bool Replay;

        /// <summary>
        /// The sim's options for this request. cfg is the new world's own config (SimDriverBehaviour makes one per world):
        /// a mode's rules (clock, hatch time, passive bots) are written into it here, never for a backdrop.
        /// </summary>
        public WorldOptions ToWorldOptions(GameConfig cfg)
        {
#if CM_MOVES_ON
            MovesConfig.PlayBuildAllOn(cfg.Depth.Moves);   // mv-hook: the owner's play build turns every class-moves switch on
#endif
            if (!Backdrop) Rules.ApplyTo(cfg);   // after the moves, so a sandbox match can turn them off again
            return BuildOptions(cfg);
        }

        WorldOptions BuildOptions(GameConfig cfg) => new WorldOptions
        {
            Seed = Seed,
            TeamSize = World.ClampTeamSize(cfg, TeamSize),
            HumanTeam = Team,
            HumanClass = Class,
            Config = cfg,
            BotDifficulty = Backdrop ? CriticalMass.Sim.Core.BotDifficulty.Normal : BotDifficulty,
            // Integration batch 4 (#61): the speed choice sets BOTH the driver's time scale (SimDriverBehaviour reads
            // MatchRequest.Pace) and the sim's pace, so real-second windows (Durations.Floor) match the clock on screen.
            Pace = Pace > 0 ? Pace : 0,
        };

        public static MatchRequest From(MatchSetupChoice s, int seed) => FromNormal(PlayModes.Normalize(s), seed);

        static MatchRequest FromNormal(MatchSetupChoice s, int seed) => new MatchRequest
        {
            Seed = seed,
            Team = s.Team,
            Class = s.Class,
            TeamSize = s.TeamSize,
            Pace = s.Pace > 0 ? s.Pace : MatchSpeed.DefaultPace,
            BotDifficulty = s.BotDifficulty,
            Backdrop = false,
            Mode = s.Mode,
            Rules = PlayModes.Rules(s),   // px lane F: the choice's rules (a duel's enemy class, the range dummy); else the mode's
        };
    }

    /// <summary>
    /// DG-01 game flow state, kept in statics across Boot reloads: title, main menu, match setup, match, results, play
    /// again. Every match (and every backdrop) gets a fresh seed; the world is created when Play is pressed, by reloading
    /// Boot with a MatchRequest (the same reload the pause menu's Restart and Quit to title already use), so every view,
    /// effect and HUD part is rebuilt for the new world with no rewiring.
    /// <para>Runs in player builds (TitleScreen.ShowOnBoot) or when ForceEnabled is set (tests, the flow capture tool).
    /// Off, Boot behaves exactly as before: one match from GameConfig defaults, seed 1337, no title.</para>
    /// </summary>
    public static class GameFlow
    {
        /// <summary>Tests and the capture tool run the flow in the editor.</summary>
        public static bool ForceEnabled;

        /// <summary>
        /// Autoplay (DG-05's -autoplay, or set by its component): the title's dismissal starts a match with the last setup
        /// straight away, and the results screen presses Play again by itself after AutoplayResultsSeconds.
        /// </summary>
        public static bool Autoplay;

        public const double AutoplayResultsSeconds = 5;
        /// <summary>
        /// Backdrop matches play at 0.5x behind the menus (physics audit DG-111, R-M10: half the sim ticks per second on an
        /// idle title; nobody plays the backdrop). The match pace default is not this: see MatchSetupChoice.Default and MatchSpeed.
        /// </summary>
        public const double BackdropPace = 0.5;

        /// <summary>
        /// Backdrop matches behind the title and menus are 8v8 (technical hardening 2026-11-12): the 16v16 backdrop cost 36.7%
        /// of a core on an idle title (smoke budget 35%, plan target 10%); half the actors halves the sim and the character
        /// drawing behind a screen nobody plays.
        /// </summary>
        public const int BackdropTeamSize = 8;

        public static bool Enabled => ForceEnabled || TitleScreen.ShowOnBoot;

        public static FlowState State { get; private set; } = FlowState.Off;

        /// <summary>
        /// online-rooms-6: true only while the player is looking at a live match: the flow is in the match (or off: tests
        /// and capture tools), the loading screen is closed and no full-screen menu is up (main menu, setup, settings from
        /// the menu and results are other flow states; the online screens set AnyOpen). Announcer toasts and HUD banners
        /// show only then, never over a menu or the loading screen.
        /// </summary>
        public static bool LiveMatchView =>
            (State == FlowState.Match || State == FlowState.Off) && !Menus.LoadingScreen.IsOpen && !Online.OnlineMenuScreen.AnyOpen;

        /// <summary>The match that runs behind the menus is only a picture: nothing it does may be heard, captioned or told on any page (pure).</summary>
        public static bool SaysNothing(MatchRequest r) => r != null && r.Backdrop;

        /// <summary>
        /// Integration batch 4 (title idle CPU): true while a menu screen (title, menu, setup) shows over a backdrop match and
        /// no human match runs. The in-match HUD, the depth view and the ground paint skip their per-frame work then.
        /// </summary>
        public static bool MenuIdle
        {
            get
            {
                FlowState s = State;
                if (s != FlowState.Title && s != FlowState.Menu && s != FlowState.Setup) return false;
                FlowDirector fd = FlowDirector.Current;
                MatchRequest r = fd != null && fd.Driver != null ? fd.Driver.Request : null;
                return r != null && r.Backdrop;
            }
        }

        public static MatchSetupChoice LastSetup = MatchSetupChoice.Default;
        /// <summary>Seed of the last world created (match or backdrop).</summary>
        public static int LastSeed { get; private set; }
        /// <summary>Matches started this session (Play, Play again, Restart).</summary>
        public static int MatchesStarted { get; private set; }

        static MatchRequest _pending;
        static uint _seedCounter;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => ResetForTests();

        /// <summary>Back to first-boot state (domain reload is off: statics survive between play sessions).</summary>
        public static void ResetForTests()
        {
            State = FlowState.Off;
            LastSetup = MatchSetupChoice.Default;
            LastSeed = 0;
            MatchesStarted = 0;
            _pending = null;
            Autoplay = HasArg("-autoplay");
            SimDriverBehaviour.NextMatch = null;
            MatchSpeed.DisplayPace = 1;
            SetupPrefs.ResetForTests();
            PlayModes.ResetForTests();
        }

        static bool HasArg(string flag)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>A positive seed that differs from the previous one (time, a counter and a mix; never 0).</summary>
        public static int NewSeed()
        {
            int seed;
            do
            {
                unchecked
                {
                    _seedCounter++;
                    ulong x = (ulong)DateTime.UtcNow.Ticks ^ ((ulong)_seedCounter * 0x9E3779B97F4A7C15UL);
                    x ^= x >> 33;
                    x *= 0xFF51AFD7ED558CCDUL;
                    x ^= x >> 33;
                    seed = (int)(x & 0x7FFFFFFF);
                }
            } while (seed == 0 || seed == LastSeed);
            return seed;
        }

        /// <summary>
        /// Called by GameBootstrap.Build before it adds the driver: the request the new world is created from, or null
        /// (flow off: the config defaults). Takes over the pause menu's reload requests: Restart match starts the last
        /// setup again on a new seed, Quit to title goes to the title over a new backdrop.
        /// </summary>
        public static MatchRequest RequestForBuild()
        {
            if (!Enabled)
            {
                // Flow off (editor, tests): Boot builds the default match, unless the results screen of such a match
                // asked for Play again or the menu (then that request is honoured and the flow runs from there).
                if (_pending == null)
                {
                    State = FlowState.Off;
                    MatchSpeed.DisplayPace = MatchSpeed.ConfigDefaultSpeed;   // the driver runs the config's own pace
                    return null;
                }
            }
            else
            {
                PauseMenu.AfterReload after = PauseMenu.PendingAfterReload;
                if (after != PauseMenu.AfterReload.None)
                {
                    PauseMenu.PendingAfterReload = PauseMenu.AfterReload.None;
                    // Home lobby: Quit to title from a running match is an abandoned match. The sim has no save and restore,
                    // so it cannot be resumed; the home screen offers a rematch on the same seed instead.
                    if (after == PauseMenu.AfterReload.Title && State == FlowState.Match) PlayModes.NoteAbandoned(LastSetup, LastSeed);
                    if (after == PauseMenu.AfterReload.Play) PrepareMatch(LastSetup);
                    else PrepareBackdrop(FlowState.Title);
                }
                if (_pending == null) PrepareBackdrop(FlowState.Title);   // first boot
            }
            MatchRequest r = _pending;
            _pending = null;
            LastSeed = r.Seed;
            // Real seconds on every timer: a match shows its own pace; behind the menus, the speed the next match will use
            // (the class panel's cooldowns in setup and the Barracks).
            MatchSpeed.DisplayPace = r.Backdrop ? (LastSetup.Pace > 0 ? LastSetup.Pace : MatchSpeed.DefaultPace) : r.Pace;
            return r;
        }

        /// <summary>Queues a match for the next Boot build without reloading (tests; BeginMatch = queue + reload).</summary>
        public static void QueueMatch(MatchSetupChoice s) => PrepareMatch(s);

        /// <summary>Queues a match on a given seed (0 = a new one) without reloading (tests; the rematch path).</summary>
        public static void QueueMatch(MatchSetupChoice s, int seed) => PrepareMatch(s, seed);

        /// <summary>Queues a backdrop for screen (Title, Menu or Setup) without reloading (tests).</summary>
        public static void QueueBackdrop(FlowState screen) => PrepareBackdrop(screen);

        static void PrepareMatch(MatchSetupChoice s) => PrepareMatch(s, 0);

        static void PrepareMatch(MatchSetupChoice s, int seed)
        {
            s = PlayModes.Normalize(s);   // px lane F: a Duel / Range choice is 1 v 1 whoever built it
            LastSetup = s;
            // feat/ground-camera: -seed N in an autoplay run plays every match on seed N (same moment for the camera grabs).
            if (seed <= 0 && Autoplay)
            {
                int fixedSeed = CriticalMass.Runtime.Game.AutoplayArgs.AutoplayMatchSeed();
                if (fixedSeed > 0) seed = fixedSeed;
            }
            _pending = MatchRequest.From(s, seed > 0 ? seed : NewSeed());
            MatchesStarted++;
            State = FlowState.Match;
            PlayModes.OnMatchPrepared(s);
        }

        static void PrepareBackdrop(FlowState screen)
        {
            _pending = new MatchRequest
            {
                Seed = NewSeed(),
                Team = TeamId.Azure,
                Class = ClassId.Warrior,
                TeamSize = BackdropTeamSize,
                Pace = BackdropPace,
                Backdrop = true,
            };
            State = screen;
            Hud.DemoGuide.NewPlayer();
        }

        /// <summary>Play / Play again / Change class then Start: a new world with a new seed.</summary>
        public static void BeginMatch(MatchSetupChoice s) => BeginMatch(s, false);

        /// <summary>
        /// quick: Play Now and Play again. The loading screen still covers the reload and waits for the new world to draw,
        /// but its minimum time on screen drops to LoadingScreen.QuickMinSeconds, so it lasts only as long as the build.
        /// </summary>
        public static void BeginMatch(MatchSetupChoice s, bool quick) => BeginMatchWithSeed(s, 0, quick);

        /// <summary>Home lobby: BeginMatch on a chosen seed (the ready screen's, or the rematch's); 0 = a new seed.</summary>
        public static void BeginMatchWithSeed(MatchSetupChoice s, int seed, bool quick)
        {
            PrepareMatch(s, seed);
            // DG-13: the loading screen covers the reload and stays until the new world has drawn (FlowDirector holds the
            // match clock until it hides). Never in autoplay or batch runs. It names the speed the match runs at.
            if (!Autoplay && Menus.LoadingScreen.UseInFlow)
                Menus.LoadingScreen.ShowForMatch(_pending.Seed, MatchSpeed.LoadingLine(_pending.Pace), quick);
            Reload();
        }

        /// <summary>
        /// b13-replay: plays a saved replay (Replay.ReplayPlayback.Pending is set by the caller): the Boot reload builds a
        /// match scene around the replay's world. The player's last setup, seed and match count are left alone, so Play
        /// again after a replay plays the player's own setup. quick: no loading screen (a rewind re-simulates behind the
        /// replay bar's own cover instead).
        /// </summary>
        public static void BeginReplay(MatchRequest shown, bool quick)
        {
            if (shown == null) return;
            shown.Replay = true;
            shown.Backdrop = false;
            _pending = shown;
            State = FlowState.Match;
            if (!quick && !Autoplay && Menus.LoadingScreen.UseInFlow)
                Menus.LoadingScreen.ShowForMatch(shown.Seed, MatchSpeed.LoadingLine(shown.Pace), true);
            Reload();
        }

        /// <summary>To the title or the main menu over a fresh backdrop match.</summary>
        public static void ReturnTo(FlowState screen)
        {
            PrepareBackdrop(screen == FlowState.Title ? FlowState.Title : FlowState.Menu);
            Reload();
        }

        /// <summary>The backdrop is about to end: a fresh one, staying on the same screen.</summary>
        public static void RenewBackdrop()
        {
            PrepareBackdrop(State == FlowState.Off ? FlowState.Title : State);
            Reload();
        }

        /// <summary>Screen changes inside one world (title, menu, setup, results); no reload.</summary>
        internal static void Enter(FlowState s) => State = s;

        static void Reload()
        {
            FlowDirector d = FlowDirector.Current;
            if (d != null) d.FadeThenLoad(GameBootstrap.BootScenePath);
            else SceneManager.LoadScene(GameBootstrap.BootScenePath);
        }
    }
}
