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

        [Test]
        public void TheProofFlagIsAnAutomationFlagOfItsOwn()
        {
            CollectionAssert.Contains(AutomationWindow.AutomationFlags, DemoTour.ProofFlag);
            Assert.IsTrue(AutoplayArgs.HasAutomationFlag(new[] { "Game", "-proofTour" }, DemoTour.ProofFlag));
            Assert.IsFalse(AutoplayArgs.HasAutomationFlag(new[] { "Game", "-demoTour" }, DemoTour.ProofFlag), "the tour alone is not the proof");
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
        public void ThePartsAreReadInTheirOwnOrderOrRefused()
        {
            Assert.IsTrue(DemoTour.ParseParts("dig,loads,MENUS", out System.Collections.Generic.List<string> parts));
            CollectionAssert.AreEqual(new[] { "menus", "loads", "dig" }, parts);
            Assert.IsTrue(DemoTour.ParseParts(string.Join(",", DemoTour.PartNames), out parts));
            CollectionAssert.AreEqual(DemoTour.PartNames, parts);
            foreach (string bad in new[] { null, "", ",", "digs", "dig,-quality" }) Assert.IsFalse(DemoTour.ParseParts(bad, out _), bad ?? "nothing");
            CollectionAssert.AreEqual(new[] { 1, 10, 25, 50, 100, 200 }, DemoTour.LoadsShown);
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

        static World Match(ClassId cls)
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            return World.CreateWorld(new WorldOptions { Seed = 1, TeamSize = DemoRules.TeamSize(cfg), HumanTeam = TeamId.Azure, HumanClass = cls, Config = cfg });
        }

        static void Put(World w, int id, double x, double z)
        {
            w.X[id] = w.PrevX[id] = x;
            w.Z[id] = w.PrevZ[id] = z;
        }

        /// <summary>The Builder's film in the rules: at every place it may choose, two walls in a row and three levels go up, and one more is
        /// refused (the preview that says no).</summary>
        [Test]
        public void TheBuildersFilmHasGroundForItsWalls([Values(-1, 1)] int side)
        {
            World w = Match(ClassId.Builder);
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.ClearOtherBots));
            for (int i = 0; i < 30; i++) SimStep.Step(w);
            var places = new System.Collections.Generic.List<TourRoute.WallPlace>(TourRoute.WallPlaces(w, 0, side));
            Assert.Greater(places.Count, 20, "enough to choose from");
            TourRoute.WallPlace p = places.Find(q => TourRoute.KeepsWays(w, q));
            Assert.AreEqual(side, p.Side, "one that leaves both teams their way");
            void Build(int k, int want)
            {
                Put(w, 0, p.StandX, p.StandZ(k));
                for (int i = 0; i < 40; i++) SimStep.Step(w);
                Assert.AreEqual(want, BuilderWalls.Refusal(w, 0, p.WallX, p.WallZ(k)), $"wall {k}, {w.Walls.Built[0]} built");
                if (want == 0) Assert.AreEqual(BuilderWalls.Built, BuilderWalls.Build(w, 0, p.WallX, p.WallZ(k)));
            }
            Build(0, 0);
            Build(1, 0);
            for (int z = p.Cz - 1; z <= p.Cz + 4; z++) Assert.AreEqual(Cell.LowWall, w.Map.Cells[z * w.Map.Width + p.Cx], "six squares in a row");
            Build(0, 0);
            Build(0, 0);
            Assert.AreEqual(3, w.Map.Lift[p.Cz * w.Map.Width + p.Cx]);
            Build(0, TerrainHeight.RefusedTooHigh);
        }

        /// <summary>And the other team's: with the bots frozen he stays where the film puts him, and his wall goes up red.</summary>
        [Test]
        public void TheFilmsRedBuilderBuildsWhereHeIsPut()
        {
            World w = Match(ClassId.Builder);
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.ClearOtherBots));
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.SpawnEnemy, DemoHooks.StandStill, ClassId.Builder));
            for (int i = 0; i < 60; i++) SimStep.Step(w);
            int red = DemoHooks.EnemySlot(w, ClassId.Builder);
            Assert.IsTrue(red >= 0 && w.Actors[red].Alive, "he is in");
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.FreezeBots, 1));
            for (int i = 0; i < 3; i++) SimStep.Step(w);
            var places = new System.Collections.Generic.List<TourRoute.WallPlace>(TourRoute.WallPlaces(w, 0, 1));
            TourRoute.WallPlace p = places.Find(q => TourRoute.KeepsWays(w, q));
            Put(w, red, p.StandX, p.StandZ(0));
            Put(w, 0, p.StandX, p.StandZ(1) + 1);
            for (int i = 0; i < 20; i++) SimStep.Step(w);
            Assert.AreEqual(p.StandX, w.X[red], 0.05);
            Assert.AreEqual(p.StandZ(0), w.Z[red], 0.05);
            Assert.AreEqual(BuilderWalls.Built, BuilderWalls.Build(w, red, p.WallX, p.WallZ(0)));
            int n = 0;
            for (int s = 0; s < w.Barricades.Length; s++) if (BuilderWalls.SlotKind(w, s) == BuilderWalls.KindShort && w.Barricades[s].Team == TeamId.Crimson) n++;
            Assert.AreEqual(3, n);
        }

        /// <summary>The film of a win is sure of it: the match's bots away and the player on the hill, to the whistle.</summary>
        [Test]
        public void AloneOnTheHillHeWinsTheMatch([Values(1, 5, 9)] int seed)
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            World w = World.CreateWorld(new WorldOptions { Seed = seed, TeamSize = DemoRules.TeamSize(cfg), HumanTeam = TeamId.Azure, HumanClass = ClassId.Warrior, Config = cfg });
            for (int i = 0; i < 90; i++) SimStep.Step(w);
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.ClearOtherBots));
            for (int i = 0; i < 60 * cfg.SimHz; i++) SimStep.Step(w);   // the walk there
            for (int i = 0; i < cfg.MatchSeconds * cfg.SimHz && w.Match.Phase != MatchPhase.Ended; i++)
            {
                double dx = w.X[0] - w.Map.Hill.X, dz = w.Z[0] - w.Map.Hill.Z;
                if (w.Actors[0].Alive && dx * dx + dz * dz > w.Map.Hill.R * w.Map.Hill.R * 0.5) Put(w, 0, w.Map.Hill.X + 1, w.Map.Hill.Z);
                SimStep.Step(w);
            }
            Assert.AreEqual(MatchPhase.Ended, w.Match.Phase, "clearing the bots does not make it free play");
            Assert.AreEqual(MatchResult.Azure, w.Match.Winner);
            Assert.Less(w.Match.HillSeconds.Crimson, 5.0);
            Assert.Greater(w.Match.HillSeconds.Azure, 200.0);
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
