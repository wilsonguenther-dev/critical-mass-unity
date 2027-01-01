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
    /// baby's the frightened baby, in every combination with the new menu pictures.</summary>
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

        /// <summary>The lime crystals change the kaiju in the match only; no picture waits behind that switch or behind a wrong one.</summary>
        [Test]
        public void TheLimeCrystalsChangeNoPicture([Values] bool menus, [Values] bool lime)
        {
            NewMenuPictures.On = menus;
            KaijuLook.SetLimeForTests(lime);
            Assert.AreEqual(menus ? UiIcons.Adult[0] : UiIcons.Hatchling, NewMenuPictures.NoSide);
            Assert.AreEqual(menus, IsNew(UiIcons.Get(NewMenuPictures.NoSide, 2), "nobody's"));
            Assert.AreEqual(BoldLook.Hatchling, NewMenuPictures.Result(KaijuState.Neutral));
        }
    }
}
