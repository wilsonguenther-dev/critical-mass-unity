using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Art
{
    /// <summary>
    /// The colours of the grown kaiju (one painted body, Art/Kaiju/Grown): its crystals, seams and eyes in one glow or in two, and a
    /// tone for its stone and hide. The mask in the pictures says where; CMToonKaijuLook in CMToonCommon.hlsl does the painting. All
    /// numbers are as an artist reads them off the screen (sRGB), so they go to the shader as plain vectors.
    /// </summary>
    public readonly struct KaijuLook
    {
        /// <summary>rgb the glow, a 1 (0: the crystals stay as painted).</summary>
        public readonly Vector4 Glow;
        /// <summary>rgb the colour of the brightest facets, a 1 (0: they go white).</summary>
        public readonly Vector4 Light;
        /// <summary>rgb a tint of stone and hide, a their saturation.</summary>
        public readonly Vector4 Tone;

        KaijuLook(string glow, string light = null, float r = 1f, float g = 1f, float b = 1f, float saturation = 1f)
        {
            Glow = Plain(glow);
            Light = Plain(light);
            Tone = new Vector4(r, g, b, saturation);
        }

        KaijuLook(KaijuLook crystals, Vector4 tone)
        {
            Glow = crystals.Glow;
            Light = crystals.Light;
            Tone = tone;
        }

        static Vector4 Plain(string hex)
        {
            if (hex == null) return Vector4.zero;
            Color c = ArtMaterials.Hex(hex);
            return new Vector4(c.r, c.g, c.b, 1f);
        }

        /// <summary>Crimson's kaiju: red crystals with amber light in them. Its own two colours; ArtMapping.GlowCrimson stays what it is.</summary>
        public const string CrimsonGlow = "#F5341A", CrimsonLight = "#FFB22E";

        public static readonly KaijuLook Azure = new KaijuLook(null), Crimson = new KaijuLook(CrimsonGlow, CrimsonLight),
            Berserk = new KaijuLook("#EE2CC0", null, 0.92f, 0.82f, 1.04f, 1.05f), Elder = new KaijuLook("#FFD24A"), Grove = new KaijuLook("#86F25A"),
            Brute = new KaijuLook("#FF9A2E", null, 1.16f, 0.9f, 0.84f), Timber = new KaijuLook("#F3DDA8"),
            Mire = new KaijuLook("#9AB0FF", null, 0.84f, 0.93f, 1.14f, 0.95f);

        public static KaijuLook Of(KaijuType type) =>
            type == KaijuType.Grove ? Grove : type == KaijuType.Brute ? Brute : type == KaijuType.Timber ? Timber : type == KaijuType.Mire ? Mire : Elder;

        /// <summary>What it wears: a side shows in the crystals and the type stays in the hide; nobody's kaiju shows its type in both;
        /// a wild one has its own.</summary>
        public static KaijuLook Of(KaijuState state, KaijuType type)
        {
            switch (state)
            {
                case KaijuState.Azure: return new KaijuLook(Azure, Of(type).Tone);
                case KaijuState.Crimson: return new KaijuLook(Crimson, Of(type).Tone);
                case KaijuState.Berserk: return Berserk;
                default: return Of(type);
            }
        }

        /// <summary>The look of a glow colour (ArtMapping.KaijuGlow), for pictures that have no match behind them.</summary>
        public static KaijuLook OfGlow(string glowHex) => glowHex == ArtMapping.GlowAzure ? Azure : glowHex == ArtMapping.GlowCrimson ? Crimson
            : glowHex == ArtMapping.GlowBerserk ? Berserk : Elder;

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
