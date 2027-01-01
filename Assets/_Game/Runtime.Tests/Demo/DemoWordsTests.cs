using System.Linq;
using System.Text.RegularExpressions;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Demo.Rows;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Interact;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Runtime.View.Mechanics;
using CriticalMass.Runtime.View.Moments;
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
        public void TheStrayHasOneNameThatIsNotTheEggsAndIsNeverCalledWild()
        {
            World w = World.CreateWorld(new WorldOptions { Config = GameConfig.CreateDefault(), Seed = 7, TeamSize = 2 });
            var c = new DemoPanelContext { World = w };
            Assert.AreEqual("Stray: a small kaiju. It takes no side.", KaijuRows.YoungOne(c));
            w.Match.Hatched = true;
            StringAssert.Contains("Egg hatched", KaijuRows.YoungOne(c));
            foreach (string s in new[] { "kaiju", "young", "hatch", "baby" }) StringAssert.DoesNotContain(s, JuvenileHud.Name.ToLowerInvariant(), "that is the one in the egg");
            foreach (string s in new[] { KaijuRows.YoungOne(c), JuvenileHud.Name })
            {
                StringAssert.Contains(JuvenileHud.Name.ToLowerInvariant(), s.ToLowerInvariant());
                StringAssert.DoesNotContain("wild", s.ToLowerInvariant());
            }
        }

        [Test]
        public void WildMeansCorruptedOnEveryLineAboutTheBigKaiju()
        {
            foreach (KaijuState k in new[] { KaijuState.Azure, KaijuState.Crimson, KaijuState.Neutral, KaijuState.Berserk })
            {
                string all = DemoHudWords.Kaiju(k, true) + "|" + DemoHudWords.OverHead(k) + "|" + DemoHudWords.Chose(k);
                Assert.AreEqual(k == KaijuState.Berserk, all.ToLowerInvariant().Contains("wild"), all);
                StringAssert.DoesNotContain("berserk", all.ToLowerInvariant());
            }
            foreach (CriticalMass.Runtime.Audio.AnnouncerLine l in CriticalMass.Runtime.Audio.AnnouncerLines.Table)
                StringAssert.DoesNotContain("berserk", (DemoHudWords.Spoken(l.Trigger, l.Text) ?? "").ToLowerInvariant());
        }

        /// <summary>A corrupted kaiju is confused and frightened. The word for it is wild, and nothing a player reads or hears calls it angry.</summary>
        static readonly Regex Angry = new Regex(@"\b(berserk|rage|raging|angry|anger|fury|furious|enraged|evil|wrath)\b", RegexOptions.IgnoreCase);

        static void Calm(string where, params string[] shown)
        {
            foreach (string s in shown) if (s != null) Assert.IsFalse(Angry.IsMatch(s), where + ": " + s);
        }

        [Test]
        public void NothingInTheDemosWordTablesCallsTheWildKaijuAngry()
        {
            Assert.IsTrue(Angry.IsMatch("RAGE 3") && Angry.IsMatch("hatches berserk.") && !Angry.IsMatch("Storage, average"), "the words looked for");
            foreach (KaijuState k in System.Enum.GetValues(typeof(KaijuState)))
                foreach (bool hatched in new[] { false, true })
                {
                    Calm("kaiju box", DemoHudWords.Kaiju(k, hatched), DemoHudWords.OverHead(k), DemoHudWords.Chose(k), DemoHudWords.News(k),
                        DemoHudWords.Note(k, hatched, 100), DemoHudWords.Note(k, hatched, 0), DemoHudWords.CardSub(k), DemoHudWords.Fed(k, hatched, 2, 1), MatchScreenTwo.EggLine(k, hatched));
                    Calm("kaiju card", DemoHudWords.CardLines(k, hatched, 10, 20, 100));
                    foreach (MomentId id in System.Enum.GetValues(typeof(MomentId))) Calm("moment", DemoHudWords.Moment(id, k, hatched));
                    if (k == KaijuState.Egg) continue;
                    KaijuMomentTracker.BannerParts(k, 64, 41, out string headline, out string reason);
                    Calm("banner", headline, reason);
                }
            BannerSpec locked = KaijuMomentTracker.BerserkLockBanner();
            Calm("banner", locked.Headline, locked.Reason, KaijuMomentTracker.WordBerserk);
            foreach (MomentRecipe r in MomentRecipes.All) if (r != null) Calm("big moment", r.Title);
            foreach (CriticalMass.Runtime.Audio.AnnouncerLine l in CriticalMass.Runtime.Audio.AnnouncerLines.Table)
                Calm("voice " + l.Id, l.Text, DemoHudWords.Spoken(l.Trigger, l.Text));
            foreach (CriticalMass.Runtime.Audio.Sound.CueDef c in CriticalMass.Runtime.Audio.Sound.SoundTable.Cues) Calm("caption " + c.Id, c.Caption);
            foreach (HotspotDef h in HotspotTable.All) Calm("hotspot " + h.Id, h.Name, h.Meaning);
        }

        [Test]
        public void NoStepOfTheGuideCallsTheWildKaijuAngry()
        {
            foreach (KaijuState k in System.Enum.GetValues(typeof(KaijuState)))
                foreach (GuideStep step in System.Enum.GetValues(typeof(GuideStep)))
                    Calm("guide", DemoGuide.Line(step, k, TeamId.Azure), DemoGuide.Line(step, k, TeamId.Crimson));
        }

        [Test]
        public void TheLinesAboutCorruptionAreReadAsTheyAreWritten()
        {
            foreach (CriticalMass.Runtime.Audio.AnnouncerLine l in CriticalMass.Runtime.Audio.AnnouncerLines.Table)
                if (l.Trigger == CriticalMass.Runtime.Audio.AnnouncerTrigger.BerserkLocked || l.Trigger == CriticalMass.Runtime.Audio.AnnouncerTrigger.BerserkHatch)
                {
                    Assert.AreEqual(l.Text, DemoHudWords.Spoken(l.Trigger, l.Text), l.Id);
                    Assert.AreEqual(l.Text, l.Trigger == CriticalMass.Runtime.Audio.AnnouncerTrigger.BerserkHatch ? DemoHudWords.WentWild : DemoHudWords.WildEgg, "the banner of the same event, or there would be two");
                }
        }

        /// <summary>The words packs (tips, results, story, voice) and every text written in the game's own code. Names of objects and of
        /// saved states stay as they are: no player sees them.</summary>
        [Test]
        public void NoWordsPackAndNoTextInTheCodeCallsTheWildKaijuAngry()
        {
            string game = System.IO.Path.Combine(UnityEngine.Application.dataPath, "_Game");
            foreach (string f in System.IO.Directory.GetFiles(System.IO.Path.Combine(game, "Resources", "Lore"), "*.json"))
                foreach (System.Text.RegularExpressions.Match m in Regex.Matches(System.IO.File.ReadAllText(f), "\"((?:[^\"\\\\]|\\\\.)*)\""))
                    if (m.Groups[1].Value.Contains(" ")) Calm(System.IO.Path.GetFileName(f), m.Groups[1].Value);
            var names = new System.Collections.Generic.HashSet<string> { " berserk=", "Rage Label", "Rage ", "Rage Head", "kaiju cluster (egg, rage, hatch timer)",
                "Kaiju/Rage Label", "Kaiju/Rage 0", "Kaiju/Rage 4", "Kaiju Berserk Shards" };
            foreach (string f in System.IO.Directory.GetFiles(System.IO.Path.Combine(game, "Runtime"), "*.cs", System.IO.SearchOption.AllDirectories))
                foreach (string line in System.IO.File.ReadAllLines(f))
                {
                    if (!Angry.IsMatch(line)) continue;
                    int note = line.IndexOf("//", System.StringComparison.Ordinal);
                    foreach (System.Text.RegularExpressions.Match m in Regex.Matches(note < 0 ? line : line.Substring(0, note), "\"((?:[^\"\\\\]|\\\\.)*)\""))
                    {
                        string s = m.Groups[1].Value;
                        if ((s.Contains(" ") || s == s.ToUpperInvariant()) && !names.Contains(s)) Calm(System.IO.Path.GetFileName(f), s);
                    }
                }
        }

        /// <summary>Film of build seven: "+25 allegiance" over the egg. No player knows the word; the egg box says who fed it.</summary>
        [Test]
        public void FeedingTheEggIsSaidInTheEggBoxsWords()
        {
            Assert.AreEqual("AZURE FED IT +25", DemoHudWords.FedPop(TeamId.Azure, 25));
            Assert.AreEqual("CRIMSON FED IT +5", DemoHudWords.FedPop(TeamId.Crimson, 5));
            Assert.AreEqual("Azure has fed it more. Azure 50, Crimson 25.", DemoHudWords.CardLines(KaijuState.Egg, false, 50, 25, 3)[0]);
            string all = string.Join("|", DemoHudWords.CardLines(KaijuState.Neutral, true, 0, 0, 100)) + "|" + DemoHudWords.CardSub(KaijuState.Berserk) + "|" +
                         DemoHudWords.FedBy + "|" + DemoHudWords.FeedSource + "|" + DemoHudWords.FeedToWin + "|" + DemoHudWords.FeedsEgg + "|" +
                         DemoHudWords.CarryMeaning + "|" + DemoHudWords.CarryCard;
            foreach (string odd in new[] { "allegiance", "berserk", "instability", "rage" }) StringAssert.DoesNotContain(odd, all.ToLowerInvariant());
        }
    }
}
