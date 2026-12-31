using System.Collections.Generic;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Menu
{
    /// <summary>The four flat colours of a part of the bold menus.</summary>
    public readonly struct BoldPaint
    {
        /// <summary>The face, the lighter cut beside the chipped corner, the thin light top edge and the side under the face.</summary>
        public readonly Color Face, Facet, Edge, Side;

        public BoldPaint(string face, string facet, string edge, string side)
        {
            Face = CMTokens.ParseHex(face);
            Facet = CMTokens.ParseHex(facet);
            Edge = CMTokens.ParseHex(edge);
            Side = CMTokens.ParseHex(side);
        }

        BoldPaint(Color face, Color facet, Color edge, Color side)
        {
            Face = face;
            Facet = facet;
            Edge = edge;
            Side = side;
        }

        /// <summary>One colour everywhere.</summary>
        public static BoldPaint Flat(Color c) => new BoldPaint(c, c, c, c);

        /// <summary>The same with a face the match shows through a little.</summary>
        public BoldPaint Clear(float alpha) => new BoldPaint(CMTokens.WithAlpha(Face, alpha), Facet, Edge, Side);

        /// <summary>The same with another edge (orange: danger; ice: the bots are frozen).</summary>
        public BoldPaint Edged(Color edge) => new BoldPaint(Face, Facet, edge, Side);
    }

    /// <summary>
    /// The one shape of the bold look: a flat plate leaning 8 degrees (4 for the boxes of a match), a dark side under it, a thick ink outline and one
    /// chipped corner, top right. It is a drawn mesh and not a picture, so it is sharp at every size and costs no texture
    /// memory. The rect is the face: half its height up the lean sticks out at the top right and at the bottom left.
    /// The mesh is made again only when something changes.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BoldShape : MaskableGraphic
    {
        /// <summary>The lean of the menus and of every button: sideways px for each px up (8 degrees).</summary>
        public const float Lean = 0.14054f;

        /// <summary>This plate's own lean; 0 = straight.</summary>
        public float Slope = Lean;
        public BoldPaint Paint;
        public float Side, Chip, Ink = 5f;
        public bool Facet, Edge = true, Shadow = true;
        /// <summary>How thick the light top edge is, px; 0 = by the plate's height.</summary>
        public float EdgePx;
        /// <summary>The edge colour runs round the whole face, this many px thick, in place of the top edge; 0 = no.</summary>
        public float Frame;
        /// <summary>A gold bar at the left end: the navy button that is pointed at (BoldFocus off).</summary>
        public bool Marked;
        /// <summary>The piece that broke off the corner floats beside it (Play).</summary>
        public bool Shard;
        /// <summary>The chosen item, px; 0 = no ring. How far the ring stands out, dark rims and all; with Thin, how thick its
        /// cream is.</summary>
        public float RingPx;
        /// <summary>BoldFocus: the ring is a cream outline close round the ink, with a dark rim of RingRim outside it.</summary>
        public bool Thin;
        /// <summary>How much of the ring is seen as cream, px (tests).</summary>
        public float CreamPx => RingPx <= 0f ? 0f : Thin ? RingPx : RingPx * 0.75f - Mathf.Max(Ink, RingPx * 0.4f);
        /// <summary>The outline is the same on every page and for every device: this thick, with this dark rim.</summary>
        public const float RingWide = 6f, RingRim = 2f;
        /// <summary>A gold line along the lower edge, px: the tab that is open. 0 = none.</summary>
        public float Under;
        /// <summary>Not a plate but a soft shadow on the ground, dark in the middle and gone at the rect's edge.</summary>
        public bool Ground;

        static readonly List<Vector2> Body = new List<Vector2>(8);
        static readonly List<Vector2> Hull = new List<Vector2>(16);
        static readonly List<Vector2> Grown = new List<Vector2>(128);
        static readonly List<Vector2> Soft = new List<Vector2>(128);
        static readonly List<Vector2> Bit = new List<Vector2>(8);
        /// <summary>Where each corner's round part starts in the shape Grow made last.</summary>
        static readonly List<int> First = new List<int>(16);

        /// <summary>How far the ends of a part of this height lean out of its rect.</summary>
        public static float Out(float h, float lean = Lean) => h * lean * 0.5f;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            if (r.width <= 0.01f || r.height <= 0.01f) return;
            float px = canvas != null && canvas.scaleFactor > 0f ? 1f / canvas.scaleFactor : 1f;
            if (Ground)
            {
                Blob(vh, r);
                return;
            }
            float d = Out(r.height, Slope), c = Chip, top = r.yMax, low = r.yMin;
            Outline(r, c, Body, Slope);

            Sweep(Body, Side, Hull);
            Color ink = BoldLook.Ink;
            if (RingPx > 0f && !Thin)
            {
                Plate(vh, Hull, RingPx, ink, px);
                Plate(vh, Hull, RingPx * 0.75f, BoldLook.Cream, px);
                Plate(vh, Hull, RingPx * 0.4f, ink, px);
            }
            else if (RingPx > 0f)
            {
                Plate(vh, Hull, Ink + RingPx + RingRim, ink, px);
                Plate(vh, Hull, Ink + RingPx, BoldLook.Cream, px);
                Plate(vh, Hull, Mathf.Max(1f, Ink), ink, px);   // nothing of the cream behind a face that lets the match through
            }
            else if (Shadow)
            {
                Bit.Clear();
                for (int i = 0; i < Hull.Count; i++) Bit.Add(Hull[i] + new Vector2(3f, -8f));
                Plate(vh, Bit, 0f, CMTokens.WithAlpha(ink, 0.3f), px);
            }
            if (Ink > 0f)
            {
                if (Side <= 0f && Paint.Face.a < 1f) Rim(vh, Body, Ink, ink, px);   // nothing dark behind a face that lets the match through
                else Plate(vh, Hull, Ink, ink, px);
            }
            if (Side > 0f) Plate(vh, Hull, 0f, Paint.Side, px);
            Plate(vh, Body, 0f, Paint.Face, px);
            int last = Body.Count - 1;   // the top left corner
            if (Facet)
            {
                Bit.Clear();
                Bit.Add(new Vector2(r.xMax - d - r.height * 0.62f, low));
                for (int i = 1; i < last; i++) Bit.Add(Body[i]);
                Bit.Add(new Vector2(Body[last - 1].x - r.height * 0.3f, top));
                Plate(vh, Bit, 0f, Paint.Facet, 0f);
            }
            if (Marked)
            {
                Quad(vh, Body[0], Body[0] + new Vector2(14f, 0f), Body[last] + new Vector2(14f, 0f), Body[last], BoldLook.Gold.Face);
            }
            if (Under > 0f)
            {
                var up = new Vector2(Under * Slope, Under);
                Quad(vh, Body[0], Body[1], Body[1] + up, Body[0] + up, BoldLook.Gold.Face);
            }
            if (Frame > 0f)
            {
                VectorShape.Offset(Body, -Frame, Bit);
                for (int i = 0; i < Body.Count; i++)
                {
                    int j = (i + 1) % Body.Count;
                    Quad(vh, Body[i], Body[j], Bit[j], Bit[i], Paint.Edge);
                }
            }
            else if (Edge)
            {
                float thick = EdgePx > 0f ? EdgePx : Mathf.Clamp(r.height * 0.06f, 2f, 5f), back = thick * Slope;
                Vector2 a = Body[last], b = Body[last - 1];
                Quad(vh, new Vector2(a.x - back, top - thick), new Vector2(b.x - 2f, top - thick), new Vector2(b.x - 2f, top), a, Paint.Edge);
            }
            if (!Shard || c <= 0f) return;
            float x = r.xMax + d + c * 0.34f, y = top + c * 0.34f;
            Bit.Clear();
            Bit.Add(new Vector2(x - c * 0.5f, y - c * 0.3f));
            Bit.Add(new Vector2(x - c * 0.12f, y - c * 0.78f));
            Bit.Add(new Vector2(x - c * 0.05f, y));
            Bit.Add(new Vector2(x - c * 1.1f, y));
            Plate(vh, Bit, 4f, ink, px);
            Plate(vh, Bit, 0f, BoldLook.Heading, px);
        }

        /// <summary>The leaning plate, counter-clockwise from the lower left; with a chip its top right corner is three points.</summary>
        public static void Outline(Rect r, float c, List<Vector2> into, float lean = Lean)
        {
            float d = Out(r.height, lean), top = r.yMax, low = r.yMin;
            into.Clear();
            into.Add(new Vector2(r.xMin - d, low));
            into.Add(new Vector2(r.xMax - d, low));
            if (c > 0f)
            {
                into.Add(new Vector2(r.xMax + d - c * 0.05f - lean * c * 0.9f, top - c * 0.95f));
                into.Add(new Vector2(r.xMax + d - c * 0.62f, top - c * 0.36f));
                into.Add(new Vector2(r.xMax + d - c * 1.25f, top));
            }
            else into.Add(new Vector2(r.xMax + d, top));
            into.Add(new Vector2(r.xMin + d, top));
        }

        /// <summary>The outline of a counter-clockwise convex shape together with its copy <paramref name="down"/> px lower.</summary>
        public static void Sweep(List<Vector2> src, float down, List<Vector2> dst)
        {
            dst.Clear();
            for (int i = 0; i < src.Count; i++)
            {
                Vector2 a = src[i], b = src[(i + 1) % src.Count];
                Vector2 by = b.x - a.x > 1e-4f ? new Vector2(0f, -down) : Vector2.zero;   // this edge looks down
                Put(dst, a + by);
                Put(dst, b + by);
            }
            if (dst.Count > 1 && (dst[0] - dst[dst.Count - 1]).sqrMagnitude < 1e-6f) dst.RemoveAt(dst.Count - 1);
        }

        static void Put(List<Vector2> dst, Vector2 p)
        {
            if (dst.Count == 0 || (dst[dst.Count - 1] - p).sqrMagnitude > 1e-6f) dst.Add(p);
        }

        /// <summary>A convex counter-clockwise shape grown by d with round corners.</summary>
        static void Grow(List<Vector2> src, float d, List<Vector2> dst)
        {
            dst.Clear();
            First.Clear();
            int n = src.Count;
            for (int i = 0; i < n; i++)
            {
                First.Add(dst.Count);
                Vector2 p = src[i], e0 = p - src[(i + n - 1) % n], e1 = src[(i + 1) % n] - p;
                float a0 = Mathf.Atan2(-e0.x, e0.y), a1 = Mathf.Atan2(-e1.x, e1.y);
                if (a1 < a0) a1 += Mathf.PI * 2f;
                int steps = Mathf.Max(1, Mathf.CeilToInt((a1 - a0) / 0.4f));
                for (int k = 0; k <= steps; k++)
                {
                    float a = Mathf.Lerp(a0, a1, k / (float)steps);
                    dst.Add(p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d);
                }
            }
        }

        /// <summary>A filled convex shape with a soft edge one screen px wide.</summary>
        void Plate(VertexHelper vh, List<Vector2> shape, float grow, Color c, float px)
        {
            c *= color;
            List<Vector2> p = shape;
            if (grow > 0f)
            {
                Grow(shape, grow, Grown);
                p = Grown;
            }
            int start = vh.currentVertCount, n = p.Count;
            for (int i = 0; i < n; i++) vh.AddVert(p[i], c, Vector4.zero);
            for (int i = 2; i < n; i++) vh.AddTriangle(start, start + i - 1, start + i);
            if (px <= 0f) return;
            VectorShape.Offset(p, px, Soft);
            c.a = 0f;
            for (int i = 0; i < n; i++) vh.AddVert(Soft[i], c, Vector4.zero);
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                vh.AddTriangle(start + i, start + n + i, start + n + j);
                vh.AddTriangle(start + i, start + n + j, start + j);
            }
        }

        /// <summary>Only the band round a convex shape, d px wide with round corners and a soft outer edge.</summary>
        void Rim(VertexHelper vh, List<Vector2> shape, float d, Color c, float px)
        {
            c *= color;
            Color clear = c;
            clear.a = 0f;
            Grow(shape, d, Grown);
            VectorShape.Offset(Grown, px, Soft);
            int start = vh.currentVertCount, n = shape.Count, m = Grown.Count;
            for (int i = 0; i < n; i++) vh.AddVert(shape[i], c, Vector4.zero);
            for (int i = 0; i < m; i++) vh.AddVert(Grown[i], c, Vector4.zero);
            for (int i = 0; i < m; i++) vh.AddVert(Soft[i], clear, Vector4.zero);
            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n, last = i + 1 < n ? First[i + 1] : m;
                for (int k = First[i]; k + 1 < last; k++) vh.AddTriangle(start + i, start + n + k, start + n + k + 1);   // round the corner
                int a = start + n + last - 1, b = start + n + First[next];                                             // along the side
                vh.AddTriangle(start + i, a, b);
                vh.AddTriangle(start + i, b, start + next);
            }
            for (int k = 0; k < m; k++)
            {
                int a = start + n + k, b = start + n + (k + 1) % m;
                vh.AddTriangle(a, a + m, b + m);
                vh.AddTriangle(a, b + m, b);
            }
        }

        void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col)
        {
            col *= color;
            int s = vh.currentVertCount;
            vh.AddVert(a, col, Vector4.zero);
            vh.AddVert(b, col, Vector4.zero);
            vh.AddVert(c, col, Vector4.zero);
            vh.AddVert(d, col, Vector4.zero);
            vh.AddTriangle(s, s + 1, s + 2);
            vh.AddTriangle(s, s + 2, s + 3);
        }

        void Blob(VertexHelper vh, Rect r)
        {
            const int Round = 40;
            Color c = BoldLook.GroundShade * color, clear = c;
            clear.a = 0f;
            vh.AddVert(r.center, c, Vector4.zero);
            for (int ring = 0; ring < 2; ring++)
                for (int i = 0; i < Round; i++)
                {
                    float a = Mathf.PI * 2f * i / Round, k = ring == 0 ? 0.36f : 0.5f;
                    vh.AddVert(r.center + new Vector2(Mathf.Cos(a) * r.width, Mathf.Sin(a) * r.height) * k, ring == 0 ? c : clear, Vector4.zero);
                }
            for (int i = 0; i < Round; i++)
            {
                int a = 1 + i, b = 1 + (i + 1) % Round;
                vh.AddTriangle(0, a, b);
                vh.AddTriangle(a, a + Round, b + Round);
                vh.AddTriangle(a, b + Round, b);
            }
        }
    }

    /// <summary>A square part of a picture inside a leaning tile: the tile leans, the picture does not.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BoldFace : MaskableGraphic
    {
        /// <summary>The part on show: its middle and its height, as shares of the picture's width, height and height, from the top left.</summary>
        public Vector3 Part = new Vector3(0.5f, 0.2f, 0.36f);
        public float Chip = 18f;
        /// <summary>The lean of its tile.</summary>
        public float Slope = BoldShape.Lean;
        Texture _picture;
        static readonly List<Vector2> Edge = new List<Vector2>(8);

        public override Texture mainTexture => _picture != null ? _picture : s_WhiteTexture;

        public void Show(Texture picture, Vector3 part)
        {
            _picture = picture;
            Part = part;
            enabled = picture != null;
            SetMaterialDirty();
            SetVerticesDirty();
        }

        /// <summary>Where a point of the tile (0 to 1 from its lower left) reads the picture (pure).</summary>
        public static Vector2 Uv(Vector2 at, Vector3 part, float width, float height) =>
            new Vector2(part.x + (at.x - 0.5f) * part.z * height / width, 1f - part.y + (at.y - 0.5f) * part.z);

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            if (_picture == null || r.width < 1f || r.height < 1f) return;
            BoldShape.Outline(r, Chip, Edge, Slope);
            for (int i = 0; i < Edge.Count; i++)
            {
                var at = new Vector2((Edge[i].x - r.xMin) / r.width, (Edge[i].y - r.yMin) / r.height);
                Vector2 uv = Uv(at, Part, _picture.width, _picture.height);
                vh.AddVert(new Vector3(Edge[i].x, Edge[i].y), color, new Vector4(uv.x, uv.y));
            }
            for (int i = 2; i < Edge.Count; i++) vh.AddTriangle(0, i - 1, i);
        }
    }
}
