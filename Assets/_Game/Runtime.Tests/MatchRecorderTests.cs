using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>The match record of a played match is written only when asked, and its checks know the game's own words.</summary>
    public sealed class MatchRecorderTests
    {
        static string Folder(bool demo, params string[] args) => MatchRecorder.FolderOf(args, demo, f => f == "/there", out _, out _);

        [Test]
        public void OnlyAStartLineThatAsksGetsARecord()
        {
            Assert.IsNull(Folder(false));
            Assert.IsNull(Folder(false, "-autoplay", "-perfLog", "/there"));
            Assert.IsNull(Folder(false, "-matchRecord"));
            Assert.IsNull(Folder(false, "-matchRecord", "-autoplay"));
            Assert.IsNull(Folder(false, "-matchRecord", "/not-there"));
            Assert.AreEqual("/there", Folder(false, "-MATCHRECORD", "/there"));
            Assert.AreEqual("/there", Folder(false, "-hands", "/there"));
        }

        [Test]
        public void TheDemoThatPeopleGetNeverWritesOne()
        {
            Assert.IsNull(Folder(true, "-matchRecord", "/there"));
            Assert.IsNull(Folder(true, "-demoTour", "-matchRecord", "/there"), "the film of the demo build is the same program");
            Assert.IsNull(Folder(true, "-hands", "/there"));
        }

        static GoalFacts Facts(ClassId cls = ClassId.Warrior) => new GoalFacts
        {
            Cls = cls, Team = TeamId.Azure, Alive = true, Egg = true, BushLeft = true, PillarStands = true, Kaiju = KaijuState.Egg, ToEgg = 30,
        };

        [Test]
        public void EveryGoalOfTheGuideIsPossibleForItsClass_AndNotForAnother()
        {
            GoalFacts f = Facts(ClassId.Miner);
            string dig = DemoGuide.Words(GuideStep.Dig, Input.ControlDevice.KeyboardMouse), back = DemoGuide.Words(GuideStep.PutBack, Input.ControlDevice.KeyboardMouse);
            Assert.IsNull(GoalCheck.Impossible(dig, f));
            Assert.IsNotNull(GoalCheck.Impossible(back, f), "nothing dug yet");
            Assert.IsNotNull(GoalCheck.Impossible("Turn the wheel, then Right Click puts it back", f), "the other wording");
            f.Blocks = 1;
            Assert.IsNull(GoalCheck.Impossible(back, f));
            f.Cls = ClassId.Farmer;
            Assert.IsNotNull(GoalCheck.Impossible(dig, f));

            string tnt = DemoGuide.Words(GuideStep.ThrowTnt, Input.ControlDevice.KeyboardMouse), wall = DemoGuide.Words(GuideStep.Wall, Input.ControlDevice.KeyboardMouse);
            string heal = DemoGuide.Words(GuideStep.Heal, Input.ControlDevice.KeyboardMouse);
            Assert.IsNull(GoalCheck.Impossible(tnt, Facts(ClassId.Demolitions)));
            Assert.IsNotNull(GoalCheck.Impossible(tnt, Facts()));
            Assert.IsNull(GoalCheck.Impossible(wall, Facts(ClassId.Builder)));
            Assert.IsNotNull(GoalCheck.Impossible(wall, Facts()));
            f = Facts(ClassId.Healer);
            Assert.IsNotNull(GoalCheck.Impossible(heal, f), "nobody is hurt");
            f.FriendHurt = true;
            Assert.IsNull(GoalCheck.Impossible(heal, f));
        }

        [Test]
        public void EggPillarHillAndKaiju()
        {
            GoalFacts f = Facts();
            string pillar = DemoGuide.Words(GuideStep.Pillar, Input.ControlDevice.KeyboardMouse), egg = DemoGuide.Words(GuideStep.EggNews, Input.ControlDevice.KeyboardMouse);
            Assert.IsNull(GoalCheck.Impossible(pillar, f));
            Assert.IsNull(GoalCheck.Impossible(egg, f));
            Assert.IsNotNull(GoalCheck.Impossible(DemoHudWords.TakeToTheEgg, f), "empty hands");
            Assert.IsNotNull(GoalCheck.Impossible(DemoHudWords.PushCrimson, f), "nobody there");
            f.Carry = CarryKind.Biomass;
            f.Load = 3;
            f.EnemyOnHill = true;
            Assert.IsNull(GoalCheck.Impossible(DemoHudWords.TakeToTheEgg, f));
            Assert.IsNotNull(GoalCheck.Impossible(DemoHudWords.TakeCrystals, f));
            Assert.IsNull(GoalCheck.Impossible(DemoHudWords.PushCrimson, f));
            Assert.IsNotNull(GoalCheck.Impossible(DemoHudWords.PushAzure, f));
            f.Egg = f.PillarStands = false;
            f.Kaiju = KaijuState.Azure;
            Assert.IsNotNull(GoalCheck.Impossible(pillar, f));
            Assert.IsNotNull(GoalCheck.Impossible(egg, f));
            Assert.IsNotNull(GoalCheck.Impossible(DemoHudWords.TakeToTheEgg, f));
            Assert.IsNull(GoalCheck.Impossible(DemoGuide.Chose(KaijuState.Azure, TeamId.Azure), f));
            Assert.IsNotNull(GoalCheck.Impossible(DemoGuide.Chose(KaijuState.Crimson, TeamId.Azure), f));
            Assert.IsNotNull(GoalCheck.Impossible(DemoHudWords.NoScoreOurs, f), "nothing stops his team's points");
            f.OursStopped = true;
            Assert.IsNull(GoalCheck.Impossible(DemoHudWords.NoScoreOurs, f));
            f.OursStopped = false;
            Assert.IsNotNull(GoalCheck.Impossible(DemoHudWords.HitCrimsons, f));
            Assert.IsNull(GoalCheck.Impossible(DemoHudWords.GoToTheHill, f));
            f.Alive = false;
            Assert.IsNotNull(GoalCheck.Impossible(DemoHudWords.GoToTheHill, f));
        }

        [Test]
        public void BodiesAndWords()
        {
            Assert.IsNull(MatchWatch.OffTheGround(0.3, MatchWatch.FeetMetres));
            StringAssert.StartsWith("floats 1.2 m", MatchWatch.OffTheGround(1.2, MatchWatch.FeetMetres));
            StringAssert.StartsWith("is 2.0 m below", MatchWatch.OffTheGround(-2, MatchWatch.FeetMetres));
            Assert.AreEqual("Goal(cut)", MatchWatch.WithoutWords("Goal('SomebodysName' cut)"));
            Assert.AreEqual("has no material", MatchWatch.Broken(null));
        }
    }
}
