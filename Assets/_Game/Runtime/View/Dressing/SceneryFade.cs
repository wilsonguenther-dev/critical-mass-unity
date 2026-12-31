using System;
using System.Collections;
using System.Collections.Generic;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.View.Fog;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// World finish: in the match view a tree, post, tower or wall top that stands in front of a fighter is thinned out with the
    /// same dots the third-person camera uses (CMFadeVolumes.hlsl), so no scenery hides a fighter. It asks only for fighters
    /// this player is allowed to see (never one in the fog: a fading tree would give them away). The foot of the piece stays, so
    /// it is still clear that something stands there. The third-person view and the presenter's shots drive the same shader
    /// values themselves; while they do, this keeps out of the way. Reads the match, never writes it.
    /// </summary>
    [GameOverlay(Order = 80, Scope = OverlayScope.Always)]
    [DefaultExecutionOrder(200)]   // after the camera has moved
    public sealed class SceneryFade : MonoBehaviour
    {
        /// <summary>Volumes the shaders take, how much of a piece in the way goes, and how fast (share per second).</summary>
        public const int Most = 8;
        public const float Amount = 0.75f, Rate = 5f;
        /// <summary>A piece fades when at least this many of the five sight lines to a fighter pass through it.</summary>
        public const int LinesHidden = 3;
        /// <summary>Fighters further than this from the middle of the picture are off the screen (u).</summary>
        public const double Reach = 26;
        /// <summary>Pieces wider than this (u from their middle) are cut into columns, one per PartSize of ground.</summary>
        public const float WholeRadius = 2.3f, PartSize = 1.6f;
        /// <summary>What stays: the foot of a single piece, and the part of a wall that really blocks (1.5 u).</summary>
        public const float FootKept = 0.6f, WallKept = 1.5f;

        static readonly int VolId = Shader.PropertyToID("_CMFadeVol"), VolYId = Shader.PropertyToID("_CMFadeVolY"), CountId = Shader.PropertyToID("_CMFadeVolCount");

        SimDriverBehaviour _driver;
        WorldView _view;
        UnityEngine.Camera _camera;
        int _version = -1;
        readonly SceneryColumns _columns = new SceneryColumns();
        IEnumerator _learning;
        /// <summary>The most the columns may take of one frame, ms (at least one piece a frame).</summary>
        public const double LearnMs = 1.5;
        static readonly System.Diagnostics.Stopwatch Watch = System.Diagnostics.Stopwatch.StartNew();
        static readonly Func<double> ClockMs = () => Watch.Elapsed.TotalMilliseconds;
        SeeThroughCylinder[] _all = Array.Empty<SeeThroughCylinder>();
        readonly int[] _slot = new int[Most];
        readonly float[] _amount = new float[Most];
        readonly bool[] _want = new bool[Most];
        readonly Vector4[] _a = new Vector4[Most], _b = new Vector4[Most];
        int _count;
        bool _sent;

        /// <summary>Pieces thinned out now, and all the columns known (tests, pictures).</summary>
        public int Fading => _count;
        public int Columns => _all.Length;

        void OnDisable() => Clear();

        void LateUpdate() { var cost = FrameCost.Enter(); LateUpdateCost(); FrameCost.Exit(FrameCost.Slot.World, cost); }

        void LateUpdateCost()
        {
            if (_driver == null) _driver = GetComponent<SimDriverBehaviour>();
            Learn();   // behind the loading screen too, so the first picture has nothing left to work out
            if (CriticalMass.Runtime.Flow.MenuCover.WorldHidden) return;   // no camera shows the world
            World w = _driver != null ? _driver.World : null;
            GroundView low = GroundView.Current;
            if (w == null || !WorldSwitches.On(WorldSwitch.Clear)) { Clear(); return; }
            if (GroundView.IsActive || (low != null && low.FadeVolumes > 0)) { _count = 0; _sent = false; return; }   // they send their own
            if (_view == null || _view.Plan == null || WorldView.Building) { Clear(); return; }
            if (_camera == null) _camera = UnityEngine.Camera.main;
            if (_camera == null) return;
            Look(w, _camera.transform.position, _camera.transform.forward);
            Ease(Time.unscaledDeltaTime);
            Send();
        }

        /// <summary>Follows the dressed world. It used to work out every column of the whole map again in one frame each time a dig
        /// or a broken wall changed the dressing (60 to 80 ms and 7.8 MB on the Windows check); now only the pieces that are new are
        /// worked out, a few a frame, and the old columns serve until the new ones are ready.</summary>
        void Learn()
        {
            if (_driver == null || !WorldSwitches.On(WorldSwitch.Clear)) return;
            if (_view == null) _view = _driver.GetComponent<WorldView>();
            if (_view == null || _view.Plan == null || WorldView.Building) { _learning = null; _version = -1; return; }
            if (_version != WorldView.DressVersion)
            {
                _version = WorldView.DressVersion;
                _learning = _columns.Learn(_view.Plan, WorldKitCatalog.Load());
            }
            if (_learning == null || !FrameBudget.Run(_learning, LearnMs, ClockMs)) return;
            _learning = null;
            _all = _columns.All;
            Clear();
        }

        void Look(World w, Vector3 lens, Vector3 forward)
        {
            for (int k = 0; k < _count; k++) _want[k] = false;
            if (forward.y > -0.05f) return;
            SimSpace.ToSim(lens, out double lx, out double lz);
            SimSpace.ToSim(lens + forward * (lens.y / -forward.y), out double mx, out double mz);
            double alpha = _driver.Alpha;
            for (int i = 0; i < w.ActorCount; i++)   // the player is first, so his own cover always gets a place
            {
                Actor a = w.Actors[i];
                if (a == null || !a.Alive || FogOfWar.Hides(i)) continue;
                double x = w.PrevX[i] + (w.X[i] - w.PrevX[i]) * alpha, z = w.PrevZ[i] + (w.Z[i] - w.PrevZ[i]) * alpha;
                if ((x - mx) * (x - mx) + (z - mz) * (z - mz) > Reach * Reach) continue;
                double y = GroundHeight.At(w.Map, x, z);
                for (int c = 0; c < _all.Length; c++)
                {
                    if (!Near(_all[c], lx, lz, x, y, z) || Lines(_all[c], lx, lens.y, lz, x, y, z) < LinesHidden) continue;
                    Want(c);
                }
            }
        }

        void Want(int c)
        {
            for (int k = 0; k < _count; k++) if (_slot[k] == c) { _want[k] = true; return; }
            if (_count >= Most) return;
            _slot[_count] = c;
            _amount[_count] = 0f;
            _want[_count++] = true;
        }

        void Ease(float dt)
        {
            for (int k = 0; k < _count; k++)
            {
                _amount[k] = Mathf.MoveTowards(_amount[k], _want[k] ? Amount : 0f, dt * Rate);
                if (_want[k] || _amount[k] > 0f) continue;
                _count--;
                _slot[k] = _slot[_count]; _amount[k] = _amount[_count]; _want[k] = _want[_count];
                k--;
            }
        }

        void Send()
        {
            if (_count == 0) { Clear(); return; }
            for (int k = 0; k < Most; k++)
            {
                if (k >= _count) { _a[k] = _b[k] = Vector4.zero; continue; }
                SeeThroughCylinder c = _all[_slot[k]];
                _a[k] = new Vector4((float)c.X, (float)-c.Z, (float)c.R, _amount[k]);
                _b[k] = new Vector4((float)c.Y0, (float)c.Y1, 0f, 0f);
            }
            Shader.SetGlobalVectorArray(VolId, _a);
            Shader.SetGlobalVectorArray(VolYId, _b);
            Shader.SetGlobalFloat(CountId, _count);
            _sent = true;
        }

        void Clear()
        {
            _count = 0;
            if (!_sent) return;
            _sent = false;
            Shader.SetGlobalFloat(CountId, 0f);
        }

        // ------------------------------------------------------------------------------------------------ pure parts
        /// <summary>Cheap first test: the piece stands beside the short stretch of the sight line that is low enough to meet it.</summary>
        public static bool Near(in SeeThroughCylinder c, double lx, double lz, double x, double y, double z)
        {
            double dx = c.X - x, dz = c.Z - z, reach = c.R + (c.Y1 - y) * 1.6 + 1;   // 1.6: a sight line at 38 degrees and flatter
            if (reach < 0 || dx * dx + dz * dz > reach * reach) return false;
            return dx * (lx - x) + dz * (lz - z) > -c.R * Math.Sqrt((lx - x) * (lx - x) + (lz - z) * (lz - z));   // not behind him
        }

        /// <summary>How many of five sight lines (shins, chest, head, both shoulders) to a fighter pass through a column.</summary>
        public static int Lines(in SeeThroughCylinder c, double lx, double ly, double lz, double x, double y, double z)
        {
            double dx = x - lx, dz = z - lz, d = Math.Sqrt(dx * dx + dz * dz);
            double sx = d > 1e-6 ? -dz / d * 0.4 : 0.4, sz = d > 1e-6 ? dx / d * 0.4 : 0;
            int n = 0;
            if (Crosses(c, lx, ly, lz, x, y + 0.4, z)) n++;
            if (Crosses(c, lx, ly, lz, x, y + 1.0, z)) n++;
            if (Crosses(c, lx, ly, lz, x, y + 1.5, z)) n++;
            if (Crosses(c, lx, ly, lz, x + sx, y + 0.9, z + sz)) n++;
            if (Crosses(c, lx, ly, lz, x - sx, y + 0.9, z - sz)) n++;
            return n;
        }

        /// <summary>The line from a to b passes through an upright column (exact).</summary>
        public static bool Crosses(in SeeThroughCylinder c, double ax, double ay, double az, double bx, double by, double bz)
        {
            double dx = bx - ax, dz = bz - az, ex = ax - c.X, ez = az - c.Z;
            double qa = dx * dx + dz * dz, qb = ex * dx + ez * dz, qc = ex * ex + ez * ez - c.R * c.R;
            double t0 = 0, t1 = 1;
            if (qa < 1e-12) { if (qc > 0) return false; }
            else
            {
                double disc = qb * qb - qa * qc;
                if (disc <= 0) return false;
                double r = Math.Sqrt(disc);
                t0 = Math.Max(0, (-qb - r) / qa);
                t1 = Math.Min(1, (-qb + r) / qa);
                if (t0 >= t1) return false;
            }
            double y0 = ay + (by - ay) * t0, y1 = ay + (by - ay) * t1;
            return Math.Max(y0, y1) > c.Y0 && Math.Min(y0, y1) < c.Y1;
        }

        /// <summary>The pieces that can stand taller than a fighter: trees, ruins, posts, towers, stones, the arch and the walls' tops.</summary>
        public static bool Tall(in WorldPlacement p)
        {
            if (p.Surface || p.Piece == null) return false;
            if (p.Cat == "tree" || p.Cat == "landmark" || p.Cat == "decor") return true;
            if (p.Cat != "base") return false;
            foreach (string s in BaseWords) if (p.Piece.IndexOf(s, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        static readonly string[] BaseWords = { "tower", "gate_post", "hill_horn", "hill_arc", "shrine_core", "shrine_yard", "brazier", "banner" };

        /// <summary>Every column of the dressed world, tallest parts only.</summary>
        public static SeeThroughCylinder[] Gather(WorldPlan plan, WorldKitCatalog kit)
        {
            var shapes = new Dictionary<string, Vector3[]>();
            var o = new List<SeeThroughCylinder>();
            foreach (WorldPlacement p in plan.Placements)
                if (Tall(p)) Add(o, Shape(shapes, kit, p.Piece), p.Matrix);
            foreach (WorldBreakable b in plan.Breakables) Add(o, Shape(shapes, kit, b.Family + "intact"), b.Matrix);
            return o.ToArray();
        }

        internal static Vector3[] Shape(Dictionary<string, Vector3[]> known, WorldKitCatalog kit, string piece)
        {
            if (known.TryGetValue(piece, out Vector3[] s)) return s;
            var list = new List<Vector3>();
            GameObject model = kit != null ? kit.Find(piece) : null;
            if (model != null)
                foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                    Matrix4x4 m = model.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                    foreach (Vector3 v in mf.sharedMesh.vertices) list.Add(m.MultiplyPoint3x4(v));
                }
            return known[piece] = list.ToArray();
        }

        /// <summary>One placed shape as columns: a slim piece is one, a wide one is cut over the ground it covers.</summary>
        public static void Add(List<SeeThroughCylinder> into, Vector3[] shape, Matrix4x4 place)
        {
            if (shape.Length == 0) return;
            var at = new Vector3[shape.Length];
            Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
            for (int i = 0; i < shape.Length; i++)
            {
                at[i] = place.MultiplyPoint3x4(shape[i]);
                lo = Vector3.Min(lo, at[i]);
                hi = Vector3.Max(hi, at[i]);
            }
            if (hi.y - place.m13 < 1.7f) return;   // no taller than a fighter
            bool whole = Mathf.Max(hi.x - lo.x, hi.z - lo.z) * 0.5f <= WholeRadius;
            float from = place.m13 + (whole ? FootKept : WallKept);
            var parts = new Dictionary<Vector2Int, Bounds>();
            foreach (Vector3 v in at)
            {
                if (v.y < from) continue;
                Vector2Int key = whole ? Vector2Int.zero : new Vector2Int(Mathf.FloorToInt((v.x - lo.x) / PartSize), Mathf.FloorToInt((v.z - lo.z) / PartSize));
                if (parts.TryGetValue(key, out Bounds b)) { b.Encapsulate(v); parts[key] = b; }
                else parts[key] = new Bounds(v, Vector3.zero);
            }
            foreach (Bounds b in parts.Values)
            {
                float r = Mathf.Max(b.extents.x, b.extents.z) * (whole ? 1f : 1.15f) + 0.1f;
                into.Add(new SeeThroughCylinder { X = b.center.x, Z = -b.center.z, R = r, Y0 = from, Y1 = b.max.y + 0.1f, Soft = true, Id = into.Count + 1 });
            }
        }
    }

    /// <summary>
    /// The columns of the dressed world, worked out one piece at a time and kept by piece and place, so a changed world costs
    /// only its new pieces. <see cref="Learn"/> is stepped by the caller; <see cref="All"/> is the last finished answer, the
    /// same columns in the same order as <see cref="SceneryFade.Gather"/>.
    /// </summary>
    public sealed class SceneryColumns
    {
        /// <summary>Pieces already known that one step may pass over.</summary>
        const int KnownPerStep = 128;
        readonly Dictionary<string, Vector3[]> _shapes = new Dictionary<string, Vector3[]>();
        Dictionary<(string, Matrix4x4), SeeThroughCylinder[]> _known = new Dictionary<(string, Matrix4x4), SeeThroughCylinder[]>();
        readonly List<SeeThroughCylinder> _one = new List<SeeThroughCylinder>();

        public SeeThroughCylinder[] All { get; private set; } = Array.Empty<SeeThroughCylinder>();
        /// <summary>Pieces worked out since the start (tests: an unchanged piece is worked out once).</summary>
        public int Worked { get; private set; }

        /// <summary>One step = at most one new piece. A run left unfinished loses nothing: what it worked out is kept.</summary>
        public IEnumerator Learn(WorldPlan plan, WorldKitCatalog kit) => Learn(plan, piece => SceneryFade.Shape(_shapes, kit, piece));

        /// <summary>The same with the shapes from anywhere (tests).</summary>
        public IEnumerator Learn(WorldPlan plan, Func<string, Vector3[]> shapeOf)
        {
            var into = new List<SeeThroughCylinder>(All.Length + 16);
            var used = new Dictionary<(string, Matrix4x4), SeeThroughCylinder[]>(_known.Count + 16);
            int passed = 0, trees = plan.Placements.Count, all = trees + plan.Breakables.Count;
            for (int i = 0; i < all; i++)
            {
                string piece;
                Matrix4x4 at;
                if (i < trees)
                {
                    WorldPlacement p = plan.Placements[i];
                    if (!SceneryFade.Tall(p)) continue;
                    piece = p.Piece;
                    at = p.Matrix;
                }
                else
                {
                    WorldBreakable b = plan.Breakables[i - trees];
                    piece = b.Family + "intact";
                    at = b.Matrix;
                }
                bool fresh = !_known.TryGetValue((piece, at), out SeeThroughCylinder[] columns);
                if (fresh)
                {
                    _one.Clear();
                    SceneryFade.Add(_one, shapeOf(piece), at);
                    columns = _one.ToArray();
                    _known[(piece, at)] = columns;
                    Worked++;
                }
                used[(piece, at)] = columns;
                foreach (SeeThroughCylinder c in columns)
                {
                    SeeThroughCylinder n = c;
                    n.Id = into.Count + 1;
                    into.Add(n);
                }
                if (!fresh && ++passed < KnownPerStep) continue;
                passed = 0;
                yield return null;
            }
            All = into.ToArray();
            _known = used;   // pieces that are gone are let go
        }
    }
}
