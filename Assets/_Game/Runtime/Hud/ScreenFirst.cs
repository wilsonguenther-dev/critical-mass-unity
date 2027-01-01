using UnityEngine;
using UnityEngine.Rendering;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// Nothing of the world ever hides the screen (a match beside the egg, 2027-01-01: half the score and the health box were gone, cut along a stone).
    /// The bars are pictures 0.36 to 1 u before the lens, tested against the world's depth, and the third-person lens sees from 0.1 u on: a
    /// see-through stone nearer than they are shows no colour there, but its depth hid them. So the depth is forgotten once, between the world and the
    /// screen: all that the world draws has sorting order 0, then comes this, then every canvas. It asks nothing of any shader, particle or
    /// model, and the world's own picture does not change.
    /// </summary>
    public static class ScreenFirst
    {
        /// <summary>After the whole world (0), before every canvas (UnderTheHud and up).</summary>
        public const int Order = 1;
        /// <summary>The lowest canvas: what lies over the world but under the bars.</summary>
        public const int UnderTheHud = 2;
        /// <summary>The layer of the screens: a camera that draws them draws this.</summary>
        public const int Layer = 5;
        const string ShaderName = "UI/Shaders/CMScreenFirst";

        static GameObject _go;
        static Mesh _mesh;
        static Material _mat;

        public static bool On => _go != null && _go.activeSelf;
        public static void SetForTests(bool on) { Make(); if (_go != null) _go.SetActive(on); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            End();
            Application.quitting -= End;
            Application.quitting += End;
            Make();
        }

        static void Make()
        {
            if (_go != null) return;
            var shader = Resources.Load<Shader>(ShaderName);
            if (shader == null) { Debug.LogError("[CM] " + ShaderName + " is missing: a stone at the lens can hide the screen"); return; }
            _mesh = new Mesh { name = "Screen First", hideFlags = HideFlags.DontSave };
            _mesh.SetVertices(new[] { new Vector3(-1f, -1f, 0f), new Vector3(3f, -1f, 0f), new Vector3(-1f, 3f, 0f) });   // one triangle over the whole picture
            _mesh.SetTriangles(new[] { 0, 1, 2 }, 0, false);
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 20000f);   // in the picture of every camera, wherever it is
            _mat = new Material(shader) { name = "Screen First", hideFlags = HideFlags.DontSave, renderQueue = 5000 };
            _go = new GameObject("Screen First") { layer = Layer, hideFlags = HideFlags.DontSave };   // stays from scene to scene, and is in no search for renderers
            _go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var r = _go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _mat;
            r.sortingOrder = Order;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            r.allowOcclusionWhenDynamic = false;
        }

        static void End()
        {
            foreach (Object o in new Object[] { _go, _mesh, _mat }) if (o != null) Object.DestroyImmediate(o);
            _go = null;
            _mesh = null;
            _mat = null;
        }
    }
}
