using System;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>Everybody walks DemoRules.WalkPace times faster in a sandbox match, and nothing else changes with it by accident.</summary>
    public sealed class WalkPaceTests
    {
        const double Dt = 1.0 / 30;

        /// <summary>Fighter 0 alone on a long open floor, the rest far away and still. load = biomass in his arms.</summary>
        static World Lane(bool sandbox, ClassId cls, int load = 0)
        {
            World w = sandbox ? DemoKit.Sandbox(5, cls) : DemoKit.Normal(5);
            w.Actors[0].Cls = cls;
            for (int cz = 1; cz < w.Map.Height - 1; cz++)
                for (int cx = 1; cx < w.Map.Width - 1; cx++)
                {
                    int i = cz * w.Map.Width + cx;
                    w.Map.Cells[i] = Cell.Floor;
                    if (w.Map.Lift != null) w.Map.Lift[i] = 0;
                }
            for (int i = 1; i < w.ActorCount; i++) w.Actors[i].Alive = false;
            w.Actors[0].StandUp = 0;
            w.X[0] = 10; w.Z[0] = 10; w.Vx[0] = w.Vz[0] = 0;
            w.Actors[0].Carry = load > 0 ? CarryKind.Biomass : CarryKind.None;
            w.Actors[0].CarryAmount = load;
            return w;
        }

        static double Step(World w, double mx, bool jump = false)
        {
            w.Inputs[0] = DemoKit.Still();
            w.Inputs[0].MoveX = mx;
            w.Inputs[0].Jump = jump;
            double x = w.X[0];
            Movement.MovementSystem(w, Dt);
            return w.X[0] - x;
        }

        static double Speed(World w) { for (int t = 0; t < 20; t++) Step(w, 1); return Step(w, 1) / Dt; }

        [Test]
        public void EveryClassWalksThatMuchFasterLoadedOrNot([Values] ClassId cls, [Values(0, 1, 5)] int load)
        {
            World demo = Lane(true, cls, load), normal = Lane(false, cls);
            double want = DemoRules.WalkPace * Speed(normal) * DemoHooks.CarrySpeedAt(demo, cls, load);
            Assert.AreEqual(want, Speed(demo), 0.005, "the load takes the same share");
        }

        [Test]
        public void BothTeamsPlayedOrNotShareTheOneSpeedTable()
        {
            World w = DemoKit.Sandbox(5);
            GameConfig plain = GameConfig.CreateDefault();
            foreach (ClassId c in ClassIds.All)
                Assert.AreEqual(plain.Class(c).MoveSpeed * DemoRules.WalkPace, w.Config.Class(c).MoveSpeed, 1e-9, c.ToString());
            Assert.AreEqual(plain.Kaiju.MoveSpeed * DemoRules.KaijuPace, w.Config.Kaiju.MoveSpeed, 1e-9, "the adult kaiju has its own number");
            Assert.AreEqual(plain.Kaiju.SlamTelegraphSeconds, w.Config.Kaiju.SlamTelegraphSeconds, "and keeps its timing");
            Assert.AreEqual(plain.Kaiju.MeleeWindupTicks, w.Config.Kaiju.MeleeWindupTicks);
            Assert.AreEqual(2.4, w.Config.Depth.Demo.Juvenile.MoveSpeed, "the young one too");
            Assert.AreEqual(3.61, GameConfig.CreateDefault().Class(ClassId.Warrior).MoveSpeed, "a new normal match is untouched");
            Assert.AreEqual(1.0, DemoHooks.WalkPace(DemoKit.Normal(5)));
        }

        [Test]
        public void HeStopsInTheSameTimeAndWithinAHandsBreadth([Values] ClassId cls)
        {
            int[] ticks = new int[2];
            double[] slid = new double[2];
            for (int k = 0; k < 2; k++)
            {
                World w = Lane(k == 1, cls);
                Speed(w);
                for (double d = Step(w, 0); d > 1e-6; d = Step(w, 0)) { slid[k] += d; ticks[k]++; }
            }
            Assert.LessOrEqual(ticks[1], ticks[0], "ticks to a stand");
            Assert.Less(slid[1] - slid[0], 0.03, $"slides {slid[0]:F3} u in a normal match, {slid[1]:F3} u here");
        }

        [Test]
        public void NobodyJumpsFartherThanBefore([Values] ClassId cls)
        {
            double[] far = new double[2];
            for (int k = 0; k < 2; k++)
            {
                World w = Lane(k == 1, cls);
                Speed(w);
                double from = w.X[0];
                Step(w, 1, true);
                Assert.Greater(w.Actors[0].AirLen, 0, "he jumps");
                while (w.Actors[0].AirLen > 0) Step(w, 1);
                far[k] = w.X[0] - from;
            }
            Console.WriteLine($"[walk pace] {cls} jump {far[0]:F2} u, here {far[1]:F2} u");
            Assert.AreEqual(far[0], far[1], far[0] * 0.03);
        }
    }
}
