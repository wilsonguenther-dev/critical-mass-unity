using System.Collections.Generic;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Menus
{
    /// <summary>
    /// The demo's credits: one page to read, who made the game and whose work is in it, in letters for a sofa; and one page
    /// deeper the licences with their copyright lines and addresses, scrolled with the cross, either stick, the arrows or the
    /// wheel. B goes back one page.
    /// </summary>
    public sealed partial class Credits
    {
        /// <summary>The smallest words of either page, px at 1080p.</summary>
        public const int SmallWords = 28;
        const float PageY = 176f, PageH = 716f, HalfW = 840f, Inset = 36f;
        const float ReadPerSecond = 1100f;
        public const string HintCreditsPad = "A SELECT   ·   B BACK", HintCreditsKeys = "ENTER SELECT   ·   ESC BACK";
        public const string HintReadPad = "UP / DOWN READ ON   ·   B BACK", HintReadKeys = "UP / DOWN READ ON   ·   ESC BACK";

        RectTransform _people, _legal, _body, _view, _thumb;
        MenuItem _toLegal, _legalBack;
        Text _soundWho, _soundHow;
        PromptStrip _strip;

        /// <summary>The licences are open (one page deeper than the credits).</summary>
        public bool OnLicences => _legal != null && _legal.gameObject.activeSelf;
        public MenuItem LicencesItem => _toLegal;
        /// <summary>How far down the licences are read, px.</summary>
        public float ReadAt => _body != null ? _body.anchoredPosition.y : 0f;
        float ReadEnd => _body != null ? Mathf.Max(0f, _body.sizeDelta.y - _view.sizeDelta.y) : 0f;

        MenuItem First => OnLicences ? _legalBack : _back;
        static string HintFor(bool pad, bool licences) => licences ? (pad ? HintReadPad : HintReadKeys) : pad ? HintCreditsPad : HintCreditsKeys;

        void BuildPages(RectTransform space)
        {
            if (MenuLook.Bold) BoldLook.Footer(space);

            _people = Page(space, "Credits Page", "CREDITS");
            RectTransform made = Half("Made Panel", 96f);
            Line(made, "Creator Role", CMTokens.Ui, 30, Brass, 42f, 42f, CreditsContent.Creator.Role);
            Line(made, "Creator", CMTokens.Display, 72, Cream, 84f, 92f, CreditsContent.Creator.Name);
            for (int i = 0; i < CreditsContent.Team.Length; i++)
            {
                float y = 208f + i * 118f;
                Line(made, "Role " + i, CMTokens.Ui, SmallWords, Brass, y, 40f, CreditsContent.Team[i].Role);
                Line(made, "Name " + i, CMTokens.Display, 44, Cream, y + 39f, 62f, CreditsContent.Team[i].Name);
            }

            RectTransform used = Half("Used Panel", 984f);
            Line(used, "Sounds", CMTokens.Ui, 30, Brass, 42f, 42f, "Sounds by", 0f, HalfW * 0.5f);
            _soundWho = Line(used, "Sounds Who", CMTokens.Display, 44, Cream, 84f, 62f, "", 0f, HalfW * 0.5f);
            _soundHow = Line(used, "Sounds How", CMTokens.Ui, SmallWords, Cream, 146f, 40f, "", 0f, HalfW * 0.5f);
            Line(used, "Movements", CMTokens.Ui, 30, Brass, 42f, 42f, "Base movements by", HalfW * 0.5f);
            Line(used, "Movements Who", CMTokens.Display, 44, Cream, 84f, 62f, CreditsContent.MovementMaker, HalfW * 0.5f);
            Line(used, "Movements How", CMTokens.Ui, SmallWords, Cream, 146f, 40f, CreditsContent.MovementSet, HalfW * 0.5f);
            Line(used, "Fonts", CMTokens.Ui, 30, Brass, 212f, 42f, "Fonts by");
            for (int i = 0; i < CreditsContent.Fonts.Length; i++)
            {
                float y = 254f + i * 90f;
                Line(used, "Font " + i, CMTokens.Display, 36, Cream, y - 1f, 48f, CreditsContent.MakerOf(CreditsContent.Fonts[i].Name));
                Line(used, "Font Name " + i, CMTokens.Ui, SmallWords, Cream, y + 47f, 40f, CreditsContent.Fonts[i].Role);
            }
            Line(used, "Font Licence", CMTokens.Ui, SmallWords, Cream, 630f, 40f, CreditsContent.FontLicence);

            _toLegal = Go(_people, "Licences", 520f, "LICENCES", () => ShowLicences(true));
            _back = Go(_people, "Back", 980f, "BACK", Hide);
            _toLegal.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = _back, selectOnLeft = _back };
            _back.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = _toLegal, selectOnRight = _toLegal };

            _legal = Page(space, "Licences Page", "LICENCES");
            MenuUi.Panel(_legal, "Licences Panel", 220f, PageY, 1480f, PageH);
            _view = MenuUi.Rt(_legal, "Licences View");
            MenuUi.Place(_view, 262f, PageY + 32f, 1360f, PageH - 64f);
            _view.gameObject.AddComponent<RectMask2D>();
            _view.gameObject.AddComponent<Image>().color = Color.clear;   // the wheel reads on over the gaps too
            _body = MenuUi.Rt(_view, "Licences Text");
            _body.anchorMin = _body.anchorMax = _body.pivot = new Vector2(0f, 1f);
            _body.sizeDelta = new Vector2(1360f, 10f);
            ScrollRect wheel = _view.gameObject.AddComponent<ScrollRect>();
            wheel.content = _body;
            wheel.viewport = _view;
            wheel.horizontal = false;
            wheel.movementType = ScrollRect.MovementType.Clamped;
            wheel.inertia = false;
            wheel.scrollSensitivity = 60f;
            Image thumb = MenuUi.Rt(_legal, "Licences Bar").gameObject.AddComponent<Image>();
            thumb.color = Brass;
            thumb.raycastTarget = false;
            _thumb = thumb.rectTransform;
            _legalBack = Go(_legal, "Licences Back", 750f, "BACK", BackOne);
            _legalBack.navigation = new Navigation { mode = Navigation.Mode.None };
            _legal.gameObject.SetActive(false);

            _strip = PromptStrip.Make(space, "Hint Prompts", 34f, SmallWords, Cream);
            _strip.Sentences = true;
            MenuUi.Place(_strip.Rect, 260f, 1020f, 1400f, 44f);
        }

        static RectTransform Page(RectTransform space, string name, string title)
        {
            RectTransform page = MenuUi.Rt(space, name);
            MenuUi.Stretch(page);
            MenuLook.Title(page, title, 610f, 40f, 700f, 104f, 74);
            return page;
        }

        RectTransform Half(string name, float x)
        {
            VectorShape panel = MenuUi.Panel(_people, name, x, PageY, HalfW, PageH);
            // two leaning boards side by side: their lines follow the lean
            if (MenuLook.Bold) MenuUi.Place((RectTransform)panel.transform.Find("Board"), 0f, 0f, HalfW, PageH);
            return panel.rectTransform;
        }

        static Text Line(RectTransform half, string name, Typeface face, int size, Color c, float y, float h, string words, float x = 0f, float right = HalfW)
        {
            Text t = MenuUi.Label(half, name, face, size, c, TextAnchor.MiddleLeft, Inset + x, y, (x > 0f ? HalfW - x : right) - Inset * (right < HalfW ? 1.5f : 2f), h, words, 2f);
            if (MenuLook.Bold) BoldLook.Follow(t.rectTransform, PageH);
            return t;
        }

        static MenuItem Go(RectTransform page, string name, float x, string words, System.Action act)
        {
            MenuItem it = MenuUi.Item(page, name, x, 924f, 420f, 80f, words, MenuItem.Kind.Button, UiScale.TypeLead, true, CMTokens.Display);
            it.Body.Radius = 16f;
            it.Submitted = act;
            return it;
        }

        void ThankSounds()
        {
            HudText.Set(_soundWho, Packs.Count > 0 ? string.Join(", ", CreditsContent.SoundMakers(Packs)) : CreditsContent.NoSound);
            var how = new List<string>();
            foreach (SoundPack p in Packs) if (!string.IsNullOrEmpty(p.Licence) && !how.Contains(p.Licence)) how.Add(p.Licence);
            HudText.Set(_soundHow, how.Count > 0 ? "Public domain, " + string.Join(", ", how) : "");
        }

        /// <summary>Opens the licences, or goes back to the credits.</summary>
        public void ShowLicences(bool on)
        {
            if (_legal == null) return;
            bool was = OnLicences;
            _people.gameObject.SetActive(!on);
            _legal.gameObject.SetActive(on);
            if (on)
            {
                WriteLicences();
                _body.anchoredPosition = Vector2.zero;
                DrawBar();
            }
            if (on == was) return;
            MenuItem.SubmitBlockedUntil = Mathf.Max(MenuItem.SubmitBlockedUntil, Time.unscaledTime + FlowScreen.SubmitGuardSeconds);
            Select(on ? _legalBack : _toLegal);
        }

        void WriteLicences()
        {
            if (_body.childCount > 0) return;
            using MenuLook.Scope look = MenuLook.BeginMenu();
            const float w = 1330f;
            float y = 0f;
            int n = 0;
            foreach ((bool head, string text) in CreditsContent.Licences(Packs))
            {
                int size = head ? 36 : SmallWords;
                if (head && n > 0) y += 26f;
                Text t = MenuUi.Label(_body, "Part " + n++, head ? CMTokens.Display : CMTokens.Ui, size, head ? Brass : Cream, TextAnchor.UpperLeft, 0f, y, w, 4000f, text, 0f);
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                ContainedText c = ContainedText.Of(t);
                if (c != null) c.Sentences = false;   // a licence is shown as it is written
                float h = Mathf.Ceil(TextFit.HeightOf(t, text, size, w, true)) + 6f;
                MenuUi.Place(t.rectTransform, 0f, y, w, h);
                if (c != null) { c.GrowTo = size; c.Reapply(); }
                y += h + (head ? 8f : 18f);
            }
            _body.sizeDelta = new Vector2(_body.sizeDelta.x, y);
        }

        /// <summary>Where the text stands after dt seconds of a push (1 = up, -1 = down) (pure; tests).</summary>
        public static float ReadOn(float at, float push, float dt, float end) => Mathf.Clamp(at - Mathf.Clamp(push, -1f, 1f) * ReadPerSecond * dt, 0f, end);

        void Read(Gamepad pad, Keyboard kb)
        {
            if (!OnLicences) return;
            float push = 0f;
            if (pad != null)
            {
                float stick = pad.leftStick.ReadValue().y + pad.rightStick.ReadValue().y;
                push = pad.dpad.ReadValue().y + (Mathf.Abs(stick) > 0.25f ? stick : 0f);
            }
            if (kb != null)
            {
                if (kb.upArrowKey.isPressed || kb.pageUpKey.isPressed) push += 1f;
                if (kb.downArrowKey.isPressed || kb.pageDownKey.isPressed) push -= 1f;
            }
            if (push != 0f) _body.anchoredPosition = new Vector2(_body.anchoredPosition.x, ReadOn(ReadAt, push, Time.unscaledDeltaTime, ReadEnd));
            DrawBar();
        }

        /// <summary>The bar at the side: how much there is, and where the reader is.</summary>
        void DrawBar()
        {
            float view = _view.sizeDelta.y, all = Mathf.Max(view, _body.sizeDelta.y), h = Mathf.Max(60f, view * view / all);
            float down = ReadEnd > 0f ? ReadAt / ReadEnd : 0f;
            MenuUi.Place(_thumb, 1646f, PageY + 32f + (view - h) * down, 10f, h);
        }
    }
}
