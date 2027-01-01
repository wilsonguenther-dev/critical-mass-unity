using System.Collections.Generic;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.View.Effects;
using UnityEngine;
using UnityEngine.Rendering;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// The third-person lens stays at its distance behind him, and the stone that then stands between the two is drawn see-through: all
    /// of it from its foot to its top in a strip as wide as he needs, fading out softly to both sides. No hole is cut and nothing is
    /// thinned out in dots. While a strip is open, the scenery groups it crosses get three materials for one: their own without the strip,
    /// then, after everything else, the strip's depth (so only its nearest surface is drawn) and its colour, one light even stone, blended.
    /// Beside the strip a cut stone shows plain stone inside: its line is a hull turned inside out, and the far side of that used to show
    /// as dark slabs, over the fighter too, whose "hidden" shape was then painted on him.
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
        /// <summary>What is left of the stone, how fast it comes and goes (share a second), and how long it stays when nothing hides him any more (s).</summary>
        public const float Left = 0.22f, Rate = 5f, Hold = 0.4f;
        /// <summary>After everything see-through that has a place of its own (rings, trails, water), so nothing behind the stone is lost.</summary>
        public const int Queue = 3900;

        static readonly int AId = Shader.PropertyToID("_CMGhostA"), BId = Shader.PropertyToID("_CMGhostB"), ModeId = Shader.PropertyToID("_Ghost"),
            SrcId = Shader.PropertyToID("_GhostSrc"), DstId = Shader.PropertyToID("_GhostDst"), CullId = Shader.PropertyToID("_HullCull"), InsideId = Shader.PropertyToID("_GhostCull"), TeamId = Shader.PropertyToID("_TeamCloth"), MaskId = Shader.PropertyToID("_HullMask");

        static readonly Dictionary<Material, Material[]> Sets = new Dictionary<Material, Material[]>();
        static readonly Dictionary<Material, Material> Ones = new Dictionary<Material, Material>(), Depths = new Dictionary<Material, Material>();
        struct Clothes { public Material[] Own; public Material First; }
        static readonly Dictionary<MeshRenderer, Clothes> Worn = new Dictionary<MeshRenderer, Clothes>();
        static readonly List<MeshRenderer> Near = new List<MeshRenderer>(), Done = new List<MeshRenderer>();
        static readonly Vector4[] A = new Vector4[Most], B = new Vector4[Most];
        static readonly float[] Amount = new float[Most], Held = new float[Most];
        static bool _on, _disc, _seen;
        static Vector3 _lens;
        static Vector2 _ahead;

        /// <summary>How see-through the stone before body i is now (0..1; tests, pictures).</summary>
        public static float AmountOf(int i) => Amount[i];
        /// <summary>Scenery groups drawn with a strip now.</summary>
        public static int Groups => Worn.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Fresh() { Sets.Clear(); Ones.Clear(); Depths.Clear(); Worn.Clear(); _on = _seen = false; for (int i = 0; i < Most; i++) Amount[i] = Held[i] = 0f; }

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

        public static void Draw(WorldView view)
        {
            bool any = _disc;
            for (int i = 0; i < Most; i++) any |= Amount[i] > 0f;
            if (!any || view == null) { Off(); return; }
            _on = true;
            Shader.SetGlobalVectorArray(AId, A);
            Shader.SetGlobalVectorArray(BId, B);
            Near.Clear();
            for (int i = 0; i < Most; i++)
            {
                if (Amount[i] <= 0f && !(i == 0 && _disc)) continue;
                var box = new Bounds(new Vector3(A[i].x, 4f, A[i].y), new Vector3(2f * Behind, 24f, 2f * Behind));
                if (i == 0) box.Encapsulate(new Vector3(A[0].x + _ahead.x, 4f, A[0].y + _ahead.y));
                if (Amount[i] > 0f) box.Encapsulate(new Vector3(A[i].z, 4f, A[i].w));
                box.Expand(2f * (Wide + Soft));
                view.ShownScenery(box, Near);
            }
            Done.Clear();
            foreach (KeyValuePair<MeshRenderer, Clothes> w in Worn) if (!Near.Contains(w.Key)) Done.Add(w.Key);
            for (int i = 0; i < Done.Count; i++) Undress(Done[i]);
            for (int i = 0; i < Near.Count; i++)
            {
                Dress(Near[i]);
                if (!Worn.TryGetValue(Near[i], out Clothes c)) continue;
                if (c.Own.Length > 1) DrawDepth(Near[i], c.Own);
                else if (c.Own[0].HasProperty(TeamId) && c.Own[0].GetColor(TeamId) != c.First.GetColor(TeamId)) SetOf(c.Own[0]);   // the hill changed hands meanwhile
            }
        }

        /// <summary>Everything as it was.</summary>
        public static void Off()
        {
            _seen = false;
            if (!_on) return;
            _on = _disc = false;
            Done.Clear();
            Done.AddRange(Worn.Keys);
            for (int i = 0; i < Done.Count; i++) Undress(Done[i]);
            for (int i = 0; i < Most; i++) { Amount[i] = Held[i] = 0f; B[i] = Vector4.zero; }
            Shader.SetGlobalVectorArray(BId, B);
        }

        static void Dress(MeshRenderer r)
        {
            if (Worn.TryGetValue(r, out Clothes c) && r.sharedMaterial == c.First) return;   // a wall that breaks meanwhile gets new ones of its own
            Material[] own = r.sharedMaterials;
            for (int i = 0; i < own.Length; i++) if (own[i] == null || !own[i].HasProperty(ModeId)) return;
            if (own.Length == 0) return;
            Material[] now = own.Length == 1 ? SetOf(own[0]) : new Material[own.Length];
            if (own.Length > 1) for (int i = 0; i < own.Length; i++) now[i] = OneOf(own[i]);
            r.sharedMaterials = now;
            Worn[r] = new Clothes { Own = own, First = now[0] };
        }

        static void Undress(MeshRenderer r)
        {
            if (r != null && Worn.TryGetValue(r, out Clothes c) && r.sharedMaterial == c.First) r.sharedMaterials = c.Own;
            Worn.Remove(r);
        }

        /// <summary>For a group of one material: itself without the strip, the strip's depth, the strip's colour. Made once, then brought up to date (the
        /// hill's colours change with its holder).</summary>
        static Material[] SetOf(Material own)
        {
            if (!Sets.TryGetValue(own, out Material[] s) || s[0] == null) Sets[own] = s = new[] { new Material(own), new Material(own), new Material(own) };
            else for (int i = 0; i < 3; i++) s[i].CopyPropertiesFromMaterial(own);
            s[0].SetFloat(ModeId, 1f);
            s[0].SetFloat(InsideId, (float)CullMode.Off);
            DepthOnly(s[1]);
            Blended(s[2], 2f);
            s[2].SetShaderPassEnabled("SRPDefaultUnlit", false);
            NoOtherPasses(s[1]);
            NoOtherPasses(s[2]);
            return s;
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

        static void DepthOnly(Material m)
        {
            m.SetFloat(ModeId, 2f);
            m.SetFloat(CullId, (float)CullMode.Back);
            m.SetFloat(MaskId, 0f);
            m.renderQueue = Queue;
            m.SetShaderPassEnabled("UniversalForward", false);
        }

        /// <summary>A piece of several materials has no room for a second set: its depth is drawn beside it, so that it too shows only its nearest surface.</summary>
        static void DrawDepth(MeshRenderer r, Material[] own)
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

        static void Blended(Material m, float mode)
        {
            m.SetFloat(ModeId, mode);
            m.SetFloat(SrcId, (float)BlendMode.SrcAlpha);
            m.SetFloat(DstId, (float)BlendMode.OneMinusSrcAlpha);
            m.renderQueue = Queue + 1;
        }

        static void NoOtherPasses(Material m)
        {
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("DepthNormals", false);
            m.SetShaderPassEnabled("ShadowCaster", m.GetFloat(ModeId) > 2.5f);
        }
    }
}
