using System;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Interact;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.View.Demo
{
    /// <summary>
    /// For the presenter, while the demo controls are open: the young kaiju's one pointer (a name over its head, or its face, an arrow and a distance on the screen's edge) and its one
    /// icon on the minimap. The corruption number is in DemoHudView's kaiju box. Reads the World, never writes it.
    /// </summary>
    [DefaultExecutionOrder(210)]   // after the camera and GameHud
    public sealed class JuvenileHud : MonoBehaviour
    {
        const float EdgePad = 70f;
        const int SpreadId = 500;
        /// <summary>Never "wild": that word means corrupted.</summary>
        public const string Name = "Young kaiju";

        /// <summary>Its name, its edge marker and its distance are a presenter's. A mark says "go there", and there is nothing to do there: a
        /// player simply meets it, and "kaiju" on his screen is always the one from the egg (pure; tests).</summary>
        public static bool MarksDue(bool shown, bool toolsOpen) => shown && toolsOpen;

        /// <summary>The way back from following it is a presenter's key (pure; tests).</summary>
        public static bool HintDue(bool following, bool toolsOpen) => following && toolsOpen;

        /// <summary>Its name or its edge marker is on the screen (films, tests).</summary>
        public bool Marked => _tag != null && (_tag.gameObject.activeInHierarchy || _edge.gameObject.activeInHierarchy);

        public SimDriverBehaviour Driver;
        Canvas _canvas;
        RectTransform _root, _space, _tag, _edge, _arrow, _map;
        Text _tagHint, _distance;
        ControlDevice _hintFor;

        /// <summary>The camera key ends the following; on a controller that is View, pressed twice (tests).</summary>
        public static string BackWords(ControlDevice device) => device == ControlDevice.Gamepad ? BackWords(InputGlyphs.ForPath("<Gamepad>/select").Words, true)
            : BackWords(InputGlyphs.Words("CameraView", device), false);
        public static string BackWords(string key, bool twice) => key + (twice ? " twice" : string.Empty) + ": back to you";
        HudIcon _edgeIcon, _mapIcon;
        GameHud _hud;

        void Start()
        {
            _hud = GetComponent<GameHud>();
            _canvas = InteractUi.MakeHudCanvas(transform, "Young Kaiju HUD", 12, out _root, out _space);

            _tag = InteractUi.Centred(_space, "Young Kaiju Name", NameW, NameH);
            MenuUi.Label(_tag, "Name", CMTokens.Ui, UiScale.TypeSmall, Gold, TextAnchor.MiddleCenter, 0f, 0f, 180f, 24f, Name, 2.5f);
            _tagHint = MenuUi.Label(_tag, "Hint", CMTokens.Ui, UiScale.TypeMin, CMTokens.WarmCream.Color, TextAnchor.MiddleCenter, -40f, 24f, 260f, 20f, "", 2.5f);
            VectorShape point = MenuUi.Shape(_tag, "Point", ShapeKind.TriangleDown, 82f, 44f, 16f, 14f, Gold, 2f);
            point.RimPx = 0f;

            // as wide and as high as HudEdgeMarkers.MarkerHalf allows, so the arrow and the distance keep clear of the boxes too
            _edge = InteractUi.Centred(_space, "Young Kaiju Pointer", 88f, 120f);
            _edge.gameObject.AddComponent<Canvas>();   // it moves every frame and draws nothing again
            VectorShape disc = DemoHudUi.Shape(_edge, "Disc", ShapeKind.Circle, 14f, 11f, 60f, 60f, CMTokens.WithAlpha(DemoHudLook.Tray, 0.85f), -1f, 4f);
            disc.RimPx = 3.5f;
            disc.SetRim(DemoHudLook.Bio);
            _edgeIcon = HudIcon.Make(disc.transform, "Icon", 8f, 8f, 44f, 44f);
            _arrow = MenuUi.Rt(_edge, "Arrow Pivot");
            MenuUi.Place(_arrow, 44f, 41f, 0f, 0f);
            VectorShape arrow = DemoHudUi.Shape(_arrow, "Arrow", ShapeKind.TriangleRight, 0f, 0f, 18f, 24f, DemoHudLook.Bio, 0f, 2.5f);
            arrow.rectTransform.anchorMin = arrow.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            arrow.rectTransform.anchoredPosition = new Vector2(37f, 0f);
            _distance = DemoHudUi.Words(_edge, "Distance", CMTokens.Ui, DemoHudUi.DistancePx, DemoHudLook.Cream, TextAnchor.MiddleCenter, 44f, DemoHudUi.MarkFarY, 88f);
            DemoHudUi.MarkName(_edge, Name);
            _tag.gameObject.SetActive(false);
            _edge.gameObject.SetActive(false);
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
            if (!young) { Show(_tag, false); Show(_edge, false); return; }
            if (_map != null)
            {
                _mapIcon.Set(UiIcons.Young, tier);
                Vector2 px = _hud.MapProjection.ToPixel(JuvenileView.DrawnX, JuvenileView.DrawnZ);
                _map.anchoredPosition = new Vector2(px.x, -px.y);
            }
            if (!MarksDue(young, DemoHud.PanelOpen)) { Show(_tag, false); Show(_edge, false); return; }
            _edgeIcon.Set(UiIcons.Young, tier);
            Point(w);
        }

        const float NameW = 180f, NameH = 60f;

        /// <summary>Where its name and the hint under it lie (screen px, y up): on this head, up canvas units higher; px = pixels in a unit.</summary>
        public static Rect NameOnScreen(Vector2 head, float up, float px) => new Rect(head.x - NameW * 0.5f * px, head.y + up * px, NameW * px, NameH * px);

        /// <summary>No part of the name would lie over a box of the match screen.</summary>
        public static bool NameFits(Vector2 head, float up, float px) => !HudKeepOut.Covers(NameOnScreen(head, up, px));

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
            Vector2 local = InteractUi.PixelToCanvas(screen, cam.pixelRect, _canvas.scaleFactor);
            bool inside = !behind && r.Contains(local) && local.y < r.yMax - 60f;
            float up = 0f;
            if (inside)
            {
                float px = _canvas.scaleFactor;
                // the hill's own mark is in view: the name steps up over it, never through it
                Rect hill = GameHud.HillTag, mine = NameOnScreen(screen, 0f, px);
                if (hill.width > 0f && mine.Overlaps(hill)) up = (hill.yMax - mine.yMin) / px;
                inside = NameFits(screen, up, px);   // it is behind the score, the clock or the egg's box: the edge marker, which keeps off them, points at it
            }
            Show(_tag, inside);
            Show(_edge, !inside);
            if (inside)
            {
                _tag.anchoredPosition = local + new Vector2(0f, NameH * 0.5f + up);
                bool hint = HintDue(JuvenileFollow.On, DemoHud.PanelOpen);
                if (hint && (_hintFor != ControlBindings.ActiveDevice || _tagHint.text.Length == 0)) HudText.Set(_tagHint, BackWords(_hintFor = ControlBindings.ActiveDevice));
                Show(_tagHint.rectTransform, hint);
                return;
            }
            int me = LocalSeat.Actor;
            double dx = JuvenileView.DrawnX - w.X[me], dz = JuvenileView.DrawnZ - w.Z[me];
            float dist = (float)Math.Sqrt(dx * dx + dz * dz);
            if (DemoGuide.OneThing || !DemoMarks.YoungMatters(dist, JuvenileFollow.On, HudEdgeMarkers.PlacedNow)) { Show(_edge, false); return; }
            Vector2 d = local.sqrMagnitude > 1e-4f ? local : Vector2.up;
            float kx = Mathf.Abs(d.x) > 1e-4f ? (r.width * 0.5f - EdgePad) / Mathf.Abs(d.x) : float.MaxValue;
            float ky = Mathf.Abs(d.y) > 1e-4f ? (r.height * 0.5f - EdgePad) / Mathf.Abs(d.y) : float.MaxValue;
            Vector2 pos = d * Mathf.Min(kx, ky);
            float sf = Mathf.Max(1e-4f, _canvas.scaleFactor), k = HudLayout.Scale(r.width * sf, r.height * sf) / sf;
            pos = HudEdgeMarkers.PlaceLive(pos - r.min, HudEdgeMarkers.MarkerHalf, r.width, r.height, k, sf, EdgePad);
            if (!HudEdgeMarkers.Fitted) { Show(_edge, false); return; }
            // Beside the hill's and the egg's pointers, never on them; it is shown even in a crowd of pointers.
            pos = EdgeSpread.Spread(SpreadId, pos, HudEdgeMarkers.MarkerHalf * k, r.width, r.height, dist, out _);
            _edge.anchoredPosition = pos + r.min;
            _arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            HudText.Set(_distance, DemoHudWords.Metres(dist));
        }

        /// <summary>The minimap icon lives on GameHud's map, which is built after this.</summary>
        void BindMap()
        {
            if (_map != null || _hud == null || _hud.MapArea == null) return;
            _map = MenuUi.Rt(_hud.MapArea, "Young Kaiju");
            _map.anchorMin = _map.anchorMax = new Vector2(0f, 1f);
            _map.pivot = new Vector2(0.5f, 0.5f);
            _map.sizeDelta = new Vector2(24f, 24f);
            DemoHudUi.Shape(_map, "Disc", ShapeKind.Circle, -3f, -3f, 30f, 30f, DemoHudLook.Ink);
            _mapIcon = HudIcon.Make(_map, "Icon", 0f, 0f, 24f, 24f);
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
