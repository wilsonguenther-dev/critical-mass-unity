using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>Two jobs away from a hill that is held: what the lines say is true in the very tick they stand there, and the mark is on somebody who brings food (HillFree, GuardNest; both off).</summary>
    public sealed class HillFreeTests
    {
        const float Dt = 0.1f;

        static World Demo(int seed = 7, ClassId cls = ClassId.Warrior, TeamId team = TeamId.Azure)
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            return World.CreateWorld(new WorldOptions { Config = cfg, Seed = seed, TeamSize = DemoRules.TeamSize(cfg), HumanTeam = team, HumanClass = cls });
        }

        /// <summary>He stands on the hill with one friend, everybody else far away; food is equal.</summary>
        sealed class Scene
        {
            public readonly World W = Demo();
            public readonly HudState S = new HudState();
            public readonly HillFree.Watch Free = new HillFree.Watch();
            public int Friend = -1, Foe = -1;
            public bool Away;

            public Scene()
            {
                for (int i = 1; i < W.ActorCount; i++)
                {
                    if (DemoHooks.Benched(W, i)) continue;
                    if (W.Actors[i].Team == W.Actors[0].Team) { if (Friend < 0) Friend = i; }
                    else if (Foe < 0) Foe = i;
                }
                for (int i = 1; i < W.ActorCount; i++) if (i != Friend && i != Foe) W.Actors[i].Alive = false;
                W.Match.Time = 60;
                Put(0, W.Map.Hill.X, W.Map.Hill.Z);
                Put(Friend, W.Map.Hill.X + 2, W.Map.Hill.Z);
                Put(Foe, W.Map.Pads[1].X, W.Map.Pads[1].Z);
            }

            public void Put(int i, double x, double z) { W.X[i] = W.PrevX[i] = x; W.Z[i] = W.PrevZ[i] = z; }
            public void Fed(double azure, double crimson) { W.Match.Allegiance[TeamId.Azure] = azure; W.Match.Allegiance[TeamId.Crimson] = crimson; }

            public string Run(double seconds)
            {
                string line = null;
                for (double t = 0; t < seconds - 1e-9; t += Dt)
                {
                    W.Tick += 3;
                    W.Match.Time += Dt;
                    Hill.HillSystem(W, 0);
                    HudBinder.Read(W, 0, S);
                    line = Free.Step(W, 0, S, DemoHudWords.Goal(S.Hill, S.Team, false, S.OffHill || S.BesideHill), Dt);
                    Assert.IsNull(GoalCheck.Impossible(line, GoalFacts.Of(W, 0)), line);
                }
                return line;
            }

            public string Says(HillFree.Use u) => HillFree.Line(W.Actors[Friend].Cls, u, W.Actors[Friend].Team) ?? DemoHudWords.Goal(S.Hill, S.Team, false, S.OffHill || S.BesideHill);   // round 2: Go has no line of its own
        }

        [Test]
        public void AFriendWhoHoldsItSetsMeFreeAndAloneTheLineIsAsEver()
        {
            var c = new Scene();
            Assert.AreEqual(DemoHudWords.OnTheHill, c.Run(1), "not at once: he may only run through");
            Assert.AreEqual(c.Says(HillFree.Use.Go), c.Run(HillFree.Sure));
            c.Put(c.Friend, c.W.Map.Hill.X + 30, c.W.Map.Hill.Z);
            Assert.AreEqual(DemoHudWords.OnTheHill, c.Run(0.1), "alone on it: now it is I who holds it");
            Assert.AreEqual(DemoHudWords.OnTheHill, c.Run(10));
        }

        [Test]
        public void AnEnemyOnTheHillOrBesideMeTakesItBackAtOnce()
        {
            var c = new Scene();
            c.Run(5);
            c.Put(c.Foe, c.W.Map.Hill.X - 5, c.W.Map.Hill.Z);
            string line = c.Run(0.1);
            StringAssert.DoesNotContain("free to leave", line);
            c.Put(c.Foe, c.W.Map.Pads[1].X, c.W.Map.Pads[1].Z);
            StringAssert.DoesNotContain("free to leave", c.Run(1), "and it takes its time to come back");
        }

        [Test]
        public void ItNamesWhereIAmOfUseAndKeepsToIt()
        {
            var c = new Scene();
            c.Fed(0, 50);
            Assert.AreEqual(c.Says(HillFree.Use.FeedTheEgg), c.Run(4));
            Assert.IsTrue(HillFree.SendsToFeed(c.Says(HillFree.Use.FeedTheEgg)), "and the arrow goes to a bulb");
            Assert.IsFalse(HillFree.SendsToFeed(c.Says(HillFree.Use.Go)) || HillFree.SendsToFeed(null));
            c.Fed(60, 50);
            Assert.AreEqual(c.Says(HillFree.Use.Go), c.Run(0.1), "ours have fed more now");
            Actor foe = c.W.Actors[c.Foe];
            foe.Carry = CarryKind.Biomass; foe.CarryAmount = 4;
            c.Put(c.Foe, c.W.Map.Shrine.X + 8, c.W.Map.Shrine.Z);
            c.Put(0, c.W.Map.Hill.X, c.W.Map.Hill.Z);
            bool seen = GuardNest.Brings(c.W, 0, c.Foe, HillFree.NearEgg);
            Assert.AreEqual(c.Says(seen ? HillFree.Use.GuardTheEgg : HillFree.Use.Go), c.Run(HillFree.Keep + 1), "nobody is told of an enemy whom none of his side sees");
            c.Fed(0, 50);
            c.S.NoBulb = true;
            c.W.Match.Time = c.W.Config.HatchSeconds - 20;
            StringAssert.DoesNotContain("Feed", c.Run(1), "too late to fetch any");
        }

        /// <summary>"Go to the hill" would call back whom it has just sent away.</summary>
        [Test]
        public void WhoHasGoneIsNotCalledBackWhileItIsTrue()
        {
            var c = new Scene();
            c.Fed(0, 50);
            c.Run(4);
            c.Put(0, c.W.Map.Hill.X + 15, c.W.Map.Hill.Z);
            Assert.AreEqual(c.Says(HillFree.Use.FeedTheEgg), c.Run(3));
            c.Put(c.Friend, c.W.Map.Hill.X + 30, c.W.Map.Hill.Z);
            Assert.AreEqual(DemoHudWords.GoToTheHill, c.Run(0.1), "nobody holds it now");
            var d = new Scene();
            d.Run(4);
            d.Put(0, d.W.Map.Hill.X + 15, d.W.Map.Hill.Z);
            d.Run(HillFree.Gone - 1);
            Assert.AreEqual(DemoHudWords.GoToTheHill, d.Run(2), "and not for ever");
            var e = new Scene();
            e.Put(0, e.W.Map.Hill.X + 15, e.W.Map.Hill.Z);
            Assert.AreEqual(DemoHudWords.GoToTheHill, e.Run(10), "who has not been there is sent there as ever");
        }

        [Test]
        public void InRealMatchesEveryLineIsTrueAndNoneFlickers([Values(3, 5, 8, 11)] int seed)
        {
            World w = Demo(seed);
            var s = new HudState();
            var free = new HillFree.Watch();
            var nest = new GuardNest.Watch();
            InputFrame scratch = SimInput.EmptyInput();
            float dt = (float)(1 / (double)w.Config.SimHz);
            string was = null;
            double since = 0, said = 0, marked = 0;
            int lines = 0, shortOnes = 0, marks = 0, foe = -1, left = 0;
            var use = new Dictionary<string, int>();
            while (w.Match.Phase == MatchPhase.Playing && w.Match.Time < 470)
            {
                MatchTick.Advance(w, null, scratch);
                HudBinder.Read(w, 0, s);
                string goal = s.Alive ? DemoHudWords.Goal(s.Hill, s.Team, false, s.OffHill || s.BesideHill) : "";
                string line = w.Match.Time < 30 ? goal : free.Step(w, 0, s, goal, dt);
                if (!ReferenceEquals(line, goal))
                {
                    Assert.IsNull(GoalCheck.Impossible(line, GoalFacts.Of(w, 0)), line + " at " + w.Match.Time);
                    said += dt;
                }
                string now = ReferenceEquals(line, goal) ? null : line;
                if (now != was)
                {
                    if (was != null && w.Match.Time - since < 1) shortOnes++;
                    if (now != null) { lines++; string end = now.Substring(now.IndexOf('.') + 2); use[end] = use.TryGetValue(end, out int n) ? n + 1 : 1; }
                    if (was != null && now == null && s.Alive && HillFree.Friend(w, 0, -1) < 0) left++;
                    was = now;
                    since = w.Match.Time;
                }
                int f = nest.Step(w, 0);
                if (f >= 0)
                {
                    marked += dt;
                    Assert.IsTrue(GuardNest.Brings(w, 0, f, GuardNest.Goes), "marked without food");
                    Assert.IsNull(GoalCheck.Impossible(GuardNest.Line(w.Actors[f].Team), GoalFacts.Of(w, 0)));
                    if (f != foe) marks++;
                }
                foe = f;
            }
            string all = "";
            foreach (KeyValuePair<string, int> k in use) all += k.Key + " " + k.Value + ", ";
            TestContext.WriteLine($"seed {seed}: told {said:0} s in {lines} lines ({all}under 1 s {shortOnes}, the friend left {left}); marked {marked:0} s, {marks} times");
            Assert.LessOrEqual(shortOnes, 2 + lines / 4, "it comes and goes");
        }

        // ---------------------------------------------------------------- the egg

        /// <summary>What a blow does to somebody who feeds: it starts his 0.4 s again and he keeps the food, so he has fed before the next blow. Knocked out he drops it all.
        /// Should this ever change, the words may say that a blow stops him.</summary>
        [Test]
        public void ABlowOnlyDelaysTheFeedingAndAKnockOutDropsTheFood()
        {
            World w = Demo();
            int foe = Array.FindIndex(w.Actors, a => a.Team == TeamId.Crimson);
            for (int i = 1; i < w.ActorCount; i++) if (i != foe) w.Actors[i].Alive = false;
            Actor a0 = w.Actors[foe];
            int fed = -1;
            void Feed(int ticks, bool blow)
            {
                int head = w.EventHead;
                for (int t = 0; t < ticks && fed < 0; t++)
                {
                    w.X[foe] = w.Map.Shrine.X + 2.5; w.Z[foe] = w.Map.Shrine.Z;
                    w.Inputs[foe].Interact = true;
                    SimResources.ResourcesSystem(w, 1 / (double)w.Config.SimHz);
                    if (blow && t == 6) { a0.SpawnProtect = 0; Damage.ApplyDamage(w, foe, 1, 0, w.X[foe] + 1, w.Z[foe], DamageCause.Melee); }
                    for (; head < w.EventHead; head++) if (w.Events[head % World.EventCapacity].Type == SimEventType.DeliverBiomass) fed = t;
                }
            }
            a0.Carry = CarryKind.Biomass; a0.CarryAmount = 4;
            Feed(60, true);
            Assert.AreEqual(1, w.Match.Intercepted[TeamId.Crimson], "the blow broke it off");
            Assert.That(fed, Is.InRange(Delivery.WindupTicks(w.Config), 2 * Delivery.WindupTicks(w.Config)), "and 0.4 s later it was in all the same");
            StringAssert.DoesNotContain("stops", GuardNest.Line(TeamId.Crimson));

            World v = Demo();
            InputFrame scratch = SimInput.EmptyInput();
            MatchTick.Advance(v, null, scratch);
            Actor b = v.Actors[foe];
            b.Carry = CarryKind.Biomass; b.CarryAmount = 4; b.SpawnProtect = 0;
            MatchTick.Advance(v, null, scratch);
            b.SpawnProtect = 0;
            v.X[foe] = v.Map.Shrine.X + 5; v.Z[foe] = v.Map.Shrine.Z;
            int had = b.CarryAmount;
            Damage.ApplyDamage(v, foe, 9999, 0, v.X[foe] + 1, v.Z[foe], DamageCause.Melee);
            Assert.IsFalse(b.Alive);
            MatchTick.Advance(v, null, scratch);
            int lies = 0;
            for (int k = 0; k < BiomassDemoState.PileCapacity; k++) lies += v.Demo.Biomass.PileUnits[k];
            Assert.AreEqual(had, lies, "the food falls");
        }

        [Test]
        public void TheMarkIsOnWhoeverBringsFoodAndOnNobodyElse()
        {
            var c = new Scene();
            World w = c.W;
            Actor foe = w.Actors[c.Foe];
            double ex = w.Map.Shrine.X, ez = w.Map.Shrine.Z;
            var watch = new GuardNest.Watch();
            int Walk(double from, double to, double seconds = 1)
            {
                int at = -1, n = (int)Math.Round(seconds / 0.1);
                for (int k = 0; k <= n; k++) { c.Put(c.Foe, ex + from + (to - from) * k / n, ez); w.Tick += 3; w.Match.Time += 0.1; at = watch.Step(w, 0); }
                return at;
            }
            c.Put(0, ex - 2, ez);
            Assert.AreEqual(-1, Walk(16, 11), "his hands are empty");
            foe.Carry = CarryKind.Biomass; foe.CarryAmount = 3;
            Assert.AreEqual(-1, Walk(30, 26), "he is far");
            Assert.AreEqual(c.Foe, Walk(16, 11), "he comes");
            Assert.AreEqual(c.Foe, Walk(4, 4), "he is at it");
            Assert.AreEqual(-1, Walk(9, 15), "he goes away with it");
            foe.Carry = CarryKind.Corruption;
            Assert.AreEqual(-1, Walk(16, 11), "crystals are another matter");
            foe.Carry = CarryKind.Biomass;
            w.Match.BerserkLocked = true;
            Assert.AreEqual(-1, Walk(16, 11), "nobody can win it any more");
            w.Match.BerserkLocked = false;
            c.Put(0, w.Map.Hill.X, w.Map.Hill.Z);
            Assert.AreEqual(-1, Walk(16, 11), "I am not there");
            Assert.IsFalse(GuardNest.Brings(w, c.Foe, c.Friend, 99), "a friend of mine has no food");
        }

        [Test]
        public void WhatToDoAboutHimIsSaidOnce()
        {
            var l = new GuardNest.Lesson();
            var s = new HudState { HasPlayer = true, Alive = true, Hp = 90, MaxHp = 100, Team = TeamId.Azure };
            int n = 0;
            Assert.AreEqual("x", l.Step(s, -1, "x", true, Dt), "nobody is marked");
            s.CarryAmount = 2;
            Assert.AreEqual("x", l.Step(s, 3, "x", true, Dt), "he feeds it himself");
            s.CarryAmount = 0;
            for (int i = 0; i < 200; i++) if (l.Step(s, 3, "x", true, Dt) == GuardNest.Line(TeamId.Crimson)) n++;
            Assert.AreEqual(GuardNest.ReadFor, n * Dt, 0.11f);
            l.Forget();
            Assert.AreNotEqual("x", l.Step(s, 3, "x", true, Dt), "another player");
        }
    }
}
