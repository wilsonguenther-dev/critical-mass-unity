using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -proofTour (player build, automation only): the demo's tests 1 to 12, each done as a player does it. A mouse made for the run moves to
    /// the button on the screen and clicks it, a keyboard made for the run presses the keys; no test calls the rule it is about. The match is
    /// read only to measure what came of it. What the run does set by itself is said in the row: in test 5 it takes health away from fighters nobody has hit yet.
    /// <list type="bullet">
    /// <item>results.tsv: test, what, result, measured. PASS and FAIL come from numbers; LOOK = only an eye can judge the picture.</item>
    /// <item>test-01.png to test-12.png: the picture or sheet of pictures of each.</item>
    /// </list>
    /// <c>-proofReach host:port,host:port</c>: first the game's own process tries to open these; test 1 passes only when it can reach none (tools/windows-proof).
    /// The clock is a fixed 30 frames a second of play, however slow the machine draws. Exit code 0, or 3 when an exception was logged.
    /// </summary>
    public sealed partial class DemoTour
    {
        public const string ProofFlag = "-prooftour", ReachFlag = "-proofreach";
        const float ProofRunLimit = 2160f, OneTestLimit = 420f;
        const int ProofTests = 12;

        bool _proof;
        int _clicks;
        readonly List<string[]> _table = new List<string[]>();
        Task<string> _reach;

        IEnumerator Proof()
        {
            string where = Word(ReachFlag);
            _reach = where == null ? null : Task.Run(() => Reached(where));
            var steps = new (string Test, Func<IEnumerator> Play)[]
            {
                ("1", ProofStart), ("6", ProofNumbers), ("3", ProofEnemies), ("4", ProofFreeze), ("5", ProofHealth), ("8", ProofRestart),
                ("2", ProofClasses), ("7", ProofSlower), ("9", ProofThrow), ("12", ProofYoung), ("10", ProofSwings), ("11", ProofMenus),
            };
            foreach ((string test, Func<IEnumerator> play) in steps)
            {
                if (test != "1")
                {
                    if (!InSandbox()) { Row(test, "", false, "there was no match to play it in"); continue; }
                    yield return Guarded(test + " (getting ready)", Ready());
                }
                yield return Guarded(test, play());
            }
        }

        // ---------------------------------------------------------------- the table

        void Row(string test, string what, bool ok, string fact) => Row(test, what, ok ? "PASS" : "FAIL", fact);

        void Row(string test, string what, string result, string fact)
        {
            string clean(string s) => (s ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');
            _table.Add(new[] { test, clean(what), result, clean(fact) });
            if (result == "FAIL") _missed++; else _reached++;
            Debug.Log($"[CM.Proof] {test} {result} {what}: {fact}");
            WriteRows();   // whatever ends the run, the rows so far are on the disk
        }

        void WriteRows()
        {
            try { File.WriteAllLines(Path.Combine(GamePaths.DataDir, "results.tsv"), _table.Select(r => string.Join("\t", r)), new UTF8Encoding(false)); }
            catch (IOException e) { Debug.LogWarning("[CM.Proof] results.tsv: " + e.Message); }
        }

        /// <summary>The end of the run: a test without a row was not played, and that is a FAIL.</summary>
        void CloseProof()
        {
            for (int t = 1; t <= ProofTests; t++)
                if (_table.All(r => r[0] != t.ToString())) Row(t.ToString(), "", false, "its turn never came");
        }

        /// <summary>Plays one test to its end, its first exception or its time limit; the next one comes in any case.</summary>
        IEnumerator Guarded(string test, IEnumerator body)
        {
            var deep = new Stack<IEnumerator>();
            deep.Push(body);
            float end = Time.realtimeSinceStartup + OneTestLimit;
            while (deep.Count > 0)
            {
                object now = null;
                bool more = false;
                string broke = Time.realtimeSinceStartup > end ? $"it took longer than {OneTestLimit} s" : null;
                if (broke == null)
                    try
                    {
                        more = deep.Peek().MoveNext();
                        if (more) now = deep.Peek().Current;
                    }
                    catch (Exception e)
                    {
                        broke = e.GetType().Name + ": " + e.Message;
                        Debug.LogException(e);
                    }
                if (broke != null)
                {
                    Row(test, "", false, "the test broke off: " + broke);
                    Grab(Path.Combine(GamePaths.DataDir, "broke-off-" + test.Split(' ')[0] + ".png"), null);
                    break;
                }
                if (!more) deep.Pop();
                else if (now is IEnumerator inner && !(now is CustomYieldInstruction)) deep.Push(inner);
                else yield return now;
            }
            LetGo();
        }

        void LetGo()
        {
            foreach (Key k in _down.ToArray()) Hold(k, false);
            if (_left) Mouse(false);
        }

        /// <summary>Between two tests: nothing held, no menu open, the board away, everybody awake, the player on his feet.</summary>
        IEnumerator Ready()
        {
            LetGo();
            Time.captureFramerate = FilmFps;
            for (int i = 0; i < 4 && (ClassSelect.SetupOpen || (Pause != null && Pause.IsOpen)); i++) yield return Press(Key.Escape, 8);
            yield return Board(false);
            if (DemoHooks.BotsFrozen(World)) yield return Press(Key.F2);
            if (World.Match.Hatched || World.Match.Time > OldMatch)
            {
                // the egg hatches after four minutes, and then the big kaiju comes for whoever is there: a fresh match, by the button on the demo controls
                SimDriverBehaviour was = Driver;
                yield return Board(true);
                yield return Click(BoardKey("match.restart", PauseMenu.DemoRestart));
                Time.captureFramerate = 0;
                yield return WaitFor(() => Driver != null && Driver != was && InSandbox() && World.Match.Time > 0.3, 120f);
                Time.captureFramerate = FilmFps;
                Debug.Log("[CM.Proof] a fresh match for the next test");
            }
            yield return Play(20, () => Me.Alive);
        }

        const double OldMatch = 130;

        /// <summary>CLEAR THE MATCH BOTS on the demo controls, when they are not away already.</summary>
        IEnumerator ClearBots()
        {
            yield return Board(true);
            if (!DemoHooks.OtherBotsCleared(World)) yield return BoardClick("roster.others", "CLEAR");
        }

        // ---------------------------------------------------------------- hands

        IEnumerator Press(Key k, int after = 4)
        {
            Hold(k, true);
            yield return Frames(2);
            Hold(k, false);
            yield return Frames(after);
        }

        static Vector2 OnTheScreen(Component c)
        {
            var r = (RectTransform)c.transform;
            Canvas canvas = r.GetComponentInParent<Canvas>().rootCanvas;
            return RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, r.TransformPoint(r.rect.center));
        }

        void PointAt(Component c)
        {
            Vector2 to = OnTheScreen(c), by = to - _cursor;
            _cursor = to;
            SendMouse(by);
        }

        /// <summary>
        /// The cursor goes to the button and stays two frames, once the button is where it is drawn. A hit kicks the camera for
        /// 0.18 s and the pages hang 0.36 u before it: CameraShakeReset puts the camera back before the clicks are read, the page
        /// follows only with the next picture, so until the kick is over a button is measured (and clicked) hundreds of pixels
        /// beside its picture. Waited for, and said in the log.
        /// </summary>
        IEnumerator PointStill(Component c)
        {
            int beside = 0, there = 0;
            float most = 0f;
            for (int i = 0; i < 90 && there < 2; i++)
            {
                yield return new WaitForEndOfFrame();
                if (c == null) throw new InvalidOperationException("the button to click went away");
                Vector2 drawn = OnTheScreen(c);   // page and camera of one picture
                yield return null;
                if (c == null) throw new InvalidOperationException("the button to click went away");
                float off = Vector2.Distance(drawn, OnTheScreen(c));   // as a click of this frame finds it
                if (off > 2f) { beside++; most = Mathf.Max(most, off); there = 0; continue; }
                if (Vector2.Distance(drawn, _cursor) <= 2f) there++;
                else { PointAt(c); there = 0; }
            }
            if (beside > 0) Debug.Log($"[CM.Proof] note: {c.name} could not be clicked where it is drawn for {beside} frames (up to {F(most)} pixels beside it)");
        }

        /// <summary>The cursor goes to the middle of the button and the left button goes down and up there. Counted.</summary>
        IEnumerator Click(Component c, Func<bool> holdUntil = null, float atMost = 60f)
        {
            if (c == null || !c.gameObject.activeInHierarchy) throw new InvalidOperationException("the button to click is not on the screen" + (c != null ? ": " + c.name : ""));
            yield return PointStill(c);
            if (_cursor.x < 0 || _cursor.y < 0 || _cursor.x > Screen.width || _cursor.y > Screen.height) throw new InvalidOperationException($"{c.name} lies outside the window at {_cursor}");
            _clicks++;
            Mouse(true);
            yield return null;
            float end = Time.realtimeSinceStartup + atMost;
            while (holdUntil != null && !holdUntil() && Time.realtimeSinceStartup < end) yield return null;
            Mouse(false);
            yield return Frames(4);
        }

        /// <summary>F1 until the demo controls are open, or closed.</summary>
        IEnumerator Board(bool open)
        {
            for (int i = 0; i < 3 && DemoPanel.IsOpen != open; i++) yield return Press(Key.F1, 6);
            if (DemoPanel.IsOpen != open) throw new InvalidOperationException("F1 did not " + (open ? "open" : "close") + " the demo controls");
        }

        /// <summary>The button of this row of the demo controls whose words begin like this, as it is drawn.</summary>
        static DemoPanelKey BoardKey(string row, string label)
        {
            var c = new DemoPanelContext { World = World, Driver = Driver };
            DemoPanelRow r = DemoPanelRows.All.FirstOrDefault(x => x.Id == row);
            DemoPanelButton b = r?.Buttons.FirstOrDefault(x => !x.Reading && x.Label(c).StartsWith(label, StringComparison.OrdinalIgnoreCase));
            DemoPanelView view = Driver.GetComponent<DemoPanelView>();
            DemoPanelKey k = b == null || view == null ? null : view.Keys.FirstOrDefault(x => x.Button == b);
            if (k == null) throw new InvalidOperationException($"the demo controls have no button {label} in {row}");
            return k;
        }

        /// <summary>A click on a button of the demo controls, which stand open.</summary>
        IEnumerator BoardClick(string row, string label, Func<bool> holdUntil = null)
        {
            yield return Board(true);
            DemoPanelKey k = BoardKey(row, label);
            if (k.Usable) yield return Click(k, holdUntil);
            yield return Play(0.2);
        }

        /// <summary>So many seconds of the match, or until this holds. Not longer than twenty times that on the wall, in case the match stands.</summary>
        static IEnumerator Play(double matchSeconds, Func<bool> ok = null)
        {
            int end = World.Tick + (int)Math.Ceiling(matchSeconds * World.Config.SimHz);
            float wall = Time.realtimeSinceStartup + (float)matchSeconds * 20f + 5f;
            while (InSandbox() && World.Tick < end && Time.realtimeSinceStartup < wall && (ok == null || !ok())) yield return null;
        }

        // ---------------------------------------------------------------- measuring

        /// <summary>Every text with this name that is drawn now: what a player can read.</summary>
        static List<string> Signs(string name) => FindObjectsByType<Text>(FindObjectsSortMode.None)
            .Where(t => t.name == name && t.isActiveAndEnabled && t.color.a > 0.1f && t.canvas != null && t.canvas.isActiveAndEnabled && t.text.Trim().Length > 0).Select(t => t.text).ToList();

        static string Sign(string name) => string.Join(" / ", Signs(name));
        static bool Reads(string name, string words) => Signs(name).Any(s => s.Contains(words));

        /// <summary>The player's box on the match screen: how much he carries, and a word when it slows him.</summary>
        static string LoadSign() => (Sign("Load") + " " + Sign("Pace")).Trim();

        static bool LoadSignRight()
        {
            int load = DemoHooks.CarryLoad(World, 0);
            return load == 0 ? Signs("Load").Count == 0 : Signs("Load").Contains(load.ToString()) && Sign("Pace") == DemoHudWords.Pace(DemoHooks.CarrySpeed(World, 0));
        }

        /// <summary>The line on the demo controls that says the speed in percent.</summary>
        static string SpeedLine() => FindObjectsByType<Text>(FindObjectsSortMode.None)
            .Where(t => t.isActiveAndEnabled && t.canvas != null && t.canvas.isActiveAndEnabled && t.text.StartsWith("Speed now", StringComparison.Ordinal)).Select(t => t.text).FirstOrDefault() ?? "";

        float _pace;

        /// <summary>Holds this key for a second and a half of play. _pace = the speed he walks at once he is going (the upper fifth of all frames), in units a second.</summary>
        IEnumerator Pace(Key k)
        {
            var speeds = new List<double>();
            Hold(k, true);
            int start = World.Tick, tick = World.Tick;
            double x = World.X[0], z = World.Z[0];
            while (InSandbox() && World.Tick < start + 1.5 * World.Config.SimHz)
            {
                yield return null;
                if (World.Tick == tick) continue;
                double dx = World.X[0] - x, dz = World.Z[0] - z;
                speeds.Add(Math.Sqrt(dx * dx + dz * dz) * World.Config.SimHz / (World.Tick - tick));
                (tick, x, z) = (World.Tick, World.X[0], World.Z[0]);
            }
            Hold(k, false);
            speeds.Sort();
            _pace = speeds.Count == 0 ? 0f : (float)speeds[(int)(speeds.Count * 0.8)];
            yield return Play(0.3);
        }

        readonly List<Texture2D> _cells = new List<Texture2D>();

        /// <summary>The frame just drawn, smaller, for a sheet. around: only this much of it, round a point of the screen.</summary>
        IEnumerator Keep(int w, int h, Func<Vector2> around = null, int side = 300)
        {
            yield return new WaitForEndOfFrame();
            _cells.Add(Small(w, h, around != null ? around() : (Vector2?)null, side));
        }

        static Texture2D Small(int w, int h, Vector2? around, int side)
        {
            Texture2D full = ScreenCapture.CaptureScreenshotAsTexture();
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear), old = RenderTexture.active;
            try
            {
                if (around.HasValue)
                {
                    float sx = Mathf.Min(1f, side / (float)full.width), sy = Mathf.Min(1f, side / (float)full.height);
                    var at = new Vector2(Mathf.Clamp(around.Value.x / full.width - sx / 2f, 0f, 1f - sx), Mathf.Clamp(around.Value.y / full.height - sy / 2f, 0f, 1f - sy));
                    Graphics.Blit(full, rt, new Vector2(sx, sy), at);
                }
                else Graphics.Blit(full, rt);
                RenderTexture.active = rt;
                var small = new Texture2D(w, h, TextureFormat.RGB24, false);
                small.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                small.Apply();
                return small;
            }
            finally
            {
                RenderTexture.active = old;
                RenderTexture.ReleaseTemporary(rt);
                Destroy(full);
            }
        }

        /// <summary>The kept pictures side by side, in reading order, as the picture of this test.</summary>
        void Sheet(int test, int columns)
        {
            if (_cells.Count == 0) return;
            const int Gap = 6;
            int w = _cells[0].width, h = _cells[0].height, rows = (_cells.Count + columns - 1) / columns;
            var all = new Texture2D(columns * (w + Gap) - Gap, rows * (h + Gap) - Gap, TextureFormat.RGB24, false);
            all.SetPixels32(new Color32[all.width * all.height]);
            for (int i = 0; i < _cells.Count; i++)
                all.SetPixels32(i % columns * (w + Gap), (rows - 1 - i / columns) * (h + Gap), w, h, _cells[i].GetPixels32());
            File.WriteAllBytes(Picture(test), all.EncodeToPNG());
            Destroy(all);
            foreach (Texture2D t in _cells) Destroy(t);
            _cells.Clear();
        }

        static string Picture(int test) => Path.Combine(GamePaths.DataDir, "test-" + test.ToString("00") + ".png");

        // ---------------------------------------------------------------- 1: a solo match from the main menu, offline

        /// <summary>Null when none of these places could be reached, and then why goes to the second word.</summary>
        static string Reached(string places)
        {
            var said = new List<string>();
            foreach (string place in places.Split(','))
            {
                string[] p = place.Trim().Split(':');
                try
                {
                    using (var c = new TcpClient())
                    {
                        if (c.ConnectAsync(p[0], int.Parse(p[1])).Wait(8000) && c.Connected) return "REACHED " + place;
                        said.Add(place + " gave no answer");
                    }
                }
                catch (Exception e)
                {
                    Exception inner = e.GetBaseException();
                    said.Add(place + " " + (inner is SocketException s ? s.SocketErrorCode.ToString() : inner.GetType().Name));
                }
            }
            return string.Join(", ", said);
        }

        IEnumerator ProofStart()
        {
            const string What = "offline, a solo match with bots starts from the main menu and can be played";
            yield return WaitFor(() => D != null && !D.Loading && (MenuUp() || Title() != null), 90f);
            yield return Seconds(1f);
            if (!MenuUp()) yield return Press(Key.Enter);
            yield return WaitFor(MenuUp, 15f);
            yield return FullSize();
            yield return Seconds(1.5f);
            if (!MenuUp()) { Row("1", What, false, "the main menu did not open"); yield break; }
            yield return new WaitForEndOfFrame();
            Grab(Path.Combine(GamePaths.DataDir, "main-menu.png"), null);
            _menuCell = Small(CellW, CellH, null, 0);
            int clicks = _clicks;
            float pressed = Time.realtimeSinceStartup;
            yield return Click(D.MainMenu.PlayItem);
            yield return WaitFor(() => ClassSelect.SetupOpen || LoadingScreen.IsOpen || InSandbox(), 15f);
            if (ClassSelect.SetupOpen) yield return Click(ClassSelect.Instance.ConfirmItem);
            yield return WaitFor(() => InSandbox() && World.Match.Time > 0.5, 120f);
            if (!InSandbox()) { Row("1", What, false, "PLAY did not lead to a match"); yield break; }
            float took = Time.realtimeSinceStartup - pressed;
            clicks = _clicks - clicks;
            if (Pause != null && Pause.IsOpen) yield return Press(Key.Escape, 8);
            Time.captureFramerate = FilmFps;
            int[] bots = Enumerable.Range(1, World.ActorCount - 1).Where(i => World.Actors[i].Alive && !DemoHooks.Benched(World, i)).ToArray();
            var from = bots.Select(i => (X: World.X[i], Z: World.Z[i])).ToArray();
            double x = World.X[0], z = World.Z[0], t = World.Match.Time;
            yield return Pace(Key.D);
            double went = Math.Sqrt((World.X[0] - x) * (World.X[0] - x) + (World.Z[0] - z) * (World.Z[0] - z));
            yield return Play(3);
            int moved = 0;
            for (int i = 0; i < bots.Length; i++)
                if (Math.Abs(World.X[bots[i]] - from[i].X) + Math.Abs(World.Z[bots[i]] - from[i].Z) > 0.5) moved++;
            yield return new WaitForEndOfFrame();
            Grab(Picture(1), null);
            string net = "not asked";
            bool offline = true;
            if (_reach != null)
            {
                yield return WaitFor(() => _reach.IsCompleted, 30f);
                net = _reach.IsCompleted ? _reach.Result : "no answer";
                offline = !net.StartsWith("REACHED", StringComparison.Ordinal);
            }
            Row("1", What, went > 1 && moved > 0 && World.Match.Time > t && offline,
                $"{clicks} click on the main menu, match running {F(took)} s later; the D key walked him {F(went)} u; {moved} of {bots.Length} bots on the move; the game's own try at the network: {net}");
        }

        // ---------------------------------------------------------------- 6: any load, corruption up and down

        IEnumerator ProofNumbers()
        {
            yield return Board(true);
            int load() => DemoHooks.CarryLoad(World, 0);
            bool right = true;
            var said = new List<string>();
            yield return BoardClick("biomass.load", "EMPTY");
            foreach ((string label, int by, int times) in new[] { ("+10", 10, 3), ("+1", 1, 7), ("-1", -1, 2), ("-10", -10, 1) })
                for (int i = 0; i < times; i++)
                {
                    int was = load();
                    yield return BoardExact("biomass.load", label);
                    right &= load() == was + by && Reads("Number", load().ToString());
                }
            said.Add($"single clicks made the load {load()} (wanted 25)");
            right &= load() == 25;
            int clicks = _clicks;
            yield return BoardExact("biomass.load", "+10", () => load() >= 1500);
            int big = load();
            right &= big >= 1500 && Reads("Number", big.ToString());
            said.Add($"+10 held down went on to {big} in {_clicks - clicks} press, no limit met");
            yield return Keep(CellW, CellH);
            yield return BoardClick("biomass.load", "EMPTY");
            right &= load() == 0;
            said.Add("EMPTY made it " + load());
            Row("6", "controls set the carried food to any amount, with no upper limit", right, string.Join("; ", said));

            int number() => DemoHooks.CorruptionNumber(World);
            if (!DemoHooks.CorruptionOpen(World)) { Row("6", "one corruption value goes up and down", false, "the egg had hatched before it was tried"); yield break; }
            int first = number();
            bool good = true;
            var steps = new List<int> { first };
            foreach ((string label, int by, int times) in new[] { ("+10", 10, 6), ("-10", -10, 3) })
                for (int i = 0; i < times; i++)
                {
                    int was = number();
                    yield return BoardExact("kaiju.corruption", label);
                    good &= number() == Math.Max(0, Math.Min(DemoHooks.CorruptionMax, was + by)) && Reads("Number", number().ToString());
                    steps.Add(number());
                    if (i == 5) yield return Keep(CellW, CellH);
                }
            Row("6", "one corruption value, shown on the screen, goes up and down", good, $"clicks on + and - made it {string.Join(", ", steps)}; after each the screen showed the same number");
            yield return Keep(CellW, CellH);
            Sheet(6, 3);
        }

        /// <summary>BoardClick by the button's whole words: "+1" is not "+10".</summary>
        IEnumerator BoardExact(string row, string label, Func<bool> holdUntil = null)
        {
            yield return Board(true);
            var c = new DemoPanelContext { World = World, Driver = Driver };
            DemoPanelButton b = DemoPanelRows.All.First(x => x.Id == row).Buttons.First(x => !x.Reading && x.Label(c) == label);
            yield return Click(Driver.GetComponent<DemoPanelView>().Keys.First(x => x.Button == b), holdUntil);
            yield return Play(0.2);
        }

        // ---------------------------------------------------------------- 3, 4, 5: the six enemies

        static int[] SixIds() => ClassIds.All.Select(c => DemoHooks.EnemySlot(World, c)).ToArray();

        IEnumerator ProofEnemies()
        {
            yield return ClearBots();   // only the enemies of this test are left on the field
            if (CountEnemies() > 0) yield return BoardClick("roster.enemies", "REMOVE");
            var up = new List<int> { CountEnemies() };
            bool ok = CountEnemies() == 0;
            var near = new List<string>();
            foreach (ClassId c in ClassIds.All)
            {
                int was = CountEnemies();
                yield return Click(EnemyKey(c));
                yield return Play(2, () => DemoHooks.EnemyIn(World, c));
                int id = DemoHooks.EnemySlot(World, c);
                up.Add(CountEnemies());
                ok &= DemoHooks.EnemyIn(World, c) && CountEnemies() == was + 1 && id >= 0 && World.Actors[id].Cls == c && World.Actors[id].Team != Me.Team;
            }
            yield return Play(2);
            int standing = SixIds().Count(i => i >= 0 && World.Actors[i].Alive);
            foreach (ClassId c in ClassIds.All) near.Add(Name(c) + " " + F(Distance(DemoHooks.EnemySlot(World, c))) + " u");
            yield return Keep(CellW, CellH);
            var down = new List<int>();
            foreach (ClassId c in ClassIds.All)
            {
                int was = CountEnemies();
                yield return Click(EnemyKey(c));
                yield return Play(2, () => !DemoHooks.EnemyIn(World, c));
                down.Add(CountEnemies());
                ok &= !DemoHooks.EnemyIn(World, c) && CountEnemies() == was - 1;
            }
            yield return Play(1);
            yield return Keep(CellW, CellH);
            Sheet(3, 2);
            Row("3", "one enemy of each of six classes comes, and each goes again", ok && standing == 6,
                $"one click each: enemies {string.Join(", ", up)}; {standing} alive, away from him: {string.Join(", ", near)}; one click each: {string.Join(", ", down)}");
        }

        static DemoPanelKey EnemyKey(ClassId c)
        {
            DemoPanelButton b = DemoPanelRows.All.Where(r => r.Look == DemoRowLook.EnemyTiles).SelectMany(r => r.Buttons).First(x => x.Class == c);
            return Driver.GetComponent<DemoPanelView>().Keys.First(x => x.Button == b);
        }

        /// <summary>How many of these fighters did something since: walked half a unit, or swung.</summary>
        static int Acted(int[] ids, (double X, double Z, int Swing)[] since) => Enumerable.Range(0, ids.Length)
            .Count(k => Math.Abs(World.X[ids[k]] - since[k].X) + Math.Abs(World.Z[ids[k]] - since[k].Z) > 0.5 || World.Actors[ids[k]].SwingTick != since[k].Swing);

        static (double X, double Z, int Swing)[] Where(int[] ids) => ids.Select(i => (World.X[i], World.Z[i], World.Actors[i].SwingTick)).ToArray();

        IEnumerator ProofFreeze()
        {
            yield return BoardClick("roster.enemies", "ADD ALL");
            yield return Play(2);
            int[] six = SixIds();
            if (six.Any(i => i < 0)) { Row("4", "a live switch freezes the enemies and wakes them", false, "not all six came"); yield break; }
            yield return Board(false);
            World was = World;
            var at = Where(six);
            yield return Play(15, () => Acted(six, at) == 6);
            int before = Acted(six, at);
            yield return Press(Key.F2);
            yield return Play(1);
            at = Where(six);
            int tick = World.Tick;
            yield return Keep(CellW, CellH);
            yield return Play(4);
            double most = Enumerable.Range(0, 6).Max(k => Math.Abs(World.X[six[k]] - at[k].X) + Math.Abs(World.Z[six[k]] - at[k].Z));
            int swung = Enumerable.Range(0, 6).Count(k => World.Actors[six[k]].SwingTick != at[k].Swing);
            int ticks = World.Tick - tick;
            yield return Keep(CellW, CellH);
            double x = World.X[0], z = World.Z[0];
            yield return Pace(Key.D);
            bool free = Math.Abs(World.X[0] - x) + Math.Abs(World.Z[0] - z) > 0.5;
            yield return Press(Key.F2);
            at = Where(six);
            yield return Play(15, () => Acted(six, at) == 6);
            int after = Acted(six, at);
            yield return Keep(CellW, CellH);
            Sheet(4, 3);
            Row("4", "a live switch freezes every spawned enemy and wakes them again", before == 6 && most < 0.01 && swung == 0 && ticks > 60 && after == 6 && World == was,
                $"before: {before} of 6 acted; F2: in {F(ticks / (double)World.Config.SimHz)} s the most any one moved was {F(most)} u, {swung} swings, the player {(free ? "could walk" : "was held too")}; F2 again: {after} of 6 acted; the same match all along: {World == was}");
        }

        IEnumerator ProofHealth()
        {
            if (CountEnemies() < 6) yield return BoardClick("roster.enemies", "ADD ALL");
            yield return Board(false);
            Follow(Driver);
            _keepClock = true;
            yield return Go(TourRoute.Around(World, World.Map.Hill.X, World.Map.Hill.Z, 0, World.Map.Hill.R * 0.6), 3);   // off his healing spot, which would heal him by itself
            _keepClock = false;
            yield return Play(20, () => Me.Alive && Me.Hp < Me.MaxHp * 0.8);   // they hit him
            yield return Play(20, () => Me.Alive);
            yield return Press(Key.F2);   // nobody hits anybody while the numbers are read
            yield return Play(0.7);
            int[] all = new[] { 0 }.Concat(SixIds().Where(i => i >= 0 && World.Actors[i].Alive)).ToArray();
            int fought = all.Count(i => World.Actors[i].Hp <= World.Actors[i].MaxHp * 0.8);
            foreach (int i in all) if (World.Actors[i].Hp > World.Actors[i].MaxHp * 0.8) World.Actors[i].Hp = World.Actors[i].MaxHp * 0.4;
            yield return Board(true);
            yield return Play(0.5);
            yield return Keep(CellW, CellH);
            string hurt = string.Join(", ", all.Select(i => F(World.Actors[i].Hp) + "/" + F(World.Actors[i].MaxHp)));
            bool low = all.All(i => World.Actors[i].Hp < World.Actors[i].MaxHp * 0.95);   // read right before the click: nobody was healing by himself
            int clicks = _clicks;
            yield return BoardClick("roster.health", "REFILL");
            clicks = _clicks - clicks;
            bool full = all.All(i => World.Actors[i].Alive && World.Actors[i].Hp >= World.Actors[i].MaxHp);
            string healed = string.Join(", ", all.Select(i => F(World.Actors[i].Hp) + "/" + F(World.Actors[i].MaxHp)));
            yield return Play(0.5);
            yield return Keep(CellW, CellH);
            Sheet(5, 2);
            Row("5", "one control gives the player and every spawned enemy full health", low && full && all.Length == 7 && clicks == 1,
                $"the player and {all.Length - 1} enemies, before: {hurt} ({fought} hurt in the fight, the others lowered by the test itself); {clicks} click; after: {healed}");
            yield return BoardClick("roster.enemies", "REMOVE");
        }

        // ---------------------------------------------------------------- 8: restart

        IEnumerator ProofRestart()
        {
            SimDriverBehaviour was = Driver;
            double time = World.Match.Time;
            yield return Board(false);
            int clicks = _clicks;
            yield return Press(Key.Escape, 10);
            if (Pause == null || !Pause.IsOpen) { Row("8", "restart", false, "Escape did not open the pause menu"); yield break; }
            yield return Keep(CellW, CellH);
            yield return Click(Pause.RootItems[Array.IndexOf(PauseMenu.DemoRoot, PauseMenu.DemoRestart)]);
            Time.captureFramerate = 0;
            yield return WaitFor(() => Driver != null && Driver != was && InSandbox() && World.Match.Time > 0.3, 120f);
            bool fresh = Driver != null && Driver != was && InSandbox();
            double now = fresh ? World.Match.Time : -1;
            clicks = _clicks - clicks;
            yield return Seconds(1f);
            yield return Keep(CellW, CellH);
            Sheet(8, 2);
            Row("8", "restart from a menu in two clicks or fewer, without closing the game", fresh && now < time && clicks <= 2,
                $"Escape, then {clicks} click on RESTART; the match clock went from {F(time)} s to {F(now)} s in the same running game");
        }

        // ---------------------------------------------------------------- 2: the six classes in a running match

        IEnumerator ProofClasses()
        {
            yield return ClearBots();
            yield return Board(false);
            Follow(Driver);
            _keepClock = true;
            World was = World;
            bool ok = true;
            var said = new List<string>();
            double x0 = World.X[0], z0 = World.Z[0], far = 0;
            HillDef hill = World.Map.Hill;
            foreach (ClassId c in new[] { ClassId.Farmer, ClassId.Miner, ClassId.Demolitions, ClassId.Builder, ClassId.Healer, ClassId.Warrior })
            {
                // each at another place, on his way to the hill
                yield return Go(TourRoute.Around(World, hill.X, hill.Z, 0, hill.R * 0.6), 5);
                double x = World.X[0], z = World.Z[0];
                int tick = World.Tick;
                yield return Press(Key.Digit1 + (int)c, 0);
                yield return Play(2, () => Me.Cls == c);
                int took = World.Tick - tick;
                double jump = Math.Abs(World.X[0] - x) + Math.Abs(World.Z[0] - z);
                yield return Play(0.8);
                ModelView body = Shown();
                ok &= Me.Cls == c && Me.Alive && jump < 2 && body != null && World == was;
                double away = Math.Sqrt((x - x0) * (x - x0) + (z - z0) * (z - z0));
                far = Math.Max(far, away);
                said.Add($"{Name(c)} after {took} ticks, {F(away)} u from the start");
                yield return Keep(CellW, CellH);
            }
            _keepClock = false;
            // and once from the menu, with clicks
            int clicks = _clicks;
            yield return Press(Key.Escape, 10);
            yield return Click(Pause.ChangeClassItem);
            yield return WaitFor(() => ClassSelect.SetupOpen, 8f);
            yield return Seconds(1.5f);
            bool page = ClassSelect.SetupOpen;
            yield return new WaitForEndOfFrame();
            if (page)
            {
                _classCell = Small(CellW, CellH, null, 0);
                Grab(Path.Combine(GamePaths.DataDir, "class-select.png"), null);
                foreach (Key arrow in new[] { Key.RightArrow, Key.LeftArrow })
                    for (int i = 0; i < 5 && ClassSelect.Instance.Focused != ClassId.Miner; i++) yield return Press(arrow, 6);
                if (ClassSelect.SetupOpen) yield return Click(ClassSelect.Instance.ConfirmItem);
                if (ClassSelect.SetupOpen) yield return Press(Key.Enter, 6);
            }
            yield return Seconds(0.5f);
            yield return Play(2, () => Me.Cls == ClassId.Miner);
            bool menu = page && Me.Cls == ClassId.Miner && World == was;
            Sheet(2, 3);
            Row("2", "switch to each of six classes in a running match, by key or menu, without a restart", ok && menu && far > 10,
                $"keys 1 to 6: {string.Join("; ", said)}; class page of the pause menu: {(menu ? $"Miner with {_clicks - clicks} clicks and the arrow keys" : "did NOT give the Miner, he is " + Me.Cls)}; the same match all along: {World == was}");
        }

        // ---------------------------------------------------------------- 7 and 9: food makes him slow, a throw makes him quick

        string _speedLine = "";

        IEnumerator SetLoad(int want)
        {
            yield return Board(true);
            int load() => DemoHooks.CarryLoad(World, 0);
            if (load() > want) yield return BoardClick("biomass.load", "EMPTY");
            if (want - load() > 60) yield return BoardExact("biomass.load", "+10", () => load() >= want);
            while (load() < want && Me.Alive) yield return BoardExact("biomass.load", "+10");
            yield return Play(0.2);
            _speedLine = SpeedLine();
            yield return Board(false);
            yield return Play(0.4);
        }

        static double SpeedShare() => DemoHooks.CarrySpeed(World, 0);

        IEnumerator ProofSlower()
        {
            yield return ClearBots();
            yield return Press(Key.Digit2);   // the Farmer
            var paces = new List<float>();
            var said = new List<string>();
            bool ok = true;
            string last = null;
            foreach (int load in new[] { 0, 10, 50, 200 })
            {
                yield return SetLoad(load);
                int has = DemoHooks.CarryLoad(World, 0);
                string percent = CarryWeightHud.SpeedText(World, 0), sign = LoadSign();
                bool signed = LoadSignRight() && sign != last && _speedLine.Contains(percent);
                yield return Pace(Key.D);
                float there = _pace;
                yield return Pace(Key.A);
                float pace = Mathf.Max(there, _pace);   // a wall on one side does not count
                double share = paces.Count == 0 ? 1 : pace / paces[0];
                ok &= has >= load && signed && (paces.Count == 0 ? pace > 1 : pace < paces[paces.Count - 1] - 0.05f && Math.Abs(share - SpeedShare()) < 0.08);
                paces.Add(pace);
                last = sign;
                said.Add($"{has} carried: walked {F(pace)} u/s ({F(share * 100)}%), the sign says {(sign == "" ? "nothing (empty hands)" : "\"" + sign + "\"")}, the demo controls \"{_speedLine}\"{(signed ? "" : " (NOT RIGHT)")}");
                yield return Keep(CellW, CellH);
            }
            Sheet(7, 2);
            Row("7", "more food makes him slower, and a sign on the screen shows the change", ok, string.Join("; ", said));
        }

        IEnumerator ProofThrow()
        {
            const string What = "picks up without a limit, each more slows him, a throw sends it away and gives the speed back";
            yield return ClearBots();
            yield return Press(Key.Digit2);
            yield return SetLoad(0);
            Follow(Driver);
            _keepClock = true;
            yield return GoToNode(NodeKind.Biomass, "proof");
            _keepClock = false;
            if (!_arrived) { Row("9", What, false, _why.TryGetValue("proof", out string why) ? why : "he did not get to the food"); yield break; }
            yield return Pace(Key.D);
            float free = _pace;
            yield return Pace(Key.A);
            free = Mathf.Max(free, _pace);
            int load() => DemoHooks.CarryLoad(World, 0);
            double cap = World.Config.Class(Me.Cls).CarryCapacity;
            var steps = new List<string>();
            bool slower = true;
            foreach (int round in new[] { 0, 1 })
            {
                if (round == 1) yield return SetLoad(300);   // far past what a fighter could hold in a normal match; from there again by hand
                _keepClock = true;
                yield return GoToNode(NodeKind.Biomass, "proof");
                _keepClock = false;
                for (int i = 0; i < 3; i++)
                {
                    int had = load();
                    double was = SpeedShare();
                    Hold(Key.E, true);
                    yield return Play(8, () => load() > had);
                    Hold(Key.E, false);
                    yield return Play(0.2);
                    slower &= load() > had && SpeedShare() < was && LoadSignRight();
                    steps.Add($"{had} to {load()} (speed {F(SpeedShare() * 100)}%)");
                }
                yield return Keep(CellW, CellH);
            }
            int full = load();
            yield return Pace(Key.D);
            float heavy = _pace;
            yield return Pace(Key.A);
            heavy = Mathf.Max(heavy, _pace);
            MouseToward(World.Map.Hill.X, World.Map.Hill.Z, 5);
            yield return Play(0.3);
            Hold(Key.X, true);
            yield return null;
            Hold(Key.X, false);
            yield return Play(2, () => load() < full);
            int left = load();
            double leftShare = SpeedShare();
            yield return Play(0.3);
            string sign = LoadSign();
            MouseToward(World.Map.Hill.X, World.Map.Hill.Z, 5);
            Hold(Key.X, true);
            yield return Play(3, () => BiomassThrow.Aiming && BiomassThrow.All);
            yield return Keep(CellW, CellH);
            Hold(Key.X, false);
            yield return Play(2, () => load() == 0);
            int end = load();
            yield return Keep(CellW, CellH);
            // away from the hill, or he walks into his own pile and picks it up again
            double dx = World.X[0] - World.Map.Hill.X, dz = World.Z[0] - World.Map.Hill.Z;
            double right = dx * HumanInputState.ScreenRightX + dz * HumanInputState.ScreenRightZ, up = dx * HumanInputState.ScreenUpX + dz * HumanInputState.ScreenUpZ;
            float back = 0f;
            foreach (Key k in new[] { (Key.D, right), (Key.A, -right), (Key.W, up), (Key.S, -up) }.OrderByDescending(d => d.Item2).Select(d => d.Item1))
            {
                if (back > free * 0.9f || load() > 0) break;
                yield return Pace(k);   // a wall on one side does not count
                if (load() == 0) back = Mathf.Max(back, _pace);
            }
            Sheet(9, 2);
            Row("9", What, slower && full > cap && left < full && left >= 0 && end == 0 && heavy < free * 0.8f && back > free * 0.9f,
                $"by hand {string.Join(", ", steps)}; a normal match stops at {F(cap)}; walks {F(free)} u/s empty, {F(heavy)} u/s with {full}; a tap of X left {left} (sign \"{sign}\", rule {F(leftShare * 100)}%), holding X left {end}, and he walks {F(back)} u/s");
        }

        // ---------------------------------------------------------------- 12: the young kaiju

        IEnumerator ProofYoung()
        {
            const string What = "one young kaiju walks about on land and can be seen and followed";
            yield return Play(40, () => JuvenileView.Shown);
            JuvenileDemoState young = DemoHooks.YoungKaiju(World);
            if (!JuvenileView.Shown || young == null) { Row("12", What, false, "there is none on the map"); yield break; }
            yield return BoardClick("kaiju.young", "FOLLOW");
            yield return Board(false);
            yield return Play(1.5);
            double path = 0, far = 0, x0 = young.X, z0 = young.Z, x = x0, z = z0;
            int looks = 0, seen = 0, land = 0, kept = 0, start = World.Tick, next = World.Tick;
            while (InSandbox() && World.Tick < start + 40 * World.Config.SimHz && !(kept == 3 && path > 8))
            {
                yield return null;
                path += Math.Sqrt((young.X - x) * (young.X - x) + (young.Z - z) * (young.Z - z));
                (x, z) = (young.X, young.Z);
                far = Math.Max(far, Math.Sqrt((x - x0) * (x - x0) + (z - z0) * (z - z0)));
                if (World.Tick < next) continue;
                next = World.Tick + 15;
                looks++;
                byte cell = World.Map.Cells[(int)Math.Floor(z) * World.Map.Width + (int)Math.Floor(x)];
                if (cell != Cell.Water && cell != Cell.Void) land++;
                Vector3 p = UnityEngine.Camera.main.WorldToViewportPoint(SimSpace.ToWorld(JuvenileView.DrawnX, GroundHeight.At(World.Map, JuvenileView.DrawnX, JuvenileView.DrawnZ) + 0.5, JuvenileView.DrawnZ));
                if (JuvenileFollow.On && p.z > 0 && p.x > 0.15f && p.x < 0.85f && p.y > 0.15f && p.y < 0.85f) seen++;
                if (kept < 3 && path >= kept * 4 && young.Speed > 0.3) { kept++; yield return Keep(CellW, CellH); }
            }
            Sheet(12, 3);
            Row("12", What, path > 6 && far > 2 && land == looks && seen >= looks * 0.9 && looks > 5,
                $"FOLLOW IT clicked; in {F((World.Tick - start) / (double)World.Config.SimHz)} s it walked {F(path)} u, up to {F(far)} u from where it was; on land in {land} and in the middle of the picture in {seen} of {looks} looks");
            yield return BoardClick("kaiju.young", "STOP");
        }

        // ---------------------------------------------------------------- 10: wind-up and follow-through

        IEnumerator ProofSwings()
        {
            yield return ClearBots();
            if (!DemoHooks.EnemyIn(World, ClassId.Warrior)) yield return Click(EnemyKey(ClassId.Warrior));
            yield return Play(3);
            yield return Board(false);
            yield return Press(Key.F2);
            int foe = DemoHooks.EnemySlot(World, ClassId.Warrior);
            bool all = foe >= 0;
            var said = new List<string>();
            foreach (ClassId c in ClassIds.All)
            {
                yield return BoardClick("roster.health", "REFILL");
                yield return Board(false);
                yield return Press(Key.Digit1 + (int)c);
                yield return Play(0.5);
                yield return WalkTo(() => (World.X[foe], World.Z[foe]), Math.Max(1.1, World.Config.Class(c).AttackRange * 0.8), 30f);
                MouseAt(World.X[foe], World.Z[foe]);
                yield return Play(0.4);
                int before = Me.SwingTick, began = -1, cells = _cells.Count;
                double hp = World.Actors[foe].Hp;
                Vector3 first = Vector3.zero, atHit = Vector3.zero;
                float wind = 0f, follow = 0f;
                bool hit = false, done = false;
                Vector2 me() => (Vector2)UnityEngine.Camera.main.WorldToScreenPoint(SimSpace.ToWorld(World.X[0], GroundHeight.At(World.Map, World.X[0], World.Z[0]) + 0.9, World.Z[0]));
                for (int f = 0; f < 120 && !done; f++)
                {
                    yield return new WaitForEndOfFrame();
                    int t = World.Tick;
                    if (began < 0 && Me.SwingTick != before) { began = Me.SwingTick; first = Tip(); Mouse(false); }
                    if (began < 0)
                    {
                        MouseAt(World.X[foe], World.Z[foe]);
                        if (f % 6 == 0) Mouse(true); else if (f % 6 == 3) Mouse(false);   // click, click, until the swing starts
                        continue;
                    }
                    int strikes = began + Me.SwingWindup, over = strikes + Me.SwingRecovery;
                    if (t < strikes)
                    {
                        wind = Mathf.Max(wind, Vector3.Distance(first, Tip()));
                        if (_cells.Count == cells && t >= strikes - Math.Max(1, Me.SwingWindup / 4)) _cells.Add(Small(300, 300, me(), SwingCut));
                    }
                    else
                    {
                        if (!hit)
                        {
                            hit = true;
                            atHit = Tip();
                            while (_cells.Count < cells + 1) _cells.Add(Small(300, 300, me(), SwingCut));
                            _cells.Add(Small(300, 300, me(), SwingCut));
                        }
                        follow = Mathf.Max(follow, Vector3.Distance(atHit, Tip()));
                        if (_cells.Count == cells + 2 && t >= strikes + Math.Max(2, Me.SwingRecovery / 2)) _cells.Add(Small(300, 300, me(), SwingCut));
                        done = t >= over && _cells.Count == cells + 3;
                    }
                }
                Mouse(false);
                while (_cells.Count < cells + 3) yield return Keep(300, 300, me, SwingCut);   // the sheet keeps its three columns
                bool good = done && Me.Cls == c && Me.SwingWindup > 0 && Me.SwingRecovery > 0 && wind >= 0.15f && follow >= 0.15f;
                all &= good;
                said.Add($"{Name(c)}{(good ? "" : " NOT GOOD")}: {Me.SwingWindup} ticks before the hit, the weapon moved {F(wind)} u; {Me.SwingRecovery} ticks after it, {F(follow)} u; enemy {F(hp)} to {F(World.Actors[foe].Hp)}");
                yield return Play(0.6);
            }
            Sheet(10, 6);
            Row("10", "the attack of each of six classes moves before the hit and after it", all, string.Join("; ", said));
            Row("10", "the same, as it looks: three pictures a class, before, at and after the hit", "LOOK", "test-10.png");
            yield return Press(Key.F2);
            yield return BoardClick("roster.enemies", "REMOVE");
        }

        const int SwingCut = 190;

        // ---------------------------------------------------------------- 11: the menus

        const int CellW = 768, CellH = 432;
        Texture2D _menuCell, _classCell;

        IEnumerator ProofMenus()
        {
            yield return Board(true);
            yield return Play(0.5);
            yield return new WaitForEndOfFrame();
            bool board = DemoPanel.IsOpen;
            Texture2D boardCell = Small(CellW, CellH, null, 0);
            Grab(Path.Combine(GamePaths.DataDir, "demo-controls.png"), null);
            yield return Board(false);
            yield return Press(Key.Escape, 10);
            bool pause = Pause != null && Pause.IsOpen;
            yield return Seconds(1f);
            yield return new WaitForEndOfFrame();
            Texture2D pauseCell = Small(CellW, CellH, null, 0);
            Grab(Path.Combine(GamePaths.DataDir, "pause-menu.png"), null);
            yield return Press(Key.Escape, 8);
            foreach (Texture2D t in new[] { _menuCell, pauseCell, _classCell, boardCell }) if (t != null) _cells.Add(t);
            string seen = $"main menu {(_menuCell != null ? "opened" : "NOT SEEN")}, pause menu {(pause ? "opened by Escape" : "NOT SEEN")}, class page {(_classCell != null ? "opened by its button" : "NOT SEEN")}, demo controls {(board ? "opened by F1" : "NOT SEEN")}";
            Sheet(11, 2);
            if (_menuCell == null || _classCell == null || !pause || !board) Row("11", "the four menus open", false, seen);
            else Row("11", "the four menus in the game's own art style, no placeholder page", "LOOK", seen + "; test-11.png");
        }
    }
}
