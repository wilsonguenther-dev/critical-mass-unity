using System;
using CriticalMass.Runtime.View.Dressing;
using UnityEngine;

namespace CriticalMass.Runtime.Camera
{
    /// <summary>
    /// Whose a pixel is. A cut made for one tree, bush, crystal or barrel takes only what belongs to it: a whole piece that goes is known by its
    /// number, which every vertex of the scenery groups carries (UV3.w, WorldView; read by CMToon.shader), and a third-person window opens only
    /// things that have a number at all. Stone, ground, bridges and cliffs have none, so no cut ever reaches them (see-through stone is
    /// StoneGhost). The number comes from the piece's place and name, so it is the same wherever it is asked for. Pure.
    /// </summary>
    public static class FadeOwner
    {
        /// <summary>Nobody's: never cut for a piece. Grove: drawn with the effects' shader, which knows no numbers.</summary>
        public const float None = 0f, Grove = -1f;

        /// <summary>The dressing that stands solid in the camera's way (the walkable surface, decals, edges, lights and the sky are not).</summary>
        public static bool Solid(in WorldPlacement p) =>
            !p.Surface && p.Cat != null && (p.Cat == "tree" || p.Cat == "rock_big" || p.Cat == "crystal" || p.Cat == "landmark" || p.Cat == "decor"
                                            || p.Cat == "dress_tall" || p.Cat == "small_tall" || p.Cat == "small" || p.Cat == "base" || p.Cat == "struct" || p.Cat == "deco");

        /// <summary>This piece's number: whole, from 4 up, exact in a float; None for stone and for what never stands in the way.</summary>
        public static float Of(in WorldPlacement p)
        {
            if (!Solid(p) || StoneShape.Is(p)) return None;
            Vector3 at = p.Matrix.MultiplyPoint3x4(Vector3.zero);
            int x = Math.Max(0, Math.Min(2046, (int)Math.Floor((at.x + 16f) * 8f))) + 1, z = Math.Max(0, Math.Min(1023, (int)Math.Floor((16f - at.z) * 8f)));
            int name = 0;
            for (int i = 0; p.Piece != null && i < p.Piece.Length; i++) name = (name * 31 + p.Piece[i]) & 0xffff;
            return (z * 2048 + x) * 4 + ((name ^ name >> 4 ^ name >> 9) & 3);
        }

        public static bool Has(float owner) => owner > 1.5f || owner < -0.5f;

        /// <summary>Does this volume (as sent to the shaders) cut a point of a thing with this number? feet: how high over the ground. CMFadeWindows in
        /// CMFadeVolumes.hlsl is the same.</summary>
        public static bool Cuts(Vector4 vol, Vector4 volY, Vector3 p, float over, Vector3 lens, float owner)
        {
            if (volY.w > 0.5f)
            {
                if (!Has(owner) || Math.Abs(owner - vol.w) > 0.5f) return false;
                float dx = p.x - vol.x, dz = p.z - vol.y;
                return dx * dx + dz * dz < vol.z * vol.z && p.y >= volY.x && p.y <= volY.y && over > volY.z;
            }
            if (vol.w > 0.5f && !Has(owner) || vol.z <= 0f || p.y < volY.y || over < volY.z) return false;
            Vector3 s = new Vector3(vol.x, volY.x, vol.y) - lens, d = p - lens;
            float far = s.magnitude, t = Vector3.Dot(d, s) / Math.Max(far * far, 1e-4f);
            return t > 0f && (1f - t) * far >= 0.55f && (lens + s * t - p).magnitude / t < vol.z;
        }
    }
}
