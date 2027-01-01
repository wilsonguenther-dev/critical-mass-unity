using System.Collections;
using CriticalMass.Runtime.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace CriticalMass.Runtime.PlayTests
{
    /// <summary>
    /// What stands on the island throws its shadow on it. With the second polish on, the ground lost every one: its four reads of the
    /// shadow map stood a whole map apart once any frame before had been drawn without shadows (the menu, loading). So each look here is
    /// drawn without the sun's shadows first, then with them, and the pixels that became darker are counted.
    /// </summary>
    public sealed class GroundShadowPlayTests
    {
        const int Size = 128, Layer = 31;
        const float Across = 8f;   // u the picture shows each way
        int _quality, _tier;
        GameObject _root;
        RenderTexture _rt;
        Texture2D _read;
        Material _ground, _toon;
        Light[] _others;

        [SetUp]
        public void SetUp() { _quality = QualitySettings.GetQualityLevel(); _tier = RenderTier.Level; }

        [TearDown]
        public void TearDown()
        {
            if (_others != null) foreach (Light l in _others) if (l != null) l.enabled = true;
            _others = null;
            foreach (Object o in new Object[] { _root, _rt, _read, _ground, _toon }) if (o != null) Object.DestroyImmediate(o);
            QualitySettings.SetQualityLevel(_quality, true);
            RenderTier.Set(_tier);
        }

        [UnityTest, Category("RequiresGpu")]
        public IEnumerator ABlockThrowsItsShadowOnTheGroundAndOnFloors(
            [Values(FramePolicy.LevelLow, FramePolicy.LevelMedium, FramePolicy.LevelHigh)] int tier)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("needs a graphics device");
            QualitySettings.SetQualityLevel(tier, true);
            RenderTier.Set(tier);
            _others = System.Array.FindAll(Object.FindObjectsByType<Light>(FindObjectsSortMode.None), l => l.enabled && l.type == LightType.Directional);
            foreach (Light l in _others) l.enabled = false;

            _root = new GameObject("Ground shadow test");
            _root.transform.position = new Vector3(56f, 0f, -36f);
            _ground = new Material(Shader.Find("CM/WorldGround"));
            _toon = new Material(CriticalMass.Runtime.View.ToonMaterials.Structure("#A08060"));   // the game's own look of bridges and walls; the shader's defaults are a fighter's, who stays bright in the shade
            MeshRenderer floor = Piece(PrimitiveType.Plane, Vector3.zero, _ground);   // 10 x 10 u
            Piece(PrimitiveType.Cube, Vector3.up, _toon).shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            floor.shadowCastingMode = ShadowCastingMode.Off;
            var sun = new GameObject("Sun") { layer = Layer }.AddComponent<Light>();
            sun.transform.SetParent(_root.transform, false);
            sun.transform.rotation = Quaternion.Euler(50f, 30f, 0f);
            sun.type = LightType.Directional;
            var eye = new GameObject("Eye").AddComponent<UnityEngine.Camera>();
            eye.transform.SetParent(_root.transform, false);
            eye.transform.localPosition = Vector3.up * 10f;
            eye.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            eye.orthographic = true;
            eye.orthographicSize = Across * 0.5f;
            eye.nearClipPlane = 0.1f;
            eye.farClipPlane = 20f;
            eye.cullingMask = 1 << Layer;
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.enabled = false;
            _rt = new RenderTexture(Size, Size, 24);
            _read = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            eye.targetTexture = _rt;
            yield return null;

            int plain = 0, polished = 0, piece = 0;
            for (int look = 0; look < 3; look++)
            {
                floor.sharedMaterial = look == 2 ? _toon : _ground;
                _ground.SetFloat("_Polish2", look == 1 ? 1f : 0f);
                sun.shadows = LightShadows.None;
                yield return null;
                Color32[] before = Draw(eye);
                sun.shadows = LightShadows.Hard;
                yield return null;
                int darker = Darker(before, Draw(eye));
                if (look == 0) plain = darker; else if (look == 1) polished = darker; else piece = darker;
            }
            Debug.Log($"[GroundShadow] level {tier}: darker pixels of {Size * Size}: ground {plain}, ground with the second polish {polished}, toon floor {piece}");
            if (tier <= FramePolicy.LevelLow)
            {
                Assert.AreEqual(0, plain + polished + piece, "Low draws no cast shadows");
                yield break;
            }
            int least = (int)(3f * (Size / Across) * (Size / Across));   // the block covers 4 square u, its shadow more
            Assert.Greater(plain, least, "ground");
            Assert.Greater(polished, least, "ground with the second polish");
            Assert.Greater(piece, least, "toon floor (bridges, hill, bases)");
            Assert.AreEqual(plain, polished, plain * 0.15f, "the same shadow, only with a smoother edge");
            Assert.AreEqual(plain, piece, plain * 0.15f, "the shadow goes on over planks and stones");
        }

        MeshRenderer Piece(PrimitiveType type, Vector3 at, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.layer = Layer;
            go.transform.SetParent(_root.transform, false);
            go.transform.localPosition = at;
            if (type == PrimitiveType.Cube) go.transform.localScale = Vector3.one * 2f;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            return r;
        }

        Color32[] Draw(UnityEngine.Camera eye)
        {
            eye.Render();
            RenderTexture was = RenderTexture.active;
            RenderTexture.active = _rt;
            _read.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            _read.Apply();
            RenderTexture.active = was;
            return _read.GetPixels32();
        }

        /// <summary>At least a tenth darker on the screen: the eighth part less (0.924) that a floor lost before did not read as a shadow.</summary>
        static int Darker(Color32[] before, Color32[] after)
        {
            int n = 0;
            for (int i = 0; i < before.Length; i++)
                if (after[i].r + after[i].g + after[i].b < 0.90f * (before[i].r + before[i].g + before[i].b)) n++;
            return n;
        }
    }
}
