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

        /// <summary>The thrown pieces of a stomp on the hill, this many wall seconds ago: how many, how many of them lie flat, the longest, the thickest, and how many are big.</summary>
        int Pieces(double after, out int flat, out float longest, out float thickest, out int big)
        {
            World w = Match(true);
            var scene = new FxScene(w.Config, w.Map);
            var e = new FxEvent { Kind = FxKind.KaijuSlam, Tick = 30, A = -1, B = 0, X = w.Map.Hill.X, Z = w.Map.Hill.Z, Value = KaijuTypes.SlamRadius(w) };
            scene.OnFx(ref e, w);
            double now = 30 / w.Config.SimHz + scene.S(after);
            scene.Advance(now);
            scene.Build(now, w, Vector3.right, Vector3.up, _g, _a, _s);
            flat = big = 0;
            longest = thickest = 0f;
            Assert.AreEqual(0, _s.VertCount % FxMeshBuilder.SlabVerts, "nothing but flat pieces: no box");
            FxScene.BrokenColours(4, 0f, out Color32 top, out _, out _);
            for (int o = 0; o < _s.VertCount; o += FxMeshBuilder.SlabVerts)
            {
                float lo = float.MaxValue, hi = float.MinValue, wide = 0f;
                for (int i = o; i < o + FxMeshBuilder.SlabCorners * 2; i++)   // its line, the outermost of it
                {
                    Vector3 p = _s.PosAt(i);
                    lo = Mathf.Min(lo, p.y);
                    hi = Mathf.Max(hi, p.y);
                    for (int j = o; j < i; j++) { Vector3 q = _s.PosAt(j); wide = Mathf.Max(wide, new Vector2(p.x - q.x, p.z - q.z).magnitude); }
                }
                for (int i = o; i < o + FxMeshBuilder.SlabVerts; i++) Assert.LessOrEqual(_s.ColorAt(i).r, top.r, "brighter than the paving");
                float low = float.MaxValue, high = float.MinValue;   // its upper corners
                for (int i = o + FxMeshBuilder.SlabCorners * 2; i < o + FxMeshBuilder.SlabCorners * 3; i++) { low = Mathf.Min(low, _s.PosAt(i).y); high = Mathf.Max(high, _s.PosAt(i).y); }
                if (high - low <= 0.02f) flat++;
                if (wide > 0.22f) big++;
                longest = Mathf.Max(longest, wide);
                thickest = Mathf.Max(thickest, hi - lo);
            }
            return _s.VertCount / FxMeshBuilder.SlabVerts;
        }

        [Test]
        public void ThePavingBreaksIntoManySmallFlatPiecesThatTurnLieAndAreGone()
        {
            int air = Pieces(0.25, out int flat, out _, out _, out _);
            Assert.Greater(air, 30);
            Assert.Less(flat, air * 0.7, "some still turn in the air");
            int lie = Pieces(0.8, out flat, out float longest, out float thickest, out int big);
            Assert.Greater(lie, 40);
            Assert.AreEqual(lie, flat, "all of them lie flat");
            Assert.LessOrEqual(longest, 0.35f);
            Assert.LessOrEqual(thickest, 0.12f);
            Assert.Less(big, lie * 0.25, "most are small");
            Assert.AreEqual(0, Pieces(1.5, out _, out _, out _, out _));
            FeelGate.ReduceMotionOverride = true;
            Assert.That(Pieces(0.8, out _, out _, out _, out _), Is.InRange(1, FxScene.ThrowStones / 4));
        }

        [Test]
        public void ABrokenPieceIsDarkBelowAndNoneIsBrighterThanThePaving()
        {
            foreach (byte mat in new byte[] { 1, 2, 4, FxScene.TurfPiece })
                foreach (float tone in new[] { 0f, 0.5f, 1f })
                {
                    FxScene.BrokenColours(mat, tone, out Color32 top, out Color32 side, out Color32 under);
                    Assert.Greater(top.r + top.g + top.b, side.r + side.g + side.b, mat + " " + tone);
                    Assert.Greater(side.r + side.g + side.b, under.r + under.g + under.b, mat + " " + tone);
                    if (mat == 4) Assert.LessOrEqual(top.r, 182, "the paving on the screen: 182 165 131");
                }
            Assert.LessOrEqual(FxMeshBuilder.SlabVerts, FxScene.CostChunk, "inside the budget of the thrown stones");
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
