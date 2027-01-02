using System;
using System.Linq;
using System.Reflection;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>A second kaiju walks the map and nobody was told what it is. Once a match he is, when he meets it, never in the way of what is urgent, and it is true.</summary>
    public sealed class YoungNewsTests
    {
        const float Dt = 0.02f;
        const string Other = "the line that was there";

        static World Demo(bool young = true)
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            cfg.Depth.Demo.Juvenile.On = young;
            return World.CreateWorld(new WorldOptions { Config = cfg, Seed = 7, TeamSize = DemoRules.TeamSize(cfg), HumanTeam = TeamId.Azure, HumanClass = ClassId.Warrior });
        }

        static HudState Calm() => new HudState
        {
            HasPlayer = true, Alive = true, Hp = 100, MaxHp = 100, Cls = ClassId.Warrior, Team = TeamId.Azure, Hill = HillState.Neutral, Kaiju = KaijuState.Egg, UntilHatch = 200, KaijuBlocksHill = -1, ClockRemaining = 440,
        };

        [Test]
        public void HeIsToldOnceInAMatchWhenHeMeetsItAndNoMoreAfterThree()
        {
            World w = Demo();
            HudState s = Calm();
            var f = new YoungNews();
            string Now(bool met) { w.Tick++; return f.Step(w, s, Other, true, met, Dt); }
            int Read()
            {
                int n = 0;
                for (int i = 0; i < 1000; i++) if (Now(true) == YoungNews.Line) n++;
                return n;
            }
            for (int i = 0; i < 100; i++) Assert.AreEqual(Other, Now(false), "it is far off, or not on his screen");
            Assert.AreEqual(YoungNews.ReadFor, Read() * Dt, 0.1f, "once, and long enough to read");
            w.Tick += 1000;
            Assert.AreEqual(Other, Now(true), "a gap is no new match");
            for (int match = 2; match <= YoungNews.Enough; match++)
            {
                w.Tick = 0;
                Assert.AreEqual(YoungNews.ReadFor, Read() * Dt, 0.1f, "match " + match);
            }
            w.Tick = 0;
            Assert.AreEqual(0, Read(), "he knows it");
            f.Forget();
            Assert.Greater(Read(), 0, "the next player does not");
        }

        [Test]
        public void OnceBegunItIsReadToItsEndWhereverHeLooks()
        {
            World w = Demo();
            HudState s = Calm();
            var f = new YoungNews();
            int n = 0;
            for (int i = 0; i < 1000; i++) { w.Tick++; if (f.Step(w, s, Other, true, i == 0, Dt) == YoungNews.Line) n++; }
            Assert.AreEqual(YoungNews.ReadFor, n * Dt, 0.1f);
        }

        [Test]
        public void WhatIsMoreUrgentComesFirstAndTheLineWaits()
        {
            void Waits(string why, Action<HudState> change)
            {
                World w = Demo();
                HudState s = Calm();
                change(s);
                var f = new YoungNews();
                for (int i = 0; i < 500; i++) { w.Tick++; Assert.AreEqual(Other, f.Step(w, s, Other, true, true, Dt), why); }
                w.Tick++;
                Assert.AreEqual(YoungNews.Line, f.Step(w, Calm(), Other, true, true, Dt), why + ": then it comes");
            }
            Waits("an enemy is at him", s => s.InAFight = true);
            Waits("he is knocked out", s => s.Alive = false);
            Waits("what wins comes first", s => s.Wins = true);
            Waits("a kaiju is after him", s => s.KaijuNear = true);
            Waits("the wild one is on the hill", s => s.WildOnHill = true);
            Waits("a kaiju stops the points", s => s.KaijuBlocksHill = 0);
            Waits("the hill opens", s => s.HillOpensIn = 5);
            Waits("the egg opens", s => s.UntilHatch = YoungNews.Countdown - 1);
            Waits("the match ends", s => s.ClockRemaining = YoungNews.Countdown - 1);
            Waits("he feeds the egg", s => { s.AtEgg = true; s.CarryAmount = 2; });

            World taken = Demo();
            for (int i = 0; i < 100; i++) { taken.Tick++; Assert.AreEqual(Other, new YoungNews().Step(taken, Calm(), Other, false, true, Dt), "another sentence has the line"); }
        }

        [Test]
        public void CutOffAtOnceItComesAgainAndOnceReadItDoesNot([Values(0.5f, 3f)] float read)
        {
            World w = Demo();
            HudState s = Calm();
            var f = new YoungNews();
            string Now() { w.Tick++; return f.Step(w, s, Other, true, true, Dt); }
            for (float t = 0f; t < read; t += Dt) Assert.AreEqual(YoungNews.Line, Now());
            s.InAFight = true;
            Assert.AreEqual(Other, Now(), "the fight has the line at once");
            s.InAFight = false;
            Assert.AreEqual(read < YoungNews.Least ? YoungNews.Line : Other, Now());
        }

        [Test]
        public void NearAndOnHisScreen()
        {
            Assert.IsTrue(YoungNews.IsNear(8, 8));
            Assert.IsFalse(YoungNews.IsNear(9, 9));
            Assert.IsTrue(YoungNews.InSight(new Vector3(0.5f, 0.5f, 6f)));
            Assert.IsFalse(YoungNews.InSight(new Vector3(0.5f, 0.5f, -6f)), "behind him");
            Assert.IsFalse(YoungNews.InSight(new Vector3(1.2f, 0.5f, 6f)), "beside the picture");
        }

        [Test]
        public void TheWordsAreShortAndItsName()
        {
            Assert.LessOrEqual(YoungNews.Line.Length, 46);
            StringAssert.Contains(JuvenileHud.Name.ToLowerInvariant(), YoungNews.Line);
            foreach (string no in new[] { "(", ")", "giant", "wild" }) StringAssert.DoesNotContain(no, YoungNews.Line);
            Assert.AreEqual(DemoAsk.None, DemoHudWords.AskOf(YoungNews.Line, ClassId.Warrior), "it sends him nowhere");
        }

        /// <summary>The sentence is true: it has no side to be on, and a fighter who stands in the middle of it for twenty seconds is as he would be without it.</summary>
        [Test]
        public void ItIsOnNobodysSideAndHurtsNobody()
        {
            Assert.IsEmpty(typeof(JuvenileDemoState).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Where(x => x.FieldType == typeof(TeamId) || x.FieldType == typeof(KaijuState)).Select(x => x.Name), "it has a side now: the sentence has to change");
            World with = Demo(), without = Demo(false);
            JuvenileDemoState young = DemoHooks.YoungKaiju(with);
            Assert.IsNotNull(young);
            Assert.IsNull(DemoHooks.YoungKaiju(without));
            InputFrame a = new InputFrame(), b = new InputFrame();
            for (int t = 0; t < 20 * with.Config.SimHz; t++)
            {
                with.X[0] = without.X[0] = young.X;
                with.Z[0] = without.Z[0] = young.Z;
                MatchTick.AdvanceNoHuman(with, a);
                MatchTick.AdvanceNoHuman(without, b);
                for (int i = 0; i < with.ActorCount; i++)
                {
                    Assert.AreEqual(without.Actors[i].Hp, with.Actors[i].Hp, $"fighter {i} at tick {with.Tick}");
                    Assert.AreEqual(without.X[i], with.X[i], $"fighter {i} at tick {with.Tick}");
                    Assert.AreEqual(without.Z[i], with.Z[i], $"fighter {i} at tick {with.Tick}");
                }
            }
        }
    }
}
