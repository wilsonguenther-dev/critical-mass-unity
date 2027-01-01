using System;
using System.Collections.Generic;
using System.Linq;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Maps;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The hatch can be seen: the egg breaks, from a side with nothing in front of it, and the pictures round it hold.</summary>
    public sealed class HatchShotTests
    {
        readonly List<GameObject> _made = new List<GameObject>();
        bool _demo;

        [SetUp] public void Before() => _demo = DemoBuild.On;

        [TearDown]
        public void After()
        {
            DemoBuild.On = _demo;
            Hud.MovesCorner.Override = null;
            MenuLook.WoodMenus = false;
            ShrineEgg.Stir = 0f;
            foreach (GameObject go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
        }

        ShrineEgg Egg()
        {
            var root = new GameObject("Egg Test");
            _made.Add(root);
            ShrineEgg egg = ShrineEgg.Build(root.transform, WorldKitCatalog.Load().Find(ShrineEgg.Piece), Matrix4x4.Translate(new Vector3(56f, 2.95f, -8f)), null, null);
            Assert.IsNotNull(egg, "the egg model is in the kit");
            return egg;
        }

        static int Drawn(ShrineEgg egg) => egg.GetComponentsInChildren<MeshRenderer>(false).Length;

        // ---- the egg ----

        [Test]
        public void TheEggStandsWholeThenBreaksAndOnlyACupIsLeft()
        {
            ShrineEgg egg = Egg();
            Assert.Greater(egg.Plates, 20, "it breaks into its own shell plates");
            Assert.That(egg.Staying, Is.InRange(5, egg.Plates - 10), "the lower plates stay, the rest fly");
            egg.Show(false, 10, 60);
            Assert.IsTrue(egg.Whole);
            Assert.AreEqual(1, Drawn(egg));
            egg.Show(true, 11, 0);
            Assert.IsFalse(egg.Whole, "no whole egg stands there after the hatch");
            Assert.AreEqual(egg.Plates, Drawn(egg), "every plate is there as it breaks");
            egg.Show(true, 11.5, 0);
            Assert.AreEqual(egg.Plates, Drawn(egg), "still in the air");
            egg.Show(true, 11 + ShrineEgg.FlySeconds + 0.1, 0);
            Assert.AreEqual(egg.Staying, Drawn(egg), "only the cup");
        }

        [Test]
        public void AnEggFirstSeenAfterTheHatchIsAlreadyBrokenAndANewMatchHasItWhole()
        {
            ShrineEgg egg = Egg();
            egg.Show(true, 200, 0);
            Assert.AreEqual(egg.Staying, Drawn(egg), "nothing flies late");
            egg.Show(false, 0, 90);
            Assert.IsTrue(egg.Whole);
            Assert.AreEqual(1, Drawn(egg));
            egg.Show(true, 5, 0);
            Assert.AreEqual(egg.Plates, Drawn(egg), "and it breaks again");
        }

        [Test]
        public void ItShakesHarderTowardTheHatchAndIsStillLongBefore()
        {
            Assert.AreEqual(0f, ShrineEgg.ShakeAt(60));
            Assert.Greater(ShrineEgg.ShakeAt(5), 0f);
            Assert.Greater(ShrineEgg.ShakeAt(1), ShrineEgg.ShakeAt(5));
            Assert.LessOrEqual(ShrineEgg.ShakeAt(0), 1f);
        }

        [Test]
        public void PlatesFlyOutwardAndAreGoneAtTheEnd()
        {
            var home = new Vector3(0.7f, 1.6f, 0f);
            ShrineEgg.Fly(home, 1.1f, 3, 0f, out Vector3 at, out Quaternion turn, out float size);
            Assert.AreEqual(0f, (at - home).magnitude, 1e-4f, "it starts where it was");
            Assert.AreEqual(1f, size, 1e-4f);
            ShrineEgg.Fly(home, 1.1f, 3, 0.3f, out at, out turn, out size);
            Assert.Greater(at.x, home.x + 0.5f);
            Assert.Greater(at.y, home.y);
            ShrineEgg.Fly(home, 1.1f, 3, ShrineEgg.FlySeconds, out at, out turn, out size);
            Assert.AreEqual(0f, size, 1e-3f);
        }

        [Test]
        public void IslandsAreCountedBySharedSpots()
        {
            var a = Vector3.zero; var b = Vector3.right; var c = Vector3.up; var far = Vector3.one * 5f;
            int[] of = ShrineEgg.Islands(new[] { a, b, c, b, c, Vector3.one, far, far + b, far + c }, new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 }, out int count);
            Assert.AreEqual(2, count);
            Assert.AreEqual(of[0], of[5], "two triangles that touch");
            Assert.AreNotEqual(of[0], of[6]);
        }

        // ---- the side it is seen from ----

        /// <summary>The arch over the egg, as placed and turned half way round: the shot sees nearly all of the egg either way.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void TheArchLeavesTheEggClearFromTheShotsSide(bool halfTurn)
        {
            WorldKitCatalog cat = WorldKitCatalog.Load();
            WorldPlan plan = WorldDresser.Plan(SkybreakBasinMap.BuildSkybreakBasin(GameConfig.CreateDefault()), BasesFile.Load(), cat.Centroid, cat.Body);
            WorldPlacement egg = plan.Placements.Single(p => p.Piece == ShrineEgg.Piece), core = plan.Placements.Single(p => p.Piece == "cm_shrine_core");
            List<Vector3> arch = Triangles(cat, core, halfTurn), shell = Triangles(cat, egg, false);
            var points = new List<Vector3>();
            for (int i = 0; i + 2 < shell.Count; i += 24) points.Add((shell[i] + shell[i + 1] + shell[i + 2]) / 3f);
            float shot = Clear(arch, points, egg.Matrix.GetColumn(3), HatchShot.UnityYaw);
            float match = Clear(arch, points, egg.Matrix.GetColumn(3), (float)CameraHeading.UnityYaw(CameraHeading.Creator));
            Assert.Greater(shot, 0.9f, "the arch is out of the way");
            Assert.Greater(match, 0.9f, "and the egg stands clear inside the arch for the player too");
        }

        static List<Vector3> Triangles(WorldKitCatalog cat, in WorldPlacement p, bool halfTurn)
        {
            GameObject model = cat.Find(p.Piece);
            Matrix4x4 place = halfTurn ? p.Matrix * Matrix4x4.Rotate(Quaternion.Euler(0f, 180f, 0f)) : p.Matrix;
            var list = new List<Vector3>();
            foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                Matrix4x4 m = place * model.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                Vector3[] v = mf.sharedMesh.vertices;
                foreach (int i in mf.sharedMesh.triangles) list.Add(m.MultiplyPoint3x4(v[i]));
            }
            return list;
        }

        static float Clear(List<Vector3> arch, List<Vector3> points, Vector3 aim, float yaw)
        {
            Vector3 eye = aim - Quaternion.Euler((float)GameplayCamera.PitchDeg, yaw, 0f) * Vector3.forward * (float)GameplayCamera.Distance;
            int seen = 0;
            foreach (Vector3 p in points)
            {
                Vector3 d = p - eye;
                float reach = 1f - 1f / d.magnitude;   // the last unit is the egg itself and the pedestal under it
                bool hit = false;
                for (int i = 0; i + 2 < arch.Count && !hit; i += 3) hit = Hits(eye, d, reach, arch[i], arch[i + 1], arch[i + 2]);
                if (!hit) seen++;
            }
            return points.Count > 0 ? (float)seen / points.Count : 0f;
        }

        static bool Hits(Vector3 o, Vector3 d, float reach, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 e1 = b - a, e2 = c - a, h = Vector3.Cross(d, e2);
            float det = Vector3.Dot(e1, h);
            if (Mathf.Abs(det) < 1e-9f) return false;
            Vector3 s = o - a, q = Vector3.Cross(s, e1);
            float u = Vector3.Dot(s, h) / det, v = Vector3.Dot(d, q) / det, t = Vector3.Dot(e2, q) / det;
            return u >= 0f && v >= 0f && u + v <= 1f && t > 0f && t < reach;
        }

        // ---- the shot ----

        [Test]
        public void WithoutAMatchOnScreenTheButtonHatchesAtOnce()
        {
            int sent = 0;
            HatchShot.Press(() => sent++);
            Assert.AreEqual(1, sent);
            Assert.IsFalse(HatchShot.On);
        }

        [Test]
        public void TheShotIsOverSixSecondsAfterTheHatch()
        {
            Assert.IsFalse(HatchShot.Over(double.NaN), "no hatch yet");
            Assert.IsFalse(HatchShot.Over(3));
            Assert.IsTrue(HatchShot.Over(HatchShot.AfterSeconds + 0.1));
            Assert.Greater(HatchShot.AfterSeconds, HatchWalk.ArrivesAt + 1, "it still sees him look about where the rules have him");
        }

        const double Never = double.PositiveInfinity;
        static readonly Vector3 Nest = new Vector3(56, 3, -8), Place = new Vector3(56.5f, 1, -14.5f), Gate = new Vector3(56, 1, -13.5f);

        [Test]
        public void TheBabyComesOutWhereTheEggStoodAndStandsThere()
        {
            foreach (double t in new[] { 0, 0.1, 0.3, HatchWalk.OutSeconds, 1.0, HatchWalk.LeavesAt })
                Assert.AreEqual(Nest, HatchWalk.Along(Nest, Gate, Place, (float)HatchWalk.Way(t, Never)), "at " + t + " s");
            Assert.Greater(HatchWalk.Lift(0.08, Never), 0.92f * 0.7f, "it is up out of the shell at once");
            Assert.Greater(HatchWalk.Lift(0.25, Never), 1.3f);
            Assert.AreEqual(0f, HatchWalk.Lift(HatchWalk.OutSeconds, Never), 1e-4f, "down on the pedestal");
            Assert.AreEqual(0f, HatchWalk.Lift(1.0, Never), 1e-6f, "standing on it");
            Assert.GreaterOrEqual(HatchWalk.LeavesAt - HatchWalk.OutSeconds, 0.5, "long enough to be seen");
        }

        /// <summary>The earliest blow the rules allow: the claw's wind-up starts in the tick of the hatch.</summary>
        [Test]
        public void ItIsThereBeforeItsVeryFirstBlowLands()
        {
            World w = World.CreateWorld(new WorldOptions { Seed = 1, TeamSize = 8, HumanTeam = TeamId.Azure, HumanClass = ClassId.Warrior, Config = GameConfig.CreateDefault() });
            double tick = 1.0 / w.Config.SimHz, lands = w.Dur.KaijuClawWindup * tick, sees = 0;
            while (!HatchWalk.MustBeThere(false, lands - sees)) sees += 1 / 30.0;
            double there = HatchWalk.Arrival(sees);
            Assert.Less(there, lands - 0.05, "seen standing there before the claw lands");
            Assert.GreaterOrEqual(HatchWalk.Clock(there, sees), HatchWalk.OutSeconds - 1e-9, "out of the climb, full size");
            double was = 0;
            for (double t = 0; t < 1; t += 1 / 60.0)
            {
                double c = HatchWalk.Clock(t, sees);
                Assert.That(c - was, Is.InRange(0, 0.05), "no jump in the climb at " + t);
                was = c;
                Assert.AreEqual(t, HatchWalk.Clock(t, Never), "nobody near: the climb of before");
                Assert.AreEqual(t, HatchWalk.Clock(t, 0.5), "nearly out already");
            }
        }

        /// <summary>The arch's legs stand on the line from corner to corner, across the match camera's view: he goes under it, not through a leg.</summary>
        [Test]
        public void ItGoesUnderTheArchAndNotThroughItsLeg()
        {
            Assert.AreEqual(0.65, HatchWalk.OutSeconds, "the landing, where the sound and the thud are");
            for (float way = 0.02f; way < 1f; way += 0.01f)
            {
                Vector3 p = HatchWalk.Along(Nest, Gate, Place, way) - Nest;
                float along = Mathf.Abs(p.x - p.z) * 0.7071f, off = Mathf.Abs(p.x + p.z) * 0.7071f;   // on the arch's line, away from it
                if (off < 1.2f) Assert.Less(along, 0.6f, "he is still under the arch at " + way);
            }
        }

        [Test]
        public void ThenItBoundsBetweenTheTowersToTheRulesPlace()
        {
            Assert.AreEqual(1, HatchWalk.Way(HatchWalk.ArrivesAt, Never), 1e-9);
            Assert.AreEqual(Place, HatchWalk.Along(Nest, Gate, Place, 1f));
            float last = 0;
            Vector3 was = Nest;
            for (double t = HatchWalk.LeavesAt; t <= HatchWalk.ArrivesAt; t += 1 / 60.0)
            {
                float way = (float)HatchWalk.Way(t, Never);
                Assert.GreaterOrEqual(way, last);
                Vector3 p = HatchWalk.Along(Nest, Gate, Place, way);
                Assert.Less(Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(was.x, 0, was.z)), 0.25f, "no jump at " + t);
                if (p.z < -11f && p.z > -13f) Assert.AreEqual(56f, p.x, 0.01f, "in the middle of the gap between the towers");
                Assert.GreaterOrEqual(HatchWalk.Lift(t, Never), 0f);
                last = way;
                was = p;
            }
            Assert.AreEqual(1, HatchWalk.Way(double.PositiveInfinity, Never), "never hatched in view: where the rules have him");
        }

        [Test]
        public void ABlowNeverComesFromWhereHeIsNot([Values(0.0, 0.3, 0.65, 1.0, 1.8, 2.5)] double strikes)
        {
            Assert.IsTrue(HatchWalk.MustBeThere(false, HatchWalk.HurrySeconds), "he sets off in time");
            Assert.IsTrue(HatchWalk.MustBeThere(true, Never));
            Assert.IsFalse(HatchWalk.MustBeThere(false, Never));
            double there = HatchWalk.Arrival(strikes);
            Assert.LessOrEqual(there, Math.Max(HatchWalk.OutSeconds, strikes + HatchWalk.HurrySeconds) + 1e-9);
            Assert.LessOrEqual(there, HatchWalk.ArrivesAt);
            Assert.AreEqual(1, HatchWalk.Way(there, strikes), 1e-9);
            Assert.AreEqual(0f, HatchWalk.Lift(there, strikes));
            Assert.AreEqual(HatchWalk.Way(strikes, Never), HatchWalk.Way(strikes, strikes), 1e-9, "he goes on from where he is");
            Assert.AreEqual(HatchWalk.Lift(strikes, Never), HatchWalk.Lift(strikes + 1e-6, strikes), 1e-3f);
        }

        [Test]
        public void TheClimbLandsWhenHeDoesAndAtFullSize()
        {
            double lands = KaijuAnimator.HatchClipTime(HatchWalk.OutSeconds);
            Assert.AreEqual(KaijuAnimator.HatchClipLands, lands, 1e-9);
            Assert.AreEqual(KaijuAnimator.HatchClipFrom, KaijuAnimator.HatchClipTime(0), 1e-9);
            Assert.AreEqual(KaijuAnimator.HatchClipFrom, KaijuAnimator.HatchClipTime(double.NaN), 1e-9);
            Assert.AreEqual(lands + 1, KaijuAnimator.HatchClipTime(HatchWalk.OutSeconds + 1), 1e-9, "then at its own pace");
            Assert.AreEqual(1f, KaijuAnimator.HatchGrowth(lands), 1e-6f);
            float last = 0;
            for (double t = 0; t < HatchWalk.OutSeconds; t += 0.01)
            {
                float size = KaijuAnimator.HatchGrowth(KaijuAnimator.HatchClipTime(t));
                Assert.GreaterOrEqual(size, last);
                last = size;
            }
            // the artist's numbers at frames 16, 24, 32 and 40 (YoungKaijuHatchling_report.json)
            foreach ((int frame, float size) in new[] { (16, 0.5176f), (24, 0.6731f), (32, 0.8362f), (40, 0.9817f) })
                Assert.AreEqual(size, KaijuAnimator.HatchGrowth(frame / 30.0), 0.015f, "frame " + frame);
        }

        [Test]
        public void ABabyWithNothingToDoIsNeverAStillPicture()
        {
            const double look = 5.0, shake = 1.6;
            double still = 0;
            var seen = new System.Collections.Generic.HashSet<int>();
            for (double t = 0; t < 20; t += 1 / 60.0)
            {
                int what = KaijuAnimator.Standing(t, look, shake, out double at, out float weight);
                seen.Add(what);
                Assert.That(weight, Is.InRange(0f, 1f));
                Assert.That(at, Is.InRange(0.0, look));
                still = weight > 0.1f ? 0 : still + 1 / 60.0;
                Assert.Less(still, 0.8, "at " + t + " s");
            }
            CollectionAssert.AreEquivalent(new[] { 0, 1, 2 }, seen, "it looks about, shakes itself, breathes");
        }

        // ---- the camera ----

        [Test]
        public void AShotTurnsTheRigAtTheSamePitchAndPlayKeepsItsOwn()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            Assert.AreEqual(0f, Quaternion.Angle(GameplayCamera.Rotation(cfg), CameraFollowTarget.RigRotation(cfg, null)), 0.01f);
            Vector3 e = CameraFollowTarget.RigRotation(cfg, HatchShot.UnityYaw).eulerAngles;
            Assert.AreEqual(GameplayCamera.PitchDeg, e.x, 0.01);
            Assert.AreEqual(HatchShot.UnityYaw, e.y, 0.01f);
        }

        [Test]
        public void AShotEndsWithACutNotAFlight()
        {
            var follow = new CameraFollow(0, -1);
            var f = new CameraFollowInput { Dt = 1.0 / 60, MinX = -200, MaxX = 200, MinZ = -200, MaxZ = 200, HumanX = 100, HumanZ = 50, Override = true, OverrideX = 56, OverrideZ = 8 };
            follow.Step(f);
            follow.Step(f);
            Assert.AreEqual(56, follow.SX.X, 0.5);
            f.Override = false;
            follow.CutTo(f);
            follow.Step(f);
            Assert.AreEqual(100, follow.SX.X, 0.5);
            Assert.AreEqual(50 - GameplayCamera.ScreenUpOffset, follow.SZ.X, 0.5);
        }

        // ---- the young kaiju ----

        [TestCase(0)]
        [TestCase(90)]
        [TestCase(180)]
        [TestCase(270)]
        public void TheFollowSideSeesHisFace(int facingDeg)
        {
            double facing = facingDeg * Math.PI / 180;
            float yaw = JuvenileFollow.Side(225f, facing, null);
            Vector3 look = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, face = SimSpace.ToWorld(Math.Cos(facing), 0, Math.Sin(facing));
            Assert.Less(Vector3.Dot(look, face), -0.6f, "he faces the camera, side " + yaw);
        }

        [Test]
        public void ABuildingInTheWayMovesTheFollowToAnotherSide()
        {
            double facing = Math.PI * 0.25;
            float open = JuvenileFollow.Side(225f, facing, null);
            Assert.AreNotEqual(open, JuvenileFollow.Side(225f, facing, y => Mathf.Abs(Mathf.DeltaAngle(y, open)) < 1f ? 4 : 0));
        }

        [Test]
        public void ATreeBetweenTheCameraAndHimIsInTheWayAndOneBesideHimIsNot()
        {
            var tree = new SeeThroughCylinder { X = 0, Z = 3, R = 1, Y0 = 0, Y1 = 5, Soft = true, Id = 1 };
            Assert.IsTrue(GroundView.Covers(0, 19, 13, 0, 0, 0, 1.3, 3.5, tree));
            tree.X = 8;
            Assert.IsFalse(GroundView.Covers(0, 19, 13, 0, 0, 0, 1.3, 3.5, tree));
            tree.X = 0; tree.Z = -4;
            Assert.IsFalse(GroundView.Covers(0, 19, 13, 0, 0, 0, 1.3, 3.5, tree), "behind him");
        }

        // ---- the loading screen ----

        [Test]
        public void TheDarkCurtainStaysOpenWhileTheLoadingScreenIsUp()
        {
            Assert.AreEqual(0f, FlowDirector.CurtainAlpha(true));
            Assert.AreEqual(1f, FlowDirector.CurtainAlpha(false), "every other load is still covered");
        }

        [Test]
        public void TheFirstPictureIsForTheDemoPlayerOnlyAndAlwaysGoes()
        {
            Assert.IsTrue(BootCurtain.Wanted(true, false, false, true));
            Assert.IsFalse(BootCurtain.Wanted(false, false, false, true), "a normal build starts as before");
            Assert.IsFalse(BootCurtain.Wanted(true, true, false, true), "never in the editor");
            Assert.IsFalse(BootCurtain.Wanted(true, false, true, true));
            Assert.IsFalse(BootCurtain.Wanted(true, false, false, false), "no screen");
            Assert.IsFalse(BootCurtain.MayGo(1f, false, false, false), "the menu is not there yet");
            Assert.IsTrue(BootCurtain.MayGo(0.1f, true, false, false));
            Assert.IsTrue(BootCurtain.MayGo(0.1f, false, true, false));
            Assert.IsTrue(BootCurtain.MayGo(0.1f, false, false, true));
            Assert.IsTrue(BootCurtain.MayGo(BootCurtain.CapSeconds + 0.1f, false, false, false), "whatever happens it goes");
            Assert.IsFalse(BootCurtain.MayGo(-1f, true, true, true), "nothing is built yet");
        }

        [Test]
        public void TheDemoLoadingScreenIsThePaintingTheStoryThreeKeysAndTheBar([Values] bool wood, [Values] bool moves)
        {
            Hud.MovesCorner.Override = moves;
            Assert.AreEqual(moves ? 5 : 3, LoadingScreen.DemoKeys.Length, "the two moves wait for the owners");
            DemoBuild.On = true;
            MenuLook.WoodMenus = wood;
            var go = new GameObject("Loading Test", typeof(RectTransform));
            _made.Add(go);
            LoadingScreen s = go.AddComponent<LoadingScreen>();
            typeof(LoadingScreen).GetMethod("Build", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(s, null);
            string[] words = s.Canvas.GetComponentsInChildren<Text>(false).Where(t => t.text.Length > 0).Select(t => t.text).ToArray();
            Assert.AreEqual("Two teams. One hill. One egg.", LoadingScreen.DemoStory);
            foreach (string must in new[] { LoadingScreen.DemoStory, LoadingScreen.DemoLine, "Move", "Swing", "Pick up" }.Concat(LoadingScreen.DemoKeys.Select(k => k.word))) CollectionAssert.Contains(words, must);
            Assert.LessOrEqual(words.Length, moves ? 11 : 8, "nothing else but the letters on the key caps");
            // Readable on a 768-line laptop, inside the left column (the fighters stand on the right), and nothing overlaps.
            foreach (Text t in s.Canvas.GetComponentsInChildren<Text>(false).Where(t => t.text.Length > 0)) Assert.GreaterOrEqual(t.fontSize * 768f / 1080f, 16f, t.name);
            Graphic[] drawn = s.Canvas.GetComponentsInChildren<Graphic>(false).Where(g => g.enabled).ToArray();
            Graphic[] papers = drawn.Where(g => g.name.EndsWith(" Paper")).ToArray();
            CollectionAssert.AreEquivalent(new[] { "Story Paper", "Keys Paper", "Line Paper" }, papers.Select(p => p.name), "the story, the keys and the line each have their plate");
            foreach (Graphic p in papers) Assert.AreEqual(wood, p is Image, p.name + ": painted paper or a bold plate");
            foreach ((string action, string word) in LoadingScreen.DemoKeys)
            {
                Transform key = s.Canvas.GetComponentsInChildren<RectTransform>(false).Single(t => t.name == "Key " + action);
                Assert.IsTrue(drawn.Any(g => !(g is Text) && g.transform.IsChildOf(key)), "a key or a mouse is drawn for " + word);
            }
            // Every key and its word stands on the paper, clear of the next one.
            Rect On(RectTransform r) { var c = new Vector3[4]; r.GetWorldCorners(c); for (int i = 0; i < 4; i++) c[i] = s.Canvas.transform.InverseTransformPoint(c[i]); return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y); }
            Rect paper = On(papers.Single(p => p.name == "Keys Paper").rectTransform);
            Rect[] signs = s.Canvas.GetComponentsInChildren<RectTransform>(false).Where(t => LoadingScreen.DemoKeys.Any(k => t.name == "Key " + k.action || t.name == "Key Word " + k.action)).Select(On).ToArray();
            Assert.AreEqual(2 * LoadingScreen.DemoKeys.Length, signs.Length);
            if (!moves)   // the card the owners approved
            {
                // 104 as always; the painted sheet has its torn edge round that, like the two other sheets
                WoodSprites.Part sheet = WoodSprites.Parts["paper"];
                Assert.AreEqual(wood ? 104f + sheet.T + sheet.B : 104f, papers.Single(p => p.name == "Keys Paper").rectTransform.sizeDelta.y, 0.01f);
                foreach ((string action, string word) in LoadingScreen.DemoKeys) Assert.AreEqual(49.5f, s.Canvas.GetComponentsInChildren<RectTransform>(false).Single(t => t.name == "Key " + action).sizeDelta.y, 0.01f, word);
            }
            for (int i = 0; i < signs.Length; i++)
            {
                Assert.IsTrue(signs[i].xMin >= paper.xMin && signs[i].xMax <= paper.xMax && signs[i].yMin >= paper.yMin && signs[i].yMax <= paper.yMax, signs[i] + " off the paper " + paper);
                for (int j = 0; j < i; j++) Assert.IsFalse(signs[i].Overlaps(signs[j]), signs[i] + " on " + signs[j]);
            }
            foreach (Graphic p in papers) if (p.name != "Keys Paper") Assert.IsFalse(On(p.rectTransform).Overlaps(paper), p.name);
            Assert.IsTrue(drawn.Any(g => g is VectorShape && g.name == "Bar"), "the bar");
            string painting = wood ? "bg-main" : "bg-hill";
            Assert.IsTrue(drawn.Any(g => g is RawImage i && i.texture != null && i.texture.name == painting), "the title painting");
        }
    }
}
