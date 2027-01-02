using System.Collections.Generic;
using CriticalMass.Runtime.Game;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>Automatic picture quality: the machine's facts and measured frame times in, a step and a reason out.</summary>
    public sealed class AutoQualityTests
    {
        static readonly string[] Names = { "Very Low", "Low", "Medium", "High", "Very High", "Ultra" };
        const double Hz60 = 1000.0 / 60;

        static MachineFacts Pc(string gpu, int gpuMb = 2048, int ramMb = 16000, int cores = 8) => new MachineFacts(gpu, gpuMb, ramMb, cores);
        static int Level(MachineFacts m) => AutoQuality.LevelOf(AutoQuality.FirstGuess(m).step);

        [TestCase("Intel(R) UHD Graphics 620")]
        [TestCase("Intel(R) Iris(R) Xe Graphics")]
        [TestCase("Intel(R) Arc(TM) Graphics")]
        [TestCase("Intel(R) Arc(TM) 140V GPU (16GB)")]
        [TestCase("AMD Radeon(TM) Graphics")]
        [TestCase("AMD Radeon 780M Graphics")]
        [TestCase("AMD Radeon(TM) 610M")]
        [TestCase("AMD Radeon(TM) Vega 8 Graphics")]
        [TestCase("Snapdragon(R) X Elite - X1E78100 - Qualcomm(R) Adreno(TM) GPU")]
        public void BuiltInGraphicsStartAtLowWhateverMemoryTheyReport(string gpu)
        {
            Assert.AreEqual(FramePolicy.LevelLow, Level(Pc(gpu, 8189)));
        }

        [TestCase("NVIDIA GeForce RTX 4060 Laptop GPU", 8000, FramePolicy.LevelHigh)]
        [TestCase("AMD Radeon RX 7600S", 8176, FramePolicy.LevelHigh)]
        [TestCase("Intel(R) Arc(TM) A770 Graphics", 16288, FramePolicy.LevelHigh)]
        [TestCase("NVIDIA GeForce GTX 1650", 4096, FramePolicy.LevelMedium)]
        [TestCase("NVIDIA GeForce MX150", 2048, FramePolicy.LevelLow)]
        [TestCase("Some New Maker X1", 8000, FramePolicy.LevelMedium)]
        [TestCase("", 0, FramePolicy.LevelMedium)]
        public void CardsStartByTheirMemoryAndUnknownOnesInTheMiddle(string gpu, int mb, int level)
        {
            Assert.AreEqual(level, Level(Pc(gpu, mb)));
        }

        [Test]
        public void SmallMachinesStartLower()
        {
            Assert.AreEqual(0, AutoQuality.FirstGuess(Pc("Microsoft Basic Render Driver", 8189)).step, "no graphics chip");
            Assert.AreEqual(AutoQuality.LowStep - 1, AutoQuality.FirstGuess(Pc("Intel(R) UHD Graphics 600", 1024, 8000, 4)).step, "four processor threads");
            Assert.AreEqual(FramePolicy.LevelMedium, Level(Pc("NVIDIA GeForce RTX 3060", 12288, 8192)), "8 GB of memory");
            Assert.AreEqual(FramePolicy.LevelMedium, Level(Pc("Apple M1", 5461, 8192)));
            Assert.AreEqual(FramePolicy.LevelHigh, Level(Pc("Apple M4 Pro", 18432, 24576, 12)));
        }

        [Test]
        public void ASmallScreenKeepsEveryPixelAndABigOneCostsTheSame()
        {
            double low = AutoQuality.DotsOf(AutoQuality.LowStep);
            Assert.AreEqual(1f, FramePolicy.RenderScaleFor(1f, low, 1366, 768), "a 768-line laptop is not made rougher for nothing");
            Assert.AreEqual(0.75f, FramePolicy.RenderScaleFor(1f, low, 1920, 1080), 0.011f, "Low at 1080p is what was measured");
            Assert.LessOrEqual(FramePolicy.RenderScaleFor(1f, low, 2560, 1600), 0.54f);
            Assert.AreEqual(1f, FramePolicy.RenderScaleFor(1f, AutoQuality.DotsOf(AutoQuality.HighStep), 1920, 1080));
            for (int s = 1; s < AutoQuality.Steps; s++) Assert.Greater(AutoQuality.DotsOf(s), AutoQuality.DotsOf(s - 1));
        }

        [Test]
        public void TheMeasuredMacStaysAtMediumAndABuiltInChipWithRoomGoesUpOneStep()
        {
            (int step, _) = AutoQuality.Judge(AutoQuality.MediumStep, 4, new FrameLook(16.7, 11.0, Hz60, 40));
            Assert.AreEqual(AutoQuality.MediumStep, step);
            (step, _) = AutoQuality.Judge(AutoQuality.LowStep, 4, new FrameLook(16.7, 5.0, Hz60, 40));
            Assert.AreEqual(AutoQuality.MediumStep, step);
            (step, _) = AutoQuality.Judge(AutoQuality.LowStep, 4, new FrameLook(16.7, 9.0, Hz60, 40));
            Assert.AreEqual(AutoQuality.LowStep, step, "Low fits, Medium would not hold 60");
            (step, _) = AutoQuality.Judge(AutoQuality.LowStep, 4, new FrameLook(16.7, 0, Hz60, 40));
            Assert.AreEqual(AutoQuality.LowStep, step, "a machine that cannot time its graphics never goes up");
            (step, _) = AutoQuality.Judge(AutoQuality.HighStep, 4, new FrameLook(6.9, 1.0, 6.9, 40));
            Assert.AreEqual(AutoQuality.HighStep, step, "nothing above High");
        }

        [Test]
        public void TooSlowGoesDownAndNeverBelowTheFirstStep()
        {
            (int step, string why) = AutoQuality.Judge(AutoQuality.LowStep, 4, new FrameLook(50, 45, Hz60, 20));
            Assert.AreEqual(AutoQuality.LowStep - 1, step);
            StringAssert.Contains("45.0 ms", why);
            Assert.AreEqual(1, AutoQuality.Judge(2, 4, new FrameLook(33.4, 0, Hz60, 20)).step, "without graphics timing the late frames decide");
            Assert.AreEqual(0, AutoQuality.Judge(0, 4, new FrameLook(90, 80, Hz60, 20)).step);
            Assert.AreEqual(2, AutoQuality.Judge(2, 4, new FrameLook(33.4, 0, 1000.0 / 30, 20)).step, "a 30 limit (battery) is not slowness");
            Assert.AreEqual(2, AutoQuality.Judge(2, 4, new FrameLook(90, 80, Hz60, AutoQuality.MinFrames - 1)).step, "too few frames say nothing");
        }

        [Test]
        public void ABusyProcessorLowersTheLevelButNotThePixels()
        {
            var busy = new FrameLook(50, 8, Hz60, 20);
            Assert.AreEqual(AutoQuality.MediumStep, AutoQuality.Judge(AutoQuality.HighStep, 4, busy).step);
            Assert.AreEqual(AutoQuality.LowStep, AutoQuality.Judge(AutoQuality.LowStep, 4, busy).step);
        }

        /// <summary>Hysteresis: a machine right between two steps settles after one change and stays there.</summary>
        [Test]
        public void ItSettlesAndNeverSwings()
        {
            foreach (double lowMs in new[] { 3.0, 5.5, 6.7, 9.0, 15.0, 22.0, 24.0, 40.0, 70.0 })
            {
                AutoMemory a = AutoMemory.Fresh(Pc("Intel(R) UHD Graphics 620"));
                var cost = new[] { 0.5, 0.7, 1.0, 1.7, 2.6 };   // the real machine: each step's cost against Low
                int turns = 0, last = 0;
                for (int i = 0; i < 40; i++)
                {
                    double gpu = lowMs * cost[a.Step] * (i % 2 == 0 ? 1.15 : 0.85);   // noisy by 15 % each way
                    int before = a.Step;
                    (int s, string why) = AutoQuality.Judge(a.Step, a.Ceiling, new FrameLook(System.Math.Max(Hz60, gpu), gpu, Hz60, 40));
                    a.Move(s, why);
                    int way = a.Step.CompareTo(before);
                    if (way != 0 && last != 0 && way != last) turns++;
                    if (way != 0) last = way;
                    if (i > 8) Assert.AreEqual(before, a.Step, lowMs + " ms: still moving after eight looks");
                }
                Assert.LessOrEqual(turns, 1, lowMs + " ms: up and down again at most once");
            }
        }

        [Test]
        public void AStepFoundTooSlowIsClosedUntilAutomaticIsChosenAgain()
        {
            AutoMemory a = AutoMemory.Fresh(Pc("Intel(R) UHD Graphics 620"));
            a.Checked = true;
            Assert.IsTrue(a.Move(3, "room"));
            Assert.IsFalse(a.Checked, "a better step must prove itself");
            Assert.IsTrue(a.Move(2, "slow"));
            Assert.AreEqual(2, a.Ceiling);
            Assert.AreEqual(2, AutoQuality.Judge(a.Step, a.Ceiling, new FrameLook(16.7, 2, Hz60, 40)).step, "room, but the next step is closed");
            Assert.IsFalse(a.Move(3, "room"), "even when asked");
            a.Forget();
            Assert.AreEqual(3, AutoQuality.Judge(a.Step, a.Ceiling, new FrameLook(16.7, 2, Hz60, 40)).step);
            Assert.AreEqual(2, a.Step, "forgetting changes nothing by itself");
        }

        static Dictionary<string, string> Lines(string text)
        {
            var d = new Dictionary<string, string>();
            foreach (string l in text.Split('\n')) if (l.IndexOf('=') > 0) d[l.Substring(0, l.IndexOf('='))] = l.Substring(l.IndexOf('=') + 1);
            return d;
        }

        [Test]
        public void ItIsRememberedOnThisMachineOnly()
        {
            MachineFacts m = Pc("Intel(R) UHD Graphics 620", 1024, 8000);
            AutoMemory a = AutoMemory.Fresh(m);
            a.Move(1, "slow match");
            a.Checked = true;
            Assert.IsTrue(AutoMemory.TryRead(Lines(a.Write()), m, out AutoMemory b));
            Assert.AreEqual((1, 1, true, "slow match"), (b.Step, b.Ceiling, b.Checked, b.Reason));
            Assert.IsFalse(AutoMemory.TryRead(Lines(a.Write()), Pc("NVIDIA GeForce RTX 3060", 12288, 8000), out _), "another graphics chip starts afresh");
            Assert.IsFalse(AutoMemory.TryRead(Lines(a.Write()), Pc("Intel(R) UHD Graphics 620", 1024, 16000), out _), "so does more memory");
            Assert.IsFalse(AutoMemory.TryRead(Lines("level=2\nrender_scale=0.75"), m, out _), "an old file");
            Assert.IsTrue(AutoMemory.TryRead(Lines(a.Write().Replace("step=1", "step=99")), m, out b));
            Assert.AreEqual(1, b.Step, "nonsense is brought back into range");
        }

        [Test]
        public void TheSettingGoesRoundFromAutomaticAndSaysSoPlainly()
        {
            Assert.AreEqual("Automatic (Medium)", AutoQuality.ChoiceText(-1, 2, Names));
            Assert.AreEqual("High", AutoQuality.ChoiceText(3, 2, Names));
            int count = AutoQuality.ChoiceCount(Names.Length, true), c = -1;
            Assert.AreEqual(4, count, "the demo leaves out the two that look like High");
            var seen = new List<int>();
            for (int i = 0; i < 5; i++) { seen.Add(c); c = AutoQuality.NextChoice(c, 1, count); }
            CollectionAssert.AreEqual(new[] { -1, 0, 1, 2, 3 }, seen);
            Assert.AreEqual(-1, c);
            Assert.AreEqual(3, AutoQuality.NextChoice(-1, -1, count));
            Assert.AreEqual(-1, AutoQuality.NextChoice(5, 1, count), "an old choice the list no longer has");
        }

        [Test]
        public void TheSamplerIgnoresTheFirstFramesAndOneHitch()
        {
            var s = new FrameSampler();
            for (int i = 0; i < FrameSampler.Skip; i++) s.Add(400, 300);
            for (int i = 0; i < 20; i++) s.Add(i == 7 ? 200 : 16.7, i == 7 ? 90 : 6);
            FrameLook l = s.Look(Hz60);
            Assert.AreEqual((20, 16.7, 6.0), (l.Frames, l.FrameMs, l.GpuMs));
            s.Reset();
            for (int i = 0; i < 20; i++) s.Add(16.7, i < 5 ? 6 : 0);
            Assert.AreEqual(0, s.Look(Hz60).GpuMs, "graphics times on a few frames only are not trusted");
        }

        static int Play(SlowWatch w, double ms, double seconds, bool pixels = true)
        {
            int softer = 0;
            for (double t = 0; t < seconds; t += ms / 1000.0) if (w.Feed(ms, pixels)) softer++;
            return softer;
        }

        [Test]
        public void AGoodMatchIsLeftAloneAndHitchesDoNotCount()
        {
            var w = new SlowWatch();
            for (int i = 0; i < 60 * 300; i++) Assert.IsFalse(w.Feed(i % 600 == 0 ? 900 : i % 30 == 0 ? 50 : 16.7, true));
            Assert.IsFalse(w.MatchWasSlow);
            w.NewMatch();
            Assert.AreEqual(0, Play(w, 33.4, 120), "a steady 30 a second passes");
            Assert.IsFalse(w.MatchWasSlow);
        }

        [Test]
        public void ASlowMatchGetsSofterTwiceAtMostAndLowersTheNext()
        {
            var w = new SlowWatch();
            Assert.AreEqual(0, Play(w, 50, 6), "one slow window is not enough");
            Assert.AreEqual(1, Play(w, 50, 6));
            Assert.AreEqual(SlowWatch.MaxSofter - 1, Play(w, 50, 300));
            Assert.IsTrue(w.MatchWasSlow);
            w.NewMatch();
            Assert.IsFalse(w.MatchWasSlow);
            Assert.AreEqual(0, Play(w, 50, 60, false), "a busy processor: fewer pixels would only look worse");
            Assert.IsTrue(w.MatchWasSlow);
        }

        [Test]
        public void SlowAndGoodInTurnsNeverTouchesThePictureInTheMatch()
        {
            var w = new SlowWatch();
            int softer = 0;
            for (int i = 0; i < 20; i++) softer += Play(w, 50, 5.01) + Play(w, 16.7, 5.01);
            Assert.AreEqual(0, softer);
            Assert.IsTrue(w.MatchWasSlow, "but the next match starts lower");
        }

        [Test]
        public void TheWindowStartsAgainWhenFramesStopCounting()
        {
            // a1-quality-menu: slow frames before a pause, a menu or the next match never add to a later decision
            var w = new SlowWatch();
            Assert.AreEqual(0, Play(w, 50, 6), "one slow window");
            w.Rest();
            Assert.AreEqual(0, Play(w, 50, 6), "after a stretch that did not count: one slow window again, not two in a row");
            var plain = new SlowWatch();
            Assert.AreEqual(0, Play(plain, 50, 6));
            Assert.AreEqual(1, Play(plain, 50, 6), "the same frames without the stretch between: two in a row");
        }

        [Test]
        public void AProfileTheOldBuildLoweredStartsAtTheFirstGuessAgain()
        {
            // a1-quality-menu: the Air, Medium by its first guess, was saved at Low (ceiling Low, checked) after frames behind the menu
            MachineFacts m = Pc("Apple M1", 5461, 8192);
            (int guess, string why) = AutoQuality.FirstGuess(m);
            Assert.AreEqual(AutoQuality.MediumStep, guess);
            Assert.IsTrue(AutoMemory.TryRead(Lines(OldLowFile), m, out AutoMemory a));
            Assert.IsFalse(a.Marked, "the old build wrote no mark");
            Assert.IsTrue(QualityCheck.OldBuildMistake(a, guess), "unmarked and under the guess");
            AutoMemory b = QualityCheck.ReadBack(a, guess, why);
            Assert.AreEqual((guess, guess, false, why, true), (b.Step, b.Ceiling, b.Checked, b.Reason, b.Marked));
        }

        const string OldLowFile = "step=2\nceiling=2\nchecked=1\nreason=too slow: the picture takes 33.5 ms\ngpu=Apple M1\nram_mb=8192\n";

        [Test]
        public void AnOldFileIsForgottenOnlyOnce()
        {
            MachineFacts m = Pc("Apple M1", 5461, 8192);
            (int guess, string why) = AutoQuality.FirstGuess(m);
            Assert.IsTrue(AutoMemory.TryRead(Lines(OldLowFile), m, out AutoMemory a));
            AutoMemory start1 = QualityCheck.ReadBack(a, guess, why);
            Assert.IsTrue(AutoMemory.TryRead(Lines(start1.Write()), m, out AutoMemory again), "rewritten with the mark");
            Assert.IsTrue(again.Marked);
            Assert.AreEqual(guess, again.Step);
            Assert.IsTrue(again.Move(AutoQuality.LowStep, "slow match"), "then a running match lowers it");
            Assert.IsTrue(AutoMemory.TryRead(Lines(again.Write()), m, out AutoMemory start2));
            Assert.IsFalse(QualityCheck.OldBuildMistake(start2, guess), "never forgotten a second time");
            Assert.AreEqual(AutoQuality.LowStep, QualityCheck.ReadBack(start2, guess, why).Step, "the next start keeps it");
        }
    }
}
