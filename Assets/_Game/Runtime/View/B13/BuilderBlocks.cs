using System;
using System.Collections.Generic;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;

namespace CriticalMass.Runtime.View.B13
{
    /// <summary>
    /// The Builder's block set (Art/Builder/BuilderBlocks.fbx, made by Art/Builder/_source~/builder_blocks): a short wall in both
    /// team colours, whole, cracked and broken, and the courses and plain top of a stack. Same cell, same heights as the blocks it
    /// replaces, so nothing about play changes: a wall stands WallView.ShortTop high, a course StepHigh. Everything goes through the one material
    /// placed blocks already have. The file is cut once, at the first look; after that a wall is a ready mesh and a stack a copy of
    /// ready corners.
    /// </summary>
    public static class BuilderBlocks
    {
        /// <summary>THE SWITCH. false: the plain blocks with their flat team tops, and the old see-through preview, are back.</summary>
        public const bool NewBuilderBlocks = true;

        static bool? _forTests;
        /// <summary>Tests: on, off, or null for what the switch says.</summary>
        public static void UseForTests(bool? on) { _forTests = on; Forget(); }
        public static bool On => _forTests ?? NewBuilderBlocks;

        /// <summary>The set is wanted and its file is here. Without the file the old blocks are drawn.</summary>
        public static bool Ready => On && Load();

        public const string Prefix = "BuilderBlock_";
        /// <summary>The height of a course and of the top, as modelled.</summary>
        public const float StepHigh = 0.45f;
        public const int Whole = 0, Cracked = 1, Broken = 2;
        /// <summary>A wall under these shares of its health is cracked, then broken.</summary>
        public const double CrackedUnder = 0.67, BrokenUnder = 0.34;

        public static int Stage(double share) => share < BrokenUnder ? Broken : share < CrackedUnder ? Cracked : Whole;

        static readonly string[] Walls =
        {
            Prefix + "Wall_Azure", Prefix + "Wall_Azure_Cracked", Prefix + "Wall_Azure_Broken",
            Prefix + "Wall_Crimson", Prefix + "Wall_Crimson_Cracked", Prefix + "Wall_Crimson_Broken",
        };
        public const string CourseA = Prefix + "Course_A", CourseB = Prefix + "Course_B", TopName = Prefix + "Top";
        /// <summary>Every piece of the file.</summary>
        public static readonly string[] Names =
            { Walls[0], Walls[1], Walls[2], Walls[3], Walls[4], Walls[5], CourseA, CourseB, TopName };

        static int WallIndex(TeamId team, int stage) => (team == TeamId.Azure ? 0 : 3) + stage;
        public static string WallName(TeamId team, int stage) => Walls[WallIndex(team, stage)];

        /// <summary>The corners of one piece, standing on the middle of its cell.</summary>
        public sealed class Piece
        {
            public Vector3[] Verts, Normals, Outline;
            public Color32[] Colors;
            public Vector2[] Weights;
            public int[] Tris;
        }

        static readonly Piece[] _pieces = new Piece[Names.Length];
        static readonly Mesh[] _wallMesh = new Mesh[6], _edgeMesh = new Mesh[2];   // the second: whole, beside a hole, with WeakWalls
        static bool _tried, _have;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() { _tried = _have = false; }

        /// <summary>Cuts the file, once. False: it is not in the game.</summary>
        public static bool Load()
        {
            if (_tried) return _have;
            _tried = true;
            ArtEntry e = ArtCatalog.Load()?.Find(ArtMapping.BuilderBlocks);
            if (e == null) return _have = false;
            int found = 0;
            foreach (MeshFilter f in e.Model.GetComponentsInChildren<MeshFilter>(true))
            {
                int at = Array.IndexOf(Names, f.name);
                if (at < 0 || f.sharedMesh == null || !f.sharedMesh.isReadable) continue;
                Mesh m = f.sharedMesh;
                _pieces[at] = Cut(m.vertices, m.normals, m.colors32, m.uv, m.triangles, f.transform.localToWorldMatrix);
                if (at < 6) _wallMesh[at] = ToMesh(at % 3 == Whole && Demo.WeakWalls.On ? Weak(_pieces[at], at) : _pieces[at], Names[at]);
                if (at < 6 && at % 3 == Whole) _edgeMesh[at / 3] = Demo.WeakWalls.On ? ToMesh(Weak(_pieces[at], at, true), Names[at] + "_Edge") : null;
                found++;
            }
            _have = found == Names.Length;
            if (!_have) Debug.LogWarning($"[BuilderBlocks] {found} of {Names.Length} pieces in the file: the plain blocks are drawn");
            return _have;
        }

        public static Piece Get(string name) => Load() ? _pieces[Array.IndexOf(Names, name)] : null;
        public static Piece Course(bool second) => _pieces[second ? 7 : 6];
        public static Piece Top => _pieces[8];
        /// <summary>The ready mesh of a wall. Load first.</summary>
        public static Mesh Wall(TeamId team, int stage) => _wallMesh[WallIndex(team, stage)];
        /// <summary>The same where a wall stands beside a hole: a whole one's loose stones lie inside its cell. Without WeakWalls it has none, and this is the one above.</summary>
        public static Mesh Wall(TeamId team, int stage, bool edge) => edge && stage == Whole && _edgeMesh[team == TeamId.Azure ? 0 : 1] is Mesh m && m != null ? m : Wall(team, stage);

        /// <summary>A hole, or the end of the island, touches this cell. Pure.</summary>
        public static bool BesideHole(byte[] cells, int width, int height, int cx, int cz)
        {
            for (int z = cz - 1; z <= cz + 1; z++)
                for (int x = cx - 1; x <= cx + 1; x++)
                    if (x < 0 || z < 0 || x >= width || z >= height || cells[z * width + x] == Cell.Void) return true;
            return false;
        }

        /// <summary>One piece out of its imported arrays: placed by its node, with one outline direction a corner (the mean of the faces
        /// that meet there, so the line does not tear at the hard edges). UV0.x of the file says where the line is drawn. Pure.</summary>
        public static Piece Cut(Vector3[] v, Vector3[] n, Color32[] c, Vector2[] line, int[] tris, Matrix4x4 at)
        {
            var p = new Piece { Verts = new Vector3[v.Length], Normals = new Vector3[v.Length], Outline = new Vector3[v.Length],
                Colors = new Color32[v.Length], Weights = new Vector2[v.Length], Tris = (int[])tris.Clone() };
            var sum = new Dictionary<Vector3Int, Vector3>();
            for (int i = 0; i < v.Length; i++)
            {
                p.Verts[i] = at.MultiplyPoint3x4(v[i]);
                p.Normals[i] = at.MultiplyVector(n[i]).normalized;
                p.Colors[i] = i < c.Length ? new Color32(c[i].r, c[i].g, c[i].b, 0) : new Color32(160, 150, 130, 0);
                p.Weights[i] = new Vector2(line.Length == 0 || line[i].x > 0.5f ? 1f : 0f, 0f);
                sum.TryGetValue(Key(p.Verts[i]), out Vector3 s);
                sum[Key(p.Verts[i])] = s + p.Normals[i];
            }
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 d = sum[Key(p.Verts[i])];
                p.Outline[i] = d.sqrMagnitude > 1e-8f ? d.normalized : p.Normals[i];
            }
            return p;
        }

        /// <summary>The loose stones at a wall's foot stay this near it (u): the next cell may be a hole.</summary>
        const float WeakFoot = 0.16f;

        /// <summary>The wall with the sign that it can be broken; the piece itself is not touched. Pure.</summary>
        public static Piece Weak(Piece p, int seed, bool edge = false)
        {
            var v = (Vector3[])p.Verts.Clone();
            var c = (Color32[])p.Colors.Clone();
            WallDamage.WeakSign.Shape s = WallDamage.WeakSign.Make(v, p.Tris, c, seed, WeakFoot);
            if (edge) WallDamage.WeakSign.KeepIn(s, 0.48f);
            T[] Join<T>(T[] a, List<T> b) { var j = new T[a.Length + b.Count]; a.CopyTo(j, 0); b.CopyTo(j, a.Length); return j; }
            var w = new List<Vector2>(s.V.Count);
            for (int i = 0; i < s.V.Count; i++) w.Add(new Vector2(i < s.Hairline ? 1f : 0f, 0f));
            return new Piece { Verts = Join(v, s.V), Normals = Join(p.Normals, s.N), Outline = Join(p.Outline, s.Line), Colors = Join(c, s.C), Weights = Join(p.Weights, w),
                Tris = Join(p.Tris, s.Tris.ConvertAll(i => i + p.Verts.Length)) };
        }

        static Vector3Int Key(Vector3 v) => new Vector3Int(Mathf.RoundToInt(v.x * 1e4f), Mathf.RoundToInt(v.y * 1e4f), Mathf.RoundToInt(v.z * 1e4f));

        internal static Mesh ToMesh(Piece p, string name)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            m.SetVertices(p.Verts);
            m.SetNormals(p.Normals);
            m.SetColors(p.Colors);
            m.SetUVs(3, p.Outline);
            m.SetUVs(4, p.Weights);
            m.SetTriangles(p.Tris, 0, true);
            m.UploadMeshData(true);
            return m;
        }

        /// <summary>v turned by quarter turns about the upright. The same way round as TurnOf.</summary>
        public static Vector3 Turned(Vector3 v, int turn)
        {
            switch (turn & 3)
            {
                case 1: return new Vector3(v.z, v.y, -v.x);
                case 2: return new Vector3(-v.x, v.y, -v.z);
                case 3: return new Vector3(-v.z, v.y, v.x);
                default: return v;
            }
        }

        public static Quaternion TurnOf(int turn) => Quaternion.Euler(0f, 90f * (turn & 3), 0f);

        /// <summary>Which way a wall block lies: its cloth hangs over the two long faces of the row it stands in; every second one is
        /// turned half round, so a row is not one stone three times. Pure.</summary>
        public static int WallTurn(byte[] cells, int width, int height, int cx, int cz)
        {
            bool Low(int x, int z) => x >= 0 && z >= 0 && x < width && z < height && cells[z * width + x] == Cell.LowWall;
            bool alongX = !Low(cx, cz - 1) && !Low(cx, cz + 1) && (Low(cx - 1, cz) || Low(cx + 1, cz));
            return (alongX ? 1 : 0) + 2 * ((cx + cz) & 1);
        }
    }

    /// <summary>
    /// The Builder's placement preview. "You can build here" stands up: a see-through piece at its full height inside one solid frame.
    /// "You cannot" lies flat on the surface: a broken outline with a cross in it. The two shapes differ, so nobody has to tell red
    /// from green. Pure: flat faces in world space, back to front.
    /// </summary>
    public static class BuildPreview
    {
        public struct Face { public Vector3 A, B, C, D; public Color32 Col; }

        public const float LineWide = 0.05f, CrossWide = 0.065f, Rim = 0.045f, CrossHalf = 0.30f, Inset = 0.03f, Lift = 0.02f;
        static readonly Color32 Yes = Pm(236, 250, 232, 255), YesSide = Pm(150, 190, 170, 56), YesTop = Pm(214, 240, 220, 87);
        static readonly Color32 No = Pm(240, 112, 84, 255), NoFill = Pm(120, 40, 40, 71), Under = Pm(24, 35, 59, 190);

        static Color32 Pm(byte r, byte g, byte b, byte a) => new Color32((byte)(r * a / 255), (byte)(g * a / 255), (byte)(b * a / 255), a);

        /// <summary>The faces for the sim cells [x0, x1) x [z0, z1) on a surface at height y, for a piece `high` u tall. Adds to `into`.</summary>
        public static void Add(List<Face> into, int x0, int z0, int x1, int z1, float y, float high, bool ok)
        {
            float ax = x0 + Inset, bx = x1 - Inset, az = z0 + Inset, bz = z1 - Inset, lo = y + Lift, hi = y + Mathf.Max(high, Lift);
            if (!ok)
            {
                Flat(into, ax, az, bx, bz, lo, NoFill);
                for (int pass = 0; pass < 2; pass++)   // all the dark rims first, then the lines on them
                {
                    float w = pass == 0 ? CrossWide + Rim : CrossWide, up = lo + 0.004f * (pass + 1);
                    Color32 c = pass == 0 ? Under : No;
                    Dashes(into, true, ax, bx, az, up, w, c);
                    Dashes(into, true, ax, bx, bz, up, w, c);
                    Dashes(into, false, az, bz, ax, up, w, c);
                    Dashes(into, false, az, bz, bx, up, w, c);
                    float mx = (ax + bx) * 0.5f, mz = (az + bz) * 0.5f;
                    Along(into, true, mx - CrossHalf, mx + CrossHalf, mz, up, w, c);
                    Along(into, false, mz - CrossHalf, mz + CrossHalf, mx, up, w, c);
                }
                return;
            }
            bool stands = hi - lo > 0.1f;   // filling a hole ends flush with the ground: one flat frame
            if (stands)
            {
                Up(into, ax, az, bx, az, lo, hi, YesSide);
                Up(into, bx, az, bx, bz, lo, hi, YesSide);
                Up(into, bx, bz, ax, bz, lo, hi, YesSide);
                Up(into, ax, bz, ax, az, lo, hi, YesSide);
            }
            Flat(into, ax, az, bx, bz, hi, YesTop);
            for (int pass = 0; pass < 2; pass++)
            {
                float w = pass == 0 ? LineWide + Rim : LineWide, up = 0.004f * (pass + 1);
                Color32 c = pass == 0 ? Under : Yes;
                if (stands)
                {
                    Frame(into, ax, az, bx, bz, lo + up, w, c);
                    Post(into, ax, az, lo, hi, w, c);
                    Post(into, bx, az, lo, hi, w, c);
                    Post(into, bx, bz, lo, hi, w, c);
                    Post(into, ax, bz, lo, hi, w, c);
                }
                Frame(into, ax, az, bx, bz, hi + up, w, c);
            }
        }

        static void Frame(List<Face> f, float ax, float az, float bx, float bz, float y, float w, Color32 c)
        {
            Along(f, true, ax - w * 0.5f, bx + w * 0.5f, az, y, w, c);
            Along(f, true, ax - w * 0.5f, bx + w * 0.5f, bz, y, w, c);
            Along(f, false, az, bz, ax, y, w, c);
            Along(f, false, az, bz, bx, y, w, c);
        }

        /// <summary>Three strokes for each cell of the side, with a gap at both ends of each.</summary>
        static void Dashes(List<Face> f, bool alongX, float a, float b, float at, float y, float w, Color32 c)
        {
            int n = 3 * Mathf.Max(1, Mathf.RoundToInt(b - a));
            float one = (b - a) / n;
            for (int k = 0; k < n; k++) Along(f, alongX, a + one * (k + 0.18f), a + one * (k + 0.82f), at, y, w, c);
        }

        static void Along(List<Face> f, bool alongX, float a, float b, float at, float y, float w, Color32 c)
        {
            if (alongX) Flat(f, a, at - w * 0.5f, b, at + w * 0.5f, y, c);
            else Flat(f, at - w * 0.5f, a, at + w * 0.5f, b, y, c);
        }

        /// <summary>An upright line that shows from every side: two crossed strips.</summary>
        static void Post(List<Face> f, float x, float z, float lo, float hi, float w, Color32 c)
        {
            Up(f, x - w * 0.5f, z, x + w * 0.5f, z, lo, hi, c);
            Up(f, x, z - w * 0.5f, x, z + w * 0.5f, lo, hi, c);
        }

        static void Flat(List<Face> f, float x0, float z0, float x1, float z1, float y, Color32 c) =>
            f.Add(new Face { A = SimSpace.ToWorld(x0, y, z0), B = SimSpace.ToWorld(x1, y, z0), C = SimSpace.ToWorld(x1, y, z1), D = SimSpace.ToWorld(x0, y, z1), Col = c });

        static void Up(List<Face> f, float xa, float za, float xb, float zb, float lo, float hi, Color32 c) =>
            f.Add(new Face { A = SimSpace.ToWorld(xa, lo, za), B = SimSpace.ToWorld(xb, lo, zb), C = SimSpace.ToWorld(xb, hi, zb), D = SimSpace.ToWorld(xa, hi, za), Col = c });
    }
}
