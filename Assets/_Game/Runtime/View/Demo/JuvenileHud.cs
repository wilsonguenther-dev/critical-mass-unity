using System;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Interact;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menu;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.View.Demo
{
    /// <summary>
    /// Lane 3's marks on the match screen: the corruption number (always up), and the young kaiju's one pointer (a name over its
    /// head, or an arrow and a distance on the screen's edge) and one minimap icon. Reads the World, never writes it.
    /// </summary>
    [DefaultExecutionOrder(210)]   // after the camera and GameHud
    public sealed class JuvenileHud : MonoBehaviour
    {
        /// <summary>Between the score and the kaiju's box, clear of the demo panel's column, so the number shows with the panel open.</summary>
        public static readonly Rect Plate = new Rect(1370f, 8f, 146f, 104f);
        const float EdgePad = 70f;
        const int SpreadId = 500;

        public SimDriverBehaviour Driver;
        Canvas _canvas;
        RectTransform _root, _space, _plate, _tag, _edge, _arrow, _map;
        VectorShape _plateShape;
        Text _number, _line, _tagHint, _distance;
        HudIcon _edgeIcon, _mapIcon;
        GameHud _hud;

        void Start()
        {
            _hud = GetComponent<GameHud>();
            _canvas = InteractUi.MakeHudCanvas(transform, "Young Kaiju HUD", 12, out _root, out _space);

            _plateShape = MenuUi.Panel(_space, "Corruption", Plate.x, Plate.y, Plate.width, Plate.height);
            _plate = _plateShape.rectTransform;
            Text title = MenuUi.Label(_plate, "Title", CMTokens.Ui, UiScale.TypeMin, CMTokens.WarmCream.Color, TextAnchor.MiddleCenter, 6f, 6f, Plate.width - 12f, 20f, "CORRUPTION", 2f);
            MenuUi.Fit(title, 14);
            _number = MenuUi.Label(_plate, "Number", CMTokens.Mono, UiScale.TypeLead, CMTokens.WarmCream.Color, TextAnchor.MiddleCenter, 6f, 24f, Plate.width - 12f, 38f, "0", 2.5f);
            _line = MenuUi.Label(_plate, "Line", CMTokens.Ui, UiScale.TypeMin, CMTokens.WarmCream.Color, TextAnchor.MiddleCenter, 6f, 60f, Plate.width - 12f, 38f, "", 2f);
            MenuUi.Fit(_line, 14);
            HudZones.RegisterPanel(_plate);
            HudKeepOut.Add(_plate);

            _tag = InteractUi.Centred(_space, "Young Kaiju Name", 180f, 60f);
            MenuUi.Label(_tag, "Name", CMTokens.Ui, UiScale.TypeSmall, Gold, TextAnchor.MiddleCenter, 0f, 0f, 180f, 24f, "YOUNG KAIJU", 2.5f);
            _tagHint = MenuUi.Label(_tag, "Hint", CMTokens.Ui, UiScale.TypeMin, CMTokens.WarmCream.Color, TextAnchor.MiddleCenter, 0f, 24f, 180f, 20f, "F5: back to you", 2.5f);
            VectorShape point = MenuUi.Shape(_tag, "Point", ShapeKind.TriangleDown, 82f, 44f, 16f, 14f, Gold, 2f);
            point.RimPx = 0f;

            _edge = InteractUi.Centred(_space, "Young Kaiju Pointer", 60f, 70f);
            VectorShape disc = MenuUi.Shape(_edge, "Disc", ShapeKind.Circle, 10f, 0f, 40f, 40f, CMTokens.VoidNavy.Color);
            disc.RimColor = Gold;
            _edgeIcon = HudIcon.Make(disc.transform, "Icon", 5f, 5f, 30f, 30f);
            _arrow = MenuUi.Rt(_edge, "Arrow Pivot");
            MenuUi.Place(_arrow, 30f, 20f, 0f, 0f);
            VectorShape arrow = MenuUi.Shape(_arrow, "Arrow", ShapeKind.TriangleRight, 0f, 0f, 16f, 18f, Gold);
            arrow.RimPx = 0f;
            arrow.rectTransform.anchorMin = arrow.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            arrow.rectTransform.anchoredPosition = new Vector2(30f, 0f);
            _distance = MenuUi.Label(_edge, "Distance", CMTokens.Mono, UiScale.TypeSmall, Gold, TextAnchor.MiddleCenter, -10f, 44f, 80f, 24f, "", 2.5f);
            _tag.gameObject.SetActive(false);
            _edge.gameObject.SetActive(false);
        }

        static readonly string[] Metres = BuildMetres();

        static string[] BuildMetres()
        {
            var a = new string[200];
            for (int i = 0; i < a.Length; i++) a[i] = i.ToString(System.Globalization.CultureInfo.InvariantCulture) + "m";
            return a;
        }

        static Color Gold => Art.ArtMaterials.Hex(JuvenileModel.Glow);

        void LateUpdate()
        {
            World w = Driver != null ? Driver.World : null;
            bool on = w != null && w.Match.Phase != MatchPhase.Ended && !HudZones.FullPanelHeld;
            if (_space.gameObject.activeSelf != on) _space.gameObject.SetActive(on);
            BindMap();
            bool young = on && JuvenileView.Shown;
            Show(_map, young);
            if (!on) return;
            InteractUi.UpdateScale(_canvas);
            int tier = UiIcons.TierFor(_canvas.scaleFactor);
            Corruption(w);
            if (!young) { Show(_tag, false); Show(_edge, false); return; }
            _edgeIcon.Set(UiIcons.Hatchling, tier);
            if (_map != null)
            {
                _mapIcon.Set(UiIcons.Hatchling, tier);
                Vector2 px = _hud.MapProjection.ToPixel(JuvenileView.DrawnX, JuvenileView.DrawnZ);
                _map.anchoredPosition = new Vector2(px.x, -px.y);
            }
            Point(w);
        }

        void Corruption(World w)
        {
            int n = DemoHooks.CorruptionNumber(w);
            bool wild = w.Kaiju != null && w.Kaiju.State == KaijuState.Berserk, full = n >= DemoHooks.CorruptionMax;
            HudText.Set(_number, NumberCache.Int(n));
            Color c = wild || full ? CMTokens.Corruption.Color : CMTokens.WarmCream.Color;
            _plateShape.SetRim(c);
            HudText.Set(_line, DemoHooks.CorruptionOpen(w) ? full ? "It will hatch wild." : "At 100 it turns on everyone."
                : wild ? "It turned on everyone." : "It has hatched.");
        }

        /// <summary>The one pointer: over its head while that is on screen, else on the screen's edge toward it.</summary>
        void Point(World w)
        {
            UnityEngine.Camera cam = _canvas.worldCamera;
            if (cam == null) return;
            Rect r = _space.rect;
            Vector3 sp = cam.WorldToScreenPoint(JuvenileView.Top + Vector3.up * 0.5f);
            Vector2 screen = new Vector2(sp.x, sp.y);
            bool behind = sp.z < 0f;
            if (behind) screen = new Vector2(cam.pixelWidth, cam.pixelHeight) - screen;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_space, screen, cam, out Vector2 local);
            bool inside = !behind && r.Contains(local) && local.y < r.yMax - 60f;
            Show(_tag, inside);
            Show(_edge, !inside);
            if (inside)
            {
                _tag.anchoredPosition = local + new Vector2(0f, 30f);
                Show(_tagHint.rectTransform, JuvenileFollow.On);
                return;
            }
            Vector2 d = local.sqrMagnitude > 1e-4f ? local : Vector2.up;
            float kx = Mathf.Abs(d.x) > 1e-4f ? (r.width * 0.5f - EdgePad) / Mathf.Abs(d.x) : float.MaxValue;
            float ky = Mathf.Abs(d.y) > 1e-4f ? (r.height * 0.5f - EdgePad) / Mathf.Abs(d.y) : float.MaxValue;
            Vector2 pos = d * Mathf.Min(kx, ky);
            float sf = Mathf.Max(1e-4f, _canvas.scaleFactor), k = HudLayout.Scale(r.width * sf, r.height * sf) / sf;
            pos = HudEdgeMarkers.PlaceLive(pos - r.min, HudEdgeMarkers.MarkerHalf, r.width, r.height, k, sf, EdgePad);
            int me = LocalSeat.Actor;
            double dx = JuvenileView.DrawnX - w.X[me], dz = JuvenileView.DrawnZ - w.Z[me];
            float dist = (float)Math.Sqrt(dx * dx + dz * dz);
            // Beside the hill's and the egg's pointers, never on them; it is shown even in a crowd of pointers.
            pos = EdgeSpread.Spread(SpreadId, pos, HudEdgeMarkers.MarkerHalf * k, r.width, r.height, dist, out _);
            _edge.anchoredPosition = pos + r.min;
            _arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            HudText.Set(_distance, Metres[Mathf.Clamp(Mathf.RoundToInt(dist), 0, Metres.Length - 1)]);
        }

        /// <summary>The minimap icon lives on GameHud's map, which is built after this.</summary>
        void BindMap()
        {
            if (_map != null || _hud == null || _hud.MapArea == null) return;
            _map = MenuUi.Rt(_hud.MapArea, "Young Kaiju");
            _map.anchorMin = _map.anchorMax = new Vector2(0f, 1f);
            _map.pivot = new Vector2(0.5f, 0.5f);
            _map.sizeDelta = new Vector2(24f, 24f);
            VectorShape disc = MenuUi.Shape(_map, "Disc", ShapeKind.Circle, 0f, 0f, 24f, 24f, CMTokens.VoidNavy.Color);
            disc.RimColor = Gold;
            _mapIcon = HudIcon.Make(_map, "Icon", 3f, 3f, 18f, 18f);
            MenuUi.Fit(MenuUi.Label(_map, "Label", CMTokens.Ui, UiScale.TypeMin, Gold, TextAnchor.MiddleCenter, -38f, 23f, 100f, 16f, "YOUNG KAIJU", 2f), 12);
        }

        static void Show(RectTransform rt, bool on)
        {
            if (rt != null && rt.gameObject.activeSelf != on) rt.gameObject.SetActive(on);
        }

        void OnDestroy()
        {
            if (_map != null) Destroy(_map.gameObject);
        }
    }
}
