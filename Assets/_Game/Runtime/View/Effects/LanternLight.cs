using CriticalMass.Runtime.View.Art;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Effects
{
    /// <summary>
    /// The light of the new Healer's lantern in her own swing: it grows while the lantern is up over her head, is fullest on the hit and
    /// falls back. From above she was a white head with a small arm; the light says who is about to strike. It only reads the match.
    /// </summary>
    public static class LanternLight
    {
        /// <summary>The light of the lantern's own glass, warm and nobody's team colour.</summary>
        public static readonly Color32 Warm = new Color32(255, 214, 112, 255), Core = new Color32(255, 246, 214, 255);
        /// <summary>How wide it is at the press and at the hit (u), how strong at the press (share), and how long it takes to fall back (real seconds).</summary>
        public const float SmallRadius = 0.20f, FullRadius = 0.52f, First = 0.25f, FallSeconds = 0.22f;
        /// <summary>The white middle: its size against the whole, and how strong the two are at the hit.</summary>
        public const float CoreShare = 0.42f, WarmAlpha = 0.72f, CoreAlpha = 0.95f;

        /// <summary>How much light, 0..1 (pure). sincePress and windup in real seconds; pending: the swing is still on its way to the hit.
        /// A swing that was knocked out of her hands gives none.</summary>
        public static float Amount(double sincePress, double windup, bool pending)
        {
            if (!(windup > 0) || !(sincePress >= 0)) return 0f;
            if (sincePress < windup) return pending ? Mathf.Lerp(First, 1f, (float)(sincePress / windup)) : 0f;
            float left = 1f - (float)((sincePress - windup) / FallSeconds);
            return left <= 0f ? 0f : left * left;
        }

        public static float Radius(float amount) => Mathf.Lerp(SmallRadius, FullRadius, amount);

        /// <summary>Alpha of a part at this much light; under reduced flashing it stays under the cue's own cap.</summary>
        public static float Alpha(float most, float amount, bool reduceFlashing) =>
            reduceFlashing ? Mathf.Min(most * amount, SwingTelegraph.ReducedEdgeCap) : most * amount;

        /// <summary>She swings a lantern of her own: the new model's, hanging on its own bone.</summary>
        public static bool Has(ModelSpec spec) => spec != null && spec.Key == ArtMapping.HealerNew;

        /// <summary>Real seconds since the press of the swing this fighter last made.</summary>
        public static double Since(Actor a, int tick, double alpha, double tickSeconds) => a.SwingTick <= 0 ? -1 : (tick - a.SwingTick + alpha) * tickSeconds;
    }
}
