using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View
{
    /// <summary>
    /// Which squares of the painted world's bridges are dug out or mended, as one small map-sized texture the scenery shader reads
    /// (CMDugBridge.hlsl): the deck is cut there at once, whatever bridge model lies on the square, instead of waiting for (or
    /// needing) a new plan of the world. <see cref="TerrainEditMesh"/> draws the torn boards and the dark drop in the hole, and the
    /// new boards when it is put back. View only: it reads the cells, never writes them. The texture and its numbers are made
    /// with the map (behind the loading screen); a dig only writes into them.
    /// </summary>
    public static class DugBridges
    {
        public enum State : byte { Whole = 0, Hole = 1, Mended = 2 }

        /// <summary>Added to a deck's height before it is stored, so 0 can mean "whole" (heights run from about -2 to 10).</summary>
        public const float HeightZero = 16f;
        /// <summary>The slice of the world round the deck's top that is cut (u below, u above): boards and bearers go, ropes and posts stay.</summary>
        public const float CutBelow = 0.55f, CutAbove = 0.14f;
        /// <summary>The cut's edge wanders this far to either side of the square's edge, board by board (u).</summary>
        public const float Ragged = 0.09f;

        static readonly int TexId = Shader.PropertyToID("_CMDugTex"), InfoId = Shader.PropertyToID("_CMDugInfo");
        static Texture2D _tex;
        static ushort[] _half = new ushort[0];
        static int _w, _h;

        /// <summary>Squares cut now (holes and mended ones), and how often the texture was sent (tests, captures).</summary>
        public static int Cut { get; private set; }
        public static int Uploads { get; private set; }

        /// <summary>What a cell is to the bridge that was painted there. Pure: the texture, the edit mesh and the tests share it.</summary>
        public static State Of(byte pristine, byte current)
        {
            if (pristine != Cell.Bridge || current == Cell.Bridge) return State.Whole;
            if (current == Cell.Void) return State.Hole;
            if (TerrainEditMesh.IsFallen(pristine, current)) return State.Whole;   // the pillar lies on it: uncut, the deck runs on under the stones
            return TerrainEdits.Land(current) ? State.Mended : State.Whole;
        }

        /// <summary>Follow the cells. Sends the texture only when a square changed; allocates only when the map's size changes.</summary>
        public static void Sync(int width, int height, byte[] cells, double[] h01, byte[] pristine)
        {
            int n = width * height;
            bool made = _tex == null || _w != width || _h != height;
            if (made)
            {
                if (_tex != null) { if (Application.isPlaying) Object.Destroy(_tex); else Object.DestroyImmediate(_tex); }
                _w = width; _h = height;
                _half = new ushort[n];
                _tex = new Texture2D(width, height, TextureFormat.RHalf, false, true)
                {
                    name = "CM Dug Bridges", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
                };
            }
            bool changed = made;
            Cut = 0;
            for (int i = 0; i < n; i++)
            {
                ushort v = 0;
                if (pristine != null && Of(pristine[i], cells[i]) != State.Whole)
                {
                    v = Mathf.FloatToHalf(HeightZero + (h01 != null ? (float)h01[i] : 0f));
                    Cut++;
                }
                if (_half[i] == v) continue;
                _half[i] = v;
                changed = true;
            }
            if (changed)
            {
                _tex.SetPixelData(_half, 0);
                _tex.Apply(false, false);
                Uploads++;
            }
            Shader.SetGlobalTexture(TexId, _tex);
            Shader.SetGlobalVector(InfoId, new Vector4(width, height, Cut, 0f));
        }

        /// <summary>No map: nothing is cut (the menus' own scenes).</summary>
        public static void Clear() => Shader.SetGlobalVector(InfoId, Vector4.zero);

        /// <summary>The value the shader reads for a cell (tests): 0 whole, else the deck's height plus <see cref="HeightZero"/>.</summary>
        public static float At(int cx, int cz) => cx < 0 || cz < 0 || cx >= _w || cz >= _h ? 0f : Mathf.HalfToFloat(_half[cz * _w + cx]);
    }
}
