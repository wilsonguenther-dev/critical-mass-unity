using System;
using CriticalMass.Net;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>What RESTART promises: a restarted sandbox match is a new world with nothing left over from the one before,
    /// whatever was pressed on the panel, and only the class carries over.</summary>
    public sealed class MenusTests
    {
        const int Seed = 90125;

        /// <summary>One of every button there is, twice over, so a lane that adds a kind is covered without editing this.</summary>
        static void PressEverything(World w)
        {
            foreach (DemoCommandKind kind in (DemoCommandKind[])Enum.GetValues(typeof(DemoCommandKind)))
            {
                if (kind == DemoCommandKind.None) continue;
                DemoHooks.Queue(w, new DemoCommand(kind, 7, ClassId.Miner, 0, 3, 3));
                DemoKit.Run(w, 2);
            }
        }

        [Test]
        public void ARestartedMatchStartsAtTickZeroWithThePanelBackToDefault()
        {
            World first = DemoKit.Sandbox(Seed);
            string fresh = StateHash.Of(first).ToString();
            Assert.AreEqual(0, first.Tick);
            PressEverything(first);
            DemoKit.Run(first, 300);
            Assert.AreNotEqual(fresh, StateHash.Of(first).ToString(), "the first match must have moved on");

            World again = DemoKit.Sandbox(Seed);
            Assert.AreEqual(0, again.Tick);
            Assert.AreEqual(0.0, again.Match.Time);
            Assert.AreEqual(0, again.Demo.QueueCount, "no press waits from the match before");
            Assert.AreEqual(fresh, StateHash.Of(again).ToString(), "everything on the panel is back to how it started");
        }

        [Test]
        public void APressStillWaitingWhenRestartIsClickedNeverReachesTheNewMatch()
        {
            World first = DemoKit.Sandbox(Seed);
            Assert.IsTrue(DemoHooks.Queue(first, new DemoCommand(DemoCommandKind.HatchNow)));
            World again = DemoKit.Sandbox(Seed);
            DemoKit.Run(again, 5);
            Assert.IsFalse(again.Match.Hatched);
            Assert.IsTrue(first.Demo.QueueCount == 1 && !first.Match.Hatched);
        }

        [Test]
        public void TheClassCarriesOverForAllSix()
        {
            foreach (ClassId cls in ClassIds.All)
            {
                World w = DemoKit.Sandbox(Seed, cls);
                Assert.AreEqual(cls, w.Actors[0].Cls);
                Assert.IsTrue(DemoHooks.On(w));
            }
        }

        [Test]
        public void TwentyRestartsInARowAllStartTheSame()
        {
            string fresh = null;
            for (int i = 0; i < 20; i++)
            {
                World w = DemoKit.Sandbox(Seed, ClassId.Farmer);
                string h = StateHash.Of(w).ToString();
                fresh = fresh ?? h;
                Assert.AreEqual(fresh, h, "restart " + i);
                DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.HatchNow));
                DemoKit.Run(w, 30);
            }
        }
    }
}
