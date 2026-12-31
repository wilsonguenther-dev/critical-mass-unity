using System;

namespace CriticalMass.Runtime.Audio.Sound
{
    /// <summary>
    /// The quiet sounds of a place, one at a time: the waterfall, the hill or the leaves, whichever is strongest where the player
    /// looks. They share the voice the water always had: the old one sinks, then the new one rises. Pure; the director feeds it.
    /// </summary>
    public sealed class NearBeds
    {
        public const int Water = 0, Hill = 1, Leaves = 2, Count = 3;
        /// <summary>A new place must be this much stronger than the one playing; sinking and rising take this long.</summary>
        public const float Clearly = 1.3f, FadeSeconds = 0.7f;

        /// <summary>The bed playing now (-1 = none yet) and how far it is up, 0 to 1.</summary>
        public int Now { get; private set; } = -1;
        public float Level { get; private set; }

        public void Reset() { Now = -1; Level = 0f; }

        /// <summary>gains: how strong each bed would be here. Returns the level of the bed playing now, before the ducks.</summary>
        public float Step(float[] gains, float dt)
        {
            int best = 0;
            for (int i = 1; i < Count; i++) if (gains[i] > gains[best]) best = i;
            float step = Math.Max(0f, dt) / FadeSeconds;
            if (Now < 0) Now = best;
            bool leave = best != Now && gains[best] > gains[Now] * Clearly && gains[best] > 0.002f;
            Level = leave ? Math.Max(0f, Level - step) : Math.Min(1f, Level + step);
            if (leave && Level <= 0f) Now = best;
            return gains[Now] * Level;
        }

        /// <summary>The wind is a little stronger toward the rim of the island: 1 inside, up to 1.7 at the edge (r = how far out, 0 to 1).</summary>
        public static float RimWind(double r) => 1f + 0.7f * (float)Math.Max(0, Math.Min(1, (r - 0.55) / 0.4));
    }
}
