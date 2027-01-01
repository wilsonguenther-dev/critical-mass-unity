using System;
using System.Linq;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>
    /// A newcomer stood on the healing spot of his base for a whole match and believed it was the hill. Here is one who knows nothing of the map: he starts where
    /// the match starts him, reads for as long as the first line stands, and then walks where the arrow points, with four keys or with a stick. He has to be on the
    /// hill within 25 seconds, as every class. The arrow is HillWay, the very one on the screen; the words are held by Runtime.Tests/Demo/FindTheHillWordsTests.
    /// </summary>
    public sealed class FindTheHillTests
    {
        const int Hz = 30;
        /// <summary>He reads the first line to its end before he takes a step (DemoHudWords.WinsSeconds), and looks at the arrow so often.</summary>
        const double Reads = 4.5;
        const int LooksEvery = 8;

        enum Hands { Keys, Stick }

        static World Demo(int seed, ClassId cls) => DemoKit.Sandbox(seed, cls, cfg => cfg.Depth.Demo.Bots.Play(BotMix.Balanced));

        /// <summary>The seconds until he stands in the ring, or -1. turned = an arrow that points so far to the side, in degrees.</summary>
        static double Walks(World w, Hands hands, double seconds, double turned = 0)
        {
            var way = new HillWay();
            InputFrame keys = DemoKit.Still();
            double done = -1;
            DemoKit.Run(w, (int)(seconds * Hz), keys, _ =>
            {
                if (done >= 0) return;
                if (HillLead.OnIt(w, 0)) { done = w.Match.Time; keys.MoveX = keys.MoveZ = 0; return; }
                if (w.Match.Time < Reads || w.Tick % LooksEvery != 0) return;
                if (!way.Look(w, w.X[0], w.Z[0], out double x, out double z, out double _)) return;
                double a = Math.Atan2(z - w.Z[0], x - w.X[0]) + turned * Math.PI / 180, step = hands == Hands.Keys ? Math.PI / 4 : Math.PI / 16;
                a = Math.Round(a / step) * step;
                keys.MoveX = Math.Cos(a);
                keys.MoveZ = Math.Sin(a);
                keys.AimX = w.X[0] + keys.MoveX * 5;
                keys.AimZ = w.Z[0] + keys.MoveZ * 5;
            });
            return done;
        }

        [Test]
        public void WhoOnlyFollowsTheArrowIsOnTheHillWithin25Seconds([Values(1, 2, 3, 4, 5, 6, 7, 8)] int seed)
        {
            foreach (ClassId c in ClassIds.All)
                foreach (Hands h in new[] { Hands.Keys, Hands.Stick })
                {
                    World w = Demo(seed, c);
                    Assert.IsTrue(HillLead.OnPad(w, 0), c + " starts on the healing spot");
                    double t = Walks(w, h, 30);
                    Console.WriteLine($"[finds the hill] {c} seed {seed} {h}: {(t < 0 ? "NEVER" : t.ToString("F1") + " s")}");
                    Assert.IsTrue(t >= 0 && t <= 25, $"{c}, seed {seed}, {h}: {t:F1} s");
                }
        }

        /// <summary>The test above has to be able to fail: it is the arrow that brings him there, not the map and not his friends. One that points to the
        /// side, or back, brings nobody there, and who stays on the pad stays there.</summary>
        [Test]
        public void AWrongArrowBringsNobodyThere([Values(90, 180, 270)] int turned)
        {
            foreach (int seed in new[] { 1, 2, 3 })
                Assert.AreEqual(-1, Walks(Demo(seed, ClassId.Warrior), Hands.Keys, 30, turned), "seed " + seed);
        }

        [Test]
        public void TheMetresGoDownOnTheWayAndAreNothingInTheRing()
        {
            World w = Demo(1, ClassId.Warrior);
            var way = new HillWay();
            double x = w.X[0], z = w.Z[0], last = double.PositiveInfinity;
            Assert.IsTrue(way.Look(w, x, z, out _, out _, out double first));
            Assert.Greater(first, 30);
            for (int i = 0; i < 400; i++)
            {
                way.Look(w, x, z, out _, out _, out double m);
                Assert.LessOrEqual(m, last + 1e-6);
                last = m;
                if (!way.Walk(w, ref x, ref z, 0.5)) break;
            }
            Assert.LessOrEqual(last, 1);
            Assert.LessOrEqual(Math.Sqrt((x - w.Map.Hill.X) * (x - w.Map.Hill.X) + (z - w.Map.Hill.Z) * (z - w.Map.Hill.Z)), w.Config.Hill.Radius + 1);
        }

        [Test]
        public void WhoStandsAboutIsLedAgainAndWhoHasBeenThereIsLeftAlone()
        {
            World w = Demo(1, ClassId.Warrior);
            var way = new HillWay();
            var lead = new HillLead();
            void Look() { way.Look(w, w.X[0], w.Z[0], out _, out _, out double m); lead.Tick(w, 0, m); }
            Look();
            Assert.IsTrue(lead.Shows, "he has never been there");
            Assert.IsFalse(lead.Still);
            w.Match.Time += HillLead.Patience;
            Look();
            Assert.IsTrue(lead.Still && lead.Lost);
            double px = w.X[0], pz = w.Z[0];
            w.X[0] = w.Map.Hill.X;
            w.Z[0] = w.Map.Hill.Z;
            Look();
            Assert.IsTrue(lead.Been);
            Assert.IsFalse(lead.Shows || lead.Still || lead.Lost);
            w.Match.Time += 100;   // he stays there
            Look();
            Assert.IsFalse(lead.Shows);
            w.X[0] = px;
            w.Z[0] = pz;
            Look();
            Assert.IsFalse(lead.Shows, "he knows the way");
            w.Match.Time += HillLead.Patience - 1;
            Look();
            Assert.IsFalse(lead.Shows);
            w.Match.Time += 1.1;
            Look();
            Assert.IsTrue(lead.Shows && lead.Still, "ten seconds and no step nearer");
        }

        [Test]
        public void WithoutAWayOrAHillNothingBreaks()
        {
            World w = Demo(1, ClassId.Warrior);
            var way = new HillWay();
            Assert.IsTrue(way.Look(w, -5, -5, out double x, out double z, out double m), "off the map: straight at it");
            Assert.AreEqual(w.Map.Hill.X, x);
            Assert.AreEqual(w.Map.Hill.Z, z);
            Assert.Greater(m, 0);
            w.Config.Hill.Radius = 0;
            Assert.IsFalse(way.Look(w, 5, 5, out _, out _, out _));
        }
    }
}
