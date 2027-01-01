using System;
using System.Collections;
using System.Collections.Generic;
using CriticalMass.Runtime.View.Dressing;
using UnityEngine;

namespace CriticalMass.Runtime.Camera
{
    /// <summary>
    /// Where stone really is, for the camera: every triangle of the buildings, towers, arches, the egg's stand and the big rocks, marked
    /// in a grid of eighth-unit boxes (quarter-unit ones kept the lens a hand too far from a wall at his back, and his shoulders slipped out of the picture). The camera used to know them as round columns about their mesh boxes: too wide for a square
    /// stone, and a whole base (one mesh) was left out, so the lens stood inside towers. Worked out from the drawn meshes a little
    /// each frame, and only again when a stone was added, moved or taken away. View only.
    /// </summary>
    public sealed class StoneShape
    {
        public const double Box = 0.125, Bottom = -2;
        /// <summary>Each column of the grid is 128 boxes, in two words: 16 u from Bottom up.</summary>
        public const int Levels = 128;
        /// <summary>Points a triangle is sampled with lie at most this far apart (u); how many points one step of the work takes.</summary>
        const float Apart = 0.1f;
        const int PointsAStep = 6000;

        readonly int _w, _h;
        readonly ulong[] _stone;

        public StoneShape(int cellsWide, int cellsDeep)
        {
            _w = Math.Max(1, (int)Math.Ceiling(cellsWide / Box));
            _h = Math.Max(1, (int)Math.Ceiling(cellsDeep / Box));
            _stone = new ulong[_w * _h * 2];
        }

        /// <summary>Marks the box at sim (x, z), height y.</summary>
        public void Mark(double x, double y, double z)
        {
            int cx = (int)Math.Floor(x / Box), cz = (int)Math.Floor(z / Box), cy = (int)Math.Floor((y - Bottom) / Box);
            if (cx < 0 || cz < 0 || cx >= _w || cz >= _h || cy < 0 || cy >= Levels) return;
            _stone[(cz * _w + cx) * 2 + (cy >> 6)] |= 1ul << (cy & 63);
        }

        /// <summary>A ball at sim (x, z), height y touches stone.</summary>
        public bool Touches(double x, double y, double z, double r)
        {
            int x0 = Math.Max(0, (int)Math.Floor((x - r) / Box)), x1 = Math.Min(_w - 1, (int)Math.Floor((x + r) / Box));
            int z0 = Math.Max(0, (int)Math.Floor((z - r) / Box)), z1 = Math.Min(_h - 1, (int)Math.Floor((z + r) / Box));
            for (int cz = z0; cz <= z1; cz++)
                for (int cx = x0; cx <= x1; cx++)
                {
                    int at = (cz * _w + cx) * 2;
                    ulong low = _stone[at], high = _stone[at + 1];
                    if ((low | high) == 0) continue;
                    double dx = Math.Max(0, Math.Max(cx * Box - x, x - (cx + 1) * Box)), dz = Math.Max(0, Math.Max(cz * Box - z, z - (cz + 1) * Box));
                    double left = r * r - dx * dx - dz * dz;
                    if (left < 0) continue;
                    double up = Math.Sqrt(left);
                    int y0 = Math.Max(0, (int)Math.Floor((y - up - Bottom) / Box)), y1 = Math.Min(Levels - 1, (int)Math.Floor((y + up - Bottom) / Box));
                    if (y1 < y0) continue;
                    if (((low & Bits(y0, y1)) | (high & Bits(y0 - 64, y1 - 64))) != 0) return true;
                }
            return false;
        }

        bool At(int cx, int cy, int cz) => cx >= 0 && cz >= 0 && cx < _w && cz < _h && cy >= 0 && cy < Levels && (_stone[(cz * _w + cx) * 2 + (cy >> 6)] >> (cy & 63) & 1) != 0;

        /// <summary>How far a wall may stand from a point inside a hollow building (boxes: 4 u).</summary>
        const int Hollow = 32;

        /// <summary>This point is inside a hollow tower or house: stone over it, and on three sides at least.</summary>
        public bool Encloses(double x, double y, double z)
        {
            int cx = (int)Math.Floor(x / Box), cz = (int)Math.Floor(z / Box), cy = (int)Math.Floor((y - Bottom) / Box);
            if (cx < 0 || cz < 0 || cx >= _w || cz >= _h || cy < 0 || cy >= Levels - 1) return false;
            int at = (cz * _w + cx) * 2;
            if (((_stone[at] & Bits(cy + 1, 63)) | (_stone[at + 1] & Bits(cy + 1 - 64, 63))) == 0) return false;
            int sides = 0;
            for (int d = 0; d < 4; d++)
                for (int i = 1; i <= Hollow; i++)
                    if (At(cx + (d == 0 ? i : d == 1 ? -i : 0), cy, cz + (d == 2 ? i : d == 3 ? -i : 0))) { sides++; break; }
            return sides >= 3;
        }

        /// <summary>The bits a to b of one word; what lies outside 0 to 63 is left out.</summary>
        static ulong Bits(int a, int b)
        {
            a = Math.Max(a, 0);
            b = Math.Min(b, 63);
            return b < a ? 0 : ulong.MaxValue >> (63 - b + a) << a;
        }

        // ------------------------------------------------------------------------------------------------ from the drawn world

        /// <summary>A building, a wall, a post, a tower, the hill's ring, the egg's stand or a big rock: never taken away and never opened for the
        /// third-person view. Not a tree, a prop, or the egg, which has its own rule.</summary>
        public static bool Is(in WorldPlacement p)
        {
            if (p.Surface || p.Piece == null || p.Piece == ShrineEgg.Piece) return false;
            if (Has(p.Piece, "intact") || Has(p.Piece, "cracked") || Has(p.Piece, "destroyed")) return false;   // they change with the match; the map's walls stand for them
            return p.Cat == "landmark" || p.Cat == "rock_big" || p.Cat == "struct" || (p.Cat == "base" && !Has(p.Piece, "dress"));
        }

        static bool Has(string piece, string word) => piece.IndexOf(word, StringComparison.Ordinal) >= 0;

        /// <summary>Changes when a stone is added, moved or taken away, and at nothing else (digging changes the dressing all the time).</summary>
        public static int KeyOf(List<WorldPlacement> ps)
        {
            int key = 17;
            for (int i = 0; i < ps.Count; i++)
            {
                WorldPlacement p = ps[i];
                if (!Is(p)) continue;
                unchecked { key = key * 31 + p.Piece.GetHashCode(); key = key * 31 + p.Matrix.GetHashCode(); }
            }
            return key;
        }

        /// <summary>The work, in small steps (FrameBudget.Run): marks every stone of the plan.</summary>
        public IEnumerator Fill(List<WorldPlacement> plan, WorldKitCatalog kit)
        {
            var ps = new List<WorldPlacement>();
            foreach (WorldPlacement p in plan) if (Is(p)) ps.Add(p);
            var at = new List<Vector3>();
            var tris = new List<int>();
            int points = 0;
            foreach (WorldPlacement p in ps)
            {
                GameObject model = kit != null ? kit.Find(p.Piece) : null;
                if (model == null) continue;
                foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    Mesh mesh = mf.sharedMesh;
                    if (mesh == null || !mesh.isReadable) continue;
                    Matrix4x4 m = p.Matrix * (model.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix);
                    mesh.GetVertices(at);
                    for (int i = 0; i < at.Count; i++)
                    {
                        at[i] = m.MultiplyPoint3x4(at[i]);
                        if ((i & 8191) == 8191) yield return null;
                    }
                    for (int s = 0; s < mesh.subMeshCount; s++)
                    {
                        if (mesh.GetTopology(s) != MeshTopology.Triangles) continue;
                        mesh.GetTriangles(tris, s);
                        for (int t = 0; t + 2 < tris.Count; t += 3)
                        {
                            points += Triangle(at[tris[t]], at[tris[t + 1]], at[tris[t + 2]]);
                            if (points < PointsAStep) continue;
                            points = 0;
                            yield return null;
                        }
                    }
                }
            }
        }

        /// <summary>Marks a triangle (world positions); gives back how many points it took.</summary>
        public int Triangle(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 e = b - a, f = c - a;
            int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(Mathf.Max(e.sqrMagnitude, Mathf.Max(f.sqrMagnitude, (c - b).sqrMagnitude))) / Apart), 1, 200);
            for (int i = 0; i <= n; i++)
                for (int k = 0; k <= n - i; k++)
                {
                    Vector3 p = a + e * ((float)i / n) + f * ((float)k / n);
                    SimSpace.ToSim(p, out double x, out double z);
                    Mark(x, p.y, z);
                }
            return (n + 1) * (n + 2) / 2;
        }
    }
}
