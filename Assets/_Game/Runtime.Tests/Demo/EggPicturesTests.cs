using System.Linq;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The owners answer for each look by itself, so its pictures follow its own switch: the egg's the new egg, the frightened
    /// baby's the frightened baby, in every combination with the new menu pictures. The purple egg goes
    /// with the new egg, the lime kaiju and baby with the lime crystals.</summary>
    public sealed class EggPicturesTests
    {
        static readonly string[] EggIcons = { UiIcons.Egg, UiIcons.EggCracking, UiIcons.MapEgg };
        const string EggCard = "portrait-kaiju-egg";
        GameObject _host;

        [SetUp]
        public void SetUp() => DemoBuild.On = true;

        [TearDown]
        public void Back()
        {
            if (_host != null) Object.DestroyImmediate(_host);
            NewMenuPictures.On = NewMenuPictures.Default;
            NewKaijuEgg.On = NewKaijuEgg.Default;
            KaijuLook.SetFearForTests(null);
            KaijuLook.SetLimeForTests(null);
            DemoBuild.On = false;
        }

        static bool IsNew(Texture t, string what)
        {
            Assert.IsNotNull(t, what + " has no picture");
            return AssetDatabase.GetAssetPath(t).Contains("/" + NewMenuPictures.Sub);
        }

        [Test]
        public void TheEggsPicturesFollowTheEggAndAllOthersTheMenus([Values] bool menus, [Values] bool egg)
        {
            NewMenuPictures.On = menus;
            NewKaijuEgg.On = egg;
            foreach (string folder in new[] { WoodSprites.Folder, UiIcons.Folder, CriticalMass.Runtime.View.Moments.MomentArt.Folder })
                foreach (string name in NewMenuPictures.In(folder))
                {
                    bool isNew = EggIcons.Contains(name) || name == EggCard ? egg : menus;
                    Assert.AreEqual(folder + (isNew ? NewMenuPictures.Sub : "") + name, NewMenuPictures.Path(folder, name));
                }
            foreach (int tier in UiIcons.Tiers)
            {
                foreach (string icon in EggIcons) Assert.AreEqual(egg, IsNew(UiIcons.Get(icon, tier), icon), icon + " " + tier);
                foreach (string icon in UiIcons.Adult) Assert.AreEqual(menus, IsNew(UiIcons.Get(icon, tier), icon), icon + " " + tier);
            }
            foreach (bool hot in new[] { false, true })
                Assert.AreEqual(egg, IsNew(UiIcons.Get(DemoHudWords.KaijuIcon(KaijuState.Egg, false, hot), 2), "egg box"), "the egg box, about to hatch: " + hot);
        }

        [Test]
        public void TheResultsPageShowsTheEggThatStoodOnTheShrine([Values] bool menus, [Values] bool egg)
        {
            NewMenuPictures.On = menus;
            NewKaijuEgg.On = egg;
            _host = new GameObject("Egg Pictures Host", typeof(RectTransform));
            ResultsScreen r = _host.AddComponent<ResultsScreen>();
            r.EnsureBuilt();
            r.Board.Bind(MatchResult.Azure, 60, 40, KaijuState.Egg, ClassId.Farmer, TeamId.Azure, 12);
            Assert.AreEqual(egg ? EggCard : UiIcons.Egg, r.Board.KaijuPicture.Shown);
            RawImage shown = r.Canvas.GetComponentsInChildren<RawImage>(true).Single(i => i.name == "Kaiju Picture");
            Assert.AreEqual(egg, IsNew(shown.texture, "results"));
        }

        [Test]
        public void TurningTheEggForgetsThePicturesOfTheOther([Values] bool menus)
        {
            NewMenuPictures.On = menus;
            foreach (bool egg in new[] { true, false, true })
            {
                NewKaijuEgg.On = egg;
                Assert.AreEqual(egg, IsNew(UiIcons.Get(UiIcons.MapEgg, 2), "map"));
            }
        }

        [Test]
        public void TheFrightenedBabyFollowsItsOwnSwitch([Values] bool menus, [Values] bool fear)
        {
            NewMenuPictures.On = menus;
            KaijuLook.SetFearForTests(fear);
            KaijuLook.SetLimeForTests(false);
            string moment = NewMenuPictures.Moment(KaijuState.Berserk), result = NewMenuPictures.Result(KaijuState.Berserk);
            Assert.AreEqual(fear ? UiIcons.HatchlingWild : menus ? UiIcons.Adult[3] : UiIcons.Hatchling, moment);
            Assert.AreEqual(fear ? BoldLook.HatchlingWild : menus ? "portrait-kaiju-wild" : BoldLook.Hatchling, result);
            Assert.IsNotNull(UiIcons.Get(moment, 2), moment);
            Assert.IsNotNull(BoldLook.Load(result), result);
            foreach (KaijuState k in new[] { KaijuState.Neutral, KaijuState.Azure, KaijuState.Crimson })
            {
                Assert.AreNotEqual(UiIcons.HatchlingWild, NewMenuPictures.Moment(k), "only a wild one is frightened");
                Assert.AreEqual(BoldLook.Hatchling, NewMenuPictures.Result(k));
            }
        }

        static World Corrupted(int number)
        {
            World w = MenuLookTests.Sandbox();
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.SetCorruption, number));
            SimStep.Step(w);
            Assert.AreEqual(number, DemoHooks.CorruptionNumber(w));
            return w;
        }

        /// <summary>The egg on the shrine turns purple from its foot up; from the half on, its pictures are purple too, in the egg box, on the
        /// map, in the messages and on the results page. The old egg never turns, so its pictures do not either.</summary>
        [Test]
        public void ACorruptedEggHasPurplePictures([Values] bool menus, [Values] bool egg, [Values(0, 49, 50, 100)] int number)
        {
            NewMenuPictures.On = menus;
            NewKaijuEgg.On = egg;
            World w = Corrupted(number);
            bool purple = NewKaijuEgg.Purple(w);
            Assert.AreEqual(egg && number >= DemoHooks.CorruptionMax / 2, purple);
            Assert.AreEqual(purple, NewKaijuEgg.Purple(number));
            Assert.AreEqual(purple ? UiIcons.EggCorrupt : UiIcons.Egg, DemoHudWords.KaijuIcon(KaijuState.Egg, false, false, purple));
            Assert.AreEqual(purple ? UiIcons.EggCrackingCorrupt : UiIcons.EggCracking, DemoHudWords.KaijuIcon(KaijuState.Egg, false, true, purple));
            Assert.AreEqual(purple ? UiIcons.MapEggCorrupt : UiIcons.MapEgg, UiIcons.EggFor(UiIcons.MapEgg, purple));
            Assert.AreEqual(purple ? UiIcons.EggCorrupt : UiIcons.Egg, CriticalMass.Runtime.View.KaijuMomentTracker.BerserkLockBanner(purple).Icon);
            foreach (KaijuState k in new[] { KaijuState.Neutral, KaijuState.Azure, KaijuState.Crimson, KaijuState.Berserk })
                Assert.AreEqual(DemoHudWords.KaijuIcon(k, true, false), DemoHudWords.KaijuIcon(k, true, false, purple), "only the egg");

            _host = new GameObject("Egg Pictures Host", typeof(RectTransform));
            ResultsScreen r = _host.AddComponent<ResultsScreen>();
            r.EnsureBuilt();
            r.Board.Bind(MatchResult.Azure, 60, 40, KaijuState.Egg, ClassId.Farmer, TeamId.Azure, 12, null, purple);
            Assert.AreEqual(purple ? EggCard + "-corrupt" : egg ? EggCard : UiIcons.Egg, r.Board.KaijuPicture.Shown);
        }

        [Test]
        public void EveryPurpleAndLimePictureIsThereAndAsLargeAsItsSister()
        {
            NewMenuPictures.On = NewKaijuEgg.On = true;
            foreach (int tier in UiIcons.Tiers)
                foreach ((string name, string sister) in new[]
                {
                    (UiIcons.EggCorrupt, UiIcons.Egg), (UiIcons.EggCrackingCorrupt, UiIcons.EggCracking), (UiIcons.MapEggCorrupt, UiIcons.MapEgg), (UiIcons.HatchlingLime, UiIcons.Hatchling),
                })
                    Alike(UiIcons.Get(name, tier), UiIcons.Get(sister, tier), name + " " + tier);
            Alike(BoldLook.Load(EggCard + "-corrupt"), BoldLook.Load(EggCard), "results, egg");
            Alike(BoldLook.Load(BoldLook.KaijuLime), BoldLook.Load(BoldLook.Kaiju), "main menu");
            Alike(BoldLook.Load(BoldLook.HatchlingLime), BoldLook.Load(BoldLook.Hatchling), "results, baby");
            Alike(BoldLook.Load(BoldLook.HatchlingCrimson), BoldLook.Load(BoldLook.Hatchling), "results, Crimson's baby");
        }

        static void Alike(Texture2D a, Texture2D b, string what)
        {
            Assert.IsNotNull(a, what);
            Assert.IsNotNull(b, what);
            Assert.AreEqual(new Vector3(b.width, b.height, b.mipmapCount), new Vector3(a.width, a.height, a.mipmapCount), what);
        }

        /// <summary>Blue is Azure's: with the switch on, a kaiju on nobody's side has lime crystals in its pictures too, and
        /// Crimson's baby has its one cyan crystal red. Azure's stays as it is.</summary>
        [Test]
        public void TheLimeCrystalsAreInThePicturesOfNobodysKaiju([Values] bool menus, [Values] bool lime, [Values] bool fear)
        {
            NewMenuPictures.On = menus;
            KaijuLook.SetLimeForTests(lime);
            KaijuLook.SetFearForTests(fear);
            Assert.AreEqual(menus ? UiIcons.Adult[0] : UiIcons.Hatchling, NewMenuPictures.NoSide);
            Assert.AreEqual(menus, IsNew(UiIcons.Get(NewMenuPictures.NoSide, 2), "nobody's"));
            Assert.AreEqual(lime ? BoldLook.HatchlingLime : BoldLook.Hatchling, NewMenuPictures.Result(KaijuState.Neutral));
            Assert.AreEqual(BoldLook.Hatchling, NewMenuPictures.Result(KaijuState.Azure));
            Assert.AreEqual(lime ? BoldLook.HatchlingCrimson : BoldLook.Hatchling, NewMenuPictures.Result(KaijuState.Crimson));
            Assert.AreEqual(fear ? BoldLook.HatchlingWild : lime ? BoldLook.HatchlingLime : BoldLook.Hatchling, BoldLook.HatchlingFor(KaijuState.Berserk), "a wild one is nobody's; fear goes first");
            Assert.AreEqual(menus && lime ? UiIcons.HatchlingLime : UiIcons.Hatchling, UiIcons.Young, "today's drawing is lime already");

            _host = new GameObject("Menu Host", typeof(RectTransform));
            BoldLook.Heroes((RectTransform)_host.transform);
            RawImage kaiju = _host.GetComponentsInChildren<RawImage>(true).Single(i => i.name == "Kaiju");
            Assert.AreEqual(lime ? BoldLook.KaijuLime : BoldLook.Kaiju, kaiju.texture.name);
        }

        /// <summary>The owners said yes: this is what a player's own start shows.</summary>
        [Test]
        public void AllThreeSwitchesAreOn()
        {
            Assert.IsTrue(NewKaijuEgg.Default);
            Assert.IsTrue(KaijuLook.LimeWhenNobodys);
            Assert.IsTrue(KaijuLook.FrightenedBaby);
            Assert.IsTrue(NewKaijuEgg.Purple(Corrupted(DemoHooks.CorruptionMax)));
            Assert.AreEqual(BoldLook.KaijuLime, BoldLook.MenuKaiju);
            Assert.AreEqual(BoldLook.HatchlingWild, BoldLook.HatchlingFor(KaijuState.Berserk));
            Assert.AreEqual(BoldLook.HatchlingLime, BoldLook.HatchlingFor(KaijuState.Neutral));
            Assert.AreEqual(BoldLook.HatchlingCrimson, BoldLook.HatchlingFor(KaijuState.Crimson));
            Assert.AreEqual(BoldLook.Hatchling, BoldLook.HatchlingFor(KaijuState.Azure), "the cyan crystal is Azure's");
        }
    }
}
