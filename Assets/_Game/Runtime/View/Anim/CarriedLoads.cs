using System;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Anim
{
    /// <summary>
    /// The heavy loads (Art/Loads/CarriedLoads.fbx, put together from the project's own props by Art/Loads/_source~): what a carrier holds
    /// in his arms and what is tied round his waist and to a frame behind him, in five sizes, for plants, dark crystal, wood and water.
    /// It grows at his sides below the shoulders and well behind him, so from the match camera his head, his shoulders and what his
    /// class wears on its back stay in sight at every size. The pieces are finished meshes with one material: a heavy carrier costs two
    /// draws and their lines, less than the heap of single bundles it replaces.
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
        /// <summary>From this step on he holds the same armful, and only the load on his back grows.</summary>
        public const int LastArms = 2;
        public const string Prefix = "CarriedLoad_";

        /// <summary>The step of a load: -1 under four units, then 0 (about 10), 1 (25), 2 (50), 3 (100), 4 (200 and more) (pure; tests).</summary>
        public static int StepOf(int units)
        {
            int s = -1;
            while (s + 1 < From.Length && units >= From[s + 1]) s++;
            return s;
        }

        /// <summary>How big the pieces of a step are drawn for this load: from 0.94 at its first unit to 1.06 at its last, so it grows between
        /// the steps too. One to three units of a kind without bundles are the smallest armful, smaller still (pure; tests).</summary>
        public static float GrowthOf(int units)
        {
            int s = StepOf(units);
            if (s < 0) return 0.5f + 0.13f * Mathf.Clamp(units, 0, CarryProp.PlainStack);
            float a = From[s], b = s + 1 < From.Length ? From[s + 1] : 300f;
            return Mathf.Lerp(0.94f, 1.06f, Mathf.Log(Mathf.Max(units, a) / a) / Mathf.Log(b / a));
        }

        public static string ArmsName(CarryKind kind, int step) => Prefix + kind + "_" + Sizes[Mathf.Min(step, LastArms)] + "_Arms";
        public static string BodyName(CarryKind kind, int step) => Prefix + kind + "_" + Sizes[step] + "_Body";

        /// <summary>Every mesh of the file.</summary>
        public static readonly string[] Names = AllNames();

        static string[] AllNames()
        {
            var n = new string[Kinds.Length * (LastArms + Sizes.Length)];
            int k = 0;
            foreach (CarryKind kind in Kinds)
            {
                for (int s = 0; s <= LastArms; s++) n[k++] = ArmsName(kind, s);
                for (int s = 1; s < Sizes.Length; s++) n[k++] = BodyName(kind, s);
            }
            return n;
        }

        static readonly Mesh[,] Arms = new Mesh[Kinds.Length, Sizes.Length], Body = new Mesh[Kinds.Length, Sizes.Length];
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
                for (int k = 0; k < Kinds.Length; k++)
                    for (int s = 0; s < Sizes.Length; s++)
                    {
                        if (f.name == ArmsName(Kinds[k], s)) { Arms[k, s] = f.sharedMesh; if (s <= LastArms) found++; }
                        else if (s > 0 && f.name == BodyName(Kinds[k], s)) { Body[k, s] = f.sharedMesh; found++; }
                    }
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

        /// <summary>One carrier's two pieces, made while the match loads and only switched and moved after that.</summary>
        public sealed class Rig
        {
            readonly GameObject _armsGo, _bodyGo;
            readonly Transform _arms, _body;
            readonly MeshFilter _armsMesh, _bodyMesh;
            float _phase, _sway, _lag;
            int _shown = -1;

            public Rig(Transform owner)
            {
                (_armsGo, _armsMesh) = Part("Carry Load Arms", owner);
                (_bodyGo, _bodyMesh) = Part("Carry Load Body", owner);
                _arms = _armsGo.transform;
                _body = _bodyGo.transform;
            }

            static (GameObject, MeshFilter) Part(string name, Transform owner)
            {
                var go = new GameObject(name);
                go.SetActive(false);
                go.layer = owner.gameObject.layer;
                go.transform.SetParent(owner, false);
                MeshFilter f = go.AddComponent<MeshFilter>();
                go.AddComponent<MeshRenderer>().sharedMaterial = _material;
                return (go, f);
            }

            public void Hide()
            {
                if (_shown < 0) return;
                _shown = -1;
                _armsGo.SetActive(false);
                _bodyGo.SetActive(false);
            }

            /// <summary>How far a load swings from side to side: degrees of roll for this speed and this step (pure; tests).</summary>
            public static float SwayDegrees(int step, float speed, float fullSpeed) => (2.5f + 0.5f * Mathf.Max(0, step)) * Mathf.Clamp01(speed / Mathf.Max(0.1f, fullSpeed));

            /// <summary>Places it for this frame: hands is the middle between his hands, bob how far the load hangs behind their up and down.</summary>
            public int Show(ModelView mv, in ActorPoseState s, Vector3 hands, float bob, float fullSpeed)
            {
                int kind = IndexOf(s.Carry), step = StepOf(s.CarryAmount), at = Mathf.Max(0, step), id = kind * 16 + at;
                if (id != _shown)
                {
                    _shown = id;
                    _armsMesh.sharedMesh = Arms[kind, at];
                    if (at > 0) _bodyMesh.sharedMesh = Body[kind, at];
                    if (!_armsGo.activeSelf) _armsGo.SetActive(true);
                    if (_bodyGo.activeSelf != at > 0) _bodyGo.SetActive(at > 0);
                }
                float dt = (float)Math.Min(0.1, Math.Max(0, s.DeltaSim)), roll = 0f, yaw = 0f;
                if (!Effects.FeelGate.ReduceMotion)
                {
                    // One swing each way in two steps, so it goes with the feet; it trails a turn a little.
                    _phase = Mathf.Repeat(_phase + s.Speed * dt * 2.85f, 2f * Mathf.PI);
                    _sway += (SwayDegrees(step, s.Speed, fullSpeed) - _sway) * (1f - Mathf.Exp(-dt * 6f));
                    _lag += (Mathf.Clamp(-s.YawRate * 0.03f, -10f, 10f) - _lag) * (1f - Mathf.Exp(-dt * 8f));
                    roll = _sway * Mathf.Sin(_phase);
                    yaw = _lag;
                }
                else bob = 0f;
                float grow = GrowthOf(s.CarryAmount);
                // The file faces the way the fighters' own files do, so in the model's space nothing has to be turned.
                _arms.SetPositionAndRotation(hands + Vector3.up * bob, mv.Transform.rotation * Quaternion.Euler(0f, yaw * 0.5f, roll * 0.6f) * _turn);
                _arms.localScale = Vector3.one * (grow * _size);
                if (at == 0) return 1;
                _body.localPosition = new Vector3(0f, bob * 0.8f, 0f);
                _body.localRotation = Quaternion.Euler(0f, yaw, roll) * _turn;
                _body.localScale = Vector3.one * (grow * _size);
                return 2;
            }
        }
    }
}
