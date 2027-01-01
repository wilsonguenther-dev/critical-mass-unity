using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CriticalMass.Net;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Diagnostics;
using CriticalMass.Sim.Tests.Demo;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Diagnostics
{
    /// <summary>The match record and its checks (Sim/Diagnostics) watch a match and never change it; tools/data reads what they write.</summary>
    public sealed class MatchRecordTests
    {
        static List<string[]> Record(World w, int ticks, out ulong hash, bool record = true, Action<World> before = null)
        {
            var sink = new ListLogSink();
            MatchRecord r = record ? new MatchRecord(sink) { Build = "test", Checks = new MatchChecks() } : null;
            r?.Begin(w);
            InputFrame scratch = SimInput.EmptyInput();
            for (int t = 0; t < ticks; t++)
            {
                before?.Invoke(w);
                MatchTick.Advance(w, null, scratch);
                r?.Observe(w);
            }
            r?.Finish();
            hash = StateHash.Of(w);
            return sink.Lines.Select(l => l.Split('\t')).ToList();
        }

        [Test]
        public void TheSameMatchWithAndWithoutTheRecord()
        {
            foreach (int seed in new[] { 7001, 7002 })
            {
                Record(DemoKit.Sandbox(seed), 3000, out ulong with);
                Record(DemoKit.Sandbox(seed), 3000, out ulong without, false);
                Assert.AreEqual(without, with, "seed " + seed);
                Record(DemoKit.Normal(seed), 1500, out with);
                Record(DemoKit.Normal(seed), 1500, out without, false);
                Assert.AreEqual(without, with, "normal rules, seed " + seed);
            }
        }

        [Test]
        public void EveryLineHasItsFields_AndTimeNeverGoesBack()
        {
            List<string[]> lines = Record(DemoKit.Sandbox(7001), 3600, out _);
            var fields = new Dictionary<string, int>
            {
                { "cm-match", 2 }, { "head", 3 }, { "map", 3 }, { "place", 6 }, { "who", 6 }, { "ev", 9 }, { "now", 13 }, { "flag", 9 }, { "over", 6 }, { "end", 6 },
            };
            Assert.AreEqual("cm-match", lines[0][0]);
            Assert.AreEqual(MatchRecord.FormatVersion.ToString(CultureInfo.InvariantCulture), lines[0][1]);
            Assert.AreEqual("end", lines[lines.Count - 1][0]);
            double last = 0;
            foreach (string[] l in lines)
            {
                if (l[0] == "pos") Assert.IsTrue(l.Skip(2).All(f => f.Split(',').Length == 7), string.Join("|", l));
                else Assert.AreEqual(fields[l[0]], l.Length, string.Join("|", l));
                if (l[0] == "cm-match" || l[0] == "head" || l[0] == "map" || l[0] == "place") continue;
                double t = double.Parse(l[1], CultureInfo.InvariantCulture);
                Assert.GreaterOrEqual(t, last);
                last = t;
            }
            Assert.AreEqual(120, last, 0.01);
            int places = lines.Count(l => l[0] == "pos");
            Assert.That(places, Is.InRange(480, 482), "four a second, and the first and the last");
            Assert.AreEqual(10, lines.Count(l => l[0] == "who"), "the empty places of a demo match are not fighters");
        }

        [Test]
        public void EverythingTheMatchTellsIsInTheRecord()
        {
            World w = DemoKit.Sandbox(7001);
            int dead = 0;
            var alive = new bool[w.ActorCount];
            List<string[]> lines = Record(w, 4500, out _, true, x =>
            {
                for (int i = 0; i < x.ActorCount; i++) { if (alive[i] && !x.Actors[i].Alive) dead++; alive[i] = x.Actors[i].Alive; }
            });
            for (int i = 0; i < w.ActorCount; i++) if (alive[i] && !w.Actors[i].Alive) dead++;
            Assert.Greater(dead, 0);
            Assert.AreEqual(dead, lines.Count(l => l[0] == "ev" && l[2] == "Death"));
        }

        [Test]
        public void AFighterHeldInPlaceIsStuck_OnceAndWithItsEnd()
        {
            World w = DemoKit.Sandbox(7001);
            double x = w.X[1], z = w.Z[1];
            List<string[]> lines = Record(w, 300, out _, true, v => { if (v.Tick < 240) { v.X[1] = x; v.Z[1] = z; } });
            string[] flag = lines.Single(l => l[0] == "flag" && l[2] == MatchChecks.Stuck);
            Assert.AreEqual("1", flag[3]);
            Assert.That(double.Parse(flag[1], CultureInfo.InvariantCulture), Is.InRange(5.0, 7.0));
            string[] over = lines.Single(l => l[0] == "over" && l[2] == MatchChecks.Stuck);
            Assert.That(double.Parse(over[5], CultureInfo.InvariantCulture), Is.InRange(5.0, 12.0));
        }

        [Test]
        public void TwoEnemiesWhoOnlyLookAtEachOtherAreAStandOff_AndASwingEndsIt()
        {
            World w = DemoKit.Sandbox(7001);
            var sink = new ListLogSink();
            var r = new MatchRecord(sink) { Checks = new MatchChecks() };
            int enemy = Enumerable.Range(0, w.ActorCount).First(i => w.Actors[i].Team == TeamId.Crimson && !DemoHooks.Benched(w, i));
            r.Begin(w);
            void Ticks(int n)
            {
                for (int t = 0; t < n; t++)
                {
                    w.Tick++;   // no rules run: two bodies and a clock
                    w.X[0] = 54; w.Z[0] = 40; w.X[enemy] = 56; w.Z[enemy] = 40;
                    w.Actors[0].SpawnProtect = w.Actors[enemy].SpawnProtect = 0;
                    r.Observe(w);
                }
            }
            Ticks(50);
            Assert.IsFalse(sink.Lines.Any(l => l.StartsWith("flag\t")), "not yet");
            Ticks(60);
            Assert.AreEqual(1, sink.Lines.Count(l => l.Contains("\t" + MatchChecks.StandOff + "\t")), "raised once");
            World.PushEvent(w, SimEventType.AttackStart, 0, -1, 54, 40, 0);
            Ticks(1);
            Assert.IsTrue(sink.Lines.Any(l => l.StartsWith("over\t") && l.Contains(MatchChecks.StandOff)));
        }

        [Test]
        public void FourTimesASecond()
        {
            Assert.AreEqual(4, Enumerable.Range(1, 30).Count(t => MatchRecord.Due(t, 30)));
            Assert.AreEqual(40, Enumerable.Range(1, 300).Count(t => MatchRecord.Due(t, 30)));
            Assert.AreEqual("a b c", MatchRecord.Clean("a\tb\nc"));
        }
    }
}
