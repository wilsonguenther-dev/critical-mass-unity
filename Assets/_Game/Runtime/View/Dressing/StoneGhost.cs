using System.Collections.Generic;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.View.Effects;
using UnityEngine;
using UnityEngine.Rendering;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// The third-person lens stays at its distance behind him, and the stone that then stands between the two is drawn see-through: all
    /// of it from its foot to its top in a strip as wide as he needs, fading out softly to both sides. No hole is cut and nothing is
    /// thinned out in dots. While a strip is open, only the parts of the scenery groups near it (StoneCells) are drawn in another way: as
    /// they are but without the strip, and, where the strip really cuts, after everything else, its depth (so only the nearest surface is
    /// drawn) and its colour, one light even stone, blended; no shadow, no lines. Everything else of the group is drawn as always.
    /// Beside the strip a cut stone shows its own stone inside: its line is a hull turned inside out, and the far side of that used to show
    /// as dark slabs, over the fighter too, whose "hidden" shape was then painted on him.
    /// The egg goes as one piece with its stand: a strip through its middle would show its inside. Its line and its glow stay.
    /// The shadow stays (the groups' casters are their own objects). Bodies, the ground and trees are never touched. View only.
    /// </summary>
    public static class StoneGhost
    {
        /// <summary>Strips: one to me, one to the enemy of a framed fight.</summary>
        public const int Most = 2;
        /// <summary>Half the strip's width that is fully see-through, the soft edge outside it, and how far behind the lens it begins (u).</summary>
        public const float Wide = 1.5f, Soft = 0.9f, Behind = 1.2f;
        /// <summary>The strip ends before him: from StopNear u it begins to show, from StopFar u on it is full.</summary>
        public const float StopNear = 0.2f, StopFar = 0.45f;
        /// <summary>The foot of a stone stays: solid up to FootLow u over the ground, see-through from FootHigh u.</summary>
        public const float FootLow = 0.2f, FootHigh = 0.5f;
        /// <summary>Round the lens itself all stone is gone within DiscFull u, softly to DiscSoft u, whenever some is that near: it never sees the inside of one.</summary>
        public const float DiscFull = 1.3f, DiscSoft = 2.2f;
        /// <summary>The disc reaches ahead to where the lens will be in AheadFor s, at most AheadMost u; AheadTau s smooths it.</summary>
        public const float AheadFor = 0.4f, AheadMost = 2.4f, AheadTau = 0.12f;
        /// <summary>In front of the body (LeftNear u of his middle, as the lens sees it) less is left, from LeftWide u on the whole of Left.</summary>
        public const float LeftHim = 0.1f, LeftNear = 0.7f, LeftWide = 1.6f;
        /// <summary>Beside the strip (and the disc) no stone is in the dark up to NearWide u from the line: what one looks into is no black hole.</summary>
        public const float NearWide = 4f;
        /// <summary>As far beside the line stone is drawn with its insides: through the cut one looks across a whole tower, whose far stones would else
        /// show the dark hull of their lines.</summary>
        public const float InsideWide = 8f;
        /// <summary>The egg's stand: within EggFull u of its middle it goes with the egg, from EggSoft u on by itself. EggRound: how wide the egg is.</summary>
        public const float EggFull = 1.1f, EggSoft = 1.5f, EggRound = 0.85f;
        /// <summary>What is left of the stone, how fast it comes and goes (share a second), and how long it stays when nothing hides him any more (s).</summary>
        public const float Left = 0.22f, Rate = 5f, Hold = 0.4f;
        /// <summary>After everything see-through that has a place of its own (rings, trails, water), so nothing behind the stone is lost.</summary>
        public const int Queue = 3900;

        /// <summary>On the two lowest pictures stone is cut away where it would be at least this see-through and nothing is drawn a second time.</summary>
        public const float PlainFrom = 0.5f;
        public static bool PlainAt(int level) => level <= FramePolicy.LevelLow;
        public static bool Plain => _plainForTests ?? PlainAt(QualitySettings.GetQualityLevel());
        static bool? _plainForTests;
        public static void SetPlainForTests(bool? on) => _plainForTests = on;

        static readonly int PlainId = Shader.PropertyToID("_CMGhostPlain");
        static readonly int AId = Shader.PropertyToID("_CMGhostA"), BId = Shader.PropertyToID("_CMGhostB"), ModeId = Shader.PropertyToID("_Ghost"),
            SrcId = Shader.PropertyToID("_GhostSrc"), DstId = Shader.PropertyToID("_GhostDst"), CullId = Shader.PropertyToID("_HullCull"), InsideId = Shader.PropertyToID("_GhostCull"), TeamId = Shader.PropertyToID("_TeamCloth"), MaskId = Shader.PropertyToID("_HullMask"), EggId = Shader.PropertyToID("_CMGhostEgg");

        static readonly Dictionary<Material, Material[]> Sets = new Dictionary<Material, Material[]>(), EggSets = new Dictionary<Material, Material[]>();
        static readonly Dictionary<Material, Material> Ones = new Dictionary<Material, Material>(), Depths = new Dictionary<Material, Material>();
        sealed class Clothes { public Material[] Own, Now; public Material First; public StoneCells Cells; public Mesh Mesh; public bool Egg; }
        static readonly Dictionary<Renderer, Clothes> Worn = new Dictionary<Renderer, Clothes>();
        static readonly List<Renderer> Near = new List<Renderer>(), Done = new List<Renderer>(), EggParts = new List<Renderer>();
        static readonly Vector4[] A = new Vector4[Most], B = new Vector4[Most];
        static readonly float[] Amount = new float[Most], Held = new float[Most];
        static float _egg;
        static bool _on, _disc, _seen, _plain;
        static Vector3 _lens;
        static Vector2 _ahead;

        /// <summary>How see-through the stone before body i is now (0..1; tests, pictures).</summary>
        public static float AmountOf(int i) => Amount[i];
        /// <summary>How see-through the egg and its stand are now (0..1).</summary>
        public static float EggAmount => _egg;
        /// <summary>Scenery groups drawn with a strip now; how many of their parts were drawn a second time in the last frame, and the triangles of those.</summary>
        public static int Groups => Worn.Count;
        public static int Parts { get; private set; }
        public static int Triangles { get; private set; }
        /// <summary>The first material it has when nothing is see-through.</summary>
        public static Material OwnOf(Renderer r) => Worn.TryGetValue(r, out Clothes c) && r.sharedMaterial == c.First ? c.Own[0] : r.sharedMaterial;
        public static bool Wears(Renderer r) => r != null && Worn.ContainsKey(r);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Fresh() { Sets.Clear(); EggSets.Clear(); Ones.Clear(); Depths.Clear(); Worn.Clear(); _on = _seen = false; _egg = 0f; for (int i = 0; i < Most; i++) Amount[i] = Held[i] = 0f; }

        // ------------------------------------------------------------------------------------------------ pure

        /// <summary>How see-through a point of stone is (0..1): side u beside the line from the lens to him, before u before him along it, behind u behind the
        /// lens, over u above the ground. CMGhostShare in CMFadeVolumes.hlsl is the same.</summary>
        public static float Share(float side, float before, float behind, float over, float amount)
        {
            if (behind > Behind) return 0f;
            return amount * (1f - Step(Wide, Wide + Soft, Mathf.Abs(side))) * Step(StopNear, StopFar, before) * Step(FootLow, FootHigh, over);
        }

        /// <summary>How far a point (x, z from the lens) is from the way the lens goes in the next moment (ax, az).</summary>
        public static float OffWay(float x, float z, float ax, float az)
        {
            float t = Mathf.Clamp01((x * ax + z * az) / Mathf.Max(ax * ax + az * az, 1e-4f));
            x -= ax * t;
            z -= az * t;
            return Mathf.Sqrt(x * x + z * z);
        }

        /// <summary>The soft disc round the lens: dist u from its way (OffWay) on the ground plan.</summary>
        public static float Disc(float dist, float over) => (1f - Step(DiscFull, DiscSoft, dist)) * Step(FootLow, FootHigh, over);

        /// <summary>What is left of a stone where it is wholly see-through: beside u from the body's middle as the lens sees it, far u from the lens, high u over his feet.</summary>
        public static float LeftAt(float beside, float far, float high) => Mathf.Lerp(LeftHim, Left, Step(LeftNear, LeftWide, beside)) * Step(1f, 2.5f, far) * (1f - Step(2.8f, 4.2f, high));

        /// <summary>How far the egg at (x, z) goes: the strip's (and the disc's) share at its middle, for all of it at once. a, b: as sent to the shaders.</summary>
        public static float EggShare(float x, float z, Vector4[] a, Vector4[] b)
        {
            float most = b[0].z > 0f ? b[0].z * Disc(Mathf.Max(0f, OffWay(x - a[0].x, z - a[0].y, b[1].z, b[1].w) - EggRound), 1f) : 0f;
            for (int i = 0; i < Most; i++)
            {
                if (b[i].x <= 0f) continue;
                Along(a[i], x, z, out float along, out float side, out float far);
                most = Mathf.Max(most, Share(side, far - along, -along, 1f, b[i].x));
            }
            return most;
        }

        static void Along(Vector4 a, float x, float z, out float along, out float side, out float far)
        {
            float sx = a.z - a.x, sz = a.w - a.y;
            far = Mathf.Max(Mathf.Sqrt(sx * sx + sz * sz), 1e-3f);
            sx /= far;
            sz /= far;
            x -= a.x;
            z -= a.y;
            along = x * sx + z * sz;
            side = Mathf.Abs(x * sz - z * sx);
        }

        /// <summary>Does a strip, the disc or the egg's stand reach into this box on the ground plan? wide: how far beside the line (beyond NearWide also as
        /// much further behind the lens and past him). Never no where one does.</summary>
        public static bool Reaches(float x0, float z0, float x1, float z1, float wide, Vector4[] a, Vector4[] b, Vector4 egg)
        {
            float more = Mathf.Max(0f, wide - NearWide), mx = 0.5f * (x0 + x1), mz = 0.5f * (z0 + z1), hx = 0.5f * (x1 - x0), hz = 0.5f * (z1 - z0);
            if (b[0].z > 0f)
            {
                float r = DiscSoft + wide - (Wide + Soft), gx = 0.5f * b[1].z, gz = 0.5f * b[1].w;   // the box of the disc's way
                if (Mathf.Abs(mx - a[0].x - gx) <= hx + r + Mathf.Abs(gx) && Mathf.Abs(mz - a[0].y - gz) <= hz + r + Mathf.Abs(gz)) return true;
            }
            for (int i = 0; i < Most; i++)
            {
                if (b[i].x <= 0f) continue;
                Along(a[i], mx, mz, out float along, out float side, out float far);
                float sx = (a[i].z - a[i].x) / far, sz = (a[i].w - a[i].y) / far;
                if (side > wide + hx * Mathf.Abs(sz) + hz * Mathf.Abs(sx)) continue;
                float half = hx * Mathf.Abs(sx) + hz * Mathf.Abs(sz);
                if (along + half < -Behind - more || along - half > far + more) continue;
                float ex = (0.5f * (far + Behind) + more) * Mathf.Abs(sx) + Mathf.Abs(sz) * wide, ez = (0.5f * (far + Behind) + more) * Mathf.Abs(sz) + Mathf.Abs(sx) * wide;   // the strip's own box
                float cx = a[i].x + sx * 0.5f * (far - Behind), cz = a[i].y + sz * 0.5f * (far - Behind);
                if (Mathf.Abs(mx - cx) <= hx + ex && Mathf.Abs(mz - cz) <= hz + ez) return true;
            }
            if (egg.z <= 0f) return false;
            float dx = Mathf.Max(0f, Mathf.Abs(mx - egg.x) - hx), dz = Mathf.Max(0f, Mathf.Abs(mz - egg.y) - hz);
            return dx * dx + dz * dz <= EggSoft * EggSoft;
        }

        static float Step(float a, float b, float v) { float t = Mathf.Clamp01((v - a) / (b - a)); return t * t * (3f - 2f * t); }

        /// <summary>The next amount: comes at Rate, stays Hold s after the last frame it was needed, goes at Rate.</summary>
        public static float Ease(float amount, ref float held, bool hidden, float dt, bool still)
        {
            held = hidden ? Hold : Mathf.Max(0f, held - dt);
            return still ? held > 0f ? 1f : 0f : Mathf.MoveTowards(amount, held > 0f ? 1f : 0f, Rate * dt);
        }

        // ------------------------------------------------------------------------------------------------ the picture

        /// <summary>Once a frame, first: where the lens is; what comes back is how far it goes in the next moment (world x, z).</summary>
        public static Vector2 Ahead(Vector3 lens, float dt)
        {
            Vector2 go = new Vector2(lens.x - _lens.x, lens.z - _lens.z);
            bool cut = !_seen || go.sqrMagnitude > 4f;   // the first frame, or another place altogether
            _lens = lens;
            _seen = true;
            if (cut) _ahead = Vector2.zero;
            else if (dt > 0f) _ahead = Vector2.Lerp(_ahead, Vector2.ClampMagnitude(go * (AheadFor / dt), AheadMost), 1f - Mathf.Exp(-dt / AheadTau));
            return _ahead;
        }

        /// <summary>Once a frame from the third-person view: body i at feet (world), hidden behind stone or not.</summary>
        public static void Want(int i, Vector3 lens, Vector3 feet, bool hidden, bool stoneAtLens, float dt)
        {
            if (i == 0) _disc = stoneAtLens;
            Amount[i] = Ease(Amount[i], ref Held[i], hidden, dt, FeelGate.ReduceMotion);
            A[i] = new Vector4(lens.x, lens.z, feet.x, feet.z);
            B[i] = new Vector4(Amount[i], feet.y, i == 0 ? _disc ? 1f : 0f : _ahead.x, i == 0 ? 0f : _ahead.y);
        }

        static bool Reaches(Bounds b, float wide) => Reaches(b.min.x, b.min.z, b.max.x, b.max.z, wide, A, B, _eggAt);

        static Vector4 _eggAt;

        /// <summary>Once a frame, last. eggThere: the egg stands on its stand (it has not hatched).</summary>
        public static void Draw(WorldView view, bool eggThere, float dt)
        {
            bool any = _disc;
            for (int i = 0; i < Most; i++) any |= Amount[i] > 0f;
            Parts = Triangles = 0;
            if (!any || view == null) { Off(); return; }
            _on = true;
            EggParts.Clear();
            bool egg = view.ShownEgg(EggParts, out Vector3 at);
            float want = egg && eggThere ? EggShare(at.x, at.z, A, B) : 0f;
            _egg = FeelGate.ReduceMotion ? want : Mathf.MoveTowards(_egg, want, Rate * dt);
            _eggAt = new Vector4(at.x, at.z, _egg, egg && (eggThere || _egg > 0f) ? 1f : 0f);
            Shader.SetGlobalVectorArray(AId, A);
            Shader.SetGlobalVectorArray(BId, B);
            Shader.SetGlobalVector(EggId, _eggAt);
            _plain = Plain;
            Shader.SetGlobalFloat(PlainId, _plain ? PlainFrom : 0f);
            Near.Clear();
            var box = new Bounds(new Vector3(_lens.x, 4f, _lens.z), new Vector3(2f * InsideWide, 24f, 2f * InsideWide));
            for (int i = 0; i < Most; i++) if (Amount[i] > 0f) box.Encapsulate(new Bounds(new Vector3(A[i].z, 4f, A[i].w), new Vector3(2f * InsideWide, 24f, 2f * InsideWide)));
            box.Encapsulate(new Vector3(_lens.x + _ahead.x, 4f, _lens.z + _ahead.y));
            view.ShownScenery(box, Near);
            for (int i = Near.Count - 1; i >= 0; i--) if (!Reaches(Near[i].bounds, InsideWide)) Near.RemoveAt(i);
            if (_egg <= 0f) EggParts.Clear();
            Done.Clear();
            foreach (KeyValuePair<Renderer, Clothes> w in Worn) if (!Near.Contains(w.Key) && !EggParts.Contains(w.Key)) Done.Add(w.Key);
            for (int i = 0; i < Done.Count; i++) Undress(Done[i]);
            for (int i = 0; i < EggParts.Count; i++) Dress(EggParts[i], null, true);
            for (int i = 0; i < Near.Count; i++)
            {
                view.CellsOf(Near[i], out StoneCells cells);
                Dress(Near[i], cells, false);
                if (!Worn.TryGetValue(Near[i], out Clothes c)) continue;
                if (c.Own.Length == 1 && c.Own[0].HasProperty(TeamId) && c.Own[0].GetColor(TeamId) != Sets[c.Own[0]][0].GetColor(TeamId)) SetOf(c.Own[0]);   // the hill changed hands meanwhile
                if (c.Cells != null) Cells(Near[i], c);
                else if (c.Own.Length > 1) DrawDepth(Near[i], c.Own);
            }
        }

        static readonly List<Material> Next = new List<Material>();

        /// <summary>A big group: what is out of reach as always; what is near without the strip; what the strip cuts a second time.</summary>
        static void Cells(Renderer r, Clothes c)
        {
            Material[] s = Sets[c.Own[0]];
            Next.Clear();
            for (int i = 0; i < c.Now.Length; i++) Next.Add(s[3]);
            Matrix4x4 where = r.localToWorldMatrix;
            for (int i = 0; i < c.Cells.All.Count;)
            {
                StoneCells.Range q = c.Cells.All[i];
                if (!Reaches(q.Box, InsideWide))
                {
                    for (int k = i; k < q.Next; k++) if (c.Cells.All[k].Part > 0) Next[c.Cells.All[k].Part] = c.Own[0];
                }
                else if (!q.IsLeaf(i)) { i++; continue; }
                else
                {
                    Next[q.Part] = s[0];
                    if (!_plain && Reaches(q.Box, Wide + Soft))
                    {
                        for (int k = 1; k < 3; k++)
                            Graphics.RenderMesh(new RenderParams(s[k]) { layer = r.gameObject.layer, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = k == 2 }, c.Mesh, q.Part, where);
                        Parts++;
                        Triangles += q.Count / 3;
                    }
                }
                i = q.Next;
            }
            bool other = false;
            for (int i = 0; i < c.Now.Length; i++)
            {
                other |= !ReferenceEquals(c.Now[i], Next[i]);
                c.Now[i] = Next[i];
            }
            if (other) r.sharedMaterials = c.Now;
        }

        /// <summary>Everything as it was.</summary>
        public static void Off()
        {
            _seen = false;
            if (!_on) return;
            _on = _disc = false;
            _egg = 0f;
            Done.Clear();
            Done.AddRange(Worn.Keys);
            for (int i = 0; i < Done.Count; i++) Undress(Done[i]);
            for (int i = 0; i < Most; i++) { Amount[i] = Held[i] = 0f; B[i] = Vector4.zero; }
            Shader.SetGlobalVectorArray(BId, B);
            Shader.SetGlobalVector(EggId, _eggAt = Vector4.zero);
        }

        static void Dress(Renderer r, StoneCells cells, bool egg)
        {
            if (Worn.TryGetValue(r, out Clothes c) && r.sharedMaterial == c.First) return;   // a wall that breaks meanwhile gets new ones of its own
            Material[] own = r.sharedMaterials;
            for (int i = 0; i < own.Length; i++) if (own[i] == null || !own[i].HasProperty(ModeId)) return;
            if (own.Length == 0) return;
            c = new Clothes { Own = own, Egg = egg };
            if (egg) c.Now = EggSetOf(own);
            else if (own.Length > 1)
            {
                c.Now = new Material[own.Length];
                for (int i = 0; i < own.Length; i++) c.Now[i] = OneOf(own[i]);
            }
            else
            {
                Material[] s = SetOf(own[0]);
                if (cells != null && r.TryGetComponent(out MeshFilter f) && f.sharedMesh != null && f.sharedMesh.subMeshCount == cells.Parts)
                {
                    c.Cells = cells;
                    c.Mesh = f.sharedMesh;
                    c.Now = new Material[cells.Parts];
                    for (int i = 0; i < c.Now.Length; i++) c.Now[i] = s[3];
                }
                else c.Now = _plain ? new[] { s[0] } : new[] { s[0], s[1], s[2] };
            }
            r.sharedMaterials = c.Now;
            c.First = c.Now[0];
            Worn[r] = c;
        }

        static void Undress(Renderer r)
        {
            if (r != null && Worn.TryGetValue(r, out Clothes c) && r.sharedMaterial == c.First) r.sharedMaterials = c.Own;
            Worn.Remove(r);
        }

        /// <summary>The egg: its depth, then all of it blended, in its own colours, with its line; its shadow stays.</summary>
        static Material[] EggSetOf(Material[] own)
        {
            if (!EggSets.TryGetValue(own[0], out Material[] s) || s[0] == null || s.Length != own.Length + 1)
            {
                EggSets[own[0]] = s = new Material[own.Length + 1];
                for (int i = 0; i < s.Length; i++) s[i] = new Material(own[Mathf.Max(0, i - 1)]);
            }
            else for (int i = 0; i < s.Length; i++) s[i].CopyPropertiesFromMaterial(own[Mathf.Max(0, i - 1)]);
            for (int i = 1; i < s.Length; i++) { Blended(s[i], 4f); NoOtherPasses(s[i]); }
            DepthOnly(s[0]);
            NoOtherPasses(s[0]);
            if (own.Length == 1) return new[] { s[0], s[1] };
            var many = new Material[own.Length];   // more than one kind of matter: there is no room for the depth
            for (int i = 0; i < many.Length; i++) many[i] = s[i + 1];
            return many;
        }

        /// <summary>For a group of one material: itself without the strip, the strip's depth, the strip's colour, nothing at all. Made once, then brought up to date (the
        /// hill's colours change with its holder).</summary>
        static Material[] SetOf(Material own)
        {
            if (!Sets.TryGetValue(own, out Material[] s) || s[0] == null) Sets[own] = s = new[] { new Material(own), StoneDepth(own), new Material(own), new Material(own) };
            else for (int i = 0; i < 4; i++) if (i != 1) s[i].CopyPropertiesFromMaterial(own);
            s[0].SetFloat(ModeId, 1f);
            s[0].SetFloat(InsideId, (float)CullMode.Off);
            Blended(s[2], 2f);
            s[2].SetShaderPassEnabled("SRPDefaultUnlit", false);
            NoOtherPasses(s[2]);
            NoOtherPasses(s[3]);
            s[3].SetShaderPassEnabled("UniversalForward", false);
            s[3].SetShaderPassEnabled("SRPDefaultUnlit", false);
            return s;
        }

        static Shader _depthShader;

        /// <summary>The strip's depth: the whole of the near stone without asking where the strip is (CMStoneDepth.shader). Outside the strip the same
        /// stone is already there, so nothing changes, and a pass that throws nothing away costs next to nothing.</summary>
        static Material StoneDepth(Material own)
        {
            if (_depthShader == null) _depthShader = Resources.Load<Shader>("CMStoneDepth");
            if (_depthShader != null) return new Material(_depthShader) { name = own.name + " (depth)", renderQueue = Queue };
            var m = new Material(own);
            DepthOnly(m);
            NoOtherPasses(m);
            return m;
        }

        /// <summary>For a piece of several materials (a wall that can be broken): whole and see-through in one.</summary>
        static Material OneOf(Material own)
        {
            if (!Ones.TryGetValue(own, out Material m) || m == null) Ones[own] = m = new Material(own);
            else m.CopyPropertiesFromMaterial(own);
            Blended(m, 3f);
            m.SetFloat(InsideId, (float)CullMode.Off);
            NoOtherPasses(m);
            return m;
        }

        internal static void DepthOnly(Material m)
        {
            m.SetFloat(ModeId, 2f);
            m.SetFloat(CullId, (float)CullMode.Back);
            m.SetFloat(MaskId, 0f);
            m.renderQueue = Queue;
            m.SetShaderPassEnabled("UniversalForward", false);
            m.SetShaderPassEnabled("SRPDefaultUnlit", true);   // the scenery has no lines on the lowest pictures
        }

        /// <summary>A piece of several materials has no room for a second set: its depth is drawn beside it, so that it too shows only its nearest surface.</summary>
        static void DrawDepth(Renderer r, Material[] own)
        {
            if (!r.TryGetComponent(out MeshFilter f) || f.sharedMesh == null) return;
            for (int i = 0; i < own.Length && i < f.sharedMesh.subMeshCount; i++)
            {
                if (!Depths.TryGetValue(own[i], out Material m) || m == null)
                {
                    Depths[own[i]] = m = new Material(own[i]);
                    DepthOnly(m);
                    NoOtherPasses(m);
                }
                var how = new RenderParams(m) { layer = r.gameObject.layer, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
                Graphics.RenderMesh(how, f.sharedMesh, i, r.localToWorldMatrix);
            }
        }

        internal static void Blended(Material m, float mode)
        {
            m.SetFloat(ModeId, mode);
            m.SetFloat(SrcId, (float)BlendMode.SrcAlpha);
            m.SetFloat(DstId, (float)BlendMode.OneMinusSrcAlpha);
            m.renderQueue = Queue + 1;
        }

        internal static void NoOtherPasses(Material m)
        {
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("DepthNormals", false);
            m.SetShaderPassEnabled("ShadowCaster", m.GetFloat(ModeId) > 2.5f);
        }
    }
}
