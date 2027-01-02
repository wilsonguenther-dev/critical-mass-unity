using System.Collections.Generic;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.View.Atmosphere;
using CriticalMass.Runtime.View.Dressing;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>
    /// Memory and short pauses on the 8 GB M1 Air: the world build works through its meshes a few at a time in lists it uses
    /// again, the resting menu hands the rest of the build's memory back, and the governor's half-second check asks no slow
    /// question on the game's own thread.
    /// </summary>
    public sealed class WorldBuildMemoryTests
    {
        [Test]
        public void ABuildOfAThousandMeshesNeverHoldsMoreThanItsWindowOfLists()
        {
            const int jobs = 1000;
            var pool = new StreamPool();
            var held = new GroupStreams[jobs];
            var order = new List<int>();
            int inFlight = 0, most = 0;
            var ahead = new JobsAhead(jobs, WorldView.JobWindow, k =>
            {
                order.Add(k);
                held[k] = pool.Take();
                held[k].Begin(300 + k % 7 * 100, 900, k % 5 == 0);
                most = Mathf.Max(most, ++inFlight);
            });
            for (int k = 0; k < jobs; k++)
            {
                ahead.Reach(k);
                Assert.IsNotNull(held[k], "job " + k + " is started before it is waited for");
                pool.Give(held[k]);
                held[k] = null;
                inFlight--;
            }
            Assert.AreEqual(jobs, ahead.Started);
            for (int k = 0; k < jobs; k++) Assert.AreEqual(k, order[k], "each job once, in order");
            Assert.LessOrEqual(most, WorldView.JobWindow);
            Assert.LessOrEqual(pool.Made, WorldView.JobWindow, "sets of lists made for the whole build");
        }

        [Test]
        public void ABuildDroppedHalfWayStartsNothingMore()
        {
            int started = 0;
            var ahead = new JobsAhead(100, 8, k => started++);
            ahead.Reach(0);
            ahead.Reach(1);
            Assert.AreEqual(9, started, "the window, and one more for the one that was finished");
            var few = new JobsAhead(3, 8, k => started++);
            few.Reach(0);
            few.Reach(2);
            Assert.AreEqual(3, few.Started, "never past the end");
        }

        [Test]
        public void AUsedSetOfListsStartsEmptyWithRoomAndAHugeOneIsLetGo()
        {
            var pool = new StreamPool();
            GroupStreams s = pool.Take();
            s.Begin(500, 1500, true);
            s.V.Add(Vector3.one); s.N.Add(Vector3.up); s.UV2.Add(Vector3.up); s.UV3.Add(Vector3.up);
            s.C.Add(new Color32(1, 2, 3, 4)); s.UV.Add(Vector2.one); s.UV5.Add(Vector4.one); s.Tri.Add(7); s.Map[7] = 1;
            pool.Give(s);
            GroupStreams again = pool.Take();
            Assert.AreSame(s, again, "the same lists are used again");
            again.Begin(200, 600, false);
            Assert.AreEqual(0, again.V.Count + again.N.Count + again.UV2.Count + again.UV3.Count + again.C.Count + again.UV.Count + again.UV5.Count +
                               again.Tri.Count + again.Map.Count, "nothing of the last mesh is left");
            Assert.GreaterOrEqual(again.V.Capacity, 500, "its room stays");
            again.Begin(StreamPool.KeepVertices + 1, 100, false);
            pool.Give(again);
            Assert.AreEqual(0, pool.Free, "a set that grew huge is not kept");
        }

        [Test]
        public void TheRestingMenuCollectsSevenTimesInSlicesAndThenStops()
        {
            var tidy = new HeapTidy();
            int calls = 0;
            tidy.Step(ns => { calls++; return false; });
            Assert.AreEqual(0, calls, "nothing until it is asked");
            tidy.Begin();
            int finished = 0, frames = 0;
            while (tidy.Busy && frames++ < 10000)
                tidy.Step(ns => { Assert.AreEqual(HeapTidy.SliceNs, ns); if (++calls % 5 != 0) return true; finished++; return false; });
            Assert.AreEqual(HeapTidy.Collections, finished);
            Assert.AreEqual(HeapTidy.Collections * 5, frames, "one slice a frame");
            tidy.Begin();
            frames = 0;
            while (tidy.Busy && frames++ < 10000) tidy.Step(ns => true);   // a collector that never says it is done
            Assert.AreEqual(HeapTidy.Collections * HeapTidy.MaxSlices, frames, "it still ends");
        }

        [Test]
        public void TheResultsPageTidiesInSmallerSlicesWithTheSameWorkAtMost()
        {
            var tidy = new HeapTidy(HeapTidy.ResultsSliceNs, HeapTidy.ResultsMaxSlices);
            Assert.LessOrEqual(HeapTidy.ResultsSliceNs, 1000000UL, "at most 1 ms of a results frame");
            Assert.AreEqual(HeapTidy.SliceNs * (ulong)HeapTidy.MaxSlices, tidy.Slice * (ulong)tidy.MostSlices, "one collection may still do as much work");
            tidy.Begin();
            int frames = 0;
            while (tidy.Busy && frames++ < 100000) tidy.Step(ns => { Assert.AreEqual(HeapTidy.ResultsSliceNs, ns); return true; });
            Assert.AreEqual(HeapTidy.Collections * HeapTidy.ResultsMaxSlices, frames, "it still ends");
            Assert.AreEqual(HeapTidy.SliceNs, new HeapTidy().Slice, "the menu's tidy is as it was");
        }

        [TestCase(-2.0, false)]   // mains power
        [TestCase(-1.0, true)]    // on battery, time not worked out yet
        [TestCase(0.0, true)]
        [TestCase(5400.0, true)]
        public void TheMacsBatteryAnswerIsReadRight(double seconds, bool onBattery) =>
            Assert.AreEqual(onBattery, PowerWatch.FromEstimate(seconds));

        [Test]
        public void ASlowHalfSecondCheckNamesItsSlowPartAndAQuickOneSaysNothing()
        {
            var s = new SlowCheck();
            s.Add(SlowCheck.Power, 1);
            s.Add(SlowCheck.Display, 2);
            Assert.IsNull(s.End());
            s.Add(SlowCheck.Display, 131.6);
            StringAssert.Contains("display 131.6", s.End());
            int lines = 1;
            for (int i = 0; i < 500; i++) if (s.End() != null) lines++;
            Assert.AreEqual(SlowCheck.MaxLines, lines, "never a flood");
        }

        [Test]
        public void ThePaintedMenuPaysForNoGlow()
        {
            Assert.IsTrue(WorldPost.WantsBloom(true, true, true, false), "the match keeps its glow");
            Assert.IsFalse(WorldPost.WantsBloom(true, true, true, true), "the painted menu has none");
            Assert.IsFalse(WorldPost.WantsBloom(true, false, true, false));
            Assert.IsFalse(WorldPost.WantsBloom(true, true, false, false));
        }
    }
}
