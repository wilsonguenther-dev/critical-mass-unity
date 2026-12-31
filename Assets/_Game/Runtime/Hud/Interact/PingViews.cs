using System;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menu;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Hud.Interact
{
    /// <summary>
    /// The 4-way ping wheel: hold the ping key, push the mouse or the right stick toward a call, release (or click) to
    /// place it; a quick tap places "Attack here"; releasing in the centre after a hold cancels. Up: Attack here, right: On
    /// my way, down: Defend here, left: Need help. The point is fixed when the key goes down (world aim point, or the
    /// full-map point under the cursor), so steering the wheel never moves the ping.
    /// </summary>
    public sealed class PingWheel
    {
        public const float Radius = 116f, DeadZone = 28f, TapSeconds = 0.22f;
        public const float ChipW = 196f, ChipH = 50f;

        RectTransform _rt;
        readonly VectorShape[] _chips = new VectorShape[4];
        readonly VectorShape[] _icons = new VectorShape[4];
        readonly Text[] _labels = new Text[4];
        VectorShape _hub, _needle;
        RectTransform _needlePivot;
        Text _hubText;

        public bool IsOpen { get; private set; }
        public int Selected { get; private set; } = -1;
        public double X { get; private set; }
        public double Z { get; private set; }
        /// <summary>True when the wheel was opened on the full map (the point came from the map).</summary>
        public bool FromMap { get; private set; }
        float _openedAt;

        public static readonly Vector2[] Offsets = { new Vector2(0f, Radius), new Vector2(Radius, 0f), new Vector2(0f, -Radius), new Vector2(-Radius, 0f) };

        public void Build(RectTransform root)
        {
            _rt = InteractUi.Centred(root, "Ping Wheel", 2f * Radius + ChipW, 2f * Radius + ChipH);
            _hub = MenuUi.Shape(_rt, "Hub", ShapeKind.Circle, 0f, 0f, 64f, 64f, InteractUi.Navy, 8f);
            CentreChild(_hub.rectTransform, Vector2.zero, 64f, 64f);
            _hub.RimColor = InteractUi.Cream;
            _hubText = MenuUi.Fit(MenuUi.Label(_hub.transform, "Word", CMTokens.Ui, UiScale.TypeMin, InteractUi.Cream, TextAnchor.MiddleCenter, 0f, 0f, 64f, 64f, "PING", 2f), 13);
            _needlePivot = InteractUi.Centred(_rt, "Needle Pivot", 2f, 2f);
            _needle = MenuUi.Shape(_needlePivot, "Needle", ShapeKind.TriangleRight, 0f, 0f, 18f, 18f, InteractUi.Brass, 3f);
            CentreChild(_needle.rectTransform, new Vector2(44f, 0f), 18f, 18f);
            _needle.RimPx = 0f;
            for (int k = 0; k < 4; k++)
            {
                VectorShape chip = MenuUi.Shape(_rt, "Chip " + k, ShapeKind.RoundRect, 0f, 0f, ChipW, ChipH, InteractUi.Panel, 14f);
                CentreChild(chip.rectTransform, Offsets[k], ChipW, ChipH);
                chip.OutlinePx = 4f;
                chip.RimPx = 2f;
                _chips[k] = chip;
                VectorShape icon = MenuUi.Shape(chip.transform, "Icon", PingWords.Shape[k], 12f, 11f, 28f, 28f, PingWords.Colour((PingKind)k), 4f);
                icon.RimPx = 0f;
                _icons[k] = icon;
                _labels[k] = MenuUi.Label(chip.transform, "Label", CMTokens.Ui, UiScale.TypeSmall, InteractUi.Cream, TextAnchor.MiddleLeft, 48f, 0f, ChipW - 56f, ChipH,
                    PingWords.Upper[k], 2f);
            }
            _rt.gameObject.SetActive(false);
        }

        static void CentreChild(RectTransform rt, Vector2 at, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = at;
        }

        /// <summary>The call a direction picks: 0 up, 1 right, 2 down, 3 left; -1 inside the dead zone.</summary>
        public static int Sector(Vector2 d, float deadZone)
        {
            if (d.sqrMagnitude < deadZone * deadZone) return -1;
            if (Mathf.Abs(d.y) >= Mathf.Abs(d.x)) return d.y >= 0 ? (int)PingKind.Attack : (int)PingKind.Defend;
            return d.x >= 0 ? (int)PingKind.OnMyWay : (int)PingKind.Help;
        }

        /// <summary>Opens at a canvas-root point (centre origin) for the sim point (x, z).</summary>
        public void Open(double x, double z, Vector2 rootLocal, Rect rootBounds, float now, bool fromMap)
        {
            if (_rt == null) return;
            X = x;
            Z = z;
            FromMap = fromMap;
            _openedAt = now;
            IsOpen = true;
            Selected = -1;
            Vector2 half = _rt.sizeDelta * 0.5f;
            rootLocal.x = Mathf.Clamp(rootLocal.x, rootBounds.xMin + half.x, Mathf.Max(rootBounds.xMin + half.x, rootBounds.xMax - half.x));
            rootLocal.y = Mathf.Clamp(rootLocal.y, rootBounds.yMin + half.y, Mathf.Max(rootBounds.yMin + half.y, rootBounds.yMax - half.y));
            _rt.anchoredPosition = rootLocal;
            Paint();
            _rt.gameObject.SetActive(true);
        }

        public Vector2 Centre => _rt != null ? _rt.anchoredPosition : Vector2.zero;

        /// <summary>Steers with a direction in root units from the wheel centre (mouse) or a stick scaled by Radius.</summary>
        public void Steer(Vector2 d)
        {
            if (!IsOpen) return;
            int s = Sector(d, DeadZone);
            if (s == Selected) return;
            Selected = s;
            Paint();
            if (s >= 0) _needlePivot.localEulerAngles = new Vector3(0f, 0f, s == 0 ? 90f : s == 1 ? 0f : s == 2 ? -90f : 180f);
        }

        void Paint()
        {
            _needle.gameObject.SetActive(Selected >= 0);
            for (int k = 0; k < 4; k++)
            {
                bool on = k == Selected;
                _chips[k].SetFill(on ? InteractUi.Brass : InteractUi.Panel);
                _labels[k].color = on ? InteractUi.Navy : InteractUi.Cream;
                float s = on ? 1.08f : 1f;
                _chips[k].rectTransform.localScale = new Vector3(s, s, 1f);
            }
            HudText.Set(_hubText, Selected >= 0 ? "RELEASE" : "PING");
        }

        /// <summary>
        /// Closes the wheel. Returns true with the call to place: the selected one, or Attack on a quick tap. A hold released
        /// in the centre returns false (cancelled).
        /// </summary>
        public bool Release(float now, out PingKind kind)
        {
            kind = PingKind.Attack;
            if (!IsOpen) return false;
            bool tap = now - _openedAt <= TapSeconds;
            int sel = Selected;
            Cancel();
            if (sel >= 0) { kind = (PingKind)sel; return true; }
            return tap;
        }

        public void Cancel()
        {
            IsOpen = false;
            Selected = -1;
            if (_rt != null && _rt.gameObject.activeSelf) _rt.gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// Pings drawn in the world (projected every frame, clamped to the screen edge when off screen, with the distance) and
    /// on the HUD minimap (children of GameHud.MapArea, through the minimap's projection). Fixed pools; fade with
    /// PingBook.Alpha; a short pop when placed (view-only, real time).
    /// </summary>
    public sealed class PingMarkers
    {
        readonly bool[] _wordShown = new bool[PingBook.Capacity];
        /// <summary>
        /// fix/hud-containment-3: a world ping marker never sits on the bottom corners' panels. The left corner (player
        /// card, class kit, coin chip: the left stack up to the kit's top) and the right corner (minimap) push the marker up
        /// to just above them. local and r are in the marker root's units (reference px), r the root's rect.
        /// </summary>
        public static Vector2 OffPanels(Vector2 local, Rect r)
        {
            const float pad = 24f;
            float leftRight = r.xMin + Mathf.Max(HudZones.PlayerCard.xMax, HudZones.Kit.xMax) + pad;
            float leftTop = r.yMin + (HudLayout.RefH - HudZones.Kit.y) + pad;
            if (local.x < leftRight && local.y < leftTop) local.y = leftTop;
            float rightLeft = r.xMax - (HudLayout.RefW - HudZones.Minimap.x) - pad;
            float rightTop = r.yMin + (HudLayout.RefH - HudZones.Minimap.y) + pad;
            if (local.x > rightLeft && local.y < rightTop) local.y = rightTop;
            return local;
        }

        const int N = PingBook.Capacity;
        const float PopSeconds = 0.22f, EdgePad = 64f;
        readonly RectTransform[] _world = new RectTransform[N];
        readonly CanvasGroup[] _worldGroup = new CanvasGroup[N];
        readonly VectorShape[] _worldShape = new VectorShape[N];
        readonly Text[] _worldWord = new Text[N], _worldDist = new Text[N];
        readonly RectTransform[] _mini = new RectTransform[N];
        readonly CanvasGroup[] _miniGroup = new CanvasGroup[N];
        readonly VectorShape[] _miniShape = new VectorShape[N];
        readonly int[] _serial = new int[N];
        readonly float[] _popAt = new float[N];
        RectTransform _root;
        RectTransform _mapArea;
        static readonly string[] Metres = BuildMetres();
        // fix/hud-edge-markers-2: the marker's real box (ring, shape, word and distance label) measured from the built objects.
        readonly Rect[] _box = new Rect[N];
        Canvas _canvas;
        static readonly Vector3[] Corners4 = new Vector3[4];

        /// <summary>The world marker for slot i (tests read its built children).</summary>
        public RectTransform WorldMarker(int i) => _world[i];

        /// <summary>fix/hud-edge-markers-2: the bounds of every child of a built marker in the marker's own units around its
        /// pivot (its ring, its shape, its word and its distance label, enabled or not). Allocation-free.</summary>
        public static Rect MeasureBox(RectTransform marker)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            for (int c = 0; c < marker.childCount; c++)
            {
                if (!(marker.GetChild(c) is RectTransform ch)) continue;
                ch.GetLocalCorners(Corners4);
                for (int k = 0; k < 4; k++)
                {
                    Vector3 q = marker.InverseTransformPoint(ch.TransformPoint(Corners4[k]));
                    x0 = Mathf.Min(x0, q.x); y0 = Mathf.Min(y0, q.y); x1 = Mathf.Max(x1, q.x); y1 = Mathf.Max(y1, q.y);
                }
            }
            Rect own = marker.rect;
            if (x0 > x1) return own;
            return Rect.MinMaxRect(Mathf.Min(x0, own.xMin), Mathf.Min(y0, own.yMin), Mathf.Max(x1, own.xMax), Mathf.Max(y1, own.yMax));
        }

        /// <summary>
        /// fix/hud-edge-markers-2 (candidate 7: an off-screen "Attack!" ping, triangle and "33m", sat on the COINS box over
        /// its count): an edge ping slides along the free screen edge with its whole measured box clear of every HUD panel
        /// (HudEdgeMarkers: layout panels, the coins box included, plus the live keep-out panels). It used to clamp to the
        /// edge and then only hop to just above the minimap, which is where the coins box sits. local and r: the marker
        /// root's units (r = the root's rect, local relative to its pivot); scale = the marker's local scale.
        /// </summary>
        public Vector2 PlaceEdge(int i, Vector2 local, Rect r, float scale)
        {
            if (_canvas == null && _root != null) _canvas = _root.GetComponentInParent<Canvas>();
            float sf = _canvas != null ? Mathf.Max(1e-4f, _canvas.scaleFactor) : 1f;
            float k = HudLayout.Scale(r.width * sf, r.height * sf) / sf;
            Rect box = _box[i];
            Vector2 off = box.center * scale;
            Vector2 half = box.size * (0.5f * scale / Mathf.Max(1e-4f, k));
            Vector2 got = HudEdgeMarkers.PlaceLive(local + off - r.min, half, r.width, r.height, k, sf, EdgePad);
            return got + r.min - off;
        }

        static string[] BuildMetres()
        {
            var a = new string[1000];
            for (int i = 0; i < a.Length; i++) a[i] = i.ToString(System.Globalization.CultureInfo.InvariantCulture) + "m";
            return a;
        }

        public void Build(RectTransform root)
        {
            _root = root;
            for (int i = 0; i < N; i++)
            {
                RectTransform rt = InteractUi.Centred(root, "World Ping " + i, 60f, 60f);
                _worldGroup[i] = rt.gameObject.AddComponent<CanvasGroup>();
                _worldGroup[i].blocksRaycasts = false;
                VectorShape ring = MenuUi.Shape(rt, "Ring", ShapeKind.Circle, 4f, 4f, 52f, 52f, new Color(0, 0, 0, 0), 8f);
                ring.OutlinePx = 3f;
                ring.RimPx = 2f;
                _worldShape[i] = MenuUi.Shape(rt, "Shape", ShapeKind.TriangleDown, 14f, 14f, 32f, 32f, CMTokens.MeterOrange.Color, 5f);
                _worldWord[i] = MenuUi.Label(rt, "Word", CMTokens.Ui, UiScale.TypeMin, InteractUi.Cream, TextAnchor.MiddleCenter, -50f, -24f, 160f, 22f, "", 2.5f);
                _worldDist[i] = MenuUi.Label(rt, "Distance", CMTokens.Mono, UiScale.TypeMin, InteractUi.Cream, TextAnchor.MiddleCenter, -10f, 60f, 80f, 20f, "", 2.5f);
                rt.gameObject.SetActive(false);
                _world[i] = rt;
                _box[i] = MeasureBox(rt);
            }
        }

        /// <summary>Adds the minimap layer under the HUD's map area (once it exists).</summary>
        public void BindMinimap(RectTransform mapArea)
        {
            if (mapArea == null || _mapArea == mapArea) return;
            _mapArea = mapArea;
            for (int i = 0; i < N; i++)
            {
                var go = new GameObject("Ping " + i, typeof(RectTransform));
                go.layer = 5;
                go.transform.SetParent(mapArea, false);
                RectTransform rt = (RectTransform)go.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(14f, 14f);
                _miniGroup[i] = go.AddComponent<CanvasGroup>();
                _miniGroup[i].blocksRaycasts = false;
                _miniShape[i] = MenuUi.Shape(rt, "Shape", ShapeKind.TriangleDown, 0f, 0f, 14f, 14f, CMTokens.MeterOrange.Color, 3f);
                _miniShape[i].OutlinePx = 1.5f;
                _miniShape[i].RimPx = 0f;
                go.SetActive(false);
                _mini[i] = rt;
            }
        }

        /// <summary>Per frame: places and fades every live ping. Allocation-free.</summary>
        public void Tick(World w, UnityEngine.Camera cam, float realNow, int me)
        {
            if (_root == null) return;
            double now = w != null ? w.Match.Time : 0;
            MinimapProjection proj = MinimapGeometry.Projection;
            Rect r = _root.rect;
            for (int i = 0; i < N; i++)
            {
                Ping p = Pings.Book.Get(i);
                float a = w != null ? PingBook.Alpha(p, now) : 0f;
                bool on = a > 0f && cam != null && w.Match.Phase != MatchPhase.Ended;   // fix/results-hide-pings-1: never over the results
                if (_world[i].gameObject.activeSelf != on) _world[i].gameObject.SetActive(on);
                bool miniOn = a > 0f && _mini[i] != null && w.Match.Phase != MatchPhase.Ended;
                if (_mini[i] != null && _mini[i].gameObject.activeSelf != miniOn) _mini[i].gameObject.SetActive(miniOn);
                if (a <= 0f) continue;
                if (_serial[i] != p.Serial)
                {
                    _serial[i] = p.Serial;
                    _popAt[i] = realNow;
                    Color c = PingWords.Colour(p.Kind);
                    _worldShape[i].Kind = PingWords.Shape[(int)p.Kind];
                    _worldShape[i].SetFill(c);
                    _worldShape[i].SetVerticesDirty();
                    HudText.Set(_worldWord[i], PingWords.Upper[(int)p.Kind]);
                    _wordShown[i] = true;
                    _worldWord[i].enabled = true;   // a new call in this slot shows its word until its line is up
                    if (_miniShape[i] != null)
                    {
                        _miniShape[i].Kind = PingWords.Shape[(int)p.Kind];
                        _miniShape[i].SetFill(c);
                        _miniShape[i].SetVerticesDirty();
                    }
                }
                float pop = Mathf.Clamp01((realNow - _popAt[i]) / PopSeconds);
                float scale = 1f + 0.35f * (1f - pop) * (1f - pop);
                if (miniOn)
                {
                    Vector2 px = proj.ToPixel(p.X, p.Z);
                    _mini[i].anchoredPosition = new Vector2(px.x, -px.y);
                    _miniGroup[i].alpha = a;
                }
                if (!on) continue;
                Vector3 world = SimSpace.ToWorld(p.X, GroundHeight.At(w.Map, p.X, p.Z) + 1.2, p.Z);
                Vector3 sp = cam.WorldToScreenPoint(world);
                bool behind = sp.z < 0f;
                Vector2 screen = new Vector2(sp.x, sp.y);
                if (behind) screen = new Vector2(cam.pixelWidth, cam.pixelHeight) - screen;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, cam, out Vector2 local);
                bool inside = !behind && local.x > r.xMin + EdgePad && local.x < r.xMax - EdgePad && local.y > r.yMin + EdgePad && local.y < r.yMax - EdgePad;
                if (!inside)
                {
                    local.x = Mathf.Clamp(local.x, r.xMin + EdgePad, r.xMax - EdgePad);
                    local.y = Mathf.Clamp(local.y, r.yMin + EdgePad, r.yMax - EdgePad);
                    scale *= 0.8f;
                    local = PlaceEdge(i, local, r, scale);   // fix/hud-edge-markers-2: clear of every panel, the coins box too
                    if (EdgeSpread.On && me >= 0 && me < w.ActorCount)
                    {
                        // mv-6 readability-4 item 1: spread from the other edge markers, the 4 nearest only
                        double ex = p.X - w.X[me], ez = p.Z - w.Z[me];
                        Rect box = _box[i];
                        Vector2 off = box.center * scale;
                        Vector2 got = EdgeSpread.Spread(300 + i, local + off - r.min, box.size * (0.5f * scale), r.width, r.height, (float)Math.Sqrt(ex * ex + ez * ez), out bool spreadShown);
                        local = got + r.min - off;
                        if (!spreadShown) a = 0f;
                    }
                }
                else local = OffPanels(local, r);   // fix/hud-containment-3 (walk: ping markers on the class card)
                // fix/hud-containment-5 (owner: "Fern: Help!" in the feed and "NEED HELP 10m" beside it said the same thing):
                // while the call's line is in the feed the marker keeps its shape and distance and drops its word
                bool word = !PingFeed.Showing(p.Serial);
                if (_wordShown[i] != word) { _wordShown[i] = word; _worldWord[i].enabled = word; }
                _world[i].anchoredPosition = local;
                _world[i].localScale = new Vector3(scale, scale, 1f);
                _worldGroup[i].alpha = a;
                if (me >= 0 && me < w.ActorCount)
                {
                    double dx = p.X - w.X[me], dz = p.Z - w.Z[me], far = Math.Sqrt(dx * dx + dz * dz);
                    if (DemoHud.Active) DemoHudUi.AsDistance(_worldDist[i]);
                    HudText.Set(_worldDist[i], DemoHud.Active ? DemoHudWords.Metres(far) : Metres[Math.Min(999, (int)Math.Round(far))]);
                }
            }
        }

        public bool WorldShown(int slot) => _world[slot] != null && _world[slot].gameObject.activeSelf;
        public bool MinimapShown(int slot) => _mini[slot] != null && _mini[slot].gameObject.activeSelf;
        public Vector2 MinimapPos(int slot) => _mini[slot] != null ? _mini[slot].anchoredPosition : Vector2.zero;
    }

    /// <summary>
    /// The ping feed: up to four short lines above the player card ("You: Attack here, the hill"), newest at the bottom,
    /// each fading after PingBook.Life seconds. Lines come from PingWords.FeedLine (built once), so a ping allocates nothing.
    /// </summary>
    public sealed class PingFeed
    {
        /// <summary>fix/hud-containment-5: the one lane for teammate calls holds two lines (was 4), each in 0.2 s, held
        /// LineLife, out 0.4 s; an older line steps out when a third arrives.</summary>
        public const int Lines = 2;
        public const float LineLife = 4f, FadeIn = 0.2f;
        // owner walk 1: the feed sits above the coin chip (Bottom was 196 and the bottom line ran under the chip)
        static float Bottom => HudZones.PingFeedBottom;
        const float LineH = HudZones.PingLineH, Left = 28f, Life = LineLife, Fade = 0.4f;
        readonly int[] _serialAt = new int[Lines];
        static PingFeed _live;

        /// <summary>The call with this serial has its line in the feed now (the world marker then drops its word).</summary>
        public static bool Showing(int serial)
        {
            PingFeed f = _live;
            if (f == null || serial == 0) return false;
            for (int i = 0; i < Lines; i++)
                if (f._rt[i] != null && f._rt[i].gameObject.activeSelf && f._serialAt[i] == serial) return true;
            return false;
        }
        readonly RectTransform[] _rt = new RectTransform[Lines];
        readonly Text[] _text = new Text[Lines];
        readonly VectorShape[] _icon = new VectorShape[Lines];
        readonly CanvasGroup[] _group = new CanvasGroup[Lines];
        readonly float[] _at = new float[Lines];
        int _count;
        static readonly string[] WaitLines = BuildWait();

        static string[] BuildWait()
        {
            var a = new string[7];
            for (int i = 0; i < a.Length; i++) a[i] = "Too many pings: wait " + i + " s";
            return a;
        }

        public void Build(RectTransform root)
        {
            for (int i = 0; i < Lines; i++)
            {
                RectTransform rt = MenuUi.Rt(root, "Ping Line " + i);
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0f, 0f);
                rt.sizeDelta = new Vector2(520f, LineH);
                _group[i] = rt.gameObject.AddComponent<CanvasGroup>();
                _group[i].blocksRaycasts = false;
                _icon[i] = MenuUi.Shape(rt, "Icon", ShapeKind.TriangleDown, 0f, 4f, 22f, 22f, CMTokens.MeterOrange.Color, 4f);
                _icon[i].RimPx = 0f;
                _text[i] = MenuUi.Label(rt, "Text", CMTokens.Ui, UiScale.TypeSmall, InteractUi.Cream, TextAnchor.MiddleLeft, 32f, 0f, 488f, LineH, "", 2.5f);
                rt.gameObject.SetActive(false);
                _rt[i] = rt;
                HudZones.RegisterPanel(rt);   // fix/hud-containment-5: no name tag through a teammate call line ("FerGALElp!")
            }
        }

        public string LastLine => _count > 0 ? _text[(_count - 1) % Lines].text : null;

        public void Add(Ping p, float realNow) => Push(p.Serial, (PingWords.LineOverride != null ? PingWords.LineOverride(p) : null) ??
            PingWords.FeedLine[(int)p.Kind, Mathf.Clamp(p.Place, 0, PingWords.Places.Length - 1)], PingWords.Shape[(int)p.Kind], PingWords.Colour(p.Kind), realNow);

        /// <summary>Mechanics depth: any team line (hand-offs, power-ups, bot answers) in the same column and style.</summary>
        public void AddLine(string line, ShapeKind shape, Color c, float realNow) => Push(0, line, shape, c, realNow);

        public void AddRefused(double waitSeconds, float realNow) =>
            Push(0, WaitLines[Mathf.Clamp(Mathf.CeilToInt((float)waitSeconds), 0, WaitLines.Length - 1)], ShapeKind.Diamond, CMTokens.Stone.Color, realNow);

        void Push(int serial, string line, ShapeKind shape, Color c, float realNow)
        {
            if (DemoHud.Active) { DemoMessages.Say(line, Urgency.Note, 2.5f); return; }   // the marker on the ground stays
            if (_rt[0] == null) return;
            _live = this;
            int slot = _count % Lines;
            _serialAt[slot] = serial;
            _count++;
            HudText.Set(_text[slot], line);
            _icon[slot].Kind = shape;
            _icon[slot].SetFill(c);
            _icon[slot].SetVerticesDirty();
            _at[slot] = realNow;
            _rt[slot].gameObject.SetActive(true);
        }

        /// <summary>Per frame: stacks the live lines (newest lowest) and fades the old ones.</summary>
        public void Tick(float realNow)
        {
            if (_rt[0] == null) return;
            int row = 0;
            for (int k = 0; k < Lines; k++)
            {
                int slot = ((_count - 1 - k) % Lines + Lines) % Lines;
                if (k >= _count || !_rt[slot].gameObject.activeSelf) continue;
                float age = realNow - _at[slot];
                if (age >= Life) { _rt[slot].gameObject.SetActive(false); continue; }
                _group[slot].alpha = age < FadeIn ? age / FadeIn : age > Life - Fade ? (Life - age) / Fade : 1f;
                _rt[slot].anchoredPosition = new Vector2(Left, Bottom + row * (LineH + 4f));
                row++;
            }
        }
    }
}
