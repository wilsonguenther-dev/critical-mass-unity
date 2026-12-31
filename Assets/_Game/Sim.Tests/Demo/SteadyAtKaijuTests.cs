using System;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>Sandbox match: a fighter who walks into the standing kaiju beside a wall stands still, he does not tremble.</summary>
    public sealed class SteadyAtKaijuTests
    {
        /// <summary>The spot of sandbox seed 4, tick 10425: open floor, three wall blocks on a slant, the body beside them.</summary>
        static World Corner(bool sandbox)
        {
            World w = sandbox ? DemoKit.Sandbox(4, ClassId.Healer) : DemoKit.Normal(4);
            w.ForceHatch = true;
            SimStep.Step(w);
            Assert.IsTrue(w.Match.Hatched);
            for (int z = 24; z < 50; z++)
                for (int x = 55; x < 80; x++)
                {
                    int c = z * w.Map.Width + x;
                    w.Map.Cells[c] = Cell.Floor;
                    if (w.Map.Lift != null) w.Map.Lift[c] = 0;
                }
            foreach ((int x, int z) in new[] { (65, 35), (65, 36), (66, 37) }) w.Map.Cells[z * w.Map.Width + x] = Cell.BreakableIntact;
            for (int i = 1; i < w.ActorCount; i++) { w.Actors[i].Alive = false; w.Actors[i].RespawnIn = 1e9; }
            w.Actors[0].Cls = ClassId.Healer;
            w.Actors[0].StandUp = 0;
            return w;
        }

        /// <summary>One tick of walking against a body that stands at (68.5, 37.7). Returns the step he made.</summary>
        static double Step(World w, double mx, double mz)
        {
            w.Kaiju.X = w.Kaiju.PrevX = 68.5;
            w.Kaiju.Z = w.Kaiju.PrevZ = 37.7;
            w.PrevX[0] = w.X[0];
            w.PrevZ[0] = w.Z[0];
            w.Inputs[0] = DemoKit.Still();
            w.Inputs[0].MoveX = mx;
            w.Inputs[0].MoveZ = mz;
            Movement.MovementSystem(w, 1.0 / 30);
            Collide.KaijuDepenetrate(w);
            DemoHooks.SteadyAtKaiju(w);
            double dx = w.X[0] - w.PrevX[0], dz = w.Z[0] - w.PrevZ[0];
            return Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Ticks of the last second in which his step (2 cm or more) turned back on the one before.</summary>
        static int Turns(World w, double deg)
        {
            double mx = Math.Cos(deg * Math.PI / 180), mz = Math.Sin(deg * Math.PI / 180), lx = 0, lz = 0;
            w.X[0] = JsMath.F32(67.19); w.Z[0] = JsMath.F32(36.49); w.Vx[0] = w.Vz[0] = 0;
            int turns = 0;
            for (int t = 0; t < 60; t++)
            {
                double step = Step(w, mx, mz), dx = w.X[0] - w.PrevX[0], dz = w.Z[0] - w.PrevZ[0];
                if (step < 0.02) continue;
                if (t >= 30 && dx * lx + dz * lz < 0) turns++;
                lx = dx; lz = dz;
            }
            return turns;
        }

        [Test]
        public void WalkingIntoItBesideAWallNobodyTrembles()
        {
            int before = 0, after = 0;
            for (double deg = 0; deg < 360; deg += 5)
            {
                before = Math.Max(before, Turns(Corner(false), deg));
                after = Math.Max(after, Turns(Corner(true), deg));
            }
            Console.WriteLine($"[steady] turns in a second: normal match {before}, sandbox {after}");
            Assert.Greater(before, 10, "the spot still shows the fault without the rule");
            Assert.AreEqual(0, after);
        }

        [Test]
        public void HeStillWalksAwayAndIsStillPushedByABodyThatMoves()
        {
            World w = Corner(true);
            w.X[0] = JsMath.F32(67.19); w.Z[0] = JsMath.F32(36.49);
            for (int t = 0; t < 40; t++) Step(w, 0.33, 0.94);
            double z = w.Z[0];
            for (int t = 0; t < 20; t++) Step(w, 0.2, -0.98);
            Assert.Less(w.Z[0], z - 1.5, "he turns and walks off");

            w = Corner(true);
            w.X[0] = JsMath.F32(70.2); w.Z[0] = JsMath.F32(37.7);
            w.Kaiju.X = 68.5; w.Kaiju.Z = 37.7;
            for (int t = 0; t < 30; t++)
            {
                w.PrevX[0] = w.X[0]; w.PrevZ[0] = w.Z[0];
                w.Kaiju.PrevX = w.Kaiju.X; w.Kaiju.PrevZ = w.Kaiju.Z;
                w.Kaiju.X += 2.6 / 30;
                w.Inputs[0] = DemoKit.Still();
                w.Inputs[0].MoveX = -1;
                Movement.MovementSystem(w, 1.0 / 30);
                Collide.KaijuDepenetrate(w);
                DemoHooks.SteadyAtKaiju(w);
            }
            Assert.Greater(w.X[0], 71.5, "the walking kaiju pushes him along although he walks against it");
        }

        [Test]
        public void ANormalMatchIsLeftAlone()
        {
            World w = Corner(false);
            w.PrevX[0] = w.X[0] = JsMath.F32(67.19); w.PrevZ[0] = w.Z[0] = JsMath.F32(36.49);
            w.PrevX[0] += 0.05;
            w.Actors[0].Moving = true;
            w.Inputs[0].MoveX = 1; w.Vx[0] = 1;
            double x = w.X[0];
            DemoHooks.SteadyAtKaiju(w);
            Assert.AreEqual(x, w.X[0]);
        }
    }
}
