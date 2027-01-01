using System.Collections.Generic;
using System.Linq;
using CriticalMass.Editor.Art;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Runtime.View.Moments;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The switch between today's pictures of the fighters, the kaiju and the egg and the new ones: off changes nothing,
    /// on leaves none of the old ones. The tests set it themselves, so they hold before and after the owners' yes.</summary>
    public sealed class NewMenuPicturesTests
    {
        static readonly string[] Folders = { WoodSprites.Folder, UiIcons.Folder, MomentArt.Folder };
        static readonly KaijuState[] Grown = { KaijuState.Neutral, KaijuState.Azure, KaijuState.Crimson, KaijuState.Berserk };
        readonly List<GameObject> _made = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            DemoBuild.On = true;
            NewMenuPictures.On = NewKaijuEgg.On = true;   // the egg has a switch of its own: EggPicturesTests
            KaijuLook.SetLimeForTests(false);   // and so have the crystals and the frightened baby, whose pictures stand for none of today's
            KaijuLook.SetFearForTests(false);
            MomentArt.ResetLoader();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
            NewMenuPictures.On = NewMenuPictures.Default;
            NewKaijuEgg.On = NewKaijuEgg.Default;
            KaijuLook.SetLimeForTests(null);
            KaijuLook.SetFearForTests(null);
            DemoBuild.On = false;
        }

        GameObject Host()
        {
            var go = new GameObject("New Pictures Host", typeof(RectTransform));
            _made.Add(go);
            return go;
        }

        static IEnumerable<string> Files(string folder)
        {
            foreach (string name in NewMenuPictures.In(folder))
                if (folder == UiIcons.Folder) foreach (int t in UiIcons.Tiers) yield return name + "@" + t + "x";
                else yield return name;
        }

        /// <summary>A texture on show that has a new picture and is not it.</summary>
        static bool IsOld(Texture t)
        {
            string path = t == null ? "" : AssetDatabase.GetAssetPath(t);
            if (path.Length == 0 || path.Contains("/" + NewMenuPictures.Sub)) return false;
            return Folders.Any(f => path.Contains("/" + f) && NewMenuPictures.In(f).Contains(t.name.Split('@')[0]));
        }

        static void NoneIsOld(GameObject root, string what)
        {
            int seen = 0;
            foreach (Graphic g in root.GetComponentsInChildren<Graphic>(true))
            {
                Texture t = g is Image i ? i.sprite != null ? i.sprite.texture : null : g is Text ? null : g.mainTexture;
                if (t == null) continue;
                Assert.IsFalse(IsOld(t), what + ": " + g.name + " still shows " + AssetDatabase.GetAssetPath(t));
                if (AssetDatabase.GetAssetPath(t).Contains("/" + NewMenuPictures.Sub)) seen++;
            }
            Assert.Greater(seen, 0, what + " shows new pictures");
        }

        static void IsNew(Texture t, string what)
        {
            Assert.IsNotNull(t, what + " has no picture");
            StringAssert.Contains("/" + NewMenuPictures.Sub, AssetDatabase.GetAssetPath(t), what);
        }

        // ---- on

        [Test]
        public void EveryPictureOfTheNewSetIsThere()
        {
            int n = 0;
            foreach (string folder in Folders)
                foreach (string file in Files(folder))
                {
                    string path = NewMenuPictures.Path(folder, file);
                    Assert.AreEqual(folder + NewMenuPictures.Sub + file, path);
                    Assert.IsNotNull(Resources.Load<Texture2D>(path), path);
                    n++;
                }
            Assert.AreEqual(132, n);
        }

        [Test]
        public void EveryFighterSideAndSizeHasItsNewPicture()
        {
            foreach (ClassId c in ClassIds.All)
            {
                foreach (TeamId t in TeamIds.All)
                {
                    string who = c + " " + t;
                    IsNew(BoldLook.Load(BoldLook.Figure(c, t)), who + " still");
                    foreach (int tier in UiIcons.Tiers) IsNew(UiIcons.Get(UiIcons.Portrait[(int)c, (int)t], tier), who + " icon " + tier);
                    IsNew(BoldLook.Load(PictureSlot.ForClass(c, t)[0]), who + " knocked-out card");
                    Assert.AreEqual(PortraitSource.TeamImage, MomentArt.ResolvePortrait(c, t, true, true, out Texture2D big, out _));
                    IsNew(big, who + " big moment");
                }
                Assert.AreNotEqual(BoldLook.Figure(c, TeamId.Azure), BoldLook.Figure(c, TeamId.Crimson));
                foreach (string part in new[] { ClassRack.Head(c), ClassRack.Face(c), "card-" + UiIcons.Classes[(int)c] }) foreach (TeamId t in TeamIds.All) IsNew(WoodSprites.Get(WoodSprites.For(part, t)).texture, part + " " + t);
            }
        }

        [Test]
        public void EveryKaijuAndEggIsTheNewOneAndAWildOneNeverSmiles()
        {
            foreach (int tier in UiIcons.Tiers)
                foreach (string icon in UiIcons.Adult.Concat(new[] { UiIcons.Egg, UiIcons.EggCracking, UiIcons.MapEgg, UiIcons.Hatchling })) IsNew(UiIcons.Get(icon, tier), icon + " " + tier);
            foreach (KaijuState k in Grown)
            {
                IsNew(BoldLook.Load(PictureSlot.ForKaiju(k)), k + " card");
                Assert.AreEqual(PortraitSource.TeamImage, MomentArt.ResolveKaiju(k, true, true, out Texture2D big));
                IsNew(big, k + " big moment");
                string[] small =
                {
                    DemoHudWords.KaijuIcon(k, true, false), DeathRecap.PortraitFor(KillSource.KaijuMelee, TeamId.Azure, ClassId.Warrior, k),
                    KaijuMomentTracker.HatchBanner(k, 0, 0).Icon, NewMenuPictures.Moment(k),
                };
                foreach (string s in small) Assert.AreEqual(PictureSlot.KaijuIcon(k), s, k.ToString());
            }
            Assert.AreEqual("portrait-kaiju-wild", NewMenuPictures.Result(KaijuState.Berserk));
        }

        [Test]
        public void NoPageShowsAnOldPicture()
        {
            ClassSelect pick = Host().AddComponent<ClassSelect>();
            pick.Build();
            foreach (TeamId t in TeamIds.All)
            {
                pick.Rack.Dress(t);
                pick.Rack.Choose(ClassId.Healer);
                NoneIsOld(pick.Canvas.gameObject, "class page " + t);
            }

            ResultsScreen r = Host().AddComponent<ResultsScreen>();
            r.EnsureBuilt();
            foreach (ClassId c in ClassIds.All)
                foreach (TeamId t in TeamIds.All)
                {
                    Assert.IsTrue(r.Board.ShowStill(c, t));
                    r.Board.YouPicture.ShowHead(t, c);
                    Assert.AreEqual(BoldLook.Figure(c, t), r.Board.YouPicture.Shown);
                    NoneIsOld(r.Canvas.gameObject, "results " + c + " " + t);
                }

            foreach (KaijuState k in Grown.Concat(new[] { KaijuState.Egg }))
            {
                r.Board.Bind(MatchResult.Crimson, 40, 60, k, ClassId.Healer, TeamId.Crimson, 12);
                NoneIsOld(r.Canvas.gameObject, "results, kaiju " + k);
                if (k == KaijuState.Berserk) Assert.AreEqual("portrait-kaiju-wild", r.Board.KaijuPicture.Shown);
            }

            World w = MenuLookTests.Sandbox();
            var tally = new CombatTally();
            tally.Bind(w);
            Scoreboard board = Host().AddComponent<Scoreboard>();
            board.Build();
            board.Refresh(w, tally, 0);
            foreach (TeamId t in TeamIds.All)
                for (int i = 0; i < board.RowCount(t); i++)
                {
                    IsNew(board.Portrait(t, i), "scoreboard " + t + " " + i);
                    Assert.AreEqual(BoldLook.Figure(w.Actors[board.RowActor(t, i)].Cls, t), board.Portrait(t, i).name);
                }
        }

        [Test]
        public void TheHeadsAreInsideTheNewPicturesAndTheCrimsonOnesAreCutAlike()
        {
            foreach (ClassId c in ClassIds.All)
            {
                Texture2D a = BoldLook.Load(BoldLook.Figure(c, TeamId.Azure)), b = BoldLook.Load(BoldLook.Figure(c, TeamId.Crimson));
                Assert.AreEqual(new Vector2(a.width, a.height), new Vector2(b.width, b.height), c.ToString());
                foreach (float x in new[] { -0.08f, 1.08f })
                    foreach (float y in new[] { 0f, 1f })
                    {
                        Vector2 uv = BoldFace.Uv(new Vector2(x, y), BoldLook.HeadOf(c), a.width, a.height);
                        Assert.IsTrue(uv.x >= 0f && uv.x <= 1f && uv.y >= 0f && uv.y <= 1.001f, c + ": the tile looks past the picture " + uv);
                    }
            }
        }

        [Test]
        public void TheNewPicturesAreImportedLikeTodaysAndAsLarge()
        {
            const string Root = "Assets/_Game/Resources/";
            foreach (string folder in Folders)
                foreach (string file in Files(folder))
                {
                    string now = Root + folder + file + ".png", next = Root + folder + NewMenuPictures.Sub + file + ".png";
                    Assert.AreEqual(TextureBudget.For(now), TextureBudget.For(next), file);
                    var b = (TextureImporter)AssetImporter.GetAtPath(next);
                    Assert.IsNotNull(b, next);
                    if (!(AssetImporter.GetAtPath(now) is TextureImporter a)) continue;   // the crimson stills and the knocked-out cards have no old one
                    Assert.AreEqual(a.mipmapEnabled, b.mipmapEnabled, file);
                    Assert.AreEqual(a.npotScale, b.npotScale, file);
                    Assert.AreEqual(a.isReadable, b.isReadable, file);
                    Assert.AreEqual(a.GetPlatformTextureSettings("Standalone").format, b.GetPlatformTextureSettings("Standalone").format, file);
                    Assert.AreEqual(a.GetPlatformTextureSettings("Standalone").maxTextureSize, b.GetPlatformTextureSettings("Standalone").maxTextureSize, file);
                    if (file.StartsWith("bold-figure-")) continue;   // as wide as the figure needs
                    Texture2D p = AssetDatabase.LoadAssetAtPath<Texture2D>(now), q = AssetDatabase.LoadAssetAtPath<Texture2D>(next);
                    Assert.AreEqual(new Vector2(p.width, p.height), new Vector2(q.width, q.height), file);
                }
        }

        // ---- off

        [Test]
        public void OffNothingChanges()
        {
            NewMenuPictures.On = NewKaijuEgg.On = false;
            foreach (string folder in Folders)
                foreach (string file in Files(folder)) Assert.AreEqual(folder + file, NewMenuPictures.Path(folder, file));
            foreach (ClassId c in ClassIds.All)
                Assert.AreEqual(BoldLook.Figure(c) + (c == ClassId.Miner ? "-crimson" : ""), BoldLook.Figure(c, TeamId.Crimson), "one still for both sides, but the Miner's crystals");
            Assert.AreEqual(new Vector3(0.56f, 0.2f, 0.37f), BoldLook.HeadOf(ClassId.Warrior));
            Assert.AreEqual(new Vector3(0.48f, 0.18f, 0.35f), BoldLook.HeadOf(ClassId.Healer));
            Assert.IsNull(BoldLook.Load("portrait-warrior-crimson"), "the knocked-out page goes on to the class's own picture");
            Assert.AreEqual(UiIcons.Hatchling, NewMenuPictures.NoSide);
            foreach (KaijuState k in Grown)
            {
                Assert.AreEqual(UiIcons.Hatchling, NewMenuPictures.Moment(k));
                Assert.AreEqual(BoldLook.Hatchling, NewMenuPictures.Result(k));
            }
        }

        [Test]
        public void TurningItForgetsWhatWasLoaded()
        {
            Texture2D icon = UiIcons.Get(UiIcons.Adult[3], 2), card = WoodSprites.Get("card-healer").texture, big = MomentArt.Load(MomentArt.KaijuName(KaijuState.Berserk));
            NewMenuPictures.On = false;
            foreach ((Texture2D before, Texture2D after) in new[]
            {
                (icon, UiIcons.Get(UiIcons.Adult[3], 2)), (card, WoodSprites.Get("card-healer").texture), (big, MomentArt.Load(MomentArt.KaijuName(KaijuState.Berserk))),
            })
            {
                IsNew(before, "on");
                Assert.IsTrue(IsOld(after), after + " is today's");
            }
        }
    }
}
