using System.Collections;
using CriticalMass.Runtime.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace CriticalMass.Runtime.PlayTests
{
    /// <summary>A -hands run: the virtual devices press what the list says, and time stands still and goes on.</summary>
    public sealed class HandsPlayTests
    {
        [UnityTest]
        public IEnumerator The_devices_press_hold_and_let_go()
        {
            Keyboard before = Keyboard.current;
            var hands = new HandsDevices();
            try
            {
                HandsPiece p = HandsCommand.Parse("step\ndo w+lmb look:100,0 1").Pieces[0];
                hands.Begin(p);
                hands.Feed(0, 0.5, 960);
                yield return null;
                Assert.IsTrue(Keyboard.current.wKey.isPressed);
                Assert.IsTrue(Mouse.current.leftButton.isPressed);
                Assert.IsFalse(hands.HasPad, "no controller before it is used");
                yield return null;
                Assert.IsTrue(Keyboard.current.wKey.isPressed, "still held");
                hands.Begin(HandsCommand.Parse("step\ndo pad:a ls:0,1 1").Pieces[0]);
                hands.Feed(0, 0.1, 960);
                yield return null;
                Assert.IsFalse(Keyboard.current.wKey.isPressed);
                Assert.IsTrue(Gamepad.current.buttonSouth.isPressed);
                Assert.Greater(Gamepad.current.leftStick.ReadValue().y, 0.9f);
                hands.Release();
                yield return null;
                Assert.IsFalse(Gamepad.current.buttonSouth.isPressed);
            }
            finally { hands.Dispose(); }
            if (before != null) Assert.IsTrue(before.enabled, "the computer's own keyboard works again");
        }

        [UnityTest]
        public IEnumerator Time_stands_still_and_goes_on()
        {
            float scale = Time.timeScale;
            PlayClock.TurnOn();
            try
            {
                yield return null;
                PlayClock.Freeze();
                yield return null;
                double at = PlayClock.Now;
                float game = Time.time;
                for (int i = 0; i < 20; i++) yield return null;
                Assert.AreEqual(at, PlayClock.Now, 0.001);
                Assert.AreEqual(game, Time.time, 0.001f);
                PlayClock.Thaw();
                PlayClock.Resume();
                for (int i = 0; i < 5; i++) { yield return new WaitForEndOfFrame(); PlayClock.FrameDone(); }
                Assert.Greater(PlayClock.Now, at);
                Assert.Less(PlayClock.Now, at + 2);
                Assert.Greater(Time.time, game);
            }
            finally { PlayClock.TurnOff(); }
            Assert.AreEqual(scale, Time.timeScale);
            Assert.AreEqual(0f, Time.captureDeltaTime);
        }
    }
}
