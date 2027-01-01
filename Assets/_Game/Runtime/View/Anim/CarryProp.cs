using System.Collections.Generic;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Anim
{
    /// <summary>
    /// Carried cargo (DG-71, W3, A15 carry): a fighter carrying biomass or corruption holds one to three bundles (by
    /// CarryAmount) between its hands, in front of the chest, while the upper-body layer plays the Carry pose (arms in).
    /// The stack bobs on a small vertical spring. Drawn as prop_carried_bundle when the catalog has it, else as a toon box
    /// in the cargo colour, so it shows before the catalog is rebuilt. Each bundle is a child of the carrier's model, so it
    /// is pooled and hidden with it. A post-pose listener (contract C3): it only reads bones.
    /// More than three plants, and any dark crystal, wood or water, are the finished loads of CarriedLoads: the same hands, the same
    /// spring. The heap of bundles below is what is left when their file is missing.
    /// b13 r3 ART: ore (the Miner's Blacksmith haul) is drawn as 1 to 3 gold ore lumps (BlacksmithOreLump, a heap between
    /// the hands, not a team bundle), else a gold toon box. Lumps and bundles are separate pooled sets, toggled by cargo kind.
    /// </summary>
    public sealed class CarryProp : IPostPoseListener
    {
        public const int MaxStack = 8;
        /// <summary>Loads up to this many bundles keep the one-on-top-of-another stack; only a sandbox match carries more.</summary>
        public const int PlainStack = 3;
        /// <summary>A heap's bundles (3 below, then 2, 2 and 1): side and up from the hands, in bundle sizes.</summary>
        static readonly float[] HeapSide = { 0f, -0.52f, 0.52f, -0.26f, 0.26f, -0.24f, 0.28f, 0.02f }, HeapUp = { 0f, 0f, 0f, 0.44f, 0.44f, 0.88f, 0.88f, 1.3f };
        /// <summary>A heap sways this many degrees each way.</summary>
        const float SwayDegrees = 5f;
        /// <summary>Bundle scale (the prop is 0.55 u tall) and stack spacing, u.</summary>
        public const float BundleScale = 0.55f, StackStep = 0.24f, ForwardOffset = 0.12f;
        /// <summary>Ore lump heap (lump art 0.5 u tall at BundleScale): side and up offsets per lump, u.</summary>
        /// <summary>Where the load is between the left hand (0) and the right (1) when the left hand keeps its weapon: clear of the new Healer's lantern.</summary>
        public const float FreeArmShare = 0.7f;
        static readonly float[] OreSide = { 0f, 0.11f, -0.1f }, OreUp = { 0f, 0.08f, 0.17f };
        const string OreHex = "#FFC83D";
        const float SpringOmega = 18f, SpringZeta = 0.45f, MaxBob = 0.08f;

        sealed class Carrier
        {
            public readonly Transform[] Bundles = new Transform[MaxStack];
            public readonly Renderer[] Renderers = new Renderer[MaxStack];
            public ModelView[] Views = new ModelView[MaxStack];
            public readonly Transform[] Ore = new Transform[MaxStack];
            public float Y, Vy;
            public bool HasY;
            public CarryKind Kind = CarryKind.None;
            public CarriedLoads.Rig Load;
        }

        readonly Dictionary<ModelView, Carrier> _carriers = new Dictionary<ModelView, Carrier>();
        readonly ArtCatalog _catalog;

        /// <summary>Bundles drawn for a load (pure): 1, 2, 3, then 4 to 5, 6 to 9, 10 to 14, 15 to 24, and 25 or more.</summary>
        public static int BundlesFor(int units) =>
            units <= 0 ? 0 : units <= 3 ? units : units <= 5 ? 4 : units <= 9 ? 5 : units <= 14 ? 6 : units <= 24 ? 7 : MaxStack;

        /// <summary>How much bigger each bundle of a load is drawn (pure): 1 up to three units, then growing slowly to 1.4 at 60.</summary>
        public static float BundleGrowth(int units) =>
            units <= PlainStack ? 1f : 1f + 0.4f * Mathf.Clamp01(Mathf.Log(units / 3f) / Mathf.Log(20f));

        public CarryProp(ArtCatalog catalog) { _catalog = catalog; }

        /// <summary>Makes a fighter's load pieces while the match loads, so picking up the fourth plant builds nothing.</summary>
        public void Warm(ModelView mv)
        {
            if (mv == null || mv.Spec == null || mv.Spec.Kind != ArtKind.Character || !CarriedLoads.Load(_catalog)) return;
            if (!_carriers.TryGetValue(mv, out Carrier c)) _carriers[mv] = c = new Carrier();
            if (c.Load == null) c.Load = new CarriedLoads.Rig(mv.Transform);
        }

        /// <summary>Bundles currently shown (tests).</summary>
        public int Shown { get; private set; }
        int _shownFrame = -1;

        public void OnPostPose(int actor, ModelView mv, in ActorPoseState s)
        {
            if (s.IsKaiju || mv == null) return;
            if (Time.frameCount != _shownFrame) { _shownFrame = Time.frameCount; Shown = 0; }
            int n = s.Corpse || s.Carry == CarryKind.None ? 0
                : s.Carry == CarryKind.Ore ? Mathf.Clamp(s.CarryAmount, 1, OreSide.Length) : BundlesFor(Mathf.Max(1, s.CarryAmount));
            if (n == 0 && !_carriers.ContainsKey(mv)) return;
            if (!_carriers.TryGetValue(mv, out Carrier c)) _carriers[mv] = c = new Carrier();
            bool ore = s.Carry == CarryKind.Ore, load = n > 0 && CarriedLoads.Draws(s.Carry, Mathf.Max(1, s.CarryAmount)) && CarriedLoads.Load(_catalog);
            if (load && c.Load == null) c.Load = new CarriedLoads.Rig(mv.Transform);   // a model that was not there at loading
            if (!load) c.Load?.Hide();
            Transform[] set = ore ? c.Ore : c.Bundles, other = ore ? c.Bundles : c.Ore;
            for (int k = 0; k < MaxStack; k++)
            {
                bool on = !load && k < n;
                if (on && set[k] == null) { if (ore) MakeOre(c, k, mv, s.Team); else Make(c, k, mv, s.Carry); }
                if (set[k] != null && set[k].gameObject.activeSelf != on) set[k].gameObject.SetActive(on);
                if (other[k] != null && other[k].gameObject.activeSelf) other[k].gameObject.SetActive(false);
            }
            if (n == 0) { c.HasY = false; return; }
            if (!ore && !load && c.Kind != s.Carry) Recolour(c, s.Carry, s.Team);

            // The hands themselves. The slots are where the weapon is, and to carry something a fighter puts his weapon on his back: between
            // the left hand and that, the load hung inside his chest.
            Transform l = mv.Bone("hand.l") ?? mv.Bone("handslot.l"), r = mv.Bone("hand.r") ?? mv.Bone("handslot.r");
            Transform chest = mv.Bone("chest");
            Vector3 fwd = Quaternion.Euler(0f, s.Yaw, 0f) * Vector3.forward;
            // A weapon that stays in the left hand (the new Healer's lantern) hangs where the load would be: the free arm hugs it instead.
            float side = mv.Spec != null && mv.Spec.WeaponBone != null ? FreeArmShare : 0.5f;
            Vector3 anchor = l != null && r != null ? Vector3.Lerp(l.position, r.position, side)
                : (chest != null ? chest.position : mv.Transform.position + Vector3.up * 1.0f) + fwd * 0.35f;
            if (!load) anchor += fwd * ForwardOffset;   // the finished loads lie on his forearms, not before them
            // Vertical spring: the stack lags the hands a little on steps, starts and landings.
            float dt = (float)System.Math.Min(0.1, s.DeltaSim);
            if (!c.HasY) { c.Y = anchor.y; c.Vy = 0f; c.HasY = true; }
            else if (dt > 0f)
            {
                float a = SpringOmega * SpringOmega * (anchor.y - c.Y) - 2f * SpringZeta * SpringOmega * c.Vy;
                c.Vy += a * dt;
                c.Y += c.Vy * dt;
                c.Y = Mathf.Clamp(c.Y, anchor.y - MaxBob, anchor.y + MaxBob);
            }
            if (load)
            {
                float full = 1.5f * Mathf.Max(0.05f, 1f / (1f + 0.08f * s.CarryAmount));   // about the pace this load leaves him: his sway is full then
                Shown += c.Load.Show(mv, in s, anchor, c.Y - anchor.y, full);
                return;
            }
            Quaternion rot = Quaternion.Euler(0f, s.Yaw, 0f);
            if (ore)
            {
                // A heap of gold lumps cradled between the hands: the first centred, the next beside and on top of it.
                Vector3 right = rot * Vector3.right;
                for (int k = 0; k < n; k++)
                {
                    Transform b = c.Ore[k];
                    if (b == null) continue;
                    b.position = new Vector3(anchor.x, c.Y - BundleScale * 0.5f * 0.5f + OreUp[k], anchor.z) + right * OreSide[k];
                    b.rotation = rot * Quaternion.Euler(0f, 40f + k * 75f, k * 12f);
                    Shown++;
                }
                return;
            }
            bool heap = n > PlainStack;
            float grow = BundleGrowth(s.CarryAmount), size = BundleScale * 0.55f * grow;
            Quaternion lean = heap && !Effects.FeelGate.ReduceMotion ? rot * Quaternion.Euler(0f, 0f, SwayDegrees * Mathf.Sin(Time.time * 3.1f + actor)) : rot;
            for (int k = 0; k < n; k++)
            {
                Transform b = c.Bundles[k];
                if (b == null) continue;
                float scale = (c.Views[k] != null ? BundleScale : 0.6f) * grow;
                if (Mathf.Abs(b.localScale.x - scale) > 1e-3f) b.localScale = Vector3.one * scale;
                if (heap)
                {
                    // Too many groceries: a heap in both arms that sways as one.
                    b.position = new Vector3(anchor.x, c.Y - size * 0.5f, anchor.z) + lean * new Vector3(HeapSide[k] * size * 1.9f, HeapUp[k] * size * 1.9f, 0f);
                    b.rotation = lean * Quaternion.Euler(0f, k * 37f, 0f);
                    Shown++;
                    continue;
                }
                // The first bundle hangs between the hands (centred), the next sit on top of it.
                b.position = new Vector3(anchor.x, c.Y - BundleScale * 0.55f * 0.5f + k * StackStep, anchor.z);
                b.rotation = rot * Quaternion.Euler(0f, k * 37f, 0f);
                Shown++;
            }
        }

        void Make(Carrier c, int k, ModelView owner, CarryKind kind)
        {
            ArtEntry e = _catalog != null ? _catalog.Find(ArtMapping.CarriedBundle) : null;
            Transform t;
            if (e != null && ArtMapping.Spec(ArtMapping.CarriedBundle) != null)
            {
                var v = new ModelView(e, owner.Transform, "Carry Bundle " + k);
                c.Views[k] = v;
                t = v.Transform;
                c.Renderers[k] = v.Renderers.Length > 0 ? v.Renderers[0] : null;
            }
            else
            {
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "Carry Bundle " + k;
                Collider col = go.GetComponent<Collider>();
                if (col != null) Object.Destroy(col);
                go.transform.SetParent(owner.Transform, false);
                go.transform.localScale = Vector3.one * 0.6f;
                t = go.transform;
                c.Renderers[k] = go.GetComponent<Renderer>();
            }
            if (c.Views[k] != null) t.localScale = Vector3.one * BundleScale;
            c.Bundles[k] = t;
            c.Kind = CarryKind.None; // force a recolour
        }

        /// <summary>One carried ore lump: BlacksmithOreLump when catalogued, else a gold toon box (it has no team colour).</summary>
        void MakeOre(Carrier c, int k, ModelView owner, TeamId team)
        {
            ArtEntry e = _catalog != null ? _catalog.Find(ArtMapping.BlacksmithOreLump) : null;
            ModelSpec spec = ArtMapping.Spec(ArtMapping.BlacksmithOreLump);
            Transform t;
            if (e != null && spec != null)
            {
                var v = new ModelView(e, owner.Transform, "Carry Ore " + k);
                v.SetMaterial(ArtMaterials.ForTeam(spec, team));
                t = v.Transform;
                t.localScale = Vector3.one * BundleScale;
            }
            else
            {
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "Carry Ore " + k;
                Collider col = go.GetComponent<Collider>();
                if (col != null) Object.Destroy(col);
                go.transform.SetParent(owner.Transform, false);
                go.transform.localScale = Vector3.one * 0.26f;
                go.GetComponent<Renderer>().sharedMaterial = ToonMaterials.Prop(OreHex);
                t = go.transform;
            }
            c.Ore[k] = t;
        }

        void Recolour(Carrier c, CarryKind kind, TeamId team)
        {
            c.Kind = kind;
            for (int k = 0; k < MaxStack; k++)
            {
                if (c.Views[k] != null) c.Views[k].SetMaterial(ArtMaterials.ForTeam(c.Views[k].Spec, team));
                else if (c.Renderers[k] != null)
                    c.Renderers[k].sharedMaterial = ToonMaterials.Prop(kind == CarryKind.Corruption ? Palette.Corruption : Palette.Biomass);
            }
        }
    }
}
