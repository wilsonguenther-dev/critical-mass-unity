using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Runtime.View.B13;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour (player build, automation only): plays the demo the way a presenter does and writes a numbered picture of each
    /// step. Menus are opened by their own buttons; in the match a keyboard and a mouse made for the run press the real keys (1 to 6,
    /// F1, F2, X, the move keys, the left mouse button, Escape) and the demo panel's own buttons are pressed through its rows. The
    /// Mac's own devices are switched off for the run, so nobody's typing leaks in.
    /// <list type="bullet">
    /// <item>tour-NN-step.png: 1920x1080 stills (or -tourSize).</item>
    /// <item>tour-NN-step/fNNN.jpg: 960x540 frame sequences, on a fixed clock of 30 frames per second of play.</item>
    /// </list>
    /// <c>-tourSize 1280x720</c> does the same tour in a window of that size. <c>-wholeMatch</c> plays one whole match instead
    /// (DemoTour.WholeMatch). <c>-tourPart dig,loads</c> films only those camera stops (DemoTour.Cameras).
    /// Each step logs "[CM.DemoTour] NN step REACHED ..." or "NOT REACHED: why", with the numbers behind the picture (tick, class,
    /// load, speed, health, weapon tip), then the run quits: 0, or 3 when an exception was logged. Do not pass -autoplay.
    /// The camera looks at the egg through CameraFollowTarget.SetOverride; nothing here writes the World.
    /// </summary>
    public sealed partial class DemoTour : MonoBehaviour
    {
        public const string Flag = "-demotour";
        public const string LogTag = "[CM.DemoTour]";
        public const string SizeFlag = "-toursize";
        public const int FilmFps = 30, FilmW = 960;
        public static int W { get; private set; } = 1920;
        public static int H { get; private set; } = 1080;
        static int FilmH => FilmW * H / W / 2 * 2;
        /// <summary>The whole run stops here, whatever it is waiting for (wall seconds).</summary>
        public const float RunLimit = 1200f;

        /// <summary>In the Unity Editor the tour runs only while this key holds its parts ("water", "hatch-moment", "whole" for the whole match)
        /// and -demoTour stands on the Editor's own start line (tools/hands/tour.py); an ordinary Play never starts it.</summary>
        public const string EditorKey = "cm.tour.parts";
#if UNITY_EDITOR
        static string EditorParts => UnityEditor.SessionState.GetString(EditorKey, "");
#else
        static string EditorParts => "";
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if ((Application.isEditor && EditorParts.Length == 0) || Application.isBatchMode || !(AutoplayArgs.HasAutomationFlag(Flag) || AutoplayArgs.HasAutomationFlag(DoctorFlag) || AutoplayArgs.HasAutomationFlag(ProofFlag))) return;
            CriticalMass.Runtime.View.Art.PoseDoctor.On = true;
            if (Application.isEditor) DemoBuild.On = true;   // the demo's own menus, as in the build
            GameFlow.ForceEnabled = true;
            StoryIntro.PlayOnFirstLaunch = false;
            ClassFirst.First = false;   // PLAY goes straight in; the part class-first asks for the page itself
            Application.runInBackground = true;
            if (ParseSize(Word(SizeFlag), out int w, out int h)) (W, H) = (w, h);
            else if (Word(SizeFlag) != null) Debug.LogWarning($"{LogTag} {SizeFlag} {Word(SizeFlag)} is not a size like 1280x720; using {W}x{H}");
            var go = new GameObject("CriticalMass DemoTour");
            DontDestroyOnLoad(go);
            go.AddComponent<DemoTour>();
            Debug.Log($"{LogTag} on: pictures into {GamePaths.DataDir}");
        }

        /// <summary>The word after a flag on the command line, or null.</summary>
        static string Word(string flag)
        {
            if (EditorParts.Length > 0 && flag == PartFlag) return EditorParts == "whole" ? null : EditorParts;
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }

        /// <summary>"1280x720" as a window size (pure; tests).</summary>
        public static bool ParseSize(string s, out int w, out int h)
        {
            w = h = 0;
            string[] p = (s ?? "").ToLowerInvariant().Split('x');
            return p.Length == 2 && int.TryParse(p[0], NumberStyles.None, CultureInfo.InvariantCulture, out w)
                && int.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out h) && w >= 640 && w <= 7680 && h >= 360 && h <= 4320;
        }

        int _step, _reached, _missed;
        bool _whole;
        float _startedAt;
        bool _quitting;

        IEnumerator Start()
        {
            _startedAt = Time.realtimeSinceStartup;
            _proof = AutoplayArgs.HasAutomationFlag(ProofFlag);
            _whole = EditorParts == "whole" || AutoplayArgs.HasAutomationFlag(WholeFlag);
            if (Screen.width != W || Screen.height != H) Screen.SetResolution(W, H, FullScreenMode.Windowed);
            TakeTheControls();
            if (_proof) { yield return Proof(); Finish("done"); yield break; }
            if (Word(PartFlag) != null) { yield return Parts(Word(PartFlag)); Finish("done"); yield break; }
            yield return Menus();
            if (_whole) { StartRecorder(); yield return WholeMatch(); }
            else if (AutoplayArgs.HasAutomationFlag(DoctorFlag)) yield return Doctor();
            else yield return Match();
            Finish("done");
        }

        void Update()
        {
            if (Time.realtimeSinceStartup - _startedAt > (_proof ? ProofRunLimit : _whole ? WholeRunLimit : RunLimit)) Finish("STOPPED at the run limit");
        }

        void Finish(string why)
        {
            if (_quitting) return;
            _quitting = true;
            if (_proof) CloseProof();
            if (_whole) CloseWholeMatch(); else StopRecorder();
            Time.captureFramerate = 0;
            int code = AutoplayArgs.ExceptionCount > 0 ? AutoplayArgs.ExitExceptions : AutoplayArgs.ExitClean;
            Debug.Log(TourChecks.Summary(_failedParts));
            Debug.Log($"{LogTag} {why}: {_reached} REACHED, {_missed} NOT REACHED, exceptions={AutoplayArgs.ExceptionCount} errors={AutoplayArgs.ErrorCount} exit={code}");
            Application.Quit(code);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        // ---------------------------------------------------------------- what is on screen

        static FlowDirector D => FlowDirector.Current;
        static SimDriverBehaviour Driver => D != null ? D.Driver : null;
        static World World => Driver != null ? Driver.World : null;
        static Actor Me => World.Actors[0];
        static bool InSandbox() => World != null && DemoHooks.On(World) && GameFlow.State == FlowState.Match && !LoadingScreen.IsOpen && World.Match.Phase != MatchPhase.Ended;

        static TitleScreen Title()
        {
            TitleScreen t = FindAnyObjectByType<TitleScreen>();
            return t != null && t.isActiveAndEnabled ? t : null;
        }

        static PauseMenu Pause => Driver != null ? Driver.GetComponent<PauseMenu>() : null;

        // ---------------------------------------------------------------- the menus

        IEnumerator Menus()
        {
            yield return WaitFor(() => D != null && !D.Loading && (MenuUp() || Title() != null), 90f);
            yield return Seconds(1f);
            if (!MenuUp())   // the demo opens on its menu; a normal build has the title before it
            {
                TitleScreen t = Title();
                if (t != null && t.MainMenuItem != null && t.MainMenuItem.Submitted != null) t.MainMenuItem.Submitted();
                else if (D != null) D.ShowMenu();
            }
            yield return WaitFor(MenuUp, 10f);
            yield return Seconds(1f);
            yield return Shoot("main-menu", MenuUp, "the main menu did not open");

            if (MenuUp()) D.MainMenu.OpenClassSelect();
            yield return WaitFor(() => ClassSelect.SetupOpen, 10f);
            foreach (ClassId c in ClassIds.All)
            {
                if (ClassSelect.SetupOpen) ClassSelect.Instance.FocusClass(c);
                yield return Seconds(0.8f);
                yield return Shoot("class-select-" + Name(c), () => ClassSelect.SetupOpen, "class select did not open");
            }
            if (ClassSelect.SetupOpen)
            {
                ClassSelect.Instance.FocusClass(ClassId.Warrior);
                ClassSelect.Instance.ConfirmItem.Submitted?.Invoke();
            }
            yield return WaitFor(MenuUp, 10f);
            yield return Seconds(0.5f);
            if (MenuUp() && D.MainMenu.PlayItem != null) D.MainMenu.PlayItem.Submitted?.Invoke();   // PLAY
            yield return WaitFor(() => LoadingScreen.IsOpen, 10f);
            yield return Shoot("loading", () => LoadingScreen.IsOpen, "no loading screen after PLAY");
            yield return WaitFor(() => InSandbox() && World.Match.Time > 0.5, 90f);
        }

        static bool MenuUp() => D != null && D.MainMenu != null && D.MainMenu.IsVisible;

        // ---------------------------------------------------------------- the match

        IEnumerator Match()
        {
            yield return Shoot("match-start", InSandbox, "PLAY did not lead to a sandbox match");
            if (!InSandbox()) yield break;
            yield return KeepPlaying();

            yield return Tap(Key.Escape);
            yield return Seconds(0.6f);
            yield return Shoot("pause", () => Pause != null && Pause.IsOpen, "Escape did not open the pause menu");
            yield return KeepPlaying();

            Hold(Key.Tab, true);
            yield return Seconds(0.6f);
            yield return Shoot("scoreboard", () => Hud.Scoreboard.AnyOpen, "holding Tab did not open the scoreboard");
            Hold(Key.Tab, false);
            yield return Seconds(0.4f);
            yield return Tap(Key.M);
            yield return Seconds(0.8f);
            yield return Shoot("full-map", () => Hud.Interact.FullMap.IsOpen, "M did not open the full map");
            yield return Tap(Key.M);
            yield return Seconds(0.5f);

            yield return Tap(Key.F1);
            yield return Seconds(0.5f);
            yield return Shoot("demo-controls", () => DemoPanel.IsOpen, "F1 did not open the demo panel");
            yield return Tap(Key.F1);

            yield return Film("bots-moving", 1.5f, 2);
            yield return Tap(Key.F2);
            yield return Seconds(0.5f);
            yield return Shoot("bots-frozen", () => DemoHooks.BotsFrozen(World), "F2 did not freeze the bots");
            yield return Tap(Key.F2);
            yield return Shoot("bots-moving-again", () => !DemoHooks.BotsFrozen(World), "F2 did not let them go");

            yield return Press("roster.others", "CLEAR");
            foreach (ClassId c in new[] { ClassId.Farmer, ClassId.Miner, ClassId.Demolitions, ClassId.Builder, ClassId.Healer, ClassId.Warrior })
            {
                yield return Alive();
                yield return Tap(Key.Digit1 + (int)c, c == ClassId.Miner ? "switch-first-frames" : null);
                yield return Seconds(0.5f);
                yield return Shoot("switch-to-" + Name(c), () => Me.Cls == c, "the number key did not change the class");
            }

            yield return Enemies();
            foreach (ClassId c in ClassIds.All) yield return Attack(c);
            yield return Biomass();
            yield return KaijuPart();
            yield return Restart();
            yield return HatchUpClose();
            yield return Restart();
            foreach ((int corruption, TeamId side) in new[] { (0, TeamId.Azure), (50, TeamId.Azure), (0, TeamId.Crimson) })
            {
                yield return GrownKaijuMatch(corruption, side);
                yield return Restart();
            }
            yield return PlayTheHealer();
            yield return PlayTheBuilder();
        }

        /// <summary>Playing as the Healer in the fresh match: she stands, runs, carries and heals a hurt teammate (her swing is in the attack
        /// films); then a red Healer beside a hurt red Warrior; then both Healers from close by and from the front.</summary>
        IEnumerator PlayTheHealer()
        {
            if (!InSandbox()) { Miss("healer-stands", "no match to play her in"); yield break; }
            yield return Alive();
            yield return Tap(Key.Digit1 + (int)ClassId.Healer);
            yield return Seconds(0.5f);
            var views = Driver.GetComponent<ActorViews>();
            string wanted = ArtMapping.HealerModel(ArtMapping.NewHealerInSandbox, true);
            string Drawn(int id) => views != null && views.ModelOf(id) != null && views.ModelOf(id).Spec != null ? views.ModelOf(id).Spec.Key : "nothing";
            yield return Film("healer-stands", 1.5f, 1);
            yield return Shoot("healer-stands-there", () => Me.Cls == ClassId.Healer && Drawn(0) == wanted, "drawn: " + Drawn(0));
            foreach (string what in new[] { "healer-runs", "healer-carries" })
            {
                bool carry = what == "healer-carries";
                if (carry) yield return Press("biomass.load", "+10");
                double x = World.X[0], z = World.Z[0];
                Hold(Key.D, true);
                yield return Film(what, 1.2f, 1);
                Hold(Key.D, false);
                double gone = Math.Sqrt((World.X[0] - x) * (World.X[0] - x) + (World.Z[0] - z) * (World.Z[0] - z));
                yield return Shoot(what + "-there", () => gone > 1 && DemoHooks.CarryLoad(World, 0) > 0 == carry, $"she went {F(gone)} u and carries {DemoHooks.CarryLoad(World, 0)}");
                Hold(Key.A, true);
                yield return Seconds(1.2f);
                Hold(Key.A, false);
            }
            yield return Press("biomass.load", "EMPTY");

            // The nearest teammate, stopped and hurt by the film itself.
            if (!DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            int friend = -1;
            for (int i = 1; i < World.ActorCount; i++)
                if (World.Actors[i].Alive && World.Actors[i].Team == Me.Team && !DemoHooks.Benched(World, i) && (friend < 0 || Distance(i) < Distance(friend))) friend = i;
            if (friend < 0) Miss("healer-heals", "no teammate to heal");
            else
            {
                yield return WalkTo(() => (World.X[friend], World.Z[friend]), 2.0, 8f);
                yield return Seconds(0.9f);
                World.Actors[friend].Hp = World.Actors[friend].MaxHp * 0.3;
                double hp = World.Actors[friend].Hp;
                int was = World.Demo.Feel.CastStart[0];
                MouseAt(World.X[friend], World.Z[friend]);
                yield return Seconds(0.3f);
                MouseAt(World.X[friend], World.Z[friend]);
                Mouse(true);
                yield return Frames(2);
                Mouse(false);
                yield return Film("healer-heals", 1.2f, 1);
                yield return Shoot("healer-heals-there", () => World.Demo.Feel.CastStart[0] != was && World.Actors[friend].Hp > hp,
                    $"{F(Distance(friend))} u away, health {F(hp)} -> {F(World.Actors[friend].Hp)}");
            }
            yield return Tap(Key.F2);

            // The other team's Healer does the same by herself: she fights, and heals the Warrior beside her.
            yield return Press("roster.others", "CLEAR");
            yield return Press("roster.health", "REFILL");
            if (!DemoHooks.EnemyIn(World, ClassId.Healer)) yield return Press("roster.enemy3", "+ HEALER");
            if (!DemoHooks.EnemyIn(World, ClassId.Warrior)) yield return Press("roster.enemy1", "+ WARRIOR");
            int red = DemoHooks.EnemySlot(World, ClassId.Healer), hurt = DemoHooks.EnemySlot(World, ClassId.Warrior);
            yield return WaitFor(() => red >= 0 && hurt >= 0 && World.Actors[red].Alive && World.Actors[hurt].Alive, 15f);
            if (red < 0 || hurt < 0 || !World.Actors[red].Alive || !World.Actors[hurt].Alive) Miss("healer-red", "the red pair did not come in");
            else
            {
                yield return Seconds(1.7f);
                DemoHooks.Queue(World, new DemoCommand(DemoCommandKind.ReleaseEnemies));
                World.Actors[hurt].Hp = World.Actors[hurt].MaxHp * 0.3;
                int was = World.Demo.Feel.CastStart[red];
                yield return Film("healer-red", 6f, 2);
                yield return Shoot("healer-red-heals", () => Drawn(red) == wanted && World.Demo.Feel.CastStart[red] != was, "drawn: " + Drawn(red) + ", she did not heal the red Warrior");
            }

            yield return Alive();
            if (!DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            yield return Seconds(1.0f);
            yield return CloseFront("healer-close-blue", 0);
            if (red >= 0 && World.Actors[red].Alive) yield return CloseFront("healer-close-red", red);
            else Miss("healer-close-red", "she is not standing");
            yield return Tap(Key.F2);
            yield return Press("roster.enemies", "REMOVE ALL");
            yield return Press("roster.health", "REFILL");
        }

        /// <summary>One fighter from close by and from the front, as a cut; then a cut back to the player. Film only: in play the camera never turns.</summary>
        IEnumerator CloseFront(string name, int id)
        {
            var views = Driver.GetComponent<ActorViews>();
            Transform head = views != null && views.ModelOf(id) != null ? views.ModelOf(id).Bone("head") : null;
            var camera = UnityEngine.Object.FindAnyObjectByType<CriticalMass.Runtime.Camera.CameraFollowTarget>();
            if (head == null || camera == null) { Miss(name, "no head or no camera to look with"); yield break; }
            Coroutine look = StartCoroutine(LookAtFront(camera, id, head));
            yield return Seconds(0.3f);
            yield return Film(name, 2.5f, 1);
            yield return Shoot(name + "-there", () => camera.ShotYaw.HasValue, "the picture was not on her");
            StopCoroutine(look);
            camera.CutHome();
            yield return Seconds(0.3f);
        }

        static IEnumerator LookAtFront(CriticalMass.Runtime.Camera.CameraFollowTarget camera, int id, Transform head)
        {
            const float Pitch = 14f, Reach = 4.5f, BelowHead = 0.45f;
            while (World != null && head != null)
            {
                camera.SetShot(World.X[id], World.Z[id], SimSpace.YawDeg(World.Actors[id].Facing) + 180f);
                camera.SetCloseShot(head.position + Vector3.down * BelowHead, Pitch, Reach);
                yield return null;
            }
        }

        /// <summary>Playing as the Builder in the fresh match: he runs, carries and builds his walls (DemoTour.Walls). Last, because a
        /// tower stays where it is and would stand in the way of the walks before it.</summary>
        IEnumerator PlayTheBuilder()
        {
            if (!InSandbox()) { Miss("builder-runs", "no match to play him in"); yield break; }
            yield return Press("roster.others", "CLEAR");
            yield return Alive();
            yield return Tap(Key.Digit1 + (int)ClassId.Builder);
            yield return Seconds(0.5f);
            foreach (string what in new[] { "builder-runs", "builder-carries" })
            {
                bool carry = what == "builder-carries";
                if (carry) yield return Press("biomass.load", "+10");
                double x = World.X[0], z = World.Z[0];
                Hold(Key.D, true);
                yield return Film(what, 1.2f, 1);
                Hold(Key.D, false);
                double gone = Math.Sqrt((World.X[0] - x) * (World.X[0] - x) + (World.Z[0] - z) * (World.Z[0] - z));
                yield return Shoot(what + "-there", () => Me.Cls == ClassId.Builder && gone > 1 && DemoHooks.CarryLoad(World, 0) > 0 == carry, $"he is a {Me.Cls}, went {F(gone)} u and carries {DemoHooks.CarryLoad(World, 0)}");
                Hold(Key.A, true);
                yield return Seconds(1.2f);
                Hold(Key.A, false);
            }
            yield return Press("biomass.load", "EMPTY");

            yield return Walls();
        }

        IEnumerator Enemies()
        {
            yield return Press("roster.enemy1", "+ WARRIOR");
            yield return Seconds(1.6f);
            yield return Shoot("one-enemy", () => DemoHooks.EnemyIn(World, ClassId.Warrior), "the enemy did not come in");
            yield return Press("roster.enemies", "ADD ALL");
            yield return Seconds(1.6f);
            yield return Shoot("all-six-enemies", () => CountEnemies() == ClassIds.All.Count, "not all six came in");
            yield return SixEnemies("six-enemies-board-closed", false);
            yield return Alive();
            yield return Press("roster.health", "REFILL");
            yield return Tap(Key.F1);
            yield return Seconds(0.4f);
            yield return Shoot("panel-with-six-enemies", () => DemoPanel.IsOpen, "the panel did not open");
            yield return SixEnemies("six-enemies-board-open", true);
            yield return Tap(Key.F1);

            // They hurt the player for real; then REFILL HEALTH.
            yield return WaitFor(() => !Me.Alive || Me.Hp < Me.MaxHp * 0.65, 25f);
            yield return Shoot("hurt", () => Me.Hp < Me.MaxHp, "nobody hit the player in 25 s");
            yield return Press("roster.enemies", "REMOVE ALL");
            yield return Alive();
            yield return Press("roster.health", "REFILL");
            yield return Seconds(0.4f);
            yield return Shoot("health-refilled", () => Me.Alive && Me.Hp >= Me.MaxHp, "the health did not refill");
        }

        /// <summary>Four seconds of the fight with all six in, the demo board closed or open, and what they did to the player.</summary>
        IEnumerator SixEnemies(string name, bool open)
        {
            double hp = Me.Hp;
            int tick = World.Tick;
            yield return Film(name, 4f, 2);
            string did = $"health {F(hp)} -> {F(Me.Hp)}{(Me.Alive ? "" : ", knocked out")} in {World.Tick - tick} ticks";
            Debug.Log($"{LogTag} {name}: {did}");
            yield return Shoot(name + "-after", () => CountEnemies() == ClassIds.All.Count && DemoPanel.IsOpen == open && World.Tick > tick,
                $"{CountEnemies()} enemies, board {(DemoPanel.IsOpen ? "open" : "closed")}, {did}");
        }

        static int CountEnemies()
        {
            int n = 0;
            foreach (ClassId c in ClassIds.All) if (DemoHooks.EnemyIn(World, c)) n++;
            return n;
        }

        /// <summary>Two swings in a row at a standing enemy: of each the held wind-up, the hit and the follow-through, and both as one film.</summary>
        /// <param name="place">Puts the player and this enemy where a fixed camera looks; null: he walks to the enemy.</param>
        IEnumerator Attack(ClassId cls, Action<int> place = null)
        {
            string name = "attack-" + Name(cls);
            yield return Alive();
            if (DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            yield return Tap(Key.Digit1 + (int)cls);
            if (!DemoHooks.EnemyIn(World, ClassId.Warrior)) yield return Press("roster.enemy1", "+ WARRIOR");
            int foe = DemoHooks.EnemySlot(World, ClassId.Warrior);
            yield return WaitFor(() => foe >= 0 && World.Actors[foe].Alive, 15f);
            yield return Seconds(1.7f);   // it has landed and may act
            yield return Tap(Key.F2);
            yield return Press("roster.health", "REFILL");
            if (foe < 0 || !World.Actors[foe].Alive) { Miss(name, "no enemy to hit"); yield break; }
            place?.Invoke(foe);
            double reach = World.Config.Class(cls).AttackRange;
            yield return WalkTo(() => (World.X[foe], World.Z[foe]), Math.Max(1.1, reach * 0.8), 8f);
            yield return Seconds(0.3f);

            yield return FullSize();
            _step++;
            string id = Id(name), dir = FilmDir(id);
            double hpBefore = World.Actors[foe].Hp;
            int before = Me.SwingTick, frames = 0, swing = 0, since = 0;
            bool wind = false, struck = false, after = false;
            var good = new bool[2];
            var travel = new float[2];
            Vector3 heldTip = Vector3.zero;
            string why = "";
            Time.captureFramerate = FilmFps;
            MouseAt(World.X[foe], World.Z[foe]);
            yield return null;
            SwingBegins(cls);
            Mouse(true);
            for (int f = 0; f < 150 && swing < 2; f++)
            {
                yield return new WaitForEndOfFrame();
                MouseAt(World.X[foe], World.Z[foe]);
                bool began = Me.SwingTick != before;
                since = began ? 0 : since + 1;
                bool press = !began && since % 6 < 3;   // click, click, click until the swing starts
                if (press != _left) Mouse(press);
                string still = null;
                if (began)
                {
                    int hit = Me.SwingTick + Me.SwingWindup, t = World.Tick;
                    if (!wind && t < hit && t >= hit - Math.Max(1, Me.SwingWindup / 4)) { wind = true; still = "windup"; heldTip = Tip(); }
                    else if (!struck && t >= hit) { struck = true; still = "hit"; CriticalMass.Runtime.View.Art.PoseDoctor.Hit(); }
                    else if (struck && !after && t >= hit + Math.Max(2, Me.SwingRecovery / 2)) { after = true; still = "follow-through"; }
                }
                if (wind) travel[swing] = Mathf.Max(travel[swing], Vector3.Distance(heldTip, Tip()));
                if (still != null && swing == 1) still += "-second";
                Grab(still != null ? Path.Combine(GamePaths.DataDir, "tour-" + id + "-" + still + ".png") : null, Path.Combine(dir, "f" + f.ToString("000") + ".jpg"));
                frames++;
                if (still != null) Debug.Log($"{LogTag} {id} {still}: tick {World.Tick}, {Numbers()}");
                if (!after) continue;
                good[swing] = wind && struck && travel[swing] >= 0.3f;   // a body stuck in one pose reads under 0.05 u
                if (!good[swing]) why += $"swing {swing + 1}: wind-up {wind}, the weapon moved {F(travel[swing])} u; ";
                SwingEnds();
                swing++;
                before = Me.SwingTick;
                wind = struck = after = false;
                if (swing < 2) SwingBegins(cls);
            }
            Mouse(false);
            Time.captureFramerate = 0;
            if (swing < 2) { SwingEnds(); why += swing == 0 ? "the mouse button gave no whole swing" : "no whole second swing followed"; }
            Note(id, good[0] && good[1], why,
                $"two swings, weapon travel {F(travel[0])} and {F(travel[1])} u, {frames} frames, enemy health {F(hpBefore)} -> {F(World.Actors[foe].Hp)}, {F(Distance(foe))} u away, wind-up {Me.SwingWindup} and recovery {Me.SwingRecovery} ticks");
            yield return Seconds(0.8f);
        }

        IEnumerator Biomass()
        {
            yield return Press("roster.enemies", "REMOVE ALL");
            if (DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            yield return Tap(Key.Digit3);   // the Miner
            foreach (int load in new[] { 0, 10, 50, 200 })
            {
                yield return Alive();
                if (load == 0) yield return Press("biomass.load", "EMPTY");
                for (int guard = 0; guard < 40 && DemoHooks.CarryLoad(World, 0) < load; guard++) yield return Press("biomass.load", "+10");
                yield return Seconds(0.5f);
                yield return Shoot("biomass-" + load, () => DemoHooks.CarryLoad(World, 0) == load, "the load is " + DemoHooks.CarryLoad(World, 0));
                // The number on screen against the real walk: one second to the right, then back.
                double x = World.X[0], z = World.Z[0], t = World.Match.Time;
                Hold(Key.D, true);
                yield return Film("biomass-" + load + "-walk", 1f, 3);
                double walked = Math.Sqrt((World.X[0] - x) * (World.X[0] - x) + (World.Z[0] - z) * (World.Z[0] - z)), dt = World.Match.Time - t;
                Hold(Key.D, false);
                Debug.Log($"{LogTag} load {load}: walked {F(walked)} u in {F(dt)} s; the screen says {CarryWeightHud.SpeedText(World, 0)}");
                Hold(Key.A, true);
                yield return Seconds((float)Math.Max(0.1, dt));
                Hold(Key.A, false);
            }
            yield return Tap(Key.F1);
            yield return Seconds(0.4f);
            yield return Shoot("panel-with-biomass-200", () => DemoPanel.IsOpen, "the panel did not open");
            yield return Tap(Key.F1);

            // A tap throws a little, a hold throws everything.
            Ahead(5, out double ax, out double az);
            MouseAt(ax, az);
            yield return Seconds(0.2f);
            int had = DemoHooks.CarryLoad(World, 0);
            Hold(Key.X, true);
            yield return Frames(3);
            Hold(Key.X, false);
            yield return Film("throw-tap", 1.2f, 1);
            yield return Shoot("throw-tap-landed", () => DemoHooks.CarryLoad(World, 0) < had, "a tap threw nothing");
            Hold(Key.X, true);
            yield return WaitFor(() => BiomassThrow.Aiming && BiomassThrow.All, 3f);
            yield return Shoot("throw-hold-arc", () => BiomassThrow.Aiming && BiomassThrow.All, "holding X showed no arc");
            Hold(Key.X, false);
            yield return Film("throw-hold", 1.6f, 1);
            yield return Shoot("throw-hold-pile", () => DemoHooks.CarryLoad(World, 0) == 0, "a hold did not throw everything");
        }

        IEnumerator Corrupt(int want)
        {
            for (int guard = 0; guard < 20 && DemoHooks.CorruptionOpen(World) && DemoHooks.CorruptionNumber(World) < want; guard++) yield return Press("kaiju.corruption", "+10");
            for (int guard = 0; guard < 20 && DemoHooks.CorruptionOpen(World) && DemoHooks.CorruptionNumber(World) > want; guard++) yield return Press("kaiju.corruption", "-10");
            // Food adds a little corruption of its own, so steps of ten can miss the number.
            if (DemoHooks.CorruptionOpen(World) && DemoHooks.CorruptionNumber(World) != want) DemoHooks.Queue(World, new DemoCommand(DemoCommandKind.SetCorruption, want));
            yield return Frames(3);
        }

        /// <summary>Hands the egg food for this side, as a fighter who brings it does, until the side leads clearly (a kaiju without a
        /// side stays at home).</summary>
        public static void Feed(World w, TeamId side)
        {
            const double Lead = 300;
            TeamId other = side == TeamId.Azure ? TeamId.Crimson : TeamId.Azure;
            for (int k = 0; k < 40 && w.Match.Allegiance[side] - w.Match.Allegiance[other] < Lead; k++)
                SimResources.ApplyDelivery(w, side, CarryKind.Biomass, 10);
        }

        /// <summary>For the film only: the kaiju back at a place he has walked through, so that he walks on from there. He is grown and awake
        /// 16 s after the hatch, but reaches his post by the hill after 9 and stands there from then on.</summary>
        public static void SetBack(World w, double x, double z)
        {
            w.Kaiju.X = w.Kaiju.PrevX = x;
            w.Kaiju.Z = w.Kaiju.PrevZ = z;
        }

        /// <summary>The place on his way (points in walking order) from which the next `length` units have the least standing between him
        /// and the lens; worst = the most at any one point of them. -1: the way is shorter than that (pure).</summary>
        public static int ClearStretch(IReadOnlyList<PointXZ> way, double length, Func<double, double, int> inTheWay, out int worst)
        {
            int best = -1, bestSum = int.MaxValue;
            worst = 0;
            for (int i = 0; i < way.Count; i++)
            {
                double gone = 0;
                int sum = inTheWay(way[i].X, way[i].Z), most = sum, j = i;
                while (gone < length && ++j < way.Count)
                {
                    double dx = way[j].X - way[j - 1].X, dz = way[j].Z - way[j - 1].Z;
                    gone += Math.Sqrt(dx * dx + dz * dz);
                    int n = inTheWay(way[j].X, way[j].Z);
                    sum += n;
                    most = Math.Max(most, n);
                }
                if (gone < length) break;
                if (sum >= bestSum) continue;
                best = i;
                bestSum = sum;
                worst = most;
            }
            return best;
        }

        /// <summary>His steps since the hatch, about half a unit apart.</summary>
        readonly List<PointXZ> _way = new List<PointXZ>();

        void NoteWay(Kaiju k)
        {
            if (!World.Match.Hatched) return;
            PointXZ last = _way.Count > 0 ? _way[_way.Count - 1] : default;
            if (_way.Count == 0 || (k.X - last.X) * (k.X - last.X) + (k.Z - last.Z) * (k.Z - last.Z) >= 0.25) _way.Add(new PointXZ(k.X, k.Z));
        }

        /// <summary>Walls, rocks and pillars between the lens and him, were he at this place (the camera goes with him).</summary>
        static int InTheWay(double x, double z)
        {
            UnityEngine.Camera cam = UnityEngine.Camera.main;
            if (cam == null || GroundView.Current == null) return 0;
            Kaiju k = World.Kaiju;
            Vector3 at(double px, double pz) => SimSpace.ToWorld(px, GroundHeight.At(World.Map, px, pz), pz);
            return GroundView.Current.HardInWay(cam.transform.position - at(k.X, k.Z) + at(x, z), x, z, World.Config.Kaiju.Radius, World.Config.Render.KaijuHeight);
        }

        /// <summary>A fresh match with an owner and this much corruption: the match's bots away, the egg fed, HATCH NOW.</summary>
        IEnumerator GrownKaijuMatch(int corruption, TeamId side)
        {
            if (!InSandbox() || !ArtMapping.NewKaijuAdult) { Miss("grown-kaiju-" + corruption, "no match, or the old body is switched on"); yield break; }
            yield return Press("roster.others", "CLEAR");
            Feed(World, side);
            yield return Frames(3);
            yield return Corrupt(corruption);
            HatchShot.Watch(true);
            if (DemoHooks.CorruptionOpen(World)) yield return Press("kaiju.hatch", "HATCH NOW");
            yield return WaitFor(() => World.Match.Hatched, 8f);
            yield return GrownKaiju(corruption, side);
            HatchShot.Watch(false);
        }

        /// <summary>The grown kaiju at the match camera: waking up (without corruption), then walking with this much of it; at 100 its face too.
        /// With a side: he walks again the part of his way to the hill where nothing stands before the lens.</summary>
        IEnumerator GrownKaiju(int corruption, TeamId? side = null)
        {
            var actors = UnityEngine.Object.FindAnyObjectByType<ActorViews>();
            if (!ArtMapping.NewKaijuAdult || actors == null) yield break;
            HatchShot.Watch(true);
            Kaiju k = World.Kaiju;
            var anim = actors.KaijuAnimator;
            bool walks() => Math.Sqrt((k.X - k.PrevX) * (k.X - k.PrevX) + (k.Z - k.PrevZ) * (k.Z - k.PrevZ)) * World.Config.SimHz > 1.5;
            KaijuState owner = side == TeamId.Azure ? KaijuState.Azure : KaijuState.Crimson;
            _way.Clear();
            yield return WaitFor(() => { NoteWay(k); return anim.Awake < 1; }, 20f);
            if (corruption == 0 && side != TeamId.Crimson)
            {
                bool asleep = anim.Awake < 0.1;
                yield return Film("grown-kaiju-waking", 8.5f, 2);
                yield return Shoot("grown-kaiju-waking", () => asleep && anim.Awake >= 1, "awake " + F(anim.Awake));
            }
            yield return WaitFor(() => anim.Awake >= 1 && anim.ConfusedMoves > corruption / 100.0 - 0.03, 25f);
            if (side != null)
            {
                const double Film5s = 18;   // 3 u a second, five seconds and the camera's cut before them
                int from = ClearStretch(_way, Film5s, InTheWay, out int worst);
                Debug.Log($"{LogTag} his way has {_way.Count} places; he starts again at {from}, with at most {worst} things before the lens");
                if (_way.Count > 0) SetBack(World, _way[Math.Max(0, from)].X, _way[Math.Max(0, from)].Z);
                yield return Seconds(0.6f);
            }
            yield return WaitFor(walks, 25f);
            string what = side == TeamId.Crimson ? "grown-kaiju-for-crimson" : corruption == 0 ? "grown-kaiju-walk" : "grown-kaiju-corruption-" + corruption;
            int hidden = side != null ? InTheWay(k.X, k.Z) : 0;
            double x = k.X, z = k.Z;
            yield return Film(what, 5f, 2);
            double gone = Math.Sqrt((k.X - x) * (k.X - x) + (k.Z - z) * (k.Z - z));
            if (side != null) hidden += InTheWay(k.X, k.Z);
            yield return Shoot(what, () => gone > 3 && Math.Abs(anim.ConfusedMoves * 100 - corruption) < 5 && hidden == 0 && (side == null || k.State == owner),
                $"it went {F(gone)} u, its moves show corruption {F(anim.ConfusedMoves * 100)}, it is {k.State}, {hidden} things stood before it");
            if (what == "grown-kaiju-walk") yield return Shoot("grown-kaiju-for-azure", () => k.State == KaijuState.Azure, "it is " + k.State);
            if (corruption < 100) yield break;
            HatchShot.Face(actors.GrownKaijuHead);
            yield return Seconds(0.3f);
            yield return Film("grown-kaiju-troubled-face", 4f, 2);
            yield return Shoot("grown-kaiju-troubled-face", () => HatchShot.On && anim.Worried.Has && anim.Worried.Shown > 0.95f, "the face shows " + F(anim.Worried.Shown));
            HatchShot.Face(null);
        }

        IEnumerator KaijuPart()
        {
            HatchShot.Watch(true);   // the picture HATCH NOW gives, held for the corruption stills too
            foreach (int want in new[] { 0, 50, 100 })
            {
                yield return Corrupt(want);
                yield return Seconds(1.2f);
                yield return Shoot("corruption-" + want + (want == 0 ? "-egg" : ""), () => DemoHooks.CorruptionNumber(World) == want,
                    "corruption is " + DemoHooks.CorruptionNumber(World) + (World.Match.Hatched ? ", already hatched" : ""));
            }
            if (DemoHooks.CorruptionOpen(World)) yield return Press("kaiju.hatch", "HATCH NOW");
            yield return Film("hatch", 5.5f, 2);
            yield return Shoot("hatched", () => World.Match.Hatched, "HATCH NOW did not hatch the egg");
            // The grown kaiju comes some seconds later, full of corruption; the enemies give it somebody to walk to.
            yield return Press("roster.enemies", "ADD ALL");
            yield return GrownKaiju(100);
            yield return Press("roster.enemies", "REMOVE ALL");
            HatchShot.Watch(false);

            yield return WaitFor(() => JuvenileView.Shown, 30f);
            yield return Press("kaiju.young", "FOLLOW IT");
            yield return Seconds(1.5f);
            JuvenileDemoState young = DemoHooks.YoungKaiju(World);
            yield return WaitFor(() => young != null && young.Speed > 0.5, 15f);
            yield return Film("young-kaiju-walk", 4f, 2);
            yield return Shoot("young-kaiju", () => JuvenileView.Shown, "the young kaiju is not on the map");
            if (JuvenileView.Shown) yield return Press("kaiju.young", "STOP");
        }

        /// <summary>One film from the egg to the grown kaiju, near by: the shell breaks, the baby climbs out, runs, and grows up.</summary>
        IEnumerator HatchUpClose()
        {
            var actors = UnityEngine.Object.FindAnyObjectByType<ActorViews>();
            if (!InSandbox() || actors == null) { Miss("hatch-to-grown", "no match"); yield break; }
            yield return Press("roster.others", "CLEAR");
            HatchShot.Watch(true);
            HatchShot.Near(() => actors.KaijuDrawnAt);
            yield return Seconds(0.6f);
            var stages = new List<string>();
            Coroutine notes = StartCoroutine(NoteStages(actors, stages));
            if (DemoHooks.CorruptionOpen(World)) yield return Press("kaiju.hatch", "HATCH NOW");
            yield return Film("hatch-to-grown", (float)(HatchShot.LeadSeconds + ArtMapping.HatchlingSeconds + 2.0), 2);
            StopCoroutine(notes);
            string seen = string.Join(" > ", stages);
            string want = string.Join(" > ", ArtMapping.KaijuEgg, ArtMapping.KaijuHatchling, ArtMapping.KaijuAdult);
            yield return Shoot("hatch-to-grown-there", () => seen == want, "the stages drawn were " + seen);
            string old = string.Join(", ", OldHatchlingMeshes());
            yield return Shoot("old-hatchling-gone", () => !ArtMapping.NewKaijuHatchling || old == "", "still in memory: " + old);
            HatchShot.Watch(false);
        }

        static IEnumerator NoteStages(ActorViews actors, List<string> stages)
        {
            while (true)
            {
                string s = actors.KaijuStage;
                if (s != null && (stages.Count == 0 || stages[stages.Count - 1] != s)) stages.Add(s);
                yield return null;
            }
        }

        /// <summary>Meshes of the old hatchling that are loaded: what is not in memory is not drawn anywhere.</summary>
        static IEnumerable<string> OldHatchlingMeshes()
        {
            string[] names = ArtMapping.KaijuHatchlingSpec(false).Meshes;
            return Resources.FindObjectsOfTypeAll<Mesh>().Select(m => m.name).Where(n => names.Contains(n)).Distinct();
        }

        IEnumerator Restart()
        {
            SimDriverBehaviour was = Driver;
            ClassId cls = Me.Cls;
            yield return Press("match.restart", "RESTART");
            yield return WaitFor(() => Driver != null && Driver != was && InSandbox() && World.Match.Time > 0.3, 90f);
            yield return Seconds(0.5f);
            yield return Shoot("restarted", () => Driver != was && InSandbox() && !World.Match.Hatched && Me.Cls == cls, "RESTART did not give a fresh match with the same class");
        }

        // ---------------------------------------------------------------- the presenter's hands

        Keyboard _keyboard;
        Mouse _pointer;
        Vector2 _cursor = new Vector2(W * 0.5f, H * 0.6f);   // W and H are set in Boot, before this object exists
        bool _left;
        readonly HashSet<Key> _down = new HashSet<Key>();

        void TakeTheControls()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;   // the window is hidden and never focused
            foreach (InputDevice d in InputSystem.devices.ToArray())
                if (d is Keyboard || d is Mouse || d is Gamepad) InputSystem.DisableDevice(d);
            _keyboard = InputSystem.AddDevice<Keyboard>("Tour Keyboard");
            _pointer = InputSystem.AddDevice<Mouse>("Tour Mouse");
            _keyboard.MakeCurrent();
            _pointer.MakeCurrent();
        }

        void Hold(Key k, bool on)
        {
            if (on) _down.Add(k); else _down.Remove(k);
            var keys = new Key[_down.Count];
            _down.CopyTo(keys);
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));
        }

        /// <summary>A key down for three frames. film: the first frames after it are kept as a sequence.</summary>
        IEnumerator Tap(Key k, string film = null)
        {
            Hold(k, true);
            yield return Frames(3);
            Hold(k, false);
            if (film != null) yield return Film(film, 0.4f, 1);
            else yield return Frames(3);
        }

        void Mouse(bool left)
        {
            _left = left;
            SendMouse(Vector2.zero);
        }

        /// <summary>The cursor over a point on the ground.</summary>
        void MouseAt(double x, double z)
        {
            UnityEngine.Camera cam = UnityEngine.Camera.main;
            if (cam == null || World == null) return;
            Vector2 to = cam.WorldToScreenPoint(SimSpace.ToWorld(x, GroundHeight.At(World.Map, x, z), z));
            Vector2 by = to - _cursor;
            _cursor = to;
            SendMouse(by.sqrMagnitude < 1f ? new Vector2(1f, 0f) : by);   // a resting cursor stops aiming after a while
        }

        void SendMouse(Vector2 delta) =>
            InputSystem.QueueStateEvent(_pointer, new MouseState { position = _cursor, delta = delta }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left, _left));

        static readonly Key[] MoveKeys = { Key.W, Key.A, Key.S, Key.D };

        /// <summary>Walks with W A S D until the player is within `near` of the target.</summary>
        IEnumerator WalkTo(Func<(double X, double Z)> target, double near, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end && World != null && Me.Alive)
            {
                (double tx, double tz) = target();
                double dx = tx - World.X[0], dz = tz - World.Z[0], d = Math.Sqrt(dx * dx + dz * dz);
                if (d <= near) break;
                double right = (dx * HumanInputState.ScreenRightX + dz * HumanInputState.ScreenRightZ) / d;
                double up = (dx * HumanInputState.ScreenUpX + dz * HumanInputState.ScreenUpZ) / d;
                SetMoveKeys(up > 0.38, right < -0.38, up < -0.38, right > 0.38);
                yield return null;
            }
            SetMoveKeys(false, false, false, false);
        }

        void SetMoveKeys(bool w, bool a, bool s, bool d)
        {
            bool[] want = { w, a, s, d };
            for (int i = 0; i < 4; i++) if (_down.Contains(MoveKeys[i]) != want[i]) Hold(MoveKeys[i], want[i]);
        }

        /// <summary>Presses a demo panel button by its row and the start of its words, as a click on it does.</summary>
        IEnumerator Press(string row, string label)
        {
            var c = new DemoPanelContext { World = World, Driver = Driver };
            DemoPanelButton found = null;
            foreach (DemoPanelRow r in DemoPanelRows.All)
                if (r.Id == row)
                    foreach (DemoPanelButton b in r.Buttons)
                        if (found == null && b.Label(c).StartsWith(label, StringComparison.OrdinalIgnoreCase)) found = b;
            if (found == null) Debug.Log($"{LogTag} no button {row} {label}");
            else if (found.Enabled == null || found.Enabled(c)) found.Press?.Invoke(c);
            yield return Frames(3);
        }

        /// <summary>The window losing focus pauses a match; a hidden run plays on.</summary>
        IEnumerator KeepPlaying()
        {
            if (Pause != null && Pause.IsOpen) Pause.Resume();
            yield return Seconds(0.4f);
        }

        IEnumerator Alive()
        {
            yield return WaitFor(() => World != null && Me.Alive, 20f);
            if (Pause != null && Pause.IsOpen) yield return KeepPlaying();
        }

        void Ahead(double u, out double x, out double z)
        {
            x = World.X[0] + Math.Cos(Me.Facing) * u;
            z = World.Z[0] + Math.Sin(Me.Facing) * u;
        }

        static double Distance(int id)
        {
            double dx = World.X[id] - World.X[0], dz = World.Z[id] - World.Z[0];
            return Math.Sqrt(dx * dx + dz * dz);
        }

        // ---------------------------------------------------------------- pictures

        string Id(string name) => _step.ToString("00") + "-" + name;

        IEnumerator Shoot(string name, Func<bool> reached, string why)
        {
            _step++;
            string id = Id(name);
            yield return FullSize();
            yield return Frames(2);
            bool ok;
            try { ok = reached(); }
            catch (Exception e) { ok = false; why = e.GetType().Name + ": " + e.Message; }
            yield return new WaitForEndOfFrame();
            Grab(Path.Combine(GamePaths.DataDir, "tour-" + id + ".png"), null);   // also when missed: the picture says why
            Note(id, ok, why, Numbers());
        }

        /// <summary>seconds of play as small frames, every `every`th frame of a fixed 30-a-second clock.</summary>
        IEnumerator Film(string name, float seconds, int every)
        {
            _step++;
            string dir = FilmDir(Id(name));
            int n = Mathf.CeilToInt(seconds * FilmFps), kept = 0;
            yield return FullSize();
            Time.captureFramerate = FilmFps;
            for (int f = 0; f < n; f++)
            {
                yield return new WaitForEndOfFrame();
                if (f % every == 0) Grab(null, Path.Combine(dir, "f" + (kept++).ToString("000") + ".jpg"));
            }
            Time.captureFramerate = 0;
            Debug.Log($"{LogTag} {Id(name)} film: {kept} frames");
        }

        /// <summary>The saved display settings may size the window again after boot: pictures are always W x H.</summary>
        static IEnumerator FullSize()
        {
            if (Screen.width == W && Screen.height == H) yield break;
            Screen.SetResolution(W, H, FullScreenMode.Windowed);
            yield return WaitFor(() => Screen.width == W && Screen.height == H, 3f);
            yield return Seconds(0.5f);   // the canvases lay their labels out again
        }

        static string FilmDir(string id)
        {
            string dir = Path.Combine(GamePaths.DataDir, "tour-" + id);
            Directory.CreateDirectory(dir);
            return dir;
        }

        /// <summary>The frame just drawn, as a full picture and / or a small one. Call after WaitForEndOfFrame.</summary>
        static void Grab(string png, string jpg)
        {
            Texture2D full = ScreenCapture.CaptureScreenshotAsTexture(), small = null;
            RenderTexture rt = null, old = RenderTexture.active;
            try
            {
                if (png != null) File.WriteAllBytes(png, full.EncodeToPNG());
                if (jpg == null) return;
                // The screenshot already holds screen colours but is not marked sRGB: an sRGB target brightened it a second time.
                rt = RenderTexture.GetTemporary(FilmW, FilmH, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                Graphics.Blit(full, rt);
                RenderTexture.active = rt;
                small = new Texture2D(FilmW, FilmH, TextureFormat.RGB24, false);
                small.ReadPixels(new Rect(0, 0, FilmW, FilmH), 0, 0);
                small.Apply();
                File.WriteAllBytes(jpg, small.EncodeToJPG(80));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"{LogTag} could not write {png ?? jpg}: {e.Message}");
            }
            finally
            {
                RenderTexture.active = old;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (small != null) Destroy(small);
                Destroy(full);
            }
        }

        /// <summary>The far end of the player's weapon, from his feet.</summary>
        static Vector3 Tip()
        {
            var views = Driver.GetComponent<ActorViews>();
            var anim = views != null ? views.AnimatorOf(0) : null;
            return anim != null ? anim.FarTipWorld - SimSpace.ToWorld(World.X[0], GroundHeight.At(World.Map, World.X[0], World.Z[0]), World.Z[0]) : Vector3.zero;
        }

        /// <summary>The match behind the picture, so a picture can be checked against the sim.</summary>
        static string Numbers()
        {
            if (World == null || World.ActorCount == 0) return "flow " + GameFlow.State;
            Vector3 tip = Tip();
            string load = DemoHooks.On(World) ? $", load {DemoHooks.CarryLoad(World, 0)}, corruption {DemoHooks.CorruptionNumber(World)}" : "";
            return $"flow {GameFlow.State}, tick {World.Tick}, {Me.Cls} health {F(Me.Hp)}/{F(Me.MaxHp)}{load}, weapon tip ({F(tip.x)}, {F(tip.y)}, {F(tip.z)}), screen {Screen.width}x{Screen.height}";
        }

        void Miss(string name, string why)
        {
            _step++;
            Note(Id(name), false, why, "");
        }

        void Note(string id, bool ok, string why, string numbers)
        {
            if (ok) _reached++; else _missed++;
            Debug.Log($"{LogTag} {id} {(ok ? "REACHED" : "NOT REACHED: " + why)} ({numbers})");
        }

        // ---------------------------------------------------------------- did the part's scene come about

        /// <summary>The part being filmed, how many of its scenes have been checked, and the parts whose scene did not come about.</summary>
        string _part;
        int _scenes;
        readonly List<string> _failedParts = new List<string>();

        /// <summary>One scene of the part being filmed, checked from the state it left: when it did not come about, one error line says why.</summary>
        void Scene(bool ok, string why)
        {
            _scenes++;
            if (!ok) PartFailed(_part ?? "unnamed", why);
        }

        /// <summary>After a part: a part with a postcondition (TourChecks.Scenes) whose scenes were not all checked ended before one of them.</summary>
        void PartDone(string part)
        {
            string why = TourChecks.Verdict(part, _scenes);
            if (why != null) PartFailed(part, why);
            _part = null;
        }

        /// <summary>A part whose scene did not come about: one error line with a fixed start, and the part is named in the summary at the end.</summary>
        void PartFailed(string part, string why)
        {
            if (!_failedParts.Contains(part)) _failedParts.Add(part);
            Debug.LogError(TourChecks.Line(part, why));
        }

        // ---------------------------------------------------------------- waiting

        static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        static IEnumerator Seconds(float s)
        {
            yield return new WaitForSecondsRealtime(s);
        }

        static IEnumerator WaitFor(Func<bool> ok, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                bool done;
                try { done = ok(); }
                catch (Exception) { done = false; }   // between two scenes nothing is there yet
                if (done) yield break;
                yield return null;
            }
        }

        static string Name(ClassId c) => c.ToString().ToLowerInvariant();
        static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
