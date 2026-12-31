using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace CriticalMass.Runtime.PlayTests.Demo
{
    /// <summary>
    /// The live fighter on the real results page, after a real sandbox match: a picture of the page after a win and after a loss
    /// (turning-winner/*.png in this leg's results, or CM_CAPTURE_DIR), and Play again pressed before he is there. Needs a graphics device.
    /// </summary>
    [Category("RequiresGpu")]
    public sealed class TurningWinnerPlayTests
    {
        const int W = 1920, H = 1080;

        static string Dir
        {
            get
            {
                string d = Environment.GetEnvironmentVariable("CM_CAPTURE_DIR");
                if (!string.IsNullOrEmpty(d)) return d;
                return Application.platform == RuntimePlatform.LinuxEditor
                    ? Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "PlayMode", "turning-winner")
                    : Path.Combine(Application.temporaryCachePath, "turning-winner");
            }
        }

        SanityWorld _w;
        ArtCatalog _pack;
        RenderTexture _rt;

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Camera main = UnityEngine.Camera.main;
            if (main != null && main.targetTexture == _rt) main.targetTexture = null;
            if (_rt != null)
            {
                _rt.Release();
                Object.Destroy(_rt);
            }
            _rt = null;
            ResultFigure.Drop();
            ResultFigure.FilesForTests = null;
            if (_pack != null) Object.Destroy(_pack);
            _pack = null;
            ArtMapping.SetNewWarriorForTests(null);
            DemoBuild.On = false;
            SanityWorld.Reset();
            _w = null;
        }

        /// <summary>The pack the Editor makes from the two files, made in memory: a run may get here before the Editor has.</summary>
        ArtCatalog Pack()
        {
#if UNITY_EDITOR
            ModelSpec spec = ArtMapping.Spec(ArtMapping.WarriorNew);
            _pack = ScriptableObject.CreateInstance<ArtCatalog>();
            _pack.Entries = new[]
            {
                new ArtEntry
                {
                    Key = spec.Key, Model = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(spec.AssetPath),
                    Clips = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(ArtMapping.ResultClips(spec)).OfType<AnimationClip>()
                        .Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal)).ToArray(),
                },
            };
#endif
            return _pack;
        }

        IEnumerator Match()
        {
            DemoBuild.On = true;
            ArtMapping.SetNewWarriorForTests(true);
            MatchSetupChoice c = MatchSetupChoice.Default;
            c.Team = TeamId.Azure;
            c.Class = ClassId.Warrior;
            GameFlow.QueueMatch(PlayModes.ToChoice(MatchMode.Sandbox, c, 5), SanityWorld.SanitySeed);
            _w = new SanityWorld();
            yield return _w.Load();
            Assert.IsNotNull(FlowDirector.Current, "the flow is running");
            _rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        }

        IEnumerator Page(MatchResult winner, double seconds)
        {
            _w.W.Match.Winner = winner;
            FlowDirector.Current.ShowResults();
            ResultStage stage = FlowDirector.Current.Results.Stage;
            for (int i = 0; i < 600 && (stage.State == ResultStage.Showing.Waiting || stage.Seconds < seconds); i++) yield return null;
            Assert.AreEqual(ResultStage.Showing.Live, stage.State, "the live fighter is on the page");
        }

        static HashSet<Color32> Colours(Color32[] px, int width, Rect part, int height)
        {
            var seen = new HashSet<Color32>();
            for (int y = (int)part.yMin; y < (int)part.yMax; y += 3)
                for (int x = (int)part.xMin; x < (int)part.xMax; x += 3) seen.Add(px[(height - 1 - y) * width + x]);
            return seen;
        }

        static Color32[] Read(RenderTexture rt, string save)
        {
            RenderTexture was = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            t.Apply();
            RenderTexture.active = was;
            Directory.CreateDirectory(Dir);
            File.WriteAllBytes(Path.Combine(Dir, save + ".png"), t.EncodeToPNG());
            Color32[] px = t.GetPixels32();
            Object.Destroy(t);
            return px;
        }

        /// <summary>The page as the player sees it, and the fighter's own picture under it.</summary>
        IEnumerator Shoot(string name)
        {
            UnityEngine.Camera main = UnityEngine.Camera.main;
            main.targetTexture = _rt;
            yield return null;
            yield return null;
            yield return new WaitForEndOfFrame();
            Color32[] page = Read(_rt, name);
            main.targetTexture = null;
            Assert.Greater(Colours(page, W, new Rect(180, 330, 300, 660), H).Count, 400, "a fighter stands on the page");

            var own = (RenderTexture)FlowDirector.Current.Results.Stage.Texture;
            Color32[] him = Read(own, name + "-figure");
            Assert.AreEqual(0, him[(own.height - 1) * own.width].a, "the page shows through round him");
            int solid = 0;
            foreach (Color32 c in him) if (c.a > 250) solid++;
            float share = solid / (float)him.Length;
            Assert.That(share, Is.InRange(0.12f, 0.6f), "he fills his picture as he should");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator TheWinnerTurnsOnThePage()
        {
            yield return Match();
            ResultFigure.FilesForTests = _ => _pack != null ? _pack : Pack();
            yield return Page(MatchResult.Azure, 1.2);
            Assert.AreEqual(ResultStage.Victory, FlowDirector.Current.Results.Stage.Clip);
            yield return Shoot("win-cheer");
            yield return Page(MatchResult.Azure, 4.4);
            Assert.AreEqual(ResultStage.VictoryLoop, FlowDirector.Current.Results.Stage.Clip);
            Assert.Less(FlowDirector.Current.Results.Stage.Yaw, -10f, "he is on his way round");
            yield return Shoot("win-turning");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator TheLoserStandsAndFacesUs()
        {
            yield return Match();
            ResultFigure.FilesForTests = _ => _pack != null ? _pack : Pack();
            yield return Page(MatchResult.Crimson, 4.4);
            Assert.AreEqual(ResultStage.DefeatLoop, FlowDirector.Current.Results.Stage.Clip);
            Assert.AreEqual(0f, FlowDirector.Current.Results.Stage.Yaw, "no turn after a loss");
            yield return Shoot("loss");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator PlayAgainAtOnceLeavesNothingOfHimBehind()
        {
            yield return Match();   // the real files here: they are still loading when the button is pressed
            _w.W.Match.Winner = MatchResult.Azure;
            ResultsScreen.Prepare(_w.W);
            FlowDirector d = FlowDirector.Current;
            d.ShowResults();
            d.PlayAgain();
            for (int i = 0; i < 600 && (FlowDirector.Current == null || FlowDirector.Current == d); i++) yield return null;
            Assert.AreNotSame(d, FlowDirector.Current, "the next match loaded");
            for (int i = 0; i < 30; i++) yield return null;
            Assert.IsFalse(ResultFigure.Held, "his files are gone");
            Assert.IsFalse(ResultFigure.Loading);
            Assert.IsNull(GameObject.Find("Result Figure"), "and so is he");
            Assert.IsNull(GameObject.Find("Result Figure Camera"));
        }
    }
}
