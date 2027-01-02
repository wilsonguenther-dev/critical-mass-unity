using System;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>What a Miner can do is said at the first moment it is of use: the cracked wall when he comes by one, the hole at a bridge, the block when he has one.</summary>
    [TestFixture]
    public class MinerMomentsTests
    {
        World _w;

        [SetUp] public void New() => _w = DemoKit.Sandbox(4242, ClassId.Miner);

        void StandAt(double x, double z) { _w.X[0] = _w.PrevX[0] = x; _w.Z[0] = _w.PrevZ[0] = z; }

        GuideStep Look(GuidedMatch g, double time, bool open = true)
        {
            _w.Tick++;
            _w.Match.Time = time;
            g.Tick(_w, 0, open);
            return g.Step;
        }

        [Test]
        public void TheCrackedWallIsNamedWhenHeComesByTheFirstOne()
        {
            int wall = -1;
            for (int i = 0; i < _w.Map.Cells.Length && wall < 0; i++) if (DemoAsks.HillWall(_w, i)) wall = i;
            Assert.GreaterOrEqual(wall, 0);
            double wx = wall % _w.Map.Width + 0.5, wz = wall / _w.Map.Width + 0.5, hx = _w.Map.Hill.X, hz = _w.Map.Hill.Z, d = Math.Sqrt((wx - hx) * (wx - hx) + (wz - hz) * (wz - hz));
            void Near() => StandAt(wx + (wx - hx) / d * 3, wz + (wz - hz) / d * 3);
            void Far() => StandAt(_w.Map.Pads[0].X, _w.Map.Pads[0].Z);

            var g = new GuidedMatch();
            g.Begin(_w, null, false);
            Near();
            Assert.AreEqual(GuideStep.Follow, Look(g, 10), "first there is one thing to do");
            Far();
            Assert.AreEqual(GuideStep.Follow, Look(g, GuidedMatch.OneThingFor + 1));
            Near();
            Assert.AreEqual(GuideStep.Follow, Look(g, GuidedMatch.OneThingFor + 1.1, false), "he has broken one");
            Assert.AreEqual(GuideStep.None, Look(g, GuidedMatch.OneThingFor + 1.2), "the line is the goal of his class");
            double t = GuidedMatch.OneThingFor + 1.2, until = t;
            while (t < 60) if (Look(g, t += 0.1) == GuideStep.None) until = t;
            Assert.AreEqual(GuidedMatch.WallFor, until - GuidedMatch.OneThingFor - 1.2, 0.3, "long enough to read, and not for ever");
        }

        /// <summary>At a bridge, with the aim on a square of it that could go.</summary>
        void AtABridge()
        {
            for (int i = 0; i < _w.ActorCount; i++) if (i != 0) _w.Actors[i].Alive = false;
            for (int i = 0; i < _w.Map.Cells.Length; i++)
            {
                if (_w.Map.Cells[i] != Cell.Bridge) continue;
                double x = i % _w.Map.Width + 0.5, z = i / _w.Map.Width + 0.5;
                foreach (int side in new[] { -1, 1 })
                {
                    StandAt(x + side * 1.4, z);
                    _w.Inputs[0].AimX = x; _w.Inputs[0].AimZ = z;
                    if (DigLesson.AtABridge(_w, 0)) return;
                }
            }
            Assert.Fail("no bridge to dig at");
        }

        double Told(DigLesson l, DigTell what, double seconds, bool free = true, bool offered = true)
        {
            double told = 0;
            for (double t = 0; t < seconds - 1e-9; t += 0.1) { _w.Tick += 3; if (l.Step(_w, 0, free, offered, 0.1) == what) told += 0.1; }
            return told;
        }

        [Test]
        public void TheHoleIsExplainedOnceAtABridgeAndTheBlockWhenHeHasOne()
        {
            var l = new DigLesson();
            StandAt(_w.Map.Pads[0].X, _w.Map.Pads[0].Z);
            _w.Inputs[0].AimX = _w.X[0] + 1; _w.Inputs[0].AimZ = _w.Z[0];
            Assert.AreEqual(0, Told(l, DigTell.Hole, 5), 1e-6, "in his base it is of no use");
            AtABridge();
            Assert.AreEqual(0, Told(l, DigTell.Hole, 5, free: false), 1e-6, "a fight goes first");
            Assert.AreEqual(0, Told(l, DigTell.Hole, 5, offered: false), 1e-6, "it would be refused");
            Assert.AreEqual(0.1, Told(l, DigTell.Hole, 0.1), 1e-6);
            Assert.AreEqual(DigLesson.ReadSeconds - 0.1, Told(l, DigTell.Hole, 20, offered: false), 0.11, "his aim wanders, the words stay; then they are over");
            _w.Terraform.Carried[0] = 1;
            Assert.AreEqual(DigLesson.ReadSeconds, Told(l, DigTell.Block, 20), 0.11);

            l.Forget();
            _w.Terraform.Carried[0] = 0;
            Told(l, DigTell.Hole, 0.1);
            _w.Terraform.Carried[0] = 1;
            Assert.AreEqual(1, Told(l, DigTell.Block, 1), 0.01);
            _w.Terraform.Carried[0] = 0;
            Assert.AreEqual(0, Told(l, DigTell.Block, 5) + Told(l, DigTell.Hole, 5), 1e-6, "he has done both");
        }

        /// <summary>Nearly every fight leaves him with some food, and the first bridge comes in the first half minute: the words never came.</summary>
        [Test]
        public void AtAHoleWithABlockItComesWhateverElseHeCarries()
        {
            AtABridge();
            double x = _w.X[0], z = _w.Z[0];
            double Hole(DigLesson l, double seconds)
            {
                double told = 0;
                for (double t = 0; t < seconds - 1e-9; t += 0.1) { _w.Tick += 3; if (l.Step(_w, 0, false, false, 0.1, true) == DigTell.Block) told += 0.1; }
                return told;
            }
            var l = new DigLesson();
            _w.Actors[0].Carry = CarryKind.Biomass; _w.Actors[0].CarryAmount = 4;
            Assert.AreEqual(0, Hole(l, 2), 1e-6, "he has no block");
            _w.Terraform.Carried[0] = 1;
            Assert.AreEqual(1, Hole(l, 1), 0.11);
            StandAt(_w.Map.Hill.X, _w.Map.Hill.Z);
            Assert.IsFalse(Terraform.FindPlaceCell(_w, 0, out _, out _));
            Assert.AreEqual(DigLesson.Lingers, Hole(l, 5), 0.11, "no hole is near");
            StandAt(x, z);
            Assert.AreEqual(DigLesson.ReadSeconds - 2, Hole(l, 20), 0.25, "and then he has read it");
        }

        [Test]
        public void NobodyElseIsToldAboutDigging()
        {
            AtABridge();
            _w.Actors[0].Cls = ClassId.Warrior;
            Assert.AreEqual(0, Told(new DigLesson(), DigTell.Hole, 5), 1e-6);
        }
    }
}
