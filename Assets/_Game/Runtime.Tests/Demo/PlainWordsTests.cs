using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>What three people who had never seen the game did not find out: what a point is, what the bulbs are for, what comes out of the egg. Every line is held against the match.</summary>
    public sealed class PlainWordsTests
    {
        const float Dt = 0.02f;
        const string Feed = "Hold E at biomass to pick it up, then feed the egg", Other = "the line that was there";

        static World Demo(int seed = 7, ClassId cls = ClassId.Warrior, TeamId team = TeamId.Azure)
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            return World.CreateWorld(new WorldOptions { Config = cfg, Seed = seed, TeamSize = DemoRules.TeamSize(cfg), HumanTeam = team, HumanClass = cls });
        }

        static HudState Calm(ClassId c = ClassId.Warrior, TeamId t = TeamId.Azure) => new HudState
        {
            HasPlayer = true, Alive = true, Hp = 100, MaxHp = 100, Cls = c, Team = t, Hill = HillState.Neutral, Kaiju = KaijuState.Egg, UntilHatch = 200, KaijuBlocksHill = -1, ClockRemaining = 440,
        };

        // ---------------------------------------------------------------- what a point is

        [Test]
        public void TheFirstPointSaysOnceWhatAPointIs([Values] TeamId mine)
        {
            World w = Demo();
            HudState s = Calm(ClassId.Warrior, mine);
            var f = new FirstLines();
            string Now(HillState h, int azure, int crimson) { w.Tick++; w.Match.HillState = s.Hill = h; s.ScoreAzure = azure; s.ScoreCrimson = crimson; return f.Step(w, s, Other, true, 5, Dt); }
            string Side(TeamId t) => mine == t ? FirstLines.OurPoints : Other;   // round 2: only his own, on the hill
            Assert.AreEqual(Other, Now(HillState.Azure, 0, 0), "no point has fallen");
            Assert.AreEqual(Side(TeamId.Azure), Now(HillState.Azure, 1, 0));
            Assert.AreEqual(Side(TeamId.Crimson), Now(HillState.Crimson, 1, 0), "only when it is true for him");
            Assert.AreEqual(Other, Now(HillState.Contested, 1, 0), "nobody wins one now");
            s.KaijuBlocksHill = 0;
            Assert.AreEqual(Other, Now(HillState.Azure, 1, 0), "its own kaiju stands in the way");
            s.KaijuBlocksHill = -1;
            s.Wins = true;
            Assert.AreEqual(Other, Now(HillState.Azure, 1, 0), "first what wins");
            s.Wins = false;
            int frames = 2;
            HillState his = mine == TeamId.Azure ? HillState.Azure : HillState.Crimson;
            while (Now(his, 2, 0) != Other && frames < 10000) frames++;
            Assert.AreEqual(FirstLines.ScoreFor, frames * Dt, 0.1f, "long enough to read, and not longer");
            for (int i = 0; i < 200; i++) Assert.AreEqual(Other, Now(his, 3, 0), "once in a match");
        }

        // ---------------------------------------------------------------- the egg

        [Test]
        public void EveryClassHearsOfTheEggOnceHeKnowsTheHillAndNeverInAFight([Values] ClassId c, [Values] TeamId mine)
        {
            World w = Demo();
            HudState s = Calm(c, mine);
            var f = new FirstLines { FeedLine = Feed };
            string Now(double time, double onHill = 4) { w.Tick++; w.Match.Time = time; return f.Step(w, s, Other, true, onHill, Dt); }
            Assert.AreEqual(Other, Now(20), "the hill first");
            Assert.AreEqual(Other, Now(FirstLines.HillFirst + 1, 0), "he has not been there");
            s.InAFight = true;
            Assert.AreEqual(Other, Now(35));
            s.InAFight = false;
            var said = new List<string>();
            var time = new Dictionary<string, float>();
            for (int i = 0; i < 2000; i++)
            {
                s.InAFight = i % 100 > 90;   // somebody runs past
                string line = Now(36 + i * Dt);
                if (s.InAFight) { Assert.AreEqual(Other, line); continue; }
                if (line == Other) break;
                if (said.Count == 0 || said[said.Count - 1] != line) said.Add(line);
                time[line] = (time.TryGetValue(line, out float t) ? t : 0f) + Dt;
            }
            CollectionAssert.AreEqual(new[] { Feed }, said, "the calm time shows where biomass is; the egg beat waits for his first pick-up");
            foreach (string line in said) Assert.GreaterOrEqual(time[line], FirstLines.NewsFor - 0.1f, line);
            StringAssert.DoesNotContain(mine.ToString(), FirstLines.EggBeat);
            Assert.AreEqual(Other, Now(100), "once in a match");
            w.Tick = 0;   // the next match, and the one after it
            Assert.AreEqual(Feed, Now(40));
            for (int i = 0; i < 2000; i++) Now(41);
            w.Tick = 0;
            Assert.AreEqual(Other, Now(40), "he knows it");
            f.Forget();
            Assert.AreEqual(Feed, Now(40), "the next player does not");
        }

        [Test]
        public void TheEggIsNotExplainedWhenItIsOfNoUse()
        {
            World w = Demo();
            void Silent(string why, Action<HudState> change, double time = 60)
            {
                HudState s = Calm();
                change(s);
                w.Tick++;
                w.Match.Time = time;
                Assert.AreEqual(Other, new FirstLines { FeedLine = Feed }.Step(w, s, Other, true, 9, Dt), why);
            }
            Silent("it has hatched", s => s.Hatched = true);
            Silent("it will hatch wild whatever he brings", s => s.BerserkLocked = true);
            Silent("no bulb has anything left", s => s.NoBulb = true);
            Silent("too late to walk there", s => s.UntilHatch = DemoHudWords.TooLateToFeed - 1);
            Silent("he has some: his line says where to", s => s.CarryAmount = 2);
            Silent("he is knocked out", s => s.Alive = false);
            Silent("a kaiju is near", s => s.KaijuNear = true);
            Silent("the first half minute", s => { }, 12);
            Assert.AreEqual(Other, new FirstLines().Step(w, Calm(), Other, false, 9, Dt), "the line is taken");
        }

        /// <summary>A real match from its first tick, for every class: each line is true in the very tick it stands there, and each of them comes.</summary>
        [Test]
        public void InARealMatchEveryLineIsTrueAndComesEarly([Values] ClassId cls, [Values] TeamId mine)
        {
            World w = Demo(11, cls, mine);
            var s = new HudState();
            var f = new FirstLines { FeedLine = Feed };
            InputFrame scratch = SimInput.EmptyInput();
            float dt = (float)(1 / (double)w.Config.SimHz);
            var first = new Dictionary<string, double>();
            bool fed = false, due = false;
            int head = w.EventHead;
            while (!w.Match.Hatched && w.Match.Time < 200)
            {
                MatchTick.Advance(w, null, scratch);
                for (; head < w.EventHead; head++) { SimEvent e = w.Events[head % World.EventCapacity]; fed |= e.Type == SimEventType.DeliverBiomass && e.A == 0; }
                HudBinder.Read(w, 0, s);
                s.HasFed = fed;
                s.Wins = DemoHudWords.WinsNow(w.Match.Time, false);
                due |= FirstLines.FreeForPoints(s) && s.Hill == w.Match.HillState && FirstLines.Points(s) != null;   // his team scores and he is on the hill himself
                string line = f.Step(w, s, Other, true, w.Actors[0].HillSeconds, dt);
                Assert.AreEqual(due, first.ContainsKey("points") || line == FirstLines.OurPoints, "what a point is comes the moment it is true for him, and not before");
                if (line == Other) continue;
                Assert.IsNull(GoalCheck.Impossible(line, GoalFacts.Of(w, 0)), line + " at " + w.Match.Time);
                if (!line.Contains("point")) Assert.IsFalse(s.InAFight, line);
                string key = line.Contains("point") ? "points" : line == FirstLines.EggBeat ? "beat" : line == Feed ? "feed" : "other";
                if (!first.ContainsKey(key)) first[key] = w.Match.Time;
            }
            string all = cls + " " + mine + ":";
            foreach (KeyValuePair<string, double> k in first) all += " " + k.Key + " " + k.Value.ToString("0");
            TestContext.WriteLine(all + (fed ? ", fed" : ""));
            Assert.IsTrue(first.ContainsKey("feed") || first.ContainsKey("beat") || fed || w.Actors[0].CarryAmount > 0, all);
        }

        [Test]
        public void TheTruthOfTheNewLinesIsChecked()
        {
            var f = new GoalFacts { Team = TeamId.Azure, Alive = true, Egg = true, BushLeft = true, Kaiju = KaijuState.Egg, Hill = HillState.Azure };
            Assert.IsNull(GoalCheck.Impossible(FirstLines.OurPoints, f));
            Assert.IsNotNull(GoalCheck.Impossible("Crimson holds the hill: 1 point a second", f));
            f.Hill = HillState.Contested;
            Assert.IsNotNull(GoalCheck.Impossible(FirstLines.OurPoints, f));
            Assert.IsNull(GoalCheck.Impossible(FirstLines.EggBeat, f));
            Assert.IsNotNull(GoalCheck.Impossible(DemoHudWords.BulbsAre, f), "empty hands");
            f.Carry = CarryKind.Biomass; f.Load = 2;
            Assert.IsNull(GoalCheck.Impossible(DemoHudWords.BulbsAre, f));
            f.Egg = false;
            foreach (string line in new[] { DemoHudWords.BulbsAre, FirstLines.EggBeat }) Assert.IsNotNull(GoalCheck.Impossible(line, f), line);
        }

        /// <summary>The Farmer's own line leads him to the egg before he hears what sleeps in it: he learns it when he has fed it.</summary>
        [Test]
        public void WhoFedItFirstLearnsOnceWhatHeFed([Values] bool heard)
        {
            World w = Demo(7, ClassId.Farmer);
            HudState s = Calm(ClassId.Farmer);
            var f = new FirstLines { FeedLine = Feed };
            string Now(double time = 60) { w.Tick++; w.Match.Time = time; return f.Step(w, s, Other, true, 3, Dt); }
            if (heard) for (int i = 0; i < 2000; i++) Now();
            if (heard)   // he had it in his arms in peace: the egg's sentence first, then his own line says where to
            {
                s.CarryAmount = 3; s.Carry = CarryKind.Biomass;
                int beat = 0;
                while (Now() == FirstLines.EggBeat && beat < 5000) beat++;
                Assert.AreEqual(FirstLines.NewsFor, beat * Dt, 0.1f);
                Assert.AreEqual(Other, Now(), "his line says where to");
            }
            s.CarryAmount = 0; s.Carry = CarryKind.None; s.HasFed = true;
            s.InAFight = true;
            Assert.AreEqual(Other, Now(), "not in a fight");
            s.InAFight = false;
            int frames = 0;
            while (Now() == FirstLines.YouFed && frames < 5000) frames++;
            Assert.AreEqual(heard ? 0 : FirstLines.FedFor, frames * Dt, 0.1f);
            w.Tick = 0;
            Assert.AreEqual(Other, Now(), "nor in the next match");
            f.Forget();
            s.Hatched = true;
            Assert.AreEqual(Other, Now(), "it is no egg any more");
            s.Hatched = false;
            Assert.AreEqual(FirstLines.YouFed, Now(), "another player");
            s.BerserkLocked = true;
            Assert.AreEqual(Other, Now(), "it will fight for nobody");
        }

        // ---------------------------------------------------------------- one word for one thing

        [Test]
        public void TheFirstLoadTiesTheTwoWordsTogether()
        {
            HudState s = Calm();
            s.Carry = CarryKind.Biomass; s.CarryAmount = 1; s.NewToFood = true;
            Assert.AreEqual(DemoHudWords.BulbsAre, DemoHudWords.Line(GuideStep.None, s));
            StringAssert.Contains(DemoHudWords.Carrying.ToLowerInvariant(), DemoHudWords.BulbsAre, "the box beside it says the same word");
            s.NewToFood = false;
            Assert.AreEqual(DemoHudWords.TakeToTheEgg, DemoHudWords.Line(GuideStep.None, s));
        }

        [Test]
        public void NoNewWordIsLongerThanTheOneItTookThePlaceOf()
        {
            void Shorter(string now, string was) => Assert.LessOrEqual(now.Length, was.Length, now);
            Shorter(DemoHudWords.HatchesIn, "Hatches in");
            Shorter(DemoHudWords.Carrying, "Carrying");
            Shorter(DemoHudWords.MuchSlower, "Much slower");
            Shorter(DemoHudWords.Slower, "Much slower");
            Shorter(DemoHudWords.WildMeans, "At 100% it fights all");
            Shorter(DemoHudWords.BulbsAre, "Take your biomass to the egg so it joins your team");
            Shorter(SelfNews.ShieldDown(7), "Shield used up. It is back in 7 seconds");
            Shorter(JuvenileHud.BackWords("F5", false), "F5: back to you");
            Assert.AreEqual("View twice: back to you", JuvenileHud.BackWords("View", true));
        }

        // ---------------------------------------------------------------- the hill, while he stands on it

        /// <summary>"Go to the hill 2 m" stood there for somebody in the ring.</summary>
        [Test]
        public void InTheRingNobodyIsSentToTheHill([Values] ClassId cls)
        {
            World w = Demo(3, cls);
            w.Match.Time = 60;
            var s = new HudState();
            double r = w.Config.Hill.Radius;
            for (int i = 0; i < 720; i++)
            {
                double a = i * Math.PI / 90, d = (i % 7 + 0.9) / 7 * r;
                w.X[0] = w.Map.Hill.X + Math.Cos(a) * d; w.Z[0] = w.Map.Hill.Z + Math.Sin(a) * d;
                if (i % 3 == 0) { w.X[0] = w.Map.Hill.X + Math.Cos(a) * (r + 3); w.Z[0] = w.Map.Hill.Z + Math.Sin(a) * (r + 3); HudBinder.Read(w, 0, s); continue; }   // in and out
                HudBinder.Read(w, 0, s);
                if (!Hill.Inside(w, 0)) continue;
                Assert.IsFalse(s.OffHill || s.BesideHill, "metres only belong to somebody who is away, at " + d);
                foreach (HillState h in Enum.GetValues(typeof(HillState))) { s.Hill = h; Assert.IsFalse(DemoHudWords.LeadsToTheHill(DemoHudWords.Goal(h, s.Team, false, s.OffHill || s.BesideHill))); }
            }
        }

        // ---------------------------------------------------------------- the classes after the first knock-out

        [Test]
        public void TheRowOfClassesStaysUntilHePlays()
        {
            var f = new InputFrame();
            Assert.IsFalse(KnockedOutWords.Plays(f, false), "he reads");
            f.AimX = 5;
            Assert.IsFalse(KnockedOutWords.Plays(f, false), "the mouse on its way to a face");
            f.Attack = true;
            Assert.IsFalse(KnockedOutWords.Plays(f, true), "a click on a face");
            Assert.IsTrue(KnockedOutWords.Plays(f, false));
            foreach (Action<InputFrame> act in new Action<InputFrame>[] { i => i.MoveX = 1, i => i.MoveZ = -0.5, i => i.Ability = true, i => i.Interact = true, i => i.Terraform = true, i => i.Jump = true, i => i.Dodge = true, i => i.Guard = true })
            {
                var g = new InputFrame();
                act(g);
                Assert.IsTrue(KnockedOutWords.Plays(g, true));
            }
        }

        /// <summary>The row hides his health card and a click on a face is a choice: so it goes when he is hurt or an enemy comes.</summary>
        [Test]
        public void TheRowOfClassesGoesWhenThereIsTrouble()
        {
            World w = Demo();
            Actor me = w.Actors[0];
            int foe = -1, friend = -1;
            for (int i = 1; i < w.ActorCount; i++)
            {
                w.X[i] = w.X[0] + 60; w.Z[i] = w.Z[0];
                if (!w.Actors[i].Alive) continue;
                if (w.Actors[i].Team != me.Team) foe = i; else friend = i;
            }
            double hp = me.Hp;
            Assert.IsFalse(KnockedOutWords.Trouble(w, 0, hp), "nobody near: he reads");
            w.X[friend] = w.X[0] + 1;
            Assert.IsFalse(KnockedOutWords.Trouble(w, 0, hp), "a friend beside him");
            w.X[foe] = w.X[0] + KnockedOutWords.EnemyNear - 0.5;
            Assert.IsTrue(KnockedOutWords.Trouble(w, 0, hp), "an enemy near");
            w.Actors[foe].Alive = false;
            Assert.IsFalse(KnockedOutWords.Trouble(w, 0, hp), "he is knocked out himself");
            me.Hp = hp - 5;
            Assert.IsTrue(KnockedOutWords.Trouble(w, 0, hp), "hurt from afar");
        }

        /// <summary>A pause in the count closes the page; back from it, the page is the same knock-out's, with its reading time and its pick.</summary>
        [Test]
        public void APauseInTheCountKeepsTheSameKnockOut()
        {
            Assert.IsTrue(ClassSelect.SameKnockOut(true, 1, 1, 400, 400), "opened again on the tick it closed");
            Assert.IsTrue(ClassSelect.SameKnockOut(true, 1, 1, 460, 400), "opened again after the pause");
            Assert.IsFalse(ClassSelect.SameKnockOut(true, 2, 1, 900, 400), "knocked out again: a new knock-out");
            Assert.IsFalse(ClassSelect.SameKnockOut(false, 1, 1, 460, 400), "another match");
            Assert.IsFalse(ClassSelect.SameKnockOut(true, 1, 1, 120, 400), "the match started again");
            Assert.IsFalse(ClassSelect.SameKnockOut(false, 0, 0, 0, 0), "the first page of all");
        }

        /// <summary>The rules take a class from somebody who is knocked out, and from nobody who stands: so the row says "next time".</summary>
        [Test]
        public void AClassPickedWhileHeStandsIsForTheNextTime()
        {
            World w = Demo();
            Assert.IsFalse(Respawn.RequestClassChange(w, 0, ClassId.Healer));
            Assert.IsNull(w.Actors[0].PendingClass);
            w.Actors[0].Alive = false;
            Assert.IsTrue(Respawn.RequestClassChange(w, 0, ClassId.Healer));
            StringAssert.Contains("next time", KnockedOutWords.ForNext);
        }

        /// <summary>Every class whose dig key has a wait shows it on the card, with the seconds the refusal gives; the others have none.</summary>
        [Test]
        public void TheWaitOfTheDigKeyIsKnownForEveryClassThatHasOne()
        {
            World w = Demo();
            Actor a = w.Actors[0];
            int ticks = (int)(2.5 * w.Config.SimHz);
            w.Demolitions.TntReadyTick[0] = w.Healer.PurifyReadyTick[0] = w.Tick + ticks;
            foreach (ClassId cls in ClassIds.All)
            {
                a.Cls = cls;
                bool waits = cls == ClassId.Demolitions || cls == ClassId.Healer;
                Assert.AreEqual(waits ? CriticalMass.Runtime.Flow.MatchSpeed.ToReal(2.5) : 0, DigKeyWait.Seconds(w, 0), 1e-3, cls.ToString());
            }
            a.Cls = ClassId.Demolitions;
            a.Alive = false;
            Assert.AreEqual(0, DigKeyWait.Seconds(w, 0), "knocked out: no count");
            a.Alive = true;
            w.Demolitions.TntReadyTick[0] = w.Tick;
            Assert.AreEqual(0, DigKeyWait.Seconds(w, 0));
        }

        /// <summary>A click on a face said "Next life" and he came back as his old class; the key beside it changed him at once. In a sandbox match both
        /// do what the key did, whether he is down or stands again.</summary>
        [Test]
        public void AClickOnAFaceDoesWhatItsKeyDoes([Values] bool down)
        {
            World w = Demo();
            Actor a = w.Actors[0];
            Assert.AreNotEqual(ClassId.Demolitions, a.Cls);
            if (down)
            {
                a.Alive = false;
                a.Hp = 0;
                a.RespawnIn = 4;
            }
            Assert.IsTrue(ClassSelect.AtOnce(w, ClassId.Demolitions));
            SimStep.Step(w);
            Assert.IsTrue(a.Alive);
            Assert.AreEqual(ClassId.Demolitions, a.Cls);
            StringAssert.DoesNotContain("next time", KnockedOutWords.ForNow);

            World match = World.CreateWorld(new WorldOptions { Config = GameConfig.CreateDefault(), Seed = 7, TeamSize = 2 });
            Assert.IsFalse(ClassSelect.AtOnce(match, ClassId.Demolitions), "another match has no such command: there the pick waits");
        }

        // ---------------------------------------------------------------- -findMe

        [Test]
        public void HeStandsOutInACrowdAndOnlyThere()
        {
            Assert.IsFalse(FindMe.Default, "the owners have not said yes");
            CollectionAssert.DoesNotContain(FilmLooks.Approved, FilmLooks.Me);
            World w = Demo();
            for (int i = 1; i < w.ActorCount; i++) w.Actors[i].Alive = false;
            void At(int i, double away) { w.Actors[i].Alive = true; w.X[i] = w.X[0] + away; w.Z[i] = w.Z[0]; }
            At(1, 1); At(2, -2);
            Assert.IsFalse(FindMe.InACrowd(w, 0, false), "three");
            At(3, 3);
            Assert.IsTrue(FindMe.InACrowd(w, 0, false), "four");
            At(3, 4);
            Assert.IsFalse(FindMe.InACrowd(w, 0, false));
            Assert.IsTrue(FindMe.InACrowd(w, 0, true), "it lets go later, so it does not come and go");
            At(3, 5);
            Assert.IsFalse(FindMe.InACrowd(w, 0, true));
            At(3, 1);
            w.Actors[0].Alive = false;
            Assert.IsFalse(FindMe.InACrowd(w, 0, true));

            float share = 0f, last = 0f;
            for (float t = 0f; t < 1f; t += Dt) { share = FindMe.Ease(share, true, Dt); Assert.GreaterOrEqual(share, last); last = share; }
            Assert.AreEqual(1f, share);
            for (float t = 0f; t < 1f; t += Dt) { share = FindMe.Ease(share, false, Dt); Assert.LessOrEqual(share, last); last = share; }
            Assert.AreEqual(0f, share);
            Assert.AreEqual(1f, FindMe.Ring(0f), "as it is without a crowd");
            Assert.AreEqual(0.8f, FindMe.Sign(0.8f, 0f));
            Assert.Greater(FindMe.Sign(0.8f, 1f), 1f);
        }
    
        /// <summary>Round 2: beat two of the first sentence comes at his first pick-up, stands NewsFor, and once.</summary>
        [Test]
        public void TheEggBeatComesAtTheFirstPickUp()
        {
            World w = Demo();
            HudState s = Calm();
            var f = new FirstLines();
            s.Carry = CarryKind.Biomass; s.CarryAmount = 3;
            Assert.IsTrue(FirstLines.BeatNow(s));
            float t = 0f;
            while (f.Step(w, s, Other, true, 4, Dt) == FirstLines.EggBeat && t < 60f) { w.Tick++; t += Dt; }
            Assert.AreEqual(FirstLines.NewsFor, t, 0.1f, "long enough to read");
            for (int i = 0; i < 200; i++) Assert.AreNotEqual(FirstLines.EggBeat, f.Step(w, s, Other, true, 4, Dt), "once");
            s.InAFight = true;
            Assert.IsFalse(FirstLines.BeatNow(s), "not in a fight");
        }

        /// <summary>Three classes, item f: the line that says what biomass is stands 3 s; a fight or a knock-out may still take it.</summary>
        [Test]
        public void BiomassLineStandsThreeSeconds()
        {
            HudState s = Calm();
            string line = GoalHold.BiomassIs + ". Hold E at one";
            Assert.IsTrue(GoalHold.MustStand(line, 1f, s), "1 s is too short to read it");
            Assert.IsFalse(GoalHold.MustStand(line, GoalHold.LeastSeconds + 0.1f, s));
            Assert.IsFalse(GoalHold.MustStand("Go to the hill", 1f, s), "only that line");
            s.InAFight = true;
            Assert.IsFalse(GoalHold.MustStand(line, 1f, s), "a fight takes it");
            Assert.AreEqual(3f, GoalHold.LeastSeconds);
        }

        /// <summary>Three classes, items c and d: no TNT hint once he has laid a plate or thrown; the TNT hint is louder than the news that he is back.</summary>
        [Test]
        public void TntHintComesFirstAndOnlyBeforeHisKit()
        {
            Assert.IsTrue(CriticalMass.Runtime.View.B17.MovesHelp.TntHintDue(true, false, false));
            Assert.IsFalse(CriticalMass.Runtime.View.B17.MovesHelp.TntHintDue(true, false, true), "he laid a plate: too late");
            Assert.IsFalse(CriticalMass.Runtime.View.B17.MovesHelp.TntHintDue(false, false, false));
            Assert.Greater(CriticalMass.Runtime.View.B17.MovesHelp.HintLevel(CriticalMass.Runtime.View.B17.MovesHelp.Verb.Tnt), Urgency.Tip, "the back line (a Tip) waits its turn");
            Assert.AreEqual(Urgency.Tip, CriticalMass.Runtime.View.B17.MovesHelp.HintLevel(CriticalMass.Runtime.View.B17.MovesHelp.Verb.Glide));
        }

    }
}
