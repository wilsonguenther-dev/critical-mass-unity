using System.Collections.Generic;
using System.Linq;
using CriticalMass.Runtime.View.Art;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CriticalMass.Editor.Art
{
    /// <summary>
    /// The body a painted fighter shows far away and on Low (_LOD1), made at import from his match body (_LOD0). The one in the file is
    /// the match body simplified; a fighter is over a hundred loose pieces with a painted picture cut into hundreds of patches, and
    /// simplifying that tore it open: the crowd broke into flecks. This one leaves out what nobody sees instead. The match body is
    /// drawn from all round, from 30 to 80 degrees above, and the triangles that cover the most of it are kept as they are, exactly as
    /// many as the file's own far body has: the same budget and fewer corners to move. Counted for the six fighters in five poses
    /// (standing, two steps of the run, a blow, a load), 1,480 of about 4,100 triangles keep 86 to 94 percent of what is seen.
    /// The file is not touched, so a new model gets its far body by itself. Runs last, so the line directions and the smoothed
    /// normals of the match body come along.
    /// The result is a mesh of its own, added to the import. Version 1 emptied the file's mesh and filled it again, but Unity takes nothing
    /// from a script into an emptied mesh that is not read/write: every far body was left without a point, and the fighter was not there.
    /// </summary>
    public sealed class FarBodyPostprocessor : AssetPostprocessor
    {
        public const int Order = SharpNormalsPostprocessor.Order + 50;
        /// <summary>Pixels a metre, and the heights the body is looked at from. The match camera looks down 55 degrees.</summary>
        public const float PixelsPerMetre = 60f;
        public static readonly float[] Pitches = { 30f, 45f, 55f, 65f, 80f };
        /// <summary>Arms and what they hold turn over in a fight, and the file has them stretched out: they are looked at from below too,
        /// and what is seen there counts this much.</summary>
        public static readonly float[] Below = { -20f, -45f, -70f };
        public const int ArmTenths = 3, ToolTenths = 6;
        public const int Turns = 12;

        public override uint GetVersion() => 2;

        public override int GetPostprocessOrder() => Order;

        /// <summary>The models it is for: the fighters with a painted picture.</summary>
        public static bool Covers(ModelSpec spec) => spec != null && spec.Kind == ArtKind.Character && spec.Rigged && spec.BaseMap != null;

        private void OnPostprocessModel(GameObject root)
        {
            if (!ArtImportPostprocessor.IsArt(assetPath)) return;
            ModelSpec spec = ArtImportPostprocessor.SpecFor(assetPath);
            if (!Covers(spec)) return;
            SkinnedMeshRenderer[] all = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            SkinnedMeshRenderer near = all.FirstOrDefault(r => FighterLod.RoleOf(r.name) == FighterLod.Role.Lod0),
                far = all.FirstOrDefault(r => FighterLod.RoleOf(r.name) == FighterLod.Role.Lod1);
            if (near == null || far == null || near.sharedMesh == null || far.sharedMesh == null || near.sharedMesh.subMeshCount != 1) return;
            Mesh from = near.sharedMesh, to = far.sharedMesh;
            int keep = (int)(to.GetIndexCount(0) / 3);
            Matrix4x4 up = root.transform.worldToLocalMatrix * near.transform.localToWorldMatrix;
            Vector3[] v = from.vertices;
            for (int i = 0; i < v.Length; i++) v[i] = up.MultiplyPoint3x4(v[i]);
            int[] tris = from.triangles;
            long[] seen = Seen(v, tris, Pitches), below = Seen(v, tris, Below);
            int[] tenths = near.bones.Select(TenthsFromBelow).ToArray();
            BoneWeight[] w = from.boneWeights;
            bool[] whole = near.bones.Select(b => b != null && Whole(b.name)).ToArray();
            for (int t = 0; t < seen.Length; t++)
            {
                int bone = w[tris[t * 3]].boneIndex0;
                seen[t] = seen[t] * 10 + below[t] * tenths[bone] + (whole[bone] ? WholeFirst : 0L);
            }
            int[] kept = Best(tris, seen, keep);
            for (int t = 0; t < seen.Length; t++) if (seen[t] >= WholeFirst) seen[t] -= WholeFirst;   // for the share below
            string name = to.name;
            to = Part(from, kept);
            to.name = name;
            if (to.vertexCount == 0 || to.GetIndexCount(0) != kept.Length || to.GetBonesPerVertex().Length != to.vertexCount)
            {
                context.LogImportError($"[FarBody] {assetPath}: the far body came out with {to.vertexCount} points and {to.GetBonesPerVertex().Length} of them on bones; the file's own stays");
                Object.DestroyImmediate(to);
                return;
            }
            context.AddObjectToAsset("FarBody", to);
            far.sharedMesh = to;
            far.bones = near.bones;
            far.rootBone = near.rootBone;
            far.localBounds = near.localBounds;
            far.transform.SetLocalPositionAndRotation(near.transform.localPosition, near.transform.localRotation);
            far.transform.localScale = near.transform.localScale;
            Debug.Log($"[FarBody] {assetPath}: {kept.Length / 3} of {tris.Length / 3} triangles and {to.vertexCount} of {v.Length} corners keep " +
                      $"{100.0 * Share(tris, seen, kept):0.0}% of what is seen");
        }

        /// <summary>More than any triangle can be seen.</summary>
        const long WholeFirst = 1L << 40;

        /// <summary>Kept to the last triangle: the Healer's leaf wings open and fold, so both sides of every leaf are seen in some clip.</summary>
        public static bool Whole(string bone) => bone.StartsWith("Wing", System.StringComparison.Ordinal);

        /// <summary>What a triangle on this bone counts when it is seen from below: a weapon more than an arm, the body nothing.</summary>
        public static int TenthsFromBelow(Transform bone)
        {
            for (Transform b = bone; b != null; b = b.parent)
            {
                if (b.name.StartsWith("handslot", System.StringComparison.Ordinal)) return ToolTenths;
                if (b.name.StartsWith("upperarm", System.StringComparison.Ordinal)) return ArmTenths;
            }
            return 0;
        }

        /// <summary>How many pixels of each triangle are seen from all round at these heights, together (pure; tests). Y is up.</summary>
        public static long[] Seen(Vector3[] v, int[] tris, float[] pitches)
        {
            var seen = new long[tris.Length / 3];
            if (v.Length == 0) return seen;
            var b = new Bounds(v[0], Vector3.zero);
            foreach (Vector3 p in v) b.Encapsulate(p);
            int size = Mathf.CeilToInt(b.size.magnitude * PixelsPerMetre) + 2;
            var depth = new float[size * size];
            var owner = new int[size * size];
            var q = new Vector3[v.Length];
            foreach (float pitch in pitches)
                for (int turn = 0; turn < Turns; turn++)
                {
                    Quaternion look = Quaternion.Inverse(Quaternion.Euler(pitch, 360f * turn / Turns + 5f, 0f));
                    for (int i = 0; i < v.Length; i++)
                    {
                        Vector3 p = look * (v[i] - b.center);
                        q[i] = new Vector3(p.x * PixelsPerMetre + size * 0.5f, p.y * PixelsPerMetre + size * 0.5f, p.z);
                    }
                    for (int i = 0; i < depth.Length; i++) { depth[i] = float.MaxValue; owner[i] = -1; }
                    for (int t = 0; t < seen.Length; t++) Draw(q[tris[t * 3]], q[tris[t * 3 + 1]], q[tris[t * 3 + 2]], t, size, depth, owner);
                    foreach (int t in owner) if (t >= 0) seen[t]++;
                }
            return seen;
        }

        static void Draw(Vector3 a, Vector3 b, Vector3 c, int id, int size, float[] depth, int[] owner)
        {
            // Unity's front side is clockwise on the screen: with y up that is a negative area.
            float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
            if (area > -1e-9f) return;
            int x0 = Mathf.Max(0, (int)Mathf.Min(a.x, Mathf.Min(b.x, c.x))), x1 = Mathf.Min(size - 1, (int)Mathf.Max(a.x, Mathf.Max(b.x, c.x)) + 1);
            int y0 = Mathf.Max(0, (int)Mathf.Min(a.y, Mathf.Min(b.y, c.y))), y1 = Mathf.Min(size - 1, (int)Mathf.Max(a.y, Mathf.Max(b.y, c.y)) + 1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float wa = ((b.x - px) * (c.y - py) - (c.x - px) * (b.y - py)) / area;
                    float wb = ((c.x - px) * (a.y - py) - (a.x - px) * (c.y - py)) / area;
                    float wc = 1f - wa - wb;
                    if (wa < 0f || wb < 0f || wc < 0f) continue;
                    float z = wa * a.z + wb * b.z + wc * c.z;
                    int at = y * size + x;
                    if (z >= depth[at]) continue;
                    depth[at] = z;
                    owner[at] = id;
                }
        }

        /// <summary>The corners of the count most seen triangles, in the order they had (pure; tests).</summary>
        public static int[] Best(int[] tris, long[] seen, int count) =>
            Enumerable.Range(0, seen.Length).OrderByDescending(t => seen[t]).ThenBy(t => t).Take(count).OrderBy(t => t)
                .SelectMany(t => new[] { tris[t * 3], tris[t * 3 + 1], tris[t * 3 + 2] }).ToArray();

        /// <summary>How much of what is seen of a body these of its triangles cover, 0 to 1 (pure; tests).</summary>
        public static double Share(int[] tris, long[] seen, int[] kept)
        {
            var have = new HashSet<(int, int, int)>();
            for (int i = 0; i < kept.Length; i += 3) have.Add((kept[i], kept[i + 1], kept[i + 2]));
            long all = 0, mine = 0;
            for (int t = 0; t < seen.Length; t++)
            {
                all += seen[t];
                if (have.Contains((tris[t * 3], tris[t * 3 + 1], tris[t * 3 + 2]))) mine += seen[t];
            }
            return all == 0 ? 1 : (double)mine / all;
        }

        /// <summary>A new mesh of these triangles of `from`, with everything their corners carry, skin weights too (tests).</summary>
        public static Mesh Part(Mesh from, int[] kept)
        {
            int[] used = kept.Distinct().OrderBy(i => i).ToArray();
            var at = new Dictionary<int, int>(used.Length);
            for (int i = 0; i < used.Length; i++) at[used[i]] = i;
            var to = new Mesh();
            T[] Pick<T>(T[] all) => all == null || all.Length == 0 ? null : used.Select(i => all[i]).ToArray();
            to.vertices = Pick(from.vertices);
            to.normals = Pick(from.normals);
            to.tangents = Pick(from.tangents);
            to.colors32 = Pick(from.colors32);
            for (int ch = 0; ch < 8; ch++)
            {
                var a = (VertexAttribute)((int)VertexAttribute.TexCoord0 + ch);
                if (!from.HasVertexAttribute(a)) continue;
                var uv = new List<Vector4>();
                from.GetUVs(ch, uv);
                int d = from.GetVertexAttributeDimension(a);
                if (d <= 2) to.SetUVs(ch, used.Select(i => (Vector2)uv[i]).ToArray());
                else if (d == 3) to.SetUVs(ch, used.Select(i => (Vector3)uv[i]).ToArray());
                else to.SetUVs(ch, used.Select(i => uv[i]).ToArray());
            }
            to.boneWeights = Pick(from.boneWeights);
            to.bindposes = from.bindposes;
            to.triangles = kept.Select(i => at[i]).ToArray();
            to.RecalculateBounds();
            return to;
        }
    }
}
