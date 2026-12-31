using System.Linq;
using System.Text.RegularExpressions;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Demo.Rows;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Runtime.View.Mechanics;
using CriticalMass.Runtime.View.Skills;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>Every class's weapon has one name wherever a player can read it, and the two kaiju are told apart.</summary>
    public sealed class DemoWordsTests
    {
        static readonly Regex Wrong = new Regex(@"\baxes?\b|\bsword|pick-hammer|\bpry bar", RegexOptions.IgnoreCase);

        [Test]
        public void TheHitRecapNamesEachWeapon()
        {
            string[] want = { "BLADE", "STAFF", "PICKAXE", "PRYBAR", "MALLET", "LANTERN" };
            var cls = new[] { ClassId.Warrior, ClassId.Farmer, ClassId.Miner, ClassId.Demolitions, ClassId.Builder, ClassId.Healer };
            for (int i = 0; i < cls.Length; i++) Assert.AreEqual(want[i], HitRecapWords.Blow(DamageCause.Melee, cls[i], true, 0));
        }

        [Test]
        public void NoTipOrCardUsesAnotherWeaponsName()
        {
            StringAssert.Contains("blade", MatchWords.ShortGoals[(int)ClassId.Warrior]);
            foreach (string s in MatchWords.ShortGoals) Assert.IsFalse(Wrong.IsMatch(s), s);
            foreach (ClassId c in ClassIds.All)
            {
                ClassWords w = LoreWords.Class(c);
                Assert.IsFalse(Wrong.IsMatch(w.Bio ?? ""), w.Bio);
                foreach (AbilityWords a in w.Abilities) Assert.IsFalse(Wrong.IsMatch(a.Name + " " + a.Text), a.Name + ": " + a.Text);
            }
        }

        [Test]
        public void TheDemolitionistShowsThePrybarUnlessTheAttackThrowsTheBomb()
        {
            int d = (int)ClassId.Demolitions;
            Assert.AreEqual("attack-prybar-azure", GameHud.DemoAttackIcon(d, 0, false));
            Assert.AreEqual("attack-demolitions-crimson", GameHud.DemoAttackIcon(d, 1, true));
            Assert.AreEqual("attack-builder-azure", GameHud.DemoAttackIcon((int)ClassId.Builder, 0, false));
            foreach (string s in UiIcons.Prybar)
                foreach (int tier in new[] { 1, 2, 4 }) Assert.IsNotNull(UiIcons.Get(s, tier), s + " at " + tier);
        }

        [Test]
        public void TheSmallKaijuIsYoungAndNeverCalledWild()
        {
            World w = World.CreateWorld(new WorldOptions { Config = GameConfig.CreateDefault(), Seed = 7, TeamSize = 2 });
            var c = new DemoPanelContext { World = w };
            Assert.AreEqual("Young kaiju. It has no side yet.", KaijuRows.YoungOne(c));
            w.Match.Hatched = true;
            StringAssert.Contains("Egg hatched", KaijuRows.YoungOne(c));
            foreach (string s in new[] { KaijuRows.YoungOne(c), JuvenileHud.EdgeName, JuvenileHud.HeadName })
            {
                StringAssert.Contains("Young kaiju", s);
                StringAssert.DoesNotContain("wild", s.ToLowerInvariant());
            }
        }

        [Test]
        public void WildMeansCorruptedOnEveryLineAboutTheBigKaiju()
        {
            foreach (KaijuState k in new[] { KaijuState.Azure, KaijuState.Crimson, KaijuState.Neutral, KaijuState.Berserk })
            {
                string all = DemoHudWords.Kaiju(k, true) + "|" + DemoHudWords.OverHead(k) + "|" + DemoHudWords.Note(k, true, 40);
                Assert.AreEqual(k == KaijuState.Berserk, all.ToLowerInvariant().Contains("wild"), all);
                StringAssert.DoesNotContain("berserk", all.ToLowerInvariant());
            }
            foreach (CriticalMass.Runtime.Audio.AnnouncerLine l in CriticalMass.Runtime.Audio.AnnouncerLines.Table)
                StringAssert.DoesNotContain("berserk", DemoHudWords.Spoken(l.Trigger, l.Text).ToLowerInvariant());
        }
    }
}
