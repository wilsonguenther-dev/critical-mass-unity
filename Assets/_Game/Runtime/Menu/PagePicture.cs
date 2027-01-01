using UnityEngine;
using UnityEngine.Rendering;

namespace CriticalMass.Runtime.Menu
{
    /// <summary>
    /// The picture a page's own little camera draws its fighter into (Barracks, class page, home, results). One door for all of them, because
    /// the picture can be refused: there is no graphics device (a server, the test run without one), or the graphics card has no memory left
    /// for it. A camera left on with such a picture makes the pipeline log errors every frame, on every page and match that follows, for as
    /// long as the camera lives. So: no picture, no camera that draws, and the page shows the painted portrait instead.
    /// </summary>
    public static class PagePicture
    {
        public static bool HasGraphics => SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

        /// <summary>A picture that is really there, or null (nothing is left behind then). samples: 1 = no smoothing.</summary>
        public static RenderTexture Make(string name, int width, int height, int depth, int samples)
        {
            if (!HasGraphics || width <= 0 || height <= 0) return null;
            var rt = new RenderTexture(width, height, depth, RenderTextureFormat.ARGB32) { name = name, antiAliasing = samples };
            if (rt.Create()) return rt;
            Drop(rt);
            Debug.Log("[CM.Page] no room for the picture \"" + name + "\" (" + width + " x " + height + "): the page shows the painted portrait");
            return null;
        }

        /// <summary>Gives a picture back (null is fine; edit mode too).</summary>
        public static void Drop(RenderTexture rt)
        {
            if (rt == null) return;
            rt.Release();
            if (Application.isPlaying) Object.Destroy(rt);
            else Object.DestroyImmediate(rt);
        }
    }
}
