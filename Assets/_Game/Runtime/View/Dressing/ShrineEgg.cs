using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Runtime.View.Effects;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// The big egg on the shrine. It used to be merged into the scenery, so it still stood there whole after the kaiju had
    /// hatched. Now it is its own object: it shakes just before the hatch, its upper plates fly off, the glowing inside is gone
    /// and the lower plates stay as a broken cup. It follows the sim clock and never writes the World. A new match builds a
    /// new one.
    /// </summary>
    [DefaultExecutionOrder(25)]   // after the driver's Update, which sets Alpha
    public sealed class ShrineEgg : MonoBehaviour
    {
        public const string Piece = "cm_shrine_egg";
        /// <summary>The egg shakes on its own for this long before the hatch.</summary>
        public const double ShakeSeconds = 6.0;
        /// <summary>A flying plate is gone after this long.</summary>
        public const float FlySeconds = 1.5f;
        /// <summary>Plates whose middle sits below this share of the egg's height stay on the pedestal.</summary>
        public const float CupShare = 0.36f;
        const float Gravity = 13f, ShakeDeg = 5f;

        /// <summary>0..1: something else (the HATCH NOW picture) asks the egg to shake now.</summary>
        public static float Stir;

        struct Plate
        {
            public Transform At;
            public Vector3 Home;      // middle of the plate, in the egg's own frame
            public bool Stays;
        }

        SimDriverBehaviour _driver;
        Transform _whole, _broken;
        Plate[] _plates = Array.Empty<Plate>();
        readonly List<Mesh> _made = new List<Mesh>();
        double _brokeAt = double.NaN;
        bool _sawWhole, _flying;
        PaintedEgg _painted;
        static ShrineEgg _paintedLive;

        /// <summary>The painted egg stands on the shrine (NewKaijuEgg): the small old egg inside this one is not drawn.</summary>
        public static bool PaintedOnScreen => _paintedLive != null;
        public PaintedEgg Painted => _painted;

        /// <summary>The whole egg is on the pedestal.</summary>
        public bool Whole => _painted != null ? double.IsNaN(_brokeAt) : _whole != null && _whole.gameObject.activeSelf;
        /// <summary>How many plates it breaks into, and how many of them stay as the cup.</summary>
        public int Plates => _painted != null ? _painted.Pieces : _plates.Length;
        public int Staying { get; private set; }

        /// <summary>Makes the egg from the kit model at its place. material: the scenery's own team colours. Null without a model.</summary>
        public static ShrineEgg Build(Transform parent, GameObject model, Matrix4x4 place, Func<Material, Material> material, SimDriverBehaviour driver,
            Art.ArtEntry painted = null)
        {
            MeshFilter src = model != null ? model.GetComponentInChildren<MeshFilter>(true) : null;
            if (src == null || src.sharedMesh == null) return null;
            var go = new GameObject("Shrine Egg");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(place.GetColumn(3), place.rotation);
            ShrineEgg egg = go.AddComponent<ShrineEgg>();
            egg._driver = driver;
            egg._painted = PaintedEgg.Build(go.transform, painted);
            if (egg._painted != null) { _paintedLive = egg; return egg; }
            MeshRenderer sr = src.GetComponent<MeshRenderer>();
            Material[] mats = sr != null ? sr.sharedMaterials : Array.Empty<Material>();
            if (material != null) for (int i = 0; i < mats.Length; i++) mats[i] = material(mats[i]);
            Matrix4x4 local = model.transform.worldToLocalMatrix * src.transform.localToWorldMatrix;
            egg._whole = Part(go.transform, "Whole", src.sharedMesh, mats, local);
            egg._broken = new GameObject("Broken").transform;
            egg._broken.SetParent(go.transform, false);
            if (src.sharedMesh.isReadable) egg.CutPlates(src.sharedMesh, mats, local);
            egg._broken.gameObject.SetActive(false);
            return egg;
        }

        static Transform Part(Transform parent, string name, Mesh mesh, Material[] mats, Matrix4x4 local)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local.GetColumn(3);
            go.transform.localRotation = local.rotation;
            go.transform.localScale = local.lossyScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = ShadowCastingMode.On;
            return go.transform;
        }

        void CutPlates(Mesh mesh, Material[] mats, Matrix4x4 local)
        {
            Vector3[] v = mesh.vertices;
            int[] tris = mesh.triangles;
            int[] of = Islands(v, tris, out int count);
            if (count < 2) return;
            var lo = new Vector3[count];
            var hi = new Vector3[count];
            for (int i = 0; i < count; i++) { lo[i] = Vector3.positiveInfinity; hi[i] = Vector3.negativeInfinity; }
            float bottom = float.PositiveInfinity, top = float.NegativeInfinity;
            foreach (int i in tris)
            {
                Vector3 p = local.MultiplyPoint3x4(v[i]);
                lo[of[i]] = Vector3.Min(lo[of[i]], p);
                hi[of[i]] = Vector3.Max(hi[of[i]], p);
                bottom = Mathf.Min(bottom, p.y);
                top = Mathf.Max(top, p.y);
            }
            var plates = new List<Plate>(count);
            Material[] first = mats.Length > 0 ? new[] { mats[0] } : mats;
            for (int k = 0; k < count; k++)
            {
                // The glowing inside is as tall as the egg itself; it goes with the hatch.
                if (hi[k].y - lo[k].y > 0.7f * (top - bottom) || float.IsInfinity(lo[k].x)) continue;
                Mesh cut = Cut(mesh, tris, of, k, local, (lo[k] + hi[k]) * 0.5f);
                _made.Add(cut);
                var plate = new Plate { Home = (lo[k] + hi[k]) * 0.5f, At = Part(_broken, "Plate", cut, first, Matrix4x4.identity) };
                plate.Stays = plate.Home.y - bottom < CupShare * (top - bottom);
                plate.At.localPosition = plate.Home;
                if (plate.Stays) Staying++;
                plates.Add(plate);
            }
            _plates = plates.ToArray();
        }

        /// <summary>Which connected island each vertex belongs to; vertices at the same spot count as one (pure).</summary>
        public static int[] Islands(Vector3[] v, int[] tris, out int count)
        {
            var at = new Dictionary<Vector3Int, int>(v.Length);
            var up = new int[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var key = new Vector3Int(Mathf.RoundToInt(v[i].x * 2000f), Mathf.RoundToInt(v[i].y * 2000f), Mathf.RoundToInt(v[i].z * 2000f));
                if (at.TryGetValue(key, out int same)) up[i] = same;
                else { at[key] = i; up[i] = i; }
            }
            int Find(int a)
            {
                while (up[a] != a) { up[a] = up[up[a]]; a = up[a]; }
                return a;
            }
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                up[Find(tris[t + 1])] = Find(tris[t]);
                up[Find(tris[t + 2])] = Find(tris[t]);
            }
            var number = new Dictionary<int, int>();
            var of = new int[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                int root = Find(i);
                if (!number.TryGetValue(root, out int n)) number[root] = n = number.Count;
                of[i] = n;
            }
            count = number.Count;
            return of;
        }

        /// <summary>One island as its own mesh about its own middle, with every stream the toon shader and its outline read.</summary>
        static Mesh Cut(Mesh mesh, int[] tris, int[] of, int island, Matrix4x4 local, Vector3 middle)
        {
            var map = new Dictionary<int, int>();
            var keep = new List<int>();
            var t = new List<int>();
            foreach (int i in tris)
            {
                if (of[i] != island) continue;
                if (!map.TryGetValue(i, out int n)) { map[i] = n = keep.Count; keep.Add(i); }
                t.Add(n);
            }
            Vector3[] v = mesh.vertices, nrm = mesh.normals;
            Vector4[] tan = mesh.tangents;
            Color[] col = mesh.colors;
            var m = new Mesh { name = "Egg Plate " + island, hideFlags = HideFlags.DontSave };
            m.SetVertices(keep.ConvertAll(i => local.MultiplyPoint3x4(v[i]) - middle));
            if (nrm.Length == v.Length) m.SetNormals(keep.ConvertAll(i => local.MultiplyVector(nrm[i]).normalized));
            if (tan.Length == v.Length) m.SetTangents(keep.ConvertAll(i =>
            {
                Vector3 d = local.MultiplyVector(tan[i]).normalized;
                return new Vector4(d.x, d.y, d.z, tan[i].w);
            }));
            if (col.Length == v.Length) m.SetColors(keep.ConvertAll(i => col[i]));
            var uv = new List<Vector4>();
            for (int c = 0; c < 8; c++)
            {
                mesh.GetUVs(c, uv);
                if (uv.Count == v.Length) m.SetUVs(c, keep.ConvertAll(i => uv[i]));
            }
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>How hard the egg shakes, 0..1, this many seconds before the hatch (pure).</summary>
        public static float ShakeAt(double secondsLeft) =>
            secondsLeft >= ShakeSeconds || secondsLeft < 0 ? 0f : 0.25f + 0.75f * (float)(1 - secondsLeft / ShakeSeconds);

        /// <summary>A flying plate t seconds after the break: out from the egg's middle and up, then down, shrinking at the end (pure).</summary>
        public static void Fly(Vector3 home, float middleY, int index, float t, out Vector3 at, out Quaternion turn, out float size)
        {
            var side = new Vector3(home.x, 0f, home.z);
            side = side.sqrMagnitude > 0.01f ? side.normalized : new Vector3(Mathf.Cos(index * 2.4f), 0f, Mathf.Sin(index * 2.4f));
            float own = 0.75f + 0.5f * Mathf.Repeat(index * 0.618f, 1f);
            Vector3 push = side * (3.6f * own) + Vector3.up * (4.2f * own + 1.6f * Mathf.Max(0f, home.y - middleY));
            at = home + push * t + Vector3.down * (0.5f * Gravity * t * t);
            turn = Quaternion.AngleAxis(420f * own * t, Vector3.Cross(Vector3.up, side));
            size = 1f - Mathf.SmoothStep(0f, 1f, (t - 0.65f * FlySeconds) / (0.35f * FlySeconds));
        }

        void Update()
        {
            World w = _driver != null ? _driver.World : null;
            if (w == null) return;
            double sim = (w.Tick + _driver.Alpha) / w.Config.SimHz;
            bool hatched = w.Match.Hatched && w.Kaiju.State != KaijuState.Egg;
            HatchMoment.See(w);
            bool big = HatchMoment.Now;
            double left = big && !hatched ? HatchMoment.Left(w, _driver.Alpha) : w.Config.HatchSeconds - w.Match.Time;
            if (_painted == null) Show(hatched, sim, left);
            else ShowPainted(hatched, sim, left, 1.0 / w.Config.SimHz, Meals(w.Match), DemoHooks.CorruptionNumber(w) / (double)DemoHooks.CorruptionMax);
            if (big)
            {
                Rock(hatched ? double.NaN : left);
                double since = sim - _brokeAt;
                if (_painted != null && (!hatched || since < 1.5)) _painted.Tint(HatchMoment.Leans(w), HatchStory.Shown(hatched ? double.NaN : left, since, Effects.FeelGate.ReduceFlashing), Time.deltaTime);
            }
            Swell(big);
        }

        Vector3? _restScale;
        float _footDrop = float.NaN;
        bool _swelled;

        /// <summary>EggFeels (off by default): the egg's shape this frame (a squash as a load goes in, and the growth it keeps),
        /// with its foot kept on the pedestal. rocked: Rock has placed it this frame. Off: it is put back exactly as it was, once.</summary>
        void Swell(bool rocked)
        {
            if (!EggFeels.On)
            {
                if (!_swelled) return;
                _swelled = false;
                if (_restScale.HasValue) transform.localScale = _restScale.Value;
                if (!rocked && _restAt.HasValue) transform.localPosition = _restAt.Value;
                return;
            }
            Vector3 rest = _restAt ??= transform.localPosition, size = _restScale ??= transform.localScale;
            if (float.IsNaN(_footDrop)) _footDrop = FootDrop();
            Vector3 shape = EggFeels.Shape(Time.time);
            transform.localScale = Vector3.Scale(size, shape);
            // scaled about its own middle, the foot would sink into the stone or float over it: lift it by what it lost
            Vector3 lift = Vector3.up * (_footDrop * (shape.y - 1f));
            if (transform.parent != null) lift = transform.parent.InverseTransformVector(lift);
            transform.localPosition = (rocked ? transform.localPosition : rest) + lift;
            _swelled = true;
        }

        /// <summary>Metres from the egg's own point down to the lowest point drawn of it, at its resting size.</summary>
        float FootDrop()
        {
            float low = float.PositiveInfinity;
            foreach (Renderer r in GetComponentsInChildren<Renderer>(false)) if (r.enabled) low = Mathf.Min(low, r.bounds.min.y);   // a hidden one has no place
            return float.IsInfinity(low) ? 0f : transform.position.y - low;
        }

        Vector3? _restAt;

        /// <summary>HatchMoment: the egg tips and rocks on its foot, the old one and the painted one alike. left: NaN = it stands still.</summary>
        public void Rock(double left)
        {
            Vector3 at = _restAt ??= transform.localPosition;
            float deg = 0f, side = 0f, hop = 0f;
            if (!FeelGate.ReduceMotion) HatchStory.Rock(left, out deg, out side, out hop);
            transform.localPosition = at + Vector3.up * hop;
            transform.localRotation = Quaternion.AngleAxis(deg, new Vector3(Mathf.Cos(side * Mathf.Deg2Rad), 0f, Mathf.Sin(side * Mathf.Deg2Rad))) * Rest;
        }

        /// <summary>Everything both teams brought it so far.</summary>
        static int Meals(MatchState m)
        {
            double n = 0;
            if (m.Delivered != null) foreach (DeliveredTally d in m.Delivered) n += d.Biomass + d.Corruption + d.Plant + d.Meat;
            return (int)n;
        }

        /// <summary>One frame of the painted egg. Tests call it with their own clock.</summary>
        public void ShowPainted(bool hatched, double sim, double secondsLeft, double tick, int meals, double corruption)
        {
            if (!hatched) { _sawWhole = true; _brokeAt = double.NaN; }
            else if (double.IsNaN(_brokeAt)) _brokeAt = _sawWhole ? sim : double.NegativeInfinity;   // joined after the hatch: only what is left
            _painted.Show(hatched ? sim - _brokeAt : double.NaN, sim, secondsLeft, tick, Stir, meals, corruption);
        }

        /// <summary>One frame: whole and maybe shaking, or broken. Tests call it with their own clock.</summary>
        public void Show(bool hatched, double sim, double secondsLeft)
        {
            if (!hatched)
            {
                _sawWhole = true;
                _brokeAt = double.NaN;
                Swap(true);
                float k = FeelGate.ReduceMotion ? 0f : Mathf.Max(ShakeAt(secondsLeft), Stir);
                transform.localRotation = Rest * Quaternion.Euler(ShakeDeg * k * Mathf.Sin((float)(sim * 31.0)), 0f, ShakeDeg * k * Mathf.Sin((float)(sim * 23.0) + 1f));
                return;
            }
            if (double.IsNaN(_brokeAt))
            {
                _brokeAt = _sawWhole ? sim : double.NegativeInfinity;   // joined after the hatch: only the cup
                transform.localRotation = Rest;
                Swap(false);
                _flying = true;
            }
            if (!_flying) return;
            float t = (float)Math.Min(sim - _brokeAt, FlySeconds + 1.0);
            bool over = t >= FlySeconds || FeelGate.ReduceMotion;
            for (int i = 0; i < _plates.Length; i++)
            {
                Plate p = _plates[i];
                if (p.Stays) continue;
                if (over) { p.At.gameObject.SetActive(false); continue; }
                Fly(p.Home, 1.1f, i, Mathf.Max(0f, t), out Vector3 at, out Quaternion turn, out float size);
                p.At.localPosition = at;
                p.At.localRotation = turn;
                p.At.localScale = Vector3.one * size;
            }
            if (over) _flying = false;
        }

        Quaternion? _rest;
        Quaternion Rest => _rest ??= transform.localRotation;

        void Swap(bool whole)
        {
            if (_whole.gameObject.activeSelf != whole) _whole.gameObject.SetActive(whole);
            if (_broken.gameObject.activeSelf == whole) _broken.gameObject.SetActive(!whole);
            if (!whole) return;
            foreach (Plate p in _plates) if (!p.Stays && !p.At.gameObject.activeSelf) p.At.gameObject.SetActive(true);
        }

        void OnDestroy()
        {
            if (_paintedLive == this) _paintedLive = null;
            _painted?.Dispose();
            foreach (Mesh m in _made)
                if (m != null) { if (Application.isPlaying) Destroy(m); else DestroyImmediate(m); }
            _made.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() { Stir = 0f; _paintedLive = null; }
    }
}
