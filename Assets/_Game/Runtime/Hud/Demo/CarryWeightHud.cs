using System.Globalization;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud.Player;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// The carry readout of a sandbox match: a weight, CARRYING 12, SPEED 51%, a bar as long as the speed that is left, and one
    /// line that says how to throw. It sits above the class kit, bottom left. It also writes the number of units on every
    /// pile on the ground and on every heap in somebody's arms. Reads the World only; a normal match never builds it.
    /// </summary>
    [GameOverlay(Order = 60, Scope = OverlayScope.MatchOnly)]
    [DefaultExecutionOrder(60)]
    public sealed class CarryWeightHud : MonoBehaviour
    {
        const float W = HudZones.KitW, H = 124f, BarX = 74f, BarW = W - BarX - 18f, BarH = 14f, PopSeconds = 0.18f, EmptyHintSeconds = 2.5f;
        const int Labels = 16;

        /// <summary>The carry readout's rect (reference px, top-left origin): the coin chip's and ping feed's column, both off here.</summary>
        public static Rect Zone => new Rect(HudZones.M, HudZones.CoinChip.yMax - H, W, H);

        GameHud _hud;
        SimDriverBehaviour _driver;
        Canvas _canvas;
        RectTransform _panel, _fill, _tags;
        VectorShape _fillShape;
        Text _carrying, _speed, _hint;
        readonly Text[] _tag = new Text[Labels];
        readonly int[] _tagUnits = new int[Labels];
        int _shownLoad = -1, _hintKey = -1;
        ClassId _shownClass;
        string _hintButton;
        float _popAt = -10f;

        /// <summary>The speed left with this load, as a player reads it: "68%", with decimals only when one unit more would not
        /// change the whole number.</summary>
        public static string SpeedText(World w, int id)
        {
            ClassId cls = w.Actors[id].Cls;
            int units = DemoHooks.CarryLoad(w, id);
            return (100 * DemoHooks.CarrySpeedAt(w, cls, units)).ToString("F" + DemoHooks.CarrySpeedDecimals(w, cls, units), CultureInfo.InvariantCulture) + "%";
        }

        void Start()
        {
            _driver = GetComponent<SimDriverBehaviour>();
            _hud = GetComponent<GameHud>();
            World w = _driver != null ? _driver.World : null;
            if (w == null || !DemoHooks.On(w)) { enabled = false; return; }
            Build();
        }

        void Build()
        {
            var go = new GameObject("Carry Weight Canvas", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            UnityEngine.Camera cam = UnityEngine.Camera.main;
            _canvas.renderMode = cam != null ? RenderMode.ScreenSpaceCamera : RenderMode.ScreenSpaceOverlay;
            _canvas.worldCamera = cam;
            _canvas.planeDistance = cam != null ? Mathf.Max(0.5f, cam.nearClipPlane * 1.5f) : 0.5f;
            _canvas.sortingOrder = 11;
            _tags = MenuUi.Rt(go.transform, "Pile Numbers");
            MenuUi.Stretch(_tags);

            _panel = MenuUi.Rt(FeedUi.SafeRoot(go.transform), "Carry Weight");
            _panel.anchorMin = _panel.anchorMax = Vector2.zero;
            _panel.pivot = Vector2.zero;
            _panel.sizeDelta = new Vector2(W, H);
            _panel.anchoredPosition = new Vector2(Zone.x, HudLayout.RefH - Zone.yMax);
            HudZones.RegisterPanel(_panel);
            PxUi.Shape(_panel, "Body", ShapeKind.RoundRect, 0f, 0f, W, H, CMTokens.PanelNavy.Color, 14f, 3f, 2f);
            // A kettle weight: a ring for the handle, the body in front of it.
            PxUi.Shape(_panel, "Weight Handle", ShapeKind.Circle, 27f, 14f, 24f, 24f, PxPalette.Cream, -1f, 0f, 0f);
            PxUi.Shape(_panel, "Weight Hole", ShapeKind.Circle, 33f, 20f, 12f, 12f, CMTokens.PanelNavy.Color, -1f, 0f, 0f);
            PxUi.Shape(_panel, "Weight Body", ShapeKind.RoundRect, 16f, 32f, 46f, 36f, PxPalette.Cream, 10f, 0f, 0f);
            _carrying = PxUi.Label(_panel, "Carrying", CMTokens.Ui, UiScale.TypeBody, PxPalette.Cream, TextAnchor.MiddleLeft, BarX, 12f, 152f, 32f, 2f);
            _speed = PxUi.Label(_panel, "Speed", CMTokens.Ui, UiScale.TypeBody, PxPalette.Cream, TextAnchor.MiddleRight, BarX + 152f, 12f, BarW - 152f, 32f, 2f);
            PxUi.Shape(_panel, "Speed Bar Back", ShapeKind.RoundRect, BarX, 54f, BarW, BarH, PxPalette.BarBack, -1f, 2f, 0f);
            _fillShape = PxUi.Shape(_panel, "Speed Bar", ShapeKind.RoundRect, BarX, 54f, BarW, BarH, CMTokens.Biomass.Color, -1f, 0f, 0f);
            _fill = _fillShape.rectTransform;
            _fill.pivot = new Vector2(0f, 0.5f);
            _fill.anchoredPosition = new Vector2(BarX, -54f - BarH * 0.5f);
            _hint = PxUi.Label(_panel, "How To Throw", CMTokens.Ui, UiScale.TypeSmall, PxPalette.Cream, TextAnchor.MiddleLeft, 18f, 80f, W - 36f, 32f, 2f);
        }

        void LateUpdate()
        {
            if (_canvas == null) return;
            World w = _driver.World;
            int me = LocalSeat.Actor;
            bool on = _hud != null && _hud.Canvas != null && _hud.Canvas.enabled && w != null && DemoHooks.On(w) && me >= 0 && me < w.ActorCount;
            if (_canvas.enabled != on) _canvas.enabled = on;
            if (!on) return;
            UnityEngine.Camera cam = UnityEngine.Camera.main;
            if (_canvas.worldCamera != cam) _canvas.worldCamera = cam;
            float scale = cam != null ? HudLayout.Scale(cam.pixelWidth, cam.pixelHeight) : HudLayout.Scale(Screen.width, Screen.height);
            if (scale > 0f && Mathf.Abs(_canvas.scaleFactor - scale) > 1e-4f) _canvas.scaleFactor = scale;

            Readout(w, me);
            Hint(w, me);
            Numbers(w, cam, scale);
        }

        void Readout(World w, int me)
        {
            int load = DemoHooks.CarryLoad(w, me);
            ClassId cls = w.Actors[me].Cls;
            if (load != _shownLoad || cls != _shownClass)
            {
                if (_shownLoad >= 0 && load != _shownLoad) _popAt = Time.unscaledTime;
                _shownLoad = load;
                _shownClass = cls;
                HudText.Set(_carrying, "CARRYING " + load.ToString(CultureInfo.InvariantCulture));
                HudText.Set(_speed, "SPEED " + SpeedText(w, me));
                float left = (float)DemoHooks.CarrySpeed(w, me);
                _fill.sizeDelta = new Vector2(Mathf.Max(2f, BarW * left), BarH);
                _fillShape.SetFill(Color.Lerp(PxPalette.LowInk, CMTokens.Biomass.Color, Mathf.InverseLerp(0.3f, 0.9f, left)));
            }
            float t = (Time.unscaledTime - _popAt) / PopSeconds;
            float s = t >= 0f && t < 1f && !View.Effects.FeelGate.ReduceMotion ? 1f + 0.05f * (1f - t) : 1f;
            if (Mathf.Abs(_panel.localScale.x - s) > 1e-3f) _panel.localScale = new Vector3(s, s, 1f);
        }

        /// <summary>One plain line, written again only when it changes.</summary>
        void Hint(World w, int me)
        {
            Actor a = w.Actors[me];
            int kind = BiomassThrow.Aiming ? (BiomassThrow.All ? 1 : 2)
                : a.CarryAmount > 0 && a.Carry == CarryKind.Biomass ? 3
                : a.CarryAmount > 0 ? 4
                : Time.unscaledTime - BiomassThrow.EmptyPressAt < EmptyHintSeconds ? 5 : 6;
            int units = kind <= 2 ? BiomassThrow.Units : 0, key = kind + units * 8;
            string button = kind == 3 ? BiomassThrow.ButtonWords : kind >= 5 ? InputGlyphs.Words("Interact") : string.Empty;
            if (key == _hintKey && button == _hintButton) return;
            _hintKey = key;
            _hintButton = button;
            int tap = DemoHooks.Cfg(w).Biomass.TapUnits;
            HudText.Set(_hint, kind == 1 ? "Let go to throw all " + units
                : kind == 2 ? "Let go to throw " + units
                : kind == 3 ? "Tap " + button + ": throw " + tap + ".  Hold: throw all."
                : kind == 4 ? "Corruption cannot be thrown"
                : kind == 5 ? "Nothing to throw. Hold " + button + " at a bush."
                : "Hold " + button + " at a bush to pick some up");
        }

        /// <summary>The count on each pile, and on each heap in somebody's arms (up to three bundles can be counted by eye).</summary>
        void Numbers(World w, UnityEngine.Camera cam, float scale)
        {
            int n = 0;
            if (cam != null && scale > 0f)
            {
                BiomassDemoState s = w.Demo.Biomass;
                double tick = w.Tick - 1 + _driver.Alpha;
                for (int k = 0; k < BiomassDemoState.PileCapacity && n < Labels; k++)
                {
                    if (s.PileUnits[k] <= 0 || DemoHooks.PileAt(w, k, tick, out double x, out double z) < 1) continue;
                    n = Tag(n, s.PileUnits[k], PxProject.Point(w, x, z, 1.15f), cam, scale);
                }
                for (int i = 0; i < w.ActorCount && n < Labels; i++)
                {
                    Actor a = w.Actors[i];
                    if (!a.Alive || a.CarryAmount <= CarryProp.PlainStack || a.Carry != CarryKind.Biomass) continue;
                    if (a.Team != w.Actors[LocalSeat.Actor].Team && View.Fog.FogOfWar.Hides(i)) continue;
                    n = Tag(n, a.CarryAmount, PxProject.Actor(w, i, _driver.Alpha, 1.3f), cam, scale);
                }
            }
            for (; n < Labels; n++) if (_tag[n] != null) PxUi.Show(_tag[n], false);
        }

        int Tag(int n, int units, Vector3 at, UnityEngine.Camera cam, float scale)
        {
            if (!PxProject.Screen(cam, at, 0f, out Vector2 px)) return n;
            if (_tag[n] == null)
            {
                _tag[n] = HudText.Make(_tags, "Pile Number " + n, CMTokens.Ui, UiScale.TypeBody, PxPalette.Cream, TextAnchor.MiddleCenter, 3f);
                RectTransform rt = _tag[n].rectTransform;
                rt.anchorMin = rt.anchorMax = Vector2.zero;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(120f, 30f);
            }
            PxUi.Show(_tag[n], true);
            if (_tagUnits[n] != units)
            {
                _tagUnits[n] = units;
                HudText.Set(_tag[n], units.ToString(CultureInfo.InvariantCulture));
            }
            _tag[n].rectTransform.anchoredPosition = px / scale;
            return n + 1;
        }
    }
}
