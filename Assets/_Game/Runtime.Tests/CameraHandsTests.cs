using System;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Menus;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>
    /// The third-person camera in the player's hands (a first-time player, 2026-12-31): his hand turns it at once and wins, and it comes
    /// round behind a walk ahead with a stick slowly, without a jerk, and not at all with keys, sideways, in a fight or against a wall.
    /// </summary>
    public sealed class CameraHandsTests
    {
        const double Dt = 1 / 60.0;
        static readonly double[] At = { 0.25, 0.5, 1 };

        static HandsInput Walk(double angle, double want) => new HandsInput { Dt = Dt, Stick = true, MoveHeld = true, Going = true, MoveAngle = angle, Want = want };

        static double Run(CameraHands h, HandsInput f, double seconds)
        {
            double from = h.Yaw;
            for (int i = 0; i < (int)Math.Round(seconds / Dt); i++) h.Step(f);
            return GroundCamera.DeltaAngle(from, h.Yaw);
        }

        static CameraHands Fresh(double yaw = 0)
        {
            var h = new CameraHands();
            h.Reset(yaw);
            return h;
        }

        // ---------------------------------------------------------------- the curve

        [TestCase(45, 10, 35, 44)]
        [TestCase(90, 18, 68, 88)]
        [TestCase(180, 18, 88, 172)]
        public void AskedForTheCameraIsBehindHimWithinASecond(double turn, double quarter, double half, double whole)
        {
            foreach (double fps in new[] { 30.0, 60.0, 144.0 })
            {
                double[] got = CameraHands.Curve(turn, At, false, 1, fps, true);
                string says = $"{turn} at {fps}: {got[0]:0} {got[1]:0} {got[2]:0}";
                Assert.GreaterOrEqual(got[0], quarter, says);
                Assert.GreaterOrEqual(got[1], half, says);
                Assert.GreaterOrEqual(got[2], whole, says);
                Assert.LessOrEqual(got[2], turn + 1e-6, says + ": never past it");
                Assert.Less(got[0], turn * 0.75, says + ": and not at a stroke");
            }
        }

        [Test]
        public void ItNeverJerksAndNeverPassesItsMark()
        {
            foreach (double turn in new[] { 20.0, 45, 60, -45 })
            {
                CameraHands h = Fresh();
                double last = 0, left = Math.Abs(turn);
                for (int i = 0; i < 300; i++)
                {
                    h.Step(Walk(turn, turn));
                    Assert.LessOrEqual(Math.Abs(h.Rate), CameraHands.StickRate + 1e-6, "slowly");
                    Assert.LessOrEqual(Math.Abs(h.Rate - last), 10, $"{turn}: the rate changes in steps nobody sees");
                    last = h.Rate;
                    double now = Math.Abs(turn) - Math.Abs(GroundCamera.DeltaAngle(0, h.Yaw));
                    Assert.LessOrEqual(now, left + 1e-6, $"{turn}: always toward him");
                    Assert.GreaterOrEqual(now, -1e-6, $"{turn}: never past");
                    left = now;
                }
                Assert.Less(left, 1);
            }
        }

        [TestCase(0)]
        [TestCase(45)]
        [TestCase(90)]
        [TestCase(-90)]
        [TestCase(180)]
        public void WithKeysNothingButHisHandTurnsIt(double angle)
        {
            CameraHands h = Fresh();
            HandsInput f = Walk(angle, angle);
            f.Stick = false;
            Assert.AreEqual(0, Run(h, f, 5), 1e-9);
            f.LookYaw = 3;
            h.Step(f);
            Assert.AreEqual(3, h.Yaw, 1e-9);
        }

        [TestCase(90)]
        [TestCase(-120)]
        [TestCase(180)]
        public void WithAStickAWalkToTheSideOrBackIsNotATurnEither(double angle) => Assert.AreEqual(0, Run(Fresh(), Walk(angle, angle), 5), 1e-9);

        [Test]
        public void AFasterCameraSpeedAlsoBringsItRoundSooner()
        {
            double[] slow = CameraHands.Curve(90, At, false, 0.5, 60, true), fast = CameraHands.Curve(90, At, false, 2.5, 60, true), normal = CameraHands.Curve(90, At, false, 1, 60, true);
            Assert.Less(slow[1], normal[1]);
            Assert.Less(normal[1], fast[1]);
            Assert.Greater(slow[2], 80, "slow is still behind him in a second");
        }

        // ---------------------------------------------------------------- his hand

        [Test]
        public void HisHandTurnsItAtOnceAndByExactlySoMuchWalkingOrStandingOrFighting()
        {
            foreach (HandsInput f in new[] { new HandsInput { Dt = Dt }, Walk(0, 0), Walk(90, 90), new HandsInput { Dt = Dt, MoveHeld = true, Going = true, Hold = true } })
            {
                CameraHands h = Fresh();
                HandsInput g = f;
                g.LookYaw = 7;
                h.Step(g);
                Assert.AreEqual(7, GroundCamera.DeltaAngle(0, h.Yaw), 1e-9);
                Assert.IsTrue(h.Steers);
            }
        }

        [Test]
        public void HisHandStopsATurnOnItsWayAndTheCameraComesBackSoftly()
        {
            CameraHands h = Fresh();
            Run(h, Walk(45, 45), 0.3);
            HandsInput f = Walk(45, 45);
            f.LookYaw = -4;
            double was = h.Yaw;
            for (int i = 0; i < 10; i++) h.Step(f);
            Assert.AreEqual(-40, GroundCamera.DeltaAngle(was, h.Yaw), 1e-6, "his hand and nothing else");
            was = h.Yaw;
            Assert.AreEqual(0, Run(h, Walk(45, 45), CameraHands.AfterHand - 0.05), 1e-6, "it waits a moment");
            double first = Run(h, Walk(45, 45), 0.25), rate = Math.Abs(h.Rate);
            Assert.Less(Math.Abs(first), 15, "softly");
            Run(h, Walk(45, 45), 5);
            Assert.AreEqual(0, GroundCamera.DeltaAngle(h.Yaw, 45), 1, "and is behind him again");
            Assert.Less(rate, CameraHands.StickRate);
        }

        [Test]
        public void WhoSteersByHandMayStrafeWithTheKeys()
        {
            CameraHands h = Fresh();
            HandsInput f = Walk(90, 90);
            f.Stick = false;
            f.LookYaw = 2;
            h.Step(f);
            f.LookYaw = 0;
            Assert.AreEqual(0, Run(h, f, 6), 1e-6);
        }

        [Test]
        public void AHandThatOnlyRestsOnTheTrackpadDoesNotStopTheFollow()
        {
            CameraHands h = Fresh();
            for (int i = 0; i < 180; i++)
            {
                HandsInput f = Walk(45, 45);
                if (i % 20 == 0) f.LookYaw = 0.14;
                h.Step(f);
            }
            Assert.Greater(GroundCamera.DeltaAngle(0, h.Yaw), 40);
        }

        [Test]
        public void ASlowTurnOfTheHandCounts()
        {
            CameraHands h = Fresh();
            HandsInput f = Walk(90, 90);
            f.LookYaw = 0.14;
            for (int i = 0; i < 30; i++) h.Step(f);
            Assert.IsTrue(h.Steers, "a pixel a frame, half a second long, is his hand");
        }

        [Test]
        public void AskedForItComesBehindHimAtOnceEvenInAFightAndHisHandStillWins()
        {
            CameraHands h = Fresh();
            HandsInput f = Walk(90, 90);
            f.Hold = f.EnemyAhead = true;
            Run(h, f, 1);
            Assert.AreEqual(0, h.Yaw, 1e-9);
            h.Behind();
            Assert.Greater(Run(h, f, 0.5), 75);
            Run(h, f, 1);
            Assert.AreEqual(90, h.Yaw, 1.01);
            f.Want = 180;
            Assert.AreEqual(0, Run(h, f, 1), 1, "once: the fight's rule is back");
            h.Behind();
            f.LookYaw = 3;
            h.Step(f);
            f.LookYaw = 0;
            Assert.AreEqual(0, Run(h, f, 1), 1e-6, "his hand called it off");
        }

        // ---------------------------------------------------------------- when it stays

        [Test]
        public void ItStaysWhenHeStandsTapsFightsOrIsStoppedByAWall()
        {
            CameraHands h = Fresh();
            Assert.AreEqual(0, Run(h, new HandsInput { Dt = Dt }, 2), 1e-9, "standing");
            Run(h, Walk(45, 45), 0.1);
            Assert.AreEqual(0, Run(h, Walk(0, 0), 1), 1e-9, "a tap to the side");
            HandsInput f = Walk(45, 45);
            f.Hold = true;
            Assert.AreEqual(0, Run(h, f, 3), 1e-9, "a fight");
            f = Walk(45, 45);
            f.Going = false;
            Assert.AreEqual(0, Run(Fresh(), f, 3), 1e-9, "a wall");
        }

        [Test]
        public void BeforeAnEnemyASlantingWalkIsNotATurnUntilHeGoesOn()
        {
            CameraHands h = Fresh();
            HandsInput f = Walk(45, 45);
            f.EnemyAhead = true;
            Assert.AreEqual(0, Run(h, f, CameraHands.StrafeSeconds - 0.1), 1e-9);
            Assert.Greater(Math.Abs(Run(h, f, 2)), 30, "walking away, he sees where he goes");
        }

        [Test]
        public void ATurnCalledOffRunsOutAndDoesNotStopAtAStroke()
        {
            CameraHands h = Fresh();
            Run(h, Walk(45, 45), 0.5);
            double rate = h.Rate;
            Assert.Greater(rate, 20);
            HandsInput f = Walk(45, 45);
            f.Hold = true;
            h.Step(f);
            Assert.Greater(h.Rate, rate * 0.6);
            Run(h, f, 0.6);
            Assert.AreEqual(0, h.Rate, 1e-9);
        }

        [Test]
        public void APauseHoldsItAndHisHandStillTurnsIt()
        {
            CameraHands h = Fresh();
            h.Step(new HandsInput { Dt = 0, MoveHeld = true, Going = true, MoveAngle = 90, Want = 90 });
            Assert.AreEqual(0, h.Yaw, 1e-9);
            h.Step(new HandsInput { Dt = 0, LookYaw = 5 });
            Assert.AreEqual(5, h.Yaw, 1e-9);
        }

        // ---------------------------------------------------------------- the keys mean what the screen shows

        [Test]
        public void AHeldDirectionGoesStraightOnWhileTheCameraComesRoundAndTheNextOneIsReadFromTheScreen()
        {
            var b = new MoveBasis();
            Assert.AreEqual(0, b.Press(true, 90, 0), "D, seen from a camera that looks along 0");
            Assert.AreEqual(0, b.Press(true, 90, 50), "it comes round: he goes straight on");
            Assert.AreEqual(0, b.Press(true, 75, 90), "a stick that wanders a little");
            Assert.AreEqual(90, b.Press(true, 0, 90), "now W: ahead on the screen he sees");
            b.Turn(20);
            Assert.AreEqual(110, b.Press(true, 0, 110), "his hand turns his path with the camera");
            b.Press(false, 0, 200);
            Assert.AreEqual(200, b.Yaw, "let go: the camera's own");
            b.Press(true, 180, 10);
            Assert.AreEqual(10, b.Press(true, -179, 60), "back is back from either side");
        }

        [Test]
        public void ASmallTouchDuringASidewaysRunDoesNotThrowHimOffHisPath()
        {
            var b = new MoveBasis();
            b.Press(true, 90, 0);
            b.Press(true, 90, 90);   // the camera is behind him
            b.Turn(3);
            Assert.AreEqual(3, b.Press(true, 90, 93), 1e-9, "three degrees, not ninety");
        }

        [Test]
        public void MovesPointWhereTheKeysDo()
        {
            Assert.AreEqual(0, GroundView.MoveAngle(0, 1), 1e-9);
            Assert.AreEqual(90, GroundView.MoveAngle(1, 0), 1e-9);
            Assert.AreEqual(-90, GroundView.MoveAngle(-1, 0), 1e-9);
            Assert.AreEqual(180, Math.Abs(GroundView.MoveAngle(0, -1)), 1e-9);
            foreach (double yaw in new[] { 0.0, 70, 135, 300 })
                foreach (double angle in new[] { 0.0, 45, 90, 180, -90 })
                {
                    double r = angle * Math.PI / 180;
                    GroundCamera.CameraRelativeMove(Math.Sin(r), Math.Cos(r), yaw, out double x, out double z);
                    Assert.AreEqual(0, GroundCamera.DeltaAngle(yaw + angle, GroundCamera.YawToward(0, 0, x, z, 0)), 1e-6, "the camera aims behind the very way the sim moves him");
                }
        }

        // ---------------------------------------------------------------- keys, words, settings

        [Test]
        public void TheTwoKeysAreFreeInTheGamesOwnLayout()
        {
            InputActionMap map = ControlBindings.Map(InputSystem.actions);
            if (map == null) Assert.Ignore("no project-wide actions in this run");
            foreach (InputBinding b in map.bindings)
            {
                Assert.AreNotEqual(GroundView.TurnLeftPath, b.path, b.action);
                Assert.AreNotEqual(GroundView.TurnRightPath, b.path, b.action);
            }
        }

        [Test]
        public void TheControlsPageSaysHowToLookAroundUnderMove()
        {
            string[] lines = ControlsCard.LineLabels;
            CollectionAssert.AreEqual(new[] { "Move", "Look around", "Camera behind you", "Change view" }, new[] { lines[0], lines[1], lines[2], lines[3] });
            CollectionAssert.Contains(ControlsCard.Describe(ControlsCard.Col.Mouse), "Look around: MOUSE");
            CollectionAssert.Contains(ControlsCard.Describe(ControlsCard.Col.Mouse), "Camera behind you: MIDDLE CLICK");
            CollectionAssert.Contains(ControlsCard.Describe(ControlsCard.Col.Pad), "Look around: " +
                ControlsCard.PadLookWords(CriticalMass.Runtime.Menu.GameSettings.CameraView != CriticalMass.Runtime.Camera.CameraView.TopDown));
            StringAssert.StartsWith("HOLD ", ControlsCard.PadLookWords(false), "from above a controller holds the right stick's press to look");
            Assert.AreEqual("R STICK", ControlsCard.PadLookWords(true), "behind the fighter the right stick turns the camera");
        }

        [Test]
        public void AKeyTapIsASmallStepAndAHoldASteadyTurn()
        {
            Assert.Less(CameraHands.KeyRate(0) * 0.08, 8, "a tap");
            Assert.AreEqual(CameraHands.KeyDegPerSec, CameraHands.KeyRate(1), 1e-9);
            Assert.Less(CameraHands.KeyRate(0.1), CameraHands.KeyRate(0.2));
        }

        [Test]
        public void ThePromptNamesTheDeviceInHisHandUntilHeHasTurnedItOnce()
        {
            Assert.AreEqual(CameraTurnHint.WithStick, CameraTurnHint.Words(ControlDevice.Gamepad, false, true));
            Assert.AreEqual(CameraTurnHint.WithMouse, CameraTurnHint.Words(ControlDevice.KeyboardMouse, false, true));
            Assert.AreEqual(CameraTurnHint.WithKeys, CameraTurnHint.Words(ControlDevice.KeyboardMouse, true, true));
            Assert.AreEqual(CameraTurnHint.WithMouse, CameraTurnHint.Words(ControlDevice.KeyboardMouse, true, false), "his layout uses the two keys for something else");
            bool had = CmPrefs.HasKey(CameraTurnHint.PrefKey);
            int old = CmPrefs.GetInt(CameraTurnHint.PrefKey, 0);
            try
            {
                CmPrefs.DeleteKey(CameraTurnHint.PrefKey);
                CameraTurnHint.Forget();
                CameraTurnHint.Note(10);
                CameraTurnHint.Note(-10);
                Assert.IsFalse(CameraTurnHint.Done);
                Assert.IsFalse(CameraTurnHint.Due, "nobody plays in third person here");
                CameraTurnHint.Note(CameraTurnHint.LearnDeg);
                Assert.IsTrue(CameraTurnHint.Done);
                CameraTurnHint.Forget();
                Assert.IsTrue(CameraTurnHint.Done, "remembered");
                CmPrefs.DeleteKey(CameraTurnHint.PrefKey);
                CameraTurnHint.Forget();
                CameraTurnHint.Showed(CameraTurnHint.ShowSeconds - 1);
                Assert.IsTrue(CameraTurnHint.Fresh);
                CameraTurnHint.Showed(1);
                Assert.IsFalse(CameraTurnHint.Fresh, "he never turned it: the words go all the same");
                Assert.IsFalse(CameraTurnHint.Done, "but he has not learned it: the next player is told");
                CameraTurnHint.Forget();
                Assert.IsTrue(CameraTurnHint.Fresh);
            }
            finally
            {
                if (had) CmPrefs.SetInt(CameraTurnHint.PrefKey, old); else CmPrefs.DeleteKey(CameraTurnHint.PrefKey);
                CameraTurnHint.Forget();
            }
        }

        [Test]
        public void TheCameraSpeedGoesRoundItsFourWordsAndBack()
        {
            bool had = CmPrefs.HasKey(GameSettings.CameraSensKey);
            int old = CmPrefs.GetInt(GameSettings.CameraSensKey, 100);
            try
            {
                CmPrefs.DeleteKey(GameSettings.CameraSensKey);
                Assert.AreEqual("NORMAL", PauseMenu.SpeedText());
                foreach (string next in new[] { "FAST", "VERY FAST", "SLOW", "NORMAL" })
                {
                    PauseMenu.StepSpeed();
                    Assert.AreEqual(next, PauseMenu.SpeedText());
                }
                Assert.AreEqual(1f, GameSettings.CameraSensitivity, 1e-6);
            }
            finally { if (had) CmPrefs.SetInt(GameSettings.CameraSensKey, old); else CmPrefs.DeleteKey(GameSettings.CameraSensKey); }
        }
    }
}
