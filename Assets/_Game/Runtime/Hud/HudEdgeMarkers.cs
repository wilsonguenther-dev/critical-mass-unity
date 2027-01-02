using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// fix/hud-edge-markers-1: where an off-screen edge marker (the hill pointer, the supply-drop pointer) may sit. The owner's
    /// rule is that no HUD item overlaps another; a live match showed the drop pointer drawn on the COINS panel with its
    /// distance label on the minimap's top edge (sheet-walls-5b38dff). A marker is a box (badge plus distance label), not a
    /// point: it sits on the screen's inset edge and slides along that edge, both ways, to the nearest spot where the whole
    /// box clears every HUD panel by Margin. If the edge has no free spot it tries a ring further in.
    /// Panels: the fixed layout rects (score bar, Kaiju rage panel, portrait and ability row, minimap, coins, power-up
    /// timer, build bank, objective strip with the resource row) plus every live HudKeepOut panel (kill feed, recap).
    /// Space: origin bottom-left, y up, in the caller's units; k = caller units per HUD reference unit (1920 x 1080).
    /// Fixed arrays, no allocation; view only.
    /// </summary>
    public static class HudEdgeMarkers
    {
        /// <summary>Half size of a marker in reference units: the 48 px badge plus the distance label under it.</summary>
        public static readonly Vector2 MarkerHalf = new Vector2(44f, 60f);
        public const float Margin = 8f, Step = 6f, RingStep = 16f;
        public const int Rings = 16, LayoutCount = 8;
        public const int MaxPanels = LayoutCount + HudKeepOut.Max;
        static readonly Rect[] Buf = new Rect[MaxPanels];

        /// <summary>Layout panel i in reference space (y down from the top).</summary>
        public static Rect LayoutRef(int i)
        {
            switch (i)
            {
                case 0: return HudLayout.RefRect(HudCluster.Match);     // top score bar and hill bar
                case 1: return HudLayout.RefRect(HudCluster.Kaiju);     // Kaiju rage panel
                case 2: return HudLayout.RefRect(HudCluster.Player);    // portrait and ability row
                case 3: return HudLayout.RefRect(HudCluster.Minimap);
                case 4: return HudZones.Coins;
                case 5: return HudZones.Power;                          // power-up timer, left of the coins
                case 6: return HudZones.Kit;                            // team build bank, above the portrait row
                default: return HudZones.Job;                           // objective strip, resource row, event banner
            }
        }

        public static string LayoutName(int i) =>
            i switch { 0 => "score bar", 1 => "Kaiju panel", 2 => "portrait row", 3 => "minimap", 4 => "coins", 5 => "power-up", 6 => "build bank", _ => "objective strip" };

        /// <summary>A reference rect (y down) in a w x h space (y up), k units per reference unit, held to its nearest side
        /// (or centred when it spans the middle), the way the HUD anchors its clusters.</summary>
        public static Rect ToSpace(Rect r, float w, float h, float k)
        {
            float cx = HudLayout.RefW * 0.5f, cy = HudLayout.RefH * 0.5f;
            float x0 = r.xMin < cx && r.xMax > cx ? w * 0.5f + (r.xMin - cx) * k
                : r.center.x < cx ? r.xMin * k : w - (HudLayout.RefW - r.xMin) * k;
            float top = r.center.y < cy ? r.yMin * k : h - (HudLayout.RefH - r.yMin) * k;
            return new Rect(x0, h - top - r.height * k, r.width * k, r.height * k);
        }

        /// <summary>Fills buf with the layout panels in a w x h space; returns the count.</summary>
        public static int LayoutPanels(float w, float h, float k, Rect[] buf)
        {
            for (int i = 0; i < LayoutCount; i++) buf[i] = ToSpace(LayoutRef(i), w, h, k);
            return LayoutCount;
        }

        /// <summary>The marker's box at centre p.</summary>
        public static Rect Box(Vector2 p, Vector2 halfRef, float k) =>
            new Rect(p.x - halfRef.x * k, p.y - halfRef.y * k, 2f * halfRef.x * k, 2f * halfRef.y * k);

        /// <summary>Live placement: layout panels plus the live HudKeepOut panels (screen px / pxPerUnit).</summary>
        // fix/frame-cost-1: up to 8 edge pings, the hill pointer and the drop pointer each gathered the panel list (8 layout
        // rects plus up to 16 live RectTransform corner projections) every frame. Gathered once per frame per space now.
        static int _cacheFrame = -1, _cacheN;
        static float _cw, _ch, _ck, _cp;

        /// <summary>Clear space between the hill's mark and a box: beside the health box it read as a part of it.</summary>
        public const float HillAir = 34f, LeastAir = 12f;

        static readonly float[] Airs = { HillAir, LeastAir };

        /// <summary>The hill's mark: as far out as it fits on the line from the fighter that his arrow points along, so that it always stands on the side to
        /// walk to. Where a box is in the way it comes further in instead of sliding along the edge to another side. Pure.</summary>
        public static bool OnTheRay(Vector2 from, Vector2 dir, Vector2 halfRef, float w, float h, float k, float inset, Rect[] panels, int n, out Vector2 at, float share = 0f, int airs = 1)
        {
            float hx = halfRef.x * k, hy = halfRef.y * k, ix = Mathf.Max(inset, hx + 2f * k), iy = Mathf.Max(inset, hy + 2f * k);
            from = new Vector2(Mathf.Clamp(from.x, ix, Mathf.Max(ix, w - ix)), Mathf.Clamp(from.y, iy, Mathf.Max(iy, h - iy)));
            dir = dir.sqrMagnitude < 1e-6f ? Vector2.up : dir.normalized;
            float tx = dir.x > 1e-4f ? (w - ix - from.x) / dir.x : dir.x < -1e-4f ? (ix - from.x) / dir.x : float.MaxValue;
            float ty = dir.y > 1e-4f ? (h - iy - from.y) / dir.y : dir.y < -1e-4f ? (iy - from.y) / dir.y : float.MaxValue;
            float full = Mathf.Min(tx, ty), least = Mathf.Min(full, Mathf.Max(hy * 1.2f, full * share));
            for (int a = 0; a < airs; a++)   // between large boxes (TV size) there is not everywhere room for all of the air
                for (float t = full; t >= least; t -= Step * k)
                {
                    at = from + dir * t;
                    if (Free(at, hx, hy, Airs[a] * k, w, h, panels, n)) return true;
                }
            at = from + dir * full;
            return false;
        }

        /// <summary>A mark at the edge belongs near the edge: this much of the way out at least, and up to so many degrees beside the line to get there.</summary>
        public const float EdgeShare = 0.65f;
        public const int EdgeTurn = 35;

        /// <summary>Where it stands: near the edge, on the line from him to the hill or a little beside it; where boxes fill that side further in, on the line;
        /// and where there is no room for that either (between him and the line of words at TV size) up to 60 degrees to a side. The arrow on it always shows the
        /// true way. Pure.</summary>
        public static Vector2 NearTheRay(Vector2 from, Vector2 dir, Vector2 halfRef, float w, float h, float k, float inset, Rect[] panels, int n)
        {
            int side = 0;
            return NearTheRay(from, dir, halfRef, w, h, k, inset, panels, n, -1, ref side);
        }

        /// <summary>The same, and never on the fighter himself: panels[body] is where his own body stands on the screen (-1 = not seen). In third person he fills
        /// the line to a hill straight behind him, so the mark stands beside his legs then. side is the side of him it stood on last (-1 left, 1 right, 0 none yet):
        /// while the hill is about straight behind him it stays there and does not jump from one side to the other. Pure.</summary>
        public static Vector2 NearTheRay(Vector2 from, Vector2 dir, Vector2 halfRef, float w, float h, float k, float inset, Rect[] panels, int n, int body, ref int side)
        {
            dir = dir.sqrMagnitude < 1e-6f ? Vector2.up : dir.normalized;
            Rect him = body >= 0 ? panels[body] : Nowhere;
            Vector2 at = Near(from, dir, halfRef, w, h, k, inset, panels, n, him, Mathf.Abs(dir.x) < SideKeep ? side : 0, side);
            if (body >= 0) side = at.x > him.xMax ? 1 : at.x < him.xMin ? -1 : side;
            return at;
        }

        /// <summary>So far to the left or right (the sine of 15 degrees) the hill still counts as straight behind him.</summary>
        public const float SideKeep = 0.26f;
        /// <summary>The place of a body that is not on the screen.</summary>
        public static readonly Rect Nowhere = new Rect(-1e6f, -1e6f, 0f, 0f);

        static Vector2 Near(Vector2 from, Vector2 dir, Vector2 halfRef, float w, float h, float k, float inset, Rect[] panels, int n, Rect him, int keep, int side)
        {
            bool line = OnTheRay(from, dir, halfRef, w, h, k, inset, panels, n, out Vector2 first);
            // he fills the whole way to the edge: even out there the mark would be on him
            if (!line && him.width > 0f && Box(first, halfRef + new Vector2(LeastAir, LeastAir), k).Overlaps(him) &&
                Beside(him, from, dir, halfRef, w, h, k, inset, panels, n, side, keep != 0, out Vector2 at)) return at;
            if (Turned(from, dir, halfRef, w, h, k, inset, panels, n, 0, EdgeTurn, EdgeShare, 1, out at, keep)) return at;
            if (line) return first;
            if (Turned(from, dir, halfRef, w, h, k, inset, panels, n, 0, 60, 0f, 2, out at, keep)) return at;
            if (him.width > 0f && Beside(him, from, dir, halfRef, w, h, k, inset, panels, n, side, keep != 0, out at)) return at;
            return Place(first, halfRef, w, h, k, inset, panels, n);
        }

        /// <summary>Right beside his body, at the height that is nearest to the way the arrow points; of his two sides the nearer one, and the side it stood on
        /// last has the better claim.</summary>
        static bool Beside(Rect him, Vector2 from, Vector2 dir, Vector2 halfRef, float w, float h, float k, float inset, Rect[] panels, int n, int side, bool behind, out Vector2 at)
        {
            float hx = halfRef.x * k, hy = halfRef.y * k, low = Mathf.Max(inset, hy + 2f * k), best = float.MaxValue;
            at = from;
            for (int a = 0; a < Airs.Length; a++)
                for (int s = -1; s <= 1; s += 2)
                {
                    float air = Airs[a] * k + 1f, x = s > 0 ? him.xMax + air + hx : him.xMin - air - hx;
                    for (float y = low; y <= h - low; y += Step * k)
                    {
                        var p = new Vector2(x, y);
                        if (!Free(p, hx, hy, Airs[a] * k, w, h, panels, n)) continue;
                        float off = Vector2.Angle(p - from, dir) + 15f * a - (s != side ? 0f : behind ? 40f : 10f);
                        if (off < best) { best = off; at = p; }
                    }
                }
            return best < float.MaxValue;
        }

        // ---- my own fighter on the sandbox match screen, in screen px: the first obstacle of the list, for every mark at the edge
        static Rect _him = Nowhere;
        static int _himFrame = -9, _hillSide;

        /// <summary>Where my own body stands on the screen now, in px from the bottom left; Nowhere when it is not drawn.</summary>
        public static void Himself(Rect px) { _him = px; _himFrame = Time.frameCount; }

        // ---- the kaiju that is drawn, in screen px: the second obstacle of the list
        static Rect _beast = Nowhere, _beastFace = Nowhere;
        static int _beastFrame = -9;
        static bool _strict;
        static Vector2? _hillLast;

        /// <summary>Where the kaiju stands on the screen now, in px from the bottom left, and its head and chest alone; Nowhere when it is not there. Every mark at the
        /// edge keeps off head and chest. strict (it hatches, grows up, roars): the hill's mark keeps off all of it, and is put away when there is no room.</summary>
        public static void Beast(Rect whole, Rect face, bool strict) { _beast = whole; _beastFace = face; _strict = strict; _beastFrame = Time.frameCount; }

        /// <summary>The hill's mark clear of the kaiju: panels[beast] is its place in the list. strict: off the whole body first, then off head and chest; else off head
        /// and chest. last: where it stood in the picture before (null = nowhere): it does not leap to the other side of the kaiju while there is still room where it is.
        /// False: there is no place, and it would lie on head or chest in the moment that is for looking at them. Pure.</summary>
        public static bool OffTheKaiju(Vector2 from, Vector2 dir, Vector2 halfRef, float w, float h, float k, float inset, Rect[] panels, int n, int body, int beast, Rect whole, Rect face, bool strict,
            ref int side, ref Vector2? last, out Vector2 at)
        {
            float hx = halfRef.x * k, hy = halfRef.y * k;
            bool there = whole.width > 0f;
            int was = side;
            panels[beast] = !there ? Nowhere : strict ? whole : face;
            at = NearTheRay(from, dir, halfRef, w, h, k, inset, panels, n, body, ref side);
            if (!there) { last = null; return true; }
            bool free = Free(at, hx, hy, 0f, w, h, panels, n);
            if (!free && strict)
            {
                panels[beast] = face;
                side = was;
                at = NearTheRay(from, dir, halfRef, w, h, k, inset, panels, n, body, ref side);
                free = Free(at, hx, hy, 0f, w, h, panels, n);
            }
            if (last.HasValue && Vector2.Angle(at - from, last.Value - from) > Leap && Vector2.Angle(last.Value - from, dir) <= 60f &&
                Free(last.Value, hx, hy, LeastAir * k, w, h, panels, n)) { at = last.Value; free = true; }
            panels[beast] = face;   // for the marks after this one
            if (free) last = at; else last = null;
            return free || !strict || !Box(at, halfRef, k).Overlaps(face);
        }

        /// <summary>So many degrees round the fighter from one frame to the next are a leap.</summary>
        public const float Leap = 40f;

        static bool Turned(Vector2 from, Vector2 dir, Vector2 halfRef, float w, float h, float k, float inset, Rect[] panels, int n, int least, int most, float share, int airs, out Vector2 at, int keep)
        {
            for (int turn = least; turn <= most; turn += 5)
                for (int side = -1; side <= 1; side += 2)
                {
                    float a = turn * side * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
                    if (OnTheRay(from, new Vector2(dir.x * c - dir.y * s, dir.x * s + dir.y * c), halfRef, w, h, k, inset, panels, n, out at, share, airs) &&
                        (turn == 0 || (at.x - from.x) * keep >= 0f)) return true;
                }
            at = from;
            return false;
        }

        static Rect Scaled(Rect r, float by) => r.width <= 0f ? Nowhere : new Rect(r.x * by, r.y * by, r.width * by, r.height * by);

        /// <summary>The same on the screen as it is now, and the next marker keeps clear of it. False: it is not shown now (OffTheKaiju).</summary>
        public static bool PlaceHill(Vector2 from, Vector2 dir, Vector2 halfRef, float w, float h, float k, float pxPerUnit, float inset, out Vector2 at)
        {
            Gather(w, h, k, pxPerUnit);
            float free = DemoHud.PanelOpen ? FreeWidth(w, k) : w;
            if (Style.TvSize.On) inset = TvInset(inset, halfRef, k);
            if (!DemoHud.Active) at = NearTheRay(from, dir, halfRef, free, h, k, inset, Buf, _cacheN);
            else
            {
                bool there = Time.frameCount - _beastFrame <= 1;
                float to = pxPerUnit > 1e-4f ? 1f / pxPerUnit : 1f;
                if (!OffTheKaiju(from, dir, halfRef, free, h, k, inset, Buf, _cacheN, 0, 1, there ? Scaled(_beast, to) : Nowhere, there ? Scaled(_beastFace, to) : Nowhere, there && _strict, ref _hillSide, ref _hillLast, out at)) return false;
            }
            Remember(at, halfRef, k, pxPerUnit, Time.frameCount);
            return true;
        }

        /// <summary>A marker drawn where it is (not at the edge) that the markers placed after it this frame keep clear of, in screen px (EggTrail: the hill's mark over the hill).</summary>
        public static void Keep(Vector2 at, Vector2 halfRef, float w, float h, float k)
        {
            Gather(w, h, k, 1f);
            Remember(at, halfRef, k, 1f, Time.frameCount);
        }

        public static Vector2 PlaceLive(Vector2 want, Vector2 halfRef, float w, float h, float k, float pxPerUnit, float inset)
        {
            using var scope = Game.FrameCostMarkers.HudEdge.Auto();
            Gather(w, h, k, pxPerUnit);
            int frame = Time.frameCount;
            // the open demo board takes the right side: its left side is the screen's edge then
            float free = DemoHud.Active && DemoHud.PanelOpen ? FreeWidth(w, k) : w;
            if (DemoHud.Active && Style.TvSize.On) inset = TvInset(inset, halfRef, k);
            Vector2 at = Place(want, halfRef, free, h, k, inset, Buf, _cacheN);
            if (DemoHud.Active && Fitted) Remember(at, halfRef, k, pxPerUnit, frame);
            return at;
        }

        static void Gather(float w, float h, float k, float pxPerUnit)
        {
            int frame = Time.frameCount;
            if (frame != _cacheFrame || w != _cw || h != _ch || k != _ck || pxPerUnit != _cp)
            {
                // the sandbox match screen registers every box it draws, so the old layout's fixed boxes are not there to avoid
                bool demo = DemoHud.Active;
                int n = demo ? 2 : LayoutPanels(w, h, k, Buf);   // the demo's first two places are his own body and the kaiju, below
                float inv = pxPerUnit > 1e-4f ? 1f / pxPerUnit : 1f;
                for (int i = 0; i < HudKeepOut.Count && n < MaxPanels; i++)
                    if (HudKeepOut.ScreenRect(i, out Rect r)) Buf[n++] = new Rect(r.x * inv, r.y * inv, r.width * inv, r.height * inv);
                if (demo && _markFrame == frame)   // the markers placed before this one, whatever canvas they are on
                    for (int i = 0; i < _markN && n < MaxPanels; i++) Buf[n++] = new Rect(Marks[i].x * inv, Marks[i].y * inv, Marks[i].width * inv, Marks[i].height * inv);
                _cacheFrame = frame; _cw = w; _ch = h; _ck = k; _cp = pxPerUnit; _cacheN = n;
            }
            if (DemoHud.Active)
            {
                float to = pxPerUnit > 1e-4f ? 1f / pxPerUnit : 1f;
                Buf[0] = frame - _himFrame > 1 ? Nowhere : Scaled(_him, to);
                Buf[1] = frame - _beastFrame > 1 ? Nowhere : Scaled(_beastFace, to);
            }
        }

        /// <summary>The last marker found a free place. Without one it is not shown on the sandbox match screen: no marker lies on a
        /// box or on another marker.</summary>
        public static bool Fitted { get; private set; }
        /// <summary>Markers placed so far this frame on the sandbox match screen.</summary>
        public static int PlacedNow => _markFrame == Time.frameCount ? _markN : 0;

        // The sandbox match screen: a marker placed this frame is an obstacle for the next one, so no two share a spot and none
        // is pushed onto a box afterwards. Kept in screen px, because the markers live on canvases with different units.
        const int MaxMarks = 24;
        /// <summary>Clear space kept round a marker, on top of Margin, so neighbours do not read as one.</summary>
        public const float MarkGap = 14f;

        /// <summary>At TV SIZE the whole marker, its words too, stands clear of the outer 5 % of the picture.</summary>
        public static float TvInset(float inset, Vector2 halfRef, float k) =>
            Mathf.Max(inset, (Style.TvSize.EdgeX + Mathf.Max(halfRef.x, halfRef.y)) * k);

        /// <summary>How wide the screen is up to the open demo board, in the caller's units.</summary>
        public static float FreeWidth(float w, float k) => w - (HudLayout.RefW - DemoHudLayout.PanelBoard.x) * k;

        /// <summary>What a marker placed at p takes from the next one.</summary>
        public static Rect Taken(Vector2 p, Vector2 halfRef, float k) => Box(p, halfRef + new Vector2(MarkGap, MarkGap), k);
        static readonly Rect[] Marks = new Rect[MaxMarks];
        static int _markN, _markFrame = -1;

        static void Remember(Vector2 at, Vector2 halfRef, float k, float pxPerUnit, int frame)
        {
            if (_markFrame != frame) { _markFrame = frame; _markN = 0; }
            Rect b = Taken(at, halfRef, k);
            if (_cacheN < MaxPanels) Buf[_cacheN++] = b;
            if (_markN < MaxMarks) Marks[_markN++] = new Rect(b.x * pxPerUnit, b.y * pxPerUnit, b.width * pxPerUnit, b.height * pxPerUnit);
        }

        /// <summary>
        /// The marker centre nearest to want, on the screen's edge inset by inset (or a ring further in), whose box clears
        /// every panel by Margin and stays on screen. want is first moved to the nearest point of that edge.
        /// </summary>
        public static Vector2 Place(Vector2 want, Vector2 halfRef, float w, float h, float k, float inset, Rect[] panels, int n)
        {
            float hx = halfRef.x * k, hy = halfRef.y * k, m = Margin * k, step = Mathf.Max(1f, Step * k);
            float baseIns = Mathf.Max(inset, Mathf.Max(hx, hy) + 2f * k);
            Vector2 first = want;
            Fitted = true;
            for (int ring = 0; ring < Rings; ring++)
            {
                float ins = baseIns + ring * RingStep * k;
                float x0 = ins, x1 = w - ins, y0 = ins, y1 = h - ins;
                if (x1 <= x0 || y1 <= y0) break;
                float rw = x1 - x0, rh = y1 - y0, len = 2f * (rw + rh);
                float t = ToT(want, x0, x1, y0, y1);
                Vector2 p0 = FromT(t, x0, y0, rw, rh);
                if (ring == 0) first = p0;
                for (float s = 0f; s <= len * 0.5f; s += step)
                {
                    Vector2 a = FromT(Wrap(t + s, len), x0, y0, rw, rh);
                    if (Free(a, hx, hy, m, w, h, panels, n)) return a;
                    if (s <= 0f) continue;
                    Vector2 b = FromT(Wrap(t - s, len), x0, y0, rw, rh);
                    if (Free(b, hx, hy, m, w, h, panels, n)) return b;
                }
            }
            Fitted = false;
            return first;
        }

        static bool Free(Vector2 p, float hx, float hy, float m, float w, float h, Rect[] panels, int n)
        {
            float bx0 = p.x - hx, bx1 = p.x + hx, by0 = p.y - hy, by1 = p.y + hy;
            if (bx0 < 0f || by0 < 0f || bx1 > w || by1 > h) return false;
            for (int i = 0; i < n; i++)
            {
                Rect r = panels[i];
                if (bx1 > r.xMin - m && bx0 < r.xMax + m && by1 > r.yMin - m && by0 < r.yMax + m) return false;
            }
            return true;
        }

        static float Wrap(float t, float len) => t < 0f ? t + len : t >= len ? t - len : t;

        // Perimeter: bottom edge left to right, right edge up, top edge right to left, left edge down.
        static Vector2 FromT(float t, float x0, float y0, float rw, float rh)
        {
            if (t < rw) return new Vector2(x0 + t, y0);
            t -= rw;
            if (t < rh) return new Vector2(x0 + rw, y0 + t);
            t -= rh;
            if (t < rw) return new Vector2(x0 + rw - t, y0 + rh);
            t -= rw;
            return new Vector2(x0, y0 + rh - Mathf.Min(t, rh));
        }

        static float ToT(Vector2 p, float x0, float x1, float y0, float y1)
        {
            float x = Mathf.Clamp(p.x, x0, x1), y = Mathf.Clamp(p.y, y0, y1);
            float rw = x1 - x0, rh = y1 - y0;
            float dl = x - x0, dr = x1 - x, db = y - y0, dt = y1 - y;
            float min = Mathf.Min(Mathf.Min(dl, dr), Mathf.Min(db, dt));
            if (min == db) return x - x0;
            if (min == dr) return rw + (y - y0);
            if (min == dt) return rw + rh + (x1 - x);
            return 2f * rw + rh + (y1 - y);
        }
    }
}
