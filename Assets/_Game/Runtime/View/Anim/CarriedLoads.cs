using System;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Anim
{
    /// <summary>
    /// The heavy loads (Art/Loads/CarriedLoads.fbx, put together from the project's own props by Art/Loads/_source~), for plants, dark crystal,
    /// wood and water. Every size keeps what the size before had and adds one thing: 10 a few pieces on his forearms, 25 his arms full, 50 more
    /// tied round his hips, 100 a full pack on a frame on his back, 200 a tower on that pack. Everything is strapped down and touches him or
    /// its neighbour, and nothing is wider than the ring he stands on (UnitRings.Radius): it grows up, not out. The tower leans away from his
    /// head. The pieces are finished meshes with one material: the heaviest carrier costs three draws and their lines.
    /// </summary>
    public static class CarriedLoads
    {
        /// <summary>THE SWITCH, waiting for the owners' yes. false: the old heap of bundles in his arms at every size, and the bar under the
        /// load shows his speed as before.</summary>
        public const bool Default = false;

        /// <summary>The new loads are in use. Changed by tests, and by a film's command line (FilmLooks), before the world is built.</summary>
        public static bool On { get; set; } = Default;

        /// <summary>The kinds in the file, and the size each step was built for. A load of one to three plants stays the bundles it was.</summary>
        static readonly CarryKind[] Kinds = { CarryKind.Biomass, CarryKind.Corruption, CarryKind.Wood, CarryKind.Water };
        public static readonly int[] Sizes = { 10, 25, 50, 100, 200 };
        /// <summary>The first load of each step: halfway between its size and the one before, as a player feels it (by share, not by number).</summary>
        static readonly int[] From = { CarryProp.PlainStack + 1, 16, 36, 71, 142 };
        /// <summary>The last step that fills his arms, the first with a load round his hips, the first with a pack on his back.</summary>
        public const int LastArms = 1, HipsFrom = 2, BackFrom = 3;
        public const string Prefix = "CarriedLoad_";

        /// <summary>The step of a load: -1 under four units, then 0 (about 10), 1 (25), 2 (50), 3 (100), 4 (200 and more) (pure; tests).</summary>
        public static int StepOf(int units)
        {
            int s = -1;
            while (s + 1 < From.Length && units >= From[s + 1]) s++;
            return s;
        }

        /// <summary>How big his armful is drawn: a little smaller for the first few units, full size from the first step's middle on. Later pieces
        /// are never scaled, so nothing he already holds shrinks when the next piece comes (pure; tests).</summary>
        public static float GrowthOf(int units) => Mathf.Lerp(0.8f, 1f, Mathf.InverseLerp(1f, 12f, units));

        /// <summary>The mesh in his arms at this step.</summary>
        public static string ArmsName(CarryKind kind, int step) => Prefix + kind + "_" + Sizes[Mathf.Min(step, LastArms)] + "_Arms";
        /// <summary>The mesh round his hips, from HipsFrom on; the same at every size.</summary>
        public static string HipsName(CarryKind kind) => Prefix + kind + "_" + Sizes[HipsFrom] + "_Hips";
        /// <summary>The mesh on his back, from BackFrom on.</summary>
        public static string BackName(CarryKind kind, int step) => Prefix + kind + "_" + Sizes[step] + "_Back";

        /// <summary>Every mesh of the file: one a size and kind.</summary>
        public static readonly string[] Names = AllNames();

        static string NameOf(CarryKind kind, int size) => size <= LastArms ? ArmsName(kind, size) : size < BackFrom ? HipsName(kind) : BackName(kind, size);

        static string[] AllNames()
        {
            var n = new string[Kinds.Length * Sizes.Length];
            for (int k = 0; k < Kinds.Length; k++)
                for (int s = 0; s < Sizes.Length; s++) n[k * Sizes.Length + s] = NameOf(Kinds[k], s);
            return n;
        }

        static readonly Mesh[,] Meshes = new Mesh[Kinds.Length, Sizes.Length];
        static Material _material;
        static ArtCatalog _from;
        /// <summary>How the file's pieces stand in it (no turn and size 1 as exported; kept so a re-export cannot tip a load over).</summary>
        static Quaternion _turn = Quaternion.identity;
        static float _size = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() { _from = null; _material = null; On = Default || Game.FilmLooks.Asked(Game.FilmLooks.Loads); }

        /// <summary>Finds the meshes, once a catalog. False: the file is not in the game, and the bundles are drawn.</summary>
        public static bool Load(ArtCatalog catalog)
        {
            if (!On || catalog == null) return false;
            if (ReferenceEquals(_from, catalog)) return _material != null;
            _from = catalog;
            _material = null;
            ArtEntry e = catalog.Find(ArtMapping.CarriedLoads);
            if (e == null || e.Model == null) return false;
            int found = 0;
            Quaternion model = Quaternion.Inverse(e.Model.transform.rotation);
            foreach (MeshFilter f in e.Model.GetComponentsInChildren<MeshFilter>(true))
            {
                _turn = model * f.transform.rotation;
                _size = f.transform.lossyScale.x;
                int at = Array.IndexOf(Names, f.name);
                if (at < 0 || f.sharedMesh == null) continue;
                Meshes[at / Sizes.Length, at % Sizes.Length] = f.sharedMesh;
                found++;
            }
            if (found != Names.Length)
            {
                Debug.LogWarning($"[CarriedLoads] {found} of {Names.Length} pieces in the file: the old bundles are drawn");
                return false;
            }
            _material = ArtMaterials.ForTeam(ArtMapping.Spec(ArtMapping.CarriedLoads), CriticalMass.Sim.Config.TeamId.Azure);   // nothing on it has a team colour
            return true;
        }

        static int IndexOf(CarryKind kind)
        {
            for (int k = 0; k < Kinds.Length; k++) if (Kinds[k] == kind) return k;
            return -1;
        }

        /// <summary>This load is drawn by these pieces, not by bundles.</summary>
        public static bool Draws(CarryKind kind, int units) =>
            units > 0 && IndexOf(kind) >= 0 && (kind != CarryKind.Biomass || units > CarryProp.PlainStack);

        /// <summary>One carrier's three pieces, made while the match loads and only switched and moved after that.</summary>
        public sealed class Rig
        {
            /// <summary>Where the pack turns against his lean (his shoulders) and where it sways (its shelf), in the file's space: he faces -Z.</summary>
            static readonly Vector3 Shoulders = new Vector3(0f, 1.3f, 0.3f), Shelf = new Vector3(0f, 0.5f, 0.76f);
            /// <summary>How much of his lean the pack does not take: it hangs upright, so it stays off his head from behind.</summary>
            public const float Upright = 0.8f;
            /// <summary>His hips over the ground as the loads were fitted, u.</summary>
            const float HipsHigh = 0.62f;

            readonly GameObject[] _go = new GameObject[3];
            readonly Transform[] _t = new Transform[3];
            readonly MeshFilter[] _mesh = new MeshFilter[3];
            float _phase, _sway, _lag;
            Vector3 _held;
            bool _hasHeld;
            int _shown = -1;

            public Rig(Transform owner)
            {
                for (int p = 0; p < 3; p++)
                {
                    var go = new GameObject(p == 0 ? "Carry Load Arms" : p == 1 ? "Carry Load Hips" : "Carry Load Back");
                    go.SetActive(false);
                    go.layer = owner.gameObject.layer;
                    go.transform.SetParent(owner, false);
                    _mesh[p] = go.AddComponent<MeshFilter>();
                    go.AddComponent<MeshRenderer>().sharedMaterial = _material;
                    _go[p] = go;
                    _t[p] = go.transform;
                }
            }

            public void Hide()
            {
                if (_shown < 0) return;
                _shown = -1;
                _hasHeld = false;
                for (int p = 0; p < 3; p++) _go[p].SetActive(false);
            }

            void Put(int p, Mesh m)
            {
                if (m != null) _mesh[p].sharedMesh = m;
                if (_go[p].activeSelf != (m != null)) _go[p].SetActive(m != null);
            }

            /// <summary>How far a load swings from side to side: degrees of roll for this speed and this step (pure; tests).</summary>
            public static float SwayDegrees(int step, float speed, float fullSpeed) => (2.5f + 0.5f * Mathf.Max(0, step)) * Mathf.Clamp01(speed / Mathf.Max(0.1f, fullSpeed));

            /// <summary>How much the load goes with his back instead of standing on his feet: 0 until his back is 35 degrees from upright, all
            /// of it at 60 (a heavy hit, a fall; pure, tests).</summary>
            public static float DownShare(float degreesFromUpright) => Mathf.Clamp01((degreesFromUpright - 35f) / 25f);

            /// <summary>Places it for this frame: hands is the middle between his hands, bob how far the load hangs behind their up and down.</summary>
            public int Show(ModelView mv, in ActorPoseState s, Vector3 hands, float bob, float fullSpeed)
            {
                int kind = IndexOf(s.Carry), at = Mathf.Max(0, StepOf(s.CarryAmount)), id = kind * 16 + at;
                if (id != _shown)
                {
                    _shown = id;
                    Put(0, Meshes[kind, Mathf.Min(at, LastArms)]);
                    Put(1, at >= HipsFrom ? Meshes[kind, HipsFrom] : null);
                    Put(2, at >= BackFrom ? Meshes[kind, at] : null);
                }
                float dt = (float)Math.Min(0.1, Math.Max(0, s.DeltaSim)), roll = 0f, yaw = 0f;
                if (!Effects.FeelGate.ReduceMotion)
                {
                    // One swing each way in two steps, so it goes with the feet; it trails a turn a little.
                    _phase = Mathf.Repeat(_phase + s.Speed * dt * 2.85f, 2f * Mathf.PI);
                    _sway += (SwayDegrees(at, s.Speed, fullSpeed) - _sway) * (1f - Mathf.Exp(-dt * 6f));
                    _lag += (Mathf.Clamp(-s.YawRate * 0.03f, -10f, 10f) - _lag) * (1f - Mathf.Exp(-dt * 8f));
                    roll = _sway * Mathf.Sin(_phase);
                    yaw = _lag;
                }
                else bob = 0f;

                // What it hangs on: his feet, or his back when a blow throws him over.
                Quaternion rot = mv.Transform.rotation;
                Vector3 pos = mv.Transform.position;
                Transform hips = mv.Bone("hips"), head = mv.Bone("head"), chest = mv.Bone("chest");
                float down = 0f;
                if (hips != null && head != null)
                {
                    Vector3 spine = head.position - hips.position, up = rot * Vector3.up;
                    down = DownShare(Vector3.Angle(up, spine));
                    if (down > 0f)
                    {
                        Quaternion laid = Quaternion.FromToRotation(up, spine) * rot;
                        pos = Vector3.Lerp(pos, hips.position - laid * new Vector3(0f, HipsHigh, 0f), down);
                        rot = Quaternion.Slerp(rot, laid, down);
                    }
                }

                // In his arms. While a hand is away at a swing it hangs in its sling before his chest, where it was.
                Vector3 from = chest != null ? chest.position : pos + rot * Vector3.up;
                bool busy = s.ActionKind != 0 && s.ActionAge < 1.5;
                if (!_hasHeld || !busy)
                {
                    Vector3 now = Quaternion.Inverse(rot) * (hands - from);
                    _held = _hasHeld ? Vector3.Lerp(_held, now, 1f - Mathf.Exp(-dt * 25f)) : now;
                    _hasHeld = true;
                }
                // The file faces the way the fighters' own files do, so in the model's space nothing has to be turned.
                _t[0].SetPositionAndRotation(from + rot * _held + Vector3.up * (bob * 0.4f), rot * Quaternion.Euler(0f, yaw * 0.3f, roll * 0.4f) * _turn);
                _t[0].localScale = Vector3.one * (GrowthOf(s.CarryAmount) * _size);
                if (at < HipsFrom) return 1;
                _t[1].SetPositionAndRotation(pos, rot * Quaternion.Euler(0f, yaw * 0.3f, 0f) * _turn);
                _t[1].localScale = Vector3.one * _size;
                if (at < BackFrom) return 2;
                Quaternion still = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(rot * Vector3.up, Vector3.up), Upright * (1f - down)) * rot;
                Quaternion swing = Quaternion.Euler(0f, yaw * 0.5f, roll);
                Vector3 foot = pos + rot * Shoulders - still * Shoulders + still * (Shelf - swing * Shelf);
                _t[2].SetPositionAndRotation(foot + Vector3.up * (bob * 0.5f), still * swing * _turn);
                _t[2].localScale = Vector3.one * _size;
                return 3;
            }
        }
    }
}
