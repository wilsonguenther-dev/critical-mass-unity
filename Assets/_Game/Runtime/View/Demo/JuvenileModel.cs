using CriticalMass.Runtime.View.Art;

namespace CriticalMass.Runtime.View.Demo
{
    /// <summary>
    /// THE ONE PLACE that names the young kaiju's model, its clips, its bones, its size and its ground speed. Swapping in another
    /// model is a change to this file and to nothing else. Clips the model does not have fall back: a turn becomes steps on
    /// the spot, and looking about is done by the head and neck bones.
    /// </summary>
    public static class JuvenileModel
    {
        /// <summary>The model's key in the art catalog.</summary>
        public const string Key = ArtMapping.KaijuHatchling;

        public const string Idle = "Idle", Walk = "Walk", TurnLeft = "TurnLeft", TurnRight = "TurnRight", LookAround = "LookAround", Roar = "Roar";

        public const string FootLeft = "Foot_L", FootRight = "Foot_R", Head = "Head", Neck = "Neck";

        /// <summary>How tall it stands in the match, units: between the hatchling (2.2) and the grown kaiju (5.0), and taller than
        /// any fighter.</summary>
        public const float HeightU = 3.5f;

        /// <summary>Ground speed of the Walk clip at the model's own size and rate 1, units per second. 0 = measure it from the
        /// planted feet when the model loads.</summary>
        public const double WalkClipSpeed = 0;

        /// <summary>How fast the TurnLeft and TurnRight clips turn at rate 1, degrees per second.</summary>
        public const double TurnClipDegPerSec = 35;

        /// <summary>Its own glow: gold, so it is never taken for the kaiju from the egg (green, a team's colour, or purple).</summary>
        public const string Glow = "#FFC83D";
    }
}
