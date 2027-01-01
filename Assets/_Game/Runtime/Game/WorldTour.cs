using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View.Atmosphere;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Runtime.View.Fog;
using CriticalMass.Sim.Core;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -worldTour (player build, automation only, with -autoplay): proves the world finish in the game itself. It lets a match start,
    /// stops its clock (view only, nothing writes the World), pins the match camera and works through one of two lists:
    /// <list type="bullet">
    /// <item>without -stressHill: pictures of every spot in Spots, day and night, then the hill again with every switch off (before);</item>
    /// <item>with -stressHill (all fighters drawn on the hill): the hill day and night, then the timing table of Rows.</item>
    /// <item>with -worldCams: the same few cameras for every build and every switch, and the crowd on the hill with -stressHill (WorldTour.Cameras).</item>
    /// </list>
    /// The switches change while it runs: each change makes the world again (WorldView.Rebuild) and is measured after a warm-up.
    /// Pictures are what the match camera sees, 1920x1080, without the match screen. Quits: 0, or 3 when an exception was logged.
    /// </summary>
    public sealed partial class WorldTour : MonoBehaviour
    {
        public const string Flag = "-worldtour";
        public const string LogTag = "[CM.WorldTour]";
        public const int W = 1920, H = 1080;
        /// <summary>The whole run stops here, whatever it waits for (wall seconds).</summary>
        public const float RunLimit = 1300f;
        /// <summary>Per timing row: seconds left alone after the world is made, then seconds measured.</summary>
        public const float WarmSeconds = 3f, MeasureSeconds = 6f;

        /// <summary>What the camera is put on, in Sim units.</summary>
        public static readonly (string name, float x, float z)[] Spots =
        {
            ("hill", 56f, 40f), ("egg", 56f, 8f), ("base-doorway-azure", 17.5f, 37.5f), ("base-doorway-crimson", 94.5f, 37.5f),
            ("bridge-joint-hill", 56f, 26.8f), ("bridge-joint-south", 56f, 60.8f), ("far-island", 28f, 18f),
            ("corruption-island", 56f, 64f), ("start-pad", 8f, 38f), ("pillar", 14f, 28f), ("trees", 50f, 28f),
        };

        /// <summary>Everything on and the second polish (WorldPolish2) too: compare it with "water and light off".</summary>
        public const string PolishRow = "everything on + second polish, water and light off";

        /// <summary>What a player gets: both, unless the tour was made without one.</summary>
        public const string GameRow = "as the game starts";

        /// <summary>The timing rows: everything off, each switch added on top of the ones before it, everything on once more, and the
        /// first row again (what it differs from the first by is drift, not cost).</summary>
        public static List<(string label, WorldSwitch off)> Rows()
        {
            var rows = new List<(string, WorldSwitch)> { ("everything off", WorldSwitch.All) };
            WorldSwitch off = WorldSwitch.All;
            foreach (WorldSwitch s in Enum.GetValues(typeof(WorldSwitch)))
            {
                int bits = (int)s;
                if (bits == 0 || (bits & (bits - 1)) != 0) continue;   // None and All
                off &= ~s;
                rows.Add(("+ " + s.ToString().ToLowerInvariant(), off));
            }
            rows.Add(("everything on again", WorldSwitch.None));
            rows.Add(("everything off again", WorldSwitch.All));
            return rows;
        }

        /// <summary>The value a share of the samples lies at or under (nearest rank; sorts a copy). 0 without samples.</summary>
        public static double Percentile(List<double> samples, double share)
        {
            if (samples == null || samples.Count == 0) return 0;
            var s = new List<double>(samples);
            s.Sort();
            return s[Math.Max(0, Math.Min(s.Count - 1, (int)Math.Ceiling(share * s.Count) - 1))];
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (Application.isEditor || Application.isBatchMode || !AutoplayArgs.HasAutomationFlag(Flag)) return;
            if (!AutoplayArgs.Current.Autoplay)
            {
                Debug.LogError($"{LogTag} needs -autoplay (it starts the match)");
                Application.Quit(2);
                return;
            }
            StoryIntro.PlayOnFirstLaunch = false;
            if ((Cams || BackdropCams) && !SwitchesAreHere()) { Application.Quit(0); return; }
            Application.runInBackground = true;
            FogConfig.CaptureOverride = false;   // the whole map in clear sight, every fighter drawn
            var go = new GameObject("CriticalMass WorldTour");
            DontDestroyOnLoad(go);
            go.AddComponent<WorldTour>();
            Debug.Log($"{LogTag} on: pictures into {GamePaths.DataDir}");
        }

        int _step, _reached, _missed;
        float _startedAt;
        bool _quitting;
        SimDriverBehaviour _driver;
        CameraFollowTarget _camera;

        World World => _driver != null ? _driver.World : null;

        IEnumerator Start()
        {
            _startedAt = Time.realtimeSinceStartup;
            if (Screen.width != W || Screen.height != H) Screen.SetResolution(W, H, FullScreenMode.Windowed);
            bool crowd = AutoplayArgs.Current.StressHill;
            yield return WaitFor(InMatch, 180f);
            if (!InMatch()) { Miss("match", "no match started"); Finish("done"); yield break; }
            // A crowd run waits until the teams have spread over the map, so the ring of fighters on the hill is not one line.
            yield return WaitFor(() => World.Match.Time > (crowd ? 14 : 4) && !WorldView.Building && !FirstRunWarm.Running, 180f);
            AutoplayArgs.ClockHeld = true;
            _driver.TimeScale = 0;
            _camera = FindAnyObjectByType<CameraFollowTarget>();
            if (_camera == null) { Miss("camera", "no match camera"); Finish("done"); yield break; }
            int alive = 0;
            for (int i = 0; i < World.ActorCount; i++) if (World.Actors[i].Alive) alive++;
            Debug.Log($"{LogTag} clock stopped at match second {F(World.Match.Time)}: {alive} of {World.ActorCount} fighters alive, quality {RenderTier.Level} " +
                      $"({QualitySettings.names[QualitySettings.GetQualityLevel()]}), camera yaw {F(CameraHeading.UnityYaw(CameraHeading.Active))}, screen {Screen.width}x{Screen.height}, switches off: {WorldSwitches.Off}");
            if (Cams) yield return Cameras();
            else if (BackdropCams) yield return Backdrops();
            else if (crowd) { yield return Crowd(); yield return Timing(); }
            else yield return Pictures();
            Finish("done");
        }

        bool InMatch()
        {
            if (_driver == null) _driver = FindAnyObjectByType<SimDriverBehaviour>();
            return World != null && !LoadingScreen.IsOpen && (!GameFlow.Enabled || GameFlow.State == FlowState.Match) && World.Match.Time > 0.5;
        }

        void Update()
        {
            if (Time.realtimeSinceStartup - _startedAt > RunLimit) Finish("STOPPED at the run limit");
        }

        void Finish(string why)
        {
            if (_quitting) return;
            _quitting = true;
            int code = AutoplayArgs.ExceptionCount > 0 ? AutoplayArgs.ExitExceptions : AutoplayArgs.ExitClean;
            Debug.Log($"{LogTag} {why}: {_reached} REACHED, {_missed} NOT REACHED, exceptions={AutoplayArgs.ExceptionCount} errors={AutoplayArgs.ErrorCount} exit={code}");
            Application.Quit(code);
        }

        // ---------------------------------------------------------------- the two lists

        static readonly TimeOfDay[] Times = { TimeOfDay.Day, TimeOfDay.Night };

        IEnumerator Pictures()
        {
            foreach (var s in Spots) yield return Shoot(s.name, s.x, s.z);
            // The stain round the egg at 0, 50 and 100, and the pillar down both ways: drawn only, the match is not touched.
            foreach (int n in new[] { 0, 50, 100 })
            {
                SpoiltGround.Preview = n;
                yield return Shoot("egg-corruption-" + n, Spots[1].x, Spots[1].z);
            }
            SpoiltGround.Preview = -1f;
            foreach (int mode in new[] { 1, 2 })
            {
                CriticalMass.Runtime.View.DecorationView.PreviewFallen = mode;
                yield return Shoot("pillar-down-" + mode, 14f, 28f);
            }
            CriticalMass.Runtime.View.DecorationView.PreviewFallen = 0;
            yield return WaterPictures();
            bool water = WaterLight.On, polish = WorldPolish2.On;
            WaterLight.Set(false);   // "before" is before all of them
            WorldPolish2.Set(false);
            yield return Switches(WorldSwitch.All);
            yield return Shoot("hill-before", Spots[0].x, Spots[0].z);
            yield return Shoot("egg-before", Spots[1].x, Spots[1].z);
            yield return Shoot("trees-before", 50f, 28f);
            WaterLight.Set(water);
            WorldPolish2.Set(polish);
            if (!polish) yield return PolishPictures();   // else the pictures above have it
        }

        IEnumerator PolishPictures()
        {
            // Only a tour made without the second polish: every place once more with it on, same camera, so both can be laid side by
            // side with the first round of pictures.
            yield return Polish(true);
            foreach (var s in Spots) yield return Shoot(s.name + "-polish2", s.x, s.z);
            SpoiltGround.Preview = 100;
            yield return Shoot("egg-corruption-100-polish2", Spots[1].x, Spots[1].z);
            SpoiltGround.Preview = -1f;
            yield return Polish(false);
        }

        /// <summary>The second polish on or off, everything else as the game has it.</summary>
        IEnumerator Polish(bool on)
        {
            WorldPolish2.Set(on);
            yield return Switches(WorldSwitch.None);
        }

        /// <summary>Water and light (WaterLight.cs) at the places that show it best: the same camera as the pictures above, with it on.</summary>
        public static readonly string[] WaterSpots = { "far-island", "pillar", "base-doorway-crimson", "egg", "hill", "bridge-joint-hill" };

        IEnumerator WaterPictures()
        {
            if (WaterLight.On) yield break;   // only a tour made without it: else the pictures above have it
            WaterLight.Set(true);
            yield return Switches(WorldSwitch.None);
            yield return new WaitForSecondsRealtime(2f);   // the clouds and the falls are under way
            foreach (string name in WaterSpots)
                foreach (var s in Spots)
                    if (s.name == name) yield return Shoot("water-light-" + name, s.x, s.z);
            WaterLight.Set(false);
        }

        IEnumerator Crowd()
        {
            yield return Shoot("hill-crowd", Spots[0].x, Spots[0].z);
            bool water = WaterLight.On, polish = WorldPolish2.On;
            WaterLight.Set(false);
            WorldPolish2.Set(false);
            yield return Switches(WorldSwitch.All);
            yield return Shoot("hill-crowd-before", Spots[0].x, Spots[0].z);
            WaterLight.Set(water);
            WorldPolish2.Set(polish);
            if (polish) yield break;
            yield return Polish(true);
            yield return Shoot("hill-crowd-polish2", Spots[0].x, Spots[0].z);
            yield return Polish(false);
        }

        IEnumerator Shoot(string name, float x, float z)
        {
            _camera.SetOverride(x, z);
            foreach (TimeOfDay t in Times)
            {
                SetTime(t);
                yield return new WaitForSecondsRealtime(0.8f);   // the camera has cut, the levels of detail and faded trees have settled
                yield return new WaitForEndOfFrame();
                _step++;
                string id = _step.ToString("00") + "-" + name + "-" + t.ToString().ToLowerInvariant();
                string why = Picture(Path.Combine(GamePaths.DataDir, "world-" + id + ".png"));
                Note(id, why == null, why);
            }
            SetTime(TimeOfDay.Day);
        }

        static void SetTime(TimeOfDay t)
        {
            TimeOfDayDirector.Override = t;
            if (TimeOfDayDirector.Current != null) TimeOfDayDirector.Current.SnapToTarget();
        }

        /// <summary>What the match camera sees, drawn once more into a picture of its own, without the match screen: names and bars are placed
        /// for the window's size, so in a picture of another size they would float far from their fighters. Returns what went wrong, or null.</summary>
        static string Picture(string file)
        {
            UnityEngine.Camera cam = UnityEngine.Camera.main;
            if (cam == null) return "no main camera";
            RenderTexture old = cam.targetTexture, active = RenderTexture.active;
            var rt = new RenderTexture(W, H, 24);
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            rt.antiAliasing = urp != null ? Mathf.Max(1, urp.msaaSampleCount) : 1;   // the smooth edges this quality level has on screen
            Texture2D tex = null;
            var screens = new System.Collections.Generic.List<Canvas>();
            foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.enabled && c.isRootCanvas && c.renderMode != RenderMode.WorldSpace) { c.enabled = false; screens.Add(c); }
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                File.WriteAllBytes(file, file.EndsWith(".jpg", StringComparison.Ordinal) ? tex.EncodeToJPG(80) : tex.EncodeToPNG());
                return null;
            }
            catch (Exception e)
            {
                return e.GetType().Name + ": " + e.Message;
            }
            finally
            {
                foreach (Canvas c in screens) if (c != null) c.enabled = true;
                cam.targetTexture = old;
                RenderTexture.active = active;
                Destroy(rt);
                if (tex != null) Destroy(tex);
            }
        }

        // ---------------------------------------------------------------- the switches

        /// <summary>Makes the world again with these switches off, behind the stopped clock.</summary>
        IEnumerator Switches(WorldSwitch off)
        {
            WorldSwitches.Set(off);
            WorldView view = FindAnyObjectByType<WorldView>();
            if (view == null) { Miss("switches", "no world view"); yield break; }
            int version = WorldView.DressVersion;
            view.Rebuild();
            yield return null;
            yield return WaitFor(() => !WorldView.Building && WorldView.DressVersion != version, 120f);
            if (WorldView.Building || WorldView.DressVersion == version) Miss("switches", "the world was not made again in 120 s");
        }

        // ---------------------------------------------------------------- the timing table

        sealed class Row
        {
            public string Label;
            public double Median, P95, Gpu, Draws, SetPass, Tris;
            public int Frames;
        }

        IEnumerator Timing()
        {
            SetTime(TimeOfDay.Day);
            _camera.SetOverride(Spots[0].x, Spots[0].z);
            ProfilerRecorder draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count"),
                setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count"),
                tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            var rows = new List<Row>();
            List<double> ms = new List<double>(4096), gpu = new List<double>(4096), d = new List<double>(4096), p = new List<double>(4096), t = new List<double>(4096);
            var list = new List<(string label, WorldSwitch off, bool water, bool polish)>();
            bool asked = WaterLight.On, polished = WorldPolish2.On;
            // The first rows without water, light and the second polish, as in every table before; then those two alone and as the game is.
            foreach ((string label, WorldSwitch off) in Rows()) list.Add((label, off, false, false));
            list.Add(("everything on, water and light off", WorldSwitch.None, false, false));
            list.Add(("everything on, water and light on", WorldSwitch.None, true, false));
            list.Add((PolishRow, WorldSwitch.None, false, true));
            list.Add((GameRow, WorldSwitch.None, asked, polished));
            foreach ((string label, WorldSwitch off, bool water, bool polish) in list)
            {
                WaterLight.Set(water);
                WorldPolish2.Set(polish);
                yield return Switches(off);
                yield return new WaitForSecondsRealtime(WarmSeconds);
                ms.Clear(); gpu.Clear(); d.Clear(); p.Clear(); t.Clear();
                float end = Time.realtimeSinceStartup + MeasureSeconds;
                yield return null;
                while (Time.realtimeSinceStartup < end)
                {
                    ms.Add(Time.unscaledDeltaTime * 1000.0);
                    if (SessionKeeper.GpuFrameMs > 0f) gpu.Add(SessionKeeper.GpuFrameMs);
                    if (draws.Valid) d.Add(draws.LastValue);
                    if (setPass.Valid) p.Add(setPass.LastValue);
                    if (tris.Valid) t.Add(tris.LastValue);
                    yield return null;
                }
                rows.Add(new Row { Label = label, Median = Percentile(ms, .5), P95 = Percentile(ms, .95), Gpu = Percentile(gpu, .5), Draws = Percentile(d, .5), SetPass = Percentile(p, .5), Tris = Percentile(t, .5), Frames = ms.Count });
            }
            WaterLight.Set(asked);
            WorldPolish2.Set(polished);
            draws.Dispose();
            setPass.Dispose();
            tris.Dispose();
            Debug.Log(Table(rows));
            _step++;
            Note(_step.ToString("00") + "-timing", rows.TrueForAll(r => r.Frames >= 30), "a row has under 30 frames");
        }

        static string Table(List<Row> rows)
        {
            var sb = new StringBuilder();
            string level = QualitySettings.names[QualitySettings.GetQualityLevel()];
            sb.Append($"{LogTag} TIMING {level}, hill with the crowd, clock stopped, {MeasureSeconds:0} s a row after {WarmSeconds:0} s. ")
              .Append("On a virtual GPU only the DIFFERENCES between rows mean something, and only where they are larger than the first and last row differ (drift).");
            sb.Append($"\n{LogTag} render scale {F(FrameGovernor.AppliedRenderScale * FrameGovernor.AppliedDynamicScale)}, pacing {FrameGovernor.PacingReason}, {SystemInfo.graphicsDeviceName}");
            sb.Append($"\n{LogTag} | setting | median ms | p95 ms | against the row above | against everything off | GPU ms | draw calls | set-pass | triangles | frames |");
            for (int i = 0; i < rows.Count; i++)
            {
                Row r = rows[i];
                sb.Append($"\n{LogTag} | {r.Label} | {Ms(r.Median)} | {Ms(r.P95)} | {(i == 0 ? "" : Signed(r.Median - rows[i - 1].Median))} | {(i == 0 ? "" : Signed(r.Median - rows[0].Median))} | ")
                  .Append($"{Or(r.Gpu, Ms(r.Gpu))} | {Or(r.Draws, F(r.Draws))} | {Or(r.SetPass, F(r.SetPass))} | {Or(r.Tris, F(r.Tris))} | {r.Frames} |");
            }
            double cap = 1000.0 / FrameGovernor.NoVsyncTarget;
            if (rows.Exists(r => r.Median < cap * 1.05)) sb.Append($"\n{LogTag} WARNING: a row sits at the {FrameGovernor.NoVsyncTarget} a second cap: its cost is hidden");
            return sb.ToString();
        }

        static string Or(double v, string text) => v > 0 ? text : "not readable";
        static string Ms(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
        static string Signed(double v) => v.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture);

        // ---------------------------------------------------------------- notes and waiting

        void Miss(string name, string why)
        {
            _step++;
            Note(_step.ToString("00") + "-" + name, false, why);
        }

        void Note(string id, bool ok, string why)
        {
            if (ok) _reached++; else _missed++;
            Debug.Log($"{LogTag} {id} {(ok ? "REACHED" : "NOT REACHED: " + why)}");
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

        static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
