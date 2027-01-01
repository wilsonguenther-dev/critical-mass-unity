using CriticalMass.Runtime.View;
using CriticalMass.Sim.Grid;
using UnityEngine;

namespace CriticalMass.Runtime.Camera
{
    /// <summary>
    /// The round window that opens in whatever stands before a hidden body (CMFadeVolumes.hlsl draws it): one clean edge, no dots. It
    /// is tied to the body, not to the piece in the way, so it moves with him and never jumps from tree to tree.
    /// </summary>
    public struct FadeWindow
    {
        /// <summary>A fighter's window (u, from the middle of his body), and how much of a piece stays standing on its ground.</summary>
        public const float FighterRadius = 1.25f, Foot = 0.6f;
        /// <summary>Nothing lower than this above the body's own ground is ever cut, whatever the map says.</summary>
        public const float AboveFeet = 0.3f;

        public Vector3 Middle;
        public float Radius, Lowest;

        public static FadeWindow Fighter(double x, double y, double z) => new FadeWindow
        {
            Middle = SimSpace.ToWorld(x, y + 0.95, z), Radius = FighterRadius, Lowest = (float)y + AboveFeet,
        };

        /// <summary>The kaiju's: wide enough for his shoulders and his head.</summary>
        public static FadeWindow Big(double x, double y, double z, double radius, double height) => new FadeWindow
        {
            Middle = SimSpace.ToWorld(x, y + height * 0.5, z), Radius = Mathf.Max((float)radius, (float)height * 0.5f) * 1.2f, Lowest = (float)y + AboveFeet,
        };

        /// <summary>open 0..1 (eased by the caller); keep: how much of a piece stays standing on the ground; owned: only the groves are opened
        /// (third person: stone is StoneGhost's, every other piece goes as a whole, PieceGhost).</summary>
        public void Write(float open, float keep, Vector4[] vol, Vector4[] volY, int slot, bool owned = false)
        {
            open = Mathf.Clamp01(open);
            vol[slot] = new Vector4(Middle.x, Middle.z, Radius * open * (2f - open), owned ? 1f : 0f);
            volY[slot] = new Vector4(Middle.y, Lowest, keep, 0f);
        }

        /// <summary>A piece the lens stands in: all of it but its foot, growing from its middle, and nothing but it (FadeOwner): so the circle may be
        /// wider and higher than the piece, whose leaves sway.</summary>
        public static void WriteWhole(in SeeThroughCylinder c, float open, Vector4[] vol, Vector4[] volY, int slot)
        {
            vol[slot] = new Vector4((float)c.X, (float)-c.Z, ((float)c.R + 0.6f) * Mathf.Clamp01(open), c.Owner);
            volY[slot] = new Vector4((float)c.Y0, (float)c.Y1 + 1f, Foot, 1f);
        }
    }
}
