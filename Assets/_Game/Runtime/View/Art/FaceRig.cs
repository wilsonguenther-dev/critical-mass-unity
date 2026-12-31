using UnityEngine;

namespace CriticalMass.Runtime.View.Art
{
    /// <summary>
    /// Which way a moving face's eye and lid bones turn, measured at import (ArtImportPostprocessor.MeasureFaceRig) from the pose
    /// the mesh was built in: for each bone, the fighter's right and up written in that bone's own axes. The meshes import
    /// without a CPU copy, so the game keeps just these numbers. Forward is Right x Up.
    /// </summary>
    public sealed class FaceRig : MonoBehaviour
    {
        /// <summary>The six bones of a moving face, left then right: eyes, upper lids, lower lids.</summary>
        public static readonly string[] Names = { "Eye.L", "Eye.R", "LidUp.L", "LidUp.R", "LidLow.L", "LidLow.R" };

        /// <summary>One entry per name in Names.</summary>
        public Vector3[] Right = new Vector3[0], Up = new Vector3[0];
    }
}
