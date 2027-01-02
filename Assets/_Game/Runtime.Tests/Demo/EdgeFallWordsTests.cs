using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>Off the island (-edgeFall): who switches it on, what the player reads, and how the body goes down.</summary>
    public sealed class EdgeFallWordsTests
    {
        [TearDown]
        public void Back() => EdgeFall.Override = null;

        static World Match(bool on)
        {
            EdgeFall.Override = on;
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            EdgeFall.ApplyTo(cfg);
            return World.CreateWorld(new WorldOptions { Config = cfg, Seed = 7, TeamSize = DemoRules.TeamSize(cfg), HumanTeam = TeamId.Azure, HumanClass = ClassId.Warrior });
        }

        [Test]
        public void TheStartLineDecidesAndTheMatchKeepsIt()
        {
            Assert.AreEqual(EdgeFall.Default, EdgeFall.Asked(new[] { "game" }));
            Assert.IsTrue(EdgeFall.Asked(new[] { "game", "-EDGEFALL" }));
            Assert.IsFalse(EdgeFall.Asked(new[] { "game", "-noEdgeFall" }));
            Assert.IsFalse(EdgeFall.Asked(new[] { "-edgeFall", "-noEdgeFall" }));
            Assert.IsTrue(DemoHooks.EdgeOn(Match(true)));
            Assert.IsFalse(DemoHooks.EdgeOn(Match(false)));
        }

        [Test]
        public void ARefusedJumpSaysHowOneLeapsOnlyWhenOneCan()
        {
            World w = Match(true);
            Assert.AreEqual("No room to land", EdgeFall.Refused(w, 0, 1));
            w.Demo.Edge.ToldTick[0] = w.Tick;
            Assert.AreEqual("Nowhere to land: jump again to leap off", EdgeFall.Refused(w, 0, 1));
            Assert.AreEqual(EdgeFall.JumpAgain, Menu.MenuWords.Sentence(EdgeFall.JumpAgain), "said as it is written, so it can be taken back when he has leapt");
            Assert.AreEqual("Too late to jump", EdgeFall.Refused(w, 0, 2));
            Assert.AreEqual("No room to land", EdgeFall.Refused(Match(false), 0, 1));
        }

        [Test]
        public void TheBoardNamesWhoeverHitHimBeforeHeFell()
        {
            // hunt 4 H2: a fall nobody caused is his own leap, and he is told where he comes back
            Assert.AreEqual("You jumped off", KnockedOutWords.Who(-1, DamageCause.Fall, TeamId.Azure, ClassId.Miner));
            Assert.AreEqual("You come back near here", KnockedOutWords.How(-1, DamageCause.Fall, ClassId.Miner, true));
            Assert.AreEqual(string.Empty, KnockedOutWords.How(-1, DamageCause.Fall, ClassId.Miner, false), "no ground near: back at base, nothing promised");
            Assert.AreEqual("You are back near the edge", SelfNews.Back(-1, DamageCause.Fall, "You jumped off", true));
            Assert.AreEqual("You fell. You are back", SelfNews.Back(-1, DamageCause.Fall, "You jumped off", false));
            Assert.AreEqual("You fell. You are back", SelfNews.Back(Damage.KaijuSource, DamageCause.Fall, "The kaiju", true), "thrown: back at base");
            Assert.AreEqual("Crimson Miner", KnockedOutWords.Who(7, DamageCause.Fall, TeamId.Crimson, ClassId.Miner));
            Assert.AreEqual("The kaiju", KnockedOutWords.Who(Damage.KaijuSource, DamageCause.Fall, TeamId.Azure, ClassId.Miner));
            Assert.AreEqual("Hit you, then you fell", KnockedOutWords.How(7, DamageCause.Fall, ClassId.Miner));
            Assert.AreEqual("Hit you, then you fell", KnockedOutWords.How(Damage.KaijuSource, DamageCause.Fall, ClassId.Miner));
            Assert.AreEqual("You fell. You are back", SelfNews.Back(7, DamageCause.Fall, "Crimson Miner"));
        }

        [Test]
        public void TheBodyGoesOutOverTheRimAndDownAndThePictureStays()
        {
            LaunchPlan p = DeathLaunch.OverTheEdge(0, -1);
            Assert.IsTrue(p.Falls);
            DeathLaunch.Evaluate(p, p.Flight, out float along, out float height, out _);
            Assert.Greater(along, 0.9f, "past the corner of the rim before he sinks below it");
            Assert.AreEqual(0f, height, 0.01f);
            DeathLaunch.Evaluate(p, 1f, out _, out height, out float tumble);
            Assert.Less(height, -4f, "well down after a second");
            Assert.AreEqual(0f, tumble);

            World w = Match(true);
            w.Actors[0].LastCause = DamageCause.Fall;
            w.Actors[0].LastAttacker = 7;
            var watch = new WatchTarget();
            watch.Begin(w, 0);
            Assert.AreEqual(WatchKind.OwnSpot, watch.Kind);
            Assert.AreEqual(w.X[0], watch.X, 1e-6);
        }
    }
}
