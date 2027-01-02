using System;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Mechanics;
using CriticalMass.Runtime.View;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The words are as right the second time as the first. They are asked the way the HUD asks: only while they can matter, so nothing sees a moment end.</summary>
    public sealed class SecondTimeTests
    {
        static World Demo(int seed = 7, ClassId cls = ClassId.Warrior)
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            return World.CreateWorld(new WorldOptions { Config = cfg, Seed = seed, TeamSize = DemoRules.TeamSize(cfg), HumanTeam = TeamId.Azure, HumanClass = cls });
        }

        // ---------------------------------------------------------------- the stomp

        [SetUp] public void TheSlamsOfMyOwnSideSpareMe() => HitLooks2.Set(true);
        [TearDown] public void Back() => HitLooks2.ResetForTests();

        /// <summary>Only the player and the other side's kaiju, which does nothing by itself.</summary>
        static World WithKaiju(KaijuState kaiju = KaijuState.Crimson)
        {
            World w = Demo();
            for (int i = 1; i < w.ActorCount; i++) { w.Actors[i].Alive = false; w.Actors[i].RespawnIn = 1000; }
            w.Match.Hatched = true;
            w.Match.Time = w.Config.HatchSeconds + 30;
            w.Kaiju.State = kaiju;
            w.Kaiju.Hp = w.Kaiju.MaxHp;
            return w;
        }

        static void Begin(World w)
        {
            Kaiju k = w.Kaiju;
            k.X = k.TelegraphX = JsMath.F32(w.Map.Hill.X);
            k.Z = k.TelegraphZ = JsMath.F32(w.Map.Hill.Z);
            k.KoIn = k.MeleeWindupIn = 0;
            k.MeleeCd = k.SlamCd = 1000;
            k.TelegraphIn = w.Dur.SlamTelegraph / w.Config.SimHz;
            w.X[0] = w.PrevX[0] = JsMath.F32(k.X + 2.6);
            w.Z[0] = w.PrevZ[0] = k.Z;
            w.Actors[0].Hp = w.Actors[0].MaxHp;
        }

        static void Wait(World w, StompCue cue, int ticks)
        {
            for (int t = 0; t < ticks; t++)
            {
                w.Kaiju.MeleeCd = w.Kaiju.SlamCd = 1000;
                MechanicsHud.StompWords(cue, w, 0);
                MatchTick.Advance(w, Still(), SimInput.EmptyInput());
            }
        }

        static InputFrame Still() { InputFrame f = SimInput.EmptyInput(); f.AimX = f.AimZ = double.NaN; return f; }

        /// <summary>Plays the stomp that has begun, until the blow or for so many ticks after the words, and obeys a quarter of a second after them.</summary>
        static void Obey(World w, StompCue cue, string which, int breakAfter = int.MaxValue)
        {
            Assert.AreEqual(StompCall.GetReady, MechanicsHud.StompWords(cue, w, 0), which + ": first he is told to get ready");
            InputFrame f = Still();
            int said = -1, react = (int)Math.Ceiling(0.25 * w.Config.SimHz * w.Dur.Pace);
            double hp = w.Actors[0].Hp;
            for (int t = 0; StompCue.TicksToBlow(w) > 0; t++)
            {
                if (MechanicsHud.StompWords(cue, w, 0) == StompCall.JumpNow && said < 0) said = t;
                if (said >= 0 && t - said >= breakAfter) return;
                f.Jump = said >= 0 && t == said + react;
                MatchTick.Advance(w, f, SimInput.EmptyInput());
            }
            Assert.GreaterOrEqual(said, 0, which + ": the words came (air " + w.Actors[0].AirLen + ", stands up " + w.Actors[0].StandUp + ", stun " + w.Actors[0].HitStunTicks + ", at " + (w.X[0] - w.Kaiju.X) + ")");
            Assert.AreEqual(hp, w.Actors[0].Hp, 1e-9, which + ": he obeyed");
        }

        [Test]
        public void EveryStompInARowIsCalledLikeTheFirst()
        {
            World w = WithKaiju();
            var cue = new StompCue();
            for (int n = 1; n <= 5; n++)
            {
                Begin(w);
                Obey(w, cue, "stomp " + n);
                Wait(w, cue, 20 * n);
            }
        }

        [Test]
        public void AfterAStompThatWasBrokenOffTheNextOneIsCalledRight([Values] bool heWasOut)
        {
            World w = WithKaiju();
            var cue = new StompCue();
            Begin(w);
            Obey(w, cue, "the one that is broken off", 2);
            Assert.Greater(StompCue.TicksToBlow(w), 0, "in the middle of it");
            if (heWasOut) { w.Actors[0].Alive = false; w.Actors[0].RespawnIn = 1; }
            else { w.Kaiju.TelegraphIn = 0; w.Kaiju.KoIn = 1; }
            MatchTick.Advance(w, Still(), SimInput.EmptyInput());
            Assert.AreEqual(StompCall.None, MechanicsHud.StompWords(cue, w, 0));
            w.Kaiju.TelegraphIn = 0;
            Wait(w, cue, 4 * (int)w.Config.SimHz);   // he comes back, and his protection ends
            Assert.IsTrue(w.Actors[0].Alive);
            Begin(w);
            Obey(w, cue, "the next one");
        }

        [Test]
        public void TwoKaijuOneAfterTheOtherAreTwoStomps()
        {
            World a = WithKaiju(), b = WithKaiju(KaijuState.Berserk);
            var cue = new StompCue();
            Begin(a);
            Begin(b);
            Obey(a, cue, "the first kaiju", 2);
            while (StompCue.TicksToBlow(b) > StompCue.TicksToBlow(a)) MatchTick.Advance(b, Still(), SimInput.EmptyInput());
            Assert.AreEqual(a.Tick, b.Tick, "they land in the same tick of two matches");
            World c = WithKaiju();
            c.Tick = a.Tick - 1;
            Begin(c);
            Obey(c, cue, "another match");
            b.Kaiju.TelegraphIn = 0;
            b.Actors[0].Alive = true;
            Begin(b);
            Obey(b, cue, "a wild one");
        }

        /// <summary>"Stomp! Get ready" stood for 0.2 seconds, because "Stunned" had the chip before and after it.</summary>
        [Test]
        public void StunnedNeverTakesTheChipFromAStomp()
        {
            World w = WithKaiju();
            var cue = new StompCue();
            Begin(w);
            w.Actors[0].HitStunTicks = w.Actors[0].HitStunLen = 8;
            Assert.AreEqual(StompCall.GetReady, MechanicsHud.StompWords(cue, w, 0), "stunned, and it can still hit him");
            Assert.AreEqual(DemoHudWords.GetReady, MechanicsHud.ChipWords(StompCall.GetReady, true, "jump"));
            Assert.AreEqual("jump", MechanicsHud.ChipWords(StompCall.JumpNow, true, "jump"));
            Assert.AreEqual(DemoHudWords.Stunned, MechanicsHud.ChipWords(StompCall.None, true, "jump"));
            Assert.IsNull(MechanicsHud.ChipWords(StompCall.None, false, "jump"));
            w.X[0] += 40;
            Assert.AreEqual(StompCall.None, MechanicsHud.StompWords(cue, w, 0), "it cannot hit him there");
        }

        [Test]
        public void TheChipGrowsAtTvSize()
        {
            try
            {
                CriticalMass.Runtime.Hud.Style.TvSize.Override = false;
                Assert.AreEqual(1f, DemoHudView.StateZoom);
                CriticalMass.Runtime.Hud.Style.TvSize.Override = true;
                Assert.AreEqual(DemoHudLayout.Zoom(DemoBox.Player), DemoHudView.StateZoom);
                Assert.Greater(DemoHudView.StateZoom, 1.2f);
            }
            finally { CriticalMass.Runtime.Hud.Style.TvSize.Override = null; }
        }

        // ---------------------------------------------------------------- one answer

        /// <summary>"Nobody is on the hill" stood over "You are on the hill. Stay in the ring", for one on the rim.</summary>
        [Test]
        public void TheLineAndTheScoreAgreeOnWhoIsInTheRing()
        {
            World w = Demo();
            for (int i = 1; i < w.ActorCount; i++) { w.Actors[i].Alive = false; w.Actors[i].RespawnIn = 1000; }
            var s = new HudState();
            double r = w.Config.Hill.Radius;
            int inside = 0, outside = 0;
            for (int n = 0; n <= 120; n++)
            {
                double off = 1.5 * Math.Sin(n * Math.PI / 30);   // in and out over the rim, twice
                w.X[0] = w.PrevX[0] = JsMath.F32(w.Map.Hill.X + r + off);
                w.Z[0] = w.PrevZ[0] = JsMath.F32(w.Map.Hill.Z);
                MatchTick.Advance(w, Still(), SimInput.EmptyInput());
                HudBinder.Read(w, 0, s);
                bool counts = s.OnHillAzure == 1;
                if (counts) inside++; else outside++;
                Assert.AreEqual(counts, !s.OffHill && !s.BesideHill, "at " + (w.X[0] - w.Map.Hill.X - r));
            }
            Assert.Greater(inside, 20);
            Assert.Greater(outside, 20);
        }

        // ---------------------------------------------------------------- the goal line

        static HudState Farmer() => new HudState { HasPlayer = true, Alive = true, Hp = 100, MaxHp = 100, Cls = ClassId.Farmer, Team = TeamId.Azure, Kaiju = KaijuState.Egg, UntilHatch = 186, KaijuBlocksHill = -1,
            ClockRemaining = 426, HasFed = true, HillSlips = true, OffHill = true, Hill = HillState.Contested };

        /// <summary>At the bulb, with the other side 30 points ahead and a fight on the far side of the island, the line changed five times in five seconds.</summary>
        [Test]
        public void TheGoalLineDoesNotWaver()
        {
            World w = Demo();
            var hold = new GoalHold();
            HudState s = Farmer();
            string last = null;
            int changes = -1;
            double lastAt = -10, t = 0;
            for (; t < 20; t += 0.02)
            {
                if ((int)(t * 50) % 2 == 0) w.Tick++;
                s.AtBulb = (int)(t / 0.7) % 2 == 0;   // it comes to hand and goes again
                string line = hold.Step(w, s, GuideStep.None, s.AtBulb ? "egg" : "hill", 0.02f);
                if (line == last) continue;
                if (changes >= 0) Assert.GreaterOrEqual(t - lastAt, GoalHold.HoldSeconds - 0.03, "too soon");
                last = line; lastAt = t; changes++;
            }
            Assert.LessOrEqual(changes, 7);
            Assert.GreaterOrEqual(changes, 1, "but it does change");
        }

        [Test]
        public void WhatHasHappenedChangesTheGoalLineAtOnce()
        {
            World w = Demo();
            var hold = new GoalHold();
            HudState s = Farmer();
            int n = 0;
            void AtOnce(string why, Action change) { hold.Step(w, s, GuideStep.None, "line " + n, 0.02f); change(); n++; Assert.AreEqual("line " + n, hold.Step(w, s, GuideStep.None, "line " + n, 0.02f), why); }
            AtOnce("a fight begins", () => s.InAFight = true);
            AtOnce("he picks one up", () => { s.Carry = CarryKind.Biomass; s.CarryAmount = 1; });
            AtOnce("it is worth the walk", () => s.CarryAmount = 3);
            AtOnce("he is at the egg", () => s.AtEgg = true);
            AtOnce("he is at the hill", () => s.OffHill = false);
            AtOnce("a kaiju is near", () => s.KaijuNear = true);
            AtOnce("another has the hill", () => s.Hill = HillState.Crimson);
            AtOnce("the hill opens", () => s.HillOpensIn = 4);
            AtOnce("a second later", () => s.HillOpensIn = 3);
            AtOnce("another match", () => w = Demo(8));
            s.InAFight = false;
            Assert.AreEqual("line " + n, hold.Step(w, s, GuideStep.None, "other", 0.02f), "a fight that is over can wait");
            Assert.AreEqual("other", hold.Step(w, s, GuideStep.None, "other", GoalHold.HoldSeconds));
        }

        /// <summary>The hill slips, he is at a bulb and has to fight: nothing, as with every Farmer who fights away from the hill, and not "Go to the hill" in between.</summary>
        [Test]
        public void AFarmerWhoFightsAtTheBulbIsNotSentAboutEvenWhenTheHillSlips()
        {
            FirstMinutes.Override = null;
            HudState s = Farmer();
            s.AtBulb = true;
            Assert.AreEqual(DemoGuide.FetchMore, DemoHudWords.Line(GuideStep.None, s));
            s.InAFight = true;
            Assert.AreEqual(string.Empty, DemoHudWords.Line(GuideStep.None, s));
            s.AtBulb = false;
            Assert.AreEqual(DemoHudWords.GoToTheHill, DemoHudWords.Line(GuideStep.None, s), "away from the bulb the hill calls him");
        }

        // ---------------------------------------------------------------- a Miner's first useful moments

        /// <summary>He was told to break a cracked wall a minute after he had broken one: what he did while the guide had the line did not count.</summary>
        [Test]
        public void AGoalDoneWhileTheGuideSpeaksIsDone()
        {
            World w = Demo(7, ClassId.Miner);
            var p = new CriticalMass.Runtime.Progression.PlayerProfile();
            int head = w.EventHead;
            Assert.IsFalse(CriticalMass.Runtime.Onboarding.ClassGoals.Look(w, 0, p, ref head, out _));
            World.PushEvent(w, SimEventType.WallBreak, 0, 0, w.X[0], w.Z[0], CriticalMass.Sim.Core.Cell.BreakableDestroyed);
            Assert.IsTrue(CriticalMass.Runtime.Onboarding.ClassGoals.Look(w, 0, p, ref head, out _));
            Assert.IsTrue(CriticalMass.Runtime.Onboarding.ClassGoals.IsDone(p, ClassId.Miner));
            Assert.AreEqual(w.EventHead, head);
            Assert.IsFalse(CriticalMass.Runtime.Onboarding.ClassGoals.Look(w, 0, p, ref head, out _), "once");
        }

        [Test]
        public void TheWordsAboutDiggingWaitForACalmMoment()
        {
            HudState s = Farmer();
            s.Cls = ClassId.Miner;
            Assert.IsTrue(DigWords.Free(s, 31));
            Assert.IsFalse(DigWords.Free(s, 29), "the first half minute has one thing to do");
            foreach (Action<HudState> busy in new Action<HudState>[] { x => x.InAFight = true, x => x.KaijuNear = true, x => x.Alive = false, x => x.OffHill = false, x => x.CarryAmount = 2, x => x.Ended = true })
            {
                HudState b = Farmer();
                busy(b);
                Assert.IsFalse(DigWords.Free(b, 31));
            }
        }

        [Test]
        public void AtAHoleOnlyAFightAKaijuOrTheEndGoFirst()
        {
            HudState s = Farmer();
            s.Cls = ClassId.Miner;
            s.CarryAmount = 9;
            Assert.IsTrue(DigWords.FreeAtAHole(s), "his load can wait");
            foreach (Action<HudState> busy in new Action<HudState>[] { x => x.InAFight = true, x => x.KaijuNear = true, x => x.Alive = false, x => x.Wins = true, x => x.Ended = true })
            {
                HudState b = Farmer();
                busy(b);
                Assert.IsFalse(DigWords.FreeAtAHole(b));
            }
        }

        // ---------------------------------------------------------------- the others that remember

        /// <summary>A fight of the last match, or beside the place where he was knocked out, is no fight here.</summary>
        [Test]
        public void AFightEndsWithTheMatchAndWithMe()
        {
            World one = Demo(5), two = Demo(6);
            int foe = Array.FindIndex(one.Actors, a => a.Team != one.Actors[0].Team);
            foreach (World w in new[] { one, two })
            {
                for (int i = 1; i < w.ActorCount; i++) w.Actors[i].Alive = false;
                w.X[0] = w.Map.Hill.X; w.Z[0] = w.Map.Hill.Z;
                w.Match.Time = 30;
            }
            one.Actors[foe].Alive = true;
            one.X[foe] = one.X[0] + 3; one.Z[foe] = one.Z[0];
            var s = new HudState();
            HudBinder.Read(one, 0, s);
            Assert.IsTrue(s.InAFight);
            two.Match.Time = 31;
            HudBinder.Read(two, 0, s);
            Assert.IsFalse(s.InAFight, "another match, where nobody is near");

            HudBinder.Read(one, 0, s);
            one.Actors[0].Alive = false;
            one.Match.Time = 35;
            HudBinder.Read(one, 0, s);
            Assert.IsFalse(s.InAFight);
            one.Actors[0].Alive = true;
            one.X[0] = one.X[foe] - 40;
            one.Match.Time = 35.1;
            HudBinder.Read(one, 0, s);
            Assert.IsFalse(s.InAFight, "he is back in his base");
        }

        [Test]
        public void AfterAPauseTheLineAndTheRingSayWhatIsSo()
        {
            World w = Demo();
            var h = new ChipHold();
            var s = new HudState { Hill = HillState.Azure, OnHillAzure = 2, OnHillCrimson = 1, CountedAzure = 2, CountedCrimson = 1, KaijuBlocksHill = -1, ClockRemaining = 300 };
            Assert.AreEqual(ChipWhy.More, h.Step(w, s, 0.02f).Why);
            s.OnHillCrimson = s.CountedCrimson = 0;
            w.Tick++;
            Assert.AreEqual(ChipWhy.More, h.Step(w, s, 0.02f).Why, "a reason is held");
            w.Tick += 10 * (int)w.Config.SimHz;
            Assert.AreEqual(ChipWhy.None, h.Step(w, s, 0.02f).Why, "but not over ten seconds in which nobody looked");

            var c = new HillCalm();
            double t = 10;
            for (int k = 0; k < 10; k++) c.Step(k % 2 == 0 ? HillState.Azure : HillState.Crimson, -1, t += 0.1);
            HillState other = c.Hill == HillState.Azure ? HillState.Crimson : HillState.Azure;
            c.Step(other, -1, t + 5);
            Assert.AreEqual(other, c.Hill);
        }

        [Test]
        public void AfterAPauseAMoveIsNotNamedFromMemory()
        {
            World w = Demo();
            var l = new MoveLessons();
            MoveHint For(double seconds) { MoveHint m = MoveHint.None; for (double t = 0; t < seconds - 1e-9; t += 0.02) { w.Tick++; l.See(w); m = l.Step(true, true, false, true, 0.02); } return m; }
            Assert.AreEqual(MoveHint.None, For(0.1), "not sure yet");
            w.Tick += 10 * (int)w.Config.SimHz;
            Assert.AreEqual(MoveHint.None, For(0.1), "it has to help anew");
            Assert.AreEqual(MoveHint.Dash, For(0.1));
            w.Tick += 10 * (int)w.Config.SimHz;
            Assert.AreEqual(MoveHint.None, For(0.02), "what stood there then is over");
        }

        [Test]
        public void TheChipGoesWhenNobodySaysItAnyMore()
        {
            Assert.IsTrue(DemoHudView.StateStands(100, 100));
            Assert.IsTrue(DemoHudView.StateStands(101, 100), "the one who says it may come later in the frame");
            Assert.IsFalse(DemoHudView.StateStands(102, 100));
        }
    }
}
