using System;
using CriticalMass.Runtime.Game;
using CriticalMass.Sim;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>-demoTour hides its window like every capture flag, and nothing else turns it on.</summary>
    public sealed class DemoTourTests
    {
        [Test]
        public void TheTourFlagIsAnAutomationFlagInAnyCase()
        {
            CollectionAssert.Contains(AutomationWindow.AutomationFlags, DemoTour.Flag);
            Assert.AreEqual(DemoTour.Flag, DemoTour.Flag.ToLowerInvariant(), "flags are matched lower case");
            foreach (string typed in new[] { "-demoTour", "-demotour", "-DEMOTOUR" })
            {
                Assert.IsTrue(AutoplayArgs.HasAutomationFlag(new[] { "Game", typed }, DemoTour.Flag), typed);
                Assert.IsTrue(AutomationWindow.ShouldHide(new[] { "Game", typed }), typed + " stays hidden and muted");
            }
        }

        [Test]
        public void ThePoseDoctorFlagHidesItsWindowToo()
        {
            CollectionAssert.Contains(AutomationWindow.AutomationFlags, DemoTour.DoctorFlag);
            Assert.IsTrue(AutoplayArgs.HasAutomationFlag(new[] { "Game", "-poseDoctor" }, DemoTour.DoctorFlag));
            Assert.IsFalse(AutoplayArgs.HasAutomationFlag(new[] { "Game", "-demoTour" }, DemoTour.DoctorFlag), "the tour alone is not the doctor's run");
        }

        /// <summary>The built game's frozen Miner: the swing wrote bones (the jump into its last moment, and the measuring), and the
        /// clip's time stood still up to the hit. The doctor called that "moves" once.</summary>
        [Test]
        public void ThePoseDoctorCallsASwingWhoseClipStandsStillFrozen()
        {
            string Judge(double ran, double toHit, bool hit = true) =>
                CriticalMass.Runtime.View.Art.PoseDoctor.Judge(97, 60, 40f, true, hit, ran, toHit);
            StringAssert.StartsWith("FROZEN", Judge(0, 0));
            StringAssert.StartsWith("FROZEN", Judge(0.58, 0), "the Builder's: held to the hit, let go after it");
            Assert.AreEqual("moves", Judge(0.6, 0.35));
            Assert.AreEqual("NO HIT SEEN", Judge(0.6, 0, false));
            StringAssert.StartsWith("FROZEN", CriticalMass.Runtime.View.Art.PoseDoctor.Judge(30, 30, 9f, false, false, 0, 0), "a standing body whose clip stands still");
            Assert.AreEqual("moves", CriticalMass.Runtime.View.Art.PoseDoctor.Judge(30, 30, 9f, false, false, 1, 0));
        }

        [Test]
        public void TheTourSizeIsReadOrRefused()
        {
            Assert.IsTrue(DemoTour.ParseSize("1280x720", out int w, out int h));
            Assert.AreEqual((1280, 720), (w, h));
            Assert.IsTrue(DemoTour.ParseSize("1920X1080", out w, out h));
            Assert.AreEqual((1920, 1080), (w, h));
            foreach (string bad in new[] { null, "", "1280", "1280x", "x720", "-1280x720", "1280x720x2", "12x7", "wide" })
                Assert.IsFalse(DemoTour.ParseSize(bad, out _, out _), bad ?? "nothing");
        }

        [Test]
        public void TheWholeMatchNamesEveryMomentOnce()
        {
            CollectionAssert.AllItemsAreUnique(DemoTour.Moments);
            Assert.AreEqual("play-again", DemoTour.Moments[DemoTour.Moments.Length - 1]);
            Assert.AreEqual(DemoTour.WholeFlag, DemoTour.WholeFlag.ToLowerInvariant(), "flags are matched lower case");
            Assert.IsTrue(AutomationWindow.ShouldHide(new[] { "Game", "-demoTour", "-wholeMatch", "-soundVolume", "1" }), "it stays hidden with its sound on");
        }

        [Test]
        public void ASoundFileSaysItsOwnLength()
        {
            byte[] h = DemoTour.WavHeader(48000, 2, 192000);   // one second of 16-bit stereo
            Assert.AreEqual(44, h.Length);
            Assert.AreEqual("RIFF", System.Text.Encoding.ASCII.GetString(h, 0, 4));
            Assert.AreEqual("WAVEfmt ", System.Text.Encoding.ASCII.GetString(h, 8, 8));
            Assert.AreEqual(192036, System.BitConverter.ToInt32(h, 4));
            Assert.AreEqual(48000, System.BitConverter.ToInt32(h, 24));
            Assert.AreEqual(192000, System.BitConverter.ToInt32(h, 28), "bytes a second");
            Assert.AreEqual(192000, System.BitConverter.ToInt32(h, 40));
        }

        [Test]
        public void ThePlantedFreezeCanWaitUntilTheMatchIsRunning()
        {
            AutoplayArgs.Options o = AutoplayArgs.Parse(new[] { "-autoplay", "-debugHangSeconds", "1", "-debugHangAfter", "25" });
            Assert.AreEqual(1.0, o.DebugHangSeconds);
            Assert.AreEqual(25.0, o.DebugHangAfter);
            Assert.AreEqual(0.0, AutoplayArgs.Parse(new[] { "-debugHangSeconds", "1" }).DebugHangAfter, "3 seconds, as before");
        }

        [Test]
        public void TheRouteWalksFromTheBaseToTheEggAndPicksItsPlaces()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            World w = World.CreateWorld(new WorldOptions { Seed = 1, TeamSize = DemoRules.TeamSize(cfg), HumanTeam = TeamId.Azure, HumanClass = ClassId.Warrior, Config = cfg });
            int tick = w.Tick;
            int k = TourRoute.Pillar(w, 0);
            Assert.GreaterOrEqual(k, 0, "a pillar stands");
            Assert.IsNotEmpty(TourRoute.PillarStand(w, k, Topple.Ramp));
            Assert.IsNotEmpty(TourRoute.PillarStand(w, k, Topple.Block));
            Assert.IsTrue(TourRoute.BridgeSquare(w, 0, out _, out _), "a bridge he may dig");
            var route = new TourRoute();
            route.Start(w, 0, TourRoute.Around(w, w.Map.Shrine.X, w.Map.Shrine.Z, 1.9, 2.7));
            Assert.IsTrue(route.Possible);
            Assert.IsFalse(route.Step(w, 0, out double dx, out double dz, out _));
            Assert.Greater(dx * dx + dz * dz, 0.0);
            route.Start(w, 0, new System.Collections.Generic.List<Sim.Grid.PointXZ>());
            Assert.IsFalse(route.Possible, "nowhere to go");
            Assert.AreEqual(tick, w.Tick, "it only reads");
        }

        /// <summary>The film's kaiju: fed for a side he hatches for it, and set back on his way he walks on for the whole film.</summary>
        [Test]
        public void TheFedKaijuWalksForItsSideWheneverTheFilmWantsIt([Values(TeamId.Azure, TeamId.Crimson)] TeamId side, [Values(0, 50)] int corruption)
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            World w = World.CreateWorld(new WorldOptions { Seed = 1, TeamSize = DemoRules.TeamSize(cfg), HumanTeam = TeamId.Azure, HumanClass = ClassId.Miner, Config = cfg });
            void Run(double seconds) { for (int i = 0; i < seconds * cfg.SimHz; i++) SimStep.Step(w); }
            Run(1);
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.ClearOtherBots));
            DemoTour.Feed(w, side);
            Run(0.2);
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.SetCorruption, corruption));
            Run(1.3);
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.HatchNow));
            Run(0.1);
            Assert.AreEqual(side == TeamId.Azure ? KaijuState.Azure : KaijuState.Crimson, w.Kaiju.State);
            Assert.AreEqual(corruption, DemoHooks.CorruptionNumber(w));
            var way = new System.Collections.Generic.List<Sim.Grid.PointXZ>();
            for (int i = 0; i < 80; i++) { way.Add(new Sim.Grid.PointXZ(w.Kaiju.X, w.Kaiju.Z)); Run(0.1); }
            Run(10);   // awake at last
            double x = w.Kaiju.X, z = w.Kaiju.Z;
            Run(2);
            Assert.Less(Math.Abs(w.Kaiju.X - x) + Math.Abs(w.Kaiju.Z - z), 0.1, "by then he has arrived and stands");
            int from = DemoTour.ClearStretch(way, 18, (px, pz) => 0, out _);
            Assert.AreEqual(0, from, "his way is long enough");
            foreach (int start in new[] { 0, 8 })
            {
                DemoTour.SetBack(w, way[start].X, way[start].Z);
                Run(0.6);
                for (int second = 0; second < 5; second++)
                {
                    x = w.Kaiju.X;
                    z = w.Kaiju.Z;
                    Run(1);
                    Assert.Greater(Math.Sqrt((w.Kaiju.X - x) * (w.Kaiju.X - x) + (w.Kaiju.Z - z) * (w.Kaiju.Z - z)), 1.5, $"from {start}, second {second}");
                }
            }
        }

        [Test]
        public void TheFilmTakesTheClearPartOfHisWay()
        {
            var way = new System.Collections.Generic.List<Sim.Grid.PointXZ>();
            for (int i = 0; i <= 20; i++) way.Add(new Sim.Grid.PointXZ(0, i));
            Assert.AreEqual(4, DemoTour.ClearStretch(way, 10, (x, z) => z < 4 ? 2 : 0, out int worst), "past the pillars");
            Assert.AreEqual(0, worst);
            Assert.AreEqual(0, DemoTour.ClearStretch(way, 10, (x, z) => 1, out worst));
            Assert.AreEqual(1, worst);
            Assert.AreEqual(-1, DemoTour.ClearStretch(way, 30, (x, z) => 0, out _), "too short");
        }

        /// <summary>The Builder's film: on the open ground south of the base there is a spot for his wall, and the same spot takes the blocks.</summary>
        [Test]
        public void TheBuildersFilmFindsGroundForAWall()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            World w = World.CreateWorld(new WorldOptions { Seed = 1, TeamSize = DemoRules.TeamSize(cfg), HumanTeam = TeamId.Azure, HumanClass = ClassId.Builder, Config = cfg });
            w.X[0] = w.PrevX[0] = 13.2;
            w.Z[0] = w.PrevZ[0] = 42.5;
            Assert.IsTrue(TourRoute.WallSpot(w, 0, out double x, out double z));
            Assert.AreEqual(0, BuilderWalls.Refusal(w, 0, x, z));
            Assert.AreEqual(0, w.Walls.Built[0], "it only reads");
            Assert.AreEqual(BuilderWalls.Built, BuilderWalls.Build(w, 0, x, z));
        }

        [Test]
        public void NothingElseStartsTheTour()
        {
            Assert.IsFalse(AutoplayArgs.HasAutomationFlag(new[] { "Game" }, DemoTour.Flag));
            Assert.IsFalse(AutoplayArgs.HasAutomationFlag(new[] { "Game", "-sandbox", "-shots" }, DemoTour.Flag));
            AutoplayArgs.Options o = AutoplayArgs.Parse(new[] { "-demoTour" });
            Assert.IsFalse(o.Sandbox || o.Autoplay, "the tour presses PLAY itself");
        }
    }
}
