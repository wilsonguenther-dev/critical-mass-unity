using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Art
{
    /// <summary>
    /// The colours of the grown kaiju (one painted body, Art/Kaiju/Grown). Azure's wears the pictures as they
    /// were painted: cyan crystals and seams, a lime crown and moss, dark stone. Crimson's has its cyan painted red, so it is not taken
    /// for Azure's, and with LimeWhenNobodys nobody's and a wild one have it lime: the cyan is Azure's alone. Corruption (purple seams and eyes) comes on top. CMToonKaijuLook in CMToonCommon.hlsl does the painting.
    /// All numbers are as an artist reads them off the screen (sRGB), so they go to the shader as plain vectors.
    /// </summary>
    public readonly struct KaijuLook
    {
        /// <summary>rgb the colour the cyan crystals and seams take, a 1 (0: they stay as painted).</summary>
        public readonly Vector4 Glow;
        /// <summary>rgb the colour of the brightest facets, a 1 (0: they go white).</summary>
        public readonly Vector4 Light;
        /// <summary>rgb a tint of stone and hide, a their saturation. One = as painted, for every look.</summary>
        public readonly Vector4 Tone;

        KaijuLook(string glow, string light)
        {
            Glow = Plain(glow);
            Light = Plain(light);
            Tone = Vector4.one;
        }

        static Vector4 Plain(string hex)
        {
            if (hex == null) return Vector4.zero;
            Color c = ArtMaterials.Hex(hex);
            return new Vector4(c.r, c.g, c.b, 1f);
        }

        /// <summary>Crimson's kaiju: red crystals with amber light in them. Its own two colours; ArtMapping.GlowCrimson stays what it is.</summary>
        public const string CrimsonGlow = "#F5341A", CrimsonLight = "#FFB22E";

        public static readonly KaijuLook Painted = new KaijuLook(null, null), Crimson = new KaijuLook(CrimsonGlow, CrimsonLight);

        /// <summary>THE SWITCH for the crystals of a kaiju that belongs to nobody, grown or young. true: lime, because blue means Azure on every other
        /// part of the screen (the owners' yes, 2026-12-31). false, or a film with -without limeCrystals: as painted, cyan.</summary>
        public const bool LimeWhenNobodys = true;

        static bool? _limeForTests;
        public static bool Lime => _limeForTests ?? LimeWhenNobodys;
        /// <summary>A baby in this state has lime crystals, and so has its picture: it is on nobody's side and the switch is on. (The fear of a wild one turns
        /// them purple; the grown wild one is purple by itself, see Of.)</summary>
        public static bool IsLime(KaijuState state) => Lime && state != KaijuState.Azure && state != KaijuState.Crimson;
        /// <summary>Tests and captures only (null = the switch decides).</summary>
        public static void SetLimeForTests(bool? on) => _limeForTests = on;

        /// <summary>THE SWITCH for the baby of a corrupted egg. true: a worried face, purple crystals and eyes, and its own small picture for a
        /// wild one (the owners' yes, 2026-12-31). false, or a film with -without frightenedBaby: the same happy lime baby whatever the corruption.</summary>
        public const bool FrightenedBaby = true;

        static bool? _fearForTests;
        public static bool Fear => _fearForTests ?? FrightenedBaby;
        /// <summary>Tests and captures only (null = the switch decides).</summary>
        public static void SetFearForTests(bool? on) => _fearForTests = on;

        /// <summary>How purple the baby's crystals are for a corruption of 0 to 1: none up to a half, all at two thirds, as its face (pure).</summary>
        public static float Purple(double corruption) => Mathf.Clamp01((float)((corruption - 0.5) * 6.0));

        /// <summary>Only the purple of the baby, in a block that holds its other colours: it is not the painted body (x stays 0).</summary>
        public static void SetFear(MaterialPropertyBlock b, float purple) => b.SetVector(OnId, new Vector4(0f, Mathf.Clamp01(purple), 0f, 0f));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay()
        {
            _limeForTests = Game.FilmLooks.InUse(LimeWhenNobodys, Game.FilmLooks.Lime);
            _fearForTests = Game.FilmLooks.InUse(FrightenedBaby, Game.FilmLooks.Fear);
        }

        /// <summary>Nobody's crystals: the lime of its own crown and eyes, with pale light in them.</summary>
        public const string NobodysGlow = ArtMapping.GlowNeutral, NobodysLight = "#F4FF9E";
        public static readonly KaijuLook Nobodys = new KaijuLook(NobodysGlow, NobodysLight);

        /// <summary>The wild one's crystals: purple, as its baby's, its bar and its picture. Lime is food in this game, and nobody's.</summary>
        public const string WildGlow = "#9A35F0", WildLight = "#E3B4FF";
        public static readonly KaijuLook Wild = new KaijuLook(WildGlow, WildLight);

        /// <summary>What it wears. Its type does not show in its colours.</summary>
        public static KaijuLook Of(KaijuState state) => state == KaijuState.Crimson ? Crimson : !Lime || state == KaijuState.Azure ? Painted : state == KaijuState.Berserk ? Wild : Nobodys;

        /// <summary>The look of a glow colour (ArtMapping.KaijuGlow), for pictures that have no match behind them.</summary>
        public static KaijuLook OfGlow(string glowHex) => glowHex == ArtMapping.GlowCrimson ? Crimson : !Lime || glowHex == ArtMapping.GlowAzure ? Painted : glowHex == ArtMapping.GlowBerserk ? Wild : Nobodys;

        /// <summary>The light in the egg while it leans to Azure (HatchMoment): the painted cyan, said as two colours so it can change into another look.</summary>
        public static readonly KaijuLook Azures = new KaijuLook("#27B6F5", "#E2F8FF");

        /// <summary>The light in an egg that will be wild (HatchMoment): pale violet, lighter than the purple ground round it.</summary>
        public static readonly KaijuLook Wilds = new KaijuLook("#DDB6FF", "#FFF6FF");

        /// <summary>Only the two crystal colours, in a block that already holds the look.</summary>
        public static void SetCrystals(MaterialPropertyBlock b, Vector4 glow, Vector4 light)
        {
            b.SetVector(GlowId, glow);
            b.SetVector(LightId, light);
        }

        static readonly int OnId = Shader.PropertyToID("_KaijuLook"), GlowId = Shader.PropertyToID("_KaijuLookGlow"),
            LightId = Shader.PropertyToID("_KaijuLookLight"), ToneId = Shader.PropertyToID("_KaijuLookTone");

        /// <summary>x 1: the painted body. y: corruption, 0 to 1.</summary>
        static Vector4 On(float corruption) => new Vector4(1f, Mathf.Clamp01(corruption), 0f, 0f);

        public void Apply(Material m, float corruption = 0f)
        {
            m.SetVector(OnId, On(corruption));
            m.SetVector(GlowId, Glow);
            m.SetVector(LightId, Light);
            m.SetVector(ToneId, Tone);
        }

        /// <summary>Only the crystals, for the young ones: they are not the painted body with its light and corruption pictures.</summary>
        public void ApplyCrystals(Material m)
        {
            m.SetVector(GlowId, Glow);
            m.SetVector(LightId, Light);
        }

        public void Apply(MaterialPropertyBlock b, float corruption)
        {
            b.SetVector(OnId, On(corruption));
            b.SetVector(GlowId, Glow);
            b.SetVector(LightId, Light);
            b.SetVector(ToneId, Tone);
        }

        /// <summary>Only the corruption, in a block that already holds the look.</summary>
        public static void SetCorruption(MaterialPropertyBlock b, float corruption) => b.SetVector(OnId, On(corruption));
    }
}
