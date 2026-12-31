using System;
using CriticalMass.Net;
using CriticalMass.Net.Replay;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>
    /// The demo switch: off it is invisible (config fingerprint, state fingerprint, commands), on it is deterministic, and a
    /// sandbox match has the rules the demo needs. The pinned fingerprints of the game itself live where they always did
    /// (SimVersionTests, BotDifficultyTests, CombatFeelTests, B15RulesTests, SimPhysicsSoakTests) and must not move.
    /// </summary>
    public sealed class DemoFoundationTests
    {
        [Test]
        public void OffIsInvisibleToTheConfigFingerprintWhateverTheKnobsSay()
        {
            GameConfig plain = GameConfig.CreateDefault();
            Assert.IsFalse(plain.Depth.Demo.On, "off by default");
            ulong h = ConfigHash.Of(plain);

            GameConfig noBlock = GameConfig.CreateDefault();
            noBlock.Depth.Demo = null;   // exactly the config from before the block existed
            Assert.AreEqual(h, ConfigHash.Of(noBlock), "the switched-off block adds nothing to the fingerprint");

            GameConfig knob = GameConfig.CreateDefault();
            knob.Depth.Demo.Roster.SpareSlotsPerTeam = 3;
            Assert.AreEqual(h, ConfigHash.Of(knob), "a knob behind a switch that is off is not a rule");

            GameConfig on = GameConfig.CreateDefault();
            on.Depth.Demo.On = true;
            ulong hOn = ConfigHash.Of(on);
            Assert.AreNotEqual(h, hOn, "switched on, two machines must agree about it");
            on.Depth.Demo.Roster.SpareSlotsPerTeam = 3;
            Assert.AreNotEqual(hOn, ConfigHash.Of(on), "and about every knob");
        }

        [Test]
        public void ANormalMatchHasNoDemoStateAndRefusesCommands()
        {
            World a = DemoKit.Normal(), b = DemoKit.Normal();
            Assert.IsNull(a.Demo);
            for (int i = 0; i < 300; i++)
            {
                Assert.IsFalse(DemoHooks.Queue(a, new DemoCommand(DemoCommandKind.HatchNow)), "refused");
                DemoKit.Run(a, 1);
                DemoKit.Run(b, 1);
            }
            Assert.AreEqual(StateHash.Of(b), StateHash.Of(a), "pressing demo buttons in a normal match changes nothing");
            Assert.IsFalse(a.Match.Hatched);
        }

        [Test]
        public void TheClassicRulesNeverGetDemoState()
        {
            GameConfig cfg = GameConfig.CreateBrowser5v5();
            cfg.Depth.Demo.On = true;
            Assert.IsNull(DemoState.Create(cfg));
        }

        [Test]
        public void CloningAConfigCopiesEveryLanesKnobs()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoConfig d = cfg.Depth.Demo, c = cfg.Depth.Clone().Demo;
            Assert.AreNotSame(d, c);
            Assert.AreNotSame(d.Roster, c.Roster);
            Assert.AreNotSame(d.Biomass, c.Biomass);
            Assert.AreNotSame(d.Juvenile, c.Juvenile);
            Assert.AreNotSame(d.Feel, c.Feel);
        }

        [Test]
        public void ACommandWaitsForTheNextTickAndThenActsOnce()
        {
            World w = DemoKit.Sandbox();
            DemoKit.Run(w, 30);
            ulong before = StateHash.Of(w);
            Assert.IsTrue(DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.HatchNow)));
            Assert.IsFalse(w.Match.Hatched, "a button never edits the world between ticks");
            Assert.AreNotEqual(before, StateHash.Of(w), "a waiting command is part of the match's state");
            DemoKit.Run(w, 1);
            Assert.IsTrue(w.Match.Hatched, "HATCH NOW hatches on the next tick");
            Assert.AreEqual(1, w.Demo.Applied);
            Assert.AreEqual(0, w.Demo.QueueCount);

            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.HatchNow));
            DemoKit.Run(w, 1);
            Assert.IsFalse(w.ForceHatch, "after the hatch the button does nothing");
        }

        [Test]
        public void SteppingTheSimDirectlyAlsoAppliesCommands()
        {
            World w = DemoKit.Sandbox();
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.HatchNow));
            SimStep.Step(w);
            Assert.AreEqual(1, w.Demo.Applied);
            Assert.IsTrue(w.Match.Hatched);
        }

        [Test]
        public void AFullQueueRefusesAndSaysSo()
        {
            World w = DemoKit.Sandbox();
            for (int i = 0; i < DemoState.QueueCapacity; i++) Assert.IsTrue(DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.RefillHealth)));
            Assert.IsFalse(DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.RefillHealth)));
            Assert.AreEqual(1, w.Demo.Dropped);
            DemoKit.Run(w, 1);
            Assert.AreEqual(DemoState.QueueCapacity, w.Demo.Applied);
            Assert.IsTrue(DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.RefillHealth)), "room again after the tick");
        }

        [Test]
        public void ARestartedWorldForgetsWaitingCommands()
        {
            World w = DemoKit.Sandbox();
            ulong fresh = StateHash.Of(DemoKit.Sandbox());
            Assert.AreEqual(fresh, StateHash.Of(w));
            DemoKit.Run(w, 10);
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.HatchNow));
            World.ResetWorld(w, w.Opts);
            Assert.AreEqual(0, w.Demo.QueueCount);
            Assert.AreEqual(0, w.Demo.Applied);
            Assert.AreEqual(DemoCommandKind.None, w.Demo.Queue[0].Kind);
        }

        /// <summary>One scripted presentation: every command kind once, spread over the match, plus the hatch.</summary>
        static ulong[] Presentation(int seed, int hatchAt)
        {
            World w = DemoKit.Sandbox(seed);
            var kinds = (DemoCommandKind[])Enum.GetValues(typeof(DemoCommandKind));
            var marks = new ulong[40];
            for (int m = 0; m < marks.Length; m++)
            {
                for (int t = 0; t < 45; t++)
                {
                    if (w.Tick == hatchAt) DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.HatchNow));
                    int k = w.Tick / 60;
                    if (w.Tick % 60 == 7 && k < kinds.Length && kinds[k] != DemoCommandKind.HatchNow)
                        DemoHooks.Queue(w, new DemoCommand(kinds[k], 5, (ClassId)(k % 6), 0, w.X[0] + 4, w.Z[0]));
                    DemoKit.Run(w, 1);
                }
                marks[m] = StateHash.Of(w);
            }
            return marks;
        }

        [Test]
        public void TheSameSeedAndCommandsGiveTheSameMatchTwice()
        {
            ulong[] a = Presentation(77, 600), b = Presentation(77, 600), later = Presentation(77, 660), other = Presentation(78, 600);
            CollectionAssert.AreEqual(a, b, "same seed, same commands: the same fingerprint at every mark");
            Assert.AreEqual(a[12], later[12], "identical up to the first different command");
            // Tick 630, between the two hatches. (By the end the script has frozen the match and emptied the field, so the two meet again.)
            Assert.AreNotEqual(a[13], later[13], "a command one moment later is a different match");
            Assert.AreNotEqual(a[a.Length - 1], other[other.Length - 1], "a different seed is a different match");
            Console.WriteLine($"[demo] presentation seed 77: final fingerprint 0x{a[a.Length - 1]:X16} twice");
        }

        [Test]
        public void TheSandboxRulesAreTheDemosSwitchTable()
        {
            World w = DemoKit.Sandbox();
            DepthConfig d = w.Config.Depth;
            Assert.IsNotNull(w.Demo);
            // off
            Assert.IsFalse(d.Hut.On); Assert.IsFalse(d.HutChoices.Enabled); Assert.IsFalse(d.Stations.Enabled);
            Assert.IsFalse(d.Pickups.Enabled); Assert.IsFalse(d.Sources.Enabled); Assert.IsFalse(d.Events.Enabled);
            Assert.IsFalse(d.Comeback.Enabled); Assert.IsFalse(d.KaijuTypes.On); Assert.IsFalse(d.Corruption.On);
            Assert.IsFalse(d.Pings.Enabled); Assert.IsFalse(d.CombatFeel.CancelEnabled); Assert.IsFalse(d.CombatFeel.CritEnabled);
            Assert.IsFalse(d.Mech.AfkAutopilot);
            Assert.AreEqual(1, d.Moves.Mask(), "every class move off but TNT on its own key (bit 0)");
            Assert.IsFalse(d.Classic, "the shortcut that would switch off everything the demo needs");
            // on
            Assert.IsTrue(d.CombatFeel.Enabled); Assert.IsTrue(d.PhysicsFeel.Enabled); Assert.IsTrue(d.Seat.On);
            Assert.IsTrue(d.BotBrain.Enabled); Assert.IsTrue(d.Roles.Enabled); Assert.IsTrue(d.TerrainHeight.Enabled); Assert.IsTrue(d.Dodge.On);
            // what those switches must add up to on the ground
            Assert.AreEqual(ClassId.Miner, Terraform.OwnerClass(w), "the Miner digs AND places: the reason the hut stays off");
            Assert.Greater(w.Topple.Hp.Length, 0, "there are pillars to knock down");
            foreach (byte hp in w.Topple.Hp) Assert.Greater(hp, 0, "every pillar stands at the start");
            Assert.AreEqual(GameConfig.CreateDefault().HatchSeconds, w.Config.HatchSeconds, "the egg still hatches on the clock");
            Assert.Greater(w.Config.MatchSeconds, w.Config.HatchSeconds);
            Assert.GreaterOrEqual(BuilderWalls.Wood(w, TeamId.Azure), 100, "walls do not run dry with gathering off");
        }

        [Test]
        public void ApplyingTheSandboxTouchesOnlyThatConfig()
        {
            ulong before = ConfigHash.Of(GameConfig.CreateDefault());
            DemoKit.Sandbox();
            Assert.AreEqual(before, ConfigHash.Of(GameConfig.CreateDefault()));
        }

        [Test]
        public void TheSandboxUndoesAPlayBuildsClassMoves()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            MovesConfig.PlayBuildAllOn(cfg.Depth.Moves);
            DemoRules.ApplySandbox(cfg);
            Assert.AreEqual(1, cfg.Depth.Moves.Mask());
        }

        [Test]
        public void APresenterWhoStopsToTalkKeepsTheirFighter()
        {
            World w = DemoKit.Sandbox();
            InputFrame still = DemoKit.Still();
            DemoKit.Run(w, 90 * 30, still);
            Assert.AreEqual(0, w.Mech.Takeovers, "90 s without a key: no bot took over");

            World normal = DemoKit.Normal();
            DemoKit.Run(normal, 90 * 30, still);
            Assert.Greater(normal.Mech.Takeovers, 0, "the check can fail: a normal match does take over");
        }

        [Test]
        public void ASandboxMatchIsNeverRecordedAsAReplay()
        {
            var rec = new ReplayRecorder();
            Assert.IsFalse(rec.Begin(DemoKit.Sandbox(), new ReplayHeader()));
            StringAssert.Contains("sandbox", rec.Refused);
            Assert.IsFalse(rec.Recording);
            Assert.IsTrue(rec.Begin(DemoKit.Normal(), new ReplayHeader()), "a normal match still is");
        }
    }
}
