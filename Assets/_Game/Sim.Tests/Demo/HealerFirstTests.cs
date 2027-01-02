using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>
    /// Pins the creator's ruling of Nov 19 2026 on whom computer fighters go for: "bots should be trying to target the healers or
    /// lowest health opponents within attack range." Nothing here changes a rule; it fails if a later change drops the ruling.
    /// How the choice is made (BotFsm.Perceive): a Hard bot (BotSkill.Profile) weighs its targets with BotSkill.FocusScore; Normal and
    /// Easy bots use the bot brain (TeamBrain.TargetScore: a Healer first, then the lowest health in reach, then the nearest).
    /// </summary>
    public sealed class HealerFirstTests
    {
        /// <summary>"target the healers or lowest health opponents within attack range" (the creator, Nov 19 2026): in every demo match
        /// the Normal and Easy computer fighters choose with the brain, and the brain puts a Healer first.</summary>
        [Test]
        public void InADemoMatchNormalAndEasyFightersPickWithTheBrainThatPutsHealersFirst()
        {
            GameConfig cfg = DemoKit.Sandbox().Config;
            Assert.IsTrue(TeamBrain.On(cfg), "the bot brain chooses targets in a demo match");
            Assert.IsTrue(cfg.Depth.BotBrain.TargetHealersFirst, "the brain puts a Healer first");
            Assert.IsFalse(cfg.Bots.Easy.FocusCarriers, "an Easy enemy chooses with the brain, not the Hard weighing");
        }

        /// <summary>"target the healers or lowest health opponents" (the creator, Nov 19 2026): a Hard fighter, which a Balanced demo
        /// match can raise an enemy to, scores a Healer and a hurt enemy lower (chosen sooner) than an unhurt non-Healer at the same distance.</summary>
        [Test]
        public void AHardFighterWeighsAHealerAndAHurtEnemyFirst()
        {
            World w = DemoKit.Sandbox();
            BotSkillConfig hard = w.Config.Bots.Hard;
            Assert.IsTrue(hard.FocusCarriers, "a Hard bot weighs its targets");
            Assert.IsFalse(w.Config.Depth.Classic, "the depth rules that weigh a Healer are on");
            int foe = -1;
            for (int i = 1; i < w.ActorCount && foe < 0; i++) if (w.Actors[i].Team != w.Actors[0].Team) foe = i;
            Assert.GreaterOrEqual(foe, 0, "an enemy to weigh");
            Actor t = w.Actors[foe];
            Assert.Greater(t.MaxHp, 0.0);
            t.CarryAmount = 0;
            t.CarryMeat = 0;
            const double d2 = 16;

            t.Cls = ClassId.Warrior;
            t.Hp = t.MaxHp;
            double unhurt = BotSkill.FocusScore(w, hard, foe, d2);
            t.Hp = t.MaxHp * 0.5;
            double hurt = BotSkill.FocusScore(w, hard, foe, d2);
            t.Cls = ClassId.Healer;
            t.Hp = t.MaxHp;
            double healer = BotSkill.FocusScore(w, hard, foe, d2);

            Assert.Less(hurt, unhurt, "the lower his health, the sooner he is chosen");
            Assert.Less(healer, unhurt, "a Healer is chosen before an unhurt fighter as near");
        }
    }
}
