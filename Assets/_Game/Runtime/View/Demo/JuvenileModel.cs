using CriticalMass.Runtime.View.Art;

namespace CriticalMass.Runtime.View.Demo
{
    /// <summary>The young kaiju's three possible bodies.</summary>
    public enum YoungKaijuBody
    {
        /// <summary>The kaiju from the egg, drawn bigger.</summary>
        Current,
        /// <summary>The new hatchling.</summary>
        Hatchling,
        /// <summary>The new juvenile: a draft until its design is approved.</summary>
        Juvenile,
    }

    /// <summary>
    /// THE ONE PLACE that names the young kaiju's model, its clips, its bones, its size and its ground speed. Swapping in another
    /// model is a change to this file and to nothing else. Clips the model does not have fall back: a turn becomes steps on
    /// the spot, and looking about is done by the head and neck bones.
    /// </summary>
    public static class JuvenileModel
    {
        /// <summary>THE SWITCH: which body it wears. Change this one word to Hatchling or Juvenile.</summary>
        public const YoungKaijuBody Setting = YoungKaijuBody.Juvenile;

        static YoungKaijuBody? _forTests;

        /// <summary>Tests and captures only: another body (null = the setting above).</summary>
        public static void SetForTests(YoungKaijuBody? body) => _forTests = body;

        public static YoungKaijuBody Body => _forTests ?? Setting;

        /// <summary>The model's key in the art catalog.</summary>
        public static string Key => KeyOf(Body);

        public static string KeyOf(YoungKaijuBody body) => body == YoungKaijuBody.Hatchling ? ArtMapping.YoungKaijuHatchling
            : body == YoungKaijuBody.Juvenile ? ArtMapping.YoungKaijuJuvenile : ArtMapping.KaijuHatchling;

        public const string Idle = "Idle", Walk = "Walk", TurnLeft = "TurnLeft", TurnRight = "TurnRight", LookAround = "LookAround", Roar = "Roar";

        /// <summary>All three bodies use these bone names.</summary>
        public const string FootLeft = "Foot_L", FootRight = "Foot_R", Head = "Head", Neck = "Neck";

        /// <summary>How tall it stands in the match, units: between the hatchling (2.2) and the grown kaiju (5.0), and taller than
        /// any fighter.</summary>
        public const float HeightU = 3.5f;

        /// <summary>Ground speed of the Walk clip at the model's own size and rate 1, units per second. 0 = measure it from the
        /// planted feet when the model loads.</summary>
        public static double WalkClipSpeed => WalkClipSpeedOf(Body);
        public static double WalkClipSpeedOf(YoungKaijuBody body) => body == YoungKaijuBody.Hatchling ? 1.00 : body == YoungKaijuBody.Juvenile ? 1.35 : 0;

        /// <summary>How fast the TurnLeft and TurnRight clips turn at rate 1, degrees per second.</summary>
        public static double TurnClipDegPerSec => TurnClipDegPerSecOf(Body);
        public static double TurnClipDegPerSecOf(YoungKaijuBody body) => body == YoungKaijuBody.Juvenile ? 28.64 : 35;

        /// <summary>Its own glow: gold, so it is never taken for the kaiju from the egg (green, a team's colour, or purple). The two
        /// new bodies keep their painted lime and teal crystals; on them gold is the edge light and the marker.</summary>
        public const string Glow = "#FFC83D";
    }
}
