using System;
using CriticalMass.Runtime.Audio;
using CriticalMass.Runtime.Audio.Sound;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.View.Moments;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>One loud thing at a time: the ranking, and the voice, the banner and the bells that keep to it.</summary>
    public sealed class LoudOrderTests
    {
        const double T = 100;   // any clock but zero

        [SetUp]
        public void Quiet()
        {
            LoudOrder.Clear();
            LoudOrder.Off = false;
            DemoMessages.Clear();
            DemoMessages.Tick((float)T, false);
        }

        [TearDown]
        public void Leave()
        {
            DemoMessages.Clear();
            DemoMessages.Tick(0f, false);
            LoudOrder.Clear();
        }

        /// <summary>Asks the voice every frame from one time to another; the second it speaks, or -1.</summary>
        static double Said(AnnouncerQueue q, double from, double to, out AnnouncerTrigger what)
        {
            for (double t = from; t <= to + 1e-9; t += 0.02)
                if (q.TryNext(t, out AnnouncerLine line)) { what = line.Trigger; return t; }
            what = default;
            return -1;
        }

        [Test]
        public void EveryShoutHasItsRowInTheOrderOfTheRanking()
        {
            Array all = Enum.GetValues(typeof(Shout));
            Assert.AreEqual(all.Length, LoudOrder.Rows.Length);
            foreach (Shout s in all)
            {
                LoudRow r = LoudOrder.Rows[(int)s];
                Assert.AreEqual(s, r.What);
                if (s == Shout.None) continue;
                Assert.IsNotEmpty(r.Loud, s.ToString());
                Assert.IsNotEmpty(r.Still, s + ": where the player finds it when it came second");
                Assert.That(r.Holds, Is.InRange(1f, 3f), s.ToString());
                Assert.That(r.Under, Is.InRange(0f, 1f), s.ToString());
            }
        }

        [Test]
        public void EverythingThatAnnouncesSomethingHasAPlace()
        {
            foreach (AnnouncerTrigger t in Enum.GetValues(typeof(AnnouncerTrigger))) Assert.AreNotEqual(Shout.None, LoudOrder.Of(t), t.ToString());
            foreach (MomentId m in Enum.GetValues(typeof(MomentId)))
                if (m != MomentId.None) Assert.AreNotEqual(Shout.None, LoudOrder.Of(m, false), m.ToString());
            int ranked = 0;
            foreach (CueDef c in SoundTable.Cues) if (LoudOrder.Of(c.Id) != Shout.None) ranked++;
            Assert.AreEqual(11, ranked, "a sound of the ranking was renamed or taken out of the table");
            foreach (string fight in new[] { "hit_confirm", "own_hurt", "blast_near", "heartbeat", "kaiju_windup", "sb_behind_tick" })
            {
                Assert.GreaterOrEqual(SoundTable.IndexOf(fight), 0, fight);
                Assert.AreEqual(Shout.None, LoudOrder.Of(fight), fight + " is the fight itself: it is never made quieter here");
            }
        }

        [Test]
        public void WhatHitsThePlayerIsNeverLateAndNeverQuieter()
        {
            foreach (Shout above in new[] { Shout.Result, Shout.Hatch })
            {
                LoudOrder.Clear();
                LoudOrder.Start(above, T);
                Assert.AreEqual(1f, LoudOrder.Level(Shout.KaijuStrike, T + 0.1));
                Assert.AreEqual(1f, LoudOrder.Level(Shout.MyEnd, T + 0.1));
            }
            Assert.AreNotEqual(Late.Goes, LoudOrder.Rows[(int)Shout.KaijuStrike].Late);
            Assert.AreNotEqual(Late.Goes, LoudOrder.Rows[(int)Shout.MyEnd].Late);
        }

        [Test]
        public void AfterMyKillTheVoiceWaitsItsTurn()
        {
            LoudOrder.Rings(LoudOrder.Of("kill_sting"), T);
            var q = new AnnouncerQueue();
            q.Enqueue(AnnouncerTrigger.HillTaken, T + 0.1);
            double at = Said(q, T + 0.1, T + 3, out AnnouncerTrigger what);
            Assert.AreEqual(AnnouncerTrigger.HillTaken, what);
            Assert.That(at, Is.InRange(T + 1, T + 1.1), "right after the sting, not into it");
        }

        [Test]
        public void TheLastMinuteIsSaidHoweverLoudItIs()
        {
            var q = new AnnouncerQueue();
            q.Enqueue(AnnouncerTrigger.FinalMinute, T);
            q.Enqueue(AnnouncerTrigger.HillTaken, T);
            for (double t = T; t < T + 2.5; t += 0.02)
            {
                LoudOrder.Start(Shout.KaijuStrike, t);   // blow after blow, longer than a line keeps
                Assert.IsFalse(q.TryNext(t, out _));
            }
            double at = Said(q, T + 2.5, T + 6, out AnnouncerTrigger what);
            Assert.AreEqual(AnnouncerTrigger.FinalMinute, what);
            Assert.Less(at, T + 3.6);
            Assert.IsFalse(q.IsPending(AnnouncerTrigger.HillTaken), "who has the hill is on the goal line; old news of it is not said");
        }

        [Test]
        public void ALineJustBeforeTheLastMinuteDoesNotSwallowIt()
        {
            var q = new AnnouncerQueue();
            q.Enqueue(AnnouncerTrigger.HillTaken, T);
            Assert.IsTrue(q.TryNext(T, out _));
            q.Enqueue(AnnouncerTrigger.FinalMinute, T + 0.5);
            double at = Said(q, T + 0.5, T + 8, out AnnouncerTrigger what);
            Assert.AreEqual(AnnouncerTrigger.FinalMinute, what);
            Assert.AreEqual(T + AnnouncerQueue.CooldownSeconds, at, 0.03);
        }

        [Test]
        public void AHillContestedForABlinkIsNotAnnounced()
        {
            var q = new AnnouncerQueue();
            q.Enqueue(AnnouncerTrigger.HillContested, T);
            Assert.AreEqual(-1, Said(q, T, T + 0.5, out _));
            q.NoLongerTrue(AnnouncerTrigger.HillContested);
            Assert.AreEqual(-1, Said(q, T + 0.5, T + 5, out _));
            q.Enqueue(AnnouncerTrigger.HillContested, T + 6);
            double at = Said(q, T + 6, T + 9, out AnnouncerTrigger what);
            Assert.AreEqual(AnnouncerTrigger.HillContested, what);
            Assert.AreEqual(T + 6 + LoudOrder.Rows[(int)Shout.HillContested].Settles, at, 0.03, "this one lasted");
        }

        [Test]
        public void TheBellForAContestedHillStaysUnderTheBellForATurn()
        {
            float contested = LoudOrder.Level(Shout.HillContested, T);
            Assert.Less(contested, LoudOrder.Level(Shout.HillTurn, T));
            Assert.Greater(contested, 0.3f, "it is still heard");
            LoudOrder.Rings(Shout.HillContested, T);
            Assert.AreEqual(Shout.None, LoudOrder.Holding(T), "and it keeps nothing else waiting");
            LoudOrder.Rings(Shout.HillTurn, T);
            Assert.AreEqual(1f, LoudOrder.Level(Shout.HillTurn, T + 0.05), "bell and voice of one turn belong together");
            Assert.Less(LoudOrder.Level(Shout.HillTurn, T + 0.8), 1f, "turned again at once: softer");
            Assert.AreEqual(1f, LoudOrder.Level(Shout.HillTurn, T + 2));
        }

        [Test]
        public void ABannerWaitsForTheVoiceAndComesThen()
        {
            LoudOrder.Start(Shout.HillTurn, T);
            DemoMessages.Say("Azure takes the lead", Urgency.News, 3f, null, Shout.LeadChange);
            Assert.IsNull(DemoMessages.Text);
            float t = (float)T;
            while (DemoMessages.Text == null && t < T + 4) DemoMessages.Tick(t += 0.05f, false);
            Assert.AreEqual("Azure takes the lead", DemoMessages.Text);
            Assert.AreEqual(T + 1.5, t, 0.15);
            Assert.AreEqual(Shout.LeadChange, LoudOrder.Holding(t), "now it has the moment");
        }

        [Test]
        public void AnAnswerToAButtonNeverWaits()
        {
            LoudOrder.Start(Shout.Hatch, T);
            DemoMessages.Say("Too far", Urgency.Answer, 1.8f);
            Assert.AreEqual("Too far", DemoMessages.Text);
        }

        [Test]
        public void AClockThatStartsAgainHoldsNothing()
        {
            LoudOrder.Start(Shout.Result, T);
            Assert.IsTrue(LoudOrder.Free(Shout.TheirFeat, 1));
            LoudOrder.Start(Shout.Result, T);
            Assert.IsTrue(LoudOrder.Free(Shout.TheirFeat, T + 3.01));
        }
    }
}
