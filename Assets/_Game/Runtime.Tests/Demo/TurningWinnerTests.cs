using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The live fighter on the results page: his turn, his place, his files, and that nothing of him stays behind.</summary>
    public sealed class TurningWinnerTests
    {
        ArtCatalog _pack;
        GameObject _model;
        AnimationClip[] _clips;
        readonly List<string> _asked = new List<string>();

        [SetUp]
        public void SetUp()
        {
            _model = new GameObject("Model");
            _clips = new[] { ResultStage.Victory, ResultStage.VictoryLoop, ResultStage.Defeat, ResultStage.DefeatLoop }.Select(n => new AnimationClip { name = n }).ToArray();
            _pack = ScriptableObject.CreateInstance<ArtCatalog>();
            _pack.Entries = new[] { new ArtEntry { Key = ArtMapping.WarriorNew, Model = _model, Clips = _clips } };
            ArtMapping.SetNewWarriorForTests(true);
            ArtMapping.SetNewMinerForTests(true);
            _asked.Clear();
            Files(path => path == ResultFigure.Folder + ArtMapping.WarriorNew ? _pack : null);
        }

        [TearDown]
        public void TearDown()
        {
            ResultFigure.Drop();
            ResultFigure.FilesForTests = null;
            ResultFigure.SetLiveForTests(null);
            ArtMapping.SetNewWarriorForTests(null);
            ArtMapping.SetNewMinerForTests(null);
            foreach (AnimationClip c in _clips) Object.DestroyImmediate(c);
            Object.DestroyImmediate(_pack);
            Object.DestroyImmediate(_model);
        }

        void Files(Func<string, ArtCatalog> at) => ResultFigure.FilesForTests = path =>
        {
            _asked.Add(path);
            return at(path);
        };

        // ---- the switch, the fallback, the unload

        [Test]
        public void OneLineGoesBackToTheStillPicture()
        {
            Assert.IsTrue(ResultFigure.On, "the build shows the live fighter");
            ResultFigure.SetLiveForTests(false);
            ResultStage.Prepare(ClassId.Warrior, MatchResult.Azure);
            var stage = new ResultStage();
            Assert.AreEqual(ResultStage.Showing.Still, stage.Open(ClassId.Warrior, TeamId.Azure, MatchResult.Azure, 1f));
            Assert.IsEmpty(_asked, "and loads nothing for it");
            Assert.IsFalse(stage.Built);
        }

        [Test]
        public void AClassWithoutTheFilesKeepsItsStillPicture()
        {
            ResultFigure.Want(ClassId.Warrior);
            Assert.IsNotNull(ResultFigure.Entry);
            foreach (ClassId cls in new[] { ClassId.Miner, ClassId.Builder, ClassId.Healer })
            {
                ResultFigure.Want(cls);
                Assert.IsNull(ResultFigure.Entry, cls + " has no files here");
                Assert.IsFalse(ResultFigure.Loading, cls + ": the page does not wait for what will not come");
            }
            // half a set is no set
            _pack.Entries[0].Clips = new[] { _clips[2], _clips[3] };
            ResultFigure.Want(ClassId.Warrior);
            Assert.IsNull(ResultFigure.Entry);
        }

        [Test]
        public void ADrawAsksForNothing()
        {
            ResultStage.Prepare(ClassId.Warrior, MatchResult.Draw);
            Assert.IsEmpty(_asked);
            Assert.IsFalse(ResultStage.Won(MatchResult.Draw, TeamId.Azure));
            Assert.IsTrue(ResultStage.Won(MatchResult.Crimson, TeamId.Crimson));
            Assert.IsFalse(ResultStage.Won(MatchResult.Crimson, TeamId.Azure));
        }

        [Test]
        public void TheFilesGoWhenThePageCloses()
        {
            ResultStage.Prepare(ClassId.Warrior, MatchResult.Azure);
            Assert.IsTrue(ResultFigure.Held);
            ResultStage.Prepare(ClassId.Warrior, MatchResult.Azure);
            Assert.AreEqual(1, _asked.Count, "asked for once");
            var stage = new ResultStage();
            stage.Release();
            Assert.IsFalse(ResultFigure.Held);
            Assert.IsNull(ResultFigure.Entry);
            Assert.IsFalse(ResultFigure.Loading);
            Assert.AreEqual(ResultStage.Showing.Closed, stage.State);
            stage.Release();   // twice is fine
        }

        [Test]
        public void PlayAgainBeforeTheFilesArriveLeavesNothingBehind()
        {
            string path = ResultFigure.PathOf(ClassId.Warrior);
            ResultFigure.Want(ClassId.Warrior);
            new ResultStage().Release();          // Play again, at once
            ResultFigure.Arrived(path, _pack);    // and only now they come
            Assert.IsFalse(ResultFigure.Held);
            Assert.IsNull(ResultFigure.Entry);

            // the next match ends while the first load is still on its way: a late answer for another class is not taken for this one
            Files(p => null);
            ResultFigure.Want(ClassId.Miner);
            ResultFigure.Arrived(path, _pack);
            Assert.IsNull(ResultFigure.Entry);
        }

        // ---- the turn

        [Test]
        public void HeTurnsRoundOnceTowardHisLeftAndStandsStillAgain()
        {
            Assert.AreEqual(0f, ResultStage.TurnAt(-1));
            Assert.AreEqual(0f, ResultStage.TurnAt(0.6));
            Assert.AreEqual(-180f, ResultStage.TurnAt(0.6 + 4.1), 0.01f, "half way at half time");
            Assert.AreEqual(-360f, ResultStage.TurnAt(0.6 + 8.2 - 1e-4), 0.01f);
            Assert.AreEqual(0f, ResultStage.TurnAt(0.6 + 8.2), "facing us, where 360 is 0");
            Assert.AreEqual(0f, ResultStage.TurnAt(9.6));
            float last = 0f, fastest = 0f;
            for (double t = 0.6; t < 8.79; t += 1 / 60.0)
            {
                float a = ResultStage.TurnAt(t);
                Assert.LessOrEqual(a, last + 1e-4f, "never back");
                Assert.Less(last - a, 0.9f, "never a jump, at " + t);
                fastest = Mathf.Max(fastest, last - a);
                last = a;
            }
            Assert.AreEqual(52f, fastest * 60f, 0.5f, "degrees a second");
            Assert.AreEqual(ResultStage.TurnAt(3.0), ResultStage.TurnAt(3.0 + 9.6), 1e-3f, "and again in the next round");
            Assert.AreEqual(3.0, ResultStage.RoundSeconds / 3.2, 1e-9, "a whole number of loops of the clip");
        }

        // ---- his place, and what he costs

        /// <summary>Where a point on his axis lands on the page, through the camera and its window.</summary>
        static Vector2 OnPage(in ResultStage.Spot s, float up, float aside)
        {
            var from = new Vector3(0f, ResultStage.EyeHeight, ResultStage.Away);
            Quaternion toCam = Quaternion.Inverse(Quaternion.LookRotation(new Vector3(0f, ResultStage.LookHeight, 0f) - from, Vector3.up));
            Vector3 p = toCam * (new Vector3(-aside, up, 0f) - from);
            Vector4 w = ResultStage.Window(s);
            return new Vector2(Mathf.LerpUnclamped(s.Picture.xMin, s.Picture.xMax, (p.x / p.z - w.x) / (w.y - w.x)),
                Mathf.LerpUnclamped(s.Picture.yMax, s.Picture.yMin, (p.y / p.z - w.z) / (w.w - w.z)));
        }

        [Test]
        public void HisFeetStandOnTheGroundLineAtTheAgreedSize()
        {
            foreach (bool won in new[] { true, false })
            {
                ResultStage.Spot s = ResultStage.SpotFor(won);
                if (!won) s = s.Seen(0f);   // the part he is drawn in changes nothing
                Vector2 feet = OnPage(s, 0f, 0f), aim = OnPage(s, ResultStage.LookHeight, 0f), side = OnPage(s, ResultStage.LookHeight, 1f);
                Assert.AreEqual(s.AxisX, feet.x, 0.1f);
                Assert.AreEqual(s.GroundY, feet.y, 0.5f);
                Assert.AreEqual(won ? 368f : 350f, side.x - aim.x, 0.5f, "page pixels to a metre");
            }
        }

        [Test]
        public void HisPictureIsAsSharpAsTheScreenAndStaysSmall()
        {
            ResultStage.Spot seen = ResultStage.Win.Seen(0f), wide = ResultStage.Win.Seen(320f);
            Assert.AreEqual(0f, seen.Picture.xMin, 1e-3f, "nothing is drawn past the edge of the screen");
            Assert.AreEqual(ResultStage.Win.Picture.xMax, seen.Picture.xMax, 1e-3f);
            Assert.AreEqual(ResultStage.Win.Picture.xMin, wide.Picture.xMin, 1e-3f, "a very wide screen shows his whole swing");
            Assert.AreEqual(ResultStage.Win.Picture.xMin, ResultStage.Win.Seen(900f).Picture.xMin, 1e-3f);
            Vector2Int hd = ResultStage.PixelsFor(seen, 1f), uhd = ResultStage.PixelsFor(seen, 2f);
            Assert.AreEqual(ResultStage.Win.Picture.height * 2f, hd.y, 1f, "two pixels for one at 1080p: every edge is an average of four");
            Assert.GreaterOrEqual(uhd.y, ResultStage.Win.Picture.height * 2f * 1.5f, "and one and a half at 4K");
            Assert.LessOrEqual(ResultStage.PixelsFor(ResultStage.Win, 4f).y, ResultStage.TallestPx + 1);
            // the whole page's fighter: his picture, his shadows, and two 2048 pictures at a byte a pixel with their smaller copies
            const long MB = 1024 * 1024, Pictures = 2L * 2048 * 2048 * 4 / 3;
            foreach (ClassId cls in ClassIds.All)
                foreach (bool won in new[] { true, false })
                {
                    ResultStage.Spot s = ResultStage.SpotFor(won, cls, 0f);
                    long picture = ResultStage.PictureBytes(ResultStage.PixelsFor(s, 1f));
                    Assert.LessOrEqual(picture, 25 * MB, cls + ", 1080p");
                    Assert.LessOrEqual(ResultStage.PictureBytes(ResultStage.PixelsFor(s, 2f)), 55 * MB, cls + ", 4K");
                    Assert.LessOrEqual(picture + ResultFigureLook.ShadowBytes + Pictures, 55 * MB, cls + ", all of him at 1080p");
                }
        }

        // ---- his light

        [Test]
        public void HisLightsHangOnTheCameraAndNothingBurnsOut()
        {
            Vector3 away = Quaternion.Euler(-10f, 192f, 0f) * Vector3.forward;   // his camera looks up a little
            Vector3 key = ResultFigureLook.InWorld(ResultFigureLook.Lamps[0].Toward, away);
            var flat = new Vector3(away.x, 0f, away.z).normalized;
            Assert.AreEqual(1f, key.magnitude, 1e-4f);
            Assert.Less(Vector3.Dot(key, flat), -0.5f, "the key light is on our side");
            Assert.Less(Vector3.Dot(key, Vector3.Cross(Vector3.up, flat)), -0.5f, "from the left");
            Assert.Greater(key.y, 0.5f, "and from above");
            for (int i = 1; i < ResultFigureLook.Shadows; i++) Assert.Greater(ResultFigureLook.Lamps[i].Toward.y, 0.5f, "the edge lights are behind him");
            float side = ResultFigureLook.Lamps[3].Colour.y + ResultFigureLook.Sky.y, front = side + ResultFigureLook.Lamps[0].Colour.y;
            Assert.Greater(front / side, 2.2f, "a real shadow side");
            foreach (ResultFigureLook.Lamp l in ResultFigureLook.Lamps) Assert.IsTrue(l.Colour.x > 0f && l.Colour.y > 0f && l.Colour.z > 0f);
        }

        [Test]
        public void TheStageGetsReadyInTheLastTenSecondsOnly()
        {
            Assert.IsFalse(ResultsScreen.Rehearses(10.1, false));
            Assert.IsTrue(ResultsScreen.Rehearses(10, false));
            Assert.IsTrue(ResultsScreen.Rehearses(0.1, false));
            Assert.IsFalse(ResultsScreen.Rehearses(0, false));
            Assert.IsFalse(ResultsScreen.Rehearses(5, true), "a match that does not end by itself");
            Assert.Less(((int)ResultStage.Part.Ready + 1) * ResultStage.StepFrames / 30.0, ResultsScreen.RehearseSeconds * 0.5, "at 30 frames a second there is time to spare for loading");
        }

        [Test]
        public void TheShadowIsAsWideAsHisStanceAndShrinksUnderAJump()
        {
            ResultStage.ShadowOf(-0.35f, 0.35f, 0f, 368f, out float middle, out float width, out float strength);
            Assert.AreEqual(0f, middle, 1e-3f);
            Assert.AreEqual(1.45f * 368f, width, 0.1f);
            Assert.AreEqual(1f, strength);
            ResultStage.ShadowOf(-0.35f, 0.35f, 0.3f, 368f, out _, out float inAir, out float weaker);
            Assert.Less(inAir, width * 0.8f);
            Assert.Less(weaker, 0.7f);
            ResultStage.ShadowOf(-0.05f, 0.05f, 0f, 368f, out _, out float fromTheSide, out _);
            Assert.Less(fromTheSide, width);
        }

        // ---- the files

        static AnimationClip[] In(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal)).ToArray();

        const string Source = "Assets/_Game/Art/_source~/new_models/";

        /// <summary>Every fighter who has the file. A new one is tested as soon as his file is there; nothing is added here.</summary>
        static IEnumerable<string> Turning() => ArtMapping.Models.Where(m => ArtMapping.ResultClips(m) != null && File.Exists(ArtMapping.ResultClips(m))).Select(m => m.Key);

        [Test]
        public void AllSixAreThere() =>
            CollectionAssert.IsSubsetOf(new[] { ArtMapping.WarriorNew, ArtMapping.MinerNew, ArtMapping.FarmerNew, ArtMapping.DemolitionsNew, ArtMapping.BuilderNew, ArtMapping.HealerNew }, Turning());

        /// <summary>The room build_victory.py measured, at every angle of the turn: a staff or a thrown bar never meets the picture's edge.</summary>
        [Test]
        public void EveryFighterAndWhatHeThrowsStaysInsideHisPicture([ValueSource(nameof(Turning))] string key)
        {
            string file = Directory.GetFiles(Source, "*_victory_report.json").SingleOrDefault(f => File.ReadAllText(f).Contains("\"model\": \"" + key + "\""));
            Assert.IsNotNull(file, "build_victory.py leaves a report for " + key);
            var said = JsonUtility.FromJson<Report>(File.ReadAllText(file));
            const float Spare = 4f;   // his outline
            ClassId cls = Class(key);
            void Fits(int[] box, bool won, float metre, string what)   // the report measures him at the first picture's 368 and 350
            {
                ResultStage.Spot s = ResultStage.SpotFor(won, cls, 900f);   // all of him: a very wide screen
                float size = s.Metre / metre;
                Assert.AreEqual(4, box.Length, what);
                Assert.Greater(-Spare + size * box[0], s.Picture.xMin - s.AxisX, key + " " + what + ", left");
                Assert.Less(Spare + size * box[1], s.Picture.xMax - s.AxisX, key + " " + what + ", right");
                Assert.Greater(-Spare + size * box[2], s.GroundY - s.Picture.yMax, key + " " + what + ", below");
                Assert.Less(Spare + size * box[3], s.GroundY - s.Picture.yMin, key + " " + what + ", above");
            }
            Fits(said.page.win_in, true, 368f, "cheering");
            Fits(said.page.win_turn, true, 368f, "turning");
            Fits(said.page.loss, false, 350f, "beaten");
        }

        static ClassId Class(string key) => ClassIds.All.Single(c => key.StartsWith(c.ToString(), StringComparison.Ordinal));

        /// <summary>page_room.py found where he stands so that nothing of him leaves the page or meets a box, frame by frame and all the way
        /// round. The game has the same numbers.</summary>
        [Test]
        public void EveryFighterStandsWhereAllHeSwingsStaysOnThePage([ValueSource(nameof(Turning))] string key)
        {
            var said = JsonUtility.FromJson<Report>(File.ReadAllText(Directory.GetFiles(Source, "*_victory_report.json").Single(f => File.ReadAllText(f).Contains("\"model\": \"" + key + "\""))));
            foreach (bool won in new[] { true, false })
            {
                ResultStage.Stand s = ResultStage.StandOf(won, Class(key));
                Numbers n = won ? said.stand.win : said.stand.loss;
                Assert.AreEqual((n.metre, n.axis, n.aside, n.away, n.small, n.start, n.hold, n.until), (s.Metre, s.Axis, s.Aside, s.Away, s.Small, s.Start, s.Hold, s.Until), key + (won ? " wins" : " loses"));
                Assert.GreaterOrEqual(s.Metre, 280f, "still big on the page");
                Assert.Greater(s.Small, 0.6f);
            }
        }

        /// <summary>His picture on the page: the feet stay on the ground line at every size, and he ends his entrance where the turn begins.</summary>
        [Test]
        public void ThePictureMovesInOnceAndKeepsHisFeetOnTheGround()
        {
            foreach (ClassId cls in ClassIds.All)
                foreach (bool won in new[] { true, false })
                {
                    ResultStage.Stand s = ResultStage.StandOf(won, cls);
                    ResultStage.Spot spot = ResultStage.SpotFor(won, cls, 0f);
                    s.At(0, 0f, out float axis, out float size);
                    Assert.AreEqual((s.Start, s.Small), (axis, size));
                    s.At(s.Until, 0f, out axis, out size);
                    Assert.AreEqual(1f, size, 1e-4f);
                    Assert.AreEqual(s.Axis + s.Metre * s.Aside, axis, 0.01f);
                    s.At(60, -360f, out axis, out _);
                    Assert.AreEqual(s.Axis + s.Metre * s.Aside, axis, 0.01f, "a full turn ends where it began");
                    float was = 0f;
                    for (double t = 0; t <= 9.6; t += 0.05)
                    {
                        float yaw = won ? ResultStage.TurnAt(t - 1.6) : 0f;
                        s.At(t, yaw, out axis, out size);
                        Assert.GreaterOrEqual(size, was - 1e-5f, "it only comes closer");
                        was = size;
                        Rect at = ResultStage.PlaceOf(spot, axis, size);
                        Assert.AreEqual(spot.GroundY, at.y + (spot.GroundY - spot.Picture.yMin) * size, 0.01f, "feet on the ground line");
                        Assert.IsTrue(at.xMin < 1.5f || spot.Picture.xMin <= ResultStage.SpotFor(won, cls, 900f).Picture.xMin + 0.01f, cls + ": what is left out lies past the edge of the page");
                    }
                }
        }

        [Test]
        public void TheLanternBrightensAsTheArtistSaid()
        {
            string json = File.ReadAllText(Source + "healer_lantern_glow.json");
            foreach (string clip in new[] { ResultStage.Victory, ResultStage.VictoryLoop })
            {
                int from = json.IndexOf("\"" + clip + "\": [[", StringComparison.Ordinal);
                Assert.Greater(from, 0, clip);
                string part = json.Substring(from, json.IndexOf("]]", from, StringComparison.Ordinal) + 1 - from);
                var keys = System.Text.RegularExpressions.Regex.Matches(part, @"\[([0-9.]+), ([0-9.]+)\]");
                Assert.Greater(keys.Count, 10);
                foreach (System.Text.RegularExpressions.Match k in keys)
                    Assert.AreEqual(double.Parse(k.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture),
                        ResultFigureLook.LampAt(clip, double.Parse(k.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)), 0.002, clip + " at " + k.Groups[1].Value);
            }
            Assert.AreEqual(ResultFigureLook.LampAt(ResultStage.Victory, 9), ResultFigureLook.LampAt(ResultStage.VictoryLoop, 0), 0.02f, "no jump into the loop");
            Assert.AreEqual(ResultFigureLook.LampAt(ResultStage.VictoryLoop, 1.45), ResultFigureLook.LampAt(ResultStage.VictoryLoop, 1.45 + 3.2), 1e-3f, "it goes round");
            Assert.AreEqual(-0.35f, ResultFigureLook.LampAt(ResultStage.Defeat, 1), "beaten");
            Assert.AreEqual(-0.35f, ResultFigureLook.LampAt(ResultStage.DefeatLoop, 1), "beaten");
        }

        [Serializable] sealed class Report { public Page page; public Stands stand; }
        [Serializable] sealed class Stands { public Numbers win, loss; }
        [Serializable] sealed class Numbers { public float metre, axis, aside, away, small, start, hold, until; }
        [Serializable] sealed class Page { public int[] win_in, win_turn, loss; }

        /// <summary>She throws the bar and catches it: the slot in her hand has a place of its own in the clip, not only a turn.</summary>
        [Test]
        public void ThePrybarReallyLeavesTheHand()
        {
            AnimationClip c = In(ArtMapping.ResultClips(ArtMapping.Spec(ArtMapping.DemolitionsNew))).Single(x => x.name == ResultStage.Victory);
            var track = AnimationUtility.GetCurveBindings(c).Where(b => b.path.EndsWith("handslot.r", StringComparison.Ordinal) && b.propertyName.StartsWith("m_LocalPosition", StringComparison.Ordinal))
                .Select(b => AnimationUtility.GetEditorCurve(c, b)).ToArray();
            Assert.AreEqual(3, track.Length, "x, y and z");
            Vector3 At(float t) => new Vector3(track[0].Evaluate(t), track[1].Evaluate(t), track[2].Evaluate(t));
            float far = 0f;
            for (float t = 0f; t <= c.length; t += 1 / 60f) far = Mathf.Max(far, Vector3.Distance(At(0f), At(t)));
            Assert.Greater(far, 0.3f, "metres from where she holds it");
            Assert.Less(Vector3.Distance(At(0f), At(c.length)), 0.02f, "and back in it at the end");
        }

        [Test]
        public void TheFilesHoldTheFourClipsAndMoveEveryBoneOfTheGamesOwnModel([ValueSource(nameof(Turning))] string key)
        {
            ModelSpec spec = ArtMapping.Spec(key);
            string path = ArtMapping.ResultClips(spec);
            Assert.IsTrue(ArtMapping.IsResultClips(path), path);
            AnimationClip[] clips = In(path);
            CollectionAssert.AreEquivalent(new[] { ResultStage.Victory, ResultStage.VictoryLoop, ResultStage.Defeat, ResultStage.DefeatLoop }, clips.Select(c => c.name));
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ArtMapping.ResultHero(spec));
            foreach (AnimationClip c in clips)
            {
                Assert.That(c.length, Is.InRange(1.4f, 3.3f), c.name);
                if (c.name.EndsWith("Loop", StringComparison.Ordinal)) Assert.AreEqual(3.2f, c.length, 0.02f, c.name);
                foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(c))
                    Assert.IsTrue(b.path.Length == 0 || model.transform.Find(b.path) != null, c.name + " moves " + b.path + ", which " + key + " does not have");
            }
            // the match never loads them
            Assert.IsFalse(In(spec.AssetPath).Any(c => c.name == ResultStage.Victory), "not in the model's own file, which stays loaded");
        }

        /// <summary>The detailed model: three meshes, the kit's own points, his face with its three expressions, the same bones as in the match, and
        /// two sharp pictures that no Resources folder holds.</summary>
        [Test]
        public void HisDetailedModelIsWholeAndNoMatchLoadsIt([ValueSource(nameof(Turning))] string key)
        {
            ModelSpec spec = ArtMapping.Spec(key);
            string path = ArtMapping.ResultHero(spec);
            var hero = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(hero, path);
            Assert.AreSame(spec, ArtMapping.ResultHeroOf(path));
            Assert.IsNull(ArtMapping.ResultHeroOf(spec.AssetPath));
            SkinnedMeshRenderer[] skins = hero.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            CollectionAssert.AreEquivalent(new[] { key + "_Near", key + "Tool_Near", key + "_Face" }, skins.Select(r => r.name));
            long triangles = skins.Sum(r => (long)r.sharedMesh.GetIndexCount(0) / 3);
            Assert.That(triangles, Is.InRange(20000L, key == ArtMapping.HealerNew ? 27300L : 27000L), "about 25,000; the Healer has her wings on top: 27,204");
            Assert.AreEqual(3, skins.Single(r => r.name.EndsWith("_Face", StringComparison.Ordinal)).sharedMesh.blendShapeCount);
            Assert.IsTrue(skins.All(r => r.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent)), "the line's directions");
            FaceRig face = hero.GetComponent<FaceRig>();
            Assert.IsTrue(face != null && face.Right.Length == FaceRig.Names.Length, "his eyes and lids can move");
            var match = AssetDatabase.LoadAssetAtPath<GameObject>(spec.AssetPath);
            foreach (string bone in new[] { "hips", "head", "handslot.r", "foot.l", "foot.r" })
            {
                Transform a = hero.GetComponentsInChildren<Transform>(true).Single(t => t.name == bone), b = match.GetComponentsInChildren<Transform>(true).Single(t => t.name == bone);
                Assert.AreEqual(ModelView.PathOf(match.transform, b), ModelView.PathOf(hero.transform, a), "the clips find the same bone");
            }
            foreach (string p in new[] { ArtMapping.ResultPaint(spec), ArtMapping.ResultFace(spec) })
            {
                Assert.IsTrue(ArtMapping.IsResultPicture(p));
                Assert.IsFalse(p.Contains("/Resources/"), p);
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
                Assert.IsNotNull(t, p);
                Assert.AreEqual(2048, t.width);
                Assert.IsTrue(t.mipmapCount > 1 && !t.isReadable && UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsCompressedFormat(t.graphicsFormat), p);
            }
        }

        [Test]
        public void EveryClassHasAPlaceForItsFiles()
        {
            foreach (string key in new[] { ArtMapping.FarmerNew, ArtMapping.DemolitionsNew })
                Assert.AreEqual("Assets/_Game/Art/" + key + "/" + key + "_Victory.fbx", ArtMapping.ResultClips(ArtMapping.Spec(key)));
            Assert.IsNull(ArtMapping.ResultClips(ArtMapping.Spec(ArtMapping.KaijuEgg)));
            Assert.IsFalse(ArtMapping.IsResultClips("Assets/_Game/Art/Other/Other_Victory.fbx"));
        }
    }
}
