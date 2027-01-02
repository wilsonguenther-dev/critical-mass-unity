using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CriticalMass.Runtime.View.WallDamage
{
    /// <summary>One piece cut from an authored mesh: its own mesh (vertices around Pivot) and where Pivot sits in the source.</summary>
    public sealed class MeshPiece
    {
        public Mesh Mesh;
        /// <summary>The piece centre in the source mesh's space (the piece mesh is drawn at this local position).</summary>
        public Vector3 Pivot;
        /// <summary>Crack overlays for stages 1..3 (index 0..2), in the piece's own space; null when none.</summary>
        public Mesh[] Cracks;
        public float Size;
    }

    /// <summary>
    /// wall-damage-1: cuts authored meshes into pieces at load (never per frame): connected islands (a barricade's planks and
    /// posts, a wall's blocks) or the share of each Sim cell (one breakable wall section into one piece per cell, StoneCut).
    /// Also bakes thin crack strips that lie ON the piece's own faces (they move and tilt with it). Needs readable meshes:
    /// every Try* returns null for a mesh that is not, and the callers keep the authored look.
    /// </summary>
    public static class MeshPieces
    {
        /// <summary>capture-gaps-1: fully opaque and a step darker (was 1B223A at F0), so the stroke holds against shaded stone.</summary>
        public static readonly Color32 CrackColour = new Color32(3, 4, 8, 255);

        static readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
        static readonly List<Vector2> UV = new List<Vector2>();
        static readonly List<Color32> C = new List<Color32>();

        /// <summary>Splits src into at most maxPieces pieces by connected islands (vertices welded by position).</summary>
        public static MeshPiece[] TryIslands(Mesh src, int maxPieces, int seed)
        {
            if (src == null || !src.isReadable || src.vertexCount == 0) return null;
            Vector3[] v = src.vertices;
            int n = v.Length;
            int[] parent = new int[n];
            for (int i = 0; i < n; i++) parent[i] = i;
            var weld = new Dictionary<Vector3Int, int>(n);
            for (int i = 0; i < n; i++)
            {
                var key = new Vector3Int(Mathf.RoundToInt(v[i].x * 2000f), Mathf.RoundToInt(v[i].y * 2000f), Mathf.RoundToInt(v[i].z * 2000f));
                if (weld.TryGetValue(key, out int j)) Union(parent, i, j);
                else weld[key] = i;
            }
            int subs = src.subMeshCount;
            var tris = new int[subs][];
            for (int s = 0; s < subs; s++)
            {
                tris[s] = src.GetTriangles(s);
                int[] t = tris[s];
                for (int k = 0; k + 2 < t.Length; k += 3) { Union(parent, t[k], t[k + 1]); Union(parent, t[k], t[k + 2]); }
            }
            // Island ids, their centres and sizes.
            var ids = new Dictionary<int, int>();
            var centre = new List<Vector3>();
            var count = new List<int>();
            int[] islandOf = new int[n];
            for (int i = 0; i < n; i++)
            {
                int r = Find(parent, i);
                if (!ids.TryGetValue(r, out int id)) { id = ids.Count; ids[r] = id; centre.Add(Vector3.zero); count.Add(0); }
                islandOf[i] = id;
                centre[id] += v[i];
                count[id]++;
            }
            int islands = ids.Count;
            for (int k = 0; k < islands; k++) centre[k] /= Mathf.Max(1, count[k]);
            // Too many islands: bucket them along the mesh's long axis into maxPieces groups.
            int[] groupOf = new int[islands];
            int groups = islands;
            if (islands > maxPieces)
            {
                Vector3 ext = src.bounds.size;
                int axis = ext.x >= ext.y && ext.x >= ext.z ? 0 : ext.y >= ext.z ? 1 : 2;
                var order = new List<int>(islands);
                for (int k = 0; k < islands; k++) order.Add(k);
                order.Sort((a, b) => centre[a][axis].CompareTo(centre[b][axis]));
                for (int r = 0; r < islands; r++) groupOf[order[r]] = r * maxPieces / islands;
                groups = maxPieces;
            }
            else for (int k = 0; k < islands; k++) groupOf[k] = k;
            var pieces = new MeshPiece[groups];
            for (int g = 0; g < groups; g++)
            {
                pieces[g] = Build(src, v, tris, (s, k) => groupOf[islandOf[tris[s][k]]] == g, seed + g * 7);
            }
            return Compact(pieces);
        }

        /// <summary>
        /// Splits a wall-section mesh into one piece per Sim cell (toSim maps a source-space point to sim x, z): a stone that reaches well into
        /// two cells is cut through between them and its cut is closed, a smaller one goes whole to the cell it stands in (StoneCut). Pieces keep the
        /// section's space (Pivot = zero) so they draw exactly where the authored section drew. A cell with no stone gets null.
        /// </summary>
        public static MeshPiece[] TryCells(Mesh src, System.Func<Vector3, Vector2> toSim, IList<int> cells, int width, int seed, int steps = AllSteps)
        {
            if (src == null || !src.isReadable || cells == null || cells.Count == 0) return null;
            StoneCut.Share[] shares = Cutter(src).Cut(StoneCut.Cells(toSim, cells, width));
            var pieces = new MeshPiece[cells.Count];
            for (int c = 0; c < cells.Count; c++) pieces[c] = FromShare(src, shares[c], seed + c * 13, false, steps);
            return pieces;
        }

        /// <summary>
        /// wall-damage-2: cuts a mesh into up to n x n x n chunky pieces, closed on every side (a wall block is one welded island, so
        /// islands alone would throw it as one slab). Pieces are recentred.
        /// </summary>
        public static MeshPiece[] TryGrid(Mesh src, int n, int seed)
        {
            if (src == null || !src.isReadable || src.vertexCount == 0 || n < 1) return null;
            StoneCut.Share[] shares = Cutter(src).Cut(StoneCut.Grid(src.bounds.min, src.bounds.size, n));
            var pieces = new MeshPiece[shares.Length];
            for (int g = 0; g < pieces.Length; g++) pieces[g] = FromShare(src, shares[g], seed + g * 11, true, 0);   // lumps that fly: no cracks
            return Compact(pieces);
        }

        static StoneCut Cutter(Mesh src)
        {
            Vector3[] v = src.vertices, nrm = src.normals;
            Color32[] col = src.colors32;
            Vector2[] uv = src.uv;
            List<Vector3> line = LinesOf(src);
            var points = new StoneCut.Point[v.Length];
            for (int i = 0; i < v.Length; i++)
                points[i] = new StoneCut.Point { L = line != null ? line[i] : Vector3.zero, P = v[i], N = nrm.Length == v.Length ? nrm[i] : Vector3.up, C = col.Length == v.Length ? col[i] : new Color32(255, 255, 255, 255), UV = uv.Length == v.Length ? uv[i] : Vector2.zero };
            var tris = new int[src.subMeshCount][];
            for (int s = 0; s < tris.Length; s++) tris[s] = src.GetTriangles(s);
            return new StoneCut(points, tris);
        }

        static MeshPiece FromShare(Mesh src, StoneCut.Share share, int seed, bool recentre, int steps)
        {
            if (share.Triangles == 0) return null;
            var verts = new List<Vector3>(share.Points.Count);
            var norms = new List<Vector3>(share.Points.Count);
            var cols = new List<Color32>(share.Points.Count);
            var uvs = new List<Vector2>(share.Points.Count);
            var line = new List<Vector3>(share.Points.Count);
            foreach (StoneCut.Point p in share.Points) { verts.Add(p.P); norms.Add(p.N); cols.Add(p.C); uvs.Add(p.UV); line.Add(p.L); }
            return Make(src, verts, src.HasVertexAttribute(VertexAttribute.Normal) ? norms : null, src.HasVertexAttribute(VertexAttribute.Color) ? cols : null,
                src.HasVertexAttribute(VertexAttribute.TexCoord0) ? uvs : null, src.HasVertexAttribute(VertexAttribute.TexCoord3) ? line : null, share.Tris, seed, recentre, steps);
        }

        /// <summary>The ink line's way out at each point (UV3, what the toon shader's outline reads); null when the mesh has none.</summary>
        static List<Vector3> LinesOf(Mesh src)
        {
            if (!src.HasVertexAttribute(VertexAttribute.TexCoord3)) return null;
            var line = new List<Vector3>();
            src.GetUVs(3, line);
            return line.Count == src.vertexCount ? line : null;
        }

        static MeshPiece[] Compact(MeshPiece[] p)
        {
            int n = 0;
            for (int i = 0; i < p.Length; i++) if (p[i] != null) n++;
            if (n == p.Length) return p;
            var o = new MeshPiece[n];
            n = 0;
            for (int i = 0; i < p.Length; i++) if (p[i] != null) o[n++] = p[i];
            return o;
        }

        /// <summary>A piece from the triangles that pass keep(submesh, index of the triangle's first corner).</summary>
        static MeshPiece Build(Mesh src, Vector3[] v, int[][] tris, System.Func<int, int, bool> keep, int seed)
        {
            Vector3[] nrm = src.normals;
            Color32[] col = src.colors32;
            Vector2[] uv = src.uv;
            List<Vector3> from = LinesOf(src), line = from != null ? new List<Vector3>() : null;
            bool hasN = nrm != null && nrm.Length == v.Length, hasC = col != null && col.Length == v.Length, hasUv = uv != null && uv.Length == v.Length;
            var map = new Dictionary<int, int>();
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var cols = new List<Color32>();
            var uvs = new List<Vector2>();
            var outTris = new List<int>[tris.Length];
            int total = 0;
            for (int s = 0; s < tris.Length; s++)
            {
                outTris[s] = new List<int>();
                int[] t = tris[s];
                for (int k = 0; k + 2 < t.Length; k += 3)
                {
                    if (!keep(s, k)) continue;
                    for (int j = 0; j < 3; j++)
                    {
                        int vi = t[k + j];
                        if (!map.TryGetValue(vi, out int ni))
                        {
                            ni = verts.Count;
                            map[vi] = ni;
                            verts.Add(v[vi]);
                            if (hasN) norms.Add(nrm[vi]);
                            if (hasC) cols.Add(col[vi]);
                            if (hasUv) uvs.Add(uv[vi]);
                            line?.Add(from[vi]);
                        }
                        outTris[s].Add(ni);
                    }
                    total++;
                }
            }
            if (total == 0) return null;
            return Make(src, verts, hasN ? norms : null, hasC ? cols : null, hasUv ? uvs : null, line, outTris, seed, true, AllSteps);
        }

        static MeshPiece Make(Mesh src, List<Vector3> verts, List<Vector3> norms, List<Color32> cols, List<Vector2> uvs, List<Vector3> line, List<int>[] outTris, int seed, bool recentre, int steps)
        {
            Vector3 pivot = Vector3.zero;
            if (recentre)
            {
                Vector3 lo = verts[0], hi = verts[0];
                for (int i = 1; i < verts.Count; i++) { lo = Vector3.Min(lo, verts[i]); hi = Vector3.Max(hi, verts[i]); }
                pivot = (lo + hi) * 0.5f;
                for (int i = 0; i < verts.Count; i++) verts[i] -= pivot;
            }
            var m = new Mesh { name = src.name + " piece" };
            if (verts.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(verts);
            if (norms != null) m.SetNormals(norms);
            if (cols != null) m.SetColors(cols);
            if (uvs != null) m.SetUVs(0, uvs);
            if (line != null) m.SetUVs(3, line);
            m.subMeshCount = outTris.Length;
            for (int s = 0; s < outTris.Length; s++) m.SetTriangles(outTris[s], s, false);
            m.RecalculateBounds();
            if (norms == null) m.RecalculateNormals();
            var piece = new MeshPiece { Mesh = m, Pivot = pivot, Size = m.bounds.size.magnitude };
            piece.Cracks = new Mesh[3];
            for (int st = 1; st <= 3; st++) if ((steps >> st & 1) != 0) piece.Cracks[st - 1] = CrackMesh(m, seed, st);
            return piece;
        }

        /// <summary>The cracks of a piece at a step (StoneCracks) as a mesh for CrackMaterial; null when there are none.</summary>
        public static Mesh CrackMesh(Mesh piece, int seed, int stage)
        {
            if (piece == null || stage <= 0) return null;
            var tris = new List<int>();
            StoneCracks.Lay(piece.vertices, piece.triangles, seed, stage, CrackLift, V, tris, 0f, Pull);
            if (tris.Count == 0) return null;
            UV.Clear(); C.Clear();
            for (int k = 0; k < V.Count; k++) { UV.Add(new Vector2(0.5f, 0.5f)); C.Add(CrackColour); }
            var m = new Mesh { name = piece.name + " cracks " + stage };
            if (V.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(V);
            m.SetUVs(0, UV);
            m.SetUVs(1, Pull);
            m.SetColors(C);
            m.SetTriangles(tris, 0, true);
            return m;
        }

        /// <summary>The steps a piece gets cracks for, one bit each (1 &lt;&lt; step).</summary>
        public const int AllSteps = 0b1110, LastStep = 0b1000;
        /// <summary>So far the cracks lie off the stone (u).</summary>
        const float CrackLift = 0.012f;
        static readonly List<Vector3> Pull = new List<Vector3>();
        /// <summary>So much of a crack's width goes when the lens is beside it: what reads from above as a crack is a thick black Y in third person.</summary>
        public const float CrackNarrow = 0.5f;

        static int Find(int[] p, int i)
        {
            while (p[i] != i) { p[i] = p[p[i]]; i = p[i]; }
            return i;
        }

        static void Union(int[] p, int a, int b)
        {
            a = Find(p, a);
            b = Find(p, b);
            if (a != b) p[a < b ? b : a] = a < b ? a : b;
        }

        static Material _crackMat;

        /// <summary>The crack strip material: the affordance shader (unlit, alpha, depth-tested) on a white texture, tinted by vertex colour.</summary>
        public static Material CrackMaterial()
        {
            if (_crackMat != null) return _crackMat;
            Shader s = Shader.Find("CM/Affordance");
            if (s == null) return null;
            _crackMat = new Material(s) { name = "CM Cracks", mainTexture = Texture2D.whiteTexture };
            _crackMat.SetFloat("_Narrow", CrackNarrow);
            return _crackMat;
        }
    }
}
