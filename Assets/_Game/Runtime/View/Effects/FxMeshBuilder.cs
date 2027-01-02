using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace CriticalMass.Runtime.View.Effects
{
    /// <summary>
    /// One dynamic effect mesh rebuilt each frame from preallocated arrays (no per-frame allocation after construction).
    /// Every effect of a layer lands in one mesh, so a layer is one draw call. Shapes are flat toon shapes in vertex
    /// colour: a navy outline copy first, then the fill and its tone steps on top (draw order = index order).
    /// When the vertex budget is full further shapes are dropped (the pools cap first; this is the last guard).
    /// GPU side: the vertex and index buffers are sized ONCE to the budget in the constructor and only their contents and
    /// the sub-mesh index count change per frame (SetVertexBufferData / SetIndexBufferData / SetSubMesh), so a hit or a
    /// frame never creates, grows or frees a GPU buffer.
    /// <para>v2: every vertex carries a second UNorm8x4 attribute (TEXCOORD0); its x is the additive amount. The shader
    /// blends premultiplied (One, OneMinusSrcAlpha), so a vertex with Add = 255 adds its colour (the explosion light pulse)
    /// while Add = 0 alpha-blends as before: glow and toon shapes share one material and one draw call.</para>
    /// </summary>
    public sealed class FxMeshBuilder
    {
        public readonly int MaxVerts;
        public readonly int MaxIndices;
        [StructLayout(LayoutKind.Sequential)]
        private struct Vert
        {
            public Vector3 Pos;
            public Color32 Col;
            public Color32 Ext;
        }

        private const MeshUpdateFlags Quiet = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds |
                                              MeshUpdateFlags.DontResetBoneBounds | MeshUpdateFlags.DontNotifyMeshUsers;
        private readonly Vert[] _v;
        private readonly int[] _idx;
        public int VertCount { get; private set; }
        public int IndexCount { get; private set; }
        /// <summary>Shapes refused because the budget was full (since the last Clear).</summary>
        public int Dropped { get; private set; }
        public readonly Mesh Mesh;
        /// <summary>Additive amount written into every vertex added while set (0 alpha blend, 255 fully additive).</summary>
        public byte Add;
        /// <summary>follow-camera-2: primitives outside the low camera's view or beyond ViewCull.FxDrawDistance are skipped
        /// (on for the combat and skill effect builders; off for ground paint stamps and gameplay markers).</summary>
        public bool ViewCulled;
        /// <summary>follow-camera-3: with ViewCulled, also fade sprites out near the lens and off the sight line to the
        /// player, and cap their size on screen (ViewCull.FxScale). On for air and solid effects; off for ground marks and
        /// telegraphs, which must stay readable under the player.</summary>
        public bool NearFade;

        public FxMeshBuilder(string name, int maxVerts, int maxIndices)
        {
            MaxVerts = maxVerts;
            MaxIndices = maxIndices;
            _v = new Vert[maxVerts];
            _idx = new int[maxIndices];
            Mesh = new Mesh { name = name };
            Mesh.MarkDynamic();
            Mesh.SetVertexBufferParams(maxVerts,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm8, 4));
            Mesh.SetIndexBufferParams(maxIndices, IndexFormat.UInt32);
            Mesh.SetVertexBufferData(_v, 0, 0, maxVerts, 0, Quiet);
            Mesh.SetIndexBufferData(_idx, 0, 0, maxIndices, Quiet);
            Mesh.subMeshCount = 1;
            Mesh.SetSubMesh(0, new SubMeshDescriptor(0, 0, MeshTopology.Triangles), Quiet);
            Mesh.bounds = new Bounds(Vector3.zero, new Vector3(10000f, 10000f, 10000f));
        }

        // follow-camera-4: one decision for a whole composed effect (a smoke column, a fireball). Every primitive inside
        // BeginGroup / EndGroup scales about the group's centre by one factor, so rims and fills keep their proportions,
        // and every vertex takes the group's alpha. Low views only (ViewCull.FxGroup); top-down: always 1 and 1.
        bool _grp;
        Vector3 _gc;
        float _gk = 1f, _ga = 1f;

        /// <summary>Opens a group tested at centre c with overall radius r, scaling about anchor (the effect's base, so a
        /// shrunk column stays on the ground). False = the whole group is not drawn (skip it; no EndGroup needed).
        /// look: FxLook.Flash caps the size, FxLook.Volume caps tighter and softens.</summary>
        public bool BeginGroup(Vector3 c, float r, CriticalMass.Runtime.Camera.FxLook look, Vector3 anchor)
        {
            _grp = false; _gk = 1f; _ga = 1f;
            if (!ViewCulled) return true;
            if (!CriticalMass.Runtime.Camera.ViewCull.FxGroup(c, r, look, out float k, out float a)) return false;
            _grp = true; _gc = anchor; _gk = k; _ga = a;
            return true;
        }

        public void EndGroup()
        {
            _grp = false; _gk = 1f; _ga = 1f;
        }

        /// <summary>Inside a group: moves c toward the group centre by the group factor (true = in a group).</summary>
        bool Grouped(ref Vector3 c)
        {
            if (!_grp) return false;
            c = _gc + (c - _gc) * _gk;
            return true;
        }

        /// <summary>Vertex i's colour (tests: soft edges fade to alpha 0).</summary>
        public Color32 ColorAt(int i) => _v[i].Col;
        public Vector3 PosAt(int i) => _v[i].Pos;

        public void Clear()
        {
            _grp = false; _gk = 1f; _ga = 1f;
            VertCount = 0;
            IndexCount = 0;
            Dropped = 0;
            Add = 0;
        }

        public bool Room(int verts, int indices)
        {
            if (VertCount + verts <= MaxVerts && IndexCount + indices <= MaxIndices) return true;
            Dropped++;
            return false;
        }

        public int V(Vector3 p, Color32 c)
        {
            if (_ga < 1f) c.a = (byte)(c.a * _ga);   // follow-camera-4: a softened group (smoke in the low views)
            _v[VertCount].Pos = p;
            _v[VertCount].Col = c;
            _v[VertCount].Ext = new Color32(Add, 0, 0, 0);
            return VertCount++;
        }

        public void T(int a, int b, int c)
        {
            _idx[IndexCount++] = a;
            _idx[IndexCount++] = b;
            _idx[IndexCount++] = c;
        }

        /// <summary>
        /// Copies this frame's vertices and indices into the fixed GPU buffers and draws only IndexCount indices
        /// (huge bounds: effects are never culled per shape). No buffer is (re)allocated.
        /// </summary>
        public void Upload()
        {
            if (VertCount > 0) Mesh.SetVertexBufferData(_v, 0, 0, VertCount, 0, Quiet);
            if (IndexCount > 0) Mesh.SetIndexBufferData(_idx, 0, 0, IndexCount, Quiet);
            Mesh.SetSubMesh(0, new SubMeshDescriptor(0, IndexCount, MeshTopology.Triangles), Quiet);
        }

        // ---- shapes (all flat; "right" and "up" span the shape's plane) ----

        /// <summary>A filled polygon (fan) of n points at radius r(k) given by radii[] (or r when radii is null).</summary>
        public void Blob(Vector3 c, Vector3 right, Vector3 up, float r, float[] radii, int n, float rot, Color32 col)
        {
            if (Grouped(ref c)) { r *= _gk; }
            else if (ViewCulled) { float fk = CriticalMass.Runtime.Camera.ViewCull.FxScale(c, r, NearFade); if (fk <= 0f) return; r *= fk; }
            if (!Room(n + 1, n * 3)) return;
            int centre = V(c, col);
            for (int k = 0; k < n; k++)
            {
                float a = rot + k * Mathf.PI * 2f / n;
                float rr = r * (radii != null ? radii[k % radii.Length] : 1f);
                V(c + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * rr, col);
            }
            for (int k = 0; k < n; k++) T(centre, centre + 1 + k, centre + 1 + (k + 1) % n);
        }

        /// <summary>b15 view polish (item 7): a soft round mote: a solid core to HealFx.MoteCore x r, then a falloff ring to
        /// alpha 0 at r (no hard quad edge). n segments.</summary>
        public void SoftMote(Vector3 c, Vector3 right, Vector3 up, float r, int n, Color32 col)
        {
            float core = r * CriticalMass.Runtime.View.Mechanics.HealFx.MoteCore;
            Blob(c, right, up, core, null, n, 0f, col);
            Ring(c, right, up, core, r, 0f, Mathf.PI * 2f, n, col, new Color32(col.r, col.g, col.b, 0));
        }

        /// <summary>A star with `points` spikes: outer radius r, inner radius r * inner.</summary>
        public void Star(Vector3 c, Vector3 right, Vector3 up, float r, float inner, int points, float rot, Color32 col)
        {
            if (Grouped(ref c)) { r *= _gk; }
            else if (ViewCulled) { float fk = CriticalMass.Runtime.Camera.ViewCull.FxScale(c, r, NearFade); if (fk <= 0f) return; r *= fk; }
            int n = points * 2;
            if (!Room(n + 1, n * 3)) return;
            int centre = V(c, col);
            for (int k = 0; k < n; k++)
            {
                float a = rot + k * Mathf.PI / points;
                float rr = (k & 1) == 0 ? r : r * inner;
                V(c + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * rr, col);
            }
            for (int k = 0; k < n; k++) T(centre, centre + 1 + k, centre + 1 + (k + 1) % n);
        }

        /// <summary>An annulus (or an arc of one) from radius r0 to r1, between angles a0 and a1, in `seg` segments.</summary>
        public void Ring(Vector3 c, Vector3 right, Vector3 up, float r0, float r1, float a0, float a1, int seg, Color32 col)
        {
            Ring(c, right, up, r0, r1, a0, a1, seg, col, col);
        }

        /// <summary>Annulus with an inner and an outer colour (alpha ramps for trails).</summary>
        public void Ring(Vector3 c, Vector3 right, Vector3 up, float r0, float r1, float a0, float a1, int seg, Color32 inner, Color32 outer)
        {
            if (Grouped(ref c)) { r0 *= _gk; r1 *= _gk; }
            else if (ViewCulled) { float fk = CriticalMass.Runtime.Camera.ViewCull.FxScale(c, r1, NearFade); if (fk <= 0f) return; r0 *= fk; r1 *= fk; }
            if (seg < 1 || r1 <= r0) return;
            if (!Room((seg + 1) * 2, seg * 6)) return;
            int start = VertCount;
            for (int k = 0; k <= seg; k++)
            {
                float a = Mathf.Lerp(a0, a1, (float)k / seg);
                Vector3 d = right * Mathf.Cos(a) + up * Mathf.Sin(a);
                V(c + d * r0, inner);
                V(c + d * r1, outer);
            }
            for (int k = 0; k < seg; k++)
            {
                int i0 = start + k * 2;
                T(i0, i0 + 1, i0 + 3);
                T(i0, i0 + 3, i0 + 2);
            }
        }

        /// <summary>A crescent (swing trail): the band's half-width tapers from 0 at a0 to `w` at a1 (the blade end).</summary>
        public void Crescent(Vector3 c, Vector3 right, Vector3 up, float r, float w, float a0, float a1, int seg, Color32 tail, Color32 head)
        {
            if (Grouped(ref c)) { r *= _gk; w *= _gk; }
            else if (ViewCulled) { float fk = CriticalMass.Runtime.Camera.ViewCull.FxScale(c, r + w, NearFade); if (fk <= 0f) return; r *= fk; w *= fk; }
            if (seg < 1) return;
            if (!Room((seg + 1) * 2, seg * 6)) return;
            int start = VertCount;
            for (int k = 0; k <= seg; k++)
            {
                float t = (float)k / seg;
                float a = Mathf.Lerp(a0, a1, t);
                float hw = w * Mathf.Sqrt(t);
                Vector3 d = right * Mathf.Cos(a) + up * Mathf.Sin(a);
                Color32 col = Color32.Lerp(tail, head, t);
                V(c + d * (r - hw), col);
                V(c + d * (r + hw), col);
            }
            for (int k = 0; k < seg; k++)
            {
                int i0 = start + k * 2;
                T(i0, i0 + 1, i0 + 3);
                T(i0, i0 + 3, i0 + 2);
            }
        }

        /// <summary>A quad from a centre, half extents along two axes.</summary>
        public void Quad(Vector3 c, Vector3 halfRight, Vector3 halfUp, Color32 bottom, Color32 top)
        {
            if (Grouped(ref c)) { halfRight *= _gk; halfUp *= _gk; }
            else if (ViewCulled) { float fk = CriticalMass.Runtime.Camera.ViewCull.FxScale(c, Mathf.Max(halfRight.magnitude, halfUp.magnitude), NearFade); if (fk <= 0f) return; halfRight *= fk; halfUp *= fk; }
            if (!Room(4, 6)) return;
            int s = V(c - halfRight - halfUp, bottom);
            V(c + halfRight - halfUp, bottom);
            V(c + halfRight + halfUp, top);
            V(c - halfRight + halfUp, top);
            T(s, s + 1, s + 2);
            T(s, s + 2, s + 3);
        }

        /// <summary>A three-cornered tooth: the middle of its foot, half its foot, and the way from there to its point.</summary>
        public void Tooth(Vector3 foot, Vector3 half, Vector3 point, Color32 low, Color32 tip)
        {
            Vector3 c = foot + point * 0.5f, up = point * 0.5f;
            if (Grouped(ref c)) { half *= _gk; up *= _gk; }
            else if (ViewCulled) { float fk = CriticalMass.Runtime.Camera.ViewCull.FxScale(c, Mathf.Max(half.magnitude, up.magnitude), NearFade); if (fk <= 0f) return; half *= fk; up *= fk; }
            if (!Room(3, 3)) return;
            int s = V(c - half - up, low);
            V(c + half - up, low);
            V(c + up, tip);
            T(s, s + 1, s + 2);
        }

        private static readonly int[] CubeFaces =
        {
            // +Y, -Y, +X, -X, +Z, -Z as corner indices (counter-clockwise seen from outside)
            // (Unity front faces wind clockwise: cross(b - a, c - a) is the outward normal for each quad below.)
            2, 3, 7, 6,   0, 1, 5, 4,   1, 2, 6, 5,   0, 4, 7, 3,   4, 5, 6, 7,   0, 3, 2, 1,
        };

        /// <summary>
        /// A toon cube chunk: an inverted, enlarged navy hull (the outline) then the fill with three flat tone steps baked
        /// per face (top light, sides mid, underside shadow). Needs a Cull Back material.
        /// </summary>
        public void Chunk(Vector3 c, Quaternion rot, Vector3 half, float outline, Color32 light, Color32 mid, Color32 dark, Color32 navy)
        {
            if (Grouped(ref c)) { half *= _gk; outline *= _gk; }
            else if (ViewCulled) { float fk = CriticalMass.Runtime.Camera.ViewCull.FxScale(c, half.magnitude + outline, NearFade); if (fk <= 0f) return; half *= fk; outline *= fk; }
            if (!Room(48, 72)) return;
            AddBox(c, rot, half + Vector3.one * outline, navy, navy, navy, true);
            AddBox(c, rot, half, light, mid, dark, false);
        }

        public const int SlabCorners = 5, SlabVerts = SlabCorners * 8, SlabIndices = SlabCorners * 24 - 24;
        private readonly Vector3[] _rim = new Vector3[SlabCorners], _foot = new Vector3[SlabCorners];

        private static float Uneven(uint seed, uint k)
        {
            uint h = seed * 2654435761u ^ (k + 1u) * 2246822519u;
            h ^= h >> 15;
            h *= 3266489917u;
            h ^= h >> 13;
            return (h & 0xFFFFFF) / 16777216f;
        }

        /// <summary>
        /// A flat broken piece: five uneven corners no farther than r from its middle, high half as thick, every upper corner chipped off a little differently and the
        /// foot a little smaller than the top. narrow squeezes it across (1 = a flake, 0.25 = a splinter). The underside is always the dark one; the line round it is
        /// the same shape inside out. 40 vertices, 32 triangles. Needs a Cull Back material.
        /// </summary>
        public void Slab(Vector3 c, Quaternion rot, float r, float narrow, float high, uint seed, float line, Color32 top, Color32 side, Color32 under, Color32 navy)
        {
            const int n = SlabCorners;
            if (Grouped(ref c)) { r *= _gk; high *= _gk; line *= _gk; }
            else if (ViewCulled) { float fk = CriticalMass.Runtime.Camera.ViewCull.FxScale(c, r + line, NearFade); if (fk <= 0f) return; r *= fk; high *= fk; line *= fk; }
            if (!Room(SlabVerts, SlabIndices)) return;
            for (int k = 0; k < n; k++)
            {
                float a = (k + 0.4f * Uneven(seed, (uint)k)) * Mathf.PI * 2f / n, w = r * (0.7f + 0.3f * Uneven(seed, (uint)k + 10)), foot = 0.8f + 0.2f * Uneven(seed, (uint)k + 20);
                float x = Mathf.Cos(a) * w, z = Mathf.Sin(a) * w * narrow;
                _rim[k] = new Vector3(x, high * (0.6f + 0.4f * Uneven(seed, (uint)k + 30)), z);
                _foot[k] = new Vector3(x * foot, -high, z * foot);
            }
            int o = VertCount;
            for (int k = 0; k < n; k++) V(c + rot * Wider(_rim[k], line), navy);
            for (int k = 0; k < n; k++) V(c + rot * Wider(_foot[k], line), navy);
            for (int k = 1; k < n - 1; k++) { T(o, o + k, o + k + 1); T(o + n, o + n + k + 1, o + n + k); }
            for (int k = 0; k < n; k++)
            {
                int j = (k + 1) % n;
                T(o + k, o + n + j, o + j);
                T(o + k, o + n + k, o + n + j);
            }
            // the light from above, as on every thrown piece (AddBox)
            float up = Lit(rot * Vector3.up);
            Color32 face = up > 0.4f ? top : up < -0.3f ? under : side, back = up < -0.4f ? side : under;
            o = VertCount;
            for (int k = 0; k < n; k++) V(c + rot * _rim[k], face);
            for (int k = 0; k < n; k++) V(c + rot * _foot[k], back);
            for (int k = 1; k < n - 1; k++) { T(o, o + k + 1, o + k); T(o + n, o + n + k, o + n + k + 1); }
            for (int k = 0; k < n; k++)
            {
                int j = (k + 1) % n;
                Vector3 mid = _rim[k] + _rim[j];
                Color32 col = Lit(rot * new Vector3(mid.x, 0f, mid.z).normalized) < -0.2f ? under : side;
                int s = V(c + rot * _rim[k], col);
                V(c + rot * _rim[j], col);
                V(c + rot * _foot[j], col);
                V(c + rot * _foot[k], col);
                T(s, s + 1, s + 2);
                T(s, s + 2, s + 3);
            }
        }

        private static float Lit(Vector3 n) => n.x * 0.35f + n.y * 0.80f - n.z * 0.45f;

        private static Vector3 Wider(Vector3 p, float line)
        {
            float d = Mathf.Sqrt(p.x * p.x + p.z * p.z), k = d > 1e-5f ? (d + line) / d : 1f;
            return new Vector3(p.x * k, p.y + (p.y > 0f ? line : -line), p.z * k);
        }

        /// <summary>
        /// A cartoon bone (gib): a shaft and two knuckle knobs, each an outlined toon box (144 vertices). `half` is the
        /// shaft half length along the rotated x axis, `thick` the shaft half thickness.
        /// </summary>
        public void Bone(Vector3 c, Quaternion rot, float half, float thick, float outline, Color32 light, Color32 mid, Color32 dark, Color32 navy)
        {
            if (Grouped(ref c)) { half *= _gk; thick *= _gk; outline *= _gk; }
            else if (ViewCulled) { float fk = CriticalMass.Runtime.Camera.ViewCull.FxScale(c, half + thick + outline, NearFade); if (fk <= 0f) return; half *= fk; thick *= fk; outline *= fk; }
            if (!Room(144, 216)) return;
            Vector3 ax = rot * Vector3.right;
            var shaft = new Vector3(half, thick, thick);
            var knob = new Vector3(thick * 1.25f, thick * 1.7f, thick * 1.7f);
            AddBox(c, rot, shaft + Vector3.one * outline, navy, navy, navy, true);
            AddBox(c + ax * half, rot, knob + Vector3.one * outline, navy, navy, navy, true);
            AddBox(c - ax * half, rot, knob + Vector3.one * outline, navy, navy, navy, true);
            AddBox(c, rot, shaft, light, mid, dark, false);
            AddBox(c + ax * half, rot, knob, light, mid, dark, false);
            AddBox(c - ax * half, rot, knob, light, mid, dark, false);
        }

        private static readonly Vector3[] FaceWay = { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        private readonly Vector3[] _corner = new Vector3[8];

        private void AddBox(Vector3 c, Quaternion rot, Vector3 h, Color32 top, Color32 side, Color32 bottom, bool inverted)
        {
            for (int i = 0; i < 8; i++)
            {
                var o = new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z);
                _corner[i] = c + rot * o;
            }
            // corner layout: bit0 x, bit1 y, bit2 z -> remap the face table (written for 0..7 = x-y-z cube order below)
            for (int f = 0; f < 6; f++)
            {
                // the light comes from above, whichever way the piece has turned: by its own top a tumbling one was one flat tone
                Vector3 n = rot * FaceWay[f];
                float lit = n.x * 0.35f + n.y * 0.80f - n.z * 0.45f;
                Color32 col = lit > 0.4f ? top : lit < -0.3f ? bottom : side;
                int s = VertCount;
                for (int k = 0; k < 4; k++) V(_corner[Remap[CubeFaces[f * 4 + k]]], col);
                if (inverted) { T(s, s + 2, s + 1); T(s, s + 3, s + 2); }
                else { T(s, s + 1, s + 2); T(s, s + 2, s + 3); }
            }
        }

        // Face table corner ids (0 = (-,-,-), 1 = (+,-,-), 2 = (+,+,-), 3 = (-,+,-), 4 = (-,-,+), 5 = (+,-,+), 6 = (+,+,+), 7 = (-,+,+))
        // mapped to the bit layout used by _corner.
        private static readonly int[] Remap = { 0, 1, 3, 2, 4, 5, 7, 6 };
    }
}
