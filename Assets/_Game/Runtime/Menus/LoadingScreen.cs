using System;
using System.Collections;
using System.Collections.Generic;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Dressing;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Menus
{
    /// <summary>The real loading steps, in order (gap list DG-13).</summary>
    public enum LoadStep { World = 0, Dressing = 1, Views = 2, WarmUp = 3 }

    /// <summary>
    /// The loading screen (DG-13): full-bleed key art (KeyArt, or Resources "UI/KeyArt/loading"; without art, a sky
    /// gradient and the logo), one lore line and one gameplay tip from the words pack (DG-04, built-in fallbacks), the
    /// controls card for the device used last, and a progress bar driven by the real steps: World, Dressing, Views,
    /// WarmUp (frames rendered behind the opaque screen so the first match frames do not hitch). Progress is the sum of
    /// finished step weights plus the current step's fraction, and is a running maximum, so it never goes backward; the
    /// bar eases toward it. Finish hides the screen once the bar is full and it has been up at least MinSeconds (1.2 s).
    /// <para>Game flow use: Show(seed), then Report / Complete per step (or Run a list of step coroutines), then Finish.
    /// On main without the game flow, player builds show it on boot (ShowOnBoot) and watch the boot's own steps.</para>
    /// Screen Space - Camera canvas, sorting order 60 (above every menu); survives scene loads while open.
    /// </summary>
    public sealed class LoadingScreen : MonoBehaviour
    {
        public const float MinSeconds = 1.2f;
        /// <summary>Play Now and Play again: the screen stays only as long as the build (plus the bar's short fill).</summary>
        public const float QuickMinSeconds = 0.35f;
        public const float FadeOutSeconds = 0.2f;
        public const int WarmUpFrames = 4;
        /// <summary>perf-smooth-1: the longest the WarmUp step waits for ShaderWarmup.Done.</summary>
        public const float WarmUpWaitSeconds = 4f;
        /// <summary>A watched boot step that never reports is completed after this (the screen never hangs).</summary>
        public const float StepTimeoutSeconds = 6f;
        /// <summary>perf-title-start: the screen fades only after SettleFrames frames in a row of at most
        /// SettleFrameSeconds each (the scene activation, the first draws and the build's garbage stay behind it), or
        /// SettleWaitSeconds after Finish at the latest (a hidden or throttled window never holds the screen up).</summary>
        public const int SettleFrames = 8;
        public const float SettleFrameSeconds = 0.05f;
        /// <summary>a1-faster-start S2: was 1.5 s. The calm frames are still the real exit; this is only the bound, and from
        /// here on it lets the screen go on a frame that is not a spike (at most SettleSpikeSeconds).</summary>
        public const float SettleWaitSeconds = 0.5f;
        /// <summary>a1 S2: a frame longer than this is a hitch: the shorter bound never lets the screen go on one.</summary>
        public const float SettleSpikeSeconds = 0.1f;
        /// <summary>a1 S2: the old bound, kept for a window that never calms (hidden or throttled): it goes then whatever the frame.</summary>
        public const float SettleHardCapSeconds = 1.5f;

        /// <summary>Consecutive calm frames after this frame (pure; tests).</summary>
        public static int CalmFrames(int calm, float dtSeconds) => dtSeconds <= SettleFrameSeconds ? calm + 1 : 0;
        /// <summary>Whether the screen may start its fade (pure; tests).</summary>
        public static bool Settled(int calmFrames, float secondsSinceFinish) => Settled(calmFrames, secondsSinceFinish, 0f);

        /// <summary>a1 S2: the same, knowing the last frame's length: after the short bound only on a frame that is not a spike,
        /// after the hard cap always (pure; tests).</summary>
        public static bool Settled(int calmFrames, float secondsSinceFinish, float lastFrameSeconds) =>
            calmFrames >= SettleFrames ||
            (secondsSinceFinish >= SettleWaitSeconds && lastFrameSeconds <= SettleSpikeSeconds) ||
            secondsSinceFinish >= SettleHardCapSeconds;

        /// <summary>Share of the bar per step (sums to 1).</summary>
        public static readonly float[] Weights = { 0.35f, 0.1f, 0.05f, 0.5f };
        /// <summary>The line under the bar per step (no technology names).</summary>
        public static readonly string[] StepLabels = { "RAISING THE BASIN", "DRESSING THE WORLD", "WAKING THE BANNERS", "WARMING UP" };

        /// <summary>perf-smooth-1: each step label with 0 to 3 trailing dots, cached (the animated dots never allocate).</summary>
        static readonly string[][] StepDots = BuildDots();

        static string[][] BuildDots()
        {
            var a = new string[StepLabels.Length][];
            for (int i = 0; i < StepLabels.Length; i++)
                a[i] = new[] { StepLabels[i], StepLabels[i] + " .", StepLabels[i] + " . .", StepLabels[i] + " . . ." };
            return a;
        }

        /// <summary>The step line for a step and time: the label with dots that cycle three times a second (pure; tests).</summary>
        public static string StepLine(LoadStep step, float seconds)
        {
            int s = Mathf.Clamp((int)step, 0, StepDots.Length - 1);
            int d = ((int)Mathf.Floor(Mathf.Max(0f, seconds) * 3f)) % 4;
            return StepDots[s][d];
        }

        /// <summary>The tip's fade-in alpha after the screen opened (0.6 s ease; pure; tests).</summary>
        public static float TipAlpha(float openSeconds) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(openSeconds / 0.6f));

        /// <summary>Player builds show it on boot until the game flow takes over (set false there).</summary>
        public static bool ShowOnBoot
        {
            get => _bootOverride ?? false;   // integration batch 2: the game flow shows it (GameFlow.BeginMatch), never the boot
            set => _bootOverride = value;
        }

        static bool? _bootOverride;

        /// <summary>
        /// The game flow shows the screen from Play / Play again until the new world has drawn (GameFlow.BeginMatch,
        /// FlowDirector). Off in batch mode (gates and tests start matches back to back and never look at it).
        /// </summary>
        public static bool UseInFlow
        {
            get => _flowOverride ?? !Application.isBatchMode;
            set => _flowOverride = value;
        }

        static bool? _flowOverride;

        /// <summary>Opens the screen for a match that is about to load; it waits (bar at zero) until WatchBuilt.</summary>
        public static LoadingScreen ShowForMatch(int seed) => ShowForMatch(seed, null, false);

        /// <summary>
        /// As ShowForMatch(seed), naming the match speed (speedLine, e.g. "STANDARD SPEED · 1X"; null: none) and, quick, with
        /// the shorter minimum time on screen (QuickMinSeconds) for Play Now and Play again.
        /// </summary>
        public static LoadingScreen ShowForMatch(int seed, string speedLine, bool quick)
        {
            LoadingScreen s = Show(seed);
            s._watchBoot = false;
            s._minSeconds = quick ? QuickMinSeconds : MinSeconds;
            s.SpeedLine = speedLine ?? string.Empty;
            HudText.Set(s._speed, s.SpeedLine);
            return s;
        }

        /// <summary>The new scene's game exists: complete each step as the world, its dressing and its views report in.</summary>
        public static void WatchBuilt()
        {
            if (_instance == null || !_instance._open) return;
            _instance._watchBoot = true;
            _instance._stepStart = Time.unscaledTime;
        }

        /// <summary>The demo build's words: how to win and why there is an egg, and what the bar is doing.</summary>
        public const string DemoLine = "Getting the island ready";
        public static string DemoStory => Hud.FirstMinutes.On ? "Hold the hill to win.\nFeed the egg. It fights for you." : "Two teams. One hill. One egg.";
        /// <summary>The only keys a first match needs (action, word). The caps follow the player's own keys or pad. With MovesCorner, which waits for the owners, a second row has the
        /// two moves that nobody finds by himself, and the letters are a little smaller.</summary>
        public static (string action, string word)[] DemoKeys => Hud.MovesCorner.On ? AllKeys : ThreeKeys;
        static readonly (string action, string word)[] ThreeKeys = { ("Move", "Move"), ("Attack", "Swing"), ("Interact", "Pick up") };
        static readonly (string action, string word)[] AllKeys = { ("Move", "Move"), ("Attack", "Swing"), ("Interact", "Pick up"), ("Jump", "Jump"), ("Dodge", "Dash") };
        /// <summary>So many of them stand in the first row.</summary>
        const int FirstRow = 3;

        /// <summary>Key art for the slot; null = Resources "UI/KeyArt/loading", then the gradient and logo.</summary>
        public static Texture KeyArt;

        /// <summary>Lore line rect (1000 x 150, Ui 34) and tip rect (950 x 80, Ui 26) and the sizes they may shrink to.</summary>
        public const float LoreW = 1000f, LoreH = 150f, TipW = 950f, TipH = 80f;
        public const int LoreSize = 34, LoreMinSize = 22, TipSize = 26, TipMinSize = 18;

        static LoadingScreen _instance;
        public static LoadingScreen Instance => _instance;
        public static bool IsOpen => _instance != null && _instance._open;
        /// <summary>a1-faster-start S3: the screen covers everything (open, not fading, fully drawn): a long frame is not seen.</summary>
        public static bool Opaque => _instance != null && _instance._open && !_instance._closing && _instance._group != null && _instance._group.alpha >= 0.999f;
        public static event Action Hidden;
        /// <summary>a1-faster-start S4: the screen starts its fade (FadeOutSeconds before Hidden): the match may run from here.</summary>
        public static event Action Lifting;

        public Canvas Canvas { get; private set; }
        /// <summary>The progress target (running maximum of reports), 0..1.</summary>
        public float Target { get; private set; }
        /// <summary>The bar as drawn, 0..1; never decreases.</summary>
        public float Shown { get; private set; }
        public LoadStep CurrentStep { get; private set; }
        public string LoreLine { get; private set; } = "";
        public string Tip { get; private set; } = "";
        /// <summary>The match speed line under the tip ("" when none was given).</summary>
        public string SpeedLine { get; private set; } = "";
        /// <summary>The minimum time on screen for this opening (MinSeconds, or QuickMinSeconds for Play Now / Play again).</summary>
        public float MinimumSeconds => _minSeconds;
        public float OpenSeconds => _open || _closing ? Time.unscaledTime - _openedAt : 0f;
        public bool FinishRequested => _finish;
        public ControlsCard Controls { get; private set; }

        bool _open, _closing, _finish, _watchBoot;
        float _openedAt, _closeAt;
        readonly bool[] _done = new bool[4];
        readonly float[] _frac = new float[4];
        float _stepStart;
        int _warmFrames;
        int _calm;
        float _finishAt;
        Action _onHidden;
        CanvasGroup _group;
        RawImage _art;
        SkyGradient _sky;
        RawImage _logo, _backdrop;   // _backdrop: the demo build's painting, null in a normal build
        Text _lore, _tip, _step, _pct, _speed;
        float _minSeconds = MinSeconds;
        VectorShape _bar;
        bool _dirtyCard;

        // ---------------------------------------------------------------- static API

        /// <summary>Opens the screen (or returns the open one). seed picks the lore line and the tip.</summary>
        public static LoadingScreen Show(int seed = 0)
        {
            if (_instance == null)
            {
                var go = new GameObject("Loading Screen");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<LoadingScreen>();
            }
            _instance.Open(seed);
            return _instance;
        }

        /// <summary>Progress inside a step, 0..1; earlier steps count as done. Ignored when closed.</summary>
        public static void Report(LoadStep step, float fraction01)
        {
            if (_instance == null || !_instance._open) return;
            _instance.SetStep(step, Mathf.Clamp01(fraction01));
        }

        public static void Complete(LoadStep step) => Report(step, 1f);

        /// <summary>Every step done; hides when the bar is full and MinSeconds have passed, then calls onHidden.</summary>
        public static void Finish(Action onHidden = null)
        {
            if (_instance == null || !_instance._open)
            {
                onHidden?.Invoke();
                return;
            }
            for (int i = 0; i < 4; i++) _instance.SetStep((LoadStep)i, 1f);
            if (!_instance._finish) _instance._finishAt = Time.unscaledTime;
            _instance._finish = true;
            _instance._onHidden = onHidden;
        }

        /// <summary>
        /// Runs steps in order as coroutines (each yields while it works; set progress with Report as it goes) and
        /// finishes. A null entry completes its step at once. Start it with StartCoroutine on any live behaviour.
        /// </summary>
        public static IEnumerator Run(IList<Func<IEnumerator>> steps, Action onHidden = null)
        {
            for (int i = 0; i < 4; i++)
            {
                Func<IEnumerator> s = steps != null && i < steps.Count ? steps[i] : null;
                if (s != null)
                {
                    IEnumerator e = s();
                    while (e != null && e.MoveNext()) yield return e.Current;
                }
                Complete((LoadStep)i);
            }
            if (IsOpen) yield return WarmUp();
            Finish(onHidden);
        }

        /// <summary>The WarmUp step: lets the camera draw the new world WarmUpFrames times behind the screen.</summary>
        public static IEnumerator WarmUp()
        {
            // first-run-warm-1: also the first-run warm-up (whole-map render, each explosion once, audio, glyphs), bounded by
            // FirstRunWarm.BudgetSeconds; the bar follows it.
            Hud.Style.GlyphWarmup.WarmScene();
            FirstRunWarm.Begin();
            float t0 = Time.unscaledTime;
            for (int f = 1; f <= WarmUpFrames || (!FirstRunWarm.Done && Time.unscaledTime - t0 < WarmUpWaitSeconds); f++)
            {
                yield return null;
                Report(LoadStep.WarmUp, Mathf.Min((float)f / WarmUpFrames, FirstRunWarm.Done ? 1f : FirstRunWarm.Progress));
            }
        }

        /// <summary>How far the last step is (pure; tests): the warm-up by its share or its longest time, and on a computer's first match, as the other
        /// half, the look at how fast it draws (look -1 = none). Neither was counted: the bar stood full for seconds and nothing happened. Only Finish fills it.</summary>
        public static float WarmUpShare(int frames, float shaders, float firstRun, float look)
        {
            float warm = Mathf.Min(Mathf.Min((float)frames / WarmUpFrames, shaders), firstRun);
            return Mathf.Min(0.98f, look < 0f ? warm : 0.5f * warm + 0.5f * look);
        }

        /// <summary>Progress for a set of finished flags and fractions (pure; tests).</summary>
        public static float Progress(bool[] done, float[] frac)
        {
            float p = 0f;
            for (int i = 0; i < 4; i++) p += Weights[i] * (done[i] ? 1f : Mathf.Clamp01(frac[i]));
            return Mathf.Clamp01(p);
        }

        // ---------------------------------------------------------------- lifecycle

        void OnEnable()
        {
            if (_instance == null) _instance = this;
            ControlBindings.ActiveDeviceChanged += OnDevice;
            ControlBindings.BindingsChanged += OnBindings;
        }

        void OnDisable()
        {
            ControlBindings.ActiveDeviceChanged -= OnDevice;
            ControlBindings.BindingsChanged -= OnBindings;
        }

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        void OnDevice(ControlDevice d) => _dirtyCard = true;
        void OnBindings() => _dirtyCard = true;

        void Open(int seed)
        {
            Build();
            if (_open && !_closing) return;
            _open = true;
            _closing = false;
            _finish = false;
            _onHidden = null;
            _openedAt = Time.unscaledTime;
            _stepStart = _openedAt;
            for (int i = 0; i < 4; i++)
            {
                _done[i] = false;
                _frac[i] = 0f;
            }
            Target = 0f;
            Shown = 0f;
            _minSeconds = MinSeconds;
            SpeedLine = string.Empty;
            HudText.Set(_speed, SpeedLine);
            _warmFrames = 0;
            _calm = 0;
            CurrentStep = LoadStep.World;
            _bar.Fill01 = 0f;
            _group.alpha = 1f;
            Canvas.enabled = true;
            PickWords(seed);
            ApplyArt();
            ControlBindings.Sample();
            Controls.Refresh(ControlBindings.ActiveDevice);
            PlaceKeys();
            HudText.Set(_step, StepLabels[0]);
            HudText.Set(_pct, NumberCache.Int(0) + "%");
            MenuCanvas.UpdateScale(Canvas);
        }

        void PickWords(int seed)
        {
            var rng = new System.Random(seed != 0 ? seed : Environment.TickCount);
            IReadOnlyList<string> lore = LoreWords.LoreLines();
            IReadOnlyList<string> tips = LoreWords.Tips();
            LoreLine = lore.Count > 0 ? lore[rng.Next(lore.Count)] : "";
            Tip = tips.Count > 0 ? tips[rng.Next(tips.Count)] : "";
            HudText.Set(_lore, LoreLine);
            HudText.Set(_tip, Tip);
        }

        void SetStep(LoadStep step, float fraction)
        {
            int s = (int)step;
            for (int i = 0; i < s; i++) _done[i] = true;
            if (fraction >= 1f) _done[s] = true;
            else _frac[s] = Mathf.Max(_frac[s], fraction);
            Target = Mathf.Max(Target, Progress(_done, _frac));
            int cur = 0;
            while (cur < 3 && _done[cur]) cur++;
            if ((int)CurrentStep != cur)
            {
                CurrentStep = (LoadStep)cur;
                _stepStart = Time.unscaledTime;
                HudText.Set(_step, StepLabels[cur]);
            }
        }

        // ---------------------------------------------------------------- build

        void Build()
        {
            if (Canvas != null) return;
            Canvas = MenuCanvas.Make(transform, "Loading Canvas", 60, out RectTransform space);
            _group = Canvas.gameObject.AddComponent<CanvasGroup>();
            var root = (RectTransform)Canvas.transform;

            // Opaque base so nothing of the world shows through while it is being built.
            Image bg = MenuUi.Rt(root, "Base").gameObject.AddComponent<Image>();
            MenuUi.Stretch(bg.rectTransform);
            bg.color = CMTokens.VoidNavy.Color;
            bg.raycastTarget = true;
            bg.transform.SetAsFirstSibling();
            _sky = MenuUi.Rt(root, "Sky").gameObject.AddComponent<SkyGradient>();
            MenuUi.Stretch(_sky.rectTransform);
            _sky.Top = CMTokens.SkyTop.Color;
            _sky.Bottom = Color.Lerp(CMTokens.SkyHorizon.Color, CMTokens.VoidNavy.Color, 0.55f);
            _sky.raycastTarget = false;
            _sky.transform.SetSiblingIndex(1);
            _art = MenuUi.Rt(root, "Key Art").gameObject.AddComponent<RawImage>();
            MenuUi.Stretch(_art.rectTransform);
            _art.raycastTarget = false;
            _art.transform.SetSiblingIndex(2);
            // Bottom shade so the words and the bar read on any art.
            SkyGradient shade = MenuUi.Rt(root, "Shade").gameObject.AddComponent<SkyGradient>();
            MenuUi.Stretch(shade.rectTransform);
            shade.Top = CMTokens.WithAlpha(CMTokens.VoidNavy.Color, 0f);
            shade.Bottom = CMTokens.WithAlpha(CMTokens.VoidNavy.Color, 0.85f);
            shade.raycastTarget = false;
            shade.transform.SetSiblingIndex(3);

            using MenuLook.Scope look = MenuLook.BeginMenu();
            bool wood = MenuLook.Building;
            if (wood)
            {
                _backdrop = MenuLook.Backdrop(root, "bg-main");
                _backdrop.raycastTarget = false;
                _backdrop.transform.SetSiblingIndex(2);   // over the plain sky, under any key art
                shade.enabled = false;                    // the words sit on paper and wood instead
                if (MenuLook.Bold) BoldLook.Heroes(space);
                MenuLook.Put(space, "Story Paper", "paper", 84f, 498f, 760f, 104f);
                MenuUi.Label(space, "Story", CMTokens.Display, Hud.FirstMinutes.On ? 36 : 44, MenuLook.OnPaper, TextAnchor.MiddleCenter, 108f, 498f, 712f, 100f, DemoStory);
                BuildKeys(space);
                float x = 84f + MenuLook.Slide(770f, 498f);
                MenuLook.Put(space, "Line Paper", "paper", x, 770f, 760f, 104f);
                MenuUi.Label(space, "Line", CMTokens.Display, 51, MenuLook.OnPaper, TextAnchor.MiddleCenter, x + 24f, 770f, 712f, 100f, DemoLine);
                MenuLook.Put(space, "Progress Board", "board-a", 74f, 912f, 1772f, 116f);
            }
            Color cream = CMTokens.WarmCream.Color, brass = CMTokens.ToolBrass.Color;
            _logo = MenuUi.Rt(space, "Logo").gameObject.AddComponent<RawImage>();
            if (wood) MenuUi.Place(_logo.rectTransform, 80f, 10f, 590f, 460f);   // where the main menu has it
            else MenuUi.Place(_logo.rectTransform, 110f, 80f, 560f, 560f * 470f / 600f);
            _logo.raycastTarget = false;

            _lore = MenuUi.Fit(MenuUi.Label(space, "Lore", CMTokens.Ui, UiScale.TypeLead, wood ? MenuLook.Dark : cream,
                wood ? TextAnchor.MiddleLeft : TextAnchor.LowerLeft, 120f, 560f, 1000f, 150f, "", 3f), 34);
            MenuUi.Fit(_lore, LoreMinSize);   // 2026-11-12: a long words-pack line shrinks before it spills (LayoutTextFitTests)
            VectorShape tipPanel = MenuUi.Panel(space, "Tip Panel", 110f, 740f, 1010f, 150f);
            MenuUi.Fit(MenuUi.Label(tipPanel.transform, "Tip Head", CMTokens.Display, UiScale.TypeButton, brass, TextAnchor.MiddleLeft, 30f, 18f, 300f, 36f, "TIP", 3f), 26);
            _tip = MenuUi.Fit(MenuUi.Label(tipPanel.transform, "Tip", CMTokens.Ui, UiScale.TypeButton, cream, TextAnchor.UpperLeft, 30f, 58f, 950f, 80f, "", 2f), 26);
            MenuUi.Fit(_tip, TipMinSize);

            Controls = ControlsCard.Build(space, 1220f, 110f, 590f, 780f, "Loading Controls");

            _step = MenuUi.Label(space, "Step", CMTokens.Ui, UiScale.TypeBody, cream, TextAnchor.MiddleLeft, 110f, 930f, 900f, 34f, StepLabels[0], 2f);
            _pct = MenuUi.Label(space, "Percent", CMTokens.Mono, UiScale.TypeBody, cream, TextAnchor.MiddleRight, 1510f, 930f, 300f, 34f, "0%", 2f);
            // The match speed (Play Now / setup), between the step line and the percent, in brass so it reads as a setting.
            _speed = MenuUi.Label(space, "Speed", CMTokens.Display, UiScale.TypeBody, brass, TextAnchor.MiddleCenter, 760f, 930f, 600f, 34f, "", 2f);
            _bar = MenuUi.Shape(space, "Bar", ShapeKind.RoundRect, 110f, 972f, 1700f, 30f, MenuLook.Bold ? BoldLook.Gold.Face : CMTokens.Biomass.Color, -1f);
            _bar.EmptyColor = MenuLook.Trough;
            _bar.OutlinePx = 3f;
            _bar.RimPx = 2f;
            _bar.Fill01 = 0f;
            if (wood)
            {
                // The demo's screen is the title painting, the story, the keys, one line and the bar.
                foreach (Component c in new Component[] { _lore, tipPanel, Controls.Root, _step, _pct, _speed }) c.gameObject.SetActive(false);
                MenuUi.Place(_bar.rectTransform, 110f, 955f, 1590f, 30f);
                // Three dots that take turns after the bar: it still works when the bar stands still for a moment.
                for (int i = 0; i < _dots.Length; i++)
                    _dots[i] = Hud.DemoHudUi.Shape(space, "Dot " + i, MenuLook.Bold ? ShapeKind.RoundRect : ShapeKind.Circle, 1728f + i * 32f, 960f, 20f, 20f, MenuLook.Cream);
            }
            Canvas.enabled = false;
        }

        // ---- the demo's keys ----

        const float KeysLeft = 84f, KeysW = 760f, KeyGap = 14f, KeyGroupGap = 44f, KeyRow = 50f;
        /// <summary>Two rows: as tall as the sheets over and under it leave room for, with the torn edge of the painted ones (8 over, 20 under).</summary>
        float KeysTop => _twoRows ? 631f : 634f;
        float KeysH => _twoRows ? 110f : 104f;
        float KeyScale => _twoRows ? 1.2f : 1.5f;
        int KeyWordSize => _twoRows ? 30 : 34;
        bool _twoRows;
        (string action, string word)[] _signs;
        Hud.DemoKey[] _keys;
        float _keysLeft = KeysLeft;
        Text[] _keyWords;
        readonly VectorShape[] _dots = new VectorShape[3];

        void BuildKeys(RectTransform space)
        {
            _signs = DemoKeys;
            _twoRows = _signs.Length > FirstRow;
            _keysLeft = KeysLeft + MenuLook.Slide(KeysTop, 498f);
            MenuLook.Put(space, "Keys Paper", "paper", _keysLeft, KeysTop, KeysW, KeysH);
            _keys = new Hud.DemoKey[_signs.Length];
            _keyWords = new Text[_signs.Length];
            for (int i = 0; i < _signs.Length; i++)
            {
                _keys[i] = new Hud.DemoKey(space, "Key " + _signs[i].action, KeyScale, 14f);
                _keyWords[i] = MenuUi.Label(space, "Key Word " + _signs[i].action, CMTokens.Ui, KeyWordSize, MenuLook.OnPaper, TextAnchor.MiddleLeft, 0f, 0f, 200f, 50f, _signs[i].word);
            }
            PlaceKeys();
        }

        /// <summary>Sets the caps for the keys or pad in use now and puts the row, or both, in the middle of the paper.</summary>
        void PlaceKeys()
        {
            if (_keys == null) return;
            PlaceRow(0, FirstRow, KeysTop + KeysH * 0.48f - (_twoRows ? KeyRow * 0.5f : 0f));
            if (_twoRows) PlaceRow(FirstRow, _keys.Length, KeysTop + KeysH * 0.48f + KeyRow * 0.5f);
        }

        void PlaceRow(int from, int to, float mid)
        {
            float total = KeyGroupGap * (to - from - 1);
            for (int i = from; i < to; i++)
            {
                _keys[i].Set(InputGlyphs.ForAction(_signs[i].action));
                total += _keys[i].Width + KeyGap + Mathf.Ceil(_keyWords[i].preferredWidth);
            }
            float x = _keysLeft + (KeysW - total) * 0.5f;
            for (int i = from; i < to; i++)
            {
                float w = Mathf.Ceil(_keyWords[i].preferredWidth);
                _keys[i].At(x, mid - 16.5f * KeyScale);
                x += _keys[i].Width + KeyGap;
                MenuUi.Place(_keyWords[i].rectTransform, x, mid - (_twoRows ? 23f : 25f), w + 4f, _twoRows ? 46f : 50f);
                x += w + KeyGroupGap;
            }
        }

        /// <summary>How strong dot i is after t seconds: one after the other, a full round in 1.2 s (soft, never a flash).</summary>
        public static float DotAlpha(int i, float t) => 0.25f + 0.65f * Mathf.Max(0f, Mathf.Sin((t / 1.2f - i / 3f) * 2f * Mathf.PI));

        void ApplyArt()
        {
            Texture art = KeyArt != null ? KeyArt : Resources.Load<Texture2D>("UI/KeyArt/loading");
            _art.texture = art;
            _art.enabled = art != null;
            _logo.enabled = art == null;
            if (art == null)
            {
                _logo.texture = _backdrop != null ? Resources.Load<Texture2D>("UI/Logo/critical-mass-bible-logo@2x") : Resources.Load<Texture2D>("UI/Logo/critical-mass-logo@2x");
                _logo.enabled = _logo.texture != null;
                return;
            }
            // Aspect-fill: crop the art's uvRect to the screen's aspect.
            UnityEngine.Camera cam = Canvas.worldCamera;
            float sw = cam != null ? cam.pixelWidth : Screen.width, sh = cam != null ? cam.pixelHeight : Screen.height;
            float sa = sh > 0 ? sw / sh : 16f / 9f, ta = art.height > 0 ? (float)art.width / art.height : sa;
            _art.uvRect = ta > sa ? new Rect((1f - sa / ta) * 0.5f, 0f, sa / ta, 1f) : new Rect(0f, (1f - ta / sa) * 0.5f, 1f, ta / sa);
        }

        // ---------------------------------------------------------------- update

        void Update()
        {
            if (!_open && !_closing) return;
            MenuCanvas.UpdateScale(Canvas);
            ControlBindings.Sample();
            if (_dirtyCard)
            {
                _dirtyCard = false;
                Controls.Refresh(ControlBindings.ActiveDevice);
                PlaceKeys();
            }
            if (_dots[0] != null)
                for (int i = 0; i < _dots.Length; i++) _dots[i].color = CMTokens.WithAlpha(MenuLook.Cream, DotAlpha(i, OpenSeconds));
            if (_watchBoot) WatchBoot();

            if (_closing)
            {
                float a = 1f - (Time.unscaledTime - _closeAt) / FadeOutSeconds;
                _group.alpha = Mathf.Clamp01(a);
                if (a <= 0f) EndClose();
                return;
            }

            // perf-smooth-1: the screen moves every frame (dots on the step line, the tip fades in), so a frozen frame shows.
            HudText.Set(_step, StepLine(CurrentStep, OpenSeconds));
            if (_tip != null)
            {
                Color tc = _tip.color;
                float ta = TipAlpha(OpenSeconds);
                if (Mathf.Abs(tc.a - ta) > 0.004f) { tc.a = ta; _tip.color = tc; }
            }

            // Ease toward the target, never back: fast enough that a finished load fills in about 0.3 s.
            float next = Mathf.MoveTowards(Shown, Target, Time.unscaledDeltaTime * 3.2f);
            if (next > Shown)
            {
                Shown = next;
                _bar.Fill01 = Shown;
                HudText.Set(_pct, NumberCache.Int(Mathf.FloorToInt(Shown * 100f + 1e-3f)) + "%");
            }
            _calm = CalmFrames(_calm, Time.unscaledDeltaTime);
            if (_finish && Shown >= 0.999f && OpenSeconds >= _minSeconds && Settled(_calm, Time.unscaledTime - _finishAt, Time.unscaledDeltaTime))
            {
                _open = false;
                _closing = true;
                _closeAt = Time.unscaledTime;
                _bar.Fill01 = 1f;
                Lifting?.Invoke();   // a1 S4
            }
        }

        void EndClose()
        {
            _closing = false;
            _watchBoot = false;
            Canvas.enabled = false;
            Action cb = _onHidden;
            _onHidden = null;
            cb?.Invoke();
            Hidden?.Invoke();
        }

        // ---------------------------------------------------------------- boot watch (no game flow yet)

        /// <summary>Shows the screen over the boot and completes each step when the game reports it built.</summary>
        public static LoadingScreen ShowForBoot()
        {
            LoadingScreen s = Show(0);
            s._watchBoot = true;
            return s;
        }

        void WatchBoot()
        {
            if (!_open) return;
            bool timedOut = Time.unscaledTime - _stepStart > StepTimeoutSeconds;
            switch (CurrentStep)
            {
                case LoadStep.World:
                {
                    SimDriverBehaviour d = FindAnyObjectByType<SimDriverBehaviour>();
                    if ((d != null && d.World != null) || timedOut) Complete(LoadStep.World);
                    break;
                }
                case LoadStep.Dressing:
                    // perf-smooth-1: the world builds over frames now; the bar follows its real progress.
                    if (WorldView.Building) { Report(LoadStep.Dressing, WorldView.BuildProgress); _stepStart = Time.unscaledTime; }
                    else if ((FindAnyObjectByType<WorldView>() != null && WorldView.DressVersion > 0) || timedOut) Complete(LoadStep.Dressing);
                    break;
                case LoadStep.Views:
                    if (FindAnyObjectByType<ActorViews>() != null || timedOut) Complete(LoadStep.Views);
                    break;
                default:
                    if (_finish) break;
                    _warmFrames++;
                    // perf/fullscreen-cost-1: draw the HUD's letters into the font textures behind the screen, not in the match.
                    if (_warmFrames == 1) { Hud.Style.GlyphWarmup.WarmScene(); FirstRunWarm.Begin(); }   // first-run-warm-1
                    Report(LoadStep.WarmUp, WarmUpShare(_warmFrames, Mathf.Max(ShaderWarmup.Share, (Time.unscaledTime - _stepStart) / WarmUpWaitSeconds), FirstRunWarm.Done ? 1f : FirstRunWarm.Progress, FrameGovernor.LoadingLookShare));
                    // perf-smooth-1: also wait for the shipped shader/PSO warm-up and the first-run warm-up (bounded: never more than WarmUpWaitSeconds).
                    if (_warmFrames >= WarmUpFrames && ((ShaderWarmup.Done && FirstRunWarm.Done) || Time.unscaledTime - _stepStart > WarmUpWaitSeconds) && FrameGovernor.LoadingLookDone()) Finish();
                    break;
            }
        }
    }

    /// <summary>A vertical two-colour gradient over the rect (vertex colours, one quad).</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SkyGradient : MaskableGraphic
    {
        public Color Top = Color.white, Bottom = Color.black;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            vh.AddVert(new Vector3(r.xMin, r.yMin), Bottom, Vector4.zero);
            vh.AddVert(new Vector3(r.xMax, r.yMin), Bottom, Vector4.zero);
            vh.AddVert(new Vector3(r.xMax, r.yMax), Top, Vector4.zero);
            vh.AddVert(new Vector3(r.xMin, r.yMax), Top, Vector4.zero);
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(0, 2, 3);
        }
    }

    /// <summary>Player builds without the game flow: the loading screen over the boot (LoadingScreen.ShowOnBoot).</summary>
    public static class LoadingScreenInstaller
    {
        static bool _shownThisLaunch;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (!LoadingScreen.ShowOnBoot || _shownThisLaunch) return;
            _shownThisLaunch = true;
            LoadingScreen.ShowForBoot();
        }
    }
}
