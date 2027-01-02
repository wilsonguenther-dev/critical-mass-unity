using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Grid;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>
    /// The third-person camera at walls (a whole match played, 2026-12-31: it tipped down on his head for seconds, stood inside towers, and
    /// the egg's stand vanished): it comes forward or steps beside him, stays level, and is never in a stone.
    /// </summary>
    public sealed class CameraWallTests
    {
        const double Dt = 1 / 60.0;
        const double X = 20, Z = 20;

        static StoneShape Wall(double x0, double z0, double x1, double z1, double top)
        {
            var s = new StoneShape(40, 40);
            for (double x = x0; x <= x1; x += 0.1)
                for (double z = z0; z <= z1; z += 0.1)
                    for (double y = 0; y <= top; y += 0.1) s.Mark(x, y, z);
            return s;
        }

        /// <summary>Yaw 0 looks to smaller z, so behind him is larger z.</summary>
        static GroundFollowInput At(StoneShape stone, double x = X, double z = Z, bool snap = false) => new GroundFollowInput
        {
            Dt = Dt, TargetX = x, TargetZ = z, Rig = FollowCamera.ThirdRig, Snap = snap, SlowOut = true, Robust = true, BodyRule = 1,
            SightX = x, SightY = 1.2, SightZ = z, VFovDeg = 65, Aspect = 16 / 9.0, Stone = stone,
        };

        static GroundFollow Settled(StoneShape stone, double yaw = 0)
        {
            var f = new GroundFollow();
            for (int i = 0; i < 180; i++)
            {
                f.SetYaw(yaw);
                f.SetPitch(FollowCamera.ThirdPitch, FollowCamera.ThirdMinPitch, FollowCamera.ThirdMaxPitch);
                f.Step(At(stone, X, Z, i == 0));
            }
            return f;
        }

        [Test]
        public void InTheOpenItStandsAtItsFullLength()
        {
            GroundFollow f = Settled(new StoneShape(40, 40));
            Assert.AreEqual(FollowCamera.ThirdDistance, f.Dist, 0.05);
            Assert.AreEqual(FollowCamera.ThirdPitch, f.Pitch, 1);
        }

        [Test]
        public void ALowWallBehindHimIsLookedOver() =>
            Assert.AreEqual(FollowCamera.ThirdDistance, Settled(Wall(10, 21, 30, 22, 1.5)).Dist, 0.05);

        [TestCase(0.8)]
        [TestCase(1.5)]
        [TestCase(3)]
        public void AHighWallBehindHimIsSeenThroughAndItStaysBackAndLevel(double gap)
        {
            StoneShape wall = Wall(5, Z + gap, 35, Z + gap + 3, 8);
            GroundFollow f = Settled(wall);
            Assert.Greater(f.CamZ - Z, 2.4, "not close behind him");
            Assert.AreEqual(f.CamZ > Z + gap, f.HiddenByStone(null, wall, X, 0, Z), "what stands between is drawn see-through");
            Assert.IsFalse(wall.Touches(f.CamX, f.CamY, f.CamZ, 0.15));
            Assert.LessOrEqual(f.Pitch, GroundFollow.StonePitch, "never down on his head");
        }

        /// <summary>Head, both shoulders and the weapon hand of the fighter at (x, z) are inside the picture's edges, and the lens is not in his hair.</summary>
        static string Missing(GroundFollow f, double x, double z)
        {
            double p = f.Pitch * Math.PI / 180, cp = Math.Cos(p), sp = Math.Sin(p);
            GroundCamera.Basis(f.Yaw, out double ux, out double uz, out double rx, out double rz);
            double lens = 1 / Math.Tan(65.0 * Math.PI / 360), cx = f.CamX, cy = f.CamY, cz = f.CamZ;
            string Out(string name, double right, double up, double ahead)
            {
                double dx = x + rx * right + ux * ahead - cx, dy = up - cy, dz = z + rz * right + uz * ahead - cz, flat = dx * ux + dz * uz;
                double depth = flat * cp - dy * sp;
                if (depth < 0.06) return name + " ";
                double sx = (dx * rx + dz * rz) / depth * lens / (16 / 9.0), sy = (flat * sp + dy * cp) / depth * lens;
                return Math.Abs(sx) < 1 && Math.Abs(sy) < 1 ? "" : name + " ";
            }
            double hair = Math.Sqrt((cx - x) * (cx - x) + (cy - 1.8) * (cy - 1.8) + (cz - z) * (cz - z));
            return Out("head", 0, 1.95, 0) + Out("left shoulder", -0.32, 1.5, 0) + Out("right shoulder", 0.32, 1.5, 0) + Out("weapon", 0.4, 1.1, 0.35) + (hair < 0.62 ? "hair" : "");
        }

        [TestCase(0.5)]
        [TestCase(0.8)]
        [TestCase(1.1)]
        [TestCase(1.5)]
        [TestCase(2)]
        [TestCase(3)]
        public void WithHisBackToAWallHeIsStillInThePicture(double gap) =>
            Assert.AreEqual("", Missing(Settled(Wall(5, Z + gap, 35, Z + gap + 3, 8)), X, Z));

        /// <summary>When he walks on past a wall the lens goes through it (it is see-through then), and never stays in it.</summary>
        const int PassingFrames = 12;

        [Test]
        public void RunningFromAWallAndAlongItHeStaysInThePicture()
        {
            StoneShape wall = Wall(2, 21, 38, 24, 8);
            foreach ((double vx, double vz) in new[] { (0.0, -5.5), (5.5, 0.0), (-5.5, 0.0) })
            {
                var f = new GroundFollow();
                double x = X, z = 20.5;
                int inside = 0;
                for (int i = 0; i < 120; i++)
                {
                    if (i >= 30) { x += vx * Dt; z += vz * Dt; }
                    f.SetYaw(0);
                    f.SetPitch(FollowCamera.ThirdPitch, FollowCamera.ThirdMinPitch, FollowCamera.ThirdMaxPitch);
                    GroundFollowInput g = At(wall, x, z, i == 0);
                    if (i >= 30)
                    {
                        FollowCamera.Lead(vx, vz, false, out double lx, out double lz);
                        g.TargetX += lx;
                        g.TargetZ += lz;
                    }
                    f.Step(g);
                    inside = wall.Touches(f.CamX, f.CamY, f.CamZ, 0.05) ? inside + 1 : 0;
                    Assert.LessOrEqual(inside, PassingFrames, $"stays in the stone, frame {i}");
                    Assert.AreEqual("", Missing(f, x, z), $"frame {i}, running {vx}, {vz}: {f.Dist:0.00} behind him");
                }
            }
        }

        [Test]
        public void AroundATowerTheLensNeverLeapsNorChangesShoulderTwice()
        {
            StoneShape tower = Wall(19, 20.9, 21, 23, 9);
            var f = new GroundFollow();
            double lx = 0, ly = 0, lz = 0, side = 0;
            int changes = 0;
            for (int i = 0; i < 360; i++)
            {
                double x = 17.5 + i * 5 / 360.0;   // past the tower, his back to it
                f.SetYaw(0);
                f.SetPitch(FollowCamera.ThirdPitch, FollowCamera.ThirdMinPitch, FollowCamera.ThirdMaxPitch);
                f.Step(At(tower, x, Z, i == 0));
                double dx = f.CamX - x, dy = f.CamY - ly, dz = f.CamZ - lz;
                if (i > 0) Assert.Less(Math.Sqrt((dx - lx) * (dx - lx) + dy * dy + dz * dz), 1, $"frame {i}");
                lx = dx;
                ly = f.CamY;
                lz = f.CamZ;
                Assert.IsFalse(tower.Touches(f.CamX, f.CamY, f.CamZ, 0.02), $"in the stone, frame {i}");
                if (f.Dist > 2.5 || Math.Abs(dx) < 0.2 || Math.Sign(dx) == side) continue;
                if (side != 0) changes++;
                side = Math.Sign(dx);
            }
            Assert.LessOrEqual(changes, 1);
        }

        [Test]
        public void APostBehindHimIsSeenThrough()
        {
            StoneShape post = Wall(19.6, 21.5, 20.4, 22.3, 5);
            GroundFollow f = Settled(post);
            Assert.AreEqual(FollowCamera.ThirdDistance, f.Dist, 0.05);
            Assert.AreEqual(X, f.CamX, 0.05, "straight behind him, as in the open");
            Assert.IsTrue(f.HiddenByStone(null, post, X, 0, Z));
            Assert.IsFalse(f.HiddenByStone(null, new StoneShape(40, 40), X, 0, Z));
        }

        [Test]
        public void TheLensNeverStandsInAHollowTower()
        {
            var tower = new StoneShape(40, 40);   // four thin walls and a roof round the lens's own place
            for (double a = 22.5; a <= 26; a += 0.1)
                for (double b = 0; b <= 6; b += 0.1)
                {
                    tower.Mark(a - 4.25, b, 22.5); tower.Mark(a - 4.25, b, 26); tower.Mark(18.25, b, a); tower.Mark(21.75, b, a);
                    for (double c = 18.25; b == 0 && c <= 21.75; c += 0.1) tower.Mark(c, 6, a);
                }
            Assert.IsTrue(tower.Encloses(20, 3, 24.2));
            Assert.IsFalse(tower.Encloses(20, 3, 21));
            GroundFollow f = Settled(tower);
            Assert.IsFalse(tower.Encloses(f.CamX, f.CamY, f.CamZ), $"{f.CamX:0.0} {f.CamY:0.0} {f.CamZ:0.0}");
            Assert.AreEqual("", Missing(f, X, Z));
        }

        /// <summary>The view turns at most TiltSpeed deg a second by itself, and the player's own hand at once.</summary>
        [Test]
        public void TheViewTipsCalmlyAndTheHandAtOnce()
        {
            StoneShape wall = Wall(5, 21.5, 35, 24.5, 8);
            var f = new GroundFollow();
            double last = 0;
            for (int i = 0; i < 400; i++)
            {
                double framed = i / 100 % 2 * 26, hand = i >= 350 ? 24 : 14;
                f.SetYaw(0);
                f.SetPitch(hand + framed, FollowCamera.ThirdMinPitch, FollowCamera.ThirdMaxPitch);
                GroundFollowInput g = At(wall, X + i * 0.05, Z - (i % 200) * 0.02, i == 0);
                g.HandPitch = hand;
                f.Step(g);
                if (i == 350) Assert.Greater(f.Pitch - last, 8, "his hand");
                else if (i > 0) Assert.LessOrEqual(Math.Abs(f.Pitch - last), GroundFollow.TiltSpeed * Dt + 1e-6, $"frame {i}");
                last = f.Pitch;
            }
        }

        [Test]
        public void SeeThroughStoneIsAStripFromFootToTopThatEndsBeforeHim()
        {
            Assert.AreEqual(1, StoneGhost.Share(0, 2, 0, 3, 1), 1e-6);
            Assert.AreEqual(1, StoneGhost.Share(1.4f, 2, 0, 9, 1), 1e-6, "as high as the stone is");
            Assert.AreEqual(0, StoneGhost.Share(2.5f, 2, 0, 3, 1), 1e-6, "beside it the stone is whole");
            Assert.AreEqual(0, StoneGhost.Share(0, 0.1f, 0, 3, 1), 1e-6, "not behind him");
            Assert.AreEqual(0, StoneGhost.Share(0, 2, 0, 0.2f, 1), 1e-6, "its foot stays");
            Assert.AreEqual(0, StoneGhost.Share(0, 2, 2, 3, 1), 1e-6);
            float held = 0, amount = 0;
            for (int i = 0; i < 15; i++) amount = StoneGhost.Ease(amount, ref held, true, 1 / 60f, false);
            Assert.AreEqual(1, amount, 1e-6);
            amount = StoneGhost.Ease(amount, ref held, false, 1 / 60f, false);
            Assert.AreEqual(1, amount, 1e-6, "it stays a moment, so it does not flicker at an edge");
        }

        [Test]
        public void WhatTheLensIsAboutToEnterIsGoneBefore()
        {
            Assert.AreEqual(1, StoneGhost.Disc(1.2f, 2), 1e-6);
            Assert.AreEqual(0, StoneGhost.Disc(2.3f, 2), 1e-6, "further away it is whole");
            Assert.AreEqual(0, StoneGhost.Disc(0, 0.2f), 1e-6, "its foot stays");
            Assert.AreEqual(0.5, StoneGhost.OffWay(2, 0.5f, 2.2f, 0), 1e-5, "on its way");
            Assert.AreEqual(2, StoneGhost.OffWay(-2, 0, 2.2f, 0), 1e-5, "behind it");
            Assert.AreEqual(2, StoneGhost.OffWay(0, 2, 0, 0), 1e-5, "standing still");
        }

        [Test]
        public void LeastOfTheStoneIsLeftBeforeHimAndNothingAtTheLensOrInTheSky()
        {
            Assert.AreEqual(0.1, StoneGhost.LeftAt(0.3f, 3, 1), 1e-5, "before him");
            Assert.AreEqual(0.22, StoneGhost.LeftAt(2, 3, 1), 1e-5, "beside him");
            Assert.AreEqual(0, StoneGhost.LeftAt(2, 0.9f, 1), 1e-5, "at the lens");
            Assert.AreEqual(0, StoneGhost.LeftAt(2, 3, 4.3f), 1e-5, "a roof");
        }

        /// <summary>Everybody who feeds the egg and turns round to the hill, and the other two places where it stood before him: (56, 9.5), (56, 10.6), (56, 5).</summary>
        [TestCase(1.5, 90)]
        [TestCase(1.5, 60)]
        [TestCase(2.6, 90)]
        [TestCase(3, 90)]
        public void TheEggGoesAsOneWhenItStandsBeforeHim(double behind, double at)
        {
            double a = at * Math.PI / 180, ex = X + behind * Math.Cos(a), ez = Z + behind * Math.Sin(a);
            var egg = new[] { new SeeThroughCylinder { X = ex, Z = ez, R = 1.7, Y0 = 0, Y1 = 4.8, Keep = KeepWhole.EggStand } };
            var f = new GroundFollow();
            for (int i = 0; i < 90; i++)
            {
                f.SetYaw(0);
                f.SetPitch(FollowCamera.ThirdPitch, FollowCamera.ThirdMinPitch, FollowCamera.ThirdMaxPitch);
                GroundFollowInput g = At(new StoneShape(40, 40), X, Z, i == 0);
                g.Cylinders = egg;
                g.CylinderCount = 1;
                f.Step(g);
            }
            // does the egg itself (0.85 u round, 1.4 to 3.7 u over the ground) cover him?
            bool covers = false;
            var itself = new SeeThroughCylinder { X = ex, Z = ez, R = 0.85, Y0 = 1.4, Y1 = 3.7 };
            for (double up = 0.3; up < 2; up += 0.4) covers |= GroundCollision.Crosses(f.CamX, f.CamY, f.CamZ, X, up, Z, 0.45, itself);
            var line = new[] { new Vector4((float)f.CamX, -(float)f.CamZ, (float)X, -(float)Z), Vector4.zero };
            float share = StoneGhost.EggShare((float)ex, -(float)ez, line, new[] { new Vector4(1, 0, 0, 0), Vector4.zero });
            if (covers) Assert.Greater(share, 0.9f, $"lens {f.CamX - X:0.00}, {f.CamY:0.00}, {f.CamZ - Z:0.00}");
            Assert.AreEqual(0, StoneGhost.EggShare((float)X, -(float)(Z - 2), line, new[] { new Vector4(1, 0, 0, 0), Vector4.zero }), 1e-6, "behind him it stays");
            Assert.AreEqual(0, StoneGhost.EggShare((float)X + 4, -(float)Z, line, new[] { new Vector4(1, 0, 0, 0), Vector4.zero }), 1e-6, "beside him too");
        }

        /// <summary>Only what is near the cut is drawn another way: never too little of it, and not a whole base.</summary>
        [Test]
        public void EveryPlaceTheStripCutsIsInAPartThatKnowsIt()
        {
            var rnd = new System.Random(7);
            int yes = 0, boxes = 0;
            for (int n = 0; n < 4000; n++)
            {
                float R(double lo, double hi) => (float)(lo + rnd.NextDouble() * (hi - lo));
                var a = new[] { new Vector4(R(-3, 3), R(-3, 3), R(-3, 3), R(-3, 3)), new Vector4(R(-3, 3), R(-3, 3), R(-6, 6), R(-6, 6)) };
                var b = new[] { new Vector4(n % 3 == 0 ? 0 : 1, 0, n % 2, 0), new Vector4(n % 5 == 0 ? 1 : 0, 0, R(-2, 2), R(-1, 1)) };
                a[1].x = a[0].x;
                a[1].y = a[0].y;
                float x0 = R(-9, 9), z0 = R(-9, 9), x1 = x0 + R(0.1, 3), z1 = z0 + R(0.1, 3);
                bool reaches = StoneGhost.Reaches(x0, z0, x1, z1, StoneGhost.Wide + StoneGhost.Soft, a, b, Vector4.zero);
                boxes++;
                if (reaches) { yes++; continue; }
                for (int k = 0; k < 60; k++) Assert.AreEqual(0, StoneGhost.EggShare(R(x0, x1), R(z0, z1), a, Flat(b)), 1e-6, $"box {n}");
            }
            Assert.Less(yes, 0.75 * boxes);
            Vector4[] Flat(Vector4[] b) => new[] { new Vector4(b[0].x, 0, 0, 0), b[1] };   // the disc counts the egg's own width, a point has none
        }

        [Test]
        public void ABigGroupIsSortedByPlaceAndLosesNothing()
        {
            var rnd = new System.Random(3);
            var v = new List<Vector3>();
            var tri = new List<int>();
            for (int i = 0; i < 12000; i++)
            {
                var at = new Vector3((float)rnd.NextDouble() * 16, (float)rnd.NextDouble() * 6, (float)rnd.NextDouble() * -16);
                for (int k = 0; k < 3; k++) { tri.Add(v.Count); v.Add(at + new Vector3(k == 1 ? 0.2f : 0, 0, k == 2 ? 0.2f : 0)); }
            }
            StoneCells c = StoneCells.Sort(v, tri);
            Assert.AreEqual(36000, tri.Count);
            var seen = new bool[12000];
            for (int i = 0; i < 12000; i++)
            {
                Assert.IsTrue(tri[3 * i] % 3 == 0 && tri[3 * i + 1] == tri[3 * i] + 1 && tri[3 * i + 2] == tri[3 * i] + 2, "a triangle stays one");
                seen[tri[3 * i] / 3] = true;
            }
            Assert.IsFalse(Array.IndexOf(seen, false) >= 0, "every one is there");
            Assert.AreEqual(36000, c.All[0].Count, "range 0 is the whole mesh");
            int leaves = 0, covered = 0;
            for (int i = 0; i < c.All.Count; i++)
            {
                StoneCells.Range q = c.All[i];
                for (int k = q.Start; k < q.Start + q.Count; k++)
                {
                    Vector3 p = v[tri[k]], lo = q.Box.min, hi = q.Box.max;
                    Assert.IsTrue(p.x > lo.x - 1e-3f && p.y > lo.y - 1e-3f && p.z > lo.z - 1e-3f && p.x < hi.x + 1e-3f && p.y < hi.y + 1e-3f && p.z < hi.z + 1e-3f, "its box holds it");
                    Assert.IsTrue(tri[k] >= q.FirstVertex && tri[k] < q.FirstVertex + q.Vertices);
                }
                if (!q.IsLeaf(i)) continue;
                Assert.AreEqual(covered, q.Start, "one after the other");
                covered += q.Count;
                leaves++;
            }
            Assert.AreEqual(36000, covered);
            Assert.That(leaves, Is.InRange(8, 64));
            List<(int start, int count)> parts = c.Layout();
            Assert.AreEqual(leaves + 1, c.Parts);
            Assert.AreEqual(c.Parts, parts.Count);
            Assert.AreEqual((0, 36000), parts[0], "sub-mesh 0 is the whole mesh");
            Assert.AreEqual((-1, -1), StoneCells.Shared(parts), "no two sub-meshes share an index: Unity warns of each such pair in every match");
            for (int i = 0; i < c.All.Count; i++)
                if (c.All[i].IsLeaf(i)) Assert.AreEqual((36000 + c.All[i].Start, c.All[i].Count), parts[c.All[i].Part], "a leaf is drawn by its own sub-mesh, out of the second copy");
                else Assert.AreEqual(0, c.All[i].Part);
            Assert.AreEqual((0, 1), StoneCells.Shared(new[] { (0, 30), (27, 3) }), "the check itself finds one");
            Assert.AreEqual((1, 2), StoneCells.Shared(new[] { (0, 30), (30, 30), (57, 6) }));
            Assert.AreEqual((-1, -1), StoneCells.Shared(new[] { (0, 30), (30, 30), (60, 6), (10, 0) }));
            Assert.IsNull(StoneCells.Sort(v, new List<int> { 0, 1, 2 }), "a small mesh stays as it is");
        }

        /// <summary>A crystal at our base's wall was taken away whole, and three units of the wall behind it with it.</summary>
        [Test]
        public void WhatIsTakenAwayForOnePieceTakesNothingElse()
        {
            WorldPlacement Piece(string name, string cat, float x, float z) => new WorldPlacement { Piece = name, Cat = cat, SimX = x, SimZ = z, Matrix = Matrix4x4.Translate(new Vector3(x, 0, -z)) };
            WorldPlacement crystal = Piece("env_crystal_cluster_large", "crystal", 0.9f, 32.3f), wall = Piece("cm_wall_straight", "base", 0.5f, 32.5f), tree = Piece("env_tree_tall_s", "tree", 1.4f, 31.5f);
            Assert.AreEqual(FadeOwner.None, FadeOwner.Of(wall), "stone is nobody's");
            float own = FadeOwner.Of(crystal), other = FadeOwner.Of(tree);
            Assert.IsTrue(FadeOwner.Has(own) && FadeOwner.Has(other));
            Assert.AreNotEqual(own, other);
            var a = new Vector4[2];
            var b = new Vector4[2];
            FadeWindow.WriteWhole(new SeeThroughCylinder { X = 0.92, Z = 32.25, R = 2.18, Y0 = 0, Y1 = 2.36, Soft = true, Owner = own }, 1f, a, b, 0);
            FadeWindow.Fighter(0.9, 0, 32.3).Write(1f, FadeWindow.Foot, a, b, 1, true);
            var at = new Vector3(0.9f, 1.2f, -32.3f);
            Vector3 lens = at + new Vector3(4, 1, 0), before = at + new Vector3(1.2f, 0.2f, 0);
            Assert.IsTrue(FadeOwner.Cuts(a[0], b[0], at, 1.2f, lens, own), "the crystal goes");
            Assert.IsFalse(FadeOwner.Cuts(a[0], b[0], at, 0.3f, lens, own), "but for its foot");
            foreach (float not in new[] { FadeOwner.None, 1f, other, FadeOwner.Grove }) Assert.IsFalse(FadeOwner.Cuts(a[0], b[0], at, 1.2f, lens, not), "owner " + not);
            Assert.IsTrue(FadeOwner.Cuts(a[1], b[1], before, 1.4f, lens, FadeOwner.Grove), "a window opens a grove that stands before him");
            Assert.IsFalse(FadeOwner.Cuts(a[1], b[1], before, 1.4f, lens, FadeOwner.None), "but never stone");
            Assert.IsFalse(FadeOwner.Cuts(a[1], b[1], before, 1.4f, lens, other), "nor a tree or a crystal: it goes as a whole, or one would see its inside");
            FadeWindow.WriteWhole(new SeeThroughCylinder { X = 0.92, Z = 32.25, R = 2.18, Y1 = 2.36 }, 1f, a, b, 0);
            Assert.IsFalse(FadeOwner.Cuts(a[0], b[0], at, 1.2f, lens, FadeOwner.None) || FadeOwner.Cuts(a[0], b[0], at, 1.2f, lens, own), "a piece without a number takes nothing");
        }

        /// <summary>The young kaiju beside the hill stood right before the lens. One he fights, one behind him and one far to the side stay.</summary>
        [Test]
        public void AKaijuBeforeTheLensGoesAndOneHeFacesStays()
        {
            bool hides(double x, double z, double r, double h, bool gone = false) =>
                BodyGhost.Hides(0, 3, 0, 4.4, 0, 0, new SeeThroughCylinder { X = x, Z = z, R = r, Y0 = 0, Y1 = h }, 65, 16.0 / 9.0, gone);
            Assert.IsTrue(hides(0.4, 0.5, 1.3, 3.5), "the lens is in it");
            Assert.IsTrue(hides(2.2, 0.2, 1.3, 3.5), "between the two");
            Assert.IsTrue(hides(1.6, 2.0, 1.3, 3.5), "beside the line, but it fills the picture");
            Assert.IsFalse(hides(6.0, 0.3, 1.3, 3.5) || hides(6.2, 0.5, 1.64, 5), "he faces it");
            Assert.IsFalse(hides(4.6, 1.6, 1.64, 5), "beside him");
            Assert.IsFalse(hides(2.2, 9, 1.3, 3.5), "far to the side");
            Assert.IsFalse(hides(-3.5, 0, 1.3, 3.5), "behind the lens");
            for (double z = -6; z < 6; z += 0.05) Assert.IsTrue(!hides(2.2, z, 1.3, 3.5) || hides(2.2, z, 1.3, 3.5, true), "it comes back later than it went, " + z);
        }

        /// <summary>A young kaiju stood across the picture at the foot of the hill: its middle beside the line, its tail over him, and it stayed solid for a
        /// second while he fought behind it.</summary>
        [Test]
        public void AKaijusTailAndArmsCountAsWellAsItsMiddle()
        {
            // the lens of a fight, 5.2 u back and 6.3 up; at = the angle it looks at, 0 = on along the view, 180 = at the lens
            bool covers(int who, double x, double z, double at, bool gone = false) => BodyGhost.Covers(who, -5.2, 6.3, 0, 0, 0, 0, x, 0, z,
                Math.Cos(at * Math.PI / 180), Math.Sin(at * Math.PI / 180), who == BodyGhost.Young ? 3.5 : 5.0, gone);
            Assert.IsFalse(BodyGhost.Hides(-5.2, 6.3, 0, 0, 0, 0, new SeeThroughCylinder { X = -1.2, Z = 1.9, R = 1.3, Y0 = 0, Y1 = 3.5 }, 65, 16.0 / 9.0, true), "its middle alone hides nothing");
            Assert.IsTrue(covers(BodyGhost.Young, -1.2, 1.9, 90), "its tail lies over him");
            Assert.IsFalse(covers(BodyGhost.Young, -1.2, 4.6, 90), "further off it does not reach him");
            Assert.IsTrue(covers(BodyGhost.Hatched, -1.2, 2.1, 90), "the grown one's");
            Assert.IsTrue(covers(BodyGhost.Young, -1.3, 1.6, 0), "its arm");
            Assert.IsFalse(covers(BodyGhost.Young, 1.9, 0, 180) || covers(BodyGhost.Hatched, 2.6, 0, 180), "they face each other: it stays");
            Assert.IsFalse(covers(BodyGhost.Young, -1.2, 5, 0) || covers(BodyGhost.Hatched, -1.2, 6, 0), "beside the fight");
            int over = 0;
            foreach (int who in new[] { BodyGhost.Young, BodyGhost.Hatched })
                for (double x = -4; x < 3; x += 0.5) for (double z = -4; z < 4; z += 0.5) for (double at = 0; at < 360; at += 30)
                {
                    if (!covers(who, x, z, at)) continue;
                    over++;
                    Assert.IsTrue(covers(who, x, z, at, true), $"it comes back later than it went, {who} {x} {z} {at}");
                }
            Assert.Greater(over, 100);
            float amount = 1f, held = 0f, dt = 1f / 60f;
            amount = StoneGhost.Ease(amount, ref held, true, dt, false);
            for (float t = dt; t < 0.35f; t += dt) Assert.AreEqual(1f, amount = StoneGhost.Ease(amount, ref held, false, dt, false), "it stays a little after it last covered him");
        }

        /// <summary>A little tree at our base's back wall: he stood in it, its trunk right before him, and only its leaves were opened.</summary>
        [Test]
        public void TheTreeHeStandsInGoesWithItsTrunk()
        {
            Assert.IsTrue(GroundCollision.AtHim(-3, 36, 1.2, 36, 0.9, 35.5, false));
            Assert.IsFalse(GroundCollision.AtHim(-3, 36, 1.2, 36, 1.9, 35.8, false), "behind him it stays");
            Assert.IsFalse(GroundCollision.AtHim(-3, 36, 1.2, 36, -0.5, 36, false), "further off the window is enough");
            Assert.IsTrue(GroundCollision.AtHim(-3, 36, 1.2, 36, 0.35, 36, true) && !GroundCollision.AtHim(-3, 36, 1.2, 36, 0.35, 36, false), "no flicker at the edge");
        }

        /// <summary>Nobody steers while watching, so there the lens is never in anything, not for one frame, also not in a trunk.</summary>
        [Test]
        public void WatchingOthersTheLensIsNeverInsideAnything()
        {
            StoneShape tower = Wall(19, 21.5, 21, 23.5, 9);
            var trunk = new[] { new SeeThroughCylinder { X = 23, Z = 23.5, R = 0.6, Y0 = -1, Y1 = 4 } };
            int loose = 0;
            foreach (bool strict in new[] { false, true })
            {
                var f = new GroundFollow();
                double lx = 0, ly = 0, lz = 0;
                for (int i = 0; i < 720; i++)
                {
                    double x = 15 + i * 5.5 / 60 % 11;
                    bool cut = i % 120 == 0;
                    f.SetYaw(25 * Math.Sin(i * 0.02));
                    f.SetPitch(FollowCamera.ThirdPitch, FollowCamera.ThirdMinPitch, FollowCamera.ThirdMaxPitch);
                    GroundFollowInput at = At(tower, x, Z, cut);
                    at.Strict = strict;
                    at.Keep = trunk;
                    at.KeepCount = 1;
                    f.Step(at);
                    bool inside = tower.Touches(f.CamX, f.CamY, f.CamZ, 0.2) || GroundCollision.Inside(null, f.CamX, f.CamY, f.CamZ, GroundCollision.Radius * 0.9, trunk, 1);
                    if (!strict) { if (inside) loose++; continue; }
                    Assert.IsFalse(inside, $"frame {i}: ({f.CamX:0.00}, {f.CamY:0.00}, {f.CamZ:0.00})");
                    if (!cut) Assert.Less(Math.Sqrt((f.CamX - x - lx) * (f.CamX - x - lx) + (f.CamY - ly) * (f.CamY - ly) + (f.CamZ - lz) * (f.CamZ - lz)), 2, $"frame {i}: a leap");
                    lx = f.CamX - x;
                    ly = f.CamY;
                    lz = f.CamZ;
                }
            }
            Assert.Greater(loose, 0, "the walk does lead it through both");
        }

        /// <summary>The egg on its stand right behind him: the lens used to go so far to the side that only his head was left in a corner.</summary>
        [TestCase(1.9)]
        [TestCase(2.4)]
        [TestCase(3)]
        public void BesideTheEggHeIsNotInACorner(double behind)
        {
            for (double side = -1; side <= 1; side += 0.25)
            {
                var egg = new[] { new SeeThroughCylinder { X = X + side, Z = Z + behind, R = 1.7, Y0 = 0, Y1 = 4.8, Keep = KeepWhole.EggStand } };
                var f = new GroundFollow();
                for (int i = 0; i < 90; i++)
                {
                    f.SetYaw(0);
                    f.SetPitch(FollowCamera.ThirdPitch, FollowCamera.ThirdMinPitch, FollowCamera.ThirdMaxPitch);
                    GroundFollowInput at = At(new StoneShape(40, 40), X, Z, i == 0);
                    at.Cylinders = egg;
                    at.CylinderCount = 1;
                    f.Step(at);
                }
                double back = f.CamZ - Z;
                Assert.Greater(back, 1, $"{side}");
                Assert.Less(Math.Abs(f.CamX - X) / (back * Math.Tan(65 * Math.PI / 360) * 16 / 9), 0.5, $"{side}: he stands in the outer half");
                Assert.IsEmpty(Missing(f, X, Z), $"{side}");
            }
        }

        [Test]
        public void TurningPastACornerItIsNeverInTheStoneAndNeverLeaps()
        {
            StoneShape tower = Wall(17, 21.5, 19, 24, 9);
            var f = new GroundFollow();
            double last = -1;
            int inside = 0;
            for (int i = 0; i < 480; i++)
            {
                f.SetYaw(i * 1.5);
                f.SetPitch(FollowCamera.ThirdPitch, FollowCamera.ThirdMinPitch, FollowCamera.ThirdMaxPitch);
                f.Step(At(tower, X, Z, i == 0));
                inside = tower.Touches(f.CamX, f.CamY, f.CamZ, 0.05) ? inside + 1 : 0;
                Assert.LessOrEqual(inside, PassingFrames, $"frame {i}");
                if (last >= 0) Assert.Less(Math.Abs(f.Dist - last), 2.2, $"frame {i}: over the stone at most");
                last = f.Dist;
            }
        }

        [Test]
        public void ItIsBackInTheOpenWithinTwoSeconds()
        {
            StoneShape wall = Wall(5, 21.5, 35, 26.5, 8);
            GroundFollow f = Settled(wall);
            Assert.Greater(f.Off, 0.5);
            var open = new StoneShape(40, 40);
            for (int i = 0; i < 120; i++)
            {
                f.SetYaw(0);
                f.SetPitch(FollowCamera.ThirdPitch, FollowCamera.ThirdMinPitch, FollowCamera.ThirdMaxPitch);
                f.Step(At(open));
            }
            Assert.Greater(f.Dist, 4);
            Assert.Less(f.Off, 0.05);
        }

        /// <summary>Close behind him the YOU tag floated up to two thirds of the picture over his head: now it is over the head itself, or away.</summary>
        [Test]
        public void MyOwnTagStaysAtMyHeadOrIsAway()
        {
            Assert.AreEqual(2.3, CombatFrame.TagHeadTop(2.3, 5), 1e-9, "from further off as before");
            Assert.AreEqual(2.3 * CombatFrame.TagHeadShare, CombatFrame.TagHeadTop(2.3, 1.5), 1e-9);
            Assert.AreEqual(0, CombatFrame.TagShown(0.8), 1e-9);
            Assert.AreEqual(1, CombatFrame.TagShown(1.4), 1e-9);
        }

        /// <summary>A framed fight draws the enemy hardly smaller than the plain camera does (the limit in the drawn game is 0.78 of it). Here
        /// they are sticks without any width, which from higher up look shorter than figures do: what was drawn at 0.73 to 0.77 is 0.54 to 0.62 here.</summary>
        [TestCase(1.12)]
        [TestCase(1.44)]
        [TestCase(2.3)]
        public void AFramedEnemyIsNotSmallerThanUnframed(double gap)
        {
            double[] x = { 0, 0 }, y = { 0, 0 }, z = { 0, -gap };
            double Tall(double shoulder, double pivot, double ahead, double pitch)
            {
                double boom = CombatFrame.FitDistance(shoulder, pivot, -ahead, 0, pitch, 65, 16 / 9.0, FollowCamera.ThirdDistance, x, y, z, 2);
                if (boom > FollowCamera.ThirdDistance + 0.05 && pitch == FollowCamera.ThirdPitch) boom += 0.35;
                double p = pitch * Math.PI / 180, flat = gap - ahead + boom * Math.Cos(p), lens = pivot + boom * Math.Sin(p);
                double At(double up) => Math.Tan(Math.Atan2(up - lens, flat) + p);
                return At(2.1) - At(0);
            }
            double framed = Tall(-CombatFrame.NoTurnShoulderU, FollowCamera.ThirdPivotHeight + CombatFrame.NoTurnLiftU, Math.Min(CombatFrame.NoTurnFocus * gap, CombatFrame.NoTurnFocusMaxU), CombatFrame.NoTurnPitchDeg);
            Assert.GreaterOrEqual(framed / Tall(0, FollowCamera.ThirdPivotHeight, 0, FollowCamera.ThirdPitch), 0.63);
        }

        /// <summary>The camera of a framed fight, frame by frame as GroundView drives it: he stands at (X, Z), the enemy straight before him.</summary>
        static GroundFollow Fight(double tall, double gap, int unframed, int framed, StoneShape stone, double aspect, out CombatFramer framer)
        {
            var f = new GroundFollow();
            framer = new CombatFramer();
            double[] bx = { X, X }, by = { 0, 0 }, bz = { Z, Z - gap };
            double extra = 0;
            f.SetYaw(0);
            for (int i = 0; i < unframed + framed; i++)
            {
                bool on = i >= unframed;
                framer.Step(new CombatFrameInput { Dt = Dt, Snap = i == 0, Enabled = on, Strength = 1, Engaged = on, TargetAlive = on, ClearPlus = 1, ClearMinus = 1, Tall = tall });
                GroundFollowInput g = At(stone, X, Z, i == 0);
                g.Aspect = aspect;
                g.FaceZ = -1;
                g.HandPitch = FollowCamera.ThirdPitch;
                g.PivotLift = framer.Lift;
                g.TargetZ = Z - Math.Min(framer.Focus * gap, CombatFrame.NoTurnFocusMaxU * framer.K);
                g.Rig.Shoulder += framer.Shoulder;
                f.SetYaw(framer.YawOffset);
                f.SetPitch(FollowCamera.ThirdPitch + framer.PitchOffset, FollowCamera.ThirdMinPitch, FollowCamera.ThirdMaxPitch);
                double want = CombatFrame.FitDistance(X + g.Rig.Shoulder, g.Rig.PivotHeight + g.PivotLift, g.TargetZ, f.Yaw, f.Pitch, 65, aspect, g.Rig.Distance, bx, by, bz, 2) - g.Rig.Distance;
                if (want > extra + 0.05) want += 0.35;                                     // GroundView.FitOvershoot
                if (want > extra) extra += (want - extra) * (i == 0 ? 1 : 1 - Math.Exp(-Dt / 0.3));   // GroundView.ExtraOutTau
                g.ExtraDistance = extra;
                f.Step(g);
            }
            return f;
        }

        /// <summary>Where a fighter's upright cylinder is in the picture (-1..1 both ways), as the player seat tests measure it.</summary>
        static CombatFrame.Box InPicture(GroundFollow f, double z, double radius, double tall, double aspect)
        {
            GroundCamera.Basis(f.Yaw, out double ux, out double uz, out double rx, out double rz);
            double p = f.Pitch * Math.PI / 180, cp = Math.Cos(p), sp = Math.Sin(p), t = 1 / Math.Tan(65 * Math.PI / 360);
            var b = new CombatFrame.Box { MinX = 9, MinY = 9, MaxX = -9, MaxY = -9 };
            for (int k = 0; k < 32; k++)
            {
                double a = k / 2 * Math.PI / 8, dx = X + radius * Math.Cos(a) - f.CamX, dy = k % 2 * tall - f.CamY, dz = z + radius * Math.Sin(a) - f.CamZ;
                double flat = dx * ux + dz * uz, depth = flat * cp - dy * sp, sx = (dx * rx + dz * rz) / depth * t / aspect, sy = (flat * sp + dy * cp) / depth * t;
                b.MinX = Math.Min(b.MinX, sx); b.MaxX = Math.Max(b.MaxX, sx); b.MinY = Math.Min(b.MinY, sy); b.MaxY = Math.Max(b.MaxY, sy);
            }
            return b;
        }

        /// <summary>The player sees the man he hits, whoever he plays (GitHub, 2027-01-01: the Builder showed only 0.19 of him, limit 0.2). After 45 frames, as
        /// the player seat tests look, and when all has come to rest. gap: 0.8 and 1.0 of his reach.</summary>
        [TestCase(ClassId.Warrior, 0.45, 1.8)]
        [TestCase(ClassId.Farmer, 0.4, 2.3)]
        [TestCase(ClassId.Miner, 0.45, 1.5)]
        [TestCase(ClassId.Demolitions, 0.45, 1.4)]
        [TestCase(ClassId.Builder, 0.45, 1.6)]
        [TestCase(ClassId.Healer, 0.42, 1.5)]
        public void WhoeverHePlaysHeSeesTheManHeHits(ClassId c, double radius, double reach)
        {
            FightFrame.Silhouette(c, radius, out double wide, out double tall);
            FightFrame.Silhouette(ClassId.Farmer, 0.4, out double hisWide, out double hisTall);
            foreach (double aspect in new[] { 4 / 3.0, 16 / 9.0 })
                foreach (double gap in new[] { 0.8 * reach, reach })
                {
                    CombatFrame.Box before = InPicture(Fight(tall, gap, 120, 0, new StoneShape(40, 40), aspect, out _), Z - gap, hisWide, hisTall, aspect);
                    foreach (int frames in new[] { 45, 90, 300 })
                    {
                        GroundFollow f = Fight(tall, gap, 120, frames, new StoneShape(40, 40), aspect, out CombatFramer framer);
                        CombatFrame.Box me = InPicture(f, Z, wide, tall, aspect), him = InPicture(f, Z - gap, hisWide, hisTall, aspect);
                        string at = c + " at " + gap + " u after " + frames + " frames: ";
                        Assert.GreaterOrEqual(CombatFrame.OutsideShare(me, him), 0.25, at + "the share of him that is not behind me");
                        Assert.IsTrue(me.OnScreen && him.OnScreen, at + "both in the picture");
                        Assert.GreaterOrEqual(him.Height / before.Height, 0.78, at + "he is not drawn much smaller");
                        Assert.AreEqual(0, f.Yaw, 1e-9, at + "the view does not turn");
                        Assert.LessOrEqual(Math.Abs(framer.Shoulder), CombatFrame.NoTurnShoulderU + 1e-9, at + "no more to the side than before");
                    }
                }
            Assert.AreEqual(c == ClassId.Builder ? 48 : 40, CombatFrame.NoTurnPitch(tall), 1e-9, "only the tall one looks further down");
        }

        /// <summary>A wall at his back or beside him: looking further down, the lens comes to rest outside it. (On its way there it can pass through a
        /// wall behind him for a few frames, with the plain view as with this one.)</summary>
        [Test]
        public void TheBuildersFightAtAWallComesToRestOutOfIt()
        {
            FightFrame.Silhouette(ClassId.Builder, 0.45, out _, out double tall);
            foreach (double away in new[] { 0.9, 1.5, 2.5, 3.5, 4.5 })
                foreach (double top in new[] { 2.0, 4.0, 7.0 })
                    for (int side = 0; side < 3; side++)
                    {
                        StoneShape s = side == 0 ? Wall(10, Z + away, 30, Z + away + 1, top) : side == 1 ? Wall(X - away - 1, 10, X - away, 30, top) : Wall(X + away, 10, X + away + 1, 30, top);
                        foreach (int frames in new[] { 150, 200, 300 })
                        {
                            GroundFollow f = Fight(tall, 1.28, 120, frames, s, 16 / 9.0, out _);
                            Assert.IsFalse(s.Encloses(f.CamX, f.CamY, f.CamZ), "wall " + side + ", " + away + " u away, " + top + " u high, frame " + frames);
                        }
                    }
        }

        /// <summary>The view from above (the default) is not the third-person one: on a fixed walk its look point and lens are where they were on 2026-12-31,
        /// before this camera learned to keep him in the picture.</summary>
        [Test]
        public void TheViewFromAboveIsTheSameAsBefore()
        {
            var follow = new CameraFollow(-Math.Sqrt(0.5), -Math.Sqrt(0.5));
            var seen = new System.Text.StringBuilder();
            for (int i = 0; i <= 240; i++)
            {
                double t = i * Dt;
                follow.Step(new CameraFollowInput { Dt = Dt, HumanX = 20 + 5 * Math.Sin(t), HumanZ = 20 + 4 * t, HumanY = t > 2 ? 0.75 : 0, HasAim = t > 1, AimX = 30, AimZ = 25, MinX = 2, MaxX = 110, MinZ = 2, MaxZ = 70, Epoch = 1 });
                if (i % 80 == 0) seen.Append(FormattableString.Invariant($"{follow.SX.X:0.0000} {follow.SY.X:0.0000} {follow.SZ.X:0.0000}; "));
            }
            Assert.AreEqual("18.5858 0.0000 18.5858; 23.8582 0.0000 24.0771; 21.1037 0.7370 29.2298; 14.8015 0.7500 34.5463; ", seen.ToString());
            Assert.AreEqual("55 35 23.4 2 3 0.3 200", FormattableString.Invariant($"{GameplayCamera.PitchDeg} {GameplayCamera.FovDeg} {GameplayCamera.Distance} {GameplayCamera.ScreenUpOffset} {GameplayCamera.LookAheadMax} {GameplayCamera.NearClip} {GameplayCamera.FarClip}"));
        }

        [Test]
        public void ATriangleIsMarkedWithoutHoles()
        {
            var s = new StoneShape(40, 40);
            s.Triangle(new Vector3(10, 0, -10), new Vector3(14, 0, -10), new Vector3(10, 6, -10));
            for (double x = 10.1; x < 13.5; x += 0.3)
                for (double y = 0.1; y < 6 * (1 - (x - 10) / 4) - 0.2; y += 0.3) Assert.IsTrue(s.Touches(x, y, 10, 0.05), $"{x:0.0} {y:0.0}");
            Assert.IsFalse(s.Touches(13.5, 4, 10, 0.3));
            Assert.IsFalse(s.Touches(11, 2, 11, 0.5));
        }

        [Test]
        public void TheFirstStoneShapeIsReadyInTimeOnASlowMachineToo()
        {
            Assert.AreEqual(GroundView.StoneMs, GroundView.StoneBudget(false, 0.5), 1e-9, "a new one while the old one serves: never more than a little");
            Assert.GreaterOrEqual(GroundView.StoneBudget(true, 1 / 60.0), GroundView.StoneMs);
            foreach (double frame in new[] { 1 / 60.0, 1 / 30.0, 1 / 10.0, 0.3 })   // a machine that is four times as slow: two seconds of work
                Assert.LessOrEqual(2000.0 / GroundView.StoneBudget(true, frame) * frame, 10.01, "seconds, at " + frame + " s a frame");
        }
    }
}
