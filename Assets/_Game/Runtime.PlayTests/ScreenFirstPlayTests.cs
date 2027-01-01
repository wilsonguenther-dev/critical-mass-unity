using System.Collections;
using CriticalMass.Runtime.Hud;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CriticalMass.Runtime.PlayTests
{
    /// <summary>A stone 0.2 u before the lens over the right half of the picture, a white canvas at 0.5 u: without ScreenFirst half the canvas is gone,
    /// with it none of it. Once as plain stone, once drawn as late as see-through stone is.</summary>
    public sealed class ScreenFirstPlayTests
    {
        const int Size = 64, WorldLayer = 31;
        GameObject _root;
        RenderTexture _rt;
        Texture2D _read;
        Material _stone;

        [TearDown]
        public void TearDown()
        {
            ScreenFirst.SetForTests(true);
            foreach (Object o in new Object[] { _root, _rt, _read, _stone }) if (o != null) Object.DestroyImmediate(o);
        }

        [UnityTest, Category("RequiresGpu")]
        public IEnumerator AStoneAtTheLensHidesNothingOfTheScreen([Values(2000, 3901)] int queue)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("needs a graphics device");
            _root = new GameObject("Screen first test");
            _root.transform.position = new Vector3(300f, 300f, 300f);
            var eye = new GameObject("Eye").AddComponent<UnityEngine.Camera>();
            eye.transform.SetParent(_root.transform, false);
            eye.nearClipPlane = 0.1f;
            eye.farClipPlane = 20f;
            eye.cullingMask = 1 << WorldLayer | 1 << ScreenFirst.Layer;
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = Color.black;
            eye.enabled = false;
            _rt = new RenderTexture(Size, Size, 24);
            _read = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            eye.targetTexture = _rt;
            _stone = new Material(CriticalMass.Runtime.View.ToonMaterials.Structure("#402010")) { renderQueue = queue };
            GameObject stone = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stone.layer = WorldLayer;
            stone.transform.SetParent(_root.transform, false);
            stone.transform.localPosition = new Vector3(0.5f, 0f, 0.7f);
            stone.GetComponent<MeshRenderer>().sharedMaterial = _stone;
            var screen = new GameObject("Screen", typeof(RectTransform)) { layer = ScreenFirst.Layer };
            screen.transform.SetParent(_root.transform, false);
            var canvas = screen.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = eye;
            canvas.planeDistance = 0.5f;
            canvas.sortingOrder = ScreenFirst.UnderTheHud;
            var white = new GameObject("White", typeof(RectTransform)) { layer = ScreenFirst.Layer }.AddComponent<Image>();
            white.transform.SetParent(screen.transform, false);
            white.rectTransform.anchorMin = Vector2.zero;
            white.rectTransform.anchorMax = Vector2.one;
            white.rectTransform.offsetMin = white.rectTransform.offsetMax = Vector2.zero;

            ScreenFirst.SetForTests(false);
            yield return null;
            yield return null;
            int before = White(eye);
            ScreenFirst.SetForTests(true);
            yield return null;
            int now = White(eye);
            Debug.Log($"[ScreenFirst] queue {queue}: white pixels of {Size * Size}: without {before}, with {now}");
            Assert.That(before, Is.InRange(Size * Size * 2 / 5, Size * Size * 3 / 5), "the fault itself: the stone hides its half");
            Assert.AreEqual(Size * Size, now);
        }

        int White(UnityEngine.Camera eye)
        {
            eye.Render();
            RenderTexture was = RenderTexture.active;
            RenderTexture.active = _rt;
            _read.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            _read.Apply();
            RenderTexture.active = was;
            int n = 0;
            foreach (Color32 c in _read.GetPixels32()) if (c.r > 200 && c.g > 200 && c.b > 200) n++;
            return n;
        }
    }
}
