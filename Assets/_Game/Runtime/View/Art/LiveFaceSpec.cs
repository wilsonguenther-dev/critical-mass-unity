using UnityEngine;

namespace CriticalMass.Runtime.View.Art
{
    /// <summary>
    /// The moving face of a model (its _Face mesh, drawn with the _Near body in place of _LOD0): its picture and how far its lids go.
    /// An expression's lids are (upper, lower, tilt): 0 open and 1 closed for the first two; tilt leans the lids toward the nose.
    /// The numbers are the ones the faces were made with (Art/_source~/new_models/faces.py).
    /// </summary>
    public sealed class LiveFaceSpec
    {
        /// <summary>Longest side of a face picture, in texels.</summary>
        public const int PictureMax = 512;
        /// <summary>The three expressions, as blend shapes of the _Face mesh.</summary>
        public const string EffortShape = "effort", HurtShape = "hurt", CheerShape = "cheer";
        /// <summary>Degrees the upper lids lean at tilt 1 (the lower ones lean 0.3 of that).</summary>
        public const float TiltDeg = 13f, LowerTiltShare = 0.3f;

        /// <summary>Resources path of the face's own picture.</summary>
        public string Picture;
        /// <summary>Degrees that close the upper and the lower lid.</summary>
        public float UpperDeg, LowerDeg;
        public Vector3 Effort, Cheer, Hurt = new Vector3(1f, 1f, 0f);
    }

    /// <summary>One moment of a moving face. Eyes in degrees (right and down are positive), lids 0 open to 1 closed, shapes 0 to 1.</summary>
    public struct FacePose
    {
        public float LookRight, LookDown;
        public float Upper, Lower, Tilt;
        public float Effort, Hurt, Cheer;
    }
}
