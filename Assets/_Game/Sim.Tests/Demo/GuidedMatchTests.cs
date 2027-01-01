using System;
using System.Collections.Generic;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>The goal line of the first match: what it says and when, that it never asks for what is done, and that it never locks.</summary>
    public sealed class GuidedMatchTests
    {
        const int Hz = 30;

        World _w;
        GuidedMatch _g;

        void Start(ClassId cls = ClassId.Warrior, bool second = false)
        {
            _w = DemoKit.Sandbox(cls: cls);
            _g = new GuidedMatch();
            Assert.IsTrue(_g.IsNew(_w));
            _g.Begin(_w, second);
            Assert.IsFalse(_g.IsNew(_w));
            _g.Tick(_w, 0);
        }

        /// <summary>The step at a moment of the match, without playing up to it.</summary>
        GuideStep At(double time)
        {
            _w.Match.Time = time;
            _g.Tick(_w, 0);
            return _g.Step;
        }

        void Hatch(KaijuState state = KaijuState.Azure)
        {
            _w.Match.Hatched = true;
            _w.Kaiju.State = state;
        }

        void Stand(double x, double z) { _w.X[0] = x; _w.Z[0] = z; }
        void OnTheHill() => Stand(_w.Map.Hill.X, _w.Map.Hill.Z);
        void Happens(SimEventType t, double value, int b = 0) => World.PushEvent(_w, t, 0, b, _w.X[0], _w.Z[0], value);

        void Command(DemoCommandKind kind, int amount = 0)
        {
            DemoHooks.Queue(_w, new DemoCommand(kind, amount, actor: 0, x: _w.X[0] + 4, z: _w.Z[0]));
            DemoHooks.BeginTick(_w);
        }

        // ---- the clock

        [Test]
        public void SomebodyWhoNeverTouchesAKeyIsLedThroughAWholeMatch()
        {
            Start();
            var steps = new List<string>();
            GuideStep was = GuideStep.None;
            int warnedAt = -1;
            void Look(World w)
            {
                _g.Tick(w, 0);
                if (_g.Warnings > 0 && warnedAt < 0) warnedAt = (int)Math.Round(w.Match.Time);
                if (_g.Step == was && steps.Count > 0) return;
                was = _g.Step;
                steps.Add(_g.Step + " " + Math.Round(w.Match.Time));
            }
            DemoKit.Run(_w, 481 * Hz, DemoKit.Still(), Look);
            Assert.AreEqual("Pillar 0, Follow 40, Hatch 240, None 260, Dig 300, None 360, HoldToTheEnd 390, None 480", string.Join(", ", steps));
            Assert.AreEqual(230, warnedAt, 1, "the egg hatches in 10");
            Assert.AreEqual(1, _g.Warnings, "said once");
            Assert.IsTrue(_g.Over);
        }

        [Test]
        public void EachGoalMovesOnWhenItIsDone()
        {
            Start();
            Assert.AreEqual(GuideStep.Pillar, At(5));
            Happens(SimEventType.Topple, Topple.RefusedRoute);
            Assert.AreEqual(GuideStep.Pillar, At(6), "it did not fall");
            Happens(SimEventType.Topple, Topple.Ramp);
            Assert.AreEqual(GuideStep.Follow, At(12));
            Assert.AreEqual(GuideStep.Follow, At(200), "until he arrives");
            OnTheHill();
            Assert.AreEqual(GuideStep.Stand, At(201));
            _w.Actors[0].HillSeconds = GuidedMatch.StandDone;
            Assert.AreEqual(GuideStep.Gather, At(212));
            Command(DemoCommandKind.AddBiomass, 3);
            Assert.AreEqual(GuideStep.Throw, At(214), "he has it in his arms: only the throw is left to say");
            Command(DemoCommandKind.ThrowBiomass);
            Assert.AreEqual(GuideStep.Feed, At(216));
            Happens(SimEventType.DeliverBiomass, 2);
            Assert.AreEqual(GuideStep.None, At(218));
        }

        [Test]
        public void EachGoalMovesOnAfterItsWait()
        {
            Start();
            Assert.AreEqual(GuideStep.Pillar, At(39.9));
            Assert.AreEqual(GuideStep.Follow, At(40));
            OnTheHill();
            Assert.AreEqual(GuideStep.Stand, At(70));
            Stand(_w.Map.Shrine.X, _w.Map.Shrine.Z);
            Assert.AreEqual(GuideStep.Stand, At(109));
            Assert.AreEqual(GuideStep.Gather, At(110));
            Assert.AreEqual(GuideStep.Gather, At(154));
            Assert.AreEqual(GuideStep.Feed, At(155));
            Assert.AreEqual(GuideStep.Feed, At(239), "until the hatch");
            Hatch();
            Assert.AreEqual(GuideStep.Hatch, At(240));
            Assert.AreEqual(GuideStep.None, At(260));
            Assert.AreEqual(GuideStep.None, At(300), "a Warrior has no bridge to dig");
            Assert.AreEqual(GuideStep.None, At(360));
            Assert.AreEqual(GuideStep.HoldToTheEnd, At(390));
        }

        // ---- skipping ahead

        [Test]
        public void NobodyIsToldToDoWhatIsDone()
        {
            Start(ClassId.Miner);
            OnTheHill();
            At(3);
            Stand(_w.Map.Shrine.X, _w.Map.Shrine.Z);
            _w.Actors[0].HillSeconds = 30;
            Happens(SimEventType.DeliverBiomass, 1);
            Assert.AreEqual(GuideStep.Pillar, At(20), "the only one left");
            Happens(SimEventType.Topple, Topple.Block);
            Assert.AreEqual(GuideStep.None, At(21), "the ordinary goal line");
            int bridge = Array.IndexOf(_w.Map.Cells, Cell.Bridge);
            Assert.GreaterOrEqual(bridge, 0);
            Happens(SimEventType.Terraform, Terraform.Dug, Array.IndexOf(_w.Map.Cells, Cell.Floor));
            Happens(SimEventType.Terraform, Terraform.RefusedTarget, bridge);
            Hatch();
            At(240);
            Assert.AreEqual(GuideStep.DigNow, At(300), "ground is not a bridge, and a refusal is not a hole");
            Happens(SimEventType.Terraform, Terraform.Dug, bridge);
            Assert.AreEqual(GuideStep.None, At(301));
        }

        [Test]
        public void WhatSomebodyElseDoesDoesNotCount()
        {
            Start();
            World.PushEvent(_w, SimEventType.Topple, 1, 0, 0, 0, Topple.Ramp);
            Assert.AreEqual(GuideStep.Pillar, At(5));
        }

        [Test]
        public void TheEggIsNotOnTheListOnceItHatched()
        {
            Start();
            Command(DemoCommandKind.BoardOpened);
            Hatch(KaijuState.Berserk);
            Assert.AreEqual(GuideStep.Hatch, At(15), "hatched from the board while the first goal was up");
            Assert.AreEqual(0, _g.Warnings);
            Assert.AreEqual(GuideStep.None, At(36));
            Assert.AreEqual(GuideStep.None, At(80));
        }

        [Test]
        public void FreePlayHasNoEndToHoldTheHillFor()
        {
            Start();
            Hatch();
            At(240);
            Command(DemoCommandKind.BoardOpened);
            Assert.AreEqual(GuideStep.None, At(420));
            Assert.AreEqual(GuideStep.None, At(900));
        }

        // ---- any class

        [TestCase(ClassId.Warrior)]
        [TestCase(ClassId.Farmer)]
        [TestCase(ClassId.Miner)]
        [TestCase(ClassId.Demolitions)]
        [TestCase(ClassId.Builder)]
        [TestCase(ClassId.Healer)]
        public void TheDiggingLineKnowsWhoIsAMinerAlready(ClassId cls)
        {
            Start(cls);
            Hatch();
            At(240);
            Assert.AreEqual(cls == ClassId.Miner ? GuideStep.DigNow : GuideStep.None, At(301), "changing class is not a goal");
            DemoHooks.Queue(_w, new DemoCommand(DemoCommandKind.SwitchClass, cls: ClassId.Miner));
            DemoHooks.BeginTick(_w);
            Assert.AreEqual(GuideStep.DigNow, At(302), "he became one");
            Assert.IsTrue(_g.Place(_w, 0, out double x, out double z));
            Assert.AreEqual(Cell.Bridge, _w.Map.Cells[(int)z * _w.Map.Width + (int)x]);
        }

        /// <summary>Is the first goal a fair one? A player who walks straight to the nearest pillar and swings at it.</summary>
        [TestCase(ClassId.Warrior)]
        [TestCase(ClassId.Farmer)]
        [TestCase(ClassId.Miner)]
        [TestCase(ClassId.Demolitions)]
        [TestCase(ClassId.Builder)]
        [TestCase(ClassId.Healer)]
        public void EveryClassKnocksThePillarOverInTime(ClassId cls)
        {
            for (int seed = 1; seed <= 2; seed++)
            {
                _w = DemoKit.Sandbox(seed, cls);
                _g = new GuidedMatch();
                _g.Begin(_w, false);
                _g.Tick(_w, 0);
                InputFrame keys = DemoKit.Still();
                FlowField way = null;
                double from = -1;
                int swings = 0, last = 0;
                DemoKit.Run(_w, 40 * Hz, keys, w =>
                {
                    _g.Tick(w, 0);
                    if (w.Actors[0].SwingTick != last) { last = w.Actors[0].SwingTick; swings++; }
                    if (_g.Step != GuideStep.Pillar) return;
                    Assert.IsTrue(_g.Place(w, 0, out double x, out double z));
                    double dx = x - w.X[0], dz = z - w.Z[0], d = Math.Sqrt(dx * dx + dz * dz);
                    if (from < 0) from = d;
                    way = FlowField.ComputeFlowField(w.Map, Beside(w, x, z), way);
                    // the way there, then straight at it: he walks up to the thing he wants to hit
                    if (d < 2.5 || !FlowField.SampleFlowDir(way, w.Map, w.X[0], w.Z[0], out double mx, out double mz)) { mx = dx / d; mz = dz / d; }
                    keys.MoveX = d < 1.2 ? 0 : mx;
                    keys.MoveZ = d < 1.2 ? 0 : mz;
                    keys.AimX = x;
                    keys.AimZ = z;
                    keys.Attack = d < 2 && w.Tick % 4 < 2;
                });
                Console.WriteLine($"[guide] {cls} seed {seed}: pillar {from:F0} u away, line gone at {(_g.Step == GuideStep.Pillar ? -1 : FellAt(_w)):F1} s");
                Assert.Greater(FellAt(_w), 0, $"{cls} seed {seed}: no pillar fell in 40 s, he stands at ({_w.X[0]:F1}, {_w.Z[0]:F1}), swings {swings}, pillar {Far(_w):F2} u away, hits left {string.Join(",", _w.Topple.Hp)}");
            }
        }

        static double Far(World w)
        {
            double best = 1e9;
            foreach (DecorationDef d in w.Map.Decorations) best = Math.Min(best, Math.Sqrt(Math.Pow(d.Cx + 0.5 - w.X[0], 2) + Math.Pow(d.Cz + 0.5 - w.Z[0], 2)));
            return best;
        }

        static double FellAt(World w)
        {
            double at = -1;
            for (int k = 0; k < w.Topple.Fallen.Length; k++) if (w.Topple.Fallen[k] != Topple.Standing) at = Math.Max(at, w.Topple.FallTick[k] / (double)Hz);
            return at;
        }

        static List<PointXZ> Beside(World w, double x, double z)
        {
            var l = new List<PointXZ>();
            for (int oz = -1; oz <= 1; oz++)
                for (int ox = -1; ox <= 1; ox++)
                    if ((ox != 0 || oz != 0) && MapGrid.IsWalkable(w.Map, (int)x + ox, (int)z + oz)) l.Add(new PointXZ(x + ox, z + oz));
            return l;
        }

        // ---- where

        [Test]
        public void ThePlaceIsTheNearestOneAndTheHillKeepsItsOwnMark()
        {
            Start();
            Assert.IsTrue(_g.Place(_w, 0, out double x, out double z));
            Assert.IsTrue(Array.Exists(_w.Map.Decorations, d => d.Cx + 0.5 == x && d.Cz + 0.5 == z));
            At(41);
            Assert.IsFalse(_g.Place(_w, 0, out _, out _), "the crown is on screen all match");
            OnTheHill();
            At(50);
            Assert.AreEqual(GuideStep.Gather, At(91));
            Assert.IsTrue(_g.Place(_w, 0, out x, out z));
            Assert.IsTrue(Array.Exists(_w.Nodes, n => n.Kind == NodeKind.Biomass && n.X == x && n.Z == z));
        }

        // ---- the second match

        [Test]
        public void TheSecondMatchHasTheOrdinaryGoalLineAndNoWordAboutTheBoard()
        {
            Start(second: true);
            foreach (double t in new[] { 0.0, 41, 100, 231 }) Assert.AreEqual(GuideStep.None, At(t));
            Assert.AreEqual(0, _g.Warnings);
            Command(DemoCommandKind.SetCorruption, 100);
            Assert.AreEqual(GuideStep.None, At(232));
            Hatch(KaijuState.Berserk);
            foreach (double t in new[] { 240.0, 300, 400 }) Assert.AreEqual(GuideStep.None, At(t));
        }

        [Test]
        public void ItReadsTheMatchAndNeverChangesIt()
        {
            World a = DemoKit.Sandbox(), b = DemoKit.Sandbox();
            var g = new GuidedMatch();
            g.Begin(a, false);
            DemoKit.Run(a, 20 * Hz, null, w => { g.Tick(w, 0); g.Place(w, 0, out _, out _); });
            DemoKit.Run(b, 20 * Hz);
            Assert.AreEqual(CriticalMass.Net.StateHash.Of(b), CriticalMass.Net.StateHash.Of(a));
        }
    }
}
