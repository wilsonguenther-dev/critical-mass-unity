using System;
using System.Collections.Generic;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>
    /// The screen gives the reason of a refusal by KeepOuts and BuilderWalls.RefusingCell, which are written beside the rules. So they are held
    /// against the rules on every square of the demo's map: a place is named exactly where a rule keeps something out, and it is the right one.
    /// </summary>
    public sealed class RefusalTests
    {
        static World Empty(ClassId cls)
        {
            World w = DemoKit.Sandbox(1, cls);
            DemoKit.Run(w, 2, DemoKit.Still());
            for (int j = 1; j < w.ActorCount; j++) w.Actors[j].Alive = false;   // nobody in the way of a square
            return w;
        }

        static double Far(double x, double z, double px, double pz) => Math.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz));

        [Test]
        public void EverySquareThatKeepsAPieceOutNamesThePlace()
        {
            World w = Empty(ClassId.Builder);
            w.X[0] = w.Map.Pads[0].X;
            w.Z[0] = w.Map.Pads[0].Z;
            double hill = w.Config.Depth.Build.HillKeepout;
            var seen = new HashSet<KeepOut>();
            for (int cz = 0; cz < w.Map.Height; cz++)
                for (int cx = 0; cx < w.Map.Width; cx++)
                {
                    int why = BuilderWalls.CellRefusal(w, cx, cz, hill, 0);
                    if (why != 0 && why != BuilderWalls.RefusedKeepOut) continue;
                    KeepOut k = KeepOuts.ForAPiece(w, cx, cz, hill, false);
                    Assert.AreEqual(why != 0, k != KeepOut.None, cx + ", " + cz + ": " + k);
                    seen.Add(k);
                    Right(w, k, cx + 0.5, cz + 0.5);
                    int stack = TerrainHeight.StackRefusal(w, cx, cz);
                    if (stack == 0 || stack == BuilderWalls.RefusedKeepOut) Assert.AreEqual(stack != 0, KeepOuts.ForAPiece(w, cx, cz, hill, true) != KeepOut.None, "a block on " + cx + ", " + cz);
                }
            foreach (KeepOut k in new[] { KeepOut.None, KeepOut.Base, KeepOut.Egg, KeepOut.Hill, KeepOut.Bulb, KeepOut.Crystals }) Assert.Contains(k, new List<KeepOut>(seen));
        }

        [Test]
        public void EverySquareThatKeepsAHoleOutNamesThePlace()
        {
            World w = Empty(ClassId.Miner);
            w.Actors[0].Alive = false;
            var seen = new HashSet<KeepOut>();
            for (int cz = 0; cz < w.Map.Height; cz++)
                for (int cx = 0; cx < w.Map.Width; cx++)
                {
                    int why = Terraform.VoidRefusalBeforeRoute(w, cx, cz);
                    if (why != 0 && why != Terraform.RefusedOccupied) continue;
                    KeepOut k = KeepOuts.ForAHole(w, cx, cz);
                    Assert.AreEqual(why != 0, k != KeepOut.None, cx + ", " + cz + ": " + k);
                    seen.Add(k);
                    Right(w, k, cx + 0.5, cz + 0.5);
                }
            foreach (KeepOut k in new[] { KeepOut.None, KeepOut.Base, KeepOut.Egg, KeepOut.Hill, KeepOut.Bulb, KeepOut.Crystals }) Assert.Contains(k, new List<KeepOut>(seen));
        }

        /// <summary>The named place is really there.</summary>
        static void Right(World w, KeepOut k, double x, double z)
        {
            double hill = Far(x, z, w.Map.Hill.X, w.Map.Hill.Z);
            switch (k)
            {
                case KeepOut.Hill: Assert.LessOrEqual(hill, w.Config.Hill.Radius); break;
                case KeepOut.NearTheHill: Assert.That(hill, Is.InRange(w.Config.Hill.Radius, w.Config.Hill.Radius + 8)); break;
                case KeepOut.Egg: Assert.Less(Far(x, z, w.Map.Shrine.X, w.Map.Shrine.Z), 8); break;
                case KeepOut.Base: Assert.Less(Math.Min(Far(x, z, w.Map.Pads[0].X, w.Map.Pads[0].Z), Far(x, z, w.Map.Pads[1].X, w.Map.Pads[1].Z)), 12); break;
                case KeepOut.Bulb:
                case KeepOut.Crystals:
                    bool near = false;
                    foreach (ResourceNode n in w.Nodes) near |= (n.Kind == NodeKind.Corruption) == (k == KeepOut.Crystals) && Far(x, z, n.X, n.Z) < 5;
                    Assert.IsTrue(near, k + " at " + x + ", " + z);
                    break;
            }
        }

        /// <summary>The fault this was written for: on the hill the refusal read "too close to a base".</summary>
        [Test]
        public void ABuilderOnTheHillIsToldThatItIsTheHill()
        {
            World w = Empty(ClassId.Builder);
            w.X[0] = w.Map.Hill.X;
            w.Z[0] = w.Map.Hill.Z + 1;
            double ax = w.Map.Hill.X, az = w.Map.Hill.Z - 1;
            Assert.AreEqual(BuilderWalls.RefusedKeepOut, BuilderWalls.Refusal(w, 0, ax, az));
            Assert.IsTrue(BuilderWalls.RefusingCell(w, 0, ax, az, BuilderWalls.RefusedKeepOut, out _, out _, out KeepOut k));
            Assert.AreEqual(KeepOut.Hill, k);
        }

        /// <summary>Wherever a whole wall is refused for a place, one is named, and where it is refused for the ground, the square is ground that refuses.</summary>
        [Test]
        public void EveryRefusedWallHasItsSquare()
        {
            World w = Empty(ClassId.Builder);
            int named = 0;
            for (int cz = 2; cz < w.Map.Height - 2; cz += 2)
                for (int cx = 2; cx < w.Map.Width - 2; cx += 2)
                {
                    if (!MapGrid.IsWalkable(w.Map, cx, cz)) continue;
                    w.X[0] = cx + 0.5;
                    w.Z[0] = cz + 0.5;
                    int why = BuilderWalls.Refusal(w, 0, cx + 0.5, cz + 3.5);
                    if (why != BuilderWalls.RefusedKeepOut && why != BuilderWalls.RefusedGround) continue;
                    Assert.IsTrue(BuilderWalls.RefusingCell(w, 0, cx + 0.5, cz + 3.5, why, out int fx, out int fz, out KeepOut k), cx + ", " + cz + " code " + why);
                    if (why == BuilderWalls.RefusedKeepOut) { Assert.AreNotEqual(KeepOut.None, k); Right(w, k, fx + 0.5, fz + 0.5); }
                    named++;
                }
            Assert.Greater(named, 50);
        }

        [Test]
        public void ABulbThatGivesNothingIsFound()
        {
            World w = Empty(ClassId.Farmer);
            foreach (ResourceNode n in w.Nodes)
            {
                w.X[0] = n.X;
                w.Z[0] = n.Z + 0.5;
                Assert.AreSame(n, KeepOuts.NodeThatGivesNothing(w, 0));
            }
            w.X[0] = w.Map.Hill.X;
            w.Z[0] = w.Map.Hill.Z;
            Assert.IsNull(KeepOuts.NodeThatGivesNothing(w, 0));
        }
    }
}
