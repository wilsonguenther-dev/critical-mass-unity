using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using CriticalMass.Runtime.Menus;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Video;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// <c>-hands FOLDER</c> (built players only; the folder must exist): another program plays the game through a keyboard, a mouse and a
    /// controller made for the run, and sees pictures of it. It writes FOLDER/cmd-000001.txt, cmd-000002.txt ... (HandsCommand); the game
    /// plays one, writes FOLDER/000001/ with the pictures and, last of all, answer.json, and then stands still until the next one.
    /// <list type="bullet">
    /// <item>Standing still is a main loop that does not go on: no frame, no tick, no sound, no work. PlayClock hides the pause from
    /// everything that reads the time.</item>
    /// <item>"live" plays its list and then lets the game run on with empty hands.</item>
    /// <item>"camera" draws frames in which nothing moves, with the lens somewhere else, and puts it back.</item>
    /// <item>answer.json holds the pictures, the time and, for a command that makes no sense, the reason. Everything else goes to
    /// FOLDER/truth.jsonl (HandsTruth), which is for afterwards.</item>
    /// </list>
    /// Guide: tools/hands/README.md. Off, it costs nothing: no object is made.
    /// </summary>
    [DefaultExecutionOrder(31000)]   // after every camera script: the free camera has the last word
    public sealed class PlayerHands : MonoBehaviour
    {
        public const string Flag = "-hands", LogTag = "[CM.Hands]";
        /// <summary>The run starts with this much play by itself: the program loads and the first page comes up.</summary>
        public const double FirstSeconds = 5;
        /// <summary>Nobody has sent a command for this long: the run ends itself.</summary>
        public const double GiveUpSeconds = 3 * 3600;
        const int SettleFrames = 4, BackFrames = 3;

        public static PlayerHands Current { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
#if UNITY_EDITOR
            string asked = UnityEditor.SessionState.GetString(EditorKey, "");   // tools/hands/play.py sets it before it presses Play
            if (asked.Length == 0 || !Directory.Exists(asked)) return;
            Flow.GameFlow.ForceEnabled = true;   // from the title page, as the built game starts
            Demo.DemoBuild.On = true;            // the demo's own menus; an ordinary Play resets it
            CriticalMass.Sim.Bots.MatchTick.Tap = null;   // a test match is nobody's replay
            Begin(asked);
            return;
#else
            if (Application.isBatchMode) return;
            string folder = FolderOf(Environment.GetCommandLineArgs(), Directory.Exists, out string why);
            if (folder != null) Begin(Path.GetFullPath(folder));
            else if (why != null) Debug.LogWarning($"{LogTag} {why}: a person plays as always");
#endif
        }

        /// <summary>In the Unity Editor: the run's folder, kept for the session (SessionState), empty for ordinary Play.</summary>
        public const string EditorKey = "cm.hands.folder";

        /// <summary>In the Editor the main loop must not stand still, or nobody could look around in it: still frames go on instead, slowly.</summary>
        static bool Soft => Application.isEditor;

        /// <summary>The folder after -hands, or null: no flag, no folder after it, or one that does not exist (why). Pure (tests).</summary>
        public static string FolderOf(string[] args, Func<string, bool> exists, out string why)
        {
            why = null;
            for (int i = 0; args != null && i < args.Length; i++)
            {
                if (!string.Equals((args[i] ?? "").Trim(), Flag, StringComparison.OrdinalIgnoreCase)) continue;
                string next = i + 1 < args.Length ? args[i + 1] : null;
                if (string.IsNullOrWhiteSpace(next) || next.StartsWith("-", StringComparison.Ordinal)) why = Flag + " needs a folder";
                else if (!exists(next)) why = Flag + ": that folder does not exist";
                else return next;
                return null;
            }
            return null;
        }

        /// <summary>Starts a run on a folder (Boot; PlayMode tests call it themselves).</summary>
        public static PlayerHands Begin(string folder, double firstSeconds = FirstSeconds)
        {
            Application.runInBackground = true;
            PlayClock.TurnOn();
            var go = new GameObject("CriticalMass Hands");
            DontDestroyOnLoad(go);
            var h = go.AddComponent<PlayerHands>();
            h._folder = folder;
            h._command = HandsCommand.Wait(firstSeconds);
            h._truth = new HandsTruth(Path.Combine(folder, "truth.jsonl"));
            h._meter = new HandsMeter(h._truth);
            h._truth.Note("start", PlayClock.Now, "build", HandsTruth.Quote(BuildInfo.Label), "window", HandsTruth.Quote(Screen.width + "x" + Screen.height));
            Debug.Log($"{LogTag} on: commands from {folder}");
            return h;
        }

        string _folder;
        HandsCommand _command;
        HandsDevices _hands;
        HandsEyes _eyes;
        HandsTruth _truth;
        HandsMeter _meter;
        int _step;                    // the command being played, or the last one played
        bool _playing = true, _afterStop, _quitting;
        int _piece;
        double _inPiece, _played, _nextShot;
        readonly List<(string File, double At)> _pictures = new List<(string, double)>();

        /// <summary>Standing still between two commands (tests).</summary>
        public bool Standing { get; private set; }
        public int StepsDone { get; private set; }

        IEnumerator Start()
        {
            Current = this;
            _hands = new HandsDevices();
            _eyes = new HandsEyes();
            BeginStep(0, _command);
            var drawn = new WaitForEndOfFrame();
            while (!_quitting)
            {
                yield return drawn;
#if UNITY_EDITOR
                if (UnityEditor.ShaderUtil.anythingCompiling)   // the Editor makes shaders at their first use: no picture of that
                {
                    double dt = PlayClock.Dt;
                    _played += _playing ? dt : 0;
                    _inPiece += _playing ? dt : 0;
                    PlayClock.FrameDone();
                    PlayClock.Freeze();
                    while (UnityEditor.ShaderUtil.anythingCompiling && !_quitting) yield return drawn;
                    PlayClock.Thaw();
                    PlayClock.Resume();
                    _afterStop = true;
                    continue;
                }
#endif
                bool stop = false;
                try { stop = Played(); }
                catch (Exception e) { Debug.LogException(e); _truth.Note("fault", PlayClock.Now, "what", HandsTruth.Quote(e.Message)); stop = true; if (_playing) Answer("the run had a fault: " + e.Message); }
                while (stop && !_quitting)
                {
                    StandStill();
                    if (Soft)
                    {
                        PlayClock.Freeze();
                        while (!File.Exists(CommandFile(_step + 1)) && !_quitting) { yield return drawn; Thread.Sleep(25); }
                        if (_quitting) break;
                    }
                    HandsCommand next = Wait();
                    if (next == null) break;
                    if (next.Problem != null) { BeginAnswer(next); Answer(next.Problem); continue; }
                    if (next.What == HandsCommand.Kind.End) { BeginAnswer(next); Answer(null); Quit(); break; }
                    if (next.What == HandsCommand.Kind.Look || next.What == HandsCommand.Kind.Camera) { yield return Frozen(next); continue; }
                    BeginStep(_step + 1, next);
                    GoOn();
                    break;
                }
            }
        }

        // ---------------------------------------------------------------- playing

        void BeginStep(int step, HandsCommand c)
        {
            _step = step;
            _command = c;
            _playing = true;
            _piece = 0;
            _inPiece = _played = 0;
            _nextShot = c.Shots > 0 ? 1 / c.Shots : double.PositiveInfinity;
            _pictures.Clear();
            Directory.CreateDirectory(StepDir(step));
            _truth.Note("command", PlayClock.Now, "step", step.ToString(CultureInfo.InvariantCulture), "what", HandsTruth.Quote(c.What.ToString()), "words", HandsTruth.Quote(c.Words));
            _hands.Begin(c.Pieces[0]);
            _hands.Feed(0, HeldTime.Step, c.Wide);
        }

        /// <summary>A frame was played and drawn. True: stand still now.</summary>
        bool Played()
        {
            PlayClock.FrameDone();
            double dt = PlayClock.Dt, t = PlayClock.Now;
            _truth.Frame(t, dt * 1000, _afterStop);
            _meter.Frame(t, _afterStop);
            _afterStop = false;
            if (!_playing)   // running on after a live list: is there a new command?
            {
                if (!File.Exists(CommandFile(_step + 1))) return false;
                HandsCommand c = Read(_step + 1);
                if (c.Problem != null || (c.What != HandsCommand.Kind.Step && c.What != HandsCommand.Kind.Live)) return true;
                BeginStep(_step + 1, c);
                return false;
            }
            _played += dt;
            _inPiece += dt;
            bool last = false;
            if (_inPiece >= _command.Pieces[_piece].Seconds - dt * 0.5)
            {
                // What a frame was too long or too short goes to the next piece, but a hitch does not swallow it.
                _inPiece = Math.Max(-dt, Math.Min(dt, _inPiece - _command.Pieces[_piece].Seconds));
                if (++_piece >= _command.Pieces.Count) last = true;
                else _hands.Begin(_command.Pieces[_piece]);
            }
            if (last || _played >= _nextShot - dt * 0.5)
            {
                Shoot(_played);
                while (_nextShot <= _played + dt * 0.5) _nextShot += 1 / _command.Shots;
            }
            if (!last)
            {
                _hands.Feed(Math.Max(0, _inPiece), dt, _command.Wide);
                return false;
            }
            _playing = false;
            bool live = _command.What == HandsCommand.Kind.Live;
            if (live) _hands.Release();
            else StandStill();
            Answer(null);
            return !live;
        }

        void Shoot(double at)
        {
            string file = string.Format(CultureInfo.InvariantCulture, "p{0:00}-{1:0.00}s.jpg", _pictures.Count + 1, at);
            _eyes.Take(Path.Combine(StepDir(_step), file), _command.Wide, Arrow());
            _pictures.Add((file, at));
            _truth.Note("picture", PlayClock.Now, "step", _step.ToString(CultureInfo.InvariantCulture), "file", HandsTruth.Quote(file));
        }

        /// <summary>The cursor a person would see now: none while the view turns with the mouse or the game hides it.</summary>
        Vector2? Arrow() => Cursor.lockState == CursorLockMode.Locked || !Cursor.visible ? (Vector2?)null : _hands.Cursor;

        // ---------------------------------------------------------------- standing still

        readonly List<AudioSource> _sounds = new List<AudioSource>();
        readonly List<VideoPlayer> _films = new List<VideoPlayer>();

        void StandStill()
        {
            if (Standing) return;
            Standing = true;
            AudioListener.pause = true;
            foreach (AudioSource s in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                if (s.ignoreListenerPause && s.isPlaying) { s.Pause(); _sounds.Add(s); }
            foreach (VideoPlayer v in FindObjectsByType<VideoPlayer>(FindObjectsSortMode.None))
                if (v.isPlaying) { v.Pause(); _films.Add(v); }
            PlayClock.Stop();
            _meter.Audit(PlayClock.Now, _step);
        }

        void GoOn()
        {
            Standing = false;
            foreach (AudioSource s in _sounds) if (s != null) s.UnPause();
            foreach (VideoPlayer v in _films) if (v != null) v.Play();
            _sounds.Clear();
            _films.Clear();
            AudioListener.pause = false;
            _afterStop = true;
            PlayClock.Thaw();
            PlayClock.Resume();
        }

        /// <summary>The main loop waits here. Null: the run is over (nobody came).</summary>
        HandsCommand Wait()
        {
            StandStill();
            _truth.Flush();
            string file = CommandFile(_step + 1);
            using (SessionKeeper.LongWork("waiting for the next command"))
            {
                var waited = System.Diagnostics.Stopwatch.StartNew();
                while (!File.Exists(file))
                {
                    if (waited.Elapsed.TotalSeconds > GiveUpSeconds)
                    {
                        Debug.Log($"{LogTag} no command for {GiveUpSeconds / 3600:0} hours");
                        Quit();
                        return null;
                    }
                    Thread.Sleep(10);
                }
            }
            return Read(_step + 1);
        }

        string CommandFile(int step) => Path.Combine(_folder, "cmd-" + step.ToString("000000", CultureInfo.InvariantCulture) + ".txt");
        string StepDir(int step) => Path.Combine(_folder, step.ToString("000000", CultureInfo.InvariantCulture));

        HandsCommand Read(int step)
        {
            try { return HandsCommand.Parse(File.ReadAllText(CommandFile(step))); }
            catch (IOException e) { return new HandsCommand { Problem = "the command could not be read: " + e.Message }; }
        }

        // ---------------------------------------------------------------- the answer

        void BeginAnswer(HandsCommand c)
        {
            _step++;
            _command = c;
            _pictures.Clear();
            _played = 0;
            Directory.CreateDirectory(StepDir(_step));
            _truth.Note("command", PlayClock.Now, "step", _step.ToString(CultureInfo.InvariantCulture), "what", HandsTruth.Quote(c.What.ToString()), "words", HandsTruth.Quote(c.Words), "problem", HandsTruth.Quote(c.Problem));
        }

        void Answer(string problem)
        {
            int lost = _eyes.Settle();
            if (lost > 0 && problem == null) problem = lost + " picture(s) could not be written";
            var b = new StringBuilder("{\"step\":").Append(_step).Append(",\"time\":").Append(PlayClock.Now.ToString("0.###", CultureInfo.InvariantCulture))
                .Append(",\"played\":").Append(_played.ToString("0.###", CultureInfo.InvariantCulture)).Append(",\"stands_still\":").Append(Standing ? "true" : "false").Append(",\"pictures\":[");
            for (int i = 0; i < _pictures.Count; i++)
                b.Append(i > 0 ? "," : "").Append("{\"file\":").Append(HandsTruth.Quote(_pictures[i].File)).Append(",\"at\":").Append(_pictures[i].At.ToString("0.###", CultureInfo.InvariantCulture)).Append('}');
            b.Append(']');
            if (problem != null) b.Append(",\"problem\":").Append(HandsTruth.Quote(problem));
            string file = Path.Combine(StepDir(_step), "answer.json");
            File.WriteAllText(file + ".part", b.Append("}\n").ToString());
            if (File.Exists(file)) File.Delete(file);
            File.Move(file + ".part", file);   // whole or not there at all
            _truth.Flush();
            _playing = false;
            StepsDone++;
        }

        void Quit()
        {
            if (_quitting) return;
            _quitting = true;
            int code = AutoplayArgs.ExceptionCount > 0 ? AutoplayArgs.ExitExceptions : AutoplayArgs.ExitClean;
            _truth.Note("end", PlayClock.Now, "exceptions", AutoplayArgs.ExceptionCount.ToString(CultureInfo.InvariantCulture), "errors", AutoplayArgs.ErrorCount.ToString(CultureInfo.InvariantCulture));
            _truth.Flush();
            Debug.Log($"{LogTag} end after {_step} commands, exceptions={AutoplayArgs.ExceptionCount} errors={AutoplayArgs.ErrorCount} exit={code}");
            if (!Application.isEditor) Application.Quit(code);
        }

        void OnApplicationQuit()
        {
            // QUIT in the game's own menu: the program hears it instead of waiting.
            if (_quitting || !_playing || _truth == null) return;
            _quitting = true;
            try { Answer("the game was closed"); }
            catch (Exception e) { Debug.LogWarning($"{LogTag} {e.Message}"); }
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            if (Standing) GoOn();
            RenderPipelineManager.beginContextRendering -= OnDraw;
            _hands?.Dispose();
            _eyes?.Dispose();
            _meter?.Dispose();
            _truth?.Dispose();
            _hands = null;
            _truth = null;
            PlayClock.FrameDone();
            PlayClock.TurnOff();
        }

        // ---------------------------------------------------------------- frames in which nothing moves

        UnityEngine.Camera _lens;
        Vector3 _eye, _lookAt;
        float _fov;

        /// <summary>"look" and "camera": draws still frames, takes the pictures, and leaves everything as it was.</summary>
        IEnumerator Frozen(HandsCommand c)
        {
            BeginAnswer(c);
            int tick = _truth.Tick;
            string problem = null;
            PlayClock.Freeze();
            var drawn = new WaitForEndOfFrame();
            if (c.What == HandsCommand.Kind.Look)
            {
                yield return drawn;
                Shoot(0);
            }
            else
            {
                _lens = UnityEngine.Camera.main;
                Vector3 at = default;
                if (_lens == null) problem = "there is no camera on this page";
                else if (!Target(c.View, out at)) problem = "there is nobody like that to look at now";
                if (problem != null) _lens = null;
                else
                {
                    Transform body = _lens.transform;
                    Vector3 place = body.position;
                    Quaternion turn = body.rotation;
                    float fov = _lens.fieldOfView;
                    var hidden = new List<Canvas>();
                    foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                        if (canvas.isRootCanvas && canvas.enabled && canvas.renderMode != RenderMode.WorldSpace) { canvas.enabled = false; hidden.Add(canvas); }
                    RenderPipelineManager.beginContextRendering += OnDraw;
                    for (int i = 0; i < c.View.Turn; i++)
                    {
                        _eye = EyeOf(c.View, at, i);
                        _lookAt = at;
                        _fov = c.View.Fov;
                        for (int f = 0; f < SettleFrames; f++) yield return drawn;   // culling, detail levels and grass follow the lens
                        _meter.Still(PlayClock.Now, _step);
                        Shoot(i);
                        _meter.Audit(PlayClock.Now, _step);
                    }
                    RenderPipelineManager.beginContextRendering -= OnDraw;
                    UnityEngine.Camera lens = _lens;
                    _lens = null;
                    foreach (Canvas canvas in hidden) if (canvas != null) canvas.enabled = true;
                    if (lens != null)
                    {
                        body.SetPositionAndRotation(place, turn);
                        lens.fieldOfView = fov;
                    }
                    for (int f = 0; f < BackFrames; f++) yield return drawn;
                    if (lens != null)
                        _truth.Note("camera back", PlayClock.Now, "off", Vector3.Distance(body.position, place).ToString("0.####", CultureInfo.InvariantCulture),
                            "turned", Quaternion.Angle(body.rotation, turn).ToString("0.####", CultureInfo.InvariantCulture));
                }
            }
            if (!Soft) { PlayClock.Thaw(); PlayClock.Stop(); }
            if (_truth.Tick != tick) _truth.Note("fault", PlayClock.Now, "what", HandsTruth.Quote("the match moved while it was frozen, from tick " + tick));
            Answer(problem);
        }

        void LateUpdate() => Aim();

        void OnDraw(ScriptableRenderContext context, List<UnityEngine.Camera> cameras) => Aim();

        void Aim()
        {
            if (_lens == null) return;
            Vector3 to = _lookAt - _eye;
            _lens.transform.SetPositionAndRotation(_eye, to.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(to, Mathf.Abs(to.normalized.y) > 0.999f ? Vector3.forward : Vector3.up) : Quaternion.identity);
            _lens.fieldOfView = _fov;
        }

        /// <summary>Map numbers (x, height, z) as an engine offset: the map counts z the other way.</summary>
        static Vector3 Offset(Vector3 map) => new Vector3(map.x, map.y, -map.z);

        /// <summary>Where the lens stands for picture i of a view on a target. Pure (tests).</summary>
        public static Vector3 EyeOf(HandsView v, Vector3 at, int i)
        {
            if (v.Turn > 1)
            {
                float a = Mathf.PI * 2f * i / v.Turn;
                return at + new Vector3(Mathf.Cos(a) * v.Radius, v.Height, Mathf.Sin(a) * v.Radius);
            }
            return v.Eye.HasValue ? Offset(v.Eye.Value) : at + Offset(v.From);
        }

        bool Target(HandsView v, out Vector3 at)
        {
            var w = _truth.World;
            at = Offset(v.At);
            if (v.Target == "point")
            {
                if (w != null) at.y += (float)GroundHeight.At(w.Map, v.At.x, v.At.z);
                return true;
            }
            if (w == null) return false;
            switch (v.Target)
            {
                case "hill": at = SimSpace.ToWorld(w.Map.Hill.X, GroundHeight.At(w.Map, w.Map.Hill.X, w.Map.Hill.Z) + 1, w.Map.Hill.Z); return true;
                case "kaiju":
                    if (w.Kaiju == null) return false;
                    at = SimSpace.ToWorld(w.Kaiju.X, GroundHeight.At(w.Map, w.Kaiju.X, w.Kaiju.Z) + 1.5, w.Kaiju.Z);
                    return true;
                case "fighter": return _truth.TryPlace(v.Fighter, out at);
                default: return _truth.TryPlace(LocalSeat.Actor, out at);
            }
        }
    }
}
