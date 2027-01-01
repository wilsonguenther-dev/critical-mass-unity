using System.Linq;
using CriticalMass.Runtime.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>A -hands run: the command reader, the clock that stands still, and the flag.</summary>
    public sealed class HandsTests
    {
        static HandsCommand Do(string list) => HandsCommand.Parse("step\ndo " + list);

        [Test]
        public void A_list_is_read_piece_by_piece()
        {
            HandsCommand c = HandsCommand.Parse("step\nshots 2\nwide 640\ndo w+lmb look:200,-30 1.5; 1 0.5; 2");
            Assert.IsNull(c.Problem);
            Assert.AreEqual(HandsCommand.Kind.Step, c.What);
            Assert.AreEqual(2, c.Shots);
            Assert.AreEqual(640, c.Wide);
            Assert.AreEqual(3, c.Pieces.Count);
            CollectionAssert.AreEqual(new[] { Key.W }, c.Pieces[0].Keys);
            CollectionAssert.AreEqual(new[] { MouseButton.Left }, c.Pieces[0].Buttons);
            Assert.AreEqual(new Vector2(200, -30), c.Pieces[0].Look);
            CollectionAssert.AreEqual(new[] { Key.Digit1 }, c.Pieces[1].Keys, "1 0.5 is the key 1 for half a second");
            Assert.AreEqual(0, c.Pieces[2].Keys.Count, "a number alone is a wait");
            Assert.AreEqual(4.0, c.Seconds, 1e-9);
        }

        [Test]
        public void A_tap_presses_and_lets_go_and_lasts_as_long_as_it_says()
        {
            HandsCommand c = Do("w 1; w tap:e 1");
            Assert.IsNull(c.Problem);
            Assert.AreEqual(2.0, c.Seconds, 1e-9);
            HandsPiece press = c.Pieces.Single(p => p.Keys.Contains(Key.E));
            Assert.AreEqual(HandsCommand.TapSeconds, press.Seconds, 1e-9);
            Assert.IsTrue(c.Pieces.All(p => p.Keys.Contains(Key.W)), "the other key stays held");
            Assert.IsFalse(c.Pieces[c.Pieces.Count - 1].Keys.Contains(Key.E));
        }

        [Test]
        public void The_same_key_tapped_twice_is_let_go_between()
        {
            HandsCommand c = Do("tap:e; tap:e; e 1; tap:e");
            bool down = false;
            int presses = 0;
            foreach (HandsPiece p in c.Pieces)
            {
                bool now = p.Keys.Contains(Key.E);
                if (now && !down) presses++;
                down = now;
            }
            Assert.AreEqual(4, presses);
        }

        [Test]
        public void A_click_goes_to_its_place_before_it_presses()
        {
            HandsCommand c = Do("click:480,270");
            Assert.AreEqual(new Vector2(480, 270), c.Pieces[0].Point);
            Assert.AreEqual(0, c.Pieces[0].Buttons.Count);
            Assert.AreEqual(1, c.Pieces.Count(p => p.Buttons.Contains(MouseButton.Left)));
        }

        [Test]
        public void The_controller()
        {
            HandsPiece p = Do("pad:a,lb ls:0,1 rt:0.5 1").Pieces[0];
            Assert.IsTrue(p.UsesPad);
            CollectionAssert.AreEqual(new[] { GamepadButton.South, GamepadButton.LeftShoulder }, p.Pad);
            Assert.AreEqual(Vector2.up, p.LeftStick);
            Assert.AreEqual(0.5f, p.RightTrigger);
        }

        [TestCase("")]
        [TestCase("jump\ndo w 1")]
        [TestCase("step")]
        [TestCase("step\ndo w")]
        [TestCase("step\ndo badkey 1")]
        [TestCase("step\ndo look:5 1")]
        [TestCase("step\ndo w 0")]
        [TestCase("step\ndo w NaN")]
        [TestCase("step\ndo w 100; w 100")]
        [TestCase("step\nshots 30\ndo w 100")]
        [TestCase("camera\nview at:1,2")]
        [TestCase("camera\nview nowhere")]
        public void What_makes_no_sense_says_why(string text) => Assert.IsNotEmpty(HandsCommand.Parse(text).Problem);

        [Test]
        public void The_free_camera()
        {
            HandsView v = HandsCommand.Parse("camera\nview at:fighter:12 from:1,2,-3 fov:30 turn:8 radius:9").View;
            Assert.AreEqual("fighter", v.Target);
            Assert.AreEqual(12, v.Fighter);
            Assert.AreEqual(new Vector3(1, 2, -3), v.From);
            Assert.AreEqual(8, v.Turn);
            Assert.AreEqual("kaiju", HandsCommand.Parse("camera\nview at:egg").View.Target);
        }

        [Test]
        public void The_clock_does_not_notice_a_stop()
        {
            var t = new HeldTime();
            t.Frame(10);
            t.Frame(10.02);
            Assert.AreEqual(10.02, t.Now, 1e-9);
            t.Resume();          // stood still for five minutes
            t.Frame(310);
            Assert.AreEqual(HeldTime.Step, t.Dt, 1e-12);
            Assert.AreEqual(10.02 + HeldTime.Step, t.Now, 1e-9);
            t.Frame(310.01);
            Assert.AreEqual(0.01, t.Dt, 1e-9);
        }

        [Test]
        public void Frozen_frames_last_almost_nothing_but_never_nothing()
        {
            var t = new HeldTime();
            t.Frame(1);
            t.Freeze();
            for (int i = 1; i <= 1000; i++) t.Frame(1 + i);
            Assert.Greater(t.Dt, 0);
            Assert.AreEqual(1, t.Now, 0.001);
            t.Thaw();
            t.Frame(2000);
            Assert.AreEqual(HeldTime.Step, t.Dt, 1e-12);
        }

        [Test]
        public void A_place_on_the_picture_is_that_place_in_the_window()
        {
            Assert.AreEqual(new Vector2(960, 539), HandsDevices.ToWindow(new Vector2(480, 270), 960, 1920, 1080));
            Assert.AreEqual(new Vector2(0, 1079), HandsDevices.ToWindow(Vector2.zero, 960, 1920, 1080));
        }

        [Test]
        public void The_flag_needs_a_folder_that_is_there()
        {
            Assert.AreEqual("/r", PlayerHands.FolderOf(new[] { "game", "-HANDS", "/r" }, _ => true, out _));
            Assert.IsNull(PlayerHands.FolderOf(new[] { "game" }, _ => true, out string none));
            Assert.IsNull(none);
            Assert.IsNull(PlayerHands.FolderOf(new[] { "game", "-hands", "/r" }, _ => false, out string gone));
            Assert.IsNotNull(gone);
            Assert.IsNull(PlayerHands.FolderOf(new[] { "game", "-hands", "-x" }, _ => true, out _));
        }

        [Test]
        public void Off_the_clock_is_the_engines()
        {
            Assert.IsFalse(PlayClock.On);
            Assert.IsFalse(PlayClock.Frozen);
            Assert.IsFalse(WindowFocus.Ignored);
        }
    }
}
