using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Tests.Harness;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>
    /// Pins rulings of the creator that a demo match follows today, so a later change cannot drop one without a test failing.
    /// Nothing here changes a rule. Every world is a sandbox match built by DemoRules.ApplySandbox (DemoKit.Sandbox). The hill
    /// rule itself (a side scores nothing while its own kaiju stands on the hill, and scores again once it leaves) is pinned
    /// already in MatchLengthTests.TheScoreStopsWhileYourKaijuIsOnTheHill, so it is not repeated here.
    /// </summary>
    public sealed class CreatorRulingsTests
    {
        const double Tick = 1.0 / 30;

        /// <summary>A sandbox match with nobody alive: the tests put on the hill exactly who they need.</summary>
        static World Empty()
        {
            World w = DemoKit.Sandbox();
            for (int j = 0; j < w.ActorCount; j++)
            {
                w.Actors[j].Alive = false;
                w.Actors[j].RespawnIn = 1e9;
            }
            return w;
        }

        static void OnHill(World w, int id, ClassId cls)
        {
            DepthKit.Become(w, id, cls);
            DepthKit.Put(w, id, w.Map.Hill.X, w.Map.Hill.Z);
        }

        /// <summary>"I like the fighter counting as 2." (the creator, Nov 21 2026): in a demo match a Warrior on the hill counts as
        /// two bodies and any other class as one.</summary>
        [Test]
        public void AWarriorOnTheHillCountsAsTwo_Nov21IlikeTheFighterCountingAs2()
        {
            World w = Empty();
            Assert.IsFalse(w.Config.Depth.Classic, "the rules that weigh a Warrior are on in a demo match");
            Assert.AreEqual(2, w.Config.Depth.Mech.WarriorHoldWeight);
            int half = w.ActorCount / 2;
            OnHill(w, 0, ClassId.Warrior);
            OnHill(w, half, ClassId.Farmer);
            Hill.HillSystem(w, Tick);
            Assert.AreEqual(2, w.Mech.HillCounted[0], "one Warrior counts two");
            Assert.AreEqual(1, w.Mech.HillCounted[1], "one Farmer counts one");
            Assert.AreEqual(2, MechRules.HillWeight(w, 0));
            Assert.AreEqual(1, MechRules.HillWeight(w, half));
        }

        /// <summary>"capping the number of units that contribute to the hill at 10" (the creator, Nov 21 2026): in a demo match at
        /// most 10 weighted bodies per team count, at every team size, and bodies past the cap add nothing.</summary>
        [Test]
        public void AtMostTenCountTowardTheHillPerTeam_Nov21CapAt10()
        {
            World w = Empty();
            MechRulesConfig k = w.Config.Depth.Mech;
            Assert.AreEqual(10, k.HillContributorCap);
            Assert.IsFalse(k.HillCapScalesWithSize, "a flat 10, not scaled down at small team sizes");
            Assert.AreEqual(10, MechRules.HillCap(w));
            int half = w.ActorCount / 2;
            for (int i = 0; i < half; i++) OnHill(w, i, ClassId.Warrior);
            Assert.Greater(2 * half, 10, "a demo team has slots enough to pass the cap");
            Hill.HillSystem(w, Tick);
            Assert.AreEqual(2 * half, w.Mech.HillWeighted[0], "every Warrior weighed two");
            Assert.AreEqual(10, w.Mech.HillCounted[0], "and only 10 of them count");
        }

        /// <summary>Our Nov 21 2026 answer, which the creator let stand: "the Kaiju waits at the hill's edge instead of standing on it
        /// and blocking its own team's score". The rule is on in a demo match (Kaiju.Idle reads MechRules.KaijuIdleOn). How it walks
        /// there is pinned in B16MechanicsTests.ASidedKaijuWithNoTargetWaitsOutsideTheScoringRingFacingIn.</summary>
        [Test]
        public void ASidedKaijuWaitsOffTheHillInADemoMatch_Nov21()
        {
            World w = DemoKit.Sandbox();
            Assert.IsTrue(w.Config.Depth.Mech.KaijuIdleOffHill);
            Assert.IsTrue(MechRules.KaijuIdleOn(w));
        }

        /// <summary>"for now let's not worry about sprint, slide, parry." (the creator, Nov 22 2026): a demo match has no sprint
        /// (Travel), no slide and no guard or parry, also when the owner's play build turned every class move on before the
        /// sandbox rules were written (ApplySandbox is written last).</summary>
        [Test]
        public void NoSprintSlideOrParryInADemoMatch_Nov22()
        {
            MovesConfig m = DemoKit.Sandbox().Config.Depth.Moves;
            Assert.IsFalse(m.Travel, "no sprint");
            Assert.IsFalse(m.Slide, "no slide");
            Assert.IsFalse(m.Guard, "no guard or parry");

            GameConfig cfg = GameConfig.CreateDefault();
            MovesConfig.PlayBuildAllOn(cfg.Depth.Moves);
            DemoRules.ApplySandbox(cfg);
            Assert.IsFalse(cfg.Depth.Moves.Travel, "no sprint after a play build");
            Assert.IsFalse(cfg.Depth.Moves.Slide, "no slide after a play build");
            Assert.IsFalse(cfg.Depth.Moves.Guard, "no parry after a play build");
        }

        /// <summary>"I think the team that feeds it more should get the Kaiju unless it becomes corrupted." (the creator, Nov 19 2026):
        /// the hatch goes to the larger allegiance, to nobody on a tie, and wild when corruption locked it; and the one rule that can
        /// move a kaiju to the other side afterwards (the comeback rules) is off in a demo match.</summary>
        [Test]
        public void TheSideThatFedItMoreGetsTheKaijuUnlessCorrupted_Nov19()
        {
            World w = DemoKit.Sandbox();
            MatchState m = w.Match;
            m.BerserkLocked = false;
            m.Allegiance.Azure = 5;
            m.Allegiance.Crimson = 3;
            Assert.AreEqual(KaijuState.Azure, Kaiju.ResolveHatch(m));
            m.Allegiance.Azure = 3;
            m.Allegiance.Crimson = 5;
            Assert.AreEqual(KaijuState.Crimson, Kaiju.ResolveHatch(m));
            m.Allegiance.Azure = 4;
            m.Allegiance.Crimson = 4;
            Assert.AreEqual(KaijuState.Neutral, Kaiju.ResolveHatch(m));
            m.Allegiance.Azure = 9;
            m.BerserkLocked = true;
            Assert.AreEqual(KaijuState.Berserk, Kaiju.ResolveHatch(m), "corrupted: nobody's");
            Assert.IsFalse(w.Config.Depth.Comeback.Enabled, "no switching sides after the hatch");
        }

        /// <summary>"I do think their speed should be a touch slower" (the creator, Nov 21 2026, of the Warrior): in a demo match the
        /// Warrior walks slower than every other class.</summary>
        [Test]
        public void TheWarriorIsSlowerThanEveryOtherClass_Nov21()
        {
            GameConfig cfg = DemoKit.Sandbox().Config;
            double warrior = cfg.Class(ClassId.Warrior).MoveSpeed;
            foreach (ClassId c in ClassIds.All)
            {
                if (c == ClassId.Warrior) continue;
                Assert.Less(warrior, cfg.Class(c).MoveSpeed, "the Warrior is slower than the " + c);
            }
        }
    }
}
