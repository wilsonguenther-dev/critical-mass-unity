using System;
using System.Collections.Generic;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>The goal line of a match until the hatch: what it says and when, that every class has one job it can finish, that it
    /// never asks for what is done, and that it never locks.</summary>
    public sealed class GuidedMatchTests
    {
        const int Hz = 30;

        World _w;
        GuidedMatch _g;
        GuideMemory _m;

        void Start(ClassId cls = ClassId.Warrior, GuideMemory memory = null, int seed = 4242)
        {
            _w = DemoKit.Sandbox(seed, cls);
            _g = new GuidedMatch();
            _m = memory ?? new GuideMemory();
            Assert.IsTrue(_g.IsNew(_w));
            _g.Begin(_w, _m);
            Assert.IsFalse(_g.IsNew(_w));
            _g.Tick(_w, 0);
        }

        /// <summary>The fault of Dec 31: the first line sent a newcomer to a pillar 10 m away, with a mark of its own, and not to the hill
        /// that wins the match.</summary>
        [TestCase(ClassId.Warrior)]
        [TestCase(ClassId.Farmer)]
        [TestCase(ClassId.Miner)]
        [TestCase(ClassId.Demolitions)]
        [TestCase(ClassId.Builder)]
        [TestCase(ClassId.Healer)]
        public void WithoutTheFirstJobsEveryClassIsSentToTheHillAndNowhereElse(ClassId cls)
        {
            _m = new GuideMemory();
            for (int match = 0; match < 3; match++)
            {
                _w = DemoKit.Sandbox(4242, cls);
                _g = new GuidedMatch();
                _g.Begin(_w, _m, false);
                for (double t = 0; t < GuidedMatch.OneThingFor; t += 0.5)
                {
                    Assert.AreEqual(match < 2 ? GuideStep.Follow : GuideStep.Stand, At(t), "no quiet, no who; the same words, whatever he knows");
                    Assert.IsTrue(_g.OneThing);
                    Assert.IsFalse(_g.Place(_w, 0, out _, out _), "the hill has the one mark there is");
                }
                Assert.IsFalse(_g.OnTheJob);
                if (match == 2) break;   // he has stood on the hill in two matches: after the half minute it goes on without him
                Assert.AreEqual(GuideStep.Follow, At(70), "it waits for him");
                OnTheHill();
                Assert.AreEqual(GuideStep.Stand, At(80));
                Assert.AreEqual(GuideStep.Stand, At(109));
                _w.Actors[0].HillSeconds = GuidedMatch.StandDone;
                Assert.AreEqual(GuideStep.Gather, At(111), "without the two sentences in between");
                Hatch();
                Assert.AreEqual(GuideStep.Hatch, At(150));
                Assert.AreEqual(GuideStep.None, At(171));
                Assert.AreEqual(0, _g.JobsDone);
            }
        }

        /// <summary>He runs there at once and stands: still one thing, until the first half minute is over.</summary>
        [Test]
        public void WhoIsQuickOnTheHillHearsNothingNewInTheFirstHalfMinute()
        {
            _w = DemoKit.Sandbox(4242, ClassId.Farmer);
            _g = new GuidedMatch();
            _g.Begin(_w, _m = new GuideMemory(), false);
            At(0);
            OnTheHill();
            _w.Actors[0].HillSeconds = GuidedMatch.StandDone;
            Happens(SimEventType.WallBuilt, 3);
            for (double t = 11; t < GuidedMatch.OneThingFor; t += 0.5) Assert.AreEqual(GuideStep.Stand, At(t));
            Assert.AreEqual(GuideStep.Gather, At(GuidedMatch.OneThingFor));
            Assert.IsFalse(_g.OneThing);
        }

        /// <summary>A Healer was told about bulbs before anybody told him to heal. What his class is best at has the line for a while, and the bulbs lose nothing by it.</summary>
        [Test]
        public void TheGoalOfHisOwnClassComesBeforeTheBulbs([Values] ClassId cls)
        {
            _w = DemoKit.Sandbox(4242, cls);
            _g = new GuidedMatch();
            _g.Begin(_w, _m = new GuideMemory(), false);
            GuideStep Own(double time, bool open = true) { _w.Match.Time = time; _g.Tick(_w, 0, open); return _g.Step; }
            Own(0);
            OnTheHill();
            _w.Actors[0].HillSeconds = GuidedMatch.StandDone;
            for (double t = 1; t < GuidedMatch.OneThingFor; t++) Assert.AreEqual(GuideStep.Stand, Own(t), "first the hill, whatever he is");
            double from = GuidedMatch.OneThingFor;
            if (cls == ClassId.Farmer) { Assert.AreEqual(GuideStep.Gather, Own(from), "the bulbs are his own goal"); return; }
            for (double t = from; t < from + GuidedMatch.OwnFor; t++) Assert.AreEqual(GuideStep.None, Own(t), "no step: the line is his goal");
            double then = from + GuidedMatch.OwnFor + 1;
            Assert.AreEqual(GuideStep.Gather, Own(then));
            Assert.AreEqual(GuideStep.Gather, Own(then + GuidedMatch.GatherWait - 5), "with all of its own time");
            Assert.AreEqual(GuideStep.Feed, Own(then + GuidedMatch.GatherWait + 2), "the same words, until he has fed it");
        }

        [Test]
        public void WhoHasDoneItOrCannotDoItNowHearsOfTheBulbsAtOnce()
        {
            _w = DemoKit.Sandbox(4242, ClassId.Healer);
            _g = new GuidedMatch();
            _g.Begin(_w, _m = new GuideMemory(), false);
            At(0);
            OnTheHill();
            _w.Actors[0].HillSeconds = GuidedMatch.StandDone;
            Assert.AreEqual(GuideStep.Gather, At(GuidedMatch.OneThingFor), "nobody is hurt");
        }

        /// <summary>The pillar: beside it, where his blow makes a ramp, after he has been on the hill; for a few seconds, and the step behind it waits.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void ThePillarIsForWhoStandsBesideItAndKnowsTheHill(bool jobs)
        {
            _w = DemoKit.Sandbox(4242, ClassId.Miner);
            _g = new GuidedMatch();
            _g.Begin(_w, _m = new GuideMemory(), jobs);
            DecorationDef d = _w.Map.Decorations[0];
            double x = d.Cx + 0.5 - 2 * d.Ramp.Dx, z = d.Cz + 0.5 - 2 * d.Ramp.Dz;
            Stand(x, z);
            At(0);
            Alone();
            for (int t = 1; t < 120; t++) Assert.AreNotEqual(GuideStep.Pillar, At(t), "first the hill");
            OnTheHill();
            At(120);
            Stand(x, z);
            Assert.AreEqual(GuideStep.Pillar, At(121));
            Assert.IsTrue(_g.Place(_w, 0, out double px, out double pz));
            Assert.AreEqual(d.Cx + 0.5, px);
            Assert.AreEqual(d.Cz + 0.5, pz);
            Stand(d.Cx + 0.5 - 2 * d.Block.Dx, d.Cz + 0.5 - 2 * d.Block.Dz);
            Assert.AreNotEqual(GuideStep.Pillar, At(122), "from here it would fall as a wall, and the line says ramp");
            Stand(x, z - 10 * d.Ramp.Dz);
            Assert.AreNotEqual(GuideStep.Pillar, At(123), "too far off");
            Stand(x, z);
            int enemy = -1;
            for (int i = 1; i < _w.ActorCount && enemy < 0; i++) if (_w.Actors[i].Team != _w.Actors[0].Team && !DemoHooks.Benched(_w, i)) enemy = i;
            _w.Actors[enemy].Alive = true;
            _w.X[enemy] = x + 2;
            _w.Z[enemy] = z;
            Assert.AreNotEqual(GuideStep.Pillar, At(123.5), "not with an enemy at him");
            _w.Actors[enemy].Alive = false;
            int shown = 0;
            for (int t = 124; t < 150; t++) if (At(t) == GuideStep.Pillar) shown++;
            Assert.LessOrEqual(shown, (int)GuidedMatch.PillarFor, "and then it lets go");
            Assert.Greater(shown, 2);
        }

        /// <summary>The step at a moment of the match, without playing up to it.</summary>
        GuideStep At(double time)
        {
            _w.Match.Time = time;
            _g.Tick(_w, 0);
            return _g.Step;
        }

        void Hatch(KaijuState state = KaijuState.Azure)
        {
            _w.Match.Hatched = true;
            _w.Kaiju.State = state;
        }

        void Stand(double x, double z) { _w.X[0] = x; _w.Z[0] = z; }
        void OnTheHill() => Stand(_w.Map.Hill.X, _w.Map.Hill.Z);
        void OffTheHill() => Stand(_w.Map.Shrine.X, _w.Map.Shrine.Z);
        void Happens(SimEventType t, double value, int b = 0) => World.PushEvent(_w, t, 0, b, _w.X[0], _w.Z[0], value);

        void Command(DemoCommandKind kind, int amount = 0)
        {
            DemoHooks.Queue(_w, new DemoCommand(kind, amount, actor: 0, x: _w.X[0] + 4, z: _w.Z[0]));
            DemoHooks.BeginTick(_w);
        }

        // ---- the clock

        [TestCase(ClassId.Warrior, "Quiet 0, Who 3, Crown 6, Follow 46, Hatch 240, None 260")]
        [TestCase(ClassId.Farmer, "Quiet 0, Who 3, Bush 6, Follow 46, Hatch 240, None 260")]
        [TestCase(ClassId.Miner, "Quiet 0, Who 3, Bridge 6, Dig 46, Follow 66, Hatch 240, None 260")]
        [TestCase(ClassId.Demolitions, "Quiet 0, Who 3, ThrowTnt 6, LandTnt 46, Follow 86, Hatch 240, None 260")]
        [TestCase(ClassId.Builder, "Quiet 0, Who 3, Wall 6, Follow 46, Hatch 240, None 260")]
        public void SomebodyWhoNeverTouchesAKeyIsLedThroughAWholeMatch(ClassId cls, string expected)
        {
            Start(cls);
            var steps = new List<string>();
            GuideStep was = GuideStep.None;
            int warnedAt = -1;
            void Look(World w)
            {
                w.Actors[0].Hp = w.Actors[0].MaxHp;   // nobody knocks him out: this is about the clock
                _g.Tick(w, 0);
                if (_g.Warnings > 0 && warnedAt < 0) warnedAt = (int)Math.Round(w.Match.Time);
                if (_g.Step == was) return;
                was = _g.Step;
                steps.Add(_g.Step + " " + Math.Round(w.Match.Time));
            }
            DemoKit.Run(_w, 481 * Hz, DemoKit.Still(), Look);
            Assert.AreEqual(expected, string.Join(", ", steps));
            Assert.AreEqual(230, warnedAt, 1, "the egg hatches in 10");
            Assert.AreEqual(1, _g.Warnings, "said once");
        }

        // ---- who he is, and another class

        [TestCase(ClassId.Warrior)]
        [TestCase(ClassId.Farmer)]
        [TestCase(ClassId.Miner)]
        [TestCase(ClassId.Demolitions)]
        [TestCase(ClassId.Builder)]
        [TestCase(ClassId.Healer)]
        public void ThreeQuietSecondsThenWhoHeIsThenHisJob(ClassId cls)
        {
            Start(cls);
            Assert.AreEqual(GuideStep.Quiet, At(2.9));
            Assert.AreEqual(GuideStep.Who, At(3));
            Assert.AreEqual(GuideStep.Who, At(5.9));
            GuideStep job = At(6);
            Assert.AreEqual(new[] { GuideStep.Crown, GuideStep.Bush, GuideStep.Bridge, GuideStep.ThrowTnt, GuideStep.Wall, GuideStep.Friends }[(int)cls], job);
            Assert.IsTrue(_g.OnTheJob);
            Assert.IsTrue(_g.Ground(_w, 0, out _, out _), "a mark leads to it");
            Assert.AreEqual(cls != ClassId.Warrior, _g.Place(_w, 0, out _, out _), "the crown has its own mark on screen");
        }

        [Test]
        public void AnotherClassHearsWhoHeIsNowAndGetsItsOwnJob()
        {
            Start(ClassId.Warrior);
            At(20);
            DemoHooks.Queue(_w, new DemoCommand(DemoCommandKind.SwitchClass, cls: ClassId.Builder));
            DemoHooks.BeginTick(_w);
            Assert.AreEqual(GuideStep.Who, At(21));
            Assert.AreEqual(GuideStep.Wall, At(24));
        }

        [Test]
        public void SwitchedOnInTheMiddleOfAMatchItStartsWithWhoHeIs()
        {
            _w = DemoKit.Sandbox();
            _w.Match.Time = 100;
            _g = new GuidedMatch();
            _g.Begin(_w, null);
            _g.Tick(_w, 0);
            Assert.AreEqual(GuideStep.Who, _g.Step);
            Assert.AreEqual(GuideStep.Crown, At(103));
        }

        // ---- the six jobs, line by line

        [Test]
        public void TheWarriorWalksIntoTheRingAndHearsThatItScores()
        {
            Start(ClassId.Warrior);
            At(15.9);
            OnTheHill();
            Assert.AreEqual(GuideStep.Ring, At(16));
            _w.Match.HillState = HillState.Azure;
            Assert.AreEqual(GuideStep.Ring, At(18));
            Assert.AreEqual(GuideStep.Scores, At(22));
            Assert.AreEqual(1, _g.JobsDone);
            Assert.AreEqual(GuideStep.HillWins, At(26), "he has stood on the hill");
            Assert.AreEqual(GuideStep.EggNews, At(30));
            Assert.AreEqual(GuideStep.Gather, At(34));
        }

        [Test]
        public void TheWarriorIsNotToldThatHisTeamScoresWhileItDoesNot()
        {
            Start(ClassId.Warrior);
            At(7);
            OnTheHill();
            At(10);
            _w.Match.HillState = HillState.Contested;
            Assert.AreEqual(GuideStep.Ring, At(16));
            for (int t = 17; t < 40; t++) Assert.AreNotEqual(GuideStep.Scores, At(t));
        }

        [Test]
        public void TheFarmerPicksUpAndFeeds()
        {
            Start(ClassId.Farmer);
            Assert.AreEqual(GuideStep.Bush, At(7));
            Assert.IsTrue(_g.Place(_w, 0, out double x, out double z));
            Assert.IsTrue(Array.Exists(_w.Nodes, n => n.Kind == NodeKind.Biomass && n.X == x && n.Z == z));
            Command(DemoCommandKind.AddBiomass, 3);
            Assert.AreEqual(GuideStep.Throw, At(15), "he has it: now the egg");
            _w.Actors[0].CarryAmount = 0;
            Happens(SimEventType.DeliverBiomass, 3);
            Assert.AreEqual(GuideStep.Follow, At(30));
            Assert.AreEqual(1, _g.JobsDone);
            OnTheHill();
            Assert.AreEqual(GuideStep.Stand, At(40));
            _w.Actors[0].HillSeconds = GuidedMatch.StandDone;
            At(50); At(54);
            Assert.AreEqual(GuideStep.None, At(58), "he knows the egg already");
        }

        /// <summary>A throw that missed the egg is not a feeding: nothing is ticked off, and with empty hands he is sent for more.</summary>
        [Test]
        public void AThrowThatMissesFinishesNothing()
        {
            Start(ClassId.Farmer);
            At(7);
            Command(DemoCommandKind.AddBiomass, 3);
            Assert.AreEqual(GuideStep.Throw, At(15));
            Assert.IsTrue(DemoHooks.Queue(_w, new DemoCommand(DemoCommandKind.ThrowBiomass, 0, actor: 0, x: _w.X[0] + 3, z: _w.Z[0])));
            DemoHooks.BeginTick(_w);
            Assert.AreEqual(0, _w.Actors[0].CarryAmount);
            Assert.AreEqual(GuideStep.Bush, At(16));
            Assert.AreEqual(0, _g.JobsDone);
            Command(DemoCommandKind.AddBiomass, 3);
            Assert.AreEqual(GuideStep.Throw, At(20));
            Happens(SimEventType.DeliverBiomass, 3);
            Assert.AreNotEqual(GuideStep.Throw, At(21));
            Assert.AreEqual(1, _g.JobsDone);

            _w = DemoKit.Sandbox(4242, ClassId.Warrior);
            _g = new GuidedMatch();
            _g.Begin(_w, _m = new GuideMemory(), false);
            At(0);
            OnTheHill();
            _w.Actors[0].HillSeconds = GuidedMatch.StandDone;
            Assert.AreEqual(GuideStep.Gather, At(31));
            Command(DemoCommandKind.AddBiomass, 3);
            Assert.AreEqual(GuideStep.Throw, At(32));
            Assert.IsTrue(DemoHooks.Queue(_w, new DemoCommand(DemoCommandKind.ThrowBiomass, 0, actor: 0, x: _w.X[0] + 3, z: _w.Z[0])));
            DemoHooks.BeginTick(_w);
            Assert.AreEqual(GuideStep.Gather, At(33), "the egg still got nothing");
        }

        [Test]
        public void TheMinerDigsAndPutsBack()
        {
            Start(ClassId.Miner);
            Assert.AreEqual(GuideStep.Bridge, At(7));
            Assert.IsTrue(_g.Place(_w, 0, out double x, out double z));
            Assert.AreEqual(Cell.Bridge, _w.Map.Cells[(int)z * _w.Map.Width + (int)x]);
            Happens(SimEventType.Terraform, Terraform.RefusedTarget);
            Stand(x + 1.2, z);
            Assert.AreEqual(GuideStep.Dig, At(18));
            Happens(SimEventType.Terraform, Terraform.Dug);
            Assert.AreEqual(GuideStep.PutBack, At(20));
            Assert.IsTrue(_g.Place(_w, 0, out x, out _));
            Assert.AreEqual(_w.X[0], x, "the hole he made");
            Happens(SimEventType.Terraform, Terraform.Placed);
            Assert.AreEqual(GuideStep.Follow, At(25), "and now the hill");
            Assert.AreEqual(1, _g.JobsDone);
        }

        [Test]
        public void TheDemolitionistBlowsAHole()
        {
            Start(ClassId.Demolitions);
            At(7);
            _w.Demolitions.Bombs[0].Active = true;
            _w.Demolitions.Bombs[0].Owner = 0;
            Assert.AreEqual(GuideStep.LandTnt, At(9));
            Happens(SimEventType.Terraform, Terraform.Dug);
            Assert.AreEqual(GuideStep.Crater, At(12));
            Assert.AreEqual(GuideStep.Follow, At(16));
        }

        [Test]
        public void TheBuilderBuildsAndStacks()
        {
            Start(ClassId.Builder);
            At(7);
            Happens(SimEventType.WallBuilt, -3);
            Assert.AreEqual(GuideStep.Wall, At(8), "a refusal is no wall");
            Happens(SimEventType.WallBuilt, 3);
            Assert.AreEqual(GuideStep.Stack, At(9));
            Happens(SimEventType.Terraform, Terraform.Placed);
            Assert.AreEqual(GuideStep.Walls, At(12));
            Assert.AreEqual(GuideStep.Follow, At(16), "it stands, and not in his way: nothing to tell him");
            Alone();
            IntoAWall(_w.Actors[0].Team);
            Assert.AreEqual(GuideStep.BreakOwn, At(17), "his blows break his walls again in every sandbox match: said once, before the hill");
            Assert.AreEqual(GuideStep.BreakOwn, At(20));
            Assert.AreEqual(GuideStep.Follow, At(21.5));
            Happens(SimEventType.WallBuilt, 3);
            Assert.AreNotEqual(GuideStep.BreakOwn, At(22), "not for his second wall");
        }

        /// <summary>As the demo starts today, without the first jobs: the line comes when he walks into his wall, for four seconds, and the step
        /// it stood in front of waits. After the hatch too, once the kaiju's line is over. Never for a class that builds nothing, never
        /// where his blows do not break it, and no more once he was told in two matches.</summary>
        [Test]
        public void ABuilderIsToldOnceThatHisWallCanBeBrokenAgain()
        {
            void Begin(ClassId cls) { _w = DemoKit.Sandbox(4242, cls); _g = new GuidedMatch(); _g.Begin(_w, _m ??= new GuideMemory(), false); At(0); }
            Begin(ClassId.Builder);
            OnTheHill();
            Assert.AreEqual(GuideStep.Stand, At(41));
            Happens(SimEventType.WallBuilt, 3);
            Alone();
            IntoAWall(_w.Actors[0].Team);
            Assert.AreEqual(GuideStep.BreakOwn, At(42));
            Assert.AreEqual(GuideStep.BreakOwn, At(45));
            Assert.AreEqual(GuideStep.Stand, At(47));
            Happens(SimEventType.WallBuilt, 3);
            Assert.AreEqual(GuideStep.Stand, At(48), "once a match");
            Assert.AreEqual(GuideStep.Stand, At(84), "the line before it lost no time");

            Begin(ClassId.Builder);
            Hatch();
            Assert.AreEqual(GuideStep.Hatch, At(150));
            Happens(SimEventType.WallBuilt, 3);
            Alone();
            IntoAWall(_w.Actors[0].Team);
            Assert.AreEqual(GuideStep.Hatch, At(160));
            Assert.AreEqual(GuideStep.BreakOwn, At(171));
            Assert.AreEqual(GuideStep.None, At(176));

            Begin(ClassId.Builder);
            Happens(SimEventType.WallBuilt, 3);
            Alone();
            IntoAWall(_w.Actors[0].Team);
            Assert.AreEqual(GuideStep.Follow, At(35), "he knows it from two matches");

            _m = null;
            Begin(ClassId.Miner);
            Happens(SimEventType.WallBuilt, 3);
            Alone();
            IntoAWall(_w.Actors[0].Team);
            Assert.AreEqual(GuideStep.Follow, At(35));
            Begin(ClassId.Builder);
            _w.Config.Depth.Demo.Breaks.OwnWalls = false;
            Happens(SimEventType.WallBuilt, 3);
            Alone();
            IntoAWall(_w.Actors[0].Team);
            Assert.AreEqual(GuideStep.Follow, At(35), "there it would be a lie");
        }

        /// <summary>"Wall in your way? Step up and swing" stood on the open hill with an enemy at him, and told a Builder in peace to break the wall he had just
        /// put up. Now it needs a wall he walks into, and nobody near.</summary>
        [Test]
        public void TheWallLineComesOnlyWithAWallInHisWayAndNoEnemyNear([Values] bool own)
        {
            void Begin()
            {
                _w = DemoKit.Sandbox(4242, ClassId.Builder);
                _g = new GuidedMatch();
                _g.Begin(_w, _m = new GuideMemory(), false);
                At(0);
                Happens(SimEventType.WallBuilt, 3);
                Alone();
            }
            TeamId mine = TeamId.Azure, whose = own ? TeamId.Azure : TeamId.Crimson;
            Begin();
            Assert.AreEqual(mine, _w.Actors[0].Team);
            OnTheHill();
            _w.Inputs[0].MoveX = 1;
            for (double t = 31; t < 40; t += 0.25) Assert.AreNotEqual(GuideStep.BreakOwn, At(t), "the open hill");

            IntoAWall(whose);
            double x = _w.X[0];
            _w.Inputs[0].MoveX = 0;
            Assert.AreNotEqual(GuideStep.BreakOwn, At(41), "he stands at it and goes nowhere");
            _w.Inputs[0].MoveX = -1;
            Assert.AreNotEqual(GuideStep.BreakOwn, At(42), "he walks away from it");
            _w.Inputs[0].MoveX = 1;
            _w.X[0] = x - 1.5;
            Assert.AreEqual(!own, At(43) == GuideStep.BreakOwn, "two steps off: the other side's wall bars his way, his own is only near");

            Begin();
            IntoAWall(whose);
            int enemy = -1;
            for (int i = 1; i < _w.ActorCount && enemy < 0; i++) if (_w.Actors[i].Team != mine && !DemoHooks.Benched(_w, i)) enemy = i;
            _w.Actors[enemy].Alive = true;
            _w.X[enemy] = _w.X[0] - 3;
            _w.Z[enemy] = _w.Z[0];
            Assert.AreNotEqual(GuideStep.BreakOwn, At(41), "an enemy is at him");
            _w.Actors[enemy].Alive = false;
            Assert.AreEqual(GuideStep.BreakOwn, At(42));
            Assert.AreEqual(GuideStep.BreakOwn, At(43));
            _w.Actors[enemy].Alive = true;
            Assert.AreNotEqual(GuideStep.BreakOwn, At(44), "one comes: the line goes at once");
            _w.Actors[enemy].Alive = false;
            Assert.AreEqual(GuideStep.BreakOwn, At(50), "he had one second of it: once more");
            Assert.AreEqual(GuideStep.BreakOwn, At(52));
            foreach (Barricade b in _w.Barricades) if (b.Active) { b.Active = false; MapGrid.SetCell(_w, b.Cx, b.Cz, b.PrevCell); }
            Assert.AreNotEqual(GuideStep.BreakOwn, At(53), "it fell");
            IntoAWall(whose);
            Assert.AreNotEqual(GuideStep.BreakOwn, At(60), "and he has read it: once a match");
        }

        /// <summary>The others of both sides are out of it: nobody is near him.</summary>
        void Alone() { for (int i = 1; i < _w.ActorCount; i++) _w.Actors[i].Alive = false; }

        /// <summary>He stands on open ground off the hill, body against a wall of that side, and walks into it.</summary>
        void IntoAWall(TeamId team)
        {
            MapDef m = _w.Map;
            int at = -1;
            for (int i = 6; i < m.Cells.Length && at < 0; i++)
            {
                double dx = i % m.Width + 0.5 - m.Hill.X, dz = i / m.Width + 0.5 - m.Hill.Z, off = _w.Config.Hill.Radius + 8;
                bool open = i % m.Width >= 6 && dx * dx + dz * dz > off * off;
                for (int k = 0; k <= 5 && open; k++) open = m.Cells[i - k] == Cell.Floor && !TerrainHeight.Raised(m, i - k);
                if (open) at = i;
            }
            Assert.GreaterOrEqual(at, 0);
            int cz = at / m.Width, cx = at % m.Width;
            Barricade b = _w.Barricades[0];
            b.Active = true; b.Owner = 0; b.Team = team; b.Cx = cx; b.Cz = cz; b.Hp = 60; b.Ttl = 1000; b.PrevCell = Cell.Floor;
            MapGrid.SetCell(_w, cx, cz, Cell.Barricade);
            Stand(cx - Collide.ActorRadius(_w, 0) - 0.05, cz + 0.5);
            _w.Inputs[0].MoveX = 1;
            _w.Inputs[0].MoveZ = 0;
        }

        [Test]
        public void TheHealerIsToldToHealWhenAFriendIsHurtAndNotByTheClock()
        {
            Start(ClassId.Healer);
            Assert.AreEqual(GuideStep.Friends, At(7));
            int friend = -1;
            for (int i = 1; i < _w.ActorCount && friend < 0; i++) if (_w.Actors[i].Alive && _w.Actors[i].Team == _w.Actors[0].Team && !DemoHooks.Benched(_w, i)) friend = i;
            Assert.GreaterOrEqual(friend, 0);
            Assert.AreEqual(GuideStep.Follow, At(47), "nobody was hurt: on with the match");
            Stand(_w.X[friend] + 1, _w.Z[friend]);
            _w.Actors[friend].Hp = _w.Actors[friend].MaxHp * 0.5;
            Assert.AreEqual(GuideStep.Heal, At(50));
            Assert.IsTrue(_g.Place(_w, 0, out double x, out double z));
            Assert.AreEqual(_w.X[friend], x);
            World.PushEvent(_w, SimEventType.HealLanded, friend, 0, x, z, 6);
            Assert.AreNotEqual(GuideStep.Heal, At(52));
            // and one who heals at once
            Start(ClassId.Healer);
            At(7);
            World.PushEvent(_w, SimEventType.HealLanded, friend, 0, 0, 0, 6);
            Assert.AreEqual(GuideStep.KeepUp, At(9));
            Assert.AreEqual(1, _g.JobsDone);
            Assert.AreEqual(GuideStep.Follow, At(13));
        }

        // ---- skipping ahead

        [Test]
        public void TheEggIsNotOnTheListOnceItHatched()
        {
            Start();
            Command(DemoCommandKind.BoardOpened);
            Hatch(KaijuState.Berserk);
            Assert.AreEqual(GuideStep.Hatch, At(15), "hatched from the board while the first goal was up");
            Assert.AreEqual(0, _g.Warnings);
            Assert.AreEqual(GuideStep.None, At(36));
            Assert.AreEqual(GuideStep.None, At(80));
        }

        [Test]
        public void WhatSomebodyElseDoesDoesNotCount()
        {
            Start(ClassId.Builder);
            At(7);
            World.PushEvent(_w, SimEventType.WallBuilt, 1, -1, 0, 0, 3);
            Assert.AreEqual(GuideStep.Wall, At(8));
        }

        // ---- the next matches

        /// <summary>The fault of Dec 31: the owner had played, so the next player got no guide at all.</summary>
        [Test]
        public void EveryMatchIsGuidedAndOnlyWhatHeHasDoneInTwoMatchesIsPassedOver()
        {
            var m = new GuideMemory();
            for (int match = 1; match <= 3; match++)
            {
                Start(ClassId.Builder, m);
                Assert.AreEqual(GuideStep.Quiet, At(1));
                Assert.AreEqual(GuideStep.Who, At(3), "always: the next player may hold the controller");
                GuideStep s = At(6);
                if (match == 3)
                {
                    Assert.AreEqual(GuideStep.Follow, s, "the wall he can do; the hill he never stood on");
                    break;
                }
                Assert.AreEqual(GuideStep.Wall, s, "match " + match);
                Happens(SimEventType.WallBuilt, 3);
                At(8);
                Happens(SimEventType.Terraform, Terraform.Placed);
                Happens(SimEventType.Topple, Topple.Ramp);
                At(9);
            }
            m.Forget();
            Start(ClassId.Builder, m);
            Assert.AreEqual(GuideStep.Wall, At(6), "back from the title everything is said again");
            Start(ClassId.Farmer, m);
            Assert.AreEqual(GuideStep.Bush, At(6));
        }

        // ---- is each first job a fair one?

        /// <summary>A player who walks the way the mark shows and does what the line says. The plan's pass mark is 30 s from the
        /// start of the job, its kill mark 45 s. The Healer waits for a hurt friend, so nobody promises him a time.</summary>
        [TestCase(ClassId.Warrior, 1)]
        [TestCase(ClassId.Warrior, 2)]
        [TestCase(ClassId.Warrior, 3)]
        [TestCase(ClassId.Farmer, 1)]
        [TestCase(ClassId.Farmer, 2)]
        [TestCase(ClassId.Farmer, 3)]
        [TestCase(ClassId.Miner, 1)]
        [TestCase(ClassId.Miner, 2)]
        [TestCase(ClassId.Miner, 3)]
        [TestCase(ClassId.Demolitions, 1)]
        [TestCase(ClassId.Demolitions, 2)]
        [TestCase(ClassId.Demolitions, 3)]
        [TestCase(ClassId.Builder, 1)]
        [TestCase(ClassId.Builder, 2)]
        [TestCase(ClassId.Builder, 3)]
        [TestCase(ClassId.Healer, 1)]
        [TestCase(ClassId.Healer, 2)]
        [TestCase(ClassId.Healer, 3)]
        public void EveryFirstJobCanBeDoneWhereItsMarkIs(ClassId cls, int seed)
        {
            Start(cls, null, seed);
            InputFrame keys = DemoKit.Still();
            FlowField way = null;
            double doneAt = -1, from = -1, stacked = -1;
            string path = "";
            GuideStep was = GuideStep.None;
            DemoKit.Run(_w, 100 * Hz, keys, w =>
            {
                w.Actors[0].Hp = w.Actors[0].MaxHp;
                _g.Tick(w, 0);
                if (_g.Step != was) { was = _g.Step; path += $" {was} {w.Match.Time:F0}"; }
                if (doneAt < 0 && _g.JobsDone > 0) doneAt = w.Match.Time;
                if (stacked < 0 && doneAt > 0 && !_g.OnTheJob) stacked = w.Match.Time;
                keys.MoveX = keys.MoveZ = 0;
                keys.Terraform = keys.Interact = keys.Attack = keys.TerraformSwitch = false;
                if (!_g.OnTheJob && _g.Step != GuideStep.Throw) return;
                bool egg = _g.Step == GuideStep.Throw;
                double x = w.Map.Shrine.X, z = w.Map.Shrine.Z;
                if (!egg && !_g.Ground(w, 0, out x, out z)) return;
                double dx = x - w.X[0], dz = z - w.Z[0], d = Math.Sqrt(dx * dx + dz * dz);
                if (from < 0) from = d;
                double near = egg ? 2.6 : cls == ClassId.Warrior ? 0.5 : cls == ClassId.Farmer ? 1.5 : cls == ClassId.Miner ? 2 : cls == ClassId.Demolitions ? 4.5 : cls == ClassId.Healer ? 2 : 1.9;
                keys.AimX = x;
                keys.AimZ = z;
                bool tap = w.Tick % 12 < 3;
                if (d > near)
                {
                    way = FlowField.ComputeFlowField(w.Map, Beside(w, x, z), way);
                    if (d < 1.5 || !FlowField.SampleFlowDir(way, w.Map, w.X[0], w.Z[0], out double mx, out double mz)) { mx = dx / d; mz = dz / d; }
                    keys.MoveX = mx;
                    keys.MoveZ = mz;
                    return;
                }
                if (egg || _g.Step == GuideStep.Bush) keys.Interact = true;
                else if (_g.Step == GuideStep.Heal) keys.Attack = tap;
                else if (_g.Step == GuideStep.PutBack && Terraform.ModeOf(w, 0) != TerraformMode.Place) keys.TerraformSwitch = tap && w.Tick % 12 == 0;
                else if (_g.Step != GuideStep.Friends && _g.Step != GuideStep.Crown) keys.Terraform = tap;
            });
            Console.WriteLine($"[first job] {cls} seed {seed}: {from:F0} u to the mark, job done {doneAt - 6:F0} s after its line, all lines over at {stacked:F0} s;{path}");
            if (cls == ClassId.Healer) return;
            Assert.Greater(doneAt, 0, cls + " never finished:" + path);
            Assert.Less(doneAt - 6, 45, cls + " took too long:" + path);
        }

        static List<PointXZ> Beside(World w, double x, double z)
        {
            var l = new List<PointXZ>();
            for (int oz = -1; oz <= 1; oz++)
                for (int ox = -1; ox <= 1; ox++)
                    if ((ox != 0 || oz != 0) && MapGrid.IsWalkable(w.Map, (int)x + ox, (int)z + oz)) l.Add(new PointXZ(x + ox, z + oz));
            return l;
        }

        // ---- where

        [Test]
        public void AWarriorReallyCountsDoubleOnTheHill()
        {
            _w = DemoKit.Sandbox();
            Assert.AreEqual(2, MechRules.HillWeight(_w, 0));
        }

        [Test]
        public void TheHillIsShown()
        {
            Start(ClassId.Builder);
            At(6);
            Assert.AreEqual(GuideStep.Follow, At(56));
            Assert.IsFalse(_g.Place(_w, 0, out _, out _), "the crown is on screen all match");
            Assert.IsTrue(_g.Ground(_w, 0, out double x, out double z));
            double dx = x - _w.Map.Hill.X, dz = z - _w.Map.Hill.Z;
            Assert.AreEqual(_w.Config.Hill.Radius - 1, Math.Sqrt(dx * dx + dz * dz), 1e-6, "just inside the ring, on his side");
        }

        [TestCase(ClassId.Warrior)]
        [TestCase(ClassId.Farmer)]
        [TestCase(ClassId.Miner)]
        [TestCase(ClassId.Demolitions)]
        [TestCase(ClassId.Builder)]
        [TestCase(ClassId.Healer)]
        public void ItReadsTheMatchAndNeverChangesIt(ClassId cls)
        {
            World a = DemoKit.Sandbox(cls: cls), b = DemoKit.Sandbox(cls: cls);
            var g = new GuidedMatch();
            g.Begin(a, new GuideMemory());
            DemoKit.Run(a, 20 * Hz, null, w => { g.Tick(w, 0); g.Ground(w, 0, out _, out _); });
            DemoKit.Run(b, 20 * Hz);
            Assert.AreEqual(CriticalMass.Net.StateHash.Of(b), CriticalMass.Net.StateHash.Of(a));
        }
    }
}
