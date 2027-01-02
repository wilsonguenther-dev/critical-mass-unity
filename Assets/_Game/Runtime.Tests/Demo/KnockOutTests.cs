using System.Linq;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Runtime.View.Mechanics;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>Whom the camera follows while the player waits, and what the two screens around it say.</summary>
    public sealed class KnockOutTests
    {
        static World Sandbox()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            return World.CreateWorld(new WorldOptions { Config = cfg, Seed = 7, TeamSize = DemoRules.TeamSize(cfg) });
        }

        static int Enemy(World w)
        {
            for (int i = 0; i < w.ActorCount; i++) if (w.Actors[i].Team != w.Actors[0].Team && !DemoHooks.Benched(w, i)) return i;
            return -1;
        }

        static void Put(World w, int id, double x, double z) { w.X[id] = w.PrevX[id] = x; w.Z[id] = w.PrevZ[id] = z; }

        static WatchTarget Out(World w, int by, DamageCause cause)
        {
            Put(w, 0, 3, 4);
            w.Actors[0].Alive = false;
            w.Actors[0].LastAttacker = by;
            w.Actors[0].LastCause = cause;
            var t = new WatchTarget();
            t.Begin(w, 0);
            return t;
        }

        static void At(WatchTarget t, double x, double z)
        {
            Assert.AreEqual(x, t.X, 1e-6);
            Assert.AreEqual(z, t.Z, 1e-6);
        }

        [TearDown]
        public void TearDown() => DepthNames.Unbind();

        // ---- whom to follow

        [TestCase(DamageCause.Melee)]
        [TestCase(DamageCause.Explosion)]
        public void TheFighterWhoDidItIsFollowed(DamageCause cause)
        {
            World w = Sandbox();
            int by = Enemy(w);
            Put(w, by, 10, 20);
            WatchTarget t = Out(w, by, cause);
            Assert.AreEqual(WatchKind.Fighter, t.Kind);
            Assert.AreEqual(by, t.Fighter);
            At(t, 3, 4);   // it starts at the player's own spot
            t.Step(w, 1);
            At(t, 10, 20);
            w.X[by] = 12;
            t.Step(w, 0.5);
            At(t, 11, 20);   // drawn between two ticks, like the fighter
        }

        [Test]
        public void WhenTheFollowedFighterIsKnockedOutThePictureStaysWhereTheyWere()
        {
            World w = Sandbox();
            int by = Enemy(w);
            Put(w, by, 10, 20);
            WatchTarget t = Out(w, by, DamageCause.Melee);
            t.Step(w, 1);
            w.Actors[by].Alive = false;
            t.Step(w, 1);
            Assert.IsTrue(t.Held);
            w.Actors[by].Alive = true;   // back at their base, far away
            Put(w, by, -40, -40);
            t.Step(w, 1);
            At(t, 10, 20);
        }

        [Test]
        public void WhenTheFollowedFighterLeavesThePictureStaysToo()
        {
            World w = Sandbox();
            int by = Enemy(w);
            Put(w, by, 10, 20);
            WatchTarget t = Out(w, by, DamageCause.Melee);
            t.Step(w, 1);
            w.Demo.Roster.Benched[by] = 1;
            Put(w, by, -40, -40);
            t.Step(w, 1);
            At(t, 10, 20);
        }

        [TestCase(DamageCause.KaijuMelee, -2)]
        [TestCase(DamageCause.KaijuSlam, -1)]
        public void TheKaijuIsFollowedWhenItDidIt(DamageCause cause, int by)
        {
            World w = Sandbox();
            w.Kaiju.State = KaijuState.Crimson;
            w.Kaiju.KoIn = 0;
            w.Kaiju.PrevX = w.Kaiju.X = -8;
            w.Kaiju.PrevZ = w.Kaiju.Z = 6;
            WatchTarget t = Out(w, by, cause);
            Assert.AreEqual(WatchKind.Kaiju, t.Kind);
            t.Step(w, 1);
            At(t, -8, 6);
            Assert.AreEqual("Watching the kaiju", t.Line(w));
            w.Kaiju.KoIn = 5;
            w.Kaiju.X = w.Kaiju.PrevX = 30;
            t.Step(w, 1);
            At(t, -8, 6);
        }

        [TestCase(DamageCause.Fall, -1)]
        [TestCase(DamageCause.Crush, -1)]
        [TestCase(DamageCause.None, -1)]
        public void NobodyDidItSoThePictureStaysOnYourOwnSpot(DamageCause cause, int by)
        {
            World w = Sandbox();
            WatchTarget t = Out(w, by, cause);
            Assert.AreEqual(WatchKind.OwnSpot, t.Kind);
            t.Step(w, 1);
            At(t, 3, 4);
            Assert.AreEqual(string.Empty, t.Line(w), "nobody to name");
        }

        [Test]
        public void ANewKnockOutForgetsTheLastOne()
        {
            World w = Sandbox();
            int by = Enemy(w);
            WatchTarget t = Out(w, by, DamageCause.Melee);
            w.Actors[by].Alive = false;
            t.Step(w, 1);
            Assert.IsTrue(t.Held);
            w.Actors[0].LastAttacker = -1;
            w.Actors[0].LastCause = DamageCause.Fall;
            t.Begin(w, 0);
            Assert.IsFalse(t.Held);
            Assert.AreEqual(-1, t.Fighter);
        }

        [Test]
        public void TheLineNamesTheFighterOnTheScreen()
        {
            World w = Sandbox();
            int by = Enemy(w);
            WatchTarget t = Out(w, by, DamageCause.Melee);
            DepthNames.Unbind();
            Assert.AreEqual("Watching " + DemoHudWords.TeamName(w.Actors[by].Team) + " " + KillWords.ClassName(w.Actors[by].Cls), t.Line(w), "no names in this match");
            DepthNames.Bind(w);
            string name = DepthNames.Name(by);
            if (name != null) Assert.AreEqual("watching " + name.ToLowerInvariant(), t.Line(w).ToLowerInvariant());
        }

        [Test]
        public void ItLastsOnlyWhileThePlayerWaits()
        {
            World w = Sandbox();
            Assert.IsFalse(KnockOutWatch.Waiting(w, 0));
            w.Actors[0].Alive = false;
            Assert.IsTrue(KnockOutWatch.Waiting(w, 0));
            w.Match.Phase = MatchPhase.Ended;
            Assert.IsFalse(KnockOutWatch.Waiting(w, 0));
            Assert.IsFalse(KnockOutWatch.Waiting(null, 0));
        }

        [Test]
        public void TheCameraGlidesAndArrives()
        {
            Assert.AreEqual(0, CameraFollowTarget.Glide(0), 1e-9);
            Assert.AreEqual(1, CameraFollowTarget.Glide(CameraFollowTarget.GlideSeconds), 1e-9);
            Assert.AreEqual(1, CameraFollowTarget.Glide(60), 1e-9);
            for (double s = 0; s < 1; s += 0.05) Assert.GreaterOrEqual(CameraFollowTarget.Glide(s + 0.05), CameraFollowTarget.Glide(s));
        }

        // ---- the board's words

        [Test]
        public void TheBoardSaysWhoAndHow()
        {
            Assert.AreEqual("Crimson Miner", KnockedOutWords.Who(17, DamageCause.Melee, TeamId.Crimson, ClassId.Miner));
            Assert.AreEqual("Hit you with a pickaxe", KnockedOutWords.How(17, DamageCause.Melee, ClassId.Miner));
            Assert.AreEqual("Blew you up", KnockedOutWords.How(17, DamageCause.Explosion, ClassId.Demolitions));
            Assert.AreEqual("The kaiju", KnockedOutWords.Who(-2, DamageCause.KaijuMelee, TeamId.Azure, ClassId.Miner));
            Assert.AreEqual("You jumped off", KnockedOutWords.Who(-1, DamageCause.Fall, TeamId.Azure, ClassId.Miner));
            Assert.AreEqual("second", KnockedOutWords.Unit(1));
            Assert.AreEqual("seconds", KnockedOutWords.Unit(4));
        }

        // ---- the end screen

        [Test]
        public void TheHillLineAddsUpWithTheNumbersUnderIt()
        {
            Assert.AreEqual("Azure held it 41 seconds longer.", ResultsWords.HillLine(MatchResult.Azure, 152.4, 110.6));
            Assert.AreEqual("152 seconds", ResultsWords.Seconds(152.4));
            Assert.AreEqual("111 seconds", ResultsWords.Seconds(110.6));
            Assert.AreEqual("Crimson held it 1 second longer.", ResultsWords.HillLine(MatchResult.Crimson, 9, 10));
            Assert.AreEqual("Crimson held it 0.4 seconds longer.", ResultsWords.HillLine(MatchResult.Crimson, 9.8, 10.2));
            Assert.AreEqual("Nobody held the hill.", ResultsWords.HillLine(MatchResult.Draw, 0, 0));
            Assert.AreEqual("Azure won the match.", ResultsWords.HillLine(MatchResult.Azure, 5, 9));
            Assert.AreEqual("It is a draw!", ResultsWords.Title(MatchResult.Draw));
            Assert.AreEqual("The egg did not hatch.", ResultsWords.KaijuLine(KaijuState.Egg));
            Assert.AreEqual("The kaiju chose Azure.", ResultsWords.KaijuLine(KaijuState.Azure));
        }

        [Test]
        public void TheStagePlaysWinOrLoseAndIdleUntilThoseClipsExist()
        {
            Assert.AreEqual("Victory", ResultStage.ClipFor(MatchResult.Azure, TeamId.Azure, c => true));
            Assert.AreEqual("Defeat", ResultStage.ClipFor(MatchResult.Crimson, TeamId.Azure, c => true));
            Assert.AreEqual("Victory", ResultStage.ClipFor(MatchResult.Crimson, TeamId.Crimson, c => true));
            Assert.AreEqual("Idle", ResultStage.ClipFor(MatchResult.Draw, TeamId.Crimson, c => true));
            Assert.AreEqual("Idle", ResultStage.ClipFor(MatchResult.Azure, TeamId.Azure, c => c == "Idle"));
            Assert.AreEqual("Idle", ResultStage.ClipFor(MatchResult.Azure, TeamId.Crimson, c => c == "Victory" || c == "Idle"));
        }

        [Test]
        public void EveryClassAndEveryEndOfTheKaijuHasAPictureName()
        {
            foreach (ClassId c in ClassIds.All)
            {
                string[] names = PictureSlot.ForClass(c, TeamId.Crimson);
                Assert.AreEqual(names[1] + "-crimson", names[0], "a team's own picture goes first");
                Assert.IsNotNull(Resources.Load<Texture2D>(CriticalMass.Runtime.Menu.WoodSprites.Folder + names[1]), names[1]);
            }
            var all = new[] { KaijuState.Egg, KaijuState.Neutral, KaijuState.Azure, KaijuState.Crimson, KaijuState.Berserk };
            Assert.AreEqual(all.Length, all.Select(PictureSlot.ForKaiju).Distinct().Count());
        }
    }
}
