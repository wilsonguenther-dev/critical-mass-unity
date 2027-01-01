using System;
using System.Linq;
using CriticalMass.Runtime.Audio;
using CriticalMass.Runtime.Audio.Sound;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>How loud the hatch is in a player's ears: the game's own sounds at their own levels, measured the way broadcasters do it
    /// (ITU-R BS.1770: the loudest 0.4 s). A match lies near -18 LUFS. The sting is a music file; HatchMix.StingLevel leaves room for it.</summary>
    [TestFixture]
    public sealed class HatchLoudnessTests
    {
        const int Rate = 48000;

        static double[] Filter(double[] x, double b0, double b1, double b2, double a1, double a2)
        {
            var y = new double[x.Length];
            double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
            for (int i = 0; i < x.Length; i++)
            {
                y[i] = b0 * x[i] + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x[i]; y2 = y1; y1 = y[i];
            }
            return y;
        }

        /// <summary>The loudest 0.4 s (LUFS) of a mono sound in the middle of a stereo mix, behind the master's headroom.</summary>
        static double Loudest(string cue, float level)
        {
            CueDef c = SoundTable.Cues[SoundTable.IndexOf(cue)];
            float[] m = SoundSynth.Render(SynthRecipes.Find(c.Synth[0]), 0, Rate);
            double gain = c.Gain * level * MasterLimiter.HeadroomGain * Math.Sqrt(0.5);   // the middle of the picture is 3 dB down in each ear
            double[] k = Filter(m.Select(v => v * gain).ToArray(), 1.53512485958697, -2.69169618940638, 1.19839281085285, -1.69065929318241, 0.73248077421585);
            k = Filter(k, 1, -2, 1, -1.99004745483398, 0.99007225036621);
            int n = (int)(0.4 * Rate);
            double sum = 0, most = 0;
            for (int i = 0; i < k.Length; i++)
            {
                sum += k[i] * k[i];
                if (i >= n) sum -= k[i - n] * k[i - n];
                most = Math.Max(most, sum);
            }
            return -0.691 + 10 * Math.Log10(2 * most / n);
        }

        [TestCase("kaiju_hatch", HatchMix.ShellLevel)]
        [TestCase("baby_roar", HatchMix.RoarLevel)]
        [TestCase("kaiju_roar", HatchMix.RoarLevel)]
        [TestCase("kaiju_roar_wild", HatchMix.RoarLevel)]
        [TestCase("hatch_land", HatchMix.LandLevel)]
        public void TheHatchIsTheLoudestMomentButHurtsNobody(string cue, float level)
        {
            double loud = Loudest(cue, level);
            Console.WriteLine($"{cue}: {loud:F1} LUFS, at full level {Loudest(cue, 1f):F1}");
            Assert.LessOrEqual(loud, -10.5, "too loud beside a match near -18");
            Assert.GreaterOrEqual(loud, -15, "it is still the great moment");
        }
    }
}
