using System.Linq;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The throw button's timing, the panel's biomass row, and the sizes a load and a pile are drawn at. The rules of
    /// the throw itself are tested without Unity in Sim.Tests/Demo/BiomassTests.</summary>
    public sealed class BiomassThrowTests
    {
        const double Before = ThrowGesture.HoldSeconds - 0.01, After = ThrowGesture.HoldSeconds + 0.01;

        [Test]
        public void ATapThrowsAFewAndAHoldThrowsAll()
        {
            var g = new ThrowGesture();
            g.Press(10);
            Assert.IsFalse(g.All(10 + Before));
            Assert.IsTrue(g.Release(10 + Before, out bool all));
            Assert.IsFalse(all);
            g.Press(20);
            Assert.IsTrue(g.All(20 + After), "the arc shows everything before the button is let go");
            Assert.IsTrue(g.Release(20 + After, out all));
            Assert.IsTrue(all);
            g.Press(30);
            Assert.IsTrue(g.Release(30, out all), "pressed and let go inside one frame is still a tap");
            Assert.IsFalse(all);
        }

        [Test]
        public void OnePressIsOneThrowAndACancelledPressIsNone()
        {
            var g = new ThrowGesture();
            Assert.IsFalse(g.Release(1, out _), "a release with no press");
            g.Press(2);
            Assert.IsTrue(g.Release(2.1, out _));
            Assert.IsFalse(g.Release(2.2, out _), "the second release");
            g.Press(3);
            g.Cancel();
            Assert.IsFalse(g.All(9));
            Assert.IsFalse(g.Release(9, out _), "paused or knocked out while holding");
        }

        [Test]
        public void OutsideASandboxMatchTheTwoButtonsKeepTheirUsualJobs()
        {
            BiomassThrow.Clear();
            Assert.IsFalse(BiomassThrow.Takes(BiomassThrow.KeyPath));
            Assert.IsFalse(BiomassThrow.Takes(BiomassThrow.PadPath));
        }

        /// <summary>The last match's mode outlives the match; the page must not.</summary>
        [Test]
        public void AfterTheMatchThePagesGiveXAndBBack()
        {
            const MatchMode sandbox = MatchMode.Sandbox;
            Assert.IsTrue(BiomassThrow.Claims(false, false, sandbox, FlowState.Match, true), "being loaded");
            Assert.IsTrue(BiomassThrow.Claims(false, true, sandbox, FlowState.Results, true), "the results page lies over it");
            foreach (FlowState s in new[] { FlowState.Title, FlowState.Menu, FlowState.Setup, FlowState.Off })
                Assert.IsFalse(BiomassThrow.Claims(false, false, sandbox, s, true), s.ToString());
            Assert.IsFalse(BiomassThrow.Claims(false, false, sandbox, FlowState.Match, false), "play has stopped in the Editor");
            Assert.IsFalse(BiomassThrow.Claims(false, false, MatchMode.Quick, FlowState.Match, true));
            Assert.IsTrue(BiomassThrow.Claims(true, false, MatchMode.Custom, FlowState.Menu, true), "the demo build plays nothing else");
        }

        [Test]
        public void ABiggerLoadIsNeverDrawnSmaller()
        {
            Assert.AreEqual(0, CarryProp.BundlesFor(0));
            for (int n = 1; n <= 3; n++) Assert.AreEqual(n, CarryProp.BundlesFor(n), "normal loads look as they always did");
            Assert.AreEqual(1f, CarryProp.BundleGrowth(3));
            for (int n = 1; n < 400; n++)
            {
                Assert.LessOrEqual(CarryProp.BundlesFor(n), CarryProp.BundlesFor(n + 1));
                Assert.LessOrEqual(CarryProp.BundleGrowth(n), CarryProp.BundleGrowth(n + 1));
                Assert.LessOrEqual(ThrownBiomassView.HeapSize(n), ThrownBiomassView.HeapSize(n + 1));
            }
            Assert.Less(CarryProp.BundlesFor(1), CarryProp.BundlesFor(6));
            Assert.Less(CarryProp.BundlesFor(6), CarryProp.BundlesFor(20));
            Assert.LessOrEqual(CarryProp.BundlesFor(100000), CarryProp.MaxStack);
        }

        [Test]
        public void ThePanelRowAddsTakesAwayAndEmpties()
        {
            DemoPanelRows.Build();
            var choice = PlayModes.ToChoice(MatchMode.Sandbox, MatchSetupChoice.Default, 5);
            World w = World.CreateWorld(MatchRequest.From(choice, 7).ToWorldOptions(GameConfig.CreateDefault()));
            var c = new DemoPanelContext { World = w };
            int me = c.Player;
            DemoPanelRow row = DemoPanelRows.All.Single(r => r.Id == "biomass.load");
            void Press(string label)
            {
                DemoPanelButton b = row.Buttons.Single(x => x.Label(c) == label);
                Assert.IsTrue(b.Enabled(c), label);
                b.Press(c);
                SimStep.Step(w);
            }

            Assert.AreEqual("Carrying: 0     Speed now: 100%", row.Text(c));
            Assert.IsFalse(row.Buttons.Single(x => x.Label(c) == "EMPTY").Enabled(c), "nothing to empty");
            Press("+10");
            Press("+1");
            Assert.AreEqual(11, DemoHooks.CarryLoad(w, me));
            Press("-1");
            Assert.AreEqual(10, DemoHooks.CarryLoad(w, me));
            StringAssert.Contains(CarryWeightHud.SpeedText(w, me), row.Text(c));
            Press("EMPTY");
            Assert.AreEqual(0, DemoHooks.CarryLoad(w, me));
        }

        [Test]
        public void TheSpeedShownIsWholePercentAndOnlyEverDrops()
        {
            var choice = PlayModes.ToChoice(MatchMode.Sandbox, MatchSetupChoice.Default, 5);
            World w = World.CreateWorld(MatchRequest.From(choice, 7).ToWorldOptions(GameConfig.CreateDefault()));
            Assert.AreEqual("100%", CarryWeightHud.SpeedText(w, 0));
            int last = 100;
            for (int n = 1; n <= 300; n++)
            {
                DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.SetBiomass, n, actor: 0));
                SimStep.Step(w);
                if (DemoHooks.CarryLoad(w, 0) != n) continue;   // knocked out on the way: nothing in the hands to compare
                string now = CarryWeightHud.SpeedText(w, 0);
                StringAssert.IsMatch("^[1-9][0-9]*%$", now, "load " + n + ": whole percent, no decimals, never 0%");
                int whole = int.Parse(now.TrimEnd('%'));
                Assert.LessOrEqual(whole, last, "one unit more never reads faster");
                Assert.LessOrEqual(System.Math.Abs(whole - 100 * DemoHooks.CarrySpeed(w, 0)), 1.0, "load " + n);
                last = whole;
            }
            Assert.Less(last, 20, "300 units is a crawl");
        }
    }
}
