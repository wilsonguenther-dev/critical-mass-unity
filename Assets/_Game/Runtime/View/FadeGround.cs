using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;

namespace CriticalMass.Runtime.View
{
    /// <summary>
    /// The ground's height, one number per cell, for the scenery shaders (CMFadeVolumes.hlsl): the window that opens before a hidden
    /// fighter or the kaiju cuts only what stands ON the ground, never the ground or an island's side. A raised square counts as ground too.
    /// </summary>
    public static class FadeGround
    {
        static readonly int TexId = Shader.PropertyToID("_CMGroundTex"), InfoId = Shader.PropertyToID("_CMGroundInfo");
        static Texture2D _tex;
        static ushort[] _half;

        /// <summary>The height kept for a cell: the highest ground of it and the cells beside it, so a terrace's side and an island's
        /// hanging edge count as ground and are never opened. lift: raised squares, step high each (null: none).</summary>
        public static float Top(int width, int height, byte[] cells, double[] h01, sbyte[] lift, double step, int cx, int cz)
        {
            float top = -100f;
            for (int z = Mathf.Max(0, cz - 1); z <= Mathf.Min(height - 1, cz + 1); z++)
            for (int x = Mathf.Max(0, cx - 1); x <= Mathf.Min(width - 1, cx + 1); x++)
            {
                int i = z * width + x;
                if (cells[i] == Cell.Void) continue;
                float h = (h01 != null ? (float)h01[i] : 0f) + (lift != null && lift[i] > 0 ? (float)(lift[i] * step) : 0f);
                if (h > top) top = h;
            }
            return top > -99f ? top : 0f;
        }

        /// <summary>With the map, and again on the frame a square changes (the texture and its numbers are kept, nothing is allocated).</summary>
        public static void Sync(MapDef map)
        {
            if (map == null || map.Cells == null) return;
            int w = map.Width, h = map.Height;
            if (_half == null || _half.Length != w * h) _half = new ushort[w * h];
            bool fresh = _tex == null || _tex.width != w || _tex.height != h, changed = fresh;
            for (int z = 0; z < h; z++)
            for (int x = 0; x < w; x++)
            {
                ushort v = Mathf.FloatToHalf(Top(w, h, map.Cells, map.Height01, map.Lift, map.LiftStepU, x, z));
                if (_half[z * w + x] == v) continue;
                _half[z * w + x] = v;
                changed = true;
            }
            if (!changed) return;
            if (fresh)
            {
                if (_tex != null) { if (Application.isPlaying) Object.Destroy(_tex); else Object.DestroyImmediate(_tex); }
                _tex = new Texture2D(w, h, TextureFormat.RHalf, false, true)
                {
                    name = "CM Ground Height", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
                };
            }
            _tex.SetPixelData(_half, 0);
            _tex.Apply(false, false);
            Shader.SetGlobalTexture(TexId, _tex);
            Shader.SetGlobalVector(InfoId, new Vector4(w, h, 1f, 0f));
        }
    }
}
