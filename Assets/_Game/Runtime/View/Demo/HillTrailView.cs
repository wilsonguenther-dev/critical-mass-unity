using System.Collections.Generic;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Online;
using CriticalMass.Runtime.View.Effects;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;
using UnityEngine.Rendering;

namespace CriticalMass.Runtime.View
{
    /// <summary>
    /// HillTrail: cream arrowheads on the ground from his feet along the way to the hill (HillGuide, the same way as the arrow beside the line), and a banner
    /// over the hill in its holder's colour. Toon material with the ink line of every other prop, no light and no glow. Built at loading and only with the
    /// switch on; it only reads the World.
    /// </summary>
    [GameOverlay(Order = 63, Scope = OverlayScope.MatchOnly)]
    [DefaultExecutionOrder(58)]
    public sealed class HillTrailView : MonoBehaviour
    {
        public const int Heads = 14;
        /// <summary>The first lies so far from him, and each so much further: 24 m in all, as far as the picture from above goes.</summary>
        public const float First = 1.7f, Gap = 1.7f;
        public const float PoleHigh = 9f, ClothLong = 3.6f, ClothHigh = 2f, Notch = 0.9f;
        const string Wood = "#8A5A34", Nobody = "#F2A20C";
        /// <summary>They come and go in so many seconds.</summary>
        const float Grow = 0.35f;

        SimDriverBehaviour _driver;
        readonly Transform[] _head = new Transform[Heads];
        Transform _banner, _cloth;
        Renderer _clothLook;
        Material _azure, _crimson, _gold;
        float _size;

        /// <summary>Are they there now (tests, films)?</summary>
        public bool Shown { get; private set; }

        void Start()
        {
            _driver = GetComponent<SimDriverBehaviour>();
            World w = _driver != null ? _driver.World : null;
            if (w == null || !DemoHooks.On(w) || !HillTrail.On || w.Config.Hill.Radius <= 0) { enabled = false; return; }
            _azure = ToonMaterials.Prop(Palette.Azure, false);
            _crimson = ToonMaterials.Prop(Palette.Crimson, false);
            _gold = ToonMaterials.Prop(Nobody, false);
            Transform root = new GameObject("Hill Trail").transform;
            root.SetParent(transform, false);
            Mesh head = Built("Trail Head", HeadMesh);
            Material cream = ToonMaterials.Prop(Palette.Cream, false);
            for (int i = 0; i < Heads; i++) _head[i] = Part(root, "Head " + i, head, cream, out _);
            _banner = new GameObject("Hill Banner").transform;
            _banner.SetParent(root, false);
            Part(_banner, "Pole", Built("Hill Pole", PoleMesh), ToonMaterials.Prop(Wood, false), out _).gameObject.SetActive(true);
            _cloth = Part(_banner, "Cloth", Built("Hill Cloth", ClothMesh), _gold, out _clothLook);
            _cloth.localPosition = new Vector3(0f, PoleHigh - 0.3f, 0f);
            _cloth.gameObject.SetActive(true);
            _banner.gameObject.SetActive(false);
            BannerSpot(w.Map, w.Config.Hill.Radius, out double x, out double z);
            _banner.position = SimSpace.ToWorld(x, GroundHeight.At(w.Map, x, z), z);
        }

        static Transform Part(Transform root, string name, Mesh mesh, Material look, out Renderer r)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = look;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.SetActive(false);
            return go.transform;
        }

        void LateUpdate()
        {
            World w = _driver.World;
            int me = LocalSeat.Actor;
            bool live = w != null && me >= 0 && me < w.ActorCount && w.Match.Phase == MatchPhase.Playing && DemoHud.Active && HillGuide.Has;
            bool due = live && HillTrail.Due(HillTrail.On, true, w.Actors[me].Alive, HillGuide.Shows, HillGuide.Leads);
            _size = FeelGate.ReduceMotion ? (due ? 1f : 0f) : Mathf.MoveTowards(_size, due ? 1f : 0f, Time.unscaledDeltaTime / Grow);
            Shown = live && _size > 0f;
            Show(_banner, Shown);
            if (!Shown)
            {
                for (int i = 0; i < Heads; i++) Show(_head[i], false);
                return;
            }
            Banner(w);
            double x = w.PrevX[me] + (w.X[me] - w.PrevX[me]) * _driver.Alpha, z = w.PrevZ[me] + (w.Z[me] - w.PrevZ[me]) * _driver.Alpha;
            float run = FeelGate.ReduceMotion ? 0f : Mathf.Repeat(Time.unscaledTime * 0.7f, 1f) * Gap;
            bool open = HillGuide.Path.Walk(w, ref x, ref z, First + run - Gap * 0.5f);
            for (int i = 0; i < Heads; i++)
            {
                double px = x, pz = z;
                open = open && HillGuide.Path.Walk(w, ref x, ref z, Gap * 0.5f) && !InRing(w, x, z);
                Show(_head[i], open);
                if (!open) continue;
                _head[i].position = SimSpace.ToWorld(x, GroundHeight.At(w.Map, x, z) + 0.05, z);
                Vector3 along = SimSpace.ToWorld(x, 0, z) - SimSpace.ToWorld(px, 0, pz);
                if (along.sqrMagnitude > 1e-6f) _head[i].rotation = Quaternion.LookRotation(along, Vector3.up);
                _head[i].localScale = Vector3.one * (_size * HeadSize(First + run + i * Gap));
                HillGuide.Path.Walk(w, ref x, ref z, Gap * 0.5f);
            }
        }

        void Banner(World w)
        {
            _banner.localScale = new Vector3(1f, _size, 1f);
            HillState h = CriticalMass.Runtime.Hud.HillSays.Colour(w);
            Material look = h == HillState.Azure ? _azure : h == HillState.Crimson ? _crimson : _gold;
            if (_clothLook.sharedMaterial != look) _clothLook.sharedMaterial = look;
            _cloth.localRotation = Quaternion.Euler(0f, FeelGate.ReduceMotion ? 0f : 7f * Mathf.Sin(Time.unscaledTime * 1.7f), 0f);
        }

        static bool InRing(World w, double x, double z)
        {
            double dx = x - w.Map.Hill.X, dz = z - w.Map.Hill.Z, r = w.Config.Hill.Radius;
            return dx * dx + dz * dz < r * r;
        }

        /// <summary>It grows out of his feet and gets smaller towards the end of the trail, so that nothing pops. Pure.</summary>
        public static float HeadSize(float metres) => Mathf.Clamp01(metres / (First + Gap * 0.5f)) * Mathf.Clamp01((First + Heads * Gap - metres) / (Gap * 3f));

        /// <summary>Where the pole stands: just outside the ring, on ground that is there, as near to the far side from the camera (sim -z, up on the screen) as can be, so that its cloth hangs over
        /// nobody who fights in the ring. Pure.</summary>
        public static void BannerSpot(MapDef map, double radius, out double x, out double z)
        {
            x = map.Hill.X;
            z = map.Hill.Z - radius - 0.8;
            for (int turn = 0; turn <= 180; turn += 15)
                for (int side = -1; side <= 1; side += 2)
                {
                    double a = (side * turn - 90) * System.Math.PI / 180, tx = map.Hill.X + System.Math.Cos(a) * (radius + 0.8), tz = map.Hill.Z + System.Math.Sin(a) * (radius + 0.8);
                    if (!MapGrid.IsWalkable(map, (int)System.Math.Floor(tx), (int)System.Math.Floor(tz))) continue;
                    x = tx;
                    z = tz;
                    return;
                }
        }

        // ---- the shapes, as points and triangles (pure); clockwise from outside is the front

        delegate void Shape(List<Vector3> v, List<int> t);
        static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        static Mesh Built(string name, Shape shape)
        {
            if (Meshes.TryGetValue(name, out Mesh m) && m != null) return m;
            var v = new List<Vector3>();
            var t = new List<int>();
            shape(v, t);
            m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return Meshes[name] = m;
        }

        /// <summary>An arrowhead that points along +z: two strokes of a broad brush, one a little longer than the other, as thick as a stone slab.</summary>
        public static void HeadMesh(List<Vector3> v, List<int> t)
        {
            Slab(v, t, 0.07f, new Vector2(0f, 0.56f), new Vector2(0.62f, -0.16f), new Vector2(0.54f, -0.6f), new Vector2(0f, 0.04f));
            Slab(v, t, 0.07f, new Vector2(0f, 0.56f), new Vector2(0f, 0.04f), new Vector2(-0.56f, -0.54f), new Vector2(-0.65f, -0.11f));
        }

        /// <summary>A flat piece with its edge. The corners run clockwise, seen from above; every face has its own points, so that edges stay hard.</summary>
        static void Slab(List<Vector3> v, List<int> t, float high, params Vector2[] c)
        {
            int n = v.Count;
            foreach (Vector2 p in c) v.Add(new Vector3(p.x, high, p.y));
            for (int i = 2; i < c.Length; i++) { t.Add(n); t.Add(n + i - 1); t.Add(n + i); }
            for (int i = 0; i < c.Length; i++)
            {
                Vector2 a = c[i], b = c[(i + 1) % c.Length];
                Quad(v, t, new Vector3(b.x, high, b.y), new Vector3(a.x, high, a.y), new Vector3(a.x, 0f, a.y), new Vector3(b.x, 0f, b.y));
            }
        }

        static void Quad(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int n = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            t.Add(n); t.Add(n + 1); t.Add(n + 2);
            t.Add(n); t.Add(n + 2); t.Add(n + 3);
        }

        /// <summary>A six-sided pole, a little thinner at the top, with a knob.</summary>
        public static void PoleMesh(List<Vector3> v, List<int> t)
        {
            Drum(v, t, 0f, 0.17f, PoleHigh, 0.12f);
            Drum(v, t, PoleHigh, 0.26f, PoleHigh + 0.34f, 0.1f);
        }

        static void Drum(List<Vector3> v, List<int> t, float y0, float r0, float y1, float r1)
        {
            const int N = 6;
            var top = new Vector2[N];
            for (int i = 0; i < N; i++)
            {
                float a = -i * Mathf.PI * 2f / N, b = -(i + 1) * Mathf.PI * 2f / N;   // clockwise from above
                Vector3 P(float ang, float y, float r) => new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r);
                Quad(v, t, P(b, y1, r1), P(a, y1, r1), P(a, y0, r0), P(b, y0, r0));
                top[i] = new Vector2(Mathf.Cos(a) * r1, Mathf.Sin(a) * r1);
            }
            int n = v.Count;
            foreach (Vector2 p in top) v.Add(new Vector3(p.x, y1, p.y));
            for (int i = 2; i < N; i++) { t.Add(n); t.Add(n + i - 1); t.Add(n + i); }
        }

        /// <summary>A long cloth with a swallow's tail, in two soft waves. It lies half tilted towards the sky, or from above only its edge would be seen.</summary>
        public static void ClothMesh(List<Vector3> v, List<int> t)
        {
            const int Columns = 9;
            Vector3 P(int c, int row, float side)
            {
                float u = c / (float)Columns, x = 0.1f + u * (row == 1 ? ClothLong - Notch : ClothLong), down = -ClothHigh * 0.5f * row;
                return new Vector3(x, down * 0.72f + side + 0.14f * Mathf.Sin(u * Mathf.PI * 2f), down * 0.69f + side);
            }
            for (int c = 0; c < Columns; c++)
                for (int row = 0; row < 2; row++)
                {
                    Quad(v, t, P(c, row, 0.02f), P(c + 1, row, 0.02f), P(c + 1, row + 1, 0.02f), P(c, row + 1, 0.02f));
                    Quad(v, t, P(c + 1, row, -0.02f), P(c, row, -0.02f), P(c, row + 1, -0.02f), P(c + 1, row + 1, -0.02f));
                }
        }

        static void Show(Transform t, bool on)
        {
            if (t != null && t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
        }
    }
}
