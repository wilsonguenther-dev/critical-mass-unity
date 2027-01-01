using System.Collections.Generic;
using System.IO;
using System.Linq;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.View;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using CriticalMass.Sim.Maps;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>A bridge gives under those on it: in the picture only, feet and deck by the same numbers, never at its ends, never on Low.</summary>
    public sealed class BridgeGiveTests
    {
        const float Length = 20f, Dt = 1f / 60f;
        World _w;

        [SetUp]
        public void SetUp()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            _w = World.CreateWorld(new WorldOptions { Seed = cfg.Seed, TeamSize = cfg.TeamSize, HumanTeam = TeamId.Azure, HumanClass = ClassId.Miner, Config = cfg });
            for (int i = 0; i < _w.ActorCount; i++) Put(i, 5 + i, 60);   // far from the bridge
            // One bridge along x from (30, 20) to (50, 20), its deck from end to end, 1.5 u to each side.
            BridgeGive.Use(new List<double[]> { new double[] { 30, 20, 50, 20, 0, 0, Length, 0, 1, 1.5 } });
        }

        [TearDown]
        public void TearDown() { BridgeGive.Set(false); BridgeGive.Use(null); }

        void Put(int i, double x, double z) { _w.X[i] = _w.PrevX[i] = x; _w.Z[i] = _w.PrevZ[i] = z; }
        void Wait(float seconds, bool calm = false) { for (float t = 0; t < seconds; t += Dt) BridgeGive.Advance(_w, 1, Dt, calm); }
        static float Dip(double x, double z = 20) => BridgeGive.Dip(null, x, z);

        [Test]
        public void OnlyItsFlagTurnsItOnAndNeverOnLow()
        {
            Assert.IsFalse(BridgeGive.Default);
            Assert.IsFalse(BridgeGive.Parse(null));
            Assert.IsFalse(BridgeGive.Parse(new[] { "Game", "-worldPolish2" }));
            Assert.IsTrue(BridgeGive.Parse(new[] { "Game", BridgeGive.Flag }));
            BridgeGive.Set(false);
            Assert.IsFalse(BridgeGive.Works(FramePolicy.LevelHigh));
            BridgeGive.Set(true);
            Assert.IsFalse(BridgeGive.Works(FramePolicy.LevelVeryLow));
            Assert.IsFalse(BridgeGive.Works(FramePolicy.LevelLow));
            Assert.IsTrue(BridgeGive.Works(FramePolicy.LevelMedium));
        }

        [Test]
        public void AFighterAFullLoadAndTheKaijuWeighMoreAndMore()
        {
            Assert.AreEqual(0f, Dip(40), "nobody on it");
            Put(0, 40, 20);
            Wait(3);
            float one = Dip(40);
            Assert.That(one, Is.InRange(0.04f, 0.10f), "a few centimetres");
            Assert.AreEqual(one, Dip(40, 21.2), 1e-5f, "a board stays straight");
            Assert.Less(Dip(42), one);
            Assert.AreEqual(0f, Dip(40, 23), "beside the bridge");
            _w.Actors[0].CarryAmount = 200;
            Wait(3);
            float loaded = Dip(40);
            Assert.Greater(loaded, one * 1.5f);
            Put(0, 5, 60);
            _w.Actors[0].CarryAmount = 0;
            _w.Kaiju.State = KaijuState.Azure;
            _w.Kaiju.X = _w.Kaiju.PrevX = 40;
            _w.Kaiju.Z = _w.Kaiju.PrevZ = 20;
            Wait(3);
            Assert.Greater(Dip(40), loaded * 1.2f);
            Assert.Less(Dip(40), 0.25f);
        }

        [Test]
        public void TheEndsNeverMoveAndWalkingOnIsSmooth()
        {
            float last = 0f, most = 0f;
            for (float x = 29.5f; x < 50.5f; x += 0.1f)
            {
                Put(0, x, 20);
                BridgeGive.Advance(_w, 1, Dt, false);
                float under = Dip(x);
                Assert.Less(Mathf.Abs(under - last), 0.012f, "no jump at " + x);
                Assert.AreEqual(0f, Dip(30), 1e-5f);
                Assert.AreEqual(0f, Dip(50), 1e-5f);
                last = under;
                most = Mathf.Max(most, under);
            }
            Assert.Greater(most, 0.04f);
        }

        [Test]
        public void AtMostSixFightersCountOnABridgeAndItNeverGivesMoreThanItsMost()
        {
            int n = _w.ActorCount;
            Assert.Greater(n, 8);
            for (int i = 0; i < 6; i++) Put(i, 40, 20);
            Wait(4);
            float six = Dip(40);
            Assert.AreEqual(6, BridgeGive.Count);
            for (int i = 6; i < n; i++) Put(i, 40.01, 20);
            Wait(4);
            Assert.AreEqual(6, BridgeGive.Count);
            Assert.AreEqual(six, Dip(40), 1e-4f);
            for (int i = 0; i < n; i++) _w.Actors[i].CarryAmount = 10000;
            Wait(4);
            Assert.Less(Dip(40), BridgeGive.Most);
        }

        [Test]
        public void AfterALandingItSwingsOutAndComesToRest()
        {
            Put(0, 40, 20);
            Wait(4);
            float rest = Dip(40);
            _w.Actors[0].AirLen = 20;
            Wait(3);
            Assert.AreEqual(0f, Dip(40), 1e-3f, "nobody stands on it while he is in the air");
            Assert.AreEqual(0f, BridgeGive.Feet(null, 40, 20, BridgeGive.OffDeck));
            _w.Actors[0].AirLen = 0;
            float most = 0f;
            int turns = 0;
            bool above = false;
            for (float t = 0; t < 4; t += Dt)
            {
                BridgeGive.Advance(_w, 1, Dt, false);
                float d = Dip(40);
                most = Mathf.Max(most, d);
                if (d > rest * 1.02f != above) { above = !above; turns++; }
                Assert.AreEqual(d, BridgeGive.Feet(null, 40, 20, 0f), "his feet are on the boards all the time");
            }
            Assert.That(most / rest, Is.InRange(1.4f, 3f), "it goes deeper than he weighs");
            Assert.Greater(turns, 2, "and swings");
            Assert.AreEqual(rest, Dip(40), 1e-3f);
        }

        [Test]
        public void ReducedMotionGivesWithoutASwing()
        {
            Put(0, 40, 20);
            Wait(4, true);
            float rest = Dip(40);
            Assert.Greater(rest, 0.04f);
            _w.Actors[0].AirLen = 20;
            Wait(3, true);
            _w.Actors[0].AirLen = 0;
            for (float t = 0; t < 4; t += Dt) { BridgeGive.Advance(_w, 1, Dt, true); Assert.Less(Dip(40), rest * 1.02f); }
        }

        [Test]
        public void ASlamSwingsTheBridgesItReachesAndNoOther()
        {
            BridgeGive.Strike(40, 20, 5);
            float low = 0f, high = 0f;
            for (float t = 0; t < BridgeGive.SlamSeconds; t += Dt)
            {
                BridgeGive.Advance(_w, 1, Dt, false);
                low = Mathf.Max(low, Dip(40));
                high = Mathf.Min(high, Dip(40));
                Assert.AreEqual(0f, Dip(30), 1e-5f);
            }
            Assert.That(low, Is.InRange(0.06f, 0.25f));
            Assert.That(high, Is.InRange(-0.12f, -0.01f), "up again once");
            Wait(0.2f);
            Assert.AreEqual(0, BridgeGive.Count, "and it is still");
            BridgeGive.Strike(40, 30, 5);
            BridgeGive.Advance(_w, 1, 0.1f, false);
            Assert.AreEqual(0, BridgeGive.Count, "ten units away");
        }

        [Test]
        public void TheSimIsNotTouched()
        {
            Put(0, 40, 20);
            _w.Actors[0].AirLen = 3;
            ulong before = Sum();
            Wait(1);
            BridgeGive.Strike(40, 20, 5);
            Wait(1);
            Assert.AreEqual(before, Sum());
        }

        ulong Sum()
        {
            ulong h = 14695981039346656037UL;
            void Add(double v) { h = (h ^ (ulong)System.BitConverter.DoubleToInt64Bits(v)) * 1099511628211UL; }
            for (int i = 0; i < _w.ActorCount; i++) { Add(_w.X[i]); Add(_w.Z[i]); Add(_w.Vx[i]); Add(_w.Vz[i]); Add(_w.Actors[i].Hp); Add(_w.Actors[i].AirLen); Add(_w.Actors[i].CarryAmount); }
            Add(_w.Kaiju.X); Add(_w.Kaiju.Z); Add(_w.Kaiju.Hp); Add(_w.Tick);
            foreach (byte c in _w.Map.Cells) Add(c);
            return h;
        }

        /// <summary>Every bridge of the map is one of them, its tiles know it, and nothing but the planked deck has a number.</summary>
        [Test]
        public void TheWorldsBridgesAreTheOnesThatMove()
        {
            MapDef map = SkybreakBasinMap.BuildSkybreakBasin(GameConfig.CreateDefault());
            View.Dressing.WorldPlan plan = View.Dressing.WorldDresser.Plan(map, View.Dressing.BasesFile.Load(), View.Dressing.WorldKitCatalog.Load().Centroid, View.Dressing.WorldKitCatalog.Load().Body);
            BridgeGive.Use(plan.Spans);
            Assert.AreEqual(plan.SpanCount, BridgeGive.Spans);
            Assert.Greater(BridgeGive.Spans, 8);
            foreach (View.Dressing.WorldPlacement p in plan.Placements)
            {
                Assert.AreEqual(p.Piece == "env_bridge_span", p.Span > 0, p.Piece);
                if (p.Span == 0) continue;
                // A tile's own share of the bridge and the place it lies at say the same, so its boards and the feet on them agree.
                float here = BridgeGive.Weight(p.Span - 1, (float)p.SimX, (float)p.SimZ);
                Assert.AreEqual(Mathf.Sin(Mathf.PI * p.SpanA), here, 0.01f, $"bridge {p.Span} at {p.SpanA}");
            }
            Assert.AreEqual(-1, BridgeGive.SpanAt((float)map.Hill.X, (float)map.Hill.Z));
        }

        /// <summary>The deck is moved in the vertex shader, the feet here: both must know the same names, sizes and the same curve.</summary>
        [Test]
        public void TheShaderHasRoomForEveryLoadAndTheSameCurve()
        {
            string s = File.ReadAllText(Path.Combine(Application.dataPath, "_Game/Art/Shaders/CMToonCommon.hlsl"));
            StringAssert.Contains($"float4 _CMGiveA[{BridgeGive.MaxLoads}];", s);
            StringAssert.Contains($"float4 _CMGiveB[{BridgeGive.MaxLoads}];", s);
            StringAssert.Contains("float q = saturate((abs(dot(d, a.zw)) - b.y) * b.z);", s);
            StringAssert.Contains("float k = 1.0 - q * q;", s);
            StringAssert.Contains("return sum * _CMGive.z / (abs(sum) + _CMGive.z);", s);
            Assert.GreaterOrEqual(BridgeGive.MaxLoads, 32 + 1 + BridgeGive.MaxSlams, "everybody, the kaiju and the slams");
        }
    }
}
