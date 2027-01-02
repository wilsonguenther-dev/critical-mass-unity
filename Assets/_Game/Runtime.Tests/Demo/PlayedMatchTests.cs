using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Runtime.View.Moments;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>What the first match that was really played showed: a name over the clock, a leftover that took the goal line away,
    /// two truths about the kaiju in one picture, and a last page that forgot what the player had done.</summary>
    public sealed class PlayedMatchTests
    {
        GameObject _root;

        [SetUp]
        public void SetUp()
        {
            DemoHud.Override = true;
            DemoBuild.On = true;
            DemoMessages.Clear();
            _root = new GameObject("Root", typeof(RectTransform));
        }

        [TearDown]
        public void TearDown()
        {
            DemoMessages.Clear();
            DemoHud.Override = null;
            DemoBuild.On = false;
            MenuLook.WoodMenus = false;
            Object.DestroyImmediate(_root);
        }

        static World NewWorld()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            return World.CreateWorld(new WorldOptions { Config = cfg, Seed = 7, TeamSize = 2 });
        }

        // ---- 1: no name over the score, the clock or a box

        [Test]
        public void TheYoungKaijusNameNeverLiesOverABox()
        {
            // a canvas in the world without a camera: one unit is one pixel, whatever the screen of this run is
            var page = new GameObject("Page", typeof(RectTransform), typeof(Canvas));
            page.transform.SetParent(_root.transform, false);
            page.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var box = new GameObject("Score", typeof(RectTransform)).GetComponent<RectTransform>();
            box.SetParent(page.transform, false);
            box.sizeDelta = new Vector2(400f, 100f);
            box.position = new Vector3(960f, 1030f, 0f);   // 760..1160 wide, 980..1080 high
            HudKeepOut.Clear();
            try
            {
                HudKeepOut.Add(box);
                Assert.IsTrue(HudKeepOut.ScreenRect(0, out Rect at));
                Assert.AreEqual(760f, at.xMin, 0.1f);
                Assert.AreEqual(980f, at.yMin, 0.1f);
                var under = new Vector2(960f, 940f);
                Assert.IsFalse(HudKeepOut.Contains(under, 0f), "its head is clear of the box");
                Assert.IsFalse(JuvenileHud.NameFits(under, 0f, 1f), "its name is not");
                Assert.IsFalse(JuvenileHud.NameFits(new Vector2(700f, 1000f), 0f, 1f), "nor from the side: the name is wide");
                Assert.IsFalse(JuvenileHud.NameFits(new Vector2(960f, 880f), 50f, 1f), "nor when the hill's mark has pushed it up");
                Assert.IsTrue(JuvenileHud.NameFits(new Vector2(960f, 900f), 0f, 1f), "below it there is room");
                Assert.IsTrue(JuvenileHud.NameFits(new Vector2(600f, 1000f), 0f, 1f), "and beside it");
                box.gameObject.SetActive(false);
                Assert.IsTrue(JuvenileHud.NameFits(under, 0f, 1f), "a box that is not there hides nothing");
            }
            finally { HudKeepOut.Clear(); }
        }

        // ---- 2: a leftover is told once

        [Test]
        public void ALeftoverIsToldBrieflyAndThenTheGoalIsBack()
        {
            World w = NewWorld();
            w.Match.Time = 320;
            var go = new GameObject("View");
            go.transform.SetParent(_root.transform, false);
            DemoHudView v = go.AddComponent<DemoHudView>();
            v.Build(_root.transform);
            var s = new HudState { ClockRemaining = 160, Hill = HillState.Azure, HasPlayer = true, Alive = true, Team = TeamId.Azure, Cls = ClassId.Warrior,
                Hp = 90, MaxHp = 100, Kaiju = KaijuState.Crimson, Hatched = true, OffHill = true };
            v.Apply(w, s, false, false, 0.1f);
            DemoMessages.Clear();   // the clock of the messages stands still here
            v.Apply(w, s, false, false, 0.1f);
            string goal = v.LineWords;
            Assert.IsNotEmpty(goal);
            Assert.AreNotEqual(DemoGuide.NoUse, goal);

            float Told()
            {
                float t = 0f;
                for (int i = 0; i < 120; i++)
                {
                    v.Apply(w, s, false, false, 0.1f);
                    if (v.LineWords == DemoGuide.NoUse) t += 0.1f;
                }
                return t;
            }

            s.Carry = CarryKind.Biomass;
            s.CarryAmount = 1;
            v.Apply(w, s, false, false, 0.1f);
            Assert.AreEqual(DemoGuide.NoUse, v.LineWords, "he is told at once");
            float told = Told();
            Assert.Greater(told, 2f, "long enough to read");
            Assert.Less(told, 4f, "not for the twelve seconds he carries it");
            Assert.AreEqual(goal, v.LineWords, "the goal is back while he still holds it");
            s.CarryAmount = 0;
            v.Apply(w, s, false, false, 0.1f);
            s.CarryAmount = 2;
            v.Apply(w, s, false, false, 0.1f);
            Assert.AreEqual(DemoGuide.NoUse, v.LineWords, "a new load is told again");
        }

        // ---- 3: one truth

        [Test]
        public void AnEggsLeadIsNeverSaidAsTheKaijuChangingSides()
        {
            World w = NewWorld();
            var t = new MomentTriggers();
            t.Observe(w);
            w.Match.Time = w.Config.HatchSeconds - 20;
            w.Match.Allegiance.Azure = 30;
            t.Observe(w);
            w.Match.Allegiance.Crimson = 60;
            t.Observe(w);
            MomentRequest egg = Turn(t);
            Assert.AreEqual(KaijuState.Crimson, egg.Kaiju);
            Assert.IsNull(DemoHudWords.Moment(egg, KaijuState.Egg, false), "it has no side yet");

            w.Match.Hatched = true;   // it waited behind other news until after the hatch
            w.Kaiju.State = KaijuState.Crimson;
            Assert.IsNull(DemoHudWords.Moment(egg, KaijuState.Crimson, true), "it chose Crimson and has fought for Crimson ever since");

            World.PushEvent(w, SimEventType.Hatch, -1, -1, 0, 0, 2);
            t.Observe(w);
            w.Kaiju.State = KaijuState.Azure;
            t.Observe(w);
            MomentRequest real = Turn(t);
            Assert.AreEqual("The kaiju changed teams", DemoHudWords.Moment(real, KaijuState.Azure, true), "a real change is news");
            Assert.IsNull(DemoHudWords.Moment(real, KaijuState.Crimson, true), "and no news once it is not true any more");
        }

        static MomentRequest Turn(MomentTriggers t)
        {
            for (int i = 0; i < t.Count; i++) if (t.Get(i).Id == MomentId.AllegianceTurns) return t.Get(i);
            Assert.Fail("no change was seen");
            return default;
        }

        // ---- 4: the last page names what he did

        [Test]
        public void KnockOutsInOneGoAreCounted()
        {
            World w = NewWorld();
            MatchStats s = MatchStats.Begin(w);
            void Out(double at, int by)
            {
                w.Match.Time = at;
                World.PushEvent(w, SimEventType.Death, 2, by, 0, 0, 30);
                s.Consume(w);
            }
            Out(100, 0);
            Out(110, 0);
            Assert.AreEqual(1, s.Actors[0].BestMulti, "ten seconds apart");
            Out(113, 0);
            Assert.AreEqual(2, s.Actors[0].BestMulti);
            Out(130, 0);
            Out(131, -1);
            Assert.AreEqual(2, s.Actors[0].BestMulti, "the best one stays");
        }

        [Test]
        public void HisBestMomentComesFirstAndTheNumbersUnderIt()
        {
            var me = new ActorStats { Cls = ClassId.Warrior, Kills = 14, Biomass = 6, HillSeconds = 117, BestMulti = 2 };
            Assert.AreEqual("Double knock-out!", ResultsWords.BestLine(me));
            Assert.AreEqual("14 knock-outs, 6 biomass fed, 117 seconds on the hill", ResultsWords.TallyLine(me));
            me.BestMulti = 1;
            Assert.AreEqual("You held the hill for 117 seconds.", ResultsWords.BestLine(me));
            Assert.AreEqual("14 knock-outs, 6 biomass fed", ResultsWords.TallyLine(me), "nothing is said twice");
            var builder = new ActorStats { Cls = ClassId.Builder, StructuresBuilt = 3, Kills = 1, BestMulti = 3, HillSeconds = 1 };
            Assert.AreEqual("Triple knock-out! You built 3 things.", ResultsWords.BestLine(builder));
            Assert.AreEqual("1 knock-out, 1 second on the hill", ResultsWords.TallyLine(builder));
            var farmer = new ActorStats { Cls = ClassId.Farmer, Biomass = 9, Kills = 2 };
            Assert.AreEqual("You fed the egg 9 biomass.", ResultsWords.BestLine(farmer));
            Assert.AreEqual("2 knock-outs", ResultsWords.TallyLine(farmer));
            Assert.IsNull(ResultsWords.TallyLine(new ActorStats { Cls = ClassId.Warrior }), "no row of zeros");
            Assert.IsNull(ResultsWords.TallyLine(null));
        }

        [Test]
        public void ThePageShowsBothRowsInsideHisPanel([Values] bool wood)
        {
            MenuLook.WoodMenus = wood;
            var page = new ResultsBoard((RectTransform)_root.transform);
            var me = new ActorStats { Cls = ClassId.Healer, HealingDone = 1240, Kills = 14, Biomass = 120, HillSeconds = 217, BestMulti = 3 };
            void Bind(ActorStats a) => page.Bind(MatchResult.Azure, 329, 101, KaijuState.Crimson, a.Cls, TeamId.Azure, a.HillSeconds, ResultsWords.BestLine(a), false, ResultsWords.TallyLine(a));
            Bind(me);
            Assert.IsTrue(page.YouTally.gameObject.activeSelf);
            Assert.AreEqual("Triple knock-out! You healed 1240 health.", page.YouLine.text);
            Assert.AreEqual("14 knock-outs, 120 biomass fed, 217 seconds on the hill", page.YouTally.text);
            foreach (Text t in new[] { page.YouLine, page.YouTally })
                Assert.LessOrEqual(ContainedText.NaturalWidth(t), t.rectTransform.sizeDelta.x + 0.5f, t.name + " is not made smaller to fit");
            Assert.Less(page.YouTally.rectTransform.anchoredPosition.y, page.YouLine.rectTransform.anchoredPosition.y, "his best moment is on top");
            float high = page.YouLine.rectTransform.anchoredPosition.y;
            Bind(new ActorStats { Cls = ClassId.Warrior });
            Assert.IsFalse(page.YouTally.gameObject.activeSelf);
            Assert.Less(page.YouLine.rectTransform.anchoredPosition.y, high, "one row alone stands where it always stood");
        }
    }
}
