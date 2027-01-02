using System;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.View.Effects;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The blow that is coming at me stands alone: only a swing that will reach me is orange, the others leave the ground free, and
    /// my own gives way only while an orange one is up.</summary>
    public sealed class SwingAtMeTests
    {
        static World Duel(out int me, out int foe)
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            World w = World.CreateWorld(new WorldOptions { Config = cfg, Seed = 7, TeamSize = DemoRules.TeamSize(cfg) });
            me = 0;
            foe = -1;
            for (int i = 0; i < w.ActorCount && foe < 0; i++) if (w.Actors[i].Team != w.Actors[0].Team) foe = i;
            w.X[me] = w.Z[me] = 50;
            SwingAtMe.Shape(w, foe, out float reach, out _);
            w.X[foe] = 50 + reach * 0.8;
            w.Z[foe] = 50;
            Actor a = w.Actors[foe];
            a.Alive = w.Actors[me].Alive = true;
            w.Actors[me].SpawnProtect = 0;   // he stands on the hill, not on his pad where the match put him
            a.SwingPending = true;
            a.SwingTick = w.Tick;
            a.SwingWindup = 9;
            a.SwingFacing = Math.PI;   // at me
            return w;
        }

        [Test]
        public void OnlyABlowThatReachesMeCounts()
        {
            World w = Duel(out int me, out int foe);
            SwingAtMe.SimShape(w, foe, out double range, out double arcDeg);
            double r = w.Config.Class(w.Actors[me].Cls).Radius, reach = range + r, d = w.X[foe] - w.X[me];
            // hunt 3 G1: the sim's arc, widened at his real distance (Combat.WidenedCos)
            double half = Math.Acos(Combat.WidenedCos(arcDeg * 0.5 * Math.PI / 180, r, d));
            Assert.IsTrue(SwingAtMe.Reaches(w, foe, me));
            Assert.IsTrue(SwingAtMe.Any(w, me));
            Assert.IsFalse(SwingAtMe.Reaches(w, me, foe), "I am not swinging");
            w.Actors[foe].SwingFacing = Math.PI + half + 0.02;
            Assert.IsFalse(SwingAtMe.Reaches(w, foe, me), "past me");
            w.Actors[foe].SwingFacing = -Math.PI;
            Assert.IsTrue(SwingAtMe.Reaches(w, foe, me), "a turn round the circle changes nothing");
            w.X[foe] = 50 + reach + 0.05;
            Assert.IsFalse(SwingAtMe.Reaches(w, foe, me), "I stepped out of it");
            w.X[foe] = 50 + reach - 0.05;
            w.Actors[foe].SwingWindup = 0;
            Assert.IsFalse(SwingAtMe.Reaches(w, foe, me), "no wind-up left");
            w.Actors[foe].SwingWindup = 9;
            w.Actors[foe].Team = w.Actors[me].Team;
            Assert.IsFalse(SwingAtMe.Reaches(w, foe, me), "a friend's");
            Assert.IsFalse(SwingAtMe.Reaches(w, foe, -1), "nobody plays here");
        }

        /// <summary>hunt 3 G5: a blow the sim would not let hurt him is not orange.</summary>
        [Test]
        public void ABlowThatCannotHurtHimIsNotOrange()
        {
            World w = Duel(out int me, out int foe);
            Assert.IsTrue(SwingAtMe.Reaches(w, foe, me));
            w.Actors[me].SpawnProtect = 1;
            Assert.IsFalse(SwingAtMe.Reaches(w, foe, me), "safe, just back on his pad: Damage deals nothing");
            w.Actors[me].SpawnProtect = 0;
            Assert.IsTrue(SwingAtMe.Reaches(w, foe, me), "protection over");
        }

        /// <summary>A fighter brought in this very tick cannot be hurt (DemoHooks.JustArrived, Damage.Apply deals 0): no orange either.</summary>
        [Test]
        public void ABlowAtAFighterJustBroughtInIsNotOrange()
        {
            World w = Duel(out int me, out int foe);
            Assert.IsNotNull(w.Demo, "a sandbox match");
            Assert.IsTrue(SwingAtMe.Reaches(w, foe, me));
            w.Demo.Roster.EnterTick[me] = w.Tick;
            Assert.IsTrue(DemoHooks.JustArrived(w, me), "the sim's own question: he has just arrived");
            Assert.IsFalse(SwingAtMe.Reaches(w, foe, me), "just brought in: Damage deals nothing");
            w.Demo.Roster.EnterTick[me] = w.Tick - 2;
            Assert.IsFalse(DemoHooks.JustArrived(w, me), "two ticks on, he can be hurt");
            Assert.IsTrue(SwingAtMe.Reaches(w, foe, me), "protection over");
        }

        /// <summary>hunt 3 G1: the view's answer is the sim's (Combat.ResolveSwing: d <= range + r, and the angle inside the half arc widened
        /// by asin(r / d) at his real distance), for every class's arc, close in, far out, and either side of each edge.</summary>
        [Test]
        public void TheOrangeAnswerIsTheSimsHitTest()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            foreach (ClassId cls in (ClassId[])Enum.GetValues(typeof(ClassId)))
            {
                ClassConfig cc = cfg.Class(cls);
                if (cc == null || cc.AttackRange <= 0) continue;
                double halfRad = cc.AttackArcDeg * 0.5 * Math.PI / 180, r = cc.Radius;
                foreach (double d in new[] { 0.6 * r, r, 2 * r, 0.5 * (cc.AttackRange + r), cc.AttackRange + r - 0.01, cc.AttackRange + r + 0.01 })
                {
                    double edge = Math.Acos(Combat.WidenedCos(halfRad, r, d));
                    foreach (double off in new[] { 0, halfRad, edge - 0.01, edge + 0.01, Math.PI - 0.01 })
                    foreach (bool body in new[] { true, false })
                    {
                        bool sim = d <= cc.AttackRange + r && (d * Math.Cos(off)) / d >= (body ? Combat.WidenedCos(halfRad, r, d) : Math.Cos(halfRad)) - 1e-9;
                        bool view = SwingAtMe.SimArcHolds(cc.AttackRange, halfRad, body, r, d * Math.Cos(off), d * Math.Sin(off), 0);
                        Assert.AreEqual(sim, view, $"{cls} at {d:0.00} u, {off * 180 / Math.PI:0.0} deg off, body {body}");
                    }
                }
                Assert.IsTrue(SwingAtMe.SimArcHolds(cc.AttackRange, halfRad, true, r, 0, 0, 0), "on top of him: hit, as in the sim");
            }
            // the case the hunter found: a Warrior's blow at his shoulder, far outside the drawn wedge, is a hit in the sim
            ClassConfig war = cfg.Class(ClassId.Warrior);
            double at = war.AttackArcDeg * 0.5 + 20;
            Assert.IsTrue(SwingAtMe.SimArcHolds(war.AttackRange, war.AttackArcDeg * 0.5 * Math.PI / 180, true, war.Radius,
                1.2 * Math.Cos(at * Math.PI / 180), 1.2 * Math.Sin(at * Math.PI / 180), 0), "at the shoulder, 1.2 u away");
        }

        /// <summary>demo/swing-at-me-3: wherever the blow takes me, the wedge drawn at me holds my middle, and close in my whole body; at the rim it is the plain wedge.</summary>
        [Test]
        public void TheWedgeAtMeCoversMeWhereverTheBlowDoes()
        {
            World w = Duel(out int me, out int foe);
            foreach (ClassId cls in (ClassId[])Enum.GetValues(typeof(ClassId)))
            {
                ClassConfig cc = w.Config.Class(cls);
                if (cc == null || cc.AttackRange <= 0) continue;
                w.Actors[foe].Cls = cls;
                SwingAtMe.SimShape(w, foe, out double range, out double arcDeg);
                double r = w.Config.Class(w.Actors[me].Cls).Radius, half = arcDeg * 0.5 * Math.PI / 180, rim = range + r;
                float least = (float)(half + Math.Asin(r / rim));
                for (double d = 0.3 * r; d < rim; d += 0.1)
                {
                    double blow = Math.Min(Math.PI, half + (d <= r ? Math.PI * 0.5 : Math.Asin(r / d))), drawn = SwingAtMe.HalfAt(w, foe, me, (float)d, least, (float)rim);
                    Assert.GreaterOrEqual(drawn, blow - 1e-4, $"{cls} at {d:0.0}: as wide as the blow");
                    if (d > r && d <= SwingAtMe.FullTo * rim) Assert.GreaterOrEqual(drawn, Math.Min(Math.PI, blow + Math.Asin(r / d)) - 1e-4, $"{cls} at {d:0.0}: my whole body");
                }
                Assert.AreEqual(least, SwingAtMe.HalfAt(w, foe, me, (float)rim, least, (float)rim), 1e-4f, $"{cls}: nothing more at the rim");
            }
        }

        [Test]
        public void TheGroundBelongsToTheOneAtMe()
        {
            Assert.AreEqual(1f, SwingAtMe.GroundShare(true, true, false, 0f));
            Assert.AreEqual(0f, SwingAtMe.GroundShare(true, false, false, 1f), "somebody else's swing leaves the ground free");
            Assert.AreEqual(1f, SwingAtMe.GroundShare(true, false, true, 1f), "mine, with nothing coming at me, is as it was");
            Assert.AreEqual(0f, SwingAtMe.GroundShare(true, false, true, 0f), "mine gives way");
            foreach (bool at in new[] { false, true }) foreach (bool mine in new[] { false, true })
                Assert.AreEqual(1f, SwingAtMe.GroundShare(false, at, mine, 0f), "-paleSwings: everything as before");
        }

        /// <summary>hunt 3 G3: under each team setting the warning (wedge and line) is none of the two team colours.</summary>
        [Test]
        public void TheWarningIsNeverATeamColour()
        {
            bool was = CriticalMass.Runtime.Hud.Style.CMTokens.ColourBlindTeams;
            try
            {
                foreach (bool safe in new[] { false, true })
                {
                    CriticalMass.Runtime.Hud.Style.CMTokens.ColourBlindTeams = safe;
                    Color fill = SwingTelegraph.Warning(false, safe).Fill, line = SwingAtMe.Line;
                    foreach (TeamId t in new[] { TeamId.Azure, TeamId.Crimson })
                    {
                        Color team = CriticalMass.Runtime.Hud.Style.CMTokens.Team(t);
                        Assert.Greater(Far(fill, team), 0.3f, $"wedge vs {t}, colour-blind {safe}");
                        Assert.Greater(Far(line, team), 0.3f, $"line vs {t}, colour-blind {safe}");
                    }
                }
                Assert.AreEqual((Color32)FxScene.Warn, SwingTelegraph.Warning(false, false).Fill, "the normal orange stays without the setting");
            }
            finally { CriticalMass.Runtime.Hud.Style.CMTokens.ColourBlindTeams = was; }
        }

        static float Far(Color a, Color b) => Mathf.Sqrt((a.r - b.r) * (a.r - b.r) + (a.g - b.g) * (a.g - b.g) + (a.b - b.b) * (a.b - b.b));

        [Test]
        public void TheWarningIsOrangeAndKeepsTheCapOfReducedFlashing()
        {
            SwingTelegraph hot = SwingTelegraph.Warning(false), calm = SwingTelegraph.Warning(true), before = SwingTelegraph.For(true, false);
            Color.RGBToHSV(hot.Fill, out float hue, out float sat, out _);
            Assert.That(hue * 360f, Is.InRange(20f, 50f), "orange, not the TNT's red");
            Assert.Greater(sat, 0.7f);
            Assert.AreEqual(before.GrowOut, hot.GrowOut, 1e-6f, "at full strength");
            Assert.LessOrEqual(calm.LeadA, SwingTelegraph.ReducedEdgeCap);
            Assert.LessOrEqual(calm.EdgeA, SwingTelegraph.ReducedEdgeCap);
        }
    }
}
