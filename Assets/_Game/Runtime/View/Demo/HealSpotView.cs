using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.View.Effects;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace CriticalMass.Runtime.View
{
    /// <summary>HealSpot: small green crosses rise around everybody a healing spot is healing, and stop when he is well. Built at loading and only with the switch on;
    /// it only reads the World.</summary>
    [GameOverlay(Order = 64, Scope = OverlayScope.MatchOnly)]
    [DefaultExecutionOrder(58)]
    public sealed class HealSpotView : MonoBehaviour
    {
        /// <summary>So many people at once, each with so many crosses.</summary>
        public const int People = 8, Each = 4;
        /// <summary>From his knees to over his head, in so many seconds, beside his body.</summary>
        public const float Low = 0.5f, High = 2.7f, Seconds = 1.5f, Beside = 0.75f, Size = 0.75f, Thick = 0.4f;
        /// <summary>A thinner line than a prop's: they are small.</summary>
        const float Ink = 1.5f;
        const float Grow = 0.25f;

        SimDriverBehaviour _driver;
        readonly Transform[] _cross = new Transform[People * Each];
        float[] _size;

        /// <summary>The people it shows now (tests, films).</summary>
        public int Shown { get; private set; }

        void Start()
        {
            _driver = GetComponent<SimDriverBehaviour>();
            World w = _driver != null ? _driver.World : null;
            if (w == null || !DemoHooks.On(w) || !HealSpot.On) { enabled = false; return; }
            _size = new float[w.ActorCount];
            Transform root = new GameObject("Heal Crosses").transform;
            root.SetParent(transform, false);
            Mesh box = Box();
            Material green = ToonMaterials.Toon("heal", HealSpot.Green, HealSpot.Green, Ink, 0f, ToonMaterials.OutlineFromPivot);
            for (int i = 0; i < _cross.Length; i++)
            {
                _cross[i] = new GameObject("Cross " + i).transform;
                _cross[i].SetParent(root, false);
                Bar(_cross[i], box, green, new Vector3(1f, Thick, 0.3f));
                Bar(_cross[i], box, green, new Vector3(Thick, 1f, 0.3f));
                _cross[i].gameObject.SetActive(false);
            }
        }

        static void Bar(Transform root, Mesh box, Material look, Vector3 size)
        {
            var go = new GameObject("Bar");
            go.transform.SetParent(root, false);
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = box;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = look;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static Mesh _box;
        static Mesh Box()
        {
            if (_box != null) return _box;
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _box = go.GetComponent<MeshFilter>().sharedMesh;
            go.SetActive(false);
            Destroy(go);
            return _box;
        }

        void LateUpdate()
        {
            World w = _driver.World;
            UnityEngine.Camera cam = UnityEngine.Camera.main;
            bool live = w != null && cam != null && w.Match.Phase == MatchPhase.Playing;
            bool still = FeelGate.ReduceMotion;
            int shown = 0;
            for (int id = 0; w != null && id < w.ActorCount && id < _size.Length; id++)
            {
                bool due = live && HealSpot.Heals(w, id);
                _size[id] = !w.Actors[id].Alive || !live ? 0f : Mathf.MoveTowards(_size[id], due ? 1f : 0f, Time.deltaTime / Grow);
                if (_size[id] <= 0f || shown >= People) continue;
                double x = w.PrevX[id] + (w.X[id] - w.PrevX[id]) * _driver.Alpha, z = w.PrevZ[id] + (w.Z[id] - w.PrevZ[id]) * _driver.Alpha;
                Vector3 at = SimSpace.ToWorld(x, GroundHeight.At(w.Map, x, z), z);
                for (int k = 0; k < Each; k++)
                {
                    Transform t = _cross[shown * Each + k];
                    float way = Way(still ? 0f : Time.time / Seconds, k);
                    t.position = at + Spot(way, k);
                    t.rotation = cam.transform.rotation;
                    t.localScale = Vector3.one * (Size * _size[id] * Full(way));
                    if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
                }
                shown++;
            }
            for (int i = shown * Each; i < _cross.Length; i++) if (_cross[i].gameObject.activeSelf) _cross[i].gameObject.SetActive(false);
            Shown = shown;
        }

        /// <summary>How far up cross k is, 0 to 1; they follow one another. Pure.</summary>
        public static float Way(float turns, int k) => Mathf.Repeat(turns + (k + 0.5f) / Each, 1f);

        /// <summary>Its place beside him. Pure.</summary>
        public static Vector3 Spot(float way, int k)
        {
            float a = k * Mathf.PI * 2f / Each + 0.6f;
            return new Vector3(Mathf.Cos(a) * Beside, Mathf.Lerp(Low, High, way), Mathf.Sin(a) * Beside);
        }

        /// <summary>It grows at the bottom and shrinks at the top, so that nothing pops. Pure.</summary>
        public static float Full(float way) => Mathf.Clamp01(way * 5f) * Mathf.Clamp01((1f - way) * 3.5f);
    }
}
