using System;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.View.Dressing;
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
    }
}
