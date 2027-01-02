using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>Off the island (-edgeFall): who switches it on, what the player reads, and how the body goes down.</summary>
    public sealed class EdgeFallWordsTests
    {
        [TearDown]
        public void Back()
        {
            EdgeFall.Override = null;
            EdgeFall.Watch(null, 0);
            DemoMessages.Clear();
        }

        /// <summary>The player at the south rim, pushing against it, his first jump into the open just refused.</summary>
        static World Refused(bool on)
        {
            World w = Match(on);
            Go(w, 180, 0, false);
            w.Demo.Roster.Frozen = true;
            w.X[0] = w.PrevX[0] = 56f;
            w.Z[0] = w.PrevZ[0] = 4f;
            w.Actors[0].SpawnProtect = w.Actors[0].StandUp = 0;
            Go(w, 10, -1, false);
            Go(w, 1, -1, true);
            Go(w, 8, -1, false);
            Assert.IsTrue(w.Actors[0].Alive);
            return w;
        }

        static void Go(World w, int ticks, double z, bool jump)
        {
            InputFrame f = SimInput.EmptyInput(), scratch = SimInput.EmptyInput();
            for (int t = 0; t < ticks; t++)
            {
                f.AimX = f.AimZ = double.NaN;
                f.MoveX = 0;
                f.MoveZ = z;
                f.Jump = jump;
                MatchTick.Advance(w, f, scratch);
            }
        }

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
            World away = Match(true);
            Assert.AreEqual("No room to land", EdgeFall.Refused(away, 0, 1));
            away.Demo.Edge.ToldTick[0] = away.Tick;
            Assert.AreEqual("No room to land", EdgeFall.Refused(away, 0, 1), "refused just now, but he does not stand at the rim: the next press would not leap");
            World w = Refused(true);
            Assert.AreEqual("Jump again and you are knocked out", EdgeFall.Refused(w, 0, 1));
            Assert.AreEqual(EdgeFall.JumpAgain, Menu.MenuWords.Sentence(EdgeFall.JumpAgain), "said as it is written, so it can be taken back when he has leapt");
            Assert.AreEqual("Too late to jump", EdgeFall.Refused(w, 0, 2));
            Assert.AreEqual("No room to land", EdgeFall.Refused(Refused(false), 0, 1));
        }

        [Test]
        public void TheWarningIsUpOnlyWhileTheNextPressWouldKnockHimOut()
        {
            DemoMessages.Clear();
            World w = Refused(true);
            DemoMessages.Say("No room to land", Urgency.Answer, 1.8f);
            EdgeFall.Watch(w, 0);
            Assert.AreEqual(EdgeFall.JumpAgain, DemoMessages.Text, "in place of the plain refusal");
            EdgeFall.Watch(w, 0);
            Assert.AreEqual(EdgeFall.JumpAgain, DemoMessages.Text);
            Go(w, 6, 1, false);
            Assert.IsTrue(DemoHooks.LeapOffered(w, 0), "the first press is still remembered");
            EdgeFall.Watch(w, 0);
            Assert.IsNull(DemoMessages.Text, "but he walks away from the rim");
            Go(w, 14, -1, false);
            Assert.IsTrue(DemoHooks.NextPressLeaps(w, 0), "back at it in time");
            EdgeFall.Watch(w, 0);
            Assert.AreEqual(EdgeFall.JumpAgain, DemoMessages.Text);
            Go(w, 1, -1, true);
            Assert.IsFalse(w.Actors[0].Alive, "and it was true");
            EdgeFall.Watch(w, 0);
            Assert.IsNull(DemoMessages.Text);
        }

        [Test]
        public void TheBoardNamesWhoeverHitHimBeforeHeFell()
        {
            // hunt 4 H2: a fall nobody caused is his own leap, and he is told where he comes back
            Assert.AreEqual("You jumped off", KnockedOutWords.Who(-1, DamageCause.Fall, TeamId.Azure, ClassId.Miner));
            Assert.AreEqual("What happened", KnockedOutWords.Lead(-1, DamageCause.Fall), "not 'Knocked out by You jumped off'");
            Assert.AreEqual("Knocked out by", KnockedOutWords.Lead(7, DamageCause.Fall), "thrown by an enemy");
            Assert.AreEqual("Knocked out by", KnockedOutWords.Lead(Damage.KaijuSource, DamageCause.Fall), "thrown by the kaiju");
            Assert.AreEqual("Knocked out by", KnockedOutWords.Lead(-1, DamageCause.Crush));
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
