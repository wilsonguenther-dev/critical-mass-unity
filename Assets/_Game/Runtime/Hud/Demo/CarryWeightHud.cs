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
    /// The numbers of a sandbox match's biomass: how many units lie in each pile on the ground and in each heap in somebody's
    /// arms, beside his name bar (up to three bundles can be counted by eye), and the speed a load leaves as a player reads it. The player's own
    /// load has its box in DemoHudView. Reads the World only; a normal match never builds it.
    /// </summary>
    [GameOverlay(Order = 60, Scope = OverlayScope.MatchOnly)]
    [DefaultExecutionOrder(210)]   // after GameHud (200): a number stands beside the bar where the bar is this frame
    public sealed class CarryWeightHud : MonoBehaviour
    {
        const int Labels = 16;
        /// <summary>The letters of a number on the ground and of one beside a fighter's bar, px.</summary>
        public const int NumberPx = 28, CarriedPx = 22;

        GameHud _hud;
        SimDriverBehaviour _driver;
        Canvas _canvas;
        RectTransform _tags;
        readonly Text[] _tag = new Text[Labels];
        readonly HudIcon[] _icon = new HudIcon[Labels];
        readonly int[] _tagUnits = new int[Labels];

        /// <summary>The speed left with this load, in whole percent ("68%"). Never "0%": the smallest speed still moves.</summary>
        public static string SpeedText(World w, int id)
        {
            double speed = DemoHooks.CarrySpeedAt(w, w.Actors[id].Cls, DemoHooks.CarryLoad(w, id));
            int whole = speed <= 0 ? 0 : System.Math.Max(1, (int)System.Math.Round(100 * speed, System.MidpointRounding.AwayFromZero));
            return whole.ToString(CultureInfo.InvariantCulture) + "%";
        }

        /// <summary>How full the bar under the load is: 0 with nothing, about a quarter at 10, 0.6 at 50 and full at LoadFull. It fills fast at first,
        /// so every unit of a small load is seen, and still moves between 100 and 200 (pure; tests).</summary>
        public const int LoadFull = 200;
        public static float LoadShare(int units) => units <= 0 ? 0f : Mathf.Clamp01(Mathf.Log(1f + units / 10f) / Mathf.Log(1f + LoadFull / 10f));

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

            Numbers(w, cam, scale);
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
                    if (BarEnd(i, out Vector2 end)) n = Put(n, a.CarryAmount, end + new Vector2(BesideBar, 0f), true, scale);
                }
            }
            for (; n < Labels; n++) if (_tag[n] != null) PxUi.Show(_tag[n], false);
        }

        /// <summary>From the end of his bar to the middle of the number's line: the small picture fits between them.</summary>
        public const float BesideBar = 26f;

        /// <summary>The right end of this fighter's bar: my own under the YOU sign, anyone else's over his head. None drawn, no number.</summary>
        static bool BarEnd(int actor, out Vector2 at)
        {
            if (actor != LocalSeat.Actor) return HealthBars.DemoEnd(actor, out at);
            at = DemoHudView.YouBarEnd;
            return DemoHudView.YouRect.width > 0f;
        }

        int Tag(int n, int units, Vector3 at, UnityEngine.Camera cam, float scale) =>
            PxProject.Screen(cam, at, 0f, out Vector2 px) && !KaijuCover.Hides(_driver.World, cam, at) ? Put(n, units, px / scale + new Vector2(8f, 0f), false, scale) : n;

        /// <summary>One number with its picture on the left. Every carrier's has the same small size; a pile on the ground keeps the bigger one.</summary>
        int Put(int n, int units, Vector2 at, bool carried, float scale)
        {
            if (_tag[n] == null)
            {
                _tag[n] = HudText.Make(_tags, "Pile Number " + n, DemoHudLook.Letters, DemoHudLook.Bold ? NumberPx + 6 : NumberPx, DemoHudLook.Cream, TextAnchor.MiddleLeft, 2.8f);
                _tag[n].GetComponent<TextOutline>().OutlineColor = DemoHudLook.Ink;
                RectTransform rt = _tag[n].rectTransform;
                rt.anchorMin = rt.anchorMax = Vector2.zero;
                rt.pivot = new Vector2(0f, 0.5f);
                rt.sizeDelta = new Vector2(120f, 38f);
                _icon[n] = HudIcon.Make(rt, "Biomass", -34f, 2f, 30f, 34f);
                _icon[n].Set(UiIcons.Biomass, UiIcons.TierFor(scale));
            }
            PxUi.Show(_tag[n], true);
            if (_tagUnits[n] != units)
            {
                _tagUnits[n] = units;
                HudText.Set(_tag[n], units.ToString(CultureInfo.InvariantCulture));
            }
            float size = carried ? CarriedPx / (float)NumberPx : 1f;
            if (_tag[n].rectTransform.localScale.x != size) _tag[n].rectTransform.localScale = new Vector3(size, size, 1f);
            _tag[n].rectTransform.anchoredPosition = at;
            return n + 1;
        }
    }
}
