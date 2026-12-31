using System;
using System.Collections;
using CriticalMass.Runtime.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CriticalMass.Runtime.PlayTests
{
    /// <summary>The game's own time measurements do not trip a test that allows no unexpected line; everything else still does, also a
    /// line that only looks like one of them.</summary>
    public sealed class MeasuredLinePlayTests
    {
        [UnityTest]
        public IEnumerator MeasurementsStayOutOfTheEditorsLog()
        {
            MeasuredLine.Log("[CM.Results] page: filled in 35.0 ms, shown in 2.4 ms");
            MeasuredLine.Warn("[CM.Freeze] the audio engine held the game for 190 ms while 2 sounds started");
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void EveryPlayerWritesThem()
        {
            Assert.IsTrue(MeasuredLine.WrittenIn(false));
            Assert.IsFalse(MeasuredLine.WrittenIn(true));
        }

        [Test]
        public void AnyOtherLineStillFails([Values(LogType.Log, LogType.Warning, LogType.Error, LogType.Assert, LogType.Exception)] LogType type,
            [Values("something else", "[CM.Results] and [CM.Freeze] written past MeasuredLine")] string line)
        {
            if (type == LogType.Exception) Debug.LogException(new InvalidOperationException(line));
            else Debug.LogFormat(type, LogOption.None, null, "{0}", line);
            Assert.Catch(LogAssert.NoUnexpectedReceived, "the check lets it through");
            LogAssert.Expect(type, type == LogType.Exception ? "InvalidOperationException: " + line : line);   // seen; now the test itself may end well
            LogAssert.NoUnexpectedReceived();
        }
    }
}
