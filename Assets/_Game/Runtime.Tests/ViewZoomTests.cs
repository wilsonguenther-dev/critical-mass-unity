using System;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Input;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>The player's own distance in the view from above (Camera/ViewZoom): its ends, its steps, its glide, who has the wheel, what a
    /// fighter's height and the ground on the screen become, and that the pointer means the place it is on at every distance.</summary>
    [TestFixture]
    public sealed class ViewZoomTests
    {
        const double Pitch = GameplayCamera.PitchDeg * Math.PI / 180, Half = GameplayCamera.FovDeg * Math.PI / 360, Wide = 16.0 / 9;

        [TearDown]
        public void Back() => ViewZoom.Override = null;

        [Test]
        public void ItWaitsForTheOwnersYes()
        {
            Assert.IsFalse(ViewZoom.Default);
            ViewZoom.Override = false;
            Assert.AreEqual(1f, ViewZoom.Now);
        }

        [Test]
        public void TheMiddleIsTodaysDistanceAndBothEndsAreFixed()
        {
            Assert.AreEqual(1, ViewZoom.Factor(0), 0);
            Assert.AreEqual(1.3, ViewZoom.Factor(1), 1e-12);
            Assert.AreEqual(1 / 1.3, ViewZoom.Factor(-1), 1e-12);
            Assert.AreEqual(ViewZoom.Factor(1), ViewZoom.Factor(7), 0);
            double p = 0;
            for (int i = 0; i < 50; i++) p = ViewZoom.Moved(p, 1);
            Assert.AreEqual(1, p);
            for (int i = 0; i < 50; i++) p = ViewZoom.Moved(p, -1);
            Assert.AreEqual(-1, p);
        }

        [Test]
        public void TheWayBackAlwaysRestsOnTheMiddle()
        {
            Assert.AreEqual(0, ViewZoom.Moved(0.1, -1), 0);
            Assert.AreEqual(0, ViewZoom.Moved(-0.2, 1), 0);
            double p = 1;
            for (int i = 0; i < ViewZoom.Notches; i++) p = ViewZoom.Moved(p, -1);
            Assert.AreEqual(0, p, 0);
            p = 0.005;
            for (int i = 0; i < 3; i++) p = ViewZoom.Moved(p, -0.05);
            Assert.Less(p, 0, "a trackpad's small parts pass it");
        }

        [Test]
        public void OneButtonGoesRound()
        {
            Assert.AreEqual(1, ViewZoom.NextStop(0));
            Assert.AreEqual(-1, ViewZoom.NextStop(1));
            Assert.AreEqual(0, ViewZoom.NextStop(-1));
        }

        [Test]
        public void EveryMouseCountsOneNotchAsOne()
        {
            Assert.AreEqual(1, ViewZoom.WheelNotches(120));
            Assert.AreEqual(-1, ViewZoom.WheelNotches(-1));
            Assert.AreEqual(1, ViewZoom.WheelNotches(3));
            Assert.AreEqual(0.1, ViewZoom.WheelNotches(0.1), 1e-12);
        }

        [Test]
        public void ItGlidesWithoutAJumpOrASwingAtAnyFrameRate()
        {
            foreach (int fps in new[] { 30, 60, 144 })
            {
                double at = 0, v = 0, last = 0, most = 0;
                int settled = -1;
                for (int i = 0; i < fps; i++)
                {
                    ViewZoom.Ease(ref at, ref v, 1, 1.0 / fps);
                    Assert.GreaterOrEqual(at, last, "never back");
                    Assert.LessOrEqual(at, 1, "never past the end");
                    most = Math.Max(most, at - last);
                    last = at;
                    if (settled < 0 && at > 0.99) settled = i + 1;
                }
                Assert.AreEqual(1, at, 0, "it arrives");
                Assert.Less(settled / (double)fps, 0.55, fps + " fps");
                if (fps >= 60) Assert.Less(most, 0.1, "no jump at " + fps);
            }
        }

        [Test]
        public void TheWheelHasOneOwner()
        {
            foreach (InputContextKind k in new[] { InputContextKind.Play, InputContextKind.MapOpen, InputContextKind.Spectating, InputContextKind.PadBoard })
            {
                Assert.IsFalse(ViewZoom.OwnsWheel(k, true), "the Builder's tools");
                Assert.AreEqual(k == InputContextKind.Play, ViewZoom.OwnsWheel(k, false));
                Assert.AreEqual(k == InputContextKind.Play, ViewZoom.OwnsPad(k, true));
                Assert.IsFalse(ViewZoom.OwnsPad(k, false), "the HUD cursor has it");
            }
        }

        // ---- the picture, worked out by hand: u on the ground toward the top of the screen and to the right, heights up

        /// <summary>Where a place is on a 1920 x 1080 screen, from its middle. up = toward the top of the screen from the look target.</summary>
        static (double X, double Y) Seen(double f, double right, double high, double up)
        {
            double d = GameplayCamera.Distance * f, dy = high - d * Math.Sin(Pitch), dz = up + d * Math.Cos(Pitch);
            double deep = dz * Math.Cos(Pitch) - dy * Math.Sin(Pitch), k = 540 / Math.Tan(Half);
            return (right * k / deep, (dz * Math.Sin(Pitch) + dy * Math.Cos(Pitch)) * k / deep);
        }

        static double Tall(double f) => Seen(f, 0, 2, -GameplayCamera.ScreenUpOffset * f).Y - Seen(f, 0, 0, -GameplayCamera.ScreenUpOffset * f).Y;

        static double Ground(double f)
        {
            double h = GameplayCamera.Distance * f * Math.Sin(Pitch), top = h / Math.Tan(Pitch - Half), low = h / Math.Tan(Pitch + Half);
            double a = h / Math.Sin(Pitch - Half), b = h / Math.Sin(Pitch + Half);
            return (a + b) * Math.Sin(Half) * Wide * (top - low);
        }

        [Test]
        public void AFighterStaysReadableAndTheMapStaysUnseen()
        {
            double near = Tall(ViewZoom.Factor(-1)), middle = Tall(1), far = Tall(ViewZoom.Factor(1)), map = 112 * 72;
            Console.WriteLine($"fighter {near:0} / {middle:0} / {far:0} px; ground {Ground(ViewZoom.Factor(-1)):0} / {Ground(1):0} / {Ground(ViewZoom.Factor(1)):0} u2 of {map}");
            Assert.AreEqual(85, middle, 1);
            Assert.GreaterOrEqual(far, 60);
            Assert.Less(Ground(ViewZoom.Factor(1)) / map, 0.125, "an eighth of the map at the most");
        }

        [Test]
        public void HeStandsAtTheSamePlaceOnTheScreen()
        {
            double want = Seen(1, 0, 0, -GameplayCamera.ScreenUpOffset).Y;
            foreach (double p in new[] { -1, -0.5, 0.5, 1 })
            {
                var f = new CameraFollowInput { Scale = ViewZoom.Factor(p) };
                Assert.AreEqual(want, Seen(f.Scale, 0, 0, -f.UpOffset).Y, 1e-9);
            }
            Assert.AreEqual(GameplayCamera.ScreenUpOffset, new CameraFollowInput().UpOffset, 0, "left alone it is today's");
        }

        [Test]
        public void TheFollowTakesTheScale()
        {
            var at = new CameraFollowInput { Dt = 1.0 / 60, HumanX = 5, HumanZ = 5, MinX = -100, MaxX = 100, MinZ = -100, MaxZ = 100, Scale = 1.3 };
            var f = new CameraFollow(0, 1);
            f.Step(at);
            Assert.AreEqual(5 + 2.6, f.SZ.X, 1e-9);
            f.CutTo(at);
            Assert.AreEqual(5 + 2.6, f.SZ.X, 1e-9);
        }

        [Test]
        public void ThePointerMeansThePlaceItIsOnAtEveryDistance()
        {
            foreach (double p in new[] { -1, -0.4, 0, 0.6, 1 })
                foreach (double high in new[] { 0, 1.5 })
                    for (double right = -5; right <= 5; right += 2.5)
                        for (double up = -4; up <= 6; up += 2)
                        {
                            double f = ViewZoom.Factor(p), d = GameplayCamera.Distance * f, k = Math.Tan(Half) / 540;
                            (double x, double y) = Seen(f, right, high, up);
                            // the line through that pixel, from the lens down to the ground he stands on
                            double fy = -Math.Sin(Pitch) + y * k * Math.Cos(Pitch), fz = Math.Cos(Pitch) + y * k * Math.Sin(Pitch);
                            double t = (high - d * Math.Sin(Pitch)) / fy;
                            Assert.AreEqual(right, x * k * t, 1e-9);
                            Assert.AreEqual(up, -d * Math.Cos(Pitch) + fz * t, 1e-9);
                        }
        }

        [Test]
        public void TheKickKeepsItsSizeOnTheScreen()
        {
            ViewZoom.Override = false;
            Assert.AreEqual(GameplayCamera.Distance, CameraShake.FocusDistance(), 1e-9);
        }
    }
}
