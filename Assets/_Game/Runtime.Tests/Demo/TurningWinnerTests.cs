using System;
using System.Collections.Generic;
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
            Assert.AreEqual(ResultStage.Win.Picture.height, hd.y, 1f, "a pixel for a pixel at 1080p");
            Assert.AreEqual(ResultStage.Win.Picture.height * 2f, uhd.y, 1f, "and at 4K");
            Assert.LessOrEqual(ResultStage.PixelsFor(ResultStage.Win, 4f).y, ResultStage.TallestPx + 1);
            const long MB = 1024 * 1024;
            int low = ResultStage.SamplesFor(FramePolicy.LevelLow, hd.y);
            Assert.AreEqual(2, low);
            Assert.LessOrEqual(ResultStage.PictureBytes(hd, low), 14 * MB, "Low, 1080p");
            Assert.AreEqual(4, ResultStage.SamplesFor(FramePolicy.LevelMedium, hd.y));
            Assert.AreEqual(4, ResultStage.SamplesFor(FramePolicy.LevelHigh, hd.y));
            Assert.LessOrEqual(ResultStage.PictureBytes(hd, 4), 24 * MB, "Medium and High, 1080p");
            Assert.LessOrEqual(ResultStage.PictureBytes(uhd, ResultStage.SamplesFor(FramePolicy.LevelHigh, uhd.y)), 54 * MB, "4K");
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

        [Test]
        public void TheFilesHoldTheFourClipsAndMoveEveryBoneOfTheGamesOwnModel([Values(ArtMapping.WarriorNew, ArtMapping.MinerNew)] string key)
        {
            ModelSpec spec = ArtMapping.Spec(key);
            string path = ArtMapping.ResultClips(spec);
            Assert.IsTrue(ArtMapping.IsResultClips(path), path);
            AnimationClip[] clips = In(path);
            CollectionAssert.AreEquivalent(new[] { ResultStage.Victory, ResultStage.VictoryLoop, ResultStage.Defeat, ResultStage.DefeatLoop }, clips.Select(c => c.name));
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(spec.AssetPath);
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
