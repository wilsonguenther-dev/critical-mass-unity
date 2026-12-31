using System.Collections.Generic;
using System.Linq;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.Progression;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The sandbox mode's request, its flags, and the demo panel's row list. The rules themselves are tested without
    /// Unity in Sim.Tests/Demo.</summary>
    public sealed class DemoModeTests
    {
        [TearDown]
        public void Restore() => GameFlow.ResetForTests();

        static MatchSetupChoice Choice() => PlayModes.ToChoice(MatchMode.Sandbox, MatchSetupChoice.Default, 5);

        [Test]
        public void ASandboxRequestBuildsASandboxWorldAndANormalOneDoesNot()
        {
            MatchRequest r = MatchRequest.From(Choice(), 7);
            GameConfig cfg = GameConfig.CreateDefault();
            World w = World.CreateWorld(r.ToWorldOptions(cfg));
            Assert.IsTrue(DemoHooks.On(w));
            Assert.AreEqual(2 * PlayModes.SandboxSize, w.ActorCount);
            Assert.AreEqual(DemoRules.MatchSeconds, cfg.MatchSeconds);
            Assert.AreEqual(GameConfig.CreateDefault().HatchSeconds, cfg.HatchSeconds, "the natural hatch stays");
            Assert.AreEqual(1, cfg.Depth.Moves.Mask(), "class moves off but TNT on its own key, in every build");
            Assert.AreEqual(BotDifficulty.Easy, r.BotDifficulty);

            foreach (MatchMode m in new[] { MatchMode.Custom, MatchMode.Quick, MatchMode.FullBattle, MatchMode.Practice, MatchMode.Demo, MatchMode.Range })
            {
                GameConfig other = GameConfig.CreateDefault();
                MatchRequest.From(PlayModes.ToChoice(m, MatchSetupChoice.Default, 5), 7).ToWorldOptions(other);
                Assert.IsFalse(other.Depth.Demo.On, m.ToString());
            }
        }

        [Test]
        public void ABackdropNeverTakesTheSandboxRules()
        {
            MatchRequest r = MatchRequest.From(Choice(), 7);
            r.Backdrop = true;
            GameConfig cfg = GameConfig.CreateDefault();
            r.ToWorldOptions(cfg);
            Assert.IsFalse(cfg.Depth.Demo.On);
        }

        [Test]
        public void TheViewsIdleTakeOverIsOffInASandboxMatchAndComesBackAfter()
        {
            bool before = HumanControlGuard.IdleAutopilotEnabled;
            try
            {
                HumanControlGuard.IdleAutopilotEnabled = true;
                PlayModes.OnMatchPrepared(Choice());
                Assert.IsFalse(HumanControlGuard.IdleAutopilotEnabled);
                PlayModes.OnMatchPrepared(PlayModes.ToChoice(MatchMode.Quick, MatchSetupChoice.Default, 5));
                Assert.IsTrue(HumanControlGuard.IdleAutopilotEnabled);
            }
            finally
            {
                PlayModes.ResetForTests();
                HumanControlGuard.IdleAutopilotEnabled = before;
            }
        }

        [Test]
        public void LeavingASandboxMatchIsNoLossAndIsNotOfferedBack()
        {
            Assert.IsTrue(MetaRecorder.IsPractice(MatchMode.Sandbox));
            MatchSetupChoice c = Choice();
            PlayModes.OnMatchPrepared(c);
            PlayModes.NoteAbandoned(c, 7);
            Assert.IsFalse(PlayModes.HasAbandoned);
        }

        [Test]
        public void PanelRowsStayInOrderHaveOneIdEachAndEveryButtonHasWords()
        {
            DemoPanelRows.Build();
            var context = new DemoPanelContext { World = World.CreateWorld(MatchRequest.From(Choice(), 7).ToWorldOptions(GameConfig.CreateDefault())) };
            IReadOnlyList<DemoPanelRow> rows = DemoPanelRows.All;
            Assert.AreEqual(rows.Count, rows.Select(r => r.Id).Distinct().Count());
            for (int i = 1; i < rows.Count; i++) Assert.LessOrEqual(rows[i - 1].Order, rows[i].Order);
            foreach (DemoPanelRow r in rows)
                foreach (DemoPanelButton b in r.Buttons)
                    Assert.IsNotEmpty(b.Label(context), r.Id);

            int n = rows.Count;
            DemoPanelRows.Add(new DemoPanelRow { Id = "kaiju.hatch", Section = "TEST", Order = 1 });
            Assert.AreEqual(n, DemoPanelRows.All.Count, "the same id replaces the row");
            Assert.AreEqual("TEST", DemoPanelRows.All[0].Section);
            DemoPanelRows.Build();
        }

        [Test]
        public void TheHatchButtonQueuesACommandAndRestsAfterTheHatch()
        {
            DemoPanelRows.Build();
            World w = World.CreateWorld(MatchRequest.From(Choice(), 7).ToWorldOptions(GameConfig.CreateDefault()));
            var context = new DemoPanelContext { World = w };
            DemoPanelButton hatch = DemoPanelRows.All.Single(r => r.Id == "kaiju.hatch").Buttons[0];
            Assert.IsTrue(hatch.Enabled(context));
            hatch.Press(context);
            Assert.AreEqual(1, w.Demo.QueueCount);
            Assert.IsFalse(w.Match.Hatched, "a row never edits the world");
            SimStep.Step(w);
            Assert.IsTrue(w.Match.Hatched);
            Assert.IsFalse(hatch.Enabled(context));
        }

        [Test]
        public void AClosedPanelLeavesTheMouseToTheFight()
        {
            InputFrame f = SimInput.EmptyInput();
            f.Attack = f.Ability = true;
            DemoPanel.KeepMouseOffTheFight(f);
            Assert.IsTrue(f.Attack && f.Ability);
        }
    }
}
