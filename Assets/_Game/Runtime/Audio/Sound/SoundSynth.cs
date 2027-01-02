using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace CriticalMass.Runtime.Audio.Sound
{
    /// <summary>The oscillator or noise source of one synth layer.</summary>
    public enum Wave : byte { Sine, Triangle, Square, Saw, Noise, Brown, Crackle }

    /// <summary>
    /// One layer of a procedural sound: a source (oscillator with an exponential pitch sweep, white or brown noise, or a
    /// crackle of random impulses), an attack / exponential-decay envelope, an optional amplitude wobble, an optional swept
    /// resonance, and one-pole low-pass (swept) and high-pass filters. Times are seconds, frequencies Hz.
    /// </summary>
    public struct SynthLayer
    {
        public Wave Wave;
        public float Start, Length;
        /// <summary>Pitch sweep start and end (Hz). For Crackle, F0 is impulses per second and F1 is unused.</summary>
        public float F0, F1;
        /// <summary>Linear attack seconds, then exponential decay with this time constant (seconds; 0 = hold).</summary>
        public float Attack, Decay;
        public float Gain;
        /// <summary>Low-pass cutoff sweep (Hz; 0 = open) and high-pass cutoff (Hz; 0 = off).</summary>
        public float Lp0, Lp1, Hp;
        /// <summary>Vibrato depth (fraction of the pitch) and rate (Hz).</summary>
        public float Fm, FmRate;
        /// <summary>Amplitude wobble depth (0..1) and rate (Hz): wind gusts, tremolo.</summary>
        public float Am, AmRate;
        /// <summary>Resonance: a band-pass with its middle sweeping from Bp0 to Bp1 (Hz; 0 = off), Q wide (1) to narrow (8), level 1 at
        /// the middle. A saw through two or three of them is a throat; noise through one is stone, wood or leaves.</summary>
        public float Bp0, Bp1, Q;
    }

    /// <summary>A named recipe: the layers, total length, whether it loops, and a soft-clip drive (0 = none).</summary>
    public sealed class SynthRecipe
    {
        public string Id;
        public float Length;
        public bool Loop;
        public float Drive;
        public SynthLayer[] Layers;
    }

    /// <summary>
    /// A small deterministic synthesiser (no third-party code, no files): every cue that has no recorded sound is rendered
    /// from a recipe once, at load, and cached as an AudioClip. The same recipe and variant always produce the same
    /// samples on every machine (integer xorshift noise seeded from the recipe id, no System.Random, no time). Variants
    /// nudge pitch and length a few percent and reseed the noise, so a cue never repeats the exact same waveform twice in
    /// a row. Rendering allocates (at load only); playing never does.
    /// </summary>
    public static class SoundSynth
    {
        public const int SampleRate = 24000;
        public const float PeakTarget = 0.89f;
        /// <summary>Loop recipes blend their tail into their head over this many seconds (seamless loops).</summary>
        public const float LoopBlend = 0.25f;

        private static readonly Dictionary<long, AudioClip> _clips = new Dictionary<long, AudioClip>();

        /// <summary>Clips rendered since start (tests, load report).</summary>
        public static int Rendered => _clips.Count;

        /// <summary>FNV-1a 32 of a string (stable across runs and platforms).</summary>
        public static uint Fnv(string s)
        {
            uint h = 2166136261u;
            if (s == null) return h;
            for (int i = 0; i < s.Length; i++)
            {
                h ^= s[i];
                h *= 16777619u;
            }
            return h;
        }

        /// <summary>Deterministic 0..1 from a seed and a channel.</summary>
        public static float Unit(uint seed, uint channel)
        {
            uint h = seed ^ (channel * 0x9E3779B1u);
            h ^= h >> 16; h *= 0x7FEB352Du; h ^= h >> 15; h *= 0x846CA68Bu; h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777215f;
        }

        /// <summary>Renders recipe r, variant v, at the given rate (pure; allocates the result).</summary>
        public static float[] Render(SynthRecipe r, int variant, int sampleRate = SampleRate)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            uint seed = Fnv(r.Id) ^ ((uint)variant * 0x632BE5ABu + 0x5BD1E995u);
            // Variant 0 is the recipe as written; others drift pitch by up to 6% and length by up to 4%.
            float pitch = variant == 0 ? 1f : 1f + (Unit(seed, 1) * 2f - 1f) * 0.06f;
            float stretch = variant == 0 || r.Loop ? 1f : 1f + (Unit(seed, 2) * 2f - 1f) * 0.04f;
            float length = Mathf.Max(0.02f, r.Length * stretch);
            int n = Mathf.Max(1, Mathf.RoundToInt(length * sampleRate));
            int blend = r.Loop ? Mathf.Min(n / 2, Mathf.RoundToInt(LoopBlend * sampleRate)) : 0;
            var buf = new float[n + blend];
            if (r.Layers != null)
                for (int k = 0; k < r.Layers.Length; k++)
                    AddLayer(buf, r.Layers[k], sampleRate, pitch, stretch, seed + (uint)k * 0x27D4EB2Fu, r.Loop);

            if (r.Drive > 0f)
            {
                float norm = 1f / (float)Math.Tanh(r.Drive);
                for (int i = 0; i < buf.Length; i++)
                {
                    float x = buf[i] * r.Drive;
                    buf[i] = (x > 0.01f || x < -0.01f ? (float)Math.Tanh(x) : x) * norm;   // near zero the curve is a straight line
                }
            }

            float[] outp;
            if (blend > 0)
            {
                outp = new float[n];
                Array.Copy(buf, outp, n);
                for (int i = 0; i < blend; i++)
                {
                    float t = (float)i / blend;
                    outp[i] = buf[n + i] * (1f - t) + buf[i] * t;
                }
            }
            else outp = buf;

            float peak = 0f;
            for (int i = 0; i < outp.Length; i++)
            {
                float a = outp[i] < 0 ? -outp[i] : outp[i];
                if (a > peak) peak = a;
            }
            if (peak > 1e-6f)
            {
                float g = PeakTarget / peak;
                for (int i = 0; i < outp.Length; i++) outp[i] *= g;
            }
            if (!r.Loop)
            {
                // 4 ms fade at both ends: no click whatever the layers do.
                int f = Mathf.Min(outp.Length / 2, sampleRate / 250);
                for (int i = 0; i < f; i++)
                {
                    float t = (float)i / f;
                    outp[i] *= t;
                    outp[outp.Length - 1 - i] *= t;
                }
            }
            return outp;
        }

        private static void AddLayer(float[] buf, in SynthLayer l, int sr, float pitch, float stretch, uint seed, bool loop)
        {
            int start = Mathf.Clamp(Mathf.RoundToInt(l.Start * stretch * sr), 0, buf.Length);
            float len = l.Length > 0 ? l.Length * stretch : buf.Length / (float)sr - l.Start * stretch;
            int count = Mathf.Clamp(Mathf.RoundToInt(len * sr), 0, buf.Length - start);
            if (count <= 0) return;
            uint rng = seed | 1u;
            double phase = Unit(seed, 7);
            float f0 = Mathf.Max(0.01f, l.F0 * pitch), f1 = Mathf.Max(0.01f, (l.F1 > 0 ? l.F1 : l.F0) * pitch);
            float lp0 = l.Lp0 > 0 ? l.Lp0 : 0f, lp1 = l.Lp1 > 0 ? l.Lp1 : lp0;
            double twoPiOverSr = 2.0 * Math.PI / sr, perSample = 1.0 / sr;
            float lpY = 0f, hpY = 0f, hpX = 0f, brown = 0f, crackle = 0f, alpha = 1f, hpA = 0f;
            if (l.Hp > 0f) { double rc = 1.0 / (2.0 * Math.PI * l.Hp); hpA = (float)(rc / (rc + 1.0 / sr)); }
            float crackleDecay = (float)Math.Exp(-1.0 / (0.004 * sr));
            float fadeTail = 0.005f * sr;
            // The resonance: a trapezoidal state-variable filter, its middle moved every 32 samples.
            float bp0 = l.Bp0 > 0 ? l.Bp0 : 0f, bp1 = l.Bp1 > 0 ? l.Bp1 : bp0, bpK = l.Q > 0 ? 1f / l.Q : 1f, ic1 = 0f, ic2 = 0f, a1 = 0f, a2 = 0f, a3 = 0f;
            // The decay, the vibrato and the wobble step by a constant factor or turn: no Exp, Sin or Cos per sample.
            double decayStep = l.Decay > 0f ? Math.Exp(-1.0 / (l.Decay * (double)sr)) : 1.0, decay = -1.0;
            double fmC = 1.0, fmS = 0.0, fmDc = Math.Cos(twoPiOverSr * l.FmRate), fmDs = Math.Sin(twoPiOverSr * l.FmRate);
            double amC = 1.0, amS = 0.0, amDc = Math.Cos(twoPiOverSr * l.AmRate), amDs = Math.Sin(twoPiOverSr * l.AmRate);
            // Exponential sweep by a constant per-sample ratio (no Pow per sample).
            double freq = f0, ratio = count > 1 ? Math.Pow(f1 / f0, 1.0 / (count - 1)) : 1.0;
            float step = 1f / sr, share = count > 1 ? 1f / (count - 1) : 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i * step;
                float x;
                switch (l.Wave)
                {
                    case Wave.Noise: x = Noise(ref rng); break;
                    case Wave.Brown:
                        brown = (brown + 0.02f * Noise(ref rng)) / 1.02f;
                        x = brown * 3.5f;
                        break;
                    case Wave.Crackle:
                        crackle *= crackleDecay;
                        if ((Next(ref rng) & 0xFFFFFF) / 16777215f < l.F0 / sr)
                            crackle = (Noise(ref rng) < 0 ? -1f : 1f) * (0.4f + 0.6f * ((Next(ref rng) & 0xFFFF) / 65535f));
                        x = crackle;
                        break;
                    default:
                    {
                        double f = freq;
                        freq *= ratio;
                        if (l.Fm > 0f)
                        {
                            f *= 1.0 + l.Fm * fmS;
                            double c = fmC * fmDc - fmS * fmDs;
                            fmS = fmS * fmDc + fmC * fmDs;
                            fmC = c;
                        }
                        phase += f * perSample;
                        if (phase >= 1.0) phase -= Math.Floor(phase);
                        x = Osc(l.Wave, (float)phase);
                        break;
                    }
                }
                if (bp0 > 0f)
                {
                    if ((i & 31) == 0 && (i == 0 || bp1 != bp0))
                    {
                        double g = Math.Tan(Math.PI * Math.Min(bp0 * Math.Pow(bp1 / bp0, i * share), sr * 0.45) / sr);
                        a1 = (float)(1.0 / (1.0 + g * (g + bpK)));
                        a2 = (float)(g * a1);
                        a3 = (float)(g * a2);
                    }
                    float v3 = x - ic2, v1 = a1 * ic1 + a2 * v3, v2 = ic2 + a2 * ic1 + a3 * v3;
                    ic1 = 2f * v1 - ic1;
                    ic2 = 2f * v2 - ic2;
                    x = v1 * bpK;
                }
                if (lp0 > 0f)
                {
                    if ((i & 31) == 0 && (i == 0 || lp1 != lp0))
                    {
                        double fc = lp0 * Math.Pow(lp1 / lp0, i * share);
                        alpha = (float)(1.0 - Math.Exp(-twoPiOverSr * Math.Min(fc, sr * 0.45)));
                    }
                    lpY += alpha * (x - lpY);
                    x = lpY;
                }
                if (hpA > 0f)
                {
                    float y = hpA * (hpY + x - hpX);
                    hpX = x;
                    hpY = y;
                    x = y;
                }
                float env;
                if (loop && l.Attack <= 0f && l.Decay <= 0f) env = 1f;
                else
                {
                    if (l.Attack > 0f && t < l.Attack) env = t / l.Attack;
                    else if (l.Decay > 0f)
                    {
                        decay = decay < 0.0 ? Math.Exp(-(t - l.Attack) / l.Decay) : decay * decayStep;
                        env = (float)decay;
                        // Rung out (under -100 dB): the rest of the layer is silence, not work.
                        if (!loop && decay * l.Gain < 1e-5) return;
                    }
                    else env = 1f;
                    if (!loop) env *= Mathf.Min(1f, (count - i) / fadeTail);
                }
                if (l.Am > 0f)
                {
                    env *= 1f - l.Am * 0.5f * (1f - (float)amC);
                    double c = amC * amDc - amS * amDs;
                    amS = amS * amDc + amC * amDs;
                    amC = c;
                }
                buf[start + i] += x * env * l.Gain;
            }
        }

        private static uint Next(ref uint s)
        {
            s ^= s << 13;
            s ^= s >> 17;
            s ^= s << 5;
            return s;
        }

        private static float Noise(ref uint s) => (Next(ref s) & 0xFFFFFF) / 8388607.5f - 1f;

        private const int SineSize = 2048;
        private static readonly float[] SineTable = MakeSine();

        private static float[] MakeSine()
        {
            var t = new float[SineSize + 1];
            for (int i = 0; i <= SineSize; i++) t[i] = (float)Math.Sin(2.0 * Math.PI * i / SineSize);
            return t;
        }

        private static float Osc(Wave w, float p)
        {
            switch (w)
            {
                case Wave.Triangle: return p < 0.5f ? 4f * p - 1f : 3f - 4f * p;
                case Wave.Square: return p < 0.5f ? 0.8f : -0.8f;
                case Wave.Saw: return 2f * p - 1f;
                default:
                {
                    // A table read between its two nearest entries: exact to one part in a million, a quarter of the cost.
                    float at = p * SineSize;
                    int i = (int)at;
                    if (i >= SineSize) i = SineSize - 1;
                    return SineTable[i] + (SineTable[i + 1] - SineTable[i]) * (at - i);
                }
            }
        }

        private static readonly Dictionary<long, float[]> _made = new Dictionary<long, float[]>();
        static long Key(string recipeId, int variant) => ((long)Fnv(recipeId) << 8) | (uint)(variant & 0xFF);

        /// <summary>At load: works out all these sounds at once, on every core the machine can spare. A sound depends on its recipe and
        /// nothing else, so they come out the same as one after the other; Clip then only hands the samples to the engine.</summary>
        public static void MakeAll(List<(string Id, int Variants)> sounds)
        {
            var jobs = new List<(SynthRecipe R, int V)>();
            foreach ((string id, int n) in sounds)
            {
                SynthRecipe r = SynthRecipes.Find(id);
                for (int v = 0; r != null && v < n; v++) if (!_clips.ContainsKey(Key(id, v))) jobs.Add((r, v));
            }
            // The longest first, so no core is left with a long one at the end.
            jobs.Sort((a, b) => (b.R.Length * b.R.Layers.Length).CompareTo(a.R.Length * a.R.Layers.Length));
            var done = new float[jobs.Count][];
            Parallel.For(0, jobs.Count, i => done[i] = Render(jobs[i].R, jobs[i].V));
            _made.Clear();
            for (int i = 0; i < done.Length; i++) _made[Key(jobs[i].R.Id, jobs[i].V)] = done[i];
        }

        /// <summary>The cached clip for a recipe id and variant, rendered on first use (call at load, never per hit).</summary>
        public static AudioClip Clip(string recipeId, int variant)
        {
            long key = Key(recipeId, variant);
            if (_clips.TryGetValue(key, out AudioClip c) && c != null) return c;
            SynthRecipe r = SynthRecipes.Find(recipeId);
            if (r == null) return null;
            if (_made.TryGetValue(key, out float[] data)) _made.Remove(key);
            else data = Render(r, variant);
            c = AudioClip.Create("synth_" + recipeId + "_" + variant, data.Length, 1, SampleRate, false);
            c.SetData(data, 0);
            c.hideFlags = HideFlags.DontSave;
            _clips[key] = c;
            return c;
        }
    }

    /// <summary>
    /// Every procedural recipe (data). Each one is a stand-in until a recorded sound replaces it; SoundTable lists which
    /// cues use them. Monster sounds are built from saws, noise and sub sines: nothing imitates a person.
    /// </summary>
    public static class SynthRecipes
    {
        private static SynthLayer L(Wave w, float start, float len, float f0, float f1, float atk, float dec, float gain,
            float lp0 = 0f, float lp1 = 0f, float hp = 0f, float fm = 0f, float fmRate = 0f, float am = 0f, float amRate = 0f,
            float bp0 = 0f, float bp1 = 0f, float q = 0f) =>
            new SynthLayer { Wave = w, Start = start, Length = len, F0 = f0, F1 = f1, Attack = atk, Decay = dec, Gain = gain, Lp0 = lp0, Lp1 = lp1, Hp = hp, Fm = fm, FmRate = fmRate, Am = am, AmRate = amRate, Bp0 = bp0, Bp1 = bp1, Q = q };

        private static SynthRecipe R(string id, float len, float drive, params SynthLayer[] layers) =>
            new SynthRecipe { Id = id, Length = len, Drive = drive, Layers = layers };

        private static SynthRecipe Loop(string id, float len, params SynthLayer[] layers) =>
            new SynthRecipe { Id = id, Length = len, Loop = true, Layers = layers };

        /// <summary>The feed sound for 1 to 5 notes.</summary>
        private static SynthRecipe Feed(int notes)
        {
            float[] hz = { 523.25f, 587.33f, 698.46f, 783.99f, 1046.5f };
            var l = new SynthLayer[notes * 2];
            for (int i = 0; i < notes; i++)
            {
                l[i * 2] = L(Wave.Sine, i * FeedGap, 0.28f, hz[i], hz[i], 0.004f, 0.09f, 0.7f);
                l[i * 2 + 1] = L(Wave.Triangle, i * FeedGap, 0.14f, hz[i] * 2f, hz[i] * 2f, 0.003f, 0.035f, 0.22f);
            }
            return R("feed_" + notes, 0.3f + (notes - 1) * FeedGap, 0f, l);
        }

        /// <summary>One stone knocking on another, at a moment: a dry noise round hz and two short dull notes that belong to no scale.</summary>
        private static SynthLayer[] Stone(float at, float hz, float gain) => new[]
        {
            L(Nz, at, 0.2f, 1, 1, 0.0008f, 0.024f, gain * 2.4f, bp0: hz, bp1: hz * 0.7f, q: 1.5f),
            L(Tr, at, 0.12f, hz * 0.62f, hz * 0.55f, 0.0006f, 0.018f, gain * 0.8f),
            L(Si, at, 0.1f, hz * 1.83f, hz * 1.8f, 0.0005f, 0.011f, gain * 0.4f),
        };

        /// <summary>A recipe from several stones and what lies round them.</summary>
        private static SynthRecipe Stones(string id, float len, float drive, SynthLayer[][] stones, params SynthLayer[] rest)
        {
            var all = new List<SynthLayer>(rest);
            foreach (SynthLayer[] s in stones) all.AddRange(s);
            return R(id, len, drive, all.ToArray());
        }

        /// <summary>Seconds between two notes of the feed sound.</summary>
        public const float FeedGap = 0.07f;

        private const Wave Si = Wave.Sine, Tr = Wave.Triangle, Sq = Wave.Square, Sw = Wave.Saw, Nz = Wave.Noise, Br = Wave.Brown, Cr = Wave.Crackle;

        public static readonly SynthRecipe[] All =
        {
            // ---- movement and swings
            R("whoosh_heavy", 0.34f, 0f, L(Nz, 0, 0.32f, 1, 1, 0.12f, 0.08f, 1f, 500, 2600, 150), L(Si, 0, 0.3f, 140, 70, 0.1f, 0.1f, 0.15f)),
            R("whoosh_mid", 0.28f, 0f, L(Nz, 0, 0.26f, 1, 1, 0.09f, 0.06f, 1f, 800, 3500, 250)),
            R("whoosh_light", 0.22f, 0f, L(Nz, 0, 0.2f, 1, 1, 0.07f, 0.05f, 1f, 1200, 5000, 400)),
            // feat/hit-feel-1: non-speech voice. Pain: a voiced buzz (saw) falling in pitch through a closing low-pass (the
            // vowel), rough with a little tremolo, over a breath of band noise. Three shapes: a mid "uh", a short high yelp,
            // a low groan. Effort: a short rising "hup" and a breathy "hah" on the swing. Built here, nothing recorded.
            R("pain_a", 0.32f, 0.9f, L(Sw, 0, 0.28f, 210, 140, 0.012f, 0.12f, 0.7f, 1400, 600, 120, 0, 0, 0.25f, 38), L(Nz, 0, 0.22f, 1, 1, 0.01f, 0.08f, 0.22f, 1800, 700, 400)),
            R("pain_b", 0.24f, 0.9f, L(Sw, 0, 0.2f, 270, 190, 0.008f, 0.08f, 0.7f, 1900, 800, 150, 0.04f, 6f, 0.2f, 45), L(Nz, 0, 0.16f, 1, 1, 0.006f, 0.06f, 0.2f, 2200, 900, 500)),
            R("pain_c", 0.46f, 0.8f, L(Sw, 0, 0.42f, 150, 105, 0.02f, 0.2f, 0.75f, 1100, 450, 90, 0, 0, 0.3f, 30), L(Tr, 0, 0.4f, 300, 210, 0.02f, 0.18f, 0.25f), L(Nz, 0, 0.3f, 1, 1, 0.02f, 0.1f, 0.18f, 1300, 500, 300)),
            R("effort_a", 0.18f, 0.7f, L(Sw, 0, 0.16f, 170, 215, 0.01f, 0.06f, 0.55f, 1300, 900, 140, 0, 0, 0.15f, 40), L(Nz, 0, 0.12f, 1, 1, 0.005f, 0.05f, 0.28f, 2500, 1200, 600)),
            R("effort_b", 0.22f, 0.6f, L(Nz, 0, 0.1f, 1, 1, 0.01f, 0.05f, 0.35f, 3000, 1500, 700), L(Sw, 0.05f, 0.15f, 190, 160, 0.01f, 0.07f, 0.5f, 1500, 700, 140, 0, 0, 0.2f, 35)),
            R("grunt", 0.2f, 0.8f, L(Nz, 0, 0.18f, 1, 1, 0.01f, 0.06f, 0.8f, 900, 500, 200), L(Sw, 0, 0.16f, 150, 110, 0.01f, 0.05f, 0.25f, 700)),
            R("jump", 0.14f, 0f, L(Nz, 0, 0.12f, 1, 1, 0.005f, 0.04f, 0.6f, 2000, 800, 300), L(Si, 0, 0.1f, 220, 330, 0.005f, 0.04f, 0.2f)),
            R("land_light", 0.18f, 0f, L(Si, 0, 0.15f, 120, 60, 0.002f, 0.04f, 1f), L(Nz, 0, 0.1f, 1, 1, 0.001f, 0.03f, 0.5f, 1500, 400)),
            R("land_heavy", 0.32f, 1.2f, L(Si, 0, 0.3f, 90, 40, 0.002f, 0.08f, 1f), L(Nz, 0, 0.25f, 1, 1, 0.001f, 0.06f, 0.6f, 1200, 200), L(Br, 0, 0.3f, 1, 1, 0.002f, 0.1f, 0.5f, 300)),
            R("step_dirt", 0.15f, 0f, L(Nz, 0, 0.14f, 1, 1, 0.002f, 0.03f, 0.8f, 1200, 500, 100), L(Br, 0, 0.14f, 1, 1, 0.002f, 0.04f, 0.4f, 300)),
            R("step_water", 0.2f, 0f, L(Nz, 0, 0.18f, 1, 1, 0.003f, 0.05f, 0.7f, 4000, 1500, 400), L(Cr, 0, 0.18f, 400, 0, 0.003f, 0.06f, 0.3f, 6000, 0, 2000)),
            R("step_weight", 0.18f, 0f, L(Si, 0, 0.16f, 130, 62, 0.002f, 0.038f, 0.6f), L(Tr, 0, 0.12f, 320, 205, 0.0015f, 0.034f, 0.8f), L(Nz, 0, 0.12f, 1, 1, 0.001f, 0.03f, 2.2f, bp0: 380, bp1: 240, q: 1.1f)),
            R("fall", 0.62f, 0f, L(Nz, 0, 0.4f, 1, 1, 0.05f, 0.2f, 0.6f, 2000, 500, 200), L(Si, 0.35f, 0.25f, 100, 50, 0.002f, 0.06f, 0.8f)),
            R("splash", 0.6f, 0f, L(Nz, 0, 0.5f, 1, 1, 0.005f, 0.12f, 0.9f, 6000, 1200, 300), L(Cr, 0, 0.5f, 300, 0, 0.005f, 0.2f, 0.4f, 7000, 0, 1500)),

            // ---- hits by material
            R("hit_crit_crack", 0.25f, 1.5f, L(Nz, 0, 0.12f, 1, 1, 0.001f, 0.03f, 1f, 8000, 2000, 500), L(Cr, 0, 0.22f, 500, 0, 0.001f, 0.06f, 0.6f, 7000, 0, 800)),
            R("hit_stone", 0.26f, 0f, L(Nz, 0, 0.18f, 1, 1, 0.001f, 0.025f, 1f, 4000, 1200, 300), L(Si, 0, 0.15f, 420, 300, 0.001f, 0.03f, 0.4f), L(Cr, 0, 0.25f, 400, 0, 0.001f, 0.06f, 0.5f, 5000)),
            R("hit_wood", 0.2f, 0f, L(Tr, 0, 0.18f, 260, 180, 0.001f, 0.05f, 0.8f), L(Nz, 0, 0.12f, 1, 1, 0.001f, 0.03f, 0.5f, 2500, 800, 200)),
            R("kaiju_hurt", 0.3f, 1f, L(Si, 0, 0.25f, 110, 70, 0.002f, 0.06f, 1f), L(Nz, 0, 0.2f, 1, 1, 0.002f, 0.05f, 0.7f, 900, 300), L(Br, 0, 0.28f, 1, 1, 0.002f, 0.08f, 0.4f, 400)),
            R("death_ko", 0.45f, 1.2f, L(Si, 0, 0.4f, 80, 40, 0.002f, 0.1f, 1f), L(Nz, 0, 0.3f, 1, 1, 0.001f, 0.07f, 0.6f, 1800, 300), L(Cr, 0, 0.3f, 300, 0, 0.001f, 0.08f, 0.3f, 3000)),

            // ---- demolitions
            R("blast_near", 1.6f, 2.5f, L(Si, 0, 1.2f, 70, 30, 0.003f, 0.35f, 1f), L(Br, 0, 1.6f, 1, 1, 0.002f, 0.45f, 1f, 1200, 150),
                L(Nz, 0, 0.5f, 1, 1, 0.001f, 0.08f, 0.9f, 9000, 1500, 200), L(Cr, 0.05f, 1.35f, 120, 0, 0.01f, 0.4f, 0.5f, 6000)),
            R("blast_far", 2.2f, 1.5f, L(Si, 0, 1.6f, 55, 28, 0.02f, 0.5f, 1f), L(Br, 0, 2.2f, 1, 1, 0.03f, 0.7f, 1f, 500, 120), L(Nz, 0, 0.4f, 1, 1, 0.01f, 0.1f, 0.3f, 1200, 400)),
            R("blast_mine", 1.2f, 2f, L(Nz, 0, 0.3f, 1, 1, 0.001f, 0.05f, 1f, 10000, 2000), L(Si, 0, 0.8f, 90, 35, 0.002f, 0.22f, 1f),
                L(Br, 0, 1.2f, 1, 1, 0.002f, 0.3f, 0.8f, 900, 150), L(Cr, 0.02f, 1f, 200, 0, 0.01f, 0.25f, 0.5f, 4000)),
            R("debris", 1.2f, 0f, L(Cr, 0, 1.2f, 60, 0, 0.05f, 0.4f, 1f, 5000, 0, 300), L(Nz, 0, 1f, 1, 1, 0.05f, 0.3f, 0.2f, 3000)),
            Loop("fuse_loop", 1.0f, L(Nz, 0, 0, 1, 1, 0, 0, 0.5f, 9000, 0, 3000), L(Cr, 0, 0, 90, 0, 0, 0, 0.8f, 8000, 0, 1500)),
            R("throw", 0.24f, 0f, L(Nz, 0, 0.22f, 1, 1, 0.05f, 0.06f, 1f, 1500, 4000, 400), L(Tr, 0, 0.2f, 300, 500, 0.05f, 0.06f, 0.1f)),
            R("mine_place", 0.2f, 0f, L(Tr, 0, 0.05f, 900, 900, 0.001f, 0.02f, 0.6f), L(Nz, 0, 0.15f, 1, 1, 0.002f, 0.04f, 0.5f, 2000), L(Sq, 0.06f, 0.05f, 400, 400, 0.001f, 0.02f, 0.2f, 3000)),
            R("mine_arm", 0.24f, 0f, L(Sq, 0, 0.07f, 1320, 1320, 0.002f, 0.5f, 0.5f, 5000), L(Sq, 0.12f, 0.07f, 1760, 1760, 0.002f, 0.5f, 0.5f, 5000)),
            R("mine_trigger", 0.16f, 0f, L(Sq, 0, 0.05f, 2200, 2200, 0.001f, 0.03f, 0.6f, 6000), L(Tr, 0.05f, 0.08f, 600, 200, 0.001f, 0.03f, 0.5f)),
            R("mine_fizzle", 0.42f, 0f, L(Nz, 0, 0.4f, 1, 1, 0.01f, 0.15f, 0.5f, 3000, 800, 500)),

            // ---- the Kaiju (saws, noise and sub: no animal or person is imitated)
            // Body first: a laptop plays nothing under 200 Hz, so the weight sits in a throat (saws and noise through resonances at
            // 300 to 1,500 Hz) and the deep part is only extra. Full level in 40 ms; the pitch heaves up, then falls away.
            R("kaiju_roar", 2.4f, 3.4f, L(Sw, 0, 0.42f, 88, 150, 0.03f, 0, 2.6f, am: 0.4f, amRate: 31f, bp0: 430, bp1: 680, q: 1.8f),
                L(Sw, 0.34f, 2f, 150, 58, 0.06f, 0.95f, 3f, fm: 0.05f, fmRate: 9f, am: 0.5f, amRate: 29f, bp0: 680, bp1: 340, q: 1.8f),
                L(Sw, 0.3f, 2f, 153, 60, 0.05f, 0.7f, 2.4f, fm: 0.06f, fmRate: 7f, am: 0.4f, amRate: 37f, bp0: 1350, bp1: 800, q: 2.5f),
                L(Nz, 0, 2.3f, 1, 1, 0.035f, 0.75f, 0.9f, am: 0.55f, amRate: 33f, bp0: 900, bp1: 480, q: 1.1f),
                L(Nz, 0.02f, 1.6f, 1, 1, 0.05f, 0.45f, 0.35f, am: 0.4f, amRate: 41f, bp0: 2300, bp1: 1300, q: 1.6f),
                L(Si, 0, 2.2f, 74, 40, 0.04f, 0.8f, 0.4f)),
            // Corrupted: his own roar said twice, the second voice a breath late and a little sharp, both unsteady, and a whisper that does not agree
            // with them. No scream: neither voice goes above his own.
            R("kaiju_roar_wild", 2.6f, 2.4f, L(Sw, 0, 0.44f, 84, 138, 0.03f, 0, 2.4f, am: 0.35f, amRate: 27f, bp0: 420, bp1: 640, q: 1.8f),
                L(Sw, 0.36f, 2.2f, 138, 54, 0.07f, 1.05f, 2.7f, fm: 0.09f, fmRate: 3.7f, am: 0.55f, amRate: 2.6f, bp0: 640, bp1: 330, q: 1.8f),
                L(Sw, 0.09f, 0.42f, 88, 146, 0.05f, 0, 1.9f, fm: 0.04f, fmRate: 5f, bp0: 760, bp1: 980, q: 2.2f),
                L(Sw, 0.46f, 2.1f, 146, 62, 0.09f, 1f, 2.3f, fm: 0.12f, fmRate: 2.9f, am: 0.6f, amRate: 3.1f, bp0: 980, bp1: 560, q: 2.2f),
                L(Nz, 0, 2.5f, 1, 1, 0.04f, 1.1f, 1.1f, am: 0.9f, amRate: 6.1f, bp0: 1700, bp1: 1250, q: 1.5f),
                L(Nz, 0.12f, 2.4f, 1, 1, 0.1f, 1.1f, 0.6f, am: 0.9f, amRate: 4.7f, bp0: 2600, bp1: 2000, q: 2f), L(Si, 0, 2.2f, 74, 40, 0.04f, 0.8f, 0.3f)),
            R("kaiju_growl", 1.2f, 2f, L(Sw, 0, 1.1f, 96, 68, 0.06f, 0.5f, 2.6f, fm: 0.06f, fmRate: 8f, am: 0.65f, amRate: 24f, bp0: 420, bp1: 300, q: 1.6f),
                L(Sw, 0, 1.1f, 97, 69, 0.07f, 0.42f, 2.2f, am: 0.6f, amRate: 24f, bp0: 900, bp1: 680, q: 2.5f),
                L(Nz, 0, 1f, 1, 1, 0.06f, 0.4f, 0.6f, am: 0.7f, amRate: 24f, bp0: 700, bp1: 450, q: 1.1f), L(Br, 0, 1.1f, 1, 1, 0.08f, 0.5f, 0.35f, 250)),
            // The shell only (the roar is its own cue, 350 ms later): dry and bright, three breaks close together, then shards.
            R("kaiju_hatch", 1.4f, 3f, L(Nz, 0, 0.12f, 1, 1, 0.0008f, 0.03f, 1.8f, bp0: 2400, bp1: 1300, q: 0.8f), L(Nz, 0, 0.45f, 1, 1, 0.001f, 0.1f, 3.6f, bp0: 800, bp1: 480, q: 1.2f),
                L(Tr, 0, 0.25f, 520, 260, 0.001f, 0.06f, 0.9f), L(Nz, 0.055f, 0.2f, 1, 1, 0.0008f, 0.045f, 2.4f, bp0: 1700, bp1: 900, q: 1f), L(Nz, 0.135f, 0.3f, 1, 1, 0.0008f, 0.08f, 2.4f, bp0: 1200, bp1: 650, q: 1.1f),
                L(Cr, 0.02f, 1.3f, 170, 0, 0.002f, 0.3f, 1.5f, bp0: 2800, bp1: 1400, q: 1f), L(Si, 0, 0.5f, 110, 45, 0.002f, 0.1f, 0.3f)),
            // The wait: a knuckle on the inside of the shell. Hollow and dry.
            R("egg_knock", 0.24f, 0f, L(Tr, 0, 0.16f, 470, 410, 0.001f, 0.032f, 0.9f), L(Si, 0, 0.2f, 236, 210, 0.001f, 0.05f, 0.7f), L(Nz, 0, 0.12f, 1, 1, 0.0006f, 0.016f, 1.6f, bp0: 820, bp1: 640, q: 2.5f),
                L(Nz, 0, 0.03f, 1, 1, 0.0005f, 0.005f, 0.5f, bp0: 2400, bp1: 2000, q: 1f)),
            // He comes down off the pedestal.
            R("hatch_land", 0.9f, 2f, L(Si, 0, 0.6f, 170, 46, 0.002f, 0.13f, 0.6f), L(Tr, 0, 0.35f, 420, 215, 0.0015f, 0.09f, 1.1f), L(Nz, 0, 0.5f, 1, 1, 0.001f, 0.1f, 4f, bp0: 520, bp1: 260, q: 1f),
                L(Cr, 0.03f, 0.8f, 90, 0, 0.004f, 0.2f, 0.8f, bp0: 1500, bp1: 900, q: 0.9f)),
            R("kaiju_windup", 0.9f, 1.5f, L(Nz, 0, 0.88f, 1, 1, 0.7f, 0.15f, 0.8f, 400, 2500, 150), L(Sw, 0, 0.85f, 60, 120, 0.7f, 0.1f, 0.5f, 500, 1200, 0, 0.05f, 9f), L(Si, 0, 0.85f, 45, 70, 0.6f, 0.15f, 0.4f)),
            // The ground warning: a grind that climbs (180 to 700 Hz) with pebbles dancing on it.
            R("kaiju_slam_tele", 1.4f, 1.4f, L(Nz, 0, 1.4f, 1, 1, 1.05f, 0.2f, 2f, am: 0.5f, amRate: 17f, bp0: 200, bp1: 560, q: 1.3f), L(Sw, 0, 1.35f, 52, 104, 1f, 0.25f, 1.9f, am: 0.45f, amRate: 17f, bp0: 300, bp1: 700, q: 1.6f),
                L(Cr, 0, 1.3f, 60, 0, 1f, 0.3f, 0.9f, bp0: 1100, bp1: 1900, q: 0.9f), L(Si, 0, 1.3f, 32, 56, 1f, 0.3f, 0.35f)),
            R("kaiju_slam", 2f, 2.6f, L(Si, 0, 1.4f, 190, 34, 0.002f, 0.26f, 0.65f), L(Tr, 0, 0.6f, 430, 210, 0.0015f, 0.14f, 1.2f), L(Nz, 0, 1.2f, 1, 1, 0.001f, 0.22f, 4.5f, bp0: 700, bp1: 300, q: 0.9f),
                L(Nz, 0, 0.35f, 1, 1, 0.001f, 0.05f, 0.9f, bp0: 2200, bp1: 1000, q: 0.8f), L(Cr, 0.05f, 1.7f, 90, 0, 0.01f, 0.45f, 1.4f, bp0: 1500, bp1: 700, q: 0.9f), L(Br, 0, 2f, 1, 1, 0.002f, 0.5f, 0.6f, 700, 120)),
            // A foot of rock: the thud, stone on stone inside it, and two small ones that settle after it.
            Stones("kaiju_step", 0.75f, 1.5f, new[] { Stone(0, 640, 0.8f), Stone(0.1f, 1050, 0.28f), Stone(0.17f, 1450, 0.16f) },
                L(Si, 0, 0.5f, 130, 42, 0.002f, 0.1f, 0.6f), L(Tr, 0, 0.3f, 360, 205, 0.0015f, 0.075f, 1f), L(Nz, 0, 0.4f, 1, 1, 0.001f, 0.08f, 3.6f, bp0: 500, bp1: 290, q: 1f),
                L(Cr, 0.02f, 0.6f, 55, 0, 0.003f, 0.16f, 0.6f, bp0: 1500, bp1: 1000, q: 0.9f)),
            // He turns: stones grinding past each other.
            R("stone_turn", 0.6f, 1.1f, L(Nz, 0, 0.58f, 1, 1, 0.1f, 0.15f, 2.6f, am: 0.85f, amRate: 23f, bp0: 420, bp1: 640, q: 1.8f), L(Nz, 0.02f, 0.55f, 1, 1, 0.1f, 0.13f, 1.4f, am: 0.8f, amRate: 31f, bp0: 1200, bp1: 880, q: 2.4f),
                L(Cr, 0, 0.55f, 140, 0, 0.09f, 0.14f, 0.8f, bp0: 1700, bp1: 1300, q: 1f), L(Sw, 0, 0.5f, 46, 62, 0.12f, 0.12f, 1f, bp0: 480, bp1: 560, q: 3f)),
            // ---- his voice through his life. The baby: small, brave and a little hoarse.
            R("baby_roar", 1f, 1.5f, L(Sw, 0, 0.19f, 330, 540, 0.02f, 0, 2.2f, am: 0.2f, amRate: 31f, bp0: 800, bp1: 1250, q: 1.9f), L(Sw, 0.17f, 0.8f, 560, 290, 0.015f, 0.26f, 2.7f, fm: 0.05f, fmRate: 10f, am: 0.3f, amRate: 29f, bp0: 1250, bp1: 680, q: 1.7f),
                L(Sw, 0.17f, 0.8f, 563, 292, 0.015f, 0.22f, 1.7f, bp0: 2400, bp1: 1600, q: 2.6f), L(Nz, 0, 0.9f, 1, 1, 0.03f, 0.3f, 0.45f, am: 0.4f, amRate: 29f, bp0: 1700, bp1: 1000, q: 1.1f)),
            R("baby_peep", 0.32f, 0.8f, L(Sw, 0, 0.12f, 420, 640, 0.015f, 0, 1.4f, bp0: 1050, bp1: 1500, q: 2f), L(Sw, 0.11f, 0.2f, 640, 430, 0.01f, 0.055f, 1.5f, fm: 0.03f, fmRate: 14f, bp0: 1500, bp1: 950, q: 2f), L(Nz, 0, 0.28f, 1, 1, 0.02f, 0.08f, 0.2f, bp0: 1800, q: 1.2f)),
            // Grown and waking: a yawn that opens slowly and falls, then mumbles.
            R("kaiju_wake", 2.2f, 1.6f, L(Sw, 0, 0.9f, 62, 98, 0.5f, 0, 2.2f, fm: 0.05f, fmRate: 5f, am: 0.35f, amRate: 19f, bp0: 300, bp1: 620, q: 1.7f), L(Sw, 0.86f, 1.3f, 98, 50, 0.05f, 0.48f, 2.5f, fm: 0.07f, fmRate: 4.3f, am: 0.4f, amRate: 17f, bp0: 620, bp1: 280, q: 1.7f),
                L(Sw, 0.86f, 1.2f, 99, 51, 0.05f, 0.4f, 1.5f, bp0: 1150, bp1: 650, q: 2.6f), L(Nz, 0, 2.1f, 1, 1, 0.75f, 0.45f, 0.8f, bp0: 500, bp1: 850, q: 1.2f)),
            R("kaiju_groggy", 0.95f, 1.5f, L(Sw, 0, 0.42f, 74, 66, 0.06f, 0.13f, 2.2f, am: 0.7f, amRate: 15f, bp0: 380, bp1: 300, q: 1.7f), L(Sw, 0.42f, 0.5f, 82, 56, 0.08f, 0.15f, 2.4f, am: 0.7f, amRate: 14f, bp0: 440, bp1: 280, q: 1.7f),
                L(Sw, 0.42f, 0.5f, 83, 57, 0.08f, 0.13f, 1.2f, bp0: 900, bp1: 620, q: 2.6f), L(Nz, 0, 0.9f, 1, 1, 0.1f, 0.3f, 0.4f, am: 0.6f, amRate: 15f, bp0: 620, bp1: 480, q: 1.2f)),
            // Grown and awake: a deep hum with stones in it.
            R("kaiju_mutter", 0.95f, 1.8f, L(Sw, 0, 0.9f, 72, 61, 0.07f, 0.26f, 2.6f, fm: 0.04f, fmRate: 7f, am: 0.55f, amRate: 21f, bp0: 400, bp1: 300, q: 1.7f), L(Sw, 0, 0.9f, 73, 62, 0.08f, 0.22f, 1.8f, am: 0.5f, amRate: 21f, bp0: 840, bp1: 620, q: 2.6f),
                L(Cr, 0.05f, 0.8f, 40, 0, 0.05f, 0.2f, 0.5f, bp0: 1200, bp1: 900, q: 1.2f), L(Nz, 0, 0.8f, 1, 1, 0.08f, 0.25f, 0.35f, bp0: 700, bp1: 480, q: 1.2f)),
            // The baby shakes itself: grit flying off in quick turns, then a few small stones.
            Stones("baby_shake", 0.85f, 0f, new[] { Stone(0.5f, 1500, 0.3f), Stone(0.6f, 1850, 0.2f), Stone(0.68f, 1300, 0.14f) },
                L(Nz, 0, 0.6f, 1, 1, 0.08f, 0.17f, 2.2f, am: 0.95f, amRate: 11f, bp0: 900, bp1: 1300, q: 1.2f), L(Cr, 0, 0.7f, 150, 0, 0.06f, 0.2f, 0.9f, am: 0.8f, amRate: 11f, bp0: 2300, bp1: 1700, q: 1f)),
            // A pillar that is hit rocks on its foot: stone rubbing on stone, back and forth once, and it stands again.
            Stones("pillar_rock", 0.55f, 0.9f, new[] { Stone(0.31f, 480, 0.5f) }, L(Nz, 0.03f, 0.24f, 1, 1, 0.05f, 0.05f, 2.2f, am: 0.7f, amRate: 34f, bp0: 330, bp1: 520, q: 1.8f),
                L(Nz, 0.2f, 0.26f, 1, 1, 0.05f, 0.05f, 1.6f, am: 0.7f, amRate: 34f, bp0: 500, bp1: 340, q: 1.8f), L(Cr, 0.03f, 0.45f, 70, 0, 0.03f, 0.11f, 0.5f, bp0: 1500, bp1: 1100, q: 1f)),
            // The voices he hears, from the other side of him: air in the rhythm of talk, never a word.
            R("kaiju_whisper", 1.3f, 0f, L(Nz, 0, 1.25f, 1, 1, 0.12f, 0.6f, 2f, am: 0.95f, amRate: 5.9f, bp0: 1500, bp1: 1900, q: 1.7f), L(Nz, 0.05f, 1.2f, 1, 1, 0.12f, 0.55f, 1.1f, am: 0.95f, amRate: 4.3f, bp0: 2500, bp1: 2900, q: 2.2f),
                L(Sw, 0.1f, 1f, 98, 84, 0.2f, 0.3f, 0.8f, fm: 0.06f, fmRate: 3.1f, am: 0.6f, amRate: 5.9f, bp0: 820, bp1: 700, q: 2.4f)),
            // Corrupted: his hum stops in the middle of a breath, another of his own voices goes on, a question at the end, words that are only air.
            R("kaiju_murmur", 1.5f, 1.2f, L(Sw, 0, 0.44f, 72, 64, 0.12f, 0, 2f, fm: 0.05f, fmRate: 3.3f, am: 0.4f, amRate: 19f, bp0: 400, bp1: 340, q: 1.7f), L(Sw, 0.7f, 0.75f, 62, 80, 0.12f, 0.24f, 1.9f, fm: 0.05f, fmRate: 3.3f, am: 0.4f, amRate: 19f, bp0: 330, bp1: 480, q: 1.7f),
                L(Sw, 0.09f, 0.75f, 75.5f, 64, 0.12f, 0.28f, 1.5f, fm: 0.07f, fmRate: 2.7f, bp0: 700, bp1: 540, q: 2.2f), L(Sw, 0.8f, 0.65f, 65, 85, 0.12f, 0.22f, 1.4f, fm: 0.07f, fmRate: 2.7f, bp0: 560, bp1: 820, q: 2.2f),
                L(Nz, 0, 1.45f, 1, 1, 0.15f, 0.7f, 1.3f, am: 0.95f, amRate: 5.3f, bp0: 1650, bp1: 1300, q: 1.6f), L(Nz, 0.09f, 1.35f, 1, 1, 0.15f, 0.7f, 0.7f, am: 0.95f, amRate: 4.1f, bp0: 2700, bp1: 2200, q: 2f)),
            R("kaiju_ko", 2f, 2f, L(Si, 0, 1.6f, 70, 28, 0.002f, 0.5f, 1f), L(Br, 0, 2f, 1, 1, 0.002f, 0.7f, 0.9f, 600, 100), L(Sw, 0, 1.6f, 60, 35, 0.05f, 0.6f, 0.4f, 500), L(Nz, 0, 0.5f, 1, 1, 0.001f, 0.15f, 0.5f, 3000, 300)),
            // Corrupted, all the time: his hum doubled a little sharp, swelling twice a loop, and whispers over it. Whole turns in 2 s: no seam.
            Loop("berserk_loop", 2f, L(Sw, 0, 0, 74, 74, 0, 0, 2f, fm: 0.03f, fmRate: 1.5f, am: 0.55f, amRate: 1f, bp0: 380, q: 1.8f), L(Sw, 0, 0, 77.5f, 77.5f, 0, 0, 1.7f, fm: 0.05f, fmRate: 1f, am: 0.6f, amRate: 1.5f, bp0: 700, q: 2.4f),
                L(Nz, 0, 0, 1, 1, 0, 0, 0.5f, am: 0.95f, amRate: 2.5f, bp0: 1600, q: 1.6f), L(Nz, 0, 0, 1, 1, 0, 0, 0.3f, am: 0.95f, amRate: 3.5f, bp0: 2500, q: 2f)),

            // ---- the young kaiju: a big clumsy puppy whose voice is breaking (one throat, higher and thinner than the grown one)
            R("young_roar", 1.25f, 1.5f, L(Sw, 0, 0.26f, 185, 300, 0.03f, 0, 2.2f, am: 0.3f, amRate: 27f, bp0: 620, bp1: 900, q: 1.8f), L(Sw, 0.24f, 0.2f, 430, 520, 0.012f, 0, 1.5f, fm: 0.04f, fmRate: 13f, bp0: 1000, bp1: 1200, q: 2f),
                L(Sw, 0.43f, 0.8f, 285, 135, 0.015f, 0.35f, 2.6f, fm: 0.04f, fmRate: 8f, am: 0.4f, amRate: 26f, bp0: 860, bp1: 430, q: 1.7f), L(Sw, 0.43f, 0.8f, 287, 136, 0.015f, 0.3f, 1.8f, am: 0.35f, amRate: 26f, bp0: 1700, bp1: 1000, q: 2.6f),
                L(Nz, 0, 1.2f, 1, 1, 0.03f, 0.4f, 0.5f, am: 0.4f, amRate: 26f, bp0: 1300, bp1: 700, q: 1.1f)),
            R("young_huff", 0.34f, 0f, L(Nz, 0, 0.3f, 1, 1, 0.1f, 0.06f, 1f, bp0: 700, bp1: 1500, q: 1.6f), L(Sw, 0.05f, 0.22f, 130, 165, 0.06f, 0.05f, 0.5f, bp0: 500, bp1: 700, q: 2f)),
            R("young_grumble", 1.15f, 1.6f, L(Sw, 0, 0.42f, 122, 104, 0.03f, 0.2f, 2.2f, am: 0.7f, amRate: 19f, bp0: 460, bp1: 360, q: 1.7f), L(Sw, 0.4f, 0.72f, 140, 92, 0.05f, 0.26f, 2.8f, am: 0.7f, amRate: 21f, bp0: 540, bp1: 340, q: 1.6f),
                L(Sw, 0.4f, 0.7f, 141, 93, 0.05f, 0.22f, 2f, am: 0.6f, amRate: 21f, bp0: 1050, bp1: 760, q: 2.6f), L(Nz, 0, 1.1f, 1, 1, 0.03f, 0.4f, 0.4f, am: 0.7f, amRate: 20f, bp0: 800, bp1: 520, q: 1.2f)),
            R("young_snuffle", 0.8f, 0f, L(Nz, 0, 0.17f, 1, 1, 0.09f, 0.035f, 1f, bp0: 1000, bp1: 2000, q: 2f), L(Nz, 0.21f, 0.15f, 1, 1, 0.08f, 0.03f, 0.9f, bp0: 1100, bp1: 2200, q: 2f), L(Nz, 0.4f, 0.36f, 1, 1, 0.05f, 0.1f, 0.9f, bp0: 1100, bp1: 520, q: 1.3f),
                L(Sw, 0.41f, 0.3f, 170, 120, 0.05f, 0.09f, 0.8f, am: 0.5f, amRate: 24f, bp0: 520, bp1: 400, q: 1.8f)),
            // Hitting it: a fist in a sofa. Thick, dull, and clearly a hit.
            R("young_hit", 0.32f, 1.4f, L(Si, 0, 0.28f, 175, 78, 0.0015f, 0.055f, 0.65f), L(Tr, 0, 0.2f, 330, 215, 0.001f, 0.055f, 1.1f), L(Nz, 0, 0.2f, 1, 1, 0.001f, 0.045f, 3.2f, bp0: 460, bp1: 300, q: 1.1f), L(Nz, 0, 0.03f, 1, 1, 0.0005f, 0.006f, 0.5f, bp0: 1500, bp1: 1200, q: 1f)),

            // ---- egg, corruption, shrine
            R("egg_feed", 0.32f, 0f, L(Si, 0, 0.25f, 520, 780, 0.005f, 0.12f, 0.6f), L(Si, 0.06f, 0.25f, 780, 1040, 0.005f, 0.12f, 0.5f), L(Nz, 0, 0.1f, 1, 1, 0.002f, 0.03f, 0.2f, 1500)),
            // EggFeels (off by default): the egg takes in what it was given. A soft round note that leans up a little; it is
            // played higher the nearer the hatch (EggFeels.Note). In the last stretch a brighter, trembling pair instead; at the
            // hatch one warm chord over a low swell.
            R("egg_grow", 0.45f, 0f, L(Si, 0, 0.42f, 392, 440, 0.006f, 0.15f, 0.8f), L(Si, 0.03f, 0.3f, 587, 660, 0.006f, 0.1f, 0.28f), L(Tr, 0, 0.16f, 784, 880, 0.004f, 0.05f, 0.18f)),
            R("egg_near", 0.62f, 0f, L(Tr, 0, 0.3f, 659, 659, 0.004f, 0.1f, 0.6f, am: 0.45f, amRate: 14f), L(Tr, 0.09f, 0.42f, 988, 988, 0.004f, 0.14f, 0.55f, am: 0.45f, amRate: 14f),
                L(Si, 0.18f, 0.38f, 1319, 1319, 0.004f, 0.12f, 0.3f), L(Si, 0, 0.55f, 165, 196, 0.02f, 0.2f, 0.45f)),
            R("egg_full", 1.25f, 0f, L(Si, 0, 0.75f, 523, 523, 0.004f, 0.3f, 0.55f), L(Si, 0.06f, 0.75f, 659, 659, 0.004f, 0.3f, 0.5f), L(Si, 0.12f, 0.8f, 784, 784, 0.004f, 0.32f, 0.5f),
                L(Si, 0.18f, 0.9f, 1047, 1047, 0.004f, 0.36f, 0.45f), L(Tr, 0.18f, 0.5f, 2093, 2093, 0.003f, 0.18f, 0.14f), L(Si, 0, 1.1f, 131, 196, 0.06f, 0.4f, 0.55f),
                L(Nz, 0.16f, 0.6f, 1, 1, 0.01f, 0.22f, 0.12f, am: 0.5f, amRate: 18f, bp0: 4200, bp1: 5200, q: 1.2f)),
            // Fed by amount: one to five rising notes, 70 ms apart (C, D, F, G, C: at home over the score's F minor).
            Feed(1), Feed(2), Feed(3), Feed(4), Feed(5),
            // The corruption ladder: one low note a step, played higher each step (SoundFeed.LadderRate), with a sour one growing on
            // top of it (corrupt_clash: a half step and a tritone away). corrupt_fall is the note coming down.
            R("corrupt_rung", 0.36f, 1.2f, L(Sw, 0, 0.34f, 147, 147, 0.006f, 0.12f, 1.6f, bp0: 440, bp1: 300, q: 1.2f), L(Tr, 0, 0.34f, 294, 294, 0.006f, 0.12f, 0.7f), L(Si, 0, 0.34f, 147, 147, 0.006f, 0.13f, 0.35f)),
            R("corrupt_clash", 0.36f, 1.2f, L(Sw, 0, 0.34f, 311, 311, 0.008f, 0.12f, 1.3f, fm: 0.012f, fmRate: 9f, bp0: 700, bp1: 480, q: 1.2f), L(Sw, 0.01f, 0.33f, 416, 416, 0.008f, 0.1f, 1f, fm: 0.012f, fmRate: 7f, bp0: 1200, bp1: 800, q: 1.5f)),
            R("corrupt_fall", 0.4f, 0f, L(Tr, 0, 0.38f, 392, 262, 0.006f, 0.13f, 0.8f), L(Si, 0, 0.38f, 196, 131, 0.006f, 0.14f, 0.5f)),
            // Biomass is leaves and stems: a rustle to pick it up, a leafy heave to throw it, a soft heavy flop where it lands.
            R("leaf_rustle", 0.28f, 0f, L(Cr, 0, 0.26f, 700, 0, 0.02f, 0.08f, 1f, bp0: 3000, bp1: 2200, q: 0.8f), L(Nz, 0, 0.26f, 1, 1, 0.03f, 0.06f, 0.8f, am: 0.8f, amRate: 21f, bp0: 2400, bp1: 1500, q: 1f), L(Nz, 0.05f, 0.1f, 1, 1, 0.01f, 0.03f, 0.6f, bp0: 700, q: 1.4f)),
            R("bio_throw", 0.34f, 0f, L(Nz, 0, 0.3f, 1, 1, 0.06f, 0.075f, 1.3f, bp0: 450, bp1: 1300, q: 1.1f), L(Cr, 0, 0.3f, 420, 0, 0.03f, 0.1f, 0.8f, bp0: 2400, bp1: 3000, q: 0.9f), L(Sw, 0, 0.16f, 150, 210, 0.02f, 0.05f, 0.9f, bp0: 420, bp1: 600, q: 1.4f)),
            R("bio_land", 0.42f, 1.2f, L(Si, 0, 0.3f, 165, 70, 0.002f, 0.055f, 0.55f), L(Tr, 0, 0.18f, 310, 205, 0.0015f, 0.05f, 0.9f), L(Nz, 0, 0.25f, 1, 1, 0.0015f, 0.055f, 3.2f, bp0: 430, bp1: 260, q: 1f), L(Cr, 0.01f, 0.38f, 420, 0, 0.004f, 0.09f, 0.8f, bp0: 2600, bp1: 1800, q: 0.9f)),
            R("corrupt", 0.8f, 1.2f, L(Sw, 0, 0.75f, 110, 70, 0.01f, 0.4f, 0.6f, 800, 0, 0, 0.1f, 4f), L(Nz, 0, 0.6f, 1, 1, 0.01f, 0.3f, 0.4f, 600, 0, 100), L(Si, 0, 0.75f, 55, 55, 0.01f, 0.4f, 0.5f)),
            R("intercept", 0.22f, 0f, L(Tr, 0, 0.2f, 300, 120, 0.001f, 0.08f, 0.7f), L(Nz, 0, 0.15f, 1, 1, 0.001f, 0.05f, 0.5f, 2000, 600)),
            R("cleanse", 1.2f, 0f, L(Si, 0, 1.1f, 880, 880, 0.1f, 0.6f, 0.4f, 0, 0, 0, 0.01f, 6f), L(Si, 0, 1.1f, 1320, 1320, 0.15f, 0.6f, 0.3f), L(Nz, 0, 1f, 1, 1, 0.2f, 0.5f, 0.15f, 10000, 0, 4000)),
            R("purify", 1f, 0f, L(Si, 0, 0.9f, 660, 1320, 0.05f, 0.5f, 0.5f), L(Si, 0, 0.9f, 990, 1980, 0.05f, 0.5f, 0.3f), L(Nz, 0, 0.8f, 1, 1, 0.1f, 0.4f, 0.12f, 10000, 0, 5000)),

            // ---- healer
            R("heal_cast", 0.8f, 0f, L(Si, 0, 0.5f, 660, 660, 0.005f, 0.25f, 0.5f), L(Si, 0.08f, 0.5f, 880, 880, 0.005f, 0.25f, 0.45f), L(Si, 0.16f, 0.6f, 1320, 1320, 0.005f, 0.3f, 0.4f), L(Nz, 0, 0.5f, 1, 1, 0.01f, 0.2f, 0.1f, 0, 0, 5000)),
            R("heal_pulse", 1.4f, 0f, L(Si, 0, 1.3f, 523, 523, 0.05f, 0.6f, 0.35f), L(Si, 0, 1.3f, 659, 659, 0.05f, 0.6f, 0.3f), L(Si, 0, 1.3f, 784, 784, 0.05f, 0.6f, 0.3f),
                L(Si, 0, 1.3f, 1046, 1046, 0.05f, 0.6f, 0.25f), L(Si, 0, 1.3f, 261, 261, 0.05f, 0.6f, 0.3f), L(Nz, 0, 1.2f, 1, 1, 0.1f, 0.5f, 0.2f, 9000, 0, 3000)),
            R("heal_landed", 0.36f, 0f, L(Si, 0, 0.25f, 1568, 2093, 0.003f, 0.1f, 0.5f), L(Si, 0.05f, 0.3f, 2093, 2093, 0.003f, 0.12f, 0.35f)),
            R("heal_tick", 0.16f, 0f, L(Si, 0, 0.15f, 1200, 1500, 0.003f, 0.05f, 0.3f)),

            // ---- builder pieces and terrain
            R("build_span", 0.46f, 0f, L(Tr, 0, 0.12f, 220, 200, 0.001f, 0.05f, 0.7f), L(Tr, 0.1f, 0.12f, 240, 210, 0.001f, 0.05f, 0.7f), L(Tr, 0.2f, 0.14f, 200, 180, 0.001f, 0.05f, 0.7f),
                L(Nz, 0, 0.35f, 1, 1, 0.001f, 0.03f, 0.3f, 2000)),
            R("build_bridge", 0.62f, 0f, L(Sw, 0, 0.4f, 180, 150, 0.05f, 0.15f, 0.25f, 900, 0, 300, 0.03f, 8f), L(Tr, 0.1f, 0.12f, 230, 200, 0.001f, 0.05f, 0.6f),
                L(Tr, 0.22f, 0.12f, 250, 210, 0.001f, 0.05f, 0.6f), L(Tr, 0.34f, 0.12f, 220, 190, 0.001f, 0.05f, 0.6f), L(Tr, 0.46f, 0.12f, 240, 200, 0.001f, 0.05f, 0.6f)),
            R("build_warn", 0.9f, 0f, L(Sw, 0, 0.85f, 140, 110, 0.1f, 0.3f, 0.5f, 1200, 0, 400, 0.06f, 11f), L(Cr, 0, 0.85f, 50, 0, 0.1f, 0.4f, 0.3f, 4000, 0, 800)),
            R("piece_expire", 0.9f, 0f, L(Cr, 0, 0.85f, 120, 0, 0.005f, 0.3f, 0.9f, 4500, 0, 300), L(Tr, 0, 0.3f, 180, 90, 0.002f, 0.1f, 0.5f), L(Nz, 0, 0.6f, 1, 1, 0.005f, 0.2f, 0.4f, 2000, 400)),
            R("pickup_lift", 0.2f, 0f, L(Tr, 0, 0.18f, 200, 320, 0.003f, 0.06f, 0.6f), L(Nz, 0, 0.12f, 1, 1, 0.002f, 0.05f, 0.3f, 1500)),
            R("dig_dirt", 0.26f, 0f, L(Nz, 0, 0.24f, 1, 1, 0.002f, 0.06f, 0.8f, 1800, 600, 150), L(Br, 0, 0.24f, 1, 1, 0.002f, 0.08f, 0.5f, 400)),
            R("place_block", 0.2f, 0f, L(Si, 0, 0.18f, 140, 90, 0.002f, 0.05f, 0.8f), L(Nz, 0, 0.15f, 1, 1, 0.002f, 0.04f, 0.6f, 1200)),
            R("topple_creak", 1.2f, 0f, L(Sw, 0, 1.1f, 90, 60, 0.2f, 0.5f, 0.6f, 700, 0, 120, 0.05f, 6f), L(Cr, 0, 1.1f, 70, 0, 0.2f, 0.5f, 0.4f, 3000), L(Nz, 0.4f, 0.75f, 1, 1, 0.4f, 0.3f, 0.3f, 1500, 600)),
            R("topple_crash", 1.6f, 2f, L(Si, 0, 1.2f, 70, 30, 0.002f, 0.3f, 1f), L(Br, 0, 1.6f, 1, 1, 0.002f, 0.4f, 1f, 1000, 150), L(Nz, 0, 0.4f, 1, 1, 0.001f, 0.06f, 0.8f, 7000, 900),
                L(Cr, 0, 1.5f, 150, 0, 0.005f, 0.5f, 0.7f, 5000)),

            // ---- pickups, progression, objective
            R("pickup_meat", 0.22f, 0f, L(Tr, 0, 0.12f, 300, 200, 0.002f, 0.05f, 0.6f), L(Si, 0.04f, 0.16f, 600, 900, 0.002f, 0.06f, 0.4f)),
            R("pickup_relic", 0.72f, 0f, L(Si, 0, 0.3f, 784, 784, 0.003f, 0.15f, 0.45f), L(Si, 0.07f, 0.3f, 988, 988, 0.003f, 0.15f, 0.45f),
                L(Si, 0.14f, 0.3f, 1175, 1175, 0.003f, 0.15f, 0.45f), L(Si, 0.21f, 0.45f, 1568, 1568, 0.003f, 0.2f, 0.45f), L(Nz, 0, 0.6f, 1, 1, 0.01f, 0.3f, 0.1f, 0, 0, 6000)),
            R("level_up", 1.4f, 0f, L(Tr, 0, 0.3f, 523, 523, 0.003f, 0.25f, 0.5f), L(Tr, 0.08f, 0.3f, 659, 659, 0.003f, 0.25f, 0.5f), L(Tr, 0.16f, 0.3f, 784, 784, 0.003f, 0.25f, 0.5f),
                L(Tr, 0.24f, 0.3f, 1046, 1046, 0.003f, 0.25f, 0.5f), L(Tr, 0.32f, 0.3f, 1318, 1318, 0.003f, 0.25f, 0.5f),
                L(Si, 0.4f, 1f, 1046, 1046, 0.02f, 0.6f, 0.3f), L(Si, 0.4f, 1f, 1318, 1318, 0.02f, 0.6f, 0.3f), L(Si, 0.4f, 1f, 1568, 1568, 0.02f, 0.6f, 0.3f)),
            R("hill_fanfare", 1f, 0f, L(Tr, 0, 0.3f, 523, 523, 0.003f, 0.3f, 0.5f), L(Tr, 0.09f, 0.3f, 659, 659, 0.003f, 0.3f, 0.5f), L(Tr, 0.18f, 0.3f, 784, 784, 0.003f, 0.3f, 0.5f), L(Tr, 0.27f, 0.7f, 1046, 1046, 0.003f, 0.4f, 0.5f)),
            R("hill_lost", 0.9f, 0f, L(Tr, 0, 0.3f, 784, 784, 0.003f, 0.25f, 0.5f), L(Tr, 0.12f, 0.3f, 659, 659, 0.003f, 0.25f, 0.5f), L(Tr, 0.24f, 0.6f, 523, 494, 0.003f, 0.35f, 0.5f), L(Sw, 0.24f, 0.6f, 131, 123, 0.01f, 0.35f, 0.2f, 1200)),
            R("hill_contested", 0.56f, 0f, L(Sq, 0, 0.1f, 660, 660, 0.002f, 0.08f, 0.35f, 2500), L(Sq, 0.12f, 0.1f, 550, 550, 0.002f, 0.08f, 0.35f, 2500), L(Sq, 0.24f, 0.1f, 660, 660, 0.002f, 0.08f, 0.35f, 2500), L(Sq, 0.36f, 0.1f, 550, 550, 0.002f, 0.08f, 0.35f, 2500)),

            // ---- pings and map
            R("ping_attack", 0.3f, 0f, L(Sq, 0, 0.09f, 1046, 1046, 0.002f, 0.08f, 0.4f, 4000), L(Sq, 0.11f, 0.12f, 1046, 1046, 0.002f, 0.08f, 0.4f, 4000)),
            R("ping_onmyway", 0.3f, 0f, L(Si, 0, 0.28f, 784, 1175, 0.003f, 0.15f, 0.5f)),
            R("ping_defend", 0.46f, 0f, L(Tr, 0, 0.2f, 523, 523, 0.003f, 0.2f, 0.5f), L(Tr, 0.1f, 0.34f, 784, 784, 0.003f, 0.2f, 0.5f)),
            R("ping_help", 0.46f, 0f, L(Si, 0, 0.2f, 1175, 1175, 0.003f, 0.15f, 0.5f, 0, 0, 0, 0.02f, 8f), L(Si, 0.12f, 0.32f, 880, 880, 0.003f, 0.15f, 0.5f, 0, 0, 0, 0.02f, 8f)),
            R("map_open", 0.22f, 0f, L(Nz, 0, 0.2f, 1, 1, 0.05f, 0.06f, 0.4f, 4000, 1500, 800), L(Tr, 0.05f, 0.12f, 660, 660, 0.003f, 0.05f, 0.2f)),
            R("map_close", 0.22f, 0f, L(Nz, 0, 0.2f, 1, 1, 0.05f, 0.06f, 0.4f, 1500, 4000, 800), L(Tr, 0.05f, 0.12f, 495, 495, 0.003f, 0.05f, 0.2f)),

            // ---- the end of a match: a small dry stone for each of the last ten seconds, the last one higher, then one low hit of
            // stone with a short horn in it
            Stones("match_tick", 0.16f, 0f, new[] { Stone(0, 1050, 1f) }),
            Stones("match_tick_last", 0.18f, 0f, new[] { Stone(0, 1320, 1f) }),
            Stones("match_time", 0.95f, 1.2f, new[] { Stone(0, 420, 1.2f), Stone(0.018f, 610, 0.6f) }, L(Si, 0, 0.5f, 104, 58, 0.002f, 0.13f, 1.1f),
                L(Sw, 0.012f, 0.9f, 147, 146, 0.03f, 0.26f, 1.5f, bp0: 420, bp1: 330, q: 1.6f), L(Sw, 0.012f, 0.9f, 220.5f, 219, 0.035f, 0.22f, 1f, bp0: 760, bp1: 520, q: 1.8f)),

            // ---- big-moment stingers
            R("sting_takeover", 1.6f, 2f, L(Nz, 0, 0.55f, 1, 1, 0.5f, 0.05f, 0.6f, 500, 8000, 300), L(Si, 0.55f, 1f, 80, 35, 0.002f, 0.35f, 1f), L(Br, 0.55f, 1f, 1, 1, 0.002f, 0.4f, 0.8f, 800, 150),
                L(Sw, 0.55f, 1f, 220, 220, 0.01f, 0.5f, 0.3f, 2000, 800), L(Sw, 0.55f, 1f, 277, 277, 0.01f, 0.5f, 0.3f, 2000, 800), L(Sw, 0.55f, 1f, 330, 330, 0.01f, 0.5f, 0.3f, 2000, 800)),
            R("sting_small", 0.5f, 0f, L(Tr, 0, 0.3f, 880, 880, 0.003f, 0.15f, 0.5f), L(Tr, 0.06f, 0.35f, 1320, 1320, 0.003f, 0.15f, 0.5f), L(Si, 0, 0.3f, 110, 60, 0.002f, 0.1f, 0.5f)),
            R("sting_kaiju", 1.8f, 2.5f, L(Sw, 0.4f, 1.3f, 110, 104, 0.004f, 0.45f, 2.6f, bp0: 620, bp1: 320, q: 1.2f), L(Nz, 0.4f, 0.6f, 1, 1, 0.002f, 0.12f, 2f, bp0: 700, bp1: 300, q: 1f), L(Si, 0.4f, 1.4f, 50, 25, 0.002f, 0.6f, 0.5f), L(Sw, 0.4f, 1.4f, 55, 55, 0.05f, 0.7f, 0.5f, 600, 0, 0, 0.05f, 6f), L(Nz, 0, 0.6f, 1, 1, 0.4f, 0.2f, 0.4f, 300, 2000)),
            R("sting_heal", 1.4f, 0f, L(Si, 0, 1.3f, 523, 523, 0.02f, 0.7f, 0.35f), L(Si, 0.08f, 1.2f, 659, 659, 0.02f, 0.7f, 0.35f), L(Si, 0.16f, 1.1f, 784, 784, 0.02f, 0.7f, 0.35f), L(Si, 0.24f, 1.1f, 1046, 1046, 0.02f, 0.7f, 0.35f)),

            // ---- low-frequency layer (replaces camera shake with shake off)
            R("sub_huge", 1.4f, 0f, L(Si, 0, 1.4f, 48, 26, 0.005f, 0.5f, 1f)),
            R("sub_big", 0.9f, 0f, L(Si, 0, 0.9f, 55, 32, 0.004f, 0.3f, 1f)),
            R("sub_step", 0.45f, 0f, L(Si, 0, 0.45f, 45, 32, 0.004f, 0.12f, 1f)),
            // a1-sounds: stand-ins until recordings exist. The Kaiju's step far away: a slow low swell, no click, and two
            // softer repeats as if off the hills. A blow on his rock hide: a thick thud with one stone clack in it.
            R("kaiju_step_far", 1.1f, 0.6f, L(Si, 0, 0.7f, 62, 34, 0.03f, 0.22f, 1f), L(Br, 0, 0.6f, 1, 1, 0.04f, 0.18f, 0.5f, 260, 120),
                L(Si, 0.26f, 0.5f, 56, 34, 0.04f, 0.16f, 0.38f), L(Si, 0.52f, 0.5f, 52, 32, 0.05f, 0.16f, 0.18f)),
            Stones("hit_hide", 0.36f, 1.1f, new[] { Stone(0.004f, 860, 0.42f) },
                L(Si, 0, 0.3f, 118, 50, 0.002f, 0.075f, 0.9f), L(Br, 0, 0.24f, 1, 1, 0.002f, 0.06f, 0.55f, 520, 180)),
            R("sub_small", 0.35f, 0f, L(Si, 0, 0.35f, 70, 45, 0.003f, 0.1f, 1f)),

            // ---- ambience
            // b12-jz: the wind used to be WHITE noise through one gentle (6 dB per octave) 500 Hz low-pass plus a 600 to 1400 Hz
            // white-noise band, peak-normalised: a steady full-band hiss that laptop speakers (no bass) play as pure white
            // noise. It is now brown noise (already falling 6 dB per octave above ~75 Hz) through a 300 Hz low-pass, so it
            // falls 12 dB per octave: a soft low gust, nothing above ~1 kHz. AM rates stay whole cycles per 6 s (seamless).
            Loop("amb_wind", 6f, L(Br, 0, 0, 1, 1, 0, 0, 1f, 300, 0, 50, 0, 0, 0.6f, 1f / 6f), L(Br, 0, 0, 1, 1, 0, 0, 0.3f, 650, 0, 180, 0, 0, 0.7f, 2f / 6f)),
            // b12-jz: water keeps its splash but loses the open hiss (the white 300 to 2500 Hz band is now brown noise
            // 250 to 1500 Hz; the crackle is low-passed at 2.4 kHz instead of 6 kHz).
            Loop("amb_water", 4f, L(Br, 0, 0, 1, 1, 0, 0, 0.5f, 1500, 0, 250), L(Cr, 0, 0, 600, 0, 0, 0, 0.35f, 2400, 0, 900), L(Br, 0, 0, 1, 1, 0, 0, 0.6f, 300)),
            R("amb_bird", 0.36f, 0f, L(Si, 0, 0.08f, 2800, 3600, 0.005f, 0.03f, 0.5f, 0, 0, 0, 0.05f, 30f), L(Si, 0.12f, 0.08f, 3000, 4000, 0.005f, 0.03f, 0.5f, 0, 0, 0, 0.05f, 30f),
                L(Si, 0.22f, 0.1f, 2600, 3400, 0.005f, 0.03f, 0.45f, 0, 0, 0, 0.05f, 30f)),
            R("amb_bird_trill", 0.42f, 0f, L(Si, 0, 0.4f, 3400, 3300, 0.02f, 0.15f, 0.45f, 0, 0, 0, 0.08f, 25f)),

            // ---- player-experience wave (lane F, 2026-11-22): the local player's own tier. Numbers for every recipe (peak,
            // RMS, length, dominant band) are in cm-incidents/player-experience-rebuild-2026-11-22/data/f-modes-audio/cues.md.
            // The Warrior's cleave: a low, wide air push (no blade), so a two-handed swing is not a knife slice.
            R("px_whoosh_cleave", 0.42f, 0f, L(Br, 0, 0.4f, 1, 1, 0.14f, 0.1f, 1.2f, 250, 1300, 60), L(Nz, 0, 0.38f, 1, 1, 0.13f, 0.08f, 0.45f, 400, 1800, 200),
                L(Si, 0, 0.36f, 120, 55, 0.12f, 0.12f, 0.25f)),
            // Six swings, one voice each. sw_* is the strike: it starts 70 ms before the hit and is loudest ON the hit. wi_* is the
            // wind-up of the same weapon, quieter: stone dragged, a soft whoosh, a clink, a tick, timber creaking, a glass chime.
            // ---- the cleaver: a slab of stone going through the air
            R("sw_warrior", 0.42f, 1.3f, L(Nz, 0, 0.12f, 1, 1, 0.068f, 0.03f, 1.1f, bp0: 380, bp1: 1000, q: 1f), L(Nz, 0.066f, 0.34f, 1, 1, 0.004f, 0.075f, 2.4f, bp0: 820, bp1: 300, q: 1f), L(Sw, 0.066f, 0.25f, 150, 92, 0.004f, 0.06f, 1.3f, bp0: 440, bp1: 270, q: 1.4f),
                L(Cr, 0.05f, 0.25f, 220, 0, 0.016f, 0.05f, 0.8f, bp0: 1700, bp1: 1200, q: 1.1f)),
            // the bone staff: long, light and whippy, with a dry rattle at its head
            R("sw_farmer", 0.26f, 0f, L(Nz, 0, 0.11f, 1, 1, 0.062f, 0.025f, 1f, bp0: 900, bp1: 2500, q: 1.4f), L(Nz, 0.066f, 0.16f, 1, 1, 0.002f, 0.032f, 1.5f, bp0: 2200, bp1: 900, q: 1.5f), L(Tr, 0.068f, 0.06f, 1180, 1120, 0.0006f, 0.01f, 0.6f), L(Tr, 0.1f, 0.05f, 1420, 1360, 0.0006f, 0.008f, 0.3f)),
            // the pick: heavy at one end, the crystal in its head sings
            R("sw_miner", 0.36f, 0.8f, L(Nz, 0, 0.1f, 1, 1, 0.065f, 0.02f, 0.7f, bp0: 650, bp1: 1700, q: 1.2f), L(Nz, 0.066f, 0.24f, 1, 1, 0.003f, 0.045f, 2f, bp0: 1450, bp1: 520, q: 1.2f), L(Tr, 0.066f, 0.14f, 300, 220, 0.002f, 0.035f, 0.6f),
                L(Si, 0.066f, 0.26f, 2650, 2630, 0.001f, 0.06f, 0.26f), L(Si, 0.066f, 0.2f, 4010, 3990, 0.001f, 0.035f, 0.13f)),
            // the pry bar: thin iron that hums as it turns over
            R("sw_demolitions", 0.3f, 0f, L(Nz, 0, 0.09f, 1, 1, 0.06f, 0.018f, 0.7f, bp0: 1200, bp1: 2600, q: 1.8f), L(Nz, 0.066f, 0.16f, 1, 1, 0.002f, 0.03f, 1.4f, bp0: 1900, bp1: 850, q: 2f), L(Si, 0.066f, 0.22f, 742, 736, 0.001f, 0.06f, 0.5f, am: 0.7f, amRate: 46f), L(Si, 0.066f, 0.18f, 2090, 2080, 0.001f, 0.04f, 0.25f)),
            // the mallet: a barrel of wood, more push than edge
            R("sw_builder", 0.4f, 1.4f, L(Nz, 0, 0.1f, 1, 1, 0.066f, 0.02f, 0.6f, bp0: 250, bp1: 650, q: 1f), L(Nz, 0.066f, 0.3f, 1, 1, 0.002f, 0.07f, 3f, bp0: 620, bp1: 260, q: 1f), L(Si, 0.066f, 0.3f, 160, 84, 0.002f, 0.07f, 0.5f), L(Tr, 0.066f, 0.14f, 330, 250, 0.001f, 0.035f, 0.9f)),
            // the brass lantern on its ring, swept across the front: the air of it falls away until she is past her right side
            R("sw_healer", 0.5f, 0f, L(Nz, 0, 0.09f, 1, 1, 0.065f, 0.015f, 0.5f, bp0: 1000, bp1: 2600, q: 1.2f), L(Nz, 0.066f, 0.2f, 1, 1, 0.002f, 0.042f, 1.3f, bp0: 2000, bp1: 700, q: 1.4f), L(Si, 0.066f, 0.42f, 1046.5f, 1046.5f, 0.0015f, 0.12f, 0.55f), L(Si, 0.066f, 0.32f, 2428, 2428, 0.0015f, 0.06f, 0.25f), L(Tr, 0.066f, 0.08f, 760, 640, 0.001f, 0.015f, 0.5f)),
            R("wi_warrior", 0.42f, 0f, L(Nz, 0, 0.4f, 1, 1, 0.3f, 0.05f, 1f, am: 0.75f, amRate: 27f, bp0: 420, bp1: 780, q: 1.6f), L(Cr, 0, 0.38f, 160, 0, 0.28f, 0.05f, 0.8f, bp0: 1500, bp1: 2000, q: 1f)),
            R("wi_farmer", 0.3f, 0f, L(Nz, 0, 0.28f, 1, 1, 0.2f, 0.035f, 1f, bp0: 600, bp1: 1500, q: 1.3f)),
            R("wi_miner", 0.3f, 0f, L(Si, 0.02f, 0.26f, 2090, 2080, 0.001f, 0.05f, 0.6f), L(Si, 0.02f, 0.2f, 3370, 3360, 0.001f, 0.03f, 0.35f), L(Tr, 0.02f, 0.05f, 900, 800, 0.001f, 0.01f, 0.5f)),
            R("wi_demolitions", 0.22f, 0f, L(Tr, 0, 0.03f, 1750, 1650, 0.0006f, 0.006f, 1f), L(Tr, 0.1f, 0.03f, 2050, 1950, 0.0006f, 0.006f, 1f), L(Nz, 0, 0.012f, 1, 1, 0.0005f, 0.003f, 0.5f, bp0: 3000, q: 1f), L(Nz, 0.1f, 0.012f, 1, 1, 0.0005f, 0.003f, 0.5f, bp0: 3000, q: 1f)),
            R("wi_builder", 0.46f, 0f, L(Sw, 0, 0.44f, 30, 74, 0.25f, 0.12f, 2f, fm: 0.08f, fmRate: 11f, bp0: 620, bp1: 900, q: 5f), L(Sw, 0, 0.42f, 30.5f, 75, 0.25f, 0.1f, 1.4f, fm: 0.08f, fmRate: 11f, bp0: 1350, bp1: 1750, q: 6f)),
            R("wi_healer", 0.34f, 0f, L(Si, 0, 0.32f, 1175, 1175, 0.02f, 0.09f, 0.6f), L(Si, 0.05f, 0.27f, 1760, 1760, 0.02f, 0.08f, 0.4f)),
            // Six hits, each in what the fighter holds (the sandbox): stone, bone, pick, iron, wood, brass.
            Stones("ht_warrior", 0.4f, 1.5f, new[] { Stone(0, 880, 1f) }, L(Nz, 0, 0.3f, 1, 1, 0.001f, 0.055f, 3.2f, bp0: 540, bp1: 280, q: 1.1f), L(Si, 0, 0.3f, 165, 62, 0.0015f, 0.06f, 0.5f),
                L(Cr, 0.025f, 0.3f, 110, 0, 0.002f, 0.07f, 0.8f, bp0: 1900, bp1: 1300, q: 1f), L(Si, 0, 0.2f, 2480, 2470, 0.001f, 0.045f, 0.12f)),
            R("ht_farmer", 0.24f, 0.9f, L(Tr, 0, 0.08f, 1180, 1100, 0.0005f, 0.015f, 1f), L(Tr, 0, 0.06f, 2040, 1960, 0.0005f, 0.009f, 0.6f), L(Nz, 0, 0.08f, 1, 1, 0.0005f, 0.012f, 1.7f, bp0: 1500, bp1: 1200, q: 2.4f),
                L(Tr, 0, 0.16f, 440, 350, 0.0008f, 0.034f, 1f), L(Nz, 0, 0.16f, 1, 1, 0.0008f, 0.032f, 1.9f, bp0: 620, bp1: 420, q: 1.3f)),
            Stones("ht_miner", 0.42f, 1.1f, new[] { Stone(0, 1300, 0.9f) }, L(Tr, 0, 0.2f, 390, 260, 0.0008f, 0.042f, 1f), L(Nz, 0, 0.2f, 1, 1, 0.0008f, 0.036f, 2.2f, bp0: 640, bp1: 420, q: 1.2f),
                L(Si, 0, 0.36f, 2650, 2640, 0.0008f, 0.09f, 0.4f), L(Si, 0, 0.26f, 4010, 4000, 0.0008f, 0.05f, 0.2f)),
            R("ht_demolitions", 0.42f, 1f, L(Si, 0, 0.36f, 742, 738, 0.0005f, 0.075f, 0.75f), L(Si, 0, 0.36f, 1310, 1306, 0.0005f, 0.085f, 0.5f), L(Si, 0, 0.26f, 2090, 2084, 0.0005f, 0.05f, 0.32f), L(Sq, 0, 0.1f, 742, 730, 0.0005f, 0.016f, 0.5f, 4000, 1800),
                L(Nz, 0, 0.03f, 1, 1, 0.0004f, 0.005f, 0.8f, bp0: 2600, q: 1f), L(Nz, 0, 0.2f, 1, 1, 0.0008f, 0.04f, 2.3f, bp0: 520, bp1: 340, q: 1.2f)),
            R("ht_builder", 0.32f, 1.4f, L(Tr, 0, 0.22f, 315, 228, 0.0008f, 0.042f, 1.4f), L(Tr, 0, 0.12f, 655, 520, 0.0006f, 0.022f, 0.9f), L(Nz, 0, 0.2f, 1, 1, 0.0008f, 0.034f, 3.2f, bp0: 430, bp1: 330, q: 2f), L(Nz, 0, 0.05f, 1, 1, 0.0005f, 0.008f, 0.9f, bp0: 1100, q: 2f), L(Si, 0, 0.25f, 142, 70, 0.0015f, 0.055f, 0.5f)),
            R("ht_healer", 0.8f, 0.7f, L(Si, 0, 0.78f, 1046.5f, 1046.5f, 0.001f, 0.2f, 0.6f), L(Si, 0, 0.5f, 2428, 2428, 0.0008f, 0.11f, 0.32f), L(Si, 0, 0.3f, 4290, 4290, 0.0008f, 0.045f, 0.14f), L(Nz, 0, 0.16f, 1, 1, 0.0008f, 0.03f, 1.6f, bp0: 700, bp1: 450, q: 1.2f),
                L(Tr, 0, 0.16f, 370, 300, 0.0008f, 0.034f, 0.9f), L(Cr, 0.03f, 0.25f, 130, 0, 0.002f, 0.06f, 0.35f, bp0: 3800, bp1: 3000, q: 1.2f)),
            // The shield: a wooden round in a rim of stone, a crystal in the middle.
            Stones("shield_hit", 0.4f, 1.2f, new[] { Stone(0, 760, 1.1f), Stone(0.018f, 1250, 0.4f) }, L(Tr, 0, 0.24f, 335, 250, 0.0008f, 0.05f, 1.1f), L(Nz, 0, 0.24f, 1, 1, 0.0008f, 0.045f, 2.4f, bp0: 430, bp1: 330, q: 1.6f), L(Si, 0, 0.34f, 1975, 1970, 0.001f, 0.09f, 0.16f)),
            Stones("shield_up", 0.46f, 0.8f, new[] { Stone(0.05f, 620, 0.9f) }, L(Nz, 0, 0.08f, 1, 1, 0.05f, 0.012f, 0.8f, bp0: 500, bp1: 1000, q: 1.2f), L(Tr, 0.05f, 0.2f, 245, 205, 0.001f, 0.045f, 0.8f), L(Si, 0.05f, 0.4f, 1568, 1568, 0.04f, 0.1f, 0.22f)),
            // The mend: one warm note (C, at home in the score's F minor), for the one who is healed.
            R("mend_note", 1.2f, 0f, L(Si, 0, 1.18f, 523.25f, 523.25f, 0.018f, 0.36f, 1f), L(Si, 0, 0.8f, 1046.5f, 1046.5f, 0.012f, 0.18f, 0.22f), L(Tr, 0, 1.1f, 261.63f, 261.63f, 0.04f, 0.32f, 0.4f), L(Si, 0, 0.4f, 1569.75f, 1569.75f, 0.01f, 0.09f, 0.07f)),
            // The Builder's walls: set down (a short drag, the knock, it settles), cracked, and coming down stone by stone.
            Stones("stone_set", 0.44f, 1.1f, new[] { Stone(0.06f, 680, 1.2f), Stone(0.14f, 1100, 0.22f) }, L(Nz, 0, 0.08f, 1, 1, 0.05f, 0.012f, 0.9f, am: 0.7f, amRate: 38f, bp0: 950, bp1: 600, q: 1.5f), L(Si, 0.06f, 0.25f, 150, 85, 0.001f, 0.05f, 0.6f), L(Nz, 0.06f, 0.25f, 1, 1, 0.001f, 0.045f, 2f, bp0: 390, bp1: 300, q: 1.2f)),
            Stones("stone_crack", 0.5f, 0.9f, new[] { Stone(0, 1500, 0.8f), Stone(0.06f, 1050, 0.5f) }, L(Nz, 0, 0.05f, 1, 1, 0.0004f, 0.007f, 1.6f, bp0: 2600, bp1: 1900, q: 1f), L(Cr, 0.01f, 0.45f, 240, 0, 0.002f, 0.1f, 1.2f, bp0: 2000, bp1: 1200, q: 1f), L(Tr, 0, 0.16f, 500, 330, 0.0008f, 0.032f, 0.7f)),
            Stones("stone_fall", 1.5f, 1.8f, new[] { Stone(0, 520, 1.2f), Stone(0.11f, 700, 1f), Stone(0.24f, 460, 1.1f), Stone(0.41f, 820, 0.6f), Stone(0.62f, 1000, 0.35f) },
                L(Nz, 0, 1.2f, 1, 1, 0.01f, 0.22f, 2.2f, bp0: 420, bp1: 240, q: 1f), L(Si, 0, 0.7f, 140, 50, 0.002f, 0.14f, 0.6f), L(Cr, 0, 1.4f, 110, 0, 0.005f, 0.34f, 0.9f, bp0: 1500, bp1: 900, q: 1f)),
            // Near things, very quiet: the hill's stones hum, leaves, and a bridge that takes the wind.
            Loop("amb_hill", 4f, L(Si, 0, 0, 174.5f, 174.5f, 0, 0, 0.5f, am: 0.4f, amRate: 0.25f), L(Si, 0, 0, 261.5f, 261.5f, 0, 0, 0.35f, am: 0.6f, amRate: 0.5f), L(Si, 0, 0, 349.25f, 349.25f, 0, 0, 0.2f, am: 0.8f, amRate: 0.75f), L(Nz, 0, 0, 1, 1, 0, 0, 0.3f, bp0: 480, q: 1.5f)),
            Loop("amb_leaves", 4f, L(Nz, 0, 0, 1, 1, 0, 0, 0.8f, am: 0.8f, amRate: 0.25f, bp0: 2400, q: 0.9f), L(Nz, 0, 0, 1, 1, 0, 0, 0.4f, am: 0.85f, amRate: 0.75f, bp0: 4000, q: 1.2f), L(Cr, 0, 0, 26, 0, 0, 0, 0.5f, bp0: 3000, q: 1.2f)),
            R("amb_bridge", 0.95f, 0f, L(Sw, 0, 0.5f, 58, 84, 0.25f, 0.12f, 1.5f, fm: 0.1f, fmRate: 7f, bp0: 760, bp1: 980, q: 6f), L(Sw, 0.42f, 0.5f, 82, 60, 0.14f, 0.1f, 1.1f, fm: 0.08f, fmRate: 9f, bp0: 1250, bp1: 900, q: 6f), L(Tr, 0.56f, 0.06f, 430, 380, 0.0008f, 0.02f, 0.4f)),
            // A contact with nobody in it: a thin, light air swish (no slice, no body).
            R("px_air_swish", 0.2f, 0f, L(Nz, 0, 0.18f, 1, 1, 0.05f, 0.04f, 1f, 1800, 4200, 900)),
            // The hit-confirm tick (the shooter convention): 75 ms, two partials at 2.8 and 3.7 kHz, the same for every class.
            R("px_confirm", 0.075f, 0f, L(Si, 0, 0.07f, 2900, 2700, 0.001f, 0.018f, 1f), L(Si, 0, 0.06f, 3800, 3600, 0.001f, 0.012f, 0.45f),
                L(Nz, 0, 0.01f, 1, 1, 0.0005f, 0.003f, 0.3f, 0, 0, 2500)),
            // The kill confirm: the tick, then a higher second note.
            R("px_confirm_kill", 0.18f, 0f, L(Si, 0, 0.07f, 2700, 2700, 0.001f, 0.02f, 1f), L(Si, 0.08f, 0.09f, 3600, 3600, 0.001f, 0.03f, 1f),
                L(Si, 0.08f, 0.08f, 4800, 4800, 0.001f, 0.015f, 0.25f)),
            // Weapon bodies under the recorded punches: heavy thud (cleave, hammer), sharp crack (staff, pick), clank (pry
            // bar), dull bell (lantern; G, in the score's F minor).
            // The body sits at 200 to 700 Hz (it was 99% under 200 Hz: a laptop played only its click).
            R("px_thud", 0.3f, 1.5f, L(Si, 0, 0.28f, 150, 48, 0.001f, 0.055f, 0.55f), L(Tr, 0, 0.18f, 400, 220, 0.001f, 0.045f, 1.1f), L(Nz, 0, 0.18f, 1, 1, 0.0008f, 0.04f, 3.4f, bp0: 560, bp1: 300, q: 1.1f),
                L(Nz, 0, 0.03f, 1, 1, 0.0005f, 0.007f, 0.6f, 4000, 1500, 400)),
            R("px_crack", 0.22f, 1.2f, L(Nz, 0, 0.05f, 1, 1, 0.0005f, 0.012f, 1f, 9000, 3000, 1200), L(Cr, 0, 0.15f, 700, 0, 0.0005f, 0.03f, 0.5f, 8000, 0, 1500),
                L(Si, 0, 0.12f, 240, 140, 0.001f, 0.035f, 0.6f)),
            R("px_clank", 0.35f, 0f, L(Sq, 0, 0.3f, 620, 600, 0.0005f, 0.06f, 0.5f, 5000, 2000), L(Si, 0, 0.3f, 1480, 1460, 0.0005f, 0.08f, 0.45f),
                L(Si, 0, 0.3f, 2210, 2200, 0.0005f, 0.05f, 0.3f), L(Nz, 0, 0.02f, 1, 1, 0.0005f, 0.006f, 0.5f, 6000, 0, 800)),
            R("px_bell", 0.6f, 0f, L(Si, 0, 0.6f, 392, 392, 0.002f, 0.22f, 1f), L(Si, 0, 0.5f, 1050, 1050, 0.002f, 0.12f, 0.45f),
                L(Si, 0, 0.4f, 1630, 1630, 0.002f, 0.07f, 0.25f), L(Br, 0, 0.08f, 1, 1, 0.001f, 0.02f, 0.4f, 1200)),
            // The receiving end: a low body thump (I was hit), a sharper ring when my shield took it.
            R("px_hurt_thump", 0.26f, 1.6f, L(Si, 0, 0.24f, 85, 38, 0.001f, 0.07f, 1f), L(Br, 0, 0.15f, 1, 1, 0.001f, 0.04f, 0.7f, 600, 200),
                L(Tr, 0, 0.1f, 170, 90, 0.001f, 0.03f, 0.6f)),
            R("px_hurt_blocked", 0.3f, 0f, L(Si, 0, 0.28f, 1320, 1300, 0.0005f, 0.06f, 0.7f), L(Sq, 0, 0.2f, 660, 650, 0.0005f, 0.04f, 0.35f, 4000, 1500),
                L(Nz, 0, 0.03f, 1, 1, 0.0005f, 0.008f, 0.6f, 7000, 0, 1000), L(Si, 0, 0.15f, 90, 50, 0.001f, 0.04f, 0.6f)),
            // Low health: one lub-dub (the director repeats it at 1.2 to 1.8 Hz). A 124 Hz overtone so laptop speakers carry it.
            R("px_heartbeat", 0.42f, 0f, L(Si, 0, 0.12f, 62, 45, 0.004f, 0.035f, 1f), L(Si, 0.17f, 0.12f, 55, 40, 0.004f, 0.03f, 0.75f),
                L(Tr, 0, 0.1f, 124, 90, 0.004f, 0.03f, 0.75f), L(Tr, 0.17f, 0.1f, 110, 80, 0.004f, 0.03f, 0.6f),
                L(Br, 0, 0.08f, 1, 1, 0.004f, 0.02f, 0.25f, 300), L(Br, 0.17f, 0.08f, 1, 1, 0.004f, 0.02f, 0.2f, 300)),
            R("px_my_death", 0.7f, 1.1f, L(Si, 0, 0.65f, 220, 55, 0.005f, 0.25f, 0.8f), L(Tr, 0, 0.6f, 330, 82, 0.005f, 0.2f, 0.35f, 2000, 400),
                L(Br, 0, 0.4f, 1, 1, 0.002f, 0.12f, 0.6f, 800, 150)),
            R("px_my_respawn", 0.5f, 0f, L(Tr, 0, 0.45f, 349, 698, 0.02f, 0.18f, 0.6f), L(Si, 0.05f, 0.4f, 523, 1047, 0.02f, 0.15f, 0.45f),
                L(Nz, 0, 0.4f, 1, 1, 0.15f, 0.1f, 0.15f, 6000, 9000, 3000)),
            // Kills: a short proud F to C (the score's key), under half a second; the assist is one softer note.
            R("px_kill_sting", 0.45f, 0.8f, L(Sw, 0, 0.14f, 349, 349, 0.004f, 0.08f, 0.7f, 2400, 1600), L(Sw, 0.11f, 0.3f, 523, 523, 0.004f, 0.14f, 0.8f, 3000, 1500),
                L(Si, 0.11f, 0.3f, 1047, 1047, 0.002f, 0.1f, 0.3f), L(Si, 0, 0.12f, 87, 60, 0.002f, 0.05f, 0.5f)),
            R("px_assist_sting", 0.32f, 0f, L(Tr, 0, 0.3f, 523, 523, 0.004f, 0.12f, 0.7f), L(Si, 0.05f, 0.25f, 784, 784, 0.004f, 0.1f, 0.35f)),
            // The world answers: the soft neutral "denied" tick (Blizzard's error-sound convention), a shield clang, a dodge
            // "phew", a wall thud, the dull clonk of something that cannot break, a dig scrape, a gather rustle.
            R("px_denied", 0.09f, 0f, L(Si, 0, 0.08f, 330, 290, 0.001f, 0.03f, 1f), L(Tr, 0, 0.06f, 660, 580, 0.001f, 0.02f, 0.3f)),
            R("px_shield_clang", 0.45f, 0f, L(Si, 0, 0.42f, 980, 975, 0.0005f, 0.12f, 0.6f), L(Si, 0, 0.4f, 2460, 2450, 0.0005f, 0.08f, 0.4f),
                L(Sq, 0, 0.2f, 490, 488, 0.0005f, 0.05f, 0.3f, 3500, 1200), L(Nz, 0, 0.02f, 1, 1, 0.0005f, 0.006f, 0.6f, 8000, 0, 1000)),
            // px lane F fix round: MY successful dodge (rising air + a clean whistle; the crowd's phew falls) and the Farmer's
            // glancing hit (a soft dull scuff, 90 ms).
            R("px_my_dodge", 0.3f, 0f, L(Nz, 0, 0.28f, 1, 1, 0.015f, 0.09f, 1f, 1800, 6000, 600), L(Si, 0.02f, 0.24f, 700, 1600, 0.03f, 0.08f, 0.35f),
                L(Tr, 0.18f, 0.08f, 1320, 1320, 0.002f, 0.03f, 0.25f)),
            R("px_glance", 0.09f, 0f, L(Tr, 0, 0.08f, 520, 420, 0.001f, 0.025f, 0.7f), L(Nz, 0, 0.05f, 1, 1, 0.001f, 0.015f, 0.5f, 2500, 1200, 500)),
            R("px_phew", 0.28f, 0f, L(Nz, 0, 0.26f, 1, 1, 0.03f, 0.08f, 1f, 3200, 800, 400), L(Si, 0, 0.22f, 700, 420, 0.02f, 0.07f, 0.15f)),
            R("px_wall_thud", 0.22f, 0f, L(Si, 0, 0.2f, 140, 80, 0.001f, 0.05f, 1f), L(Nz, 0, 0.1f, 1, 1, 0.001f, 0.03f, 0.6f, 1400, 400, 150)),
            R("px_clonk", 0.2f, 0f, L(Si, 0, 0.18f, 200, 160, 0.0008f, 0.04f, 1f), L(Tr, 0, 0.12f, 470, 430, 0.0008f, 0.025f, 0.4f),
                L(Nz, 0, 0.04f, 1, 1, 0.0005f, 0.01f, 0.4f, 1500, 600, 200)),
            R("px_dig_scrape", 0.32f, 0f, L(Nz, 0, 0.3f, 1, 1, 0.01f, 0.12f, 1f, 2200, 900, 300, 0, 0, 0.6f, 22f), L(Cr, 0, 0.3f, 180, 0, 0.005f, 0.1f, 0.4f, 4000)),
            R("px_gather_start", 0.2f, 0f, L(Nz, 0, 0.18f, 1, 1, 0.02f, 0.06f, 1f, 2500, 1500, 500, 0, 0, 0.5f, 30f)),
            // The feint flick: a quick bright air flick over the blade (the swing it cancels is the lower whoosh).
            R("px_feint_flick", 0.14f, 0f, L(Nz, 0, 0.12f, 1, 1, 0.02f, 0.03f, 0.8f, 3000, 7000, 1500), L(Si, 0, 0.1f, 900, 1400, 0.01f, 0.03f, 0.2f)),
            // b13 events that were silent: the corruption roll, a Kaiju power, a crystal mined.
            R("px_corruption_roll", 0.6f, 0f, L(Cr, 0, 0.5f, 40, 0, 0.01f, 0.2f, 0.7f, 3000, 0, 300), L(Sw, 0, 0.55f, 92, 69, 0.03f, 0.25f, 0.5f, 900, 400),
                L(Si, 0, 0.5f, 46, 40, 0.05f, 0.25f, 0.5f)),
            R("px_kaiju_power", 0.9f, 1.2f, L(Sw, 0, 0.85f, 55, 110, 0.15f, 0.35f, 0.6f, 600, 1400), L(Si, 0, 0.8f, 41, 55, 0.1f, 0.4f, 0.7f),
                L(Nz, 0, 0.6f, 1, 1, 0.2f, 0.2f, 0.25f, 1500, 3000, 200)),
            R("px_crystal", 0.5f, 0f, L(Si, 0, 0.45f, 1568, 1568, 0.001f, 0.15f, 0.6f), L(Si, 0, 0.4f, 2349, 2349, 0.001f, 0.1f, 0.45f),
                L(Si, 0, 0.35f, 3729, 3729, 0.001f, 0.06f, 0.25f)),
            // Combine hooks (AutopilotChanged, CriticalHit): autopilot on falls C to F, off (you have control) rises F to C;
            // the critical is a hard crack with a high ring.
            R("px_autopilot_on", 0.36f, 0f, L(Tr, 0, 0.16f, 523, 523, 0.004f, 0.08f, 0.6f), L(Tr, 0.15f, 0.2f, 349, 349, 0.004f, 0.1f, 0.6f)),
            R("px_autopilot_off", 0.36f, 0f, L(Tr, 0, 0.16f, 349, 349, 0.004f, 0.08f, 0.6f), L(Tr, 0.15f, 0.2f, 523, 523, 0.004f, 0.1f, 0.6f)),
            R("px_critical", 0.3f, 1.3f, L(Nz, 0, 0.06f, 1, 1, 0.0005f, 0.015f, 1f, 10000, 3500, 1500), L(Si, 0, 0.25f, 1760, 1700, 0.001f, 0.06f, 0.5f),
                L(Si, 0, 0.2f, 130, 60, 0.001f, 0.05f, 0.7f)),
        };

        private static Dictionary<string, SynthRecipe> _byId;

        public static SynthRecipe Find(string id)
        {
            if (id == null) return null;
            if (_byId == null)
            {
                var d = new Dictionary<string, SynthRecipe>(All.Length);
                foreach (SynthRecipe r in All) d[r.Id] = r;
                _byId = d;
            }
            return _byId.TryGetValue(id, out SynthRecipe x) ? x : null;
        }
    }
}
