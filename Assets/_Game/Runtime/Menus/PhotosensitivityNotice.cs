using System;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Menus.Story;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Menus
{
    /// <summary>
    /// b15 safe defaults (blind-spot audit C1, owner-approved 2026-11-17): a one-time photosensitivity notice on the very first
    /// launch, before the intro film. One screen, plain words, it stands for a second, any new press dismisses it, also one made in that second, and it never shows again on
    /// this profile (PlayerPrefs <see cref="SeenKey"/>). Started by StoryIntro's launch rule on the boot's title; never in
    /// autoplay, capture or other automation runs. While it is up the title reads no keys (OverlayGuard) and the Pause press
    /// is consumed. View only: nothing here reaches the sim.
    /// </summary>
    public sealed class PhotosensitivityNotice : MonoBehaviour
    {
        /// <summary>1 once the notice was dismissed on this profile.</summary>
        public const string SeenKey = "cm.access.photoNoticeSeen";
        /// <summary>The warning stands at least this long (owner-approved 2026-11-17). A new press inside it is kept and counts
        /// when it ends; a key still held from the launch never counts.</summary>
        public const float DismissLockSeconds = 1f;
        public const int Sorting = 70;   // above the intro film's canvas (60)

        public const string Heading = "PHOTOSENSITIVITY WARNING";
        /// <summary>The notice text: plain words, short sentences (it may be read by a child or a parent).</summary>
        public const string Body =
            "A very small number of people can have a seizure when they see flashing lights or patterns, even if they have never had one before.\n\n" +
            "If you or someone in your family has epilepsy, ask a doctor before you play. Stop playing right away if you feel dizzy, " +
            "your eyes or face twitch, your sight blurs, or you feel confused.\n\n" +
            "Critical Mass keeps its flashes gentle by default: no more than three a second and no full-screen colour flips. " +
            "You can change this in Settings, Access, Intense flashing.";
        public const string PromptKeyboard = "PRESS ANY KEY TO CONTINUE";
        public const string PromptPad = "PRESS ANY BUTTON TO CONTINUE";
        public const string PromptEither = "PRESS ANY KEY OR BUTTON";

        /// <summary>The words for what is in the player's hands (pure; tests). Nothing was pressed yet on this page, so a controller
        /// without a keyboard is a controller player, and with one it may be either.</summary>
        public static string PromptFor(ControlDevice active, bool pad, bool keys) =>
            active == ControlDevice.Gamepad || (pad && !keys) ? PromptPad : pad ? PromptEither : PromptKeyboard;

        public static PhotosensitivityNotice Instance { get; private set; }
        /// <summary>The notice is on screen.</summary>
        public static bool IsShowing => Instance != null && Instance._showing;

        /// <summary>Dismissed once on this profile.</summary>
        public static bool Seen
        {
            get => CmPrefs.GetInt(SeenKey, 0) != 0;
            set
            {
                CmPrefs.SetInt(SeenKey, value ? 1 : 0);
                CmPrefs.Save();
            }
        }

        /// <summary>The launch rule (pure; tests): the boot's title of a person's launch, not yet seen.</summary>
        public static bool ShouldShow(bool titleOnBoot, FlowState state, bool autoplay, bool capture, bool seen, string[] args) =>
            titleOnBoot && state == FlowState.Title && !autoplay && !capture && !seen && !AutomationRun(args);

        /// <summary>Any automation flag on the command line (AutomationWindow's list): scripted runs never stop on the notice.</summary>
        public static bool AutomationRun(string[] args)
        {
            if (args == null) return false;
            foreach (string raw in args)
            {
                string a = (raw ?? "").Trim().ToLowerInvariant();
                if (Array.IndexOf(CriticalMass.Runtime.Game.AutomationWindow.AutomationFlags, a) >= 0) return true;
            }
            return false;
        }

        /// <summary>Shows the notice on host (the game object the title and the intro live on); then runs after it is
        /// dismissed (null: nothing). False when there is no host.</summary>
        public static bool Show(GameObject host, Action then)
        {
            if (host == null) return false;
            PhotosensitivityNotice n = host.GetComponent<PhotosensitivityNotice>();
            if (n == null) n = host.AddComponent<PhotosensitivityNotice>();
            n.Begin(then);
            return true;
        }

        Canvas _canvas;
        Text _prompt;
        Color _promptInk = CMTokens.ToolBrass.Color;
        bool _showing;
        double _t;
        SkipGate _gate;
        Action _then;
        bool _drawn, _pressed;

        void Awake()
        {
            if (Instance == null) Instance = this;
        }

        void OnDestroy()
        {
            if (_showing) OverlayGuard.End();
            if (Instance == this) Instance = null;
        }

        void Begin(Action then)
        {
            Build();
            _then = then;
            _t = 0;
            _gate = new SkipGate(0f);
            _showing = true;
            _canvas.enabled = true;
            _drawn = _pressed = false;
            _prompt.color = _promptInk;
            Say();
            OverlayGuard.Begin(gameObject, () => true, true);
        }

        /// <summary>Closes the notice now and remembers it (tests and the dismiss press).</summary>
        public void Dismiss()
        {
            if (!_showing) return;
            _showing = false;
            Seen = true;
            if (_canvas != null) _canvas.enabled = false;
            OverlayGuard.End();
            Action then = _then;
            _then = null;
            then?.Invoke();
        }

        void Update()
        {
            OverlayGuard.Tick();
            if (!_showing) return;
            MenuCanvas.UpdateScale(_canvas);
            _t += Mathf.Min(0.1f, Time.unscaledDeltaTime);
            Say();
            bool press = _gate.Update(_t, StoryIntro.SkipAnyKeyDown());
            if (press || (_drawn && StoryIntro.AnyKeyPressed())) _pressed = true;
            _drawn = true;
            if (_pressed && _t >= DismissLockSeconds) Dismiss();
        }

        void Say()
        {
            ControlBindings.Sample();
            HudText.Set(_prompt, PromptFor(ControlBindings.ActiveDevice, UnityEngine.InputSystem.Gamepad.current != null, UnityEngine.InputSystem.Keyboard.current != null));
        }

        /// <summary>The demo's page: the menus' still hill and plates, the same words, and the way on as a gold plate.</summary>
        void BuildBold(RectTransform space)
        {
            using (MenuLook.BeginMenu())
            {
                MenuLook.Backdrop(_canvas.transform, "bg-wall").transform.SetSiblingIndex(0);
                Transform page = MenuUi.Rt(space, "Notice Panel");
                MenuUi.Stretch((RectTransform)page);
                BoldLook.Title(page, "Before you play", out _);
                const float x = 330f, y = 214f, w = 1260f, h = 560f;
                BoldLook.Plate(page, "Plate", BoldLook.Navy, x, y, w, h);
                Text head = MenuUi.Label(page, "Heading", CMTokens.Display, 52, BoldLook.Heading, TextAnchor.MiddleLeft, x + 78f, y + 34f, w - 156f, 68f, Heading, 0f);
                MenuUi.Fit(head, UiScale.TypeLead);
                Text body = MenuUi.Label(page, "Body", CMTokens.Ui, 32, BoldLook.Cream, TextAnchor.UpperLeft, x + 78f, y + 122f, w - 156f, h - 160f, Body, 0f);
                body.horizontalOverflow = HorizontalWrapMode.Wrap;
                body.lineSpacing = 1.1f;
                MenuUi.Fit(body, UiScale.TypeBody);
                BoldLook.Plate(page, "Way On", BoldLook.Gold, 610f, 822f, 700f, 104f);
                _prompt = MenuUi.Label(page, "Prompt", CMTokens.Display, 40, BoldLook.OnGold, TextAnchor.MiddleCenter, 650f, 822f, 620f, 104f, PromptKeyboard, 0f);
            }
            _promptInk = BoldLook.OnGold;
            _canvas.enabled = false;
            MenuCanvas.UpdateScale(_canvas);
        }

        void Build()
        {
            if (_canvas != null) return;
            _canvas = MenuCanvas.Make(transform, "Photosensitivity Notice Canvas", Sorting, out RectTransform space);
            if (MenuLook.BoldMenus) { BuildBold(space); return; }
            MenuCanvas.Wash(_canvas.transform, 1f);   // opaque Void Navy: nothing flashes behind the words
            const float w = 1120f, h = 620f;
            float x = (HudLayout.RefW - w) * 0.5f, y = (HudLayout.RefH - h) * 0.5f;
            VectorShape panel = MenuUi.Panel(space, "Notice Panel", x, y, w, h);
            const float pad = 56f;
            Text head = MenuUi.Label(panel.transform, "Heading", CMTokens.Display, UiScale.TypeDisplay, CMTokens.WarmCream.Color,
                TextAnchor.UpperLeft, pad, 44f, w - 2f * pad, 64f, Heading, 3f);
            MenuUi.Fit(head, UiScale.TypeLead);
            Text body = MenuUi.Label(panel.transform, "Body", CMTokens.Ui, UiScale.TypeButton, CMTokens.WarmCream.Color,
                TextAnchor.UpperLeft, pad, 132f, w - 2f * pad, h - 132f - 104f, Body, 2f);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.lineSpacing = 1.1f;
            MenuUi.Fit(body, UiScale.TypeBody);
            _prompt = MenuUi.Label(panel.transform, "Prompt", CMTokens.Display, UiScale.TypeHeading, CMTokens.ToolBrass.Color,
                TextAnchor.MiddleLeft, pad, h - 84f, w - 2f * pad, 44f, PromptKeyboard, 2f);
            _canvas.enabled = false;
            MenuCanvas.UpdateScale(_canvas);
        }
    }
}
