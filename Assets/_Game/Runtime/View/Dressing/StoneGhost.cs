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
    /// thinned out in dots. While a strip is open, the scenery groups it crosses get three materials for one: their own without the
    /// strip, then, after everything else, its depth (so no stone behind shows through the front one) and its colour, blended. The
    /// shadow stays (the groups' casters are their own objects). Bodies, the ground and trees are never touched. View only.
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
        public const float FootLow = 0.3f, FootHigh = 0.8f;
        /// <summary>What is left of the stone's own colour, how fast it comes and goes (share a second), and how long it stays when nothing hides him any more (s).</summary>
        public const float Left = 0.22f, Rate = 5f, Hold = 0.4f;
        /// <summary>After everything see-through that has a place of its own (rings, trails, water), so nothing behind the stone is lost.</summary>
        public const int Queue = 3900;

        static readonly int AId = Shader.PropertyToID("_CMGhostA"), BId = Shader.PropertyToID("_CMGhostB"), ModeId = Shader.PropertyToID("_Ghost"),
            SrcId = Shader.PropertyToID("_GhostSrc"), DstId = Shader.PropertyToID("_GhostDst"), CullId = Shader.PropertyToID("_HullCull"), MaskId = Shader.PropertyToID("_HullMask");

        static readonly Dictionary<Material, Material[]> Sets = new Dictionary<Material, Material[]>();
        static readonly Dictionary<Material, Material> Ones = new Dictionary<Material, Material>();
        struct Clothes { public Material[] Own; public Material First; }
        static readonly Dictionary<MeshRenderer, Clothes> Worn = new Dictionary<MeshRenderer, Clothes>();
        static readonly List<MeshRenderer> Near = new List<MeshRenderer>(), Done = new List<MeshRenderer>();
        static readonly Vector4[] A = new Vector4[Most], B = new Vector4[Most];
        static readonly float[] Amount = new float[Most], Held = new float[Most];
        static bool _on;

        /// <summary>How see-through the stone before body i is now (0..1; tests, pictures).</summary>
        public static float AmountOf(int i) => Amount[i];
        /// <summary>Scenery groups drawn with a strip now.</summary>
        public static int Groups => Worn.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Fresh() { Sets.Clear(); Ones.Clear(); Worn.Clear(); _on = false; for (int i = 0; i < Most; i++) Amount[i] = Held[i] = 0f; }

        // ------------------------------------------------------------------------------------------------ pure

        /// <summary>How see-through a point of stone is (0..1): side u beside the line from the lens to him, before u before him along it, behind u behind the
        /// lens, over u above the ground. CMGhostShare in CMFadeVolumes.hlsl is the same.</summary>
        public static float Share(float side, float before, float behind, float over, float amount)
        {
            if (behind > Behind) return 0f;
            return amount * (1f - Step(Wide, Wide + Soft, Mathf.Abs(side))) * Step(StopNear, StopFar, before) * Step(FootLow, FootHigh, over);
        }

        static float Step(float a, float b, float v) { float t = Mathf.Clamp01((v - a) / (b - a)); return t * t * (3f - 2f * t); }

        /// <summary>The next amount: comes at Rate, stays Hold s after the last frame it was needed, goes at Rate.</summary>
        public static float Ease(float amount, ref float held, bool hidden, float dt, bool still)
        {
            held = hidden ? Hold : Mathf.Max(0f, held - dt);
            return still ? held > 0f ? 1f : 0f : Mathf.MoveTowards(amount, held > 0f ? 1f : 0f, Rate * dt);
        }

        // ------------------------------------------------------------------------------------------------ the picture

        /// <summary>Once a frame from the third-person view: body i at feet (world), hidden behind stone or not.</summary>
        public static void Want(int i, Vector3 lens, Vector3 feet, bool hidden, float dt)
        {
            Amount[i] = Ease(Amount[i], ref Held[i], hidden, dt, FeelGate.ReduceMotion);
            if (Amount[i] <= 0f) { B[i] = Vector4.zero; return; }
            A[i] = new Vector4(lens.x, lens.z, feet.x, feet.z);
            B[i] = new Vector4(Amount[i], 0f, 0f, 0f);
        }

        public static void Draw(WorldView view)
        {
            bool any = false;
            for (int i = 0; i < Most; i++) any |= Amount[i] > 0f;
            if (!any || view == null) { Off(); return; }
            _on = true;
            Shader.SetGlobalVectorArray(AId, A);
            Shader.SetGlobalVectorArray(BId, B);
            Near.Clear();
            for (int i = 0; i < Most; i++)
            {
                if (Amount[i] <= 0f) continue;
                var box = new Bounds(new Vector3(A[i].x, 4f, A[i].y), new Vector3(2f * Behind, 24f, 2f * Behind));
                box.Encapsulate(new Vector3(A[i].z, 4f, A[i].w));
                box.Expand(2f * (Wide + Soft));
                view.ShownScenery(box, Near);
            }
            Done.Clear();
            foreach (KeyValuePair<MeshRenderer, Clothes> w in Worn) if (!Near.Contains(w.Key)) Done.Add(w.Key);
            for (int i = 0; i < Done.Count; i++) Undress(Done[i]);
            for (int i = 0; i < Near.Count; i++) Dress(Near[i]);
        }

        /// <summary>Everything as it was.</summary>
        public static void Off()
        {
            if (!_on) return;
            _on = false;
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
            s[1].SetFloat(ModeId, 2f);
            s[1].SetFloat(CullId, (float)CullMode.Back);
            s[1].SetFloat(MaskId, 0f);
            s[1].renderQueue = Queue;
            s[1].SetShaderPassEnabled("UniversalForward", false);
            Blended(s[2], 2f);
            s[2].SetShaderPassEnabled("SRPDefaultUnlit", false);
            for (int i = 1; i < 3; i++) NoOtherPasses(s[i]);
            return s;
        }

        /// <summary>For a piece of several materials (a wall that can be broken): whole and see-through in one.</summary>
        static Material OneOf(Material own)
        {
            if (!Ones.TryGetValue(own, out Material m) || m == null) Ones[own] = m = new Material(own);
            else m.CopyPropertiesFromMaterial(own);
            Blended(m, 3f);
            NoOtherPasses(m);
            return m;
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
