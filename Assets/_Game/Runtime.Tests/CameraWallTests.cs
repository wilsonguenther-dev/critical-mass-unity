using System;
using CriticalMass.Runtime.Camera;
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
        public void AHighWallBehindHimBringsItForwardAndItStaysLevel(double gap)
        {
            StoneShape wall = Wall(5, Z + gap, 35, Z + gap + 3, 8);
            GroundFollow f = Settled(wall);
            Assert.Less(f.CamZ, Z + gap, "in front of the wall");
            Assert.IsFalse(wall.Touches(f.CamX, f.CamY, f.CamZ, 0.15));
            Assert.LessOrEqual(f.Pitch, FollowCamera.ThirdPitch + GroundFollow.BodyPitch - FollowCamera.ThirdPitch, "never down on his head");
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

        [Test]
        public void RunningFromAWallAndAlongItHeStaysInThePicture()
        {
            StoneShape wall = Wall(2, 21, 38, 24, 8);
            foreach ((double vx, double vz) in new[] { (0.0, -5.5), (5.5, 0.0), (-5.5, 0.0) })
            {
                var f = new GroundFollow();
                double x = X, z = 20.5;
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
                    Assert.IsFalse(wall.Touches(f.CamX, f.CamY, f.CamZ, 0.05), $"in the stone, frame {i}");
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
        public void APostBehindHimIsPassedAtTheSide()
        {
            GroundFollow f = Settled(Wall(19.6, 21.5, 20.4, 22.3, 5));
            Assert.Greater(f.Dist, 3, "there is room beside it");
            Assert.Greater(Math.Abs(f.CamX - X), 0.5);
        }

        [Test]
        public void TurningPastACornerItIsNeverInTheStoneAndNeverLeaps()
        {
            StoneShape tower = Wall(17, 21.5, 19, 24, 9);
            var f = new GroundFollow();
            double last = -1;
            for (int i = 0; i < 480; i++)
            {
                f.SetYaw(i * 1.5);
                f.SetPitch(FollowCamera.ThirdPitch, FollowCamera.ThirdMinPitch, FollowCamera.ThirdMaxPitch);
                f.Step(At(tower, X, Z, i == 0));
                Assert.IsFalse(tower.Touches(f.CamX, f.CamY, f.CamZ, 0.05), $"frame {i}");
                if (last >= 0) Assert.Less(Math.Abs(f.Dist - last), 2.2, $"frame {i}: over the stone at most");
                last = f.Dist;
            }
        }

        [Test]
        public void ItIsBackInTheOpenWithinTwoSeconds()
        {
            StoneShape wall = Wall(5, 21, 35, 24, 8);
            GroundFollow f = Settled(wall);
            Assert.Less(f.Dist, 1.5);
            var open = new StoneShape(40, 40);
            for (int i = 0; i < 120; i++)
            {
                f.SetYaw(0);
                f.SetPitch(FollowCamera.ThirdPitch, FollowCamera.ThirdMinPitch, FollowCamera.ThirdMaxPitch);
                f.Step(At(open));
            }
            Assert.Greater(f.Dist, 4);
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
