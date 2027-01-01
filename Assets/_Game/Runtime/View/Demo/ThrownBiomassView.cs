using CriticalMass.Runtime.Audio.Sound;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.View.Affordance;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Runtime.View.Mechanics;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace CriticalMass.Runtime.View
{
    /// <summary>
    /// Thrown and dropped biomass in a sandbox match: the piles on the ground (more units, a bigger heap), the bundle in the
    /// air, and, while the throw button is down, a line of beads and a ring where it will land. The beads end exactly where
    /// the sim will put it (DemoHooks.ThrowLanding). Pooled; reads the World only; a normal match never builds it.
    /// </summary>
    [GameOverlay(Order = 61, Scope = OverlayScope.MatchOnly)]
    [DefaultExecutionOrder(56)]
    public sealed class ThrownBiomassView : MonoBehaviour
    {
        const int Beads = 12;
        const float PopSeconds = 0.18f, RingScale = 0.8f;
        /// <summary>Each piece's place in a heap, u at heap size 1.</summary>
        static readonly Vector3[] Heap =
        {
            new Vector3(0f, 0f, 0f), new Vector3(0.2f, 0f, 0.08f), new Vector3(-0.17f, 0f, 0.12f), new Vector3(0.03f, 0f, -0.2f),
            new Vector3(0.1f, 0.13f, -0.05f), new Vector3(-0.09f, 0.13f, -0.03f), new Vector3(0.01f, 0.14f, 0.12f), new Vector3(0f, 0.27f, 0f),
        };

        sealed class Pile
        {
            public GameObject Root;
            public GameObject[] Pieces;
            public int Units;
            public bool Air;
            public float PopAt = -10f;
        }

        SimDriverBehaviour _driver;
        Transform _root;
        readonly Pile[] _piles = new Pile[BiomassDemoState.PileCapacity];
        Transform[] _beads;
        /// <summary>From this many units a heap raises dust where it comes down.</summary>
        const int PuffFrom = 10;
        CriticalMass.Runtime.View.Effects.CombatFx _fx;
        Transform _ring;

        /// <summary>Piles drawn this frame (tests, captures).</summary>
        public int Shown { get; private set; }

        /// <summary>The size a heap of units is drawn at (pure): every step up is a bigger heap, slower and slower, to 4.</summary>
        public static float HeapSize(int units) => Mathf.Min(4f, 1.5f + 0.45f * Mathf.Log(Mathf.Max(1, units), 2f));

        void Start()
        {
            _driver = GetComponent<SimDriverBehaviour>();
            World w = _driver != null ? _driver.World : null;
            if (w == null || !DemoHooks.On(w)) { enabled = false; return; }
            _root = new GameObject("Thrown Biomass").transform;
            _root.SetParent(transform, false);
        }

        void OnDestroy()
        {
            if (_root != null) Destroy(_root.gameObject);
        }

        void LateUpdate()
        {
            World w = _driver.World;
            if (_root == null || w == null || w.Demo == null) return;
            BiomassDemoState s = w.Demo.Biomass;
            double tick = w.Tick - 1 + _driver.Alpha;
            Shown = 0;
            for (int k = 0; k < _piles.Length; k++) Draw(w, s, k, tick);
            Aim(w);
        }

        void Draw(World w, BiomassDemoState s, int k, double tick)
        {
            Pile p = _piles[k];
            int units = s.PileUnits[k];
            if (units <= 0)
            {
                if (p != null && p.Units > 0)
                {
                    p.Units = 0;
                    p.Root.SetActive(false);
                }
                return;
            }
            if (p == null) _piles[k] = p = Make(k);
            float at = (float)DemoHooks.PileAt(w, k, tick, out double x, out double z);
            bool air = at < 1f;
            if (p.Units != units || p.Air && !air)
            {
                if (p.Units == 0) p.Root.SetActive(true);
                if (!air) p.PopAt = Time.time;
                if (p.Units > 0 && p.Air && !air && units >= PuffFrom)
                {
                    if (_fx == null) _fx = _driver.GetComponent<CriticalMass.Runtime.View.Effects.CombatFx>();
                    if (_fx != null) _fx.LandDust(x, z, units >= Audio.Sound.SandboxSounds.RumbleFrom);
                }
                p.Units = units;
                int pieces = CarryProp.BundlesFor(units);
                for (int i = 0; i < p.Pieces.Length; i++) if (p.Pieces[i].activeSelf != i < pieces) p.Pieces[i].SetActive(i < pieces);
            }
            p.Air = air;
            float lift = 0f, spin = k * 47f;
            if (air)
            {
                double dx = s.PileX[k] - s.PileFromX[k], dz = s.PileZ[k] - s.PileFromZ[k];
                lift = TntArc.Height(at, Mathf.Sqrt((float)(dx * dx + dz * dz))) + Mathf.Lerp(GrenadeTuning.HandLift, s.PileX[k] == w.Map.Shrine.X && s.PileZ[k] == w.Map.Shrine.Z ? EggMiddle(w) : 0f, at);
                spin += at * 220f;
            }
            float age = (Time.time - p.PopAt) / PopSeconds, squash = age >= 0f && age < 1f ? 0.25f * (1f - age) : 0f, size = HeapSize(units);
            Transform t = p.Root.transform;
            t.position = SimSpace.ToWorld(x, GroundHeight.At(w.Map, x, z) + lift, z);
            t.rotation = Quaternion.Euler(0f, spin, 0f);
            t.localScale = new Vector3(size * (1f + squash), size * (1f - squash), size * (1f + squash));
            Shown++;
        }

        Pile Make(int k)
        {
            var p = new Pile { Root = new GameObject("Biomass Pile " + k), Pieces = new GameObject[CarryProp.MaxStack] };
            p.Root.transform.SetParent(_root, false);
            for (int i = 0; i < p.Pieces.Length; i++)
            {
                p.Pieces[i] = CargoView.Piece(p.Root.transform, "Pile Piece " + i, ArtMapping.BiomassS, Palette.Biomass, Heap[i]);
                p.Pieces[i].transform.localRotation = Quaternion.Euler(0f, i * 67f, 0f);
                p.Pieces[i].SetActive(false);
            }
            p.Root.SetActive(false);
            return p;
        }

        /// <summary>The egg stands on a raised stone: a throw that goes into it ends at its middle, not under the stone.</summary>
        static float EggMiddle(World w) => (float)(KaijuMoments.RaisedTop(w.Map, w.Map.Shrine.X, w.Map.Shrine.Z) + KaijuMoments.EggHeight * 0.5);

        void Aim(World w)
        {
            bool on = BiomassThrow.Aiming;
            if (_beads == null)
            {
                if (!on) return;
                MakeAim();
            }
            if (_ring.gameObject.activeSelf != on)
            {
                _ring.gameObject.SetActive(on);
                for (int i = 0; i < Beads; i++) _beads[i].gameObject.SetActive(on);
            }
            if (!on) return;
            int me = LocalSeat.Actor;
            double ox = w.PrevX[me] + (w.X[me] - w.PrevX[me]) * _driver.Alpha, oz = w.PrevZ[me] + (w.Z[me] - w.PrevZ[me]) * _driver.Alpha;
            float big = BiomassThrow.All ? 1.5f : 1f, egg = BiomassThrow.AtTheEgg ? EggMiddle(w) : 0f;
            for (int i = 0; i < Beads; i++)
            {
                GrenadeRead.ArcPoint(i + 1, Beads + 1, ox, oz, BiomassThrow.LandX, BiomassThrow.LandZ, out double x, out double z, out float lift);
                _beads[i].position = SimSpace.ToWorld(x, GroundHeight.At(w.Map, x, z) + lift + egg * (i + 1) / (Beads + 1), z);
                _beads[i].localScale = Vector3.one * (0.14f * big);
            }
            _ring.position = SimSpace.ToWorld(BiomassThrow.LandX, GroundHeight.At(w.Map, BiomassThrow.LandX, BiomassThrow.LandZ) + 0.06f + (BiomassThrow.AtTheEgg ? (float)KaijuMoments.RaisedTop(w.Map, BiomassThrow.LandX, BiomassThrow.LandZ) : 0f), BiomassThrow.LandZ);
            _ring.localScale = Vector3.one * (RingScale * (BiomassThrow.AtTheEgg ? 2f : big));   // round the egg, on the stone it stands on
        }

        void MakeAim()
        {
            Material m = ToonMaterials.Prop(Palette.Biomass);
            _beads = new Transform[Beads];
            for (int i = 0; i < Beads; i++)
            {
                GameObject g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                g.name = "Throw Bead " + i;
                Collider c = g.GetComponent<Collider>();
                if (c != null) Destroy(c);
                g.transform.SetParent(_root, false);
                Renderer r = g.GetComponent<Renderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = ShadowCastingMode.Off;
                g.SetActive(false);
                _beads[i] = g.transform;
            }
            var ring = new GameObject("Throw Landing");
            ring.transform.SetParent(_root, false);
            ring.AddComponent<MeshFilter>().sharedMesh = FirstMinutes.RingMesh();
            MeshRenderer mr = ring.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            ring.SetActive(false);
            _ring = ring.transform;
        }
    }
}
