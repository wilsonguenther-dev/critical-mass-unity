using System.Collections.Generic;
using CriticalMass.Net;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>The rule behind -quickPicks (DemoConfig.QuickPicks): picking in one go gets faster. Off in every match until the owners say yes.</summary>
    public sealed class FarmerRoundTests
    {
        static World Match(bool on, ClassId cls = ClassId.Farmer, int seed = 77) => DemoKit.Sandbox(seed, cls, c =>
        {
            c.Depth.Demo.Bots.Play(BotMix.Balanced);
            c.Depth.Demo.QuickPicks.On = on;
        });

        /// <summary>To the hatch, tick by tick, with many picks on the way: with the switch off the rule's numbers change nothing.</summary>
        [Test]
        public void OffIsTheOldMatchBitForBit()
        {
            Assert.IsFalse(new DemoConfig().QuickPicks.On);
            World a = Match(false), b = DemoKit.Sandbox(77, ClassId.Farmer, c =>
            {
                c.Depth.Demo.Bots.Play(BotMix.Balanced);
                c.Depth.Demo.QuickPicks.Faster = 0.1;
                c.Depth.Demo.QuickPicks.Least = 0.01;
            });
            Assert.IsNull(a.Demo.Picks);
            Assert.AreEqual(ConfigHash.Of(a.Config), ConfigHash.Of(b.Config), "off: its numbers are in no fingerprint");
            Assert.AreNotEqual(ConfigHash.Of(a.Config), ConfigHash.Of(Match(true).Config), "on: both sides of a room must have it");
            for (int s = 0; s < 242; s++)
            {
                DemoKit.Run(a, 30);
                DemoKit.Run(b, 30);
                Assert.AreEqual(StateHash.Of(a), StateHash.Of(b), "second " + s);
            }
            Assert.Greater(a.Match.Allegiance.Azure + a.Match.Allegiance.Crimson, 100, "there was picking in it");
            Assert.AreEqual(1.25, DemoHooks.PickSeconds(a, 0, 1.25));
        }

        /// <summary>He stands at the bulb nearest to his base and everybody else is out of it.</summary>
        static World AtTheBulb(bool on, ClassId cls)
        {
            World w = Match(on, cls);
            int best = -1;
            double far = double.PositiveInfinity;
            for (int i = 0; i < w.Nodes.Length; i++)
            {
                if (w.Nodes[i].Kind != NodeKind.Biomass) continue;
                double dx = w.Nodes[i].X - w.X[0], dz = w.Nodes[i].Z - w.Z[0], d = dx * dx + dz * dz;
                if (d < far) { far = d; best = i; }
            }
            w.X[0] = w.PrevX[0] = w.Nodes[best].X - 1;
            w.Z[0] = w.PrevZ[0] = w.Nodes[best].Z;
            for (int i = 1; i < w.ActorCount; i++) { w.Actors[i].Alive = false; w.Actors[i].RespawnIn = 1000; }
            return w;
        }

        static InputFrame Hold()
        {
            InputFrame f = DemoKit.Still();
            f.Interact = true;
            return f;
        }

        /// <summary>Ticks until he has n more.</summary>
        static int Ticks(World w, int n, InputFrame f)
        {
            int to = w.Actors[0].CarryAmount + n, t = 0;
            while (w.Actors[0].CarryAmount < to && t < 30 * 40) { DemoKit.Run(w, 1, f); t++; }
            Assert.AreEqual(to, w.Actors[0].CarryAmount, "he picks");
            return t;
        }

        /// <summary>A Farmer's ten in about five and a half seconds instead of ten, and every other class the same share of its own time.</summary>
        [Test]
        public void TenInOneGoTakeLittleMoreThanHalfTheTimeForEveryClass([Values] ClassId cls)
        {
            double one = AtTheBulb(false, cls).Config.Class(cls).GatherSeconds;
            double before = Ticks(AtTheBulb(false, cls), 10, Hold()) / 30.0, now = Ticks(AtTheBulb(true, cls), 10, Hold()) / 30.0;
            Assert.AreEqual(10 * one, before, 0.15, "without it");
            Assert.AreEqual(0.55, now / before, 0.03, cls + ": " + now + " s");
            World w = AtTheBulb(true, cls);
            int last = 30 * 40;
            for (int k = 0; k < 14; k++)
            {
                int t = Ticks(w, 1, Hold());
                Assert.LessOrEqual(t, last + 1, "pick " + k + " is no slower than the one before");   // one tick: a pick ends on a whole one
                Assert.GreaterOrEqual(t, (int)(one * w.Config.Depth.Demo.QuickPicks.Least * 30), "and never quicker than the floor");
                last = t;
            }
        }

        /// <summary>A hit, letting go and handing the load in each start from the beginning.</summary>
        [Test]
        public void AHitOrLettingGoStartsFromTheBeginning()
        {
            World w = AtTheBulb(true, ClassId.Farmer);
            int first = Ticks(w, 1, Hold());
            Ticks(w, 5, Hold());
            Assert.Less(Ticks(w, 1, Hold()), first / 2, "in full swing");
            int foe = -1;
            for (int i = 1; i < w.ActorCount && foe < 0; i++) if (w.Actors[i].Team == TeamId.Crimson) foe = i;
            Damage.ApplyDamage(w, 0, 5, foe, w.X[0] + 1, w.Z[0]);
            Assert.AreEqual(0, w.Demo.Picks.Run[0], "hit");
            w.Actors[0].StandUp = 0;
            Ticks(w, 4, Hold());
            Assert.AreEqual(4, w.Demo.Picks.Run[0]);
            DemoKit.Run(w, 1, DemoKit.Still());
            Assert.AreEqual(0, w.Demo.Picks.Run[0], "let go");
            Assert.AreEqual(first, Ticks(w, 1, Hold()), 1);
            w.X[0] = w.Map.Shrine.X;
            w.Z[0] = w.Map.Shrine.Z + w.Config.KaijuFeed.ShrineInteractRange - 0.3;
            DemoKit.Run(w, 30, Hold());
            Assert.AreEqual(0, w.Actors[0].CarryAmount, "the egg has it");
            Assert.AreEqual(0, w.Demo.Picks.Run[0], "handed in");
        }

        /// <summary>The computer fighters of both sides have it just as a person has: their second pick is quicker than their first.</summary>
        [Test]
        public void TheComputerFightersOfBothSidesHaveItToo()
        {
            World w = Match(true);
            var second = new HashSet<TeamId>();
            var had = new int[w.ActorCount];
            var at = new int[w.ActorCount];
            for (int t = 0; t < 30 * 200 && second.Count < 2; t++)
            {
                DemoKit.Run(w, 1);
                for (int i = 0; i < w.ActorCount; i++)
                {
                    int run = w.Demo.Picks.Run[i];
                    if (run == 2 && had[i] == 1)
                    {
                        double took = (w.Tick - at[i]) / 30.0, one = w.Config.Class(w.Actors[i].Cls).GatherSeconds;
                        if (took < one * 0.9) second.Add(w.Actors[i].Team);
                    }
                    if (run != had[i]) at[i] = w.Tick;
                    had[i] = run;
                }
            }
            Assert.AreEqual(2, second.Count);
        }

        [Test]
        public void OnTheSameMatchIsTheSameMatch()
        {
            World a = Match(true), b = Match(true);
            DemoKit.Run(a, 30 * 90);
            DemoKit.Run(b, 30 * 90);
            Assert.AreEqual(StateHash.Of(a), StateHash.Of(b));
            a.Demo.Picks.Run[3]++;
            Assert.AreNotEqual(StateHash.Of(a), StateHash.Of(b), "the count is in the fingerprint");
        }
    }
}
