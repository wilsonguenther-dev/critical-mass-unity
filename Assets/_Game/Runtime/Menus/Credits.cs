using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Menus
{
    /// <summary>One credit: a role and a first name.</summary>
    public readonly struct CreditLine
    {
        public readonly string Role;
        public readonly string Name;

        public CreditLine(string role, string name)
        {
            Role = role;
            Name = name;
        }
    }

    /// <summary>One sound library from the sound credits file: its heading, licence, page and the files used from it.</summary>
    public sealed class SoundPack
    {
        public string Name;
        public string Licence;
        public string Page;
        public readonly List<string> Files = new List<string>();
    }

    /// <summary>
    /// What the credits say. People are only those named in this repo's own docs, by first name and the role the docs give
    /// them (README/MAX-ITEMS: Max's mechanics work list; ARCHITECTURE/PARITY: Jeisil's Visual Asset Bible; MAX-ITEMS: the
    /// owner and the team raters), plus the creator of the game. Beside them
    /// stand only the fonts and the sound libraries with their licences: how the game was made is nobody's business here.
    /// </summary>
    public static class CreditsContent
    {
        public static readonly CreditLine Creator = new CreditLine("Created by", "Travis");

        public static readonly CreditLine[] Team =
        {
            new CreditLine("Project owner", "Wilson"),
            new CreditLine("Visual asset bible and art direction", "Jeisil"),
            new CreditLine("Game mechanics", "Max"),
            new CreditLine("Play review", "Aidan"),
        };

        /// <summary>The typefaces and their copyright lines (Role = the font, Name = the line). The Open Font License asks for
        /// both to travel with the fonts, so none of these may be cut.</summary>
        public static readonly CreditLine[] Fonts =
        {
            new CreditLine("Skranji", "Copyright (c) 2012, Font Diner"),
            new CreditLine("Nunito Sans", "Copyright 2016 The Nunito Sans Project Authors"),
            new CreditLine("Bungee", "Copyright 2023 The Bungee Project Authors"),
            new CreditLine("JetBrains Mono", "Copyright 2020 The JetBrains Mono Project Authors"),
        };
        public const string FontIntro = "SIL Open Font License 1.1. Read it at openfontlicense.org";

        /// <summary>Whose base movements the fighters use, the set's name, and the whole credit (the licences page). Its licence
        /// text ships beside the game (tools/release/licences).</summary>
        public const string MovementMaker = "Kay Lousberg", MovementSet = "KayKit Adventurers 1.0";
        public const string MovementCredit = MovementSet + ", by " + MovementMaker + " (www.kaylousberg.com). Base movements. Public domain (CC0 1.0).";

        /// <summary>The name of that licence, for the page people read.</summary>
        public const string FontLicence = "SIL Open Font License 1.1";

        /// <summary>Who made a font, from its copyright line: "Copyright (c) 2012, Font Diner" -> "Font Diner".</summary>
        public static string MakerOf(string copyright) =>
            Regex.Replace(copyright ?? string.Empty, @"^Copyright\s+(\(c\)\s+)?\d{4},?\s+(The\s+)?", string.Empty);

        /// <summary>Whose sounds are used, each once, in the file's order ("Kenney Impact Sounds" -> "Kenney").</summary>
        public static List<string> SoundMakers(List<SoundPack> packs)
        {
            var who = new List<string>();
            foreach (SoundPack p in packs)
            {
                string name = p.Name.Split(' ')[0];
                if (!who.Contains(name)) who.Add(name);
            }
            return who;
        }

        /// <summary>The licence text that ships beside a font (Resources/UI/Fonts), or null.</summary>
        public static string FontLicenceText(string font)
        {
            string file = "UI/Fonts/" + font.Replace(" ", "");
            TextAsset t = Resources.Load<TextAsset>(file + "-OFL");
            if (t == null) t = Resources.Load<TextAsset>(file + "-Bold-OFL");
            return t != null ? t.text : null;
        }

        /// <summary>A text's paragraphs, each on one line; a line of capitals that heads one stands alone; rules are left out.</summary>
        public static List<string> Paragraphs(string text)
        {
            var all = new List<string>();
            foreach (string block in Regex.Split((text ?? string.Empty).Replace("\r\n", "\n"), @"\n\s*\n"))
            {
                var line = new System.Text.StringBuilder();
                foreach (string raw in block.Split('\n'))
                {
                    string l = raw.Trim();
                    if (l.Length == 0 || l.Trim('-').Length == 0) continue;
                    if (line.Length > 0) line.Append(' ');
                    line.Append(l);
                    if (!IsHeading(line.ToString())) continue;
                    all.Add(line.ToString());
                    line.Length = 0;
                }
                if (line.Length > 0) all.Add(line.ToString());
            }
            return all;
        }

        /// <summary>A short line without a small letter: PREAMBLE, DEFINITIONS.</summary>
        public static bool IsHeading(string line) => line.Length > 3 && line.Length <= 30 && char.IsLetter(line[0]) && line == line.ToUpperInvariant();

        /// <summary>The licences page: every font with its own copyright line, every sound library with its licence and address,
        /// then the font licence in full, as it ships.</summary>
        public static List<(bool head, string text)> Licences(List<SoundPack> packs)
        {
            var page = new List<(bool, string)> { (true, "Fonts"), (false, FontIntro) };
            string licence = null;
            foreach (CreditLine f in Fonts)
            {
                string text = FontLicenceText(f.Role);
                List<string> own = Paragraphs(text);
                page.Add((false, f.Role + "\n" + (own.Count > 0 ? own[0] : f.Name)));
                licence = licence ?? text;
            }
            page.Add((true, "Sounds"));
            page.Add((false, packs.Count > 0 ? SoundIntro : NoSound));
            foreach (SoundPack p in packs)
                page.Add((false, p.Name + "\n" + PackDetail(p) + (string.IsNullOrEmpty(p.Page) ? "" : "   ·   " + p.Page)));
            page.Add((true, "Movements"));
            page.Add((false, MovementCredit));
            page.Add((true, FontLicence));
            bool begun = false;
            foreach (string p in Paragraphs(licence))
            {
                if (begun) page.Add((IsHeading(p), p));
                else begun = p.StartsWith("SIL OPEN FONT LICENSE", StringComparison.Ordinal);
            }
            return page;
        }

        public const string SoundIntro = "Public domain (CC0 1.0). Credit is not required; we give it anyway.";
        public const string NoSound = "No sound library ships in this build.";

        /// <summary>Resources names tried for the sound credits (a CREDITS.md inside any Resources folder imports as text).</summary>
        public static readonly string[] SoundCreditsResources = { "CREDITS", "Audio/CREDITS" };
        /// <summary>The sound lane's credits file (feat/combat-feel): read directly in the editor.</summary>
        public const string SoundCreditsAssetPath = "Assets/_Game/Audio/Resources/CREDITS.md";
        public const int MaxPacksShown = 6;

        static readonly Regex Backticked = new Regex("`([^`]+)`");

        /// <summary>The sound credits markdown, or null when none ships.</summary>
        public static string ReadSoundCredits()
        {
            for (int i = 0; i < SoundCreditsResources.Length; i++)
            {
                TextAsset ta = Resources.Load<TextAsset>(SoundCreditsResources[i]);
                if (ta != null) return ta.text;
            }
#if UNITY_EDITOR
            string path = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), SoundCreditsAssetPath);
            if (System.IO.File.Exists(path)) return System.IO.File.ReadAllText(path);
#endif
            return null;
        }

        /// <summary>
        /// Parses CREDITS.md: every "## " section that has a "- Files (n): `a.ogg`, ..." line is a pack; its "- Page:" and
        /// "- Licence:" (or "- License:") lines fill the rest. Sections without files (introductions) are skipped.
        /// </summary>
        public static List<SoundPack> ParseSoundCredits(string md)
        {
            var packs = new List<SoundPack>();
            if (string.IsNullOrEmpty(md)) return packs;
            SoundPack cur = null;
            string[] lines = md.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string l = lines[i].Trim();
                if (l.StartsWith("## ", StringComparison.Ordinal))
                {
                    if (cur != null && cur.Files.Count > 0) packs.Add(cur);
                    cur = new SoundPack { Name = l.Substring(3).Trim() };
                    continue;
                }
                if (cur == null || !l.StartsWith("- ", StringComparison.Ordinal)) continue;
                string body = l.Substring(2);
                if (StartsWithKey(body, "Page:")) cur.Page = ShortUrl(body.Substring(5).Trim());
                else if (StartsWithKey(body, "Licence:") || StartsWithKey(body, "License:"))
                {
                    string v = body.Substring(8).Trim();
                    int p = v.IndexOf(" (", StringComparison.Ordinal);
                    cur.Licence = p > 0 ? v.Substring(0, p).Trim() : v;
                }
                else if (StartsWithKey(body, "Files"))
                {
                    foreach (Match m in Backticked.Matches(body)) cur.Files.Add(m.Groups[1].Value.Trim());
                }
            }
            if (cur != null && cur.Files.Count > 0) packs.Add(cur);
            return packs;
        }

        static bool StartsWithKey(string s, string key) => s.StartsWith(key, StringComparison.OrdinalIgnoreCase);

        /// <summary>"https://www.example.org/a/b" -> "example.org/a/b".</summary>
        public static string ShortUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return string.Empty;
            string s = url.Trim();
            if (s.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) s = s.Substring(8);
            else if (s.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) s = s.Substring(7);
            if (s.StartsWith("www.", StringComparison.OrdinalIgnoreCase)) s = s.Substring(4);
            return s.TrimEnd('/');
        }

        /// <summary>"31 SOUNDS · CC0 1.0" style detail line for a pack.</summary>
        public static string PackDetail(SoundPack p)
        {
            string n = p.Files.Count.ToString(CultureInfo.InvariantCulture) + (p.Files.Count == 1 ? " sound" : " sounds");
            return string.IsNullOrEmpty(p.Licence) ? n : n + "   ·   " + p.Licence;
        }
    }

    /// <summary>
    /// DG-29 credits screen: the creator, the team (roles and first names from the repo's docs), the fonts and
    /// their licence, and the public-domain sound libraries read from CREDITS.md. Three chunky panels on a Void Navy wash, one
    /// focused BACK button; Esc, B, Enter, A or a click on BACK closes it. Keyboard, mouse and controller share the
    /// EventSystem focus, like the pause menu. Opens with a 0.2 s fade.
    /// <para>Public API for the game-flow item (DG-01): <see cref="Show"/>, <see cref="Hide"/>, <see cref="IsOpen"/>,
    /// <see cref="Opened"/>, <see cref="Closed"/>.</para>
    /// </summary>
    [Flow.GameOverlay(Order = 42)]   // installed by GameBootstrap through the DG-01 overlay registry
    [Flow.MenuEntry(Flow.OverlayRegistry.Credits, "CREDITS", 60)]   // fills the main menu's Credits line
    public sealed partial class Credits : MonoBehaviour, Flow.IMenuScreen
    {
        Action _onMenuClosed;

        /// <summary>The main menu's Credits line (DG-01): show; Back calls onClosed once and the menu returns.</summary>
        public void Open(Action onClosed)
        {
            _onMenuClosed = onClosed;
            Closed -= MenuClosed;
            Closed += MenuClosed;
            if (!Show()) MenuClosed();
        }

        void MenuClosed()
        {
            Closed -= MenuClosed;
            Action a = _onMenuClosed;
            _onMenuClosed = null;
            a?.Invoke();
        }

        public static Credits Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance._open;
        public static event Action Opened;
        public static event Action Closed;

        public Canvas Canvas { get; private set; }
        /// <summary>The packs on screen (after the last Show).</summary>
        public List<SoundPack> Packs { get; private set; } = new List<SoundPack>();

        const float FadeSeconds = 0.2f;
        const float ColY = 176f, ColH = 716f, ColW = 552f, ColGap = 36f, ColX0 = 96f;

        bool _built, _open;
        CanvasGroup _group;
        float _t;
        RectTransform _soundCol;
        readonly List<GameObject> _soundRows = new List<GameObject>();
        MenuItem _back;
        Text _hint;
        ControlDevice _hintDevice = (ControlDevice)(-1);

        void Awake()
        {
            if (Instance == null) Instance = this;
        }

        void OnDestroy()
        {
            if (_open) Close(false);
            if (Instance == this) Instance = null;
        }

        // ---- static API ----

        /// <summary>Opens the credits. False when no game is loaded.</summary>
        public static bool Show()
        {
            Credits c = Instance != null ? Instance : StoryAttractCreditsInstaller.AttachCredits();
            if (c == null) return false;
            c.Open();
            return true;
        }

        public static void Hide()
        {
            if (Instance != null && Instance._open) Instance.Close(true);
        }

        // ---- open, close ----

        void Open()
        {
            if (_open) return;
            if (StoryIntro.IsPlaying) StoryIntro.Skip();
            AttractMode.End();
            Build();
            RefreshSound();
            _open = true;
            _t = 0f;
            _group.alpha = 0f;
            if (_people != null) ShowLicences(false);
            OverlayGuard.Begin(gameObject, ConsumePause);
            Canvas.enabled = true;
            MenuItem.SubmitBlockedUntil = Time.unscaledTime + 0.15f;   // the key that opened the credits must not press BACK
            Select(_back);
            Opened?.Invoke();
        }

        bool ConsumePause()
        {
            BackOne();
            return true;
        }

        /// <summary>The licences go back to the credits, the credits to the menu.</summary>
        void BackOne()
        {
            if (OnLicences) ShowLicences(false);
            else Hide();
        }

        void Close(bool raise)
        {
            _open = false;
            if (Canvas != null) Canvas.enabled = false;
            GameObject at = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (at != null && Canvas != null && at.transform.IsChildOf(Canvas.transform)) EventSystem.current.SetSelectedGameObject(null);
            OverlayGuard.End();
            if (raise) Closed?.Invoke();
        }

        void Update()
        {
            OverlayGuard.Tick();
            if (!_open) return;
            UpdateScale();
            UpdateHint();
            _t += Time.unscaledDeltaTime;
            _group.alpha = Mathf.Clamp01(_t / FadeSeconds);
            Gamepad pad = Gamepad.current;
            Keyboard kb = Keyboard.current;
            // Escape normally arrives as the Pause press (ConsumePause); reading the key too covers a rebound Pause.
            if ((pad != null && pad.buttonEast.wasPressedThisFrame) || (kb != null && kb.escapeKey.wasPressedThisFrame))
            {
                BackOne();
                return;
            }
            Read(pad, kb);
            EventSystem es = EventSystem.current;
            if (es != null && es.currentSelectedGameObject == null && (ControlBindings.ActiveDevice == ControlDevice.Gamepad || NavigationPressed())) Select(First);
        }

        static bool NavigationPressed()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame ||
                               kb.tabKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) return true;
            Gamepad pad = Gamepad.current;
            return pad != null && (pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame ||
                                   pad.buttonSouth.wasPressedThisFrame || pad.leftStick.ReadValue().sqrMagnitude > 0.25f);
        }

        static void Select(Selectable s)
        {
            if (s == null || EventSystem.current == null) return;
            EventSystem.current.SetSelectedGameObject(null);
            s.Select();
        }

        void UpdateHint()
        {
            ControlBindings.Sample();
            ControlDevice d = ControlBindings.ActiveDevice;
            if (_strip != null) { _strip.SetHint(HintFor(d == ControlDevice.Gamepad, OnLicences), d); return; }
            if (d == _hintDevice) return;
            _hintDevice = d;
            string words = d == ControlDevice.Gamepad ? "A / B   BACK" : "ENTER OR ESC   BACK";
            HudText.Set(_hint, words);
            _hintPad = PromptStrip.PadHint(_hint, _hintPad, words, d, 30f);   // pad walk: the controller's own glyphs
        }

        PromptStrip _hintPad;

        void UpdateScale()
        {
            UnityEngine.Camera cam = Canvas.worldCamera;
            if (cam == null)
            {
                cam = UnityEngine.Camera.main;
                if (cam != null) Canvas.worldCamera = cam;
            }
            float w = cam != null ? cam.pixelWidth : Screen.width, h = cam != null ? cam.pixelHeight : Screen.height;
            if (w < 1 || h < 1) return;
            float s = HudLayout.Scale(w, h);
            if (Mathf.Abs(Canvas.scaleFactor - s) > 1e-4f) Canvas.scaleFactor = s;
        }

        // ---- build ----

        static Color Cream => CMTokens.WarmCream.Color;
        static Color Brass => CMTokens.ToolBrass.Color;

        void Build()
        {
            if (_built) return;
            _built = true;
            PauseMenu.EnsureEventSystem(transform);

            var go = new GameObject("Credits Canvas", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(transform, false);
            Canvas = go.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceCamera;
            Canvas.sortingOrder = 50;
            UnityEngine.Camera cam = UnityEngine.Camera.main;
            Canvas.worldCamera = cam;
            Canvas.planeDistance = cam != null ? Mathf.Max(0.38f, cam.nearClipPlane * 1.25f) : 0.38f;
            go.AddComponent<GraphicRaycaster>();
            _group = go.AddComponent<CanvasGroup>();
            var root = (RectTransform)go.transform;

            // Void Navy wash that also catches clicks, so nothing behind reacts.
            Image wash = MenuUi.Rt(root, "Wash").gameObject.AddComponent<Image>();
            MenuUi.Stretch(wash.rectTransform);
            wash.color = CMTokens.WithAlpha(CMTokens.VoidNavy.Color, 0.9f);
            wash.raycastTarget = true;

            using MenuLook.Scope look = MenuLook.BeginMenu();
            RectTransform space = MenuUi.Rt(root, "Space");
            space.anchorMin = space.anchorMax = new Vector2(0.5f, 0.5f);
            space.pivot = new Vector2(0.5f, 0.5f);
            space.sizeDelta = new Vector2(HudLayout.RefW, HudLayout.RefH);

            TvSpace.Add(space);
            if (MenuLook.On)
            {
                MenuLook.Backdrop(root, "bg-wall").transform.SetSiblingIndex(space.GetSiblingIndex());
                BuildPages(space);
                Canvas.enabled = false;
                UpdateScale();
                return;
            }
            MenuUi.Label(space, "Title", CMTokens.Display, UiScale.TypeTitle, Cream, TextAnchor.MiddleCenter, 460f, 56f, 1000f, 90f, "CREDITS", 4f);

            RectTransform team = Column(space, 0, "TEAM");
            RectTransform fonts = Column(space, 1, "FONTS");
            _soundCol = Column(space, 2, "SOUND");

            // Team: the creator large, then each member's first name and role.
            MenuUi.Label(team, "Creator Role", CMTokens.Ui, UiScale.TypeBody, Brass, TextAnchor.MiddleLeft, 36f, 96f, ColW - 72f, 30f,
                Loud(CreditsContent.Creator.Role), 2f);
            MenuUi.Label(team, "Creator", CMTokens.Display, UiScale.TypeDisplay, Cream, TextAnchor.MiddleLeft, 36f, 128f, ColW - 72f, 70f,
                Loud(CreditsContent.Creator.Name), CMTokens.OutlinePx);
            for (int i = 0; i < CreditsContent.Team.Length; i++)
            {
                float y = 236f + i * 112f;
                CreditLine c = CreditsContent.Team[i];
                MenuUi.Label(team, "Name " + i, CMTokens.Display, UiScale.TypeHeading, Cream, TextAnchor.MiddleLeft, 36f, y, ColW - 72f, 44f,
                    Loud(c.Name), CMTokens.OutlinePx);
                Text role = MenuUi.Label(team, "Role " + i, CMTokens.Ui, UiScale.TypeBody, CMTokens.WithAlpha(Cream, 0.85f), TextAnchor.UpperLeft,
                    36f, y + 46f, ColW - 72f, 56f, c.Role, 2f);
                role.horizontalOverflow = HorizontalWrapMode.Wrap;
            }

            Text licence = MenuUi.Label(fonts, "Font Licence", CMTokens.Ui, UiScale.TypeSmall, CMTokens.WithAlpha(Cream, 0.85f), TextAnchor.UpperLeft,
                36f, 96f, ColW - 72f, 60f, CreditsContent.FontIntro, 2f);
            licence.horizontalOverflow = HorizontalWrapMode.Wrap;
            for (int i = 0; i < CreditsContent.Fonts.Length; i++)
            {
                float y = 172f + i * 88f;
                MenuUi.Label(fonts, "Font " + i, CMTokens.Display, UiScale.TypeBody, Cream, TextAnchor.MiddleLeft, 36f, y, ColW - 72f, 30f,
                    Loud(CreditsContent.Fonts[i].Role), 2f);
                MenuUi.Label(fonts, "Font Copyright " + i, CMTokens.Ui, UiScale.TypeSmall, Brass, TextAnchor.MiddleLeft, 36f, y + 30f, ColW - 72f, 26f,
                    CreditsContent.Fonts[i].Name, 2f);
            }
            // Integration batch 3: egg-05, the credits gag, under the fonts when the column has room for it.
            float gagY = 172f + CreditsContent.Fonts.Length * 88f + 8f;
            if (gagY + 200f <= ColH) CriticalMass.Runtime.Secrets.CreditsGag.Build(fonts, 36f, gagY, ColW - 72f);

            Text intro = MenuUi.Label(_soundCol, "Sound Intro", CMTokens.Ui, UiScale.TypeSmall, CMTokens.WithAlpha(Cream, 0.85f), TextAnchor.UpperLeft,
                36f, 96f, ColW - 72f, 60f, CreditsContent.SoundIntro, 2f);
            intro.horizontalOverflow = HorizontalWrapMode.Wrap;

            _back = MenuUi.Item(space, "Back", 760f, 924f, 400f, 80f, "BACK", MenuItem.Kind.Button, UiScale.TypeLead, true, CMTokens.Display);
            _back.Body.Radius = 16f;
            _back.Submitted = Hide;
            var nav = new Navigation { mode = Navigation.Mode.None };
            _back.navigation = nav;
            _hint = MenuUi.Label(space, "Hint", CMTokens.Ui, UiScale.TypeSmall, Cream, TextAnchor.MiddleCenter, 260f, 1024f, 1400f, 36f, "", 2f);

            Canvas.enabled = false;
            UpdateScale();
        }

        static string Loud(string s) => s.ToUpperInvariant();

        static RectTransform Column(RectTransform space, int i, string heading)
        {
            float x = ColX0 + i * (ColW + ColGap);
            VectorShape panel = MenuUi.Panel(space, heading + " Panel", x, ColY, ColW, ColH);
            RectTransform col = panel.rectTransform;
            MenuUi.Label(col, "Heading", CMTokens.Display, UiScale.TypeHeading, Brass, TextAnchor.MiddleLeft, 36f, 28f, ColW - 72f, 48f, heading,
                CMTokens.OutlinePx);
            return col;
        }

        /// <summary>Re-reads CREDITS.md and rebuilds the sound column (on each Show, never during a match); the demo's page says whose they are.</summary>
        void RefreshSound()
        {
            for (int i = 0; i < _soundRows.Count; i++) Destroy(_soundRows[i]);
            _soundRows.Clear();
            Packs = CreditsContent.ParseSoundCredits(CreditsContent.ReadSoundCredits());
            if (_people != null) { ThankSounds(); return; }
            if (Packs.Count == 0)
            {
                Text none = MenuUi.Label(_soundCol, "No Sound", CMTokens.Ui, UiScale.TypeBody, Cream, TextAnchor.UpperLeft, 36f, 176f, ColW - 72f, 60f,
                    CreditsContent.NoSound, 2f);
                none.horizontalOverflow = HorizontalWrapMode.Wrap;
                _soundRows.Add(none.gameObject);
                return;
            }
            int n = Mathf.Min(Packs.Count, CreditsContent.MaxPacksShown);
            for (int i = 0; i < n; i++)
            {
                SoundPack p = Packs[i];
                float y = 172f + i * 88f;
                RectTransform row = MenuUi.Rt(_soundCol, "Pack " + i);
                MenuUi.Place(row, 36f, y, ColW - 72f, 84f);
                _soundRows.Add(row.gameObject);
                MenuUi.Label(row, "Name", CMTokens.Display, UiScale.TypeBody, Cream, TextAnchor.MiddleLeft, 0f, 0f, ColW - 72f, 30f,
                    Loud(p.Name), 2f);
                MenuUi.Label(row, "Detail", CMTokens.Ui, UiScale.TypeSmall, Brass, TextAnchor.MiddleLeft, 0f, 30f, ColW - 72f, 26f,
                    CreditsContent.PackDetail(p), 2f);
                if (!string.IsNullOrEmpty(p.Page))
                    MenuUi.Label(row, "Page", CMTokens.Mono, UiScale.TypeMin, CMTokens.WithAlpha(Cream, 0.8f), TextAnchor.MiddleLeft, 0f, 56f,
                        ColW - 72f, 24f, p.Page, 0f);
            }
        }
    }
}
