using System;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>Who obeys "Jump now" like a person is in the air when the kaiju's stomp lands. Played with the match's own stomp and jump.</summary>
    [TestFixture]
    public class StompCueTests
    {
        /// <summary>A stomp of the other side's kaiju begins at x, z; only the player is left to hit.</summary>
        static World Stomp(ClassId cls, double x, double z, double px, double pz)
        {
            World w = DemoKit.Sandbox(7, cls);
            for (int i = 1; i < w.ActorCount; i++) w.Actors[i].Alive = false;
            for (int i = 1; i < w.ActorCount; i++) w.Actors[i].RespawnIn = 1000;
            w.Match.Hatched = true;
            w.Match.Time = w.Config.HatchSeconds + 30;
            Kaiju k = w.Kaiju;
            k.State = w.Actors[0].Team == TeamId.Azure ? KaijuState.Crimson : KaijuState.Azure;
            k.Hp = k.MaxHp;
            k.KoIn = 0;
            k.MeleeWindupIn = 0;
            k.X = k.TelegraphX = JsMath.F32(x);
            k.Z = k.TelegraphZ = JsMath.F32(z);
            k.TelegraphIn = w.Dur.SlamTelegraph / w.Config.SimHz;
            w.X[0] = w.PrevX[0] = JsMath.F32(px);
            w.Z[0] = w.PrevZ[0] = JsMath.F32(pz);
            w.Actors[0].Hp = w.Actors[0].MaxHp;
            return w;
        }

        /// <summary>Plays to the blow. delay: he presses so many real seconds after the words; negative = never. Returns the health he lost; said: the seconds before the blow when the words came.</summary>
        static double Play(World w, double ux, double uz, double delay, out double said, out bool ready)
        {
            var cue = new StompCue();
            InputFrame f = DemoKit.Still(), scratch = SimInput.EmptyInput();
            double rate = w.Config.SimHz * w.Dur.Pace, hp = w.Actors[0].Hp;
            int press = int.MaxValue;
            said = -1;
            ready = false;
            for (int t = 0; StompCue.TicksToBlow(w) > 0; t++)
            {
                int blow = StompCue.TicksToBlow(w);
                StompCall c = cue.Step(w, 0);
                if (said < 0 && c == StompCall.GetReady) ready = true;
                if (said < 0 && c == StompCall.JumpNow)
                {
                    said = blow / rate;
                    if (delay >= 0) press = t + (int)Math.Ceiling(delay * rate);
                }
                f.MoveX = ux;
                f.MoveZ = uz;
                f.Jump = t == press;
                MatchTick.Advance(w, f, scratch);
                Assert.AreEqual(blow - 1, StompCue.TicksToBlow(w), "the ticks to the blow are counted right");
                Assert.Less(t, 200);
            }
            return hp - w.Actors[0].Hp;
        }

        static World OnTheHill(ClassId cls, int place, out double ux, out double uz)
        {
            World m = DemoKit.Sandbox(7, cls);
            double hx = m.Map.Hill.X, hz = m.Map.Hill.Z, a = place * Math.PI / 4;
            int run = place % 9 - 1;   // he stands, or runs one of eight ways
            ux = run < 0 ? 0 : Math.Cos(run * Math.PI / 4);
            uz = run < 0 ? 0 : Math.Sin(run * Math.PI / 4);
            return Stomp(cls, hx, hz, hx + 2.6 * Math.Cos(a), hz + 2.6 * Math.Sin(a));
        }

        [Test]
        public void WhoObeysLikeAPersonIsInTheAirWhenItLands([Values(0.15, 0.25, 0.4)] double delay, [Values] ClassId cls)
        {
            int told = 0, hitWithout = 0;
            for (int place = 0; place < 72; place++)
            {
                World w = OnTheHill(cls, place, out double ux, out double uz);
                double lost = Play(w, ux, uz, delay, out double said, out bool ready);
                if (said < 0) continue;
                told++;
                Assert.AreEqual(0, lost, 1e-9, "place " + place + ": the words came " + said + " s before the blow, he pressed " + delay + " s later");
                Assert.IsTrue(ready, "first he is told to get ready");
                if (Play(OnTheHill(cls, place, out ux, out uz), ux, uz, -1, out _, out _) > 0) hitWithout++;
            }
            Assert.Greater(told, 60, "the words come nearly everywhere");
            Assert.Greater(hitWithout, 20, "and without the jump it hits");
        }

        /// <summary>What the player did: he jumped when the stomp began, and was down again when it landed.</summary>
        [Test]
        public void AtTheStartOfTheStompItSaysGetReadyBecauseAJumpIsTooShort()
        {
            World w = OnTheHill(ClassId.Warrior, 0, out _, out _);
            Assert.Greater(w.Dur.SlamTelegraph, Jump.AirTicks(w.Config) + w.Config.SimHz * w.Dur.Pace * StompCue.Slow);
            Assert.AreEqual(StompCall.GetReady, new StompCue().Step(w, 0));
            InputFrame f = DemoKit.Still();
            f.Jump = true;
            double hp = w.Actors[0].Hp;
            for (int t = 0; StompCue.TicksToBlow(w) > 0; t++) { MatchTick.Advance(w, f, SimInput.EmptyInput()); f.Jump = false; }
            Assert.Less(w.Actors[0].Hp, hp);
        }

        [Test]
        public void TheMomentComesFromTheJumpTheStompAndThePace()
        {
            foreach (double rate in new[] { 22.5, 30.0, 60.0 })
                foreach (int air in new[] { 6, 12, 18, 40 })
                {
                    int first = -1, last = -1;
                    for (int blow = 200; blow > 0; blow--) if (StompCue.InTime(blow, air, rate)) { if (first < 0) first = blow; last = blow; }
                    Assert.Greater(first, 0, "there is always a moment");
                    for (int pressed = 1 + (int)Math.Ceiling(0.15 * rate); pressed <= 1 + 0.4 * rate; pressed++)
                        if (air - 1 > 0.3 * rate + 2) Assert.IsTrue(pressed <= last && first <= pressed + air - 2, "rate " + rate + ", air " + air + ", pressed " + pressed + " of " + first + " to " + last);
                }
            Assert.IsFalse(StompCue.InTime(5, 18, 30), "too late for a person: then the words do not come any more");
        }

        [Test]
        public void WhoIsInTheAirAtTheBlowIsToldNothingMore()
        {
            World w = OnTheHill(ClassId.Warrior, 0, out _, out _);
            var cue = new StompCue();
            InputFrame f = DemoKit.Still();
            while (cue.Step(w, 0) != StompCall.JumpNow) MatchTick.Advance(w, f, SimInput.EmptyInput());
            for (int t = 0; t < 0.25 * w.Config.SimHz * w.Dur.Pace; t++) { MatchTick.Advance(w, f, SimInput.EmptyInput()); Assert.AreEqual(StompCall.JumpNow, cue.Step(w, 0), "it stays while he reads it"); }
            f.Jump = true;
            MatchTick.Advance(w, f, SimInput.EmptyInput());
            Assert.AreEqual(StompCall.None, cue.Step(w, 0));
        }
    }
}
