using System;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Effects;
using CriticalMass.Runtime.View.Mechanics;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>-stompThrow, the picture: the ring ends on the sim's own radius and lies over the hill's paving, and whom the stomp throws goes over, outward.</summary>
    public sealed class StompThrowViewTests
    {
        FxMeshBuilder _g, _a, _s;

        [SetUp]
        public void Up()
        {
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

        static World Match(bool thrown)
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            cfg.Depth.Demo.Stomp.Throw = thrown;
            return World.CreateWorld(new WorldOptions { Seed = 77, TeamSize = DemoRules.TeamSize(cfg), HumanTeam = TeamId.Azure, HumanClass = ClassId.Farmer, Config = cfg });
        }

        /// <summary>A stomp on the hill, this many wall seconds ago: how many points of the ground picture lie on the slam's radius, over the paving.</summary>
        int OnTheRadius(bool thrown, double after)
        {
            World w = Match(thrown);
            var scene = new FxScene(w.Config, w.Map);
            double R = KaijuTypes.SlamRadius(w), x = w.Map.Hill.X, z = w.Map.Hill.Z;
            var e = new FxEvent { Kind = FxKind.KaijuSlam, Tick = 30, A = -1, B = 0, X = x, Z = z, Value = R };
            scene.OnFx(ref e, w);
            double now = 30 / w.Config.SimHz + scene.S(after);
            scene.Advance(now);
            scene.Build(now, w, Vector3.right, Vector3.up, _g, _a, _s);
            int n = 0;
            for (int i = 0; i < _g.VertCount; i++)
            {
                Vector3 p = _g.PosAt(i);
                double d = Math.Sqrt((p.x - x) * (p.x - x) + (-p.z - z) * (-p.z - z));
                if (Math.Abs(d - R) < 0.02 && p.y > GroundHeight.At(w.Map, p.x, -p.z) + SwingTelegraph.HillPavingTop) n++;
            }
            return n;
        }

        [Test]
        public void TheRingEndsOnTheSimsRadiusAfterAQuarterOfASecondAndIsSeenOnTheHill()
        {
            Assert.Less(OnTheRadius(true, 0.08), 10, "still on its way");
            Assert.Greater(OnTheRadius(true, FxScene.ShockSeconds + 0.02), FxScene.ShockSegments * 0.7);
            Assert.Less(OnTheRadius(false, FxScene.ShockSeconds + 0.02), 10, "without the switch the blow's ring lies under the paving");
            FeelGate.ReduceMotionOverride = true;
            Assert.Greater(OnTheRadius(true, 0.02), FxScene.ShockSegments * 0.7, "reduced motion: it stands there at once");
        }

        [Test]
        public void TheRingNeverRunsPastTheRadius()
        {
            float there = (float)(FxScene.ShockSeconds / (FxScene.ShockSeconds + FxScene.ShockStay));
            Assert.AreEqual(0.5f, FxScene.ShockAt(0.5f, 5f, 0f, false), 1e-4f);
            Assert.AreEqual(5f, FxScene.ShockAt(0.5f, 5f, there, false), 1e-3f);
            Assert.AreEqual(5f, FxScene.ShockAt(0.5f, 5f, 1f, false), 1e-4f);
            Assert.Less(FxScene.ShockAt(0.5f, 5f, there * 0.5f, false), 5f);
            Assert.AreEqual(5f, FxScene.ShockAt(0.5f, 5f, 0f, true), 1e-4f);
        }

        [Test]
        public void OnlyWhomAStompThrewGoesOver()
        {
            World w = Match(true), off = Match(false);
            int len = DemoHooks.StompStun(w);
            foreach (World m in new[] { w, off }) { m.Actors[0].HitStunLen = len; m.Actors[0].HitStunTicks = len / 2; }
            Assert.IsTrue(KnockPose.Down(w, w.Actors[0]));
            Assert.AreEqual(1f, KnockPose.Limp(w, w.Actors[0], 0), 1e-4f);
            Assert.IsFalse(KnockPose.Down(off, off.Actors[0]));
            w.Actors[0].HitStunLen = w.Dur.SlamStun;
            Assert.IsFalse(KnockPose.Down(w, w.Actors[0]), "a short stun only staggers");
            double wall = new StompDemoConfig().ThrowStunSeconds;
            Assert.AreEqual(KnockPose.DownDeg, KnockPose.TiltDeg(0.3, wall), 1e-3f);
            Assert.AreEqual(0f, KnockPose.Hop(0), 1e-4f);
            Assert.AreEqual(KnockPose.HopHeight, KnockPose.Hop(KnockPose.HopSeconds * 0.5), 1e-4f);
            Assert.AreEqual(0f, KnockPose.Hop(KnockPose.HopSeconds), 1e-4f);
        }

        [Test]
        public void HeFallsTheWayHeIsThrownWhereverHeLooks()
        {
            World w = Match(true);
            var f = new MechFeed { LocalActor = 0, Pace = w.Dur.Pace };
            f.Read(w);
            w.Actors[0].Facing = 0;
            World.PushEvent(w, SimEventType.HitStun, 0, Damage.KaijuSlamSource, w.X[0], w.Z[0], DemoHooks.StompStun(w), null, DamageCause.KaijuSlam, 0, 0, 1, 0, 1, 0, 0);
            f.Read(w);
            Assert.AreEqual(0, f.StunDirX[0], 1e-9);
            Assert.AreEqual(1, f.StunDirZ[0], 1e-9);
        }

        [Test]
        public void TheStonesOfABlowOnTheHillAreItsPaving()
        {
            CriticalMass.Sim.Config.GameConfig cfg = CriticalMass.Sim.Config.GameConfig.CreateDefault();
            CriticalMass.Sim.Core.World w = CriticalMass.Sim.Core.World.CreateWorld(new CriticalMass.Sim.Core.WorldOptions { Seed = 7, Config = cfg });
            double x = w.Map.Hill.X, z = w.Map.Hill.Z;
            for (int k = 0; k < 8; k++)
                Assert.AreEqual(CriticalMass.Runtime.View.GroundStuff.Stone, CriticalMass.Runtime.View.Effects.FxScene.StuffAt(w.Map, x + 3 * System.Math.Cos(k), z + 3 * System.Math.Sin(k)));
            Assert.AreEqual(CriticalMass.Runtime.View.GroundKinds.At(w.Map, x + 8, z), CriticalMass.Runtime.View.Effects.FxScene.StuffAt(w.Map, x + 8, z), "beside the hill: what the ground says");
        }
    }
}
