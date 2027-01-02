using System.Collections.Generic;
using CriticalMass.Net;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>The rule behind -bigBang (DemoConfig.BigBang). Off in every match until the owners say yes.</summary>
    public sealed class BigBangTests
    {
        static World Match(bool on, double edge = 0.7) => DemoKit.Sandbox(77, ClassId.Demolitions, c =>
        {
            c.Depth.Demo.Bots.Play(BotMix.Balanced);
            c.Depth.Dodge.TntChance = new double[] { 0, 0, 0 };
            c.Depth.Demo.BigBang.On = on;
            c.Depth.Demo.BigBang.EdgeShare = edge;
            if (edge < 0.5) c.Depth.Demo.BigBang.FuseTicks = 20;
        });

        /// <summary>A whole match with everybody's throws in it: with the switch off the rule's numbers change nothing.</summary>
        [Test]
        public void OffIsTheOldMatchBitForBit()
        {
            Assert.IsFalse(new DemoConfig().BigBang.On);
            Assert.IsFalse(DemoKit.Sandbox().Config.Depth.Demo.BigBang.On);
            World a = Match(false), b = Match(false, 0.1);
            Assert.AreEqual(ConfigHash.Of(a.Config), ConfigHash.Of(b.Config), "off: its numbers are in no fingerprint");
            InputFrame throws = DemoKit.Still();
            for (int t = 0; t < 200 * 30; t += 30)
            {
                throws.Terraform = t / 30 % 2 == 0;
                DemoKit.Run(a, 30, throws);
                DemoKit.Run(b, 30, throws);
                Assert.AreEqual(StateHash.Of(a), StateHash.Of(b), "second " + t / 30);
            }
            Assert.Greater(a.Demolitions.Stats.TntBlasts, 0, "TNT went off on the way");
            Assert.AreNotEqual(ConfigHash.Of(a.Config), ConfigHash.Of(Match(true).Config));
        }

        /// <summary>What a blast at the middle of the hill takes from an enemy who stays d units from it, or from the thrower herself.</summary>
        static double Takes(bool on, double d, bool plate = false, bool herself = false)
        {
            World w = Match(on);
            DemoKit.Run(w, 30);
            w.Demo.Roster.Frozen = true;   // nobody walks between two looks
            int foe = 1;
            while (w.Actors[foe].Team == w.Actors[0].Team || !w.Actors[foe].Alive || DemoHooks.Benched(w, foe)) foe++;
            int steps = foe + 1;   // who steps on the plate
            while (w.Actors[steps].Team == w.Actors[0].Team || !w.Actors[steps].Alive || DemoHooks.Benched(w, steps)) steps++;
            double x = System.Math.Floor(w.Map.Hill.X) + 0.5, z = System.Math.Floor(w.Map.Hill.Z) + 0.5;
            void Stay()
            {
                for (int i = 0; i < w.ActorCount; i++)
                {
                    w.X[i] = i == foe && !herself || i == 0 && herself ? x + d : i == 0 ? x - 4 : plate && i == steps ? x : x + 40;
                    w.Z[i] = z;
                    w.Actors[i].Hp = w.Actors[i].MaxHp;
                    w.Actors[i].SpawnProtect = 0;
                }
            }
            if (plate) { w.X[0] = x; w.Z[0] = z; w.X[foe] = x + 40; Assert.IsTrue(Demolitions.CanPlaceMine(w, 0, x, z), "a plate fits there"); Demolitions.PlaceMine(w, 0, x, z); }
            else
            {
                Stay();
                Assert.AreEqual(Demolitions.TntThrownCode, Demolitions.ThrowTnt(w, 0, x, z));
            }
            InputFrame still = DemoKit.Still();   // she stands where she is put, whenever it goes off
            int hurt = herself ? 0 : foe, head = w.EventHead;
            for (int t = 0; t < 120; t++)
            {
                Stay();
                DemoKit.Run(w, 1, still);
                for (; head < w.EventHead; head++)
                {
                    SimEvent e = w.Events[head % World.EventCapacity];
                    if (e.Type == SimEventType.Hit && e.A == hurt && e.Cause == DamageCause.Explosion) return e.Value;
                }
            }
            return 0;
        }

        [Test]
        public void TheEdgeOfATntHurtsNearlyAsMuchAsItsMiddle()
        {
            double middle = Takes(false, 0), edge = Takes(false, 2);
            Assert.Greater(middle, 30);
            Assert.AreEqual(0.35, edge / middle, 0.02, "off: as ever");
            Assert.AreEqual(middle, Takes(true, 0), 1e-9, "the middle is the same");
            Assert.AreEqual(0.7, Takes(true, 2) / middle, 0.02);
            Assert.AreEqual(0.85, Takes(true, 1) / middle, 0.02, "half way");
            Assert.AreEqual(0.7, Takes(true, 2.3) / middle, 0.02, "a body that touches the line");
            Assert.AreEqual(0, Takes(true, 2.6), "it reaches no further");
        }

        /// <summary>Both sides' TNT: 1.1 s from the hand to the blast, and 0.7 s of it on the ground with the red ring round it, however near she throws.</summary>
        [Test]
        public void TheFuseIsShorterForBothSidesAndTheRingStillWarnsForSevenTenths()
        {
            foreach (bool on in new[] { false, true })
            {
                World w = Match(on);
                DemoKit.Run(w, 30);
                int foe = 1;
                while (w.Actors[foe].Team == w.Actors[0].Team || !w.Actors[foe].Alive) foe++;
                w.Actors[foe].Cls = ClassId.Demolitions;
                foreach (int id in new[] { 0, foe })
                    foreach (double far in new[] { 2.0, 5.0 })
                    {
                        w.Demolitions.TntReadyTick[id] = 0;
                        int head = w.EventHead;
                        Assert.AreEqual(Demolitions.TntThrownCode, Demolitions.ThrowTnt(w, id, w.X[id] + far, w.Z[id]));
                        int slot = -1;
                        for (; head < w.EventHead; head++)
                        {
                            SimEvent e = w.Events[head % World.EventCapacity];
                            if (e.Type == SimEventType.TntThrown) slot = e.B;
                        }
                        Bomb b = w.Demolitions.Bombs[slot];
                        Assert.AreEqual(on ? 1.1 : 1.5, (b.BlastTick - b.ThrownTick) / w.Config.SimHz, 1e-9, "from the hand to the blast");
                        Assert.GreaterOrEqual((b.BlastTick - b.LandTick) / w.Config.SimHz, 0.7 - 1e-9, "the red ring on the ground");
                    }
            }
        }

        [Test]
        public void HerPlateAndWhatSheDoesToHerselfAreAsEver()
        {
            double plate = Takes(false, 0.9, plate: true), own = Takes(false, 1.5, herself: true);
            Assert.Greater(plate, 0);
            Assert.AreEqual(plate, Takes(true, 0.9, plate: true), 1e-9);
            Assert.Greater(own, 0);
            Assert.AreEqual(own, Takes(true, 1.5, herself: true), 1e-9);
        }
    }
}
