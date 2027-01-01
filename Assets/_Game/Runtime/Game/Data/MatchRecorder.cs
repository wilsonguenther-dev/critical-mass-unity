using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Input;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Diagnostics;
using UnityEngine;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// The match record of a match that is played or filmed: the same lines a headless match writes (Sim/Diagnostics/MatchRecord), with the
    /// frame times and the checks that need the drawn game (MatchWatch). One file a match: FOLDER/match-01-Warrior.tsv. Guide:
    /// tools/data/README.md. Only when asked, and the folder must be there:
    /// <list type="bullet">
    /// <item>a built game started with <c>-matchRecord FOLDER</c>, played or filmed. Not the demo build: there the start is compiled out, so a
    /// packed demo never writes a record, whatever is on its start line (and a film made with the demo build has none).</item>
    /// <item>the Editor: menu Critical Mass / Dev / Match record, or a tool that sets <see cref="EditorKey"/> before it presses Play.</item>
    /// <item>a game played from the command line (<c>-hands FOLDER</c>, or its Editor key): the record lies beside that run's other files.</item>
    /// </list>
    /// Reads the World, never writes it; nothing is sent anywhere. Off, no object is made.
    /// </summary>
    [DefaultExecutionOrder(-31000)]   // it must know a new match before the match's first tick
    public sealed class MatchRecorder : MonoBehaviour
    {
        public const string Flag = "-matchRecord", HandsFlag = "-hands", LogTag = "[CM.MatchRecord]";
        /// <summary>SessionState keys in the Editor: the folder, empty for no record.</summary>
        public const string EditorKey = "cm.match.record", HandsEditorKey = "cm.hands.folder";
        public const double SlowMs = 33.4;

        sealed class ToFile : IPlayerSeatLogSink, IDisposable
        {
            readonly StreamWriter _w;
            public ToFile(string path) => _w = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read, 1 << 16), new UTF8Encoding(false)) { NewLine = "\n" };
            public void WriteLine(string line) => _w.WriteLine(line);
            public void Flush() => _w.Flush();
            public void Dispose() => _w.Dispose();
        }

        public static MatchRecorder Current { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
#if UNITY_EDITOR
            string folder = UnityEditor.SessionState.GetString(EditorKey, "");
            bool hands = folder.Length == 0;
            if (hands) folder = UnityEditor.SessionState.GetString(HandsEditorKey, "");
            if (folder.Length == 0 || !Directory.Exists(folder)) return;
            Begin(folder, hands);
#elif !CM_DEMO_BUILD
            string folder = FolderOf(Environment.GetCommandLineArgs(), Demo.DemoBuild.On, Directory.Exists, out bool hands, out string why);
            if (folder != null) Begin(Path.GetFullPath(folder), hands);
            else if (why != null) Debug.LogWarning($"{LogTag} {why}: no record");
#endif
        }

        /// <summary>The folder a start line asks for, or null (why: it asked and does not get it). Pure (tests).</summary>
        public static string FolderOf(string[] args, bool demoBuild, Func<string, bool> exists, out bool hands, out string why)
        {
            why = null;
            hands = false;
            if (demoBuild) return null;
            string folder = After(args, Flag);
            if (folder == null)
            {
                folder = After(args, HandsFlag);
                hands = folder != null;
                if (!hands || !exists(folder)) return null;
                return folder;
            }
            if (folder.Length == 0) why = Flag + " needs a folder";
            else if (!exists(folder)) why = Flag + ": that folder does not exist";
            hands = After(args, HandsFlag) != null;
            return why == null ? folder : null;
        }

        /// <summary>The word after a flag; empty when there is none; null without the flag.</summary>
        static string After(string[] args, string flag)
        {
            for (int i = 0; args != null && i < args.Length; i++)
            {
                if (!string.Equals((args[i] ?? "").Trim(), flag, StringComparison.OrdinalIgnoreCase)) continue;
                string next = i + 1 < args.Length ? args[i + 1] : null;
                return string.IsNullOrWhiteSpace(next) || next.StartsWith("-", StringComparison.Ordinal) ? "" : next;
            }
            return null;
        }

        /// <summary>Starts recording into a folder (Boot; PlayMode tests). framesElsewhere: the run already writes frame times without its own
        /// work in them (truth.jsonl of a run from the command line, match-frames.csv of a film), and match_report.py reads those.</summary>
        public static MatchRecorder Begin(string folder, bool framesElsewhere)
        {
            if (Current != null) Destroy(Current.gameObject);
            var go = new GameObject("CriticalMass Match Record") { hideFlags = HideFlags.DontSave };
            DontDestroyOnLoad(go);
            var r = go.AddComponent<MatchRecorder>();
            r._folder = folder;
            r._played = framesElsewhere ? "played" : DemoTourRuns ? "filmed" : "played";
            r._frames = !framesElsewhere && !DemoTourRuns;
            go.AddComponent<Late>().Owner = r;
            Current = r;
            return r;
        }

        static bool DemoTourRuns => AutoplayArgs.HasAutomationFlag(DemoTour.Flag);

        string _folder, _played;
        bool _frames, _hadTick, _skip = true;
        SimDriverBehaviour _driver;
        World _world;
        MatchRecord _record;
        ToFile _file;
        MatchWatch _watch;
        int _number, _epoch;
        float _nextFlush;
        readonly double[] _cost = new double[(int)FrameCost.Slot.Count];
        readonly List<KeyValuePair<string, double>> _parts = new List<KeyValuePair<string, double>>(), _was = new List<KeyValuePair<string, double>>();
        static readonly string[] SlotNames = Enum.GetNames(typeof(FrameCost.Slot));

        /// <summary>The file being written, or the last one (tests, the menu).</summary>
        public string CurrentFile { get; private set; }
        public MatchRecord Record => _record;

        void Update()
        {
            if (_driver == null)
            {
                Follow(null);
                SimDriverBehaviour d = FindAnyObjectByType<SimDriverBehaviour>();
                if (d != null && d.World != null) Follow(d);
            }
        }

        void Follow(SimDriverBehaviour d)
        {
            if (!ReferenceEquals(_driver, null)) _driver.Ticked -= OnTick;
            Close();
            _driver = d;
            if (d != null) d.Ticked += OnTick;
            if (d != null && !Backdrop) Open(d.World);
        }

        /// <summary>The world behind the menus is not a match.</summary>
        bool Backdrop => _driver != null && _driver.Request != null && _driver.Request.Backdrop;

        void Open(World w)
        {
            Close();
            _world = w;
            _epoch = w.Epoch;
            int me = LocalSeat.Actor;
            string cls = me >= 0 && me < w.ActorCount ? w.Actors[me].Cls.ToString() : "none";
            do CurrentFile = Path.Combine(_folder, "match-" + (++_number).ToString("00", CultureInfo.InvariantCulture) + "-" + cls + ".tsv");
            while (File.Exists(CurrentFile));   // an earlier run's record is never written over
            try { _file = new ToFile(CurrentFile); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"{LogTag} no record: {e.GetType().Name}");
                return;
            }
            _watch = new MatchWatch(_driver);
            _record = new MatchRecord(_file)
            {
                Source = _played, Build = BuildInfo.Label, Player = me, PlayedByHand = !_driver.HumanAutopilot && !_driver.IsReplay, Checks = new MatchChecks(),
            };
            _record.Begin(w);
            _skip = true;
            Debug.Log($"{LogTag} on: match {_number}");
        }

        void OnTick(World w)
        {
            if (Backdrop) return;
            if (w != _world || w.Epoch != _epoch) Open(w);
            _hadTick = true;
            _record?.Observe(w);
            if (w.Match.Phase == MatchPhase.Ended) Close();
        }

        void Close()
        {
            _watch?.Finish(_record);
            _record?.Finish();
            _file?.Dispose();
            _record = null;
            _file = null;
            _watch = null;
        }

        /// <summary>After everything else of the frame.</summary>
        void AfterFrame()
        {
            // unscaledDeltaTime is the length of the frame before this one, so it goes with the parts measured then.
            double ms = Time.unscaledDeltaTime * 1000.0;
            bool play = _record != null && _hadTick && (GameFlow.State == FlowState.Match || GameFlow.State == FlowState.Off) && !Menus.LoadingScreen.IsOpen
                && !(HumanInputSource.Latest != null && HumanInputSource.Latest.State.Paused);
            if (play && _frames && !_skip)
            {
                _record.Frame(ms);
                if (ms > SlowMs) _record.Slow(ms, _was);
            }
            _skip = !play;
            Parts();
            if (!play) return;
            _skip |= _watch.Look(_record);   // the look round the whole scene takes its time: that frame is not the game's
            if (Time.unscaledTime < _nextFlush) return;
            _nextFlush = Time.unscaledTime + 2f;
            _file.Flush();
        }

        /// <summary>What each part of the game took in this frame. The frame recorder clears the numbers every frame, nobody else does.</summary>
        void Parts()
        {
            _was.Clear();
            _was.AddRange(_parts);
            _parts.Clear();
            for (int i = 0; i < _cost.Length; i++)
            {
                double now = FrameCost.FrameMs[i], ms = FrameRecorder.Installed || now < _cost[i] ? now : now - _cost[i];
                _cost[i] = now;
                if (ms >= 0.5) _parts.Add(new KeyValuePair<string, double>(SlotNames[i], ms));
            }
        }

        void OnDestroy()
        {
            Follow(null);
            if (Current == this) Current = null;
        }

        void OnApplicationQuit() => Close();

        [DefaultExecutionOrder(31500)]
        sealed class Late : MonoBehaviour
        {
            public MatchRecorder Owner;
            void LateUpdate() => Owner.AfterFrame();
        }
    }
}
