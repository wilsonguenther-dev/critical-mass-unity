using System;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Effects;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>The kaiju's slam lies on the ground, ends where the ground ends, and is exactly as wide as the real hit. Foot dust is soft.</summary>
    public class SlamTests
    {
        GameConfig _cfg;
        World _w;
        FxScene _scene;
        FxMeshBuilder _g, _a, _s;

        [SetUp]
        public void Up()
        {
            _cfg = GameConfig.CreateDefault();
            _w = World.CreateWorld(new WorldOptions { Seed = _cfg.Seed, TeamSize = _cfg.TeamSize, HumanTeam = TeamId.Azure, HumanClass = ClassId.Warrior, Config = _cfg });
            _g = new FxMeshBuilder("g", CombatFx.GroundVerts, CombatFx.GroundVerts * 3);
            _a = new FxMeshBuilder("a", CombatFx.AirVerts, CombatFx.AirVerts * 3);
            _s = new FxMeshBuilder("s", CombatFx.SolidVerts, CombatFx.SolidVerts * 3);
        }

        [TearDown]
        public void Down()
        {
            FeelGate.ReduceMotionOverride = null;
            UnityEngine.Object.DestroyImmediate(_g.Mesh);
            UnityEngine.Object.DestroyImmediate(_a.Mesh);
            UnityEngine.Object.DestroyImmediate(_s.Mesh);
        }

        void Slam(double x, double z, double after)
        {
            _scene = new FxScene(_cfg, _w.Map);
            var e = new FxEvent { Kind = FxKind.KaijuSlam, Tick = 30, A = -1, B = 0, X = x, Z = z, Value = _cfg.Kaiju.SlamRadius };
            _scene.OnFx(ref e, _w);
            double now = 30 / _cfg.SimHz + _scene.S(after);
            _scene.Advance(now);
            _scene.Build(now, _w, Vector3.right, Vector3.up, _g, _a, _s);
        }

        /// <summary>Some twenty places all over the map: islands, bridges, edges.</summary>
        void Everywhere(Action<double, double> at)
        {
            MapDef m = _w.Map;
            int n = 0;
            for (int i = 11; i < m.Cells.Length; i += 211)
            {
                if (m.Cells[i] != Cell.Floor && m.Cells[i] != Cell.Bridge) continue;
                at(i % m.Width + 0.5, i / m.Width + 0.5);
                n++;
            }
            Assert.Greater(n, 12);
        }

        [Test]
        public void TheCracksLieOnTheGroundAndEndWithIt()
        {
            double reach = _cfg.Kaiju.SlamRadius, widest = 0;
            Everywhere((x, z) =>
            {
                Slam(x, z, 1.5);   // only the cracks are left by then
                Assert.Greater(_g.VertCount, 0, x + "," + z);
                Assert.LessOrEqual(_g.VertCount, FxScene.CostMark, x + "," + z);
                for (int i = 0; i < _g.VertCount; i++)
                {
                    Vector3 p = _g.PosAt(i);
                    double sx = p.x, sz = -p.z, d = Math.Sqrt((sx - x) * (sx - x) + (sz - z) * (sz - z));
                    widest = Math.Max(widest, d);
                    Assert.LessOrEqual(d, reach + 0.15, "never past the real hit");
                    bool over = false;   // the line has a width: half of it may hang over
                    for (int k = 0; k < 9 && !over; k++) over = _scene.IsGround(sx + (k % 3 - 1) * 0.2, sz + (k / 3 - 1) * 0.2);
                    Assert.IsTrue(over, "over the drop at " + sx + "," + sz + " from " + x + "," + z);
                }
            });
            Assert.Greater(widest, reach * 0.97, "and it does reach it");
        }

        [Test]
        public void ReducedMotionThrowsFewerStonesAndKeepsTheCracks()
        {
            PadDef pad = _w.Map.Pads[0];
            Slam(pad.X, pad.Z, 0.2);
            int stones = _s.VertCount;
            FeelGate.ReduceMotionOverride = true;
            Slam(pad.X, pad.Z, 0.2);
            Assert.Less(_s.VertCount, stones);
            Slam(pad.X, pad.Z, 1.5);
            Assert.Greater(_g.VertCount, 0);
        }

        [Test]
        public void DustIsColouredByItsGroundAndSoftAtTheEdge()
        {
            Assert.AreNotEqual(FxScene.DustOf(GroundStuff.Grass), FxScene.DustOf(GroundStuff.Wood));
            Assert.AreNotEqual(FxScene.DustOf(GroundStuff.Earth), FxScene.DustOf(GroundStuff.Stone));
            Slam(_w.Map.Pads[0].X, _w.Map.Pads[0].Z, 0.25);
            int clear = 0, solid = 0;
            for (int i = 0; i < _a.VertCount; i++)
            {
                Color32 c = _a.ColorAt(i);
                if (c.a == 0) clear++;
                if (c.a > 220) solid++;
            }
            Assert.Greater(clear, _a.VertCount / 3, "the edges thin out to nothing");
            Assert.AreEqual(0, solid, "no hard ball");
        }
    }
}
