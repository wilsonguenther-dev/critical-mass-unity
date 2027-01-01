using System;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CriticalMass.Runtime.Menus
{
    /// <summary>
    /// The results page's fighter, loaded for that page alone: his detailed model, its two pictures and four clips. Asked for in the last
    /// seconds of the match, let go when the page closes, also when it closes before they arrived.
    /// </summary>
    public static class ResultFigure
    {
        /// <summary>The fighter on the bold results page is the live one. false: the still picture, as before.</summary>
        public const bool Live = true;
        public const string Folder = "ResultFigures/";

        static bool? _liveForTests;
        /// <summary>Tests: true, false, or null for the build's own choice.</summary>
        public static void SetLiveForTests(bool? on) => _liveForTests = on;
        public static bool On => _liveForTests ?? Live;

        /// <summary>Tests: what stands at a path in place of the files; null for the files.</summary>
        public static Func<string, ArtCatalog> FilesForTests;

        static string _wanted;
        static ArtCatalog _pack;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay()
        {
            _wanted = null;
            _pack = null;
            Loading = false;
        }

        public static string PathOf(ClassId cls)
        {
            string model = ArtMapping.ClassModel(cls);
            return model == null ? null : Folder + model;
        }

        /// <summary>The clips are on their way.</summary>
        public static bool Loading { get; private set; }
        /// <summary>Something is held in memory for the page (tests).</summary>
        public static bool Held => _pack != null;

        /// <summary>His model with its four clips, or null: not here yet (<see cref="Loading"/>) or he has none.</summary>
        public static ArtEntry Entry
        {
            get
            {
                ArtEntry e = _pack != null && _pack.Entries != null && _pack.Entries.Length > 0 ? _pack.Entries[0] : null;
                return e != null && e.Model != null && e.Clip(ResultStage.Victory) != null && ArtMapping.Spec(e.Key) != null ? e : null;
            }
        }

        /// <summary>Starts loading a fighter's clips; asking again for the same ones does nothing.</summary>
        public static void Want(ClassId cls)
        {
            string path = PathOf(cls);
            if (path == null || path == _wanted) return;
            Drop();
            _wanted = path;
            if (FilesForTests != null)
            {
                Arrived(path, FilesForTests(path));
                return;
            }
            Loading = true;
            ResourceRequest r = Resources.LoadAsync<ArtCatalog>(path);
            r.completed += _ => Arrived(path, r.asset as ArtCatalog);
        }

        /// <summary>The files are here. If the page has closed since, they go straight back.</summary>
        public static void Arrived(string path, ArtCatalog pack)
        {
            if (path != _wanted)
            {
                Unload(pack);
                return;
            }
            Loading = false;
            _pack = pack;
        }

        /// <summary>The page has no use for them any more. Safe at any time.</summary>
        public static void Drop()
        {
            ArtCatalog had = _pack;
            _wanted = null;
            _pack = null;
            Loading = false;
            Unload(had);
        }

        static void Unload(ArtCatalog pack)
        {
            if (pack == null || FilesForTests != null) return;
            if (pack.Entries != null)
                foreach (ArtEntry e in pack.Entries)
                {
                    if (e == null) continue;
                    if (e.Clips != null) foreach (AnimationClip c in e.Clips) if (c != null) Resources.UnloadAsset(c);
                    if (e.Paint == null) continue;   // the model is the match's own
                    Resources.UnloadAsset(e.Paint);
                    if (e.Face != null) Resources.UnloadAsset(e.Face);
                    if (e.Model != null)
                        foreach (SkinnedMeshRenderer r in e.Model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (r.sharedMesh != null) Resources.UnloadAsset(r.sharedMesh);
                }
            Resources.UnloadAsset(pack);
        }
    }

    /// <summary>
    /// The player's own fighter on the demo's results page, drawn by one camera into one picture, on the class preview's layer and far
    /// below the map; all of it exists only while the page is open.
    /// <para>The bold page (<see cref="Open"/>): his detailed model in the page's own light (<see cref="ResultFigureLook"/>) on a clear background, cheering once and then turning round slowly
    /// after a win, beaten and facing us after a loss (<see cref="ResultFigure"/>). A class without those clips, and a draw, show the
    /// still picture.</para>
    /// <para>The wood page (<see cref="Show"/>): a stone plinth under a hanging cloth in the team colour, and a slow turn. The clips are
    /// found by name (<see cref="Victory"/>, <see cref="Defeat"/>) and loop; a model without them stands in its idle clip.</para>
    /// With no graphics device (tests) nothing is built.
    /// </summary>
    public sealed class ResultStage
    {
        public const string Victory = "Victory", Defeat = "Defeat";
        /// <summary>Degrees a second.</summary>
        public const float TurnSpeed = 18f;
        const int Layer = ClassPreview.Layer;
        const float Fov = 24f;
        /// <summary>The camera stands this far to the side of the sun, so the light falls over its shoulder and still models the face.</summary>
        const float BesideSun = 32f;
        static readonly Vector3 Origin = new Vector3(-5000f, -800f, -5000f);

        GameObject _rig;
        UnityEngine.Camera _cam;
        RenderTexture _rt;
        ModelView _fighter;
        string _clip;
        double _seconds;
        float _yaw;

        public Texture Texture => _rt;
        public bool Built => _rig != null;
        public string Clip => _clip;
        /// <summary>How long he has been on the page, and how far round he is, in degrees (tests).</summary>
        public double Seconds => _seconds;
        public float Yaw => _yaw;

        /// <summary>The clip for this end of the match (pure): the win or the lose clip if the model has it, else idle. A draw is idle.</summary>
        public static string ClipFor(MatchResult winner, TeamId mine, Func<string, bool> has)
        {
            string want = winner == MatchResult.Azure || winner == MatchResult.Crimson
                ? (winner == MatchResult.Azure) == (mine == TeamId.Azure) ? Victory : Defeat : ArtMapping.Idle;
            return has(want) ? want : ArtMapping.Idle;
        }

        // ---- the bold page

        public const string VictoryLoop = "VictoryLoop", DefeatLoop = "DefeatLoop";
        /// <summary>He stands still this long at the start of the loop, turns once in TurnSeconds, and stands still again: three loops
        /// of the clip in all, so the pose and the turn come round together. RampSeconds: how long he takes to get going and to stop.</summary>
        public const double StillSeconds = 0.6, TurnSeconds = 8.2, RampSeconds = 1.3, RoundSeconds = 9.6;
        /// <summary>The camera: this far from him, this high, looking at a point this far up his axis, and this far round to his left.</summary>
        public const float Away = 6.4f, EyeHeight = 0.3f, LookHeight = 1.42f, AsideDeg = 12f;
        /// <summary>The page gives his files this long; after that it shows the still picture and stays with it.</summary>
        public const float PatienceSeconds = 1.5f;

        /// <summary>Where he stands on the 1920 x 1080 page: his axis, the ground line, one metre in page pixels, and the part of the
        /// page his picture covers (the room build_victory.py measured, and some to spare).</summary>
        public readonly struct Spot
        {
            public readonly float AxisX, GroundY, Metre;
            public readonly Rect Picture;
            public Spot(float axisX, float groundY, float metre, float left, float right, float up, float down)
            {
                AxisX = axisX;
                GroundY = groundY;
                Metre = metre;
                Picture = new Rect(axisX - left, groundY - up, left + right, up + down);
            }
            /// <summary>The same without what lies past the left edge of a screen that shows this many page pixels beside the page (pure).</summary>
            public Spot Seen(float beside)
            {
                float from = Mathf.Max(Picture.xMin, -Mathf.Max(0f, Mathf.Ceil(beside)));
                return new Spot(AxisX, GroundY, Metre, AxisX - from, Picture.xMax - AxisX, GroundY - Picture.yMin, Picture.yMax - GroundY);
            }
        }
        public static readonly Spot Win = new Spot(326f, 1012f, 368f, 530f, 470f, 1000f, 48f), Loss = new Spot(375f, 1012f, 350f, 590f, 390f, 800f, 48f);
        public static Spot SpotFor(bool won) => won ? Win : Loss;

        /// <summary>
        /// Where a class stands on the page so that everything he swings or throws stays on it and off its boxes, all the way round. One row
        /// a class and ending, copied from the "stand" part of the report build_victory.py leaves (page_room.py works it out; a test compares).
        /// Page pixels and seconds. Metre: his size. Axis: the middle of his turn. Aside, Away: how far he stands from that middle, in metres,
        /// to the page's right and into it, while he faces us. His entrance starts at the size Small with himself at Start, holds until Hold
        /// and has moved in by Until, like a camera coming closer once the swing is over.
        /// </summary>
        public readonly struct Stand
        {
            public readonly float Metre, Axis, Aside, Away, Small, Start, Hold, Until;
            public Stand(float metre, float axis, float aside, float away, float small, float start, float hold, float until)
            {
                Metre = metre;
                Axis = axis;
                Aside = aside;
                Away = away;
                Small = small;
                Start = start;
                Hold = hold;
                Until = until;
            }

            /// <summary>His own axis on the page and his size against Metre, this long after the page opened and this far round (pure).</summary>
            public void At(double seconds, float yaw, out float axis, out float size)
            {
                float y = -yaw * Mathf.Deg2Rad;   // the kit counts its turns the other way round from Unity
                float x = Mathf.Clamp01(((float)seconds - Hold) / Mathf.Max(0.01f, Until - Hold)), e = x * x * (3f - 2f * x);
                size = Small + (1f - Small) * e;
                axis = Mathf.Lerp(Start, Axis + Metre * (Aside * Mathf.Cos(y) - Away * Mathf.Sin(y)), e);
            }

            /// <summary>The most page there ever is to the left of his axis, at his full size (pure).</summary>
            public float Reach(float beside) => Mathf.Max((Start + beside) / Small, Axis + Metre * Mathf.Sqrt(Aside * Aside + Away * Away) + beside);
        }

        public static Stand StandOf(bool won, ClassId cls)
        {
            switch (cls)
            {
                case ClassId.Warrior: return won ? new Stand(364f, 328f, -0.1f, 0.15f, 0.72f, 356f, 0.5f, 1.2f) : new Stand(314f, 367f, 0f, 0f, 0.88f, 377f, 1.1f, 1.8f);
                case ClassId.Miner: return won ? new Stand(352f, 346f, 0.25f, 0.05f, 0.88f, 438f, 0.8f, 1.4f) : new Stand(334f, 419f, 0f, 0f, 0.8f, 445f, 0.3f, 0.9f);
                case ClassId.Farmer: return won ? new Stand(368f, 326f, 0f, 0f, 1f, 351f, 0f, 0.6f) : new Stand(350f, 375f, 0f, 0f, 1f, 375f, 0f, 0.1f);
                case ClassId.Demolitions: return won ? new Stand(357f, 337f, 0.1f, -0.3f, 1f, 374f, 0f, 0.1f) : new Stand(350f, 375f, 0f, 0f, 0.96f, 433f, 0.9f, 1.5f);
                case ClassId.Builder: return won ? new Stand(320f, 328f, 0.1f, 0.05f, 0.9f, 450f, 0.6f, 1.2f) : new Stand(320f, 375f, 0f, 0f, 0.92f, 449f, 0.3f, 0.9f);
                case ClassId.Healer: return won ? new Stand(348f, 353f, -0.05f, -0.25f, 1f, 336f, 0f, 0.1f) : new Stand(350f, 375f, 0f, 0f, 1f, 375f, 0f, 0.1f);
                // nobody's numbers yet: small enough for any swing so far
                default: return won ? new Stand(280f, 340f, 0f, 0f, 0.85f, 380f, 0.6f, 1.2f) : new Stand(280f, 400f, 0f, 0f, 1f, 400f, 0f, 0.1f);
            }
        }

        /// <summary>The part of him that is drawn, at his full size on this page.</summary>
        public static Spot SpotFor(bool won, ClassId cls, float beside)
        {
            Spot s = SpotFor(won);
            Stand at = StandOf(won, cls);
            float left = Mathf.Min(s.AxisX - s.Picture.xMin, Mathf.Ceil(at.Reach(beside)));
            return new Spot(s.AxisX, s.GroundY, at.Metre, left, s.Picture.xMax - s.AxisX, s.GroundY - s.Picture.yMin, s.Picture.yMax - s.GroundY);
        }

        /// <summary>Where a picture goes on the page when his axis is here and he is this size, feet on the ground line (pure).</summary>
        public static Rect PlaceOf(in Spot s, float axis, float size) =>
            new Rect(axis + (s.Picture.xMin - s.AxisX) * size, s.GroundY + (s.Picture.yMin - s.GroundY) * size, s.Picture.width * size, s.Picture.height * size);

        /// <summary>Where his picture goes on the page now, his axis, and his size against the full one.</summary>
        public Rect Place { get { Now(out float axis, out float size); return PlaceOf(_spot, axis, size); } }
        public float AxisX { get { Now(out float axis, out _); return axis; } }
        void Now(out float axis, out float size) => StandOf(_won, _cls).At(_seconds, _yaw, out axis, out size);
        /// <summary>How much of the screen lies beside the 1920 wide page, on each side, in page pixels: 0 but on a very wide screen.</summary>
        public float Beside;
        Spot _spot;

        /// <summary>He won, or his team lost; a draw is neither (pure).</summary>
        public static bool Decided(MatchResult r) => r == MatchResult.Azure || r == MatchResult.Crimson;
        public static bool Won(MatchResult r, TeamId mine) => Decided(r) && (r == MatchResult.Azure) == (mine == TeamId.Azure);

        /// <summary>How far round he is, in degrees, this long after the loop began: 0 down to -360, toward his own left (pure).</summary>
        public static float TurnAt(double loopSeconds)
        {
            if (loopSeconds <= 0) return 0f;
            double s = loopSeconds % RoundSeconds - StillSeconds, top = 360 / (TurnSeconds - RampSeconds);
            if (s <= 0 || s >= TurnSeconds) return 0f;
            double left = TurnSeconds - s;
            return -(float)(s < RampSeconds ? top * s * s / (2 * RampSeconds) : left < RampSeconds ? 360 - top * left * left / (2 * RampSeconds) : top * (s - RampSeconds * 0.5));
        }

        /// <summary>The camera's window onto a spot's picture, at distance 1: left, right, bottom, top (pure). The camera looks at the
        /// middle of a much taller picture; only the part he needs is drawn.</summary>
        public static Vector4 Window(in Spot s)
        {
            float focal = s.Metre * Mathf.Sqrt(Away * Away + (LookHeight - EyeHeight) * (LookHeight - EyeHeight));
            float ground = focal * Mathf.Tan(Mathf.Atan2(LookHeight - EyeHeight, Away) + Mathf.Atan2(EyeHeight, Away));   // from the middle down to his feet
            return new Vector4(s.Picture.xMin - s.AxisX, s.Picture.xMax - s.AxisX, s.GroundY - s.Picture.yMax - ground, s.GroundY - s.Picture.yMin - ground) / focal;
        }

        /// <summary>His picture in real pixels: twice as fine as the screen, so the page's own drawing averages four into one and every edge
        /// and line is smooth. No quality level has smooth edges of its own (the pipelines draw one sample a pixel), and Low draws every
        /// camera at three quarters of its size: this covers both. No taller than TallestPx, about 1.5 times a 4K screen (pure).</summary>
        public const int TallestPx = 3200;
        public const float Finer = 2f;
        /// <summary>And no more pixels than this in all: 54 MB with their depth.</summary>
        public const float MostPixels = 9400000f;
        public static Vector2Int PixelsFor(in Spot s, float scale)
        {
            float k = Mathf.Min(Mathf.Max(scale, 0.25f) * Finer, TallestPx / s.Picture.height, Mathf.Sqrt(MostPixels / (s.Picture.width * s.Picture.height)));
            return new Vector2Int(Mathf.CeilToInt(s.Picture.width * k), Mathf.CeilToInt(s.Picture.height * k));
        }

        /// <summary>What the picture takes on the graphics card: colour and depth (pure).</summary>
        public static long PictureBytes(Vector2Int px) => (long)px.x * px.y * (4 + 2);

        /// <summary>Closed: nothing asked for. Waiting: his files are on their way. Live: he is there. Still: show the picture.</summary>
        public enum Showing { Closed, Waiting, Live, Still }
        public Showing State { get; private set; }

        ClassId _cls;
        TeamId _team;
        bool _won;
        float _waited;
        double _first;
        Transform _footL, _footR;
        float _footRest;
        LiveFaces.Mood _mood;
        ResultFigureLook _look;

        // ---- getting ready in the last seconds of the match, one small thing at a time

        /// <summary>What is ready behind the match: nothing, his files asked for, then one part a step. Ready: the page only has to show him.</summary>
        public enum Part { None, Files, Paint, Body, Light, Picture, Draw, Ready, Missing }
        public Part Got { get; private set; }
        /// <summary>Frames between two steps, so no two of them meet.</summary>
        public const int StepFrames = 6;
        int _wait;
        readonly System.Text.StringBuilder _took = new System.Text.StringBuilder();

        /// <summary>Called every frame of the last seconds: takes at most one step. Nothing of it is seen, and the match goes on.</summary>
        public void Rehearse(ClassId cls, TeamId team, float scale, int every = StepFrames)
        {
            if (!Application.isPlaying || !HasGraphics || !ResultFigure.On || State != Showing.Closed) return;
            if (Got != Part.None && (cls != _cls || team != _team)) Clear();   // he changed class: start again with the new one
            if (Got == Part.Draw) _cam.enabled = false;   // it has drawn its one picture
            if (Got >= Part.Ready || --_wait > 0) return;
            _wait = every;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            Step(cls, team, scale);
            if (Got == Part.Files && ResultFigure.Loading) return;
            _took.Append(' ').Append(Got).Append(' ').Append(((System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
            if (Got >= Part.Ready) MeasuredLine.Log("[CM.Results] the page's fighter got ready behind the match, ms:" + _took);
        }

        void Step(ClassId cls, TeamId team, float scale)
        {
            switch (Got)
            {
                case Part.None:
                    _cls = cls;
                    _team = team;
                    _won = true;   // the bigger of the two pictures
                    _took.Clear();
                    ResultFigure.Want(cls);
                    Got = Part.Files;
                    return;
                case Part.Files:
                    if (ResultFigure.Loading) return;
                    Got = ResultFigure.Entry == null || !MakePaint(ResultFigure.Entry) ? Part.Missing : Part.Paint;
                    return;
                case Part.Paint:
                    MakeBody(ResultFigure.Entry);
                    Got = Part.Body;
                    return;
                case Part.Body:
                    MakeLight();
                    Got = Part.Light;
                    return;
                case Part.Light:
                    Got = FitPicture(scale) ? Part.Picture : Part.Missing;
                    return;
                case Part.Picture:
                    _cam.enabled = true;   // one real picture: whatever the graphics card still has to build for him, it builds now
                    Got = Part.Draw;
                    return;
                case Part.Draw:
                    Got = Part.Ready;
                    return;
            }
        }

        /// <summary>The match is over and the page comes next: his files start loading.</summary>
        public static void Prepare(ClassId cls, MatchResult winner)
        {
            if (ResultFigure.On && Decided(winner)) ResultFigure.Want(cls);
        }

        /// <summary>The bold page opened. scale: screen pixels to a page pixel.</summary>
        public Showing Open(ClassId cls, TeamId team, MatchResult winner, float scale)
        {
            bool ready = Got == Part.Ready && _cls == cls && _team == team;
            if (!ready) Clear();   // not Release: the files Prepare asked for are for this
            if (!Application.isPlaying || !HasGraphics || !ResultFigure.On || !Decided(winner))
            {
                GiveUp();
                return State;
            }
            _cls = cls;
            _team = team;
            _won = Won(winner, team);
            _waited = 0f;
            State = Showing.Waiting;
            ResultFigure.Want(cls);
            Arrive(scale);
            MeasuredLine.Log("[CM.Results] the page opened, its fighter " + (ready ? "ready" : "not ready") + " beforehand");
            return State;
        }

        void Arrive(float scale)
        {
            if (ResultFigure.Loading) return;
            ArtEntry e = ResultFigure.Entry;
            if (e == null || e.Clip(_won ? Victory : Defeat) == null || e.Clip(_won ? VictoryLoop : DefeatLoop) == null)
            {
                GiveUp();
                return;
            }
            if (Got != Part.Ready)
            {
                if (!MakePaint(e))
                {
                    GiveUp();
                    return;
                }
                MakeBody(e);
                MakeLight();
            }
            Got = Part.Ready;
            Begin();
            if (!FitPicture(scale))
            {
                GiveUp();
                return;
            }
            _cam.enabled = true;
            State = Showing.Live;
            MeasuredLine.Log("[CM.Results] on the page: " + e.Key + ", " + (e.Paint != null ? "the detailed model" : "the match's model") + ", team " + _team + ", " + (_won ? "won" : "lost") +
                ", " + StandOf(_won, _cls).Metre.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " px a metre, picture " + _rt.width + " x " + _rt.height);
        }

        void GiveUp()
        {
            Release();
            State = Showing.Still;
            MeasuredLine.Log("[CM.Results] on the page: the still picture of the " + _cls + ", team " + _team);
        }

        bool MakePaint(ArtEntry e)
        {
            _look = new ResultFigureLook();
            return _look.Paint(e, ArtMapping.Spec(e.Key), _team);
        }

        void MakeBody(ArtEntry e)
        {
            _rig = new GameObject("Result Figure");
            _rig.transform.position = Origin;
            _fighter = new ModelView(e, _rig.transform, "Result " + e.Key);
            _look.Dress(_fighter);
            _fighter.SetActive(true);
            _fighter.SetLiveFace(true);
            SetLayer(_fighter.Root.transform);
            // what he throws leaves the box Unity keeps for a still model, and his shadows are drawn before any camera has looked at him
            foreach (Renderer r in _fighter.Renderers) if (r is SkinnedMeshRenderer s) s.updateWhenOffscreen = true;
            _footL = _fighter.Bone("foot.l");
            _footR = _fighter.Bone("foot.r");
            _footRest = _footL != null && _footR != null ? Mathf.Min(_footL.position.y, _footR.position.y) - Origin.y : 0f;
            Begin();
        }

        /// <summary>He stands at the first moment of his entrance.</summary>
        void Begin()
        {
            _clip = _won ? Victory : Defeat;
            _first = _fighter.ClipLength(_clip);
            _seconds = 0;
            _mood = default;
            PoseFigure(0f);
        }

        void MakeLight()
        {
            var go = new GameObject("Result Figure Camera");
            go.transform.SetParent(_rig.transform, false);
            Vector3 from = Quaternion.Euler(0f, -AsideDeg, 0f) * new Vector3(0f, 0f, Away) + Vector3.up * EyeHeight;   // he faces +z; his left is -x
            go.transform.localPosition = from;
            go.transform.localRotation = Quaternion.LookRotation(Vector3.up * LookHeight - from, Vector3.up);
            _cam = go.AddComponent<UnityEngine.Camera>();
            _cam.enabled = false;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = ResultFigureLook.Ink;   // clear, in the colour of his line: the half-covered pixels round him blend into the page
            _cam.cullingMask = 1 << Layer;
            _cam.nearClipPlane = 2f;
            _cam.farClipPlane = 12f;
            _cam.allowHDR = false;   // the high-range colour buffer has no room for "clear"
            CameraExtensions.GetUniversalAdditionalCameraData(_cam).renderShadows = false;   // his shadows are his own (ResultFigureLook)
            _look.Light(_fighter, _cam, Origin);
        }

        /// <summary>Gives the camera a picture of the size the screen needs now; nothing happens while it has one. False: it cannot be had.</summary>
        bool FitPicture(float scale)
        {
            Spot spot = SpotFor(_won, _cls, Beside);
            Vector2Int px = PixelsFor(spot, scale);
            if (_rt != null && _rt.width == px.x && _rt.height == px.y && _spot.Picture == spot.Picture) return true;
            DropPicture();
            _spot = spot;
            Vector4 w = Window(spot) * _cam.nearClipPlane;
            _cam.projectionMatrix = Matrix4x4.Frustum(w.x, w.y, w.z, w.w, _cam.nearClipPlane, _cam.farClipPlane);
            _rt = PagePicture.Make("Result Figure", px.x, px.y, 16, 1);
            if (_rt == null)
            {
                _cam.enabled = false;   // without its picture it would draw over the screen
                return false;
            }
            _rt.filterMode = FilterMode.Bilinear;
            _rt.wrapMode = TextureWrapMode.Clamp;
            _cam.targetTexture = _rt;
            return true;
        }

        void DropPicture()
        {
            if (_cam != null) _cam.targetTexture = null;
            PagePicture.Drop(_rt);
            _rt = null;
        }

        /// <summary>A frame of the bold page.</summary>
        public void Tick(float dt, float scale)
        {
            if (State == Showing.Waiting)
            {
                _waited += dt;
                Arrive(scale);
                if (State == Showing.Waiting && _waited > PatienceSeconds) GiveUp();
                return;   // a long frame that built him is not taken off his entrance
            }
            if (State != Showing.Live || _fighter == null) return;
            if (!FitPicture(scale))
            {
                GiveUp();   // the window changed its size and there is no room for the new picture
                return;
            }
            _seconds += Mathf.Min(dt, 0.1f);
            PoseFigure(Mathf.Min(dt, 0.1f));
        }

        void PoseFigure(float dt)
        {
            double loop = _seconds - _first;
            _clip = loop < 0 ? (_won ? Victory : Defeat) : _won ? VictoryLoop : DefeatLoop;
            _yaw = _won && !UiMotion.Reduced ? TurnAt(loop) : 0f;
            _fighter.SetFacing(Quaternion.Euler(0f, _yaw, 0f));
            _fighter.BeginPose();
            _fighter.Pose(_clip, loop < 0 ? _seconds : loop, 1f, loop >= 0);
            _fighter.Evaluate();
            _look.Shine(_clip, loop < 0 ? _seconds : loop);
            if (!_fighter.HasLiveFace) return;
            _mood.Cheer = Mathf.MoveTowards(_mood.Cheer, _won ? 1f : 0f, dt / LiveFaces.OutSeconds);
            FacePose face = LiveFaces.Pose(_fighter.Spec.LiveFace, LocalSeat.Actor, _seconds, in _mood);
            if (!_won)
            {
                // beaten: heavy lids, eyes on the floor, and the mouth of a hard hit (the face at rest smiles a little)
                face.Hurt = 0.8f;
                face.LookDown += 8f;
                face.Upper = Mathf.Max(face.Upper, 0.3f);
            }
            _fighter.PoseFace(in face);
        }

        /// <summary>His shadow on the page: its middle from his axis and its width, in page pixels, and how strong it is, 1 with his feet on
        /// the ground down to 0. false while there is nobody.</summary>
        public bool Shadow(out float middle, out float width, out float strength)
        {
            middle = width = strength = 0f;
            if (State != Showing.Live || _footL == null || _footR == null || _cam == null) return false;
            Now(out _, out float size);
            Vector3 right = _cam.transform.right, l = _footL.position - _rig.transform.position, r = _footR.position - _rig.transform.position;
            ShadowOf(Vector3.Dot(l, right), Vector3.Dot(r, right), Mathf.Min(l.y, r.y) - _footRest, StandOf(_won, _cls).Metre * size, out middle, out width, out strength);
            return true;
        }

        /// <summary>The same from his two feet (metres to the right of his axis) and how far the lower one is off the ground (pure).</summary>
        public static void ShadowOf(float footL, float footR, float lift, float metre, out float middle, out float width, out float strength)
        {
            float air = Mathf.Clamp01(lift / 0.5f);
            middle = (footL + footR) * 0.5f * metre;
            width = (Mathf.Abs(footL - footR) + 0.75f) * metre * (1f - 0.45f * air);
            strength = 1f - 0.6f * air;
        }

        // ---- both pages

        static bool HasGraphics => PagePicture.HasGraphics;

        /// <summary>Builds the stage for this fighter; false when there is nothing to show. w, h: the size of its picture on the page.</summary>
        public bool Show(ClassId cls, TeamId team, MatchResult winner, float w, float h)
        {
            Release();
            if (!Application.isPlaying || !HasGraphics) return false;
            ArtCatalog cat = ArtCatalog.Load();
            string key = ArtMapping.ClassModel(cls);
            ArtEntry e = cat != null && key != null ? cat.Find(key) : null;
            if (e == null || ArtMapping.Spec(key) == null) return false;

            _rig = new GameObject("Result Stage");
            _rig.transform.position = Origin;
            _rig.transform.rotation = Quaternion.Euler(0f, LitYaw(), 0f);
            // the camera looks along the rig's -z; the fighter faces +z, toward it
            string cloth = team == TeamId.Azure ? Palette.Azure : Palette.Crimson;
            Prim(PrimitiveType.Cylinder, "Plinth", new Vector3(0f, -0.16f, 0f), new Vector3(2.5f, 0.16f, 2.5f), Palette.Stone);
            Prim(PrimitiveType.Cylinder, "Step", new Vector3(0f, -0.42f, 0f), new Vector3(3.1f, 0.12f, 3.1f), Palette.Stone);
            Prim(PrimitiveType.Cube, "Cloth", new Vector3(0f, 1.9f, -1.9f), new Vector3(2.1f, 4.6f, 0.05f), cloth);

            _fighter = new ModelView(e, _rig.transform, "Result " + key);
            _fighter.SetMaterial(ArtMaterials.ForTeam(_fighter.Spec, team));
            _fighter.SetActive(true);
            HeldWeapon kind = WeaponProps.Plan(cls, _fighter.Spec);
            if (kind != HeldWeapon.None)
                WeaponProps.Attach(_fighter.Bone(WeaponProps.HandBone) ?? _fighter.Bone(WeaponProps.HandBoneFallback), kind, team, cat);
            SetLayer(_fighter.Root.transform);
            _clip = ClipFor(winner, team, _fighter.HasClip);
            _seconds = 0;
            _yaw = -24f;
            Pose();

            _rt = PagePicture.Make("Result Stage", Mathf.RoundToInt(w * 1.5f), Mathf.RoundToInt(h * 1.5f), 24, 4);
            if (_rt == null)
            {
                Release();
                return false;
            }
            var go = new GameObject("Result Stage Camera");
            go.transform.SetParent(_rig.transform, false);
            _cam = go.AddComponent<UnityEngine.Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = CMTokens.ParseHex("#4A3350");
            _cam.cullingMask = 1 << Layer;
            _cam.fieldOfView = Fov;
            _cam.nearClipPlane = 0.1f;
            _cam.farClipPlane = 40f;
            _cam.targetTexture = _rt;
            CameraExtensions.GetUniversalAdditionalCameraData(_cam).renderShadows = false;   // the cheap picture: no second shadow map
            Frame(w / h);
            return true;
        }

        /// <summary>The rig's turn that puts the sun beside the camera.</summary>
        static float LitYaw() => RenderSettings.sun == null ? 0f : SunYaw() + BesideSun;

        /// <summary>Which way the sun is, seen from the fighter, in degrees round.</summary>
        static float SunYaw()
        {
            Light sun = RenderSettings.sun;
            if (sun == null) return 0f;
            Vector3 to = -sun.transform.forward;   // from the fighter toward the light
            return Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        }

        /// <summary>Room for the whole fighter and for arms thrown up, from slightly above.</summary>
        void Frame(float aspect)
        {
            float tall = 1.6f, wide = 1.2f;
            foreach (Renderer r in _fighter.Renderers)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                tall = Mathf.Max(tall, r.bounds.max.y - Origin.y);
                wide = Mathf.Max(wide, Mathf.Max(r.bounds.size.x, r.bounds.size.z));
            }
            tall = Mathf.Min(tall, 3f);
            wide = Mathf.Min(wide, 3f);
            float dist = Distance(tall, wide, aspect);
            var at = new Vector3(0f, tall * 0.5f + 0.05f, 0f);
            Vector3 from = at + new Vector3(0f, dist * 0.14f, dist);
            _cam.transform.localPosition = from;
            _cam.transform.localRotation = Quaternion.LookRotation(at - from, Vector3.up);
        }

        /// <summary>How far away the camera stands so that the fighter, a third more above and a little at the sides fits (pure).</summary>
        public static float Distance(float tall, float wide, float aspect)
        {
            float half = Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);
            return Mathf.Max(tall * 1.5f * 0.5f / half, wide * 1.15f * 0.5f / (half * aspect)) + wide * 0.5f;
        }

        void Prim(PrimitiveType type, string name, Vector3 at, Vector3 scale, string hex)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Collider col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);
            go.transform.SetParent(_rig.transform, false);
            go.transform.localPosition = at;
            go.transform.localScale = scale;
            go.layer = Layer;
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = ToonMaterials.Prop(hex);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static void SetLayer(Transform t)
        {
            t.gameObject.layer = Layer;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i));
        }

        public void Tick(float dt)
        {
            if (_fighter == null) return;
            _seconds += dt;
            _yaw = Mathf.Repeat(_yaw + TurnSpeed * dt, 360f);
            Pose();
        }

        void Pose()
        {
            _fighter.SetFacing(Quaternion.Euler(0f, _yaw, 0f));
            _fighter.BeginPose();
            _fighter.Pose(_clip, _seconds, 1f, true);
            _fighter.Evaluate();
        }

        /// <summary>The page closed: the model, the camera, the picture and the files are gone, whatever had arrived.</summary>
        public void Release()
        {
            Clear();
            ResultFigure.Drop();   // last: nothing plays the clips any more
        }

        void Clear()
        {
            _look?.Release();
            _look = null;
            if (_fighter != null) _fighter.Dispose();
            _fighter = null;
            Got = Part.None;
            _wait = 0;
            _clip = null;
            _seconds = 0;
            _footL = _footR = null;
            DropPicture();
            _cam = null;
            if (_rig != null) UnityEngine.Object.Destroy(_rig);
            _rig = null;
            State = Showing.Closed;
        }
    }
}
