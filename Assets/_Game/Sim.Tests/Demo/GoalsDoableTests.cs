using System;
using System.Collections.Generic;
using System.Linq;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>
    /// Everything a line of the demo asks for can be finished in the demo's rules, by a player who does just what the line says: he walks to
    /// the thing it names and presses the one button it names, in a real match with its bots. The fault this stands against: the Miner was
    /// asked for something that only counts at the hut, and the hut is off. An ask without a player here, or one he cannot finish, fails.
    /// That every line has its ask is held by Runtime.Tests/Demo/DemoAskWordsTests.
    /// </summary>
    public sealed class GoalsDoableTests
    {
        const int Hz = 30;

        /// <summary>The match as the demo starts it, with the enemy it starts with (Runtime/Demo/RedsPlay.Usual), which is not the easy one of the rules alone.</summary>
        static World Demo(int seed, ClassId cls) => DemoKit.Sandbox(seed, cls, cfg => cfg.Depth.Demo.Bots.Play(BotMix.Balanced));

        /// <summary>A player with two feet and one button.</summary>
        sealed class Player
        {
            public readonly World W;
            public readonly InputFrame Keys = DemoKit.Still();
            /// <summary>Who cannot be knocked out: for asks that are not about the fight.</summary>
            public bool Safe;
            /// <summary>The guide's mark, when it has one for this.</summary>
            public double MarkX = double.NaN, MarkZ;
            FlowField _way;
            bool _builtOne;
            PadDef _refuge;

            public Player(World w) { W = w; }

            double X => W.X[0];
            double Z => W.Z[0];
            Actor Me => W.Actors[0];
            double To(double x, double z) => Math.Sqrt((x - X) * (x - X) + (z - Z) * (z - Z));
            bool Tap => W.Tick % 14 < 3;

            /// <summary>Walks until he is this near; true when he is there. He looks where he goes to.</summary>
            bool Go(double x, double z, double near)
            {
                Keys.AimX = x;
                Keys.AimZ = z;
                double d = To(x, z);
                if (d <= near) return true;
                _way = FlowField.ComputeFlowField(W.Map, Beside(x, z), _way);
                if (d < 1.2 || !FlowField.SampleFlowDir(_way, W.Map, X, Z, out double mx, out double mz)) { mx = (x - X) / d; mz = (z - Z) / d; }
                else   // for the middle of the next square, as anybody steers round a corner instead of pushing against it
                {
                    double nx = Math.Floor(X) + Math.Sign(mx) + 0.5 - X, nz = Math.Floor(Z) + Math.Sign(mz) + 0.5 - Z, n = Math.Sqrt(nx * nx + nz * nz);
                    mx = nx / n;
                    mz = nz / n;
                }
                Keys.MoveX = mx;
                Keys.MoveZ = mz;
                return false;
            }

            List<PointXZ> Beside(double x, double z)
            {
                var l = new List<PointXZ>();
                if (MapGrid.IsWalkable(W.Map, (int)x, (int)z)) { l.Add(new PointXZ(x, z)); return l; }
                for (int oz = -1; oz <= 1; oz++)
                    for (int ox = -1; ox <= 1; ox++)
                        if (MapGrid.IsWalkable(W.Map, (int)x + ox, (int)z + oz)) l.Add(new PointXZ((int)x + ox + 0.5, (int)z + oz + 0.5));
                return l;
            }

            int Nearest(Func<int, bool> ok)
            {
                int best = -1;
                for (int j = 1; j < W.ActorCount; j++)
                    if (W.Actors[j].Alive && !DemoHooks.Benched(W, j) && ok(j) && (best < 0 || To(W.X[j], W.Z[j]) < To(W.X[best], W.Z[best]))) best = j;
                return best;
            }

            bool Node(NodeKind kind, out double x, out double z)
            {
                ResourceNode n = W.Nodes.Where(k => k.Kind == kind && k.Charges > 0).OrderBy(k => To(k.X, k.Z)).FirstOrDefault();
                x = n == null ? 0 : n.X;
                z = n == null ? 0 : n.Z;
                return n != null;
            }

            bool Foe(int j) => W.Actors[j].Team != Me.Team;
            bool OnHill(double x, double z) => (x - W.Map.Hill.X) * (x - W.Map.Hill.X) + (z - W.Map.Hill.Z) * (z - W.Map.Hill.Z) < W.Config.Hill.Radius * W.Config.Hill.Radius;

            void Carry(NodeKind kind)
            {
                int room = (int)Math.Min(3, kind == NodeKind.Biomass ? 3 : W.Config.Class(Me.Cls).CarryCapacity);   // of crystals he can carry only so many
                bool other = Me.CarryAmount > 0 && Me.Carry != (kind == NodeKind.Biomass ? CarryKind.Biomass : CarryKind.Corruption);   // first away with what he has, as the line says
                bool full = other || Me.CarryAmount >= room;
                if (full || (Me.CarryAmount > 0 && To(W.Map.Shrine.X, W.Map.Shrine.Z) < 8))
                    Keys.Interact = Go(W.Map.Shrine.X, W.Map.Shrine.Z, W.Config.KaijuFeed.ShrineInteractRange - 0.3);
                else if (Node(kind, out double x, out double z)) Keys.Interact = Go(x, z, W.Config.Resources.NodeInteractRange + Collide.ActorRadius(W, 0) - 0.1);   // where the prompt comes up
            }

            /// <summary>One tick of doing what the line asks.</summary>
            public void Do(DemoAsk ask)
            {
                Keys.MoveX = Keys.MoveZ = 0;
                Keys.Attack = Keys.Terraform = Keys.TerraformSwitch = Keys.Interact = false;
                if (Safe) Me.Hp = Me.MaxHp;
                if (!Me.Alive) return;
                HillDef hill = W.Map.Hill;
                bool mark = !double.IsNaN(MarkX);
                int j;
                switch (ask)
                {
                    case DemoAsk.None: return;
                    case DemoAsk.StandOnTheHill:
                        // while they have as many there or more, the same line says "Push Crimson off the hill" (DemoHudWords.Line)
                        if (OnHill(X, Z) && (W.Match.HillState == HillState.Crimson || W.Match.HillState == HillState.Contested)) Do(DemoAsk.PushThemOff);
                        else Go(hill.X, hill.Z, 1.5);
                        return;
                    case DemoAsk.PushThemOff:
                    case DemoAsk.KnockOutOnTheHill:
                        j = Nearest(k => Foe(k) && OnHill(W.X[k], W.Z[k]));
                        if (j < 0) Go(hill.X, hill.Z, 1.5);
                        else Keys.Attack = Go(W.X[j], W.Z[j], 1.7) && Tap;
                        return;
                    case DemoAsk.FeedTheEgg: Carry(NodeKind.Biomass); return;
                    case DemoAsk.FeedCrystals: Carry(NodeKind.Corruption); return;
                    case DemoAsk.DropTheLoad:
                        if (Me.CarryAmount > 0 && W.Tick % 14 == 0) DemoHooks.Queue(W, new DemoCommand(DemoCommandKind.ThrowBiomass, 0, actor: 0, x: X + 4, z: Z));
                        return;
                    case DemoAsk.KeepAway:
                    {
                        _refuge = _refuge ?? W.Map.Pads.OrderByDescending(q => (q.X - W.Kaiju.X) * (q.X - W.Kaiju.X) + (q.Z - W.Kaiju.Z) * (q.Z - W.Kaiju.Z)).First();
                        Go(_refuge.X, _refuge.Z, 1);   // one way, and he keeps to it
                        return;
                    }
                    case DemoAsk.HandOver:
                        j = Nearest(k => !Foe(k) && W.Actors[k].Cls == ClassId.Farmer);
                        if (j >= 0) Keys.Interact = Go(W.X[j], W.Z[j], 1.6) && Tap;
                        return;
                    case DemoAsk.KnockThePillar:
                    {
                        int k = To(W.Map.Decorations[0].Cx, W.Map.Decorations[0].Cz) < To(W.Map.Decorations[1].Cx, W.Map.Decorations[1].Cz) ? 0 : 1;
                        Keys.Attack = Go(W.Map.Decorations[k].Cx + 0.5, W.Map.Decorations[k].Cz + 0.5, 1.5) && Tap;
                        return;
                    }
                    case DemoAsk.OpenTheHillWall:
                    {
                        int best = -1, width = W.Map.Width;
                        for (int i = 0; i < W.Map.Cells.Length; i++)
                            if ((W.Map.Cells[i] == Cell.BreakableIntact || W.Map.Cells[i] == Cell.BreakableCracked) && Beside(i % width + 0.5, i / width + 0.5).Count > 0
                                && (best < 0 || To(i % width + 0.5, i / width + 0.5) < To(best % width + 0.5, best / width + 0.5))) best = i;
                        if (best >= 0) Keys.Attack = Go(best % width + 0.5, best / width + 0.5, 1.2) && Tap;
                        return;
                    }
                    case DemoAsk.HitWithTnt:
                        j = Nearest(Foe);
                        if (j >= 0) Keys.Terraform = Go(W.X[j], W.Z[j], 5) && Tap;
                        return;
                    case DemoAsk.ThrowTnt:
                    case DemoAsk.BlowAHole:
                        if (mark) Keys.Terraform = Go(MarkX, MarkZ, 4.5) && Tap;
                        return;
                    case DemoAsk.BuildAWall:
                        if (mark) Keys.Terraform = Go(MarkX, MarkZ, 1.9) && Tap;
                        else { Go(hill.X, hill.Z, 1.5); Keys.Terraform = W.Tick % 20 < 2; }
                        return;
                    case DemoAsk.HealAFriend:
                        j = Nearest(k => !Foe(k) && W.Actors[k].Hp < W.Actors[k].MaxHp - 1);
                        if (j < 0) Go(hill.X, hill.Z, 1.5);   // where friends get hurt
                        else Keys.Attack = Go(W.X[j], W.Z[j], 1.8) && Tap;
                        return;
                    case DemoAsk.StayWithAFriend: if (mark) Go(MarkX, MarkZ, 2); return;
                    case DemoAsk.WalkToTheBridge: if (mark) Go(MarkX, MarkZ, 1.4); return;
                    case DemoAsk.Dig: if (mark) Keys.Terraform = Go(MarkX, MarkZ, 2) && Tap; return;
                    case DemoAsk.PutBack:
                        if (!mark || !Go(MarkX, MarkZ, 2)) return;
                        if (Terraform.ModeOf(W, 0) != TerraformMode.Place) Keys.TerraformSwitch = W.Tick % 14 == 0;
                        else Keys.Terraform = Tap;
                        return;
                    case DemoAsk.StackIt: if (mark) Keys.Terraform = Go(MarkX, MarkZ, 1.9) && Tap; return;
                    case DemoAsk.BreakMyWall:
                    {
                        Barricade mine = W.Barricades.FirstOrDefault(b => b.Active && b.Owner == 0);
                        _builtOne |= mine != null;
                        if (mine != null) Keys.Attack = Go(mine.Cx + 0.5, mine.Cz + 0.5, 1.1) && Tap;
                        else if (!_builtOne) Do(DemoAsk.BuildAWall);
                        return;
                    }
                    default: Assert.Fail(ask + ": nobody has shown that this can be done in the demo; teach the player here to do just what the line says"); return;
                }
            }

            public bool BrokeMine => _builtOne && !W.Barricades.Any(b => b.Active && b.Owner == 0);
        }

        /// <summary>Is it done with the feet alone, or by what has changed? The rest is an event (DemoAsks.Did).</summary>
        static bool Stands(DemoAsk a, Player p, double markX, double markZ)
        {
            World w = p.W;
            double dx = markX - w.X[0], dz = markZ - w.Z[0];
            switch (a)
            {
                case DemoAsk.StandOnTheHill: return w.Actors[0].HillSeconds >= GuidedMatch.StandDone;   // he stood there and it counted
                case DemoAsk.PushThemOff: return w.Match.HillState == HillState.Azure && w.Actors[0].HillSeconds > 1;
                case DemoAsk.DropTheLoad: return w.Actors[0].CarryAmount == 0;
                case DemoAsk.KeepAway: dx = w.Kaiju.X - w.X[0]; dz = w.Kaiju.Z - w.Z[0]; return dx * dx + dz * dz > 16 * 16;   // HudState.NearLetsGo
                case DemoAsk.WalkToTheBridge: return Terraform.CircleHitsCell(w.X[0], w.Z[0], w.Config.Abilities.MinerTerraform.Reach, (int)markX, (int)markZ);
                case DemoAsk.StayWithAFriend: return dx * dx + dz * dz < 9;
                case DemoAsk.BreakMyWall: return p.BrokeMine;
                default: return false;
            }
        }

        /// <summary>Plays one ask; how many seconds he took, or -1.</summary>
        static double Play(DemoAsk ask, ClassId cls, int seed, double seconds, Action<World> before = null, bool safe = false)
        {
            World w = Demo(seed, cls);
            before?.Invoke(w);
            var p = new Player(w) { Safe = safe };
            double from = w.Match.Time, done = -1;
            int head = w.EventHead;
            DemoKit.Run(w, (int)(seconds * Hz), p.Keys, _ =>
            {
                if (done >= 0) return;
                for (; head < w.EventHead; head++) if (DemoAsks.Did(ask, w.Events[head % World.EventCapacity], w, 0)) done = w.Match.Time - from;
                if (done < 0 && Stands(ask, p, double.NaN, double.NaN)) done = w.Match.Time - from;
                if (done < 0) p.Do(ask);
            });
            Console.WriteLine($"[can be done] {ask} {cls} seed {seed}: {(done < 0 ? "NEVER" : done.ToString("F0") + " s")}");
            return done;
        }

        // ---------------------------------------------------------------- the goal of each class

        [Test]
        public void TheGoalOfEveryClassCanBeFinishedFromTheStartOfAMatch([Values(1, 2, 3)] int seed)
        {
            foreach (ClassId c in ClassIds.All)
            {
                double took = Play(DemoAsks.OfClass(c), c, seed, 235);
                Assert.Greater(took, 0, c + ": " + DemoAsks.OfClass(c) + " was never finished before the hatch");
                Assert.Less(took, 180, c + " needed too long for a first goal");
            }
        }

        /// <summary>The goal of a class comes up when the guide is over, 20 seconds after the hatch, and after each knock-out from then on. So it has to be
        /// possible there too, whoever the kaiju chose; the Farmer has none then (ClassGoals.Tip).</summary>
        [Test]
        public void TheGoalOfEveryClassCanBeFinishedAfterTheHatchToo([Values(KaijuState.Azure, KaijuState.Crimson, KaijuState.Berserk)] KaijuState kaiju)
        {
            foreach (ClassId c in ClassIds.All)
                if (c != ClassId.Farmer) Assert.Greater(Play(DemoAsks.OfClass(c), c, 2, 200, w => Hatched(w, kaiju, 0)), 0, c + ": " + DemoAsks.OfClass(c) + " with the kaiju " + kaiju);
        }

        [Test]
        public void TheOldGoalOfTheMinerCouldNotBeFinished()
        {
            World w = Demo(1, ClassId.Miner);
            Assert.IsFalse(w.Config.Depth.Hut.On, "ore is banked at the hut, and there is none");
            Assert.IsTrue(DemoAsks.CanDo(DemoAsk.OpenTheHillWall, w));
            for (int i = 0; i < w.Map.Cells.Length; i++) if (w.Map.Cells[i] == Cell.BreakableIntact) w.Map.Cells[i] = Cell.BreakableDestroyed;
            Assert.IsFalse(DemoAsks.CanDo(DemoAsk.OpenTheHillWall, w), "none left: he is not asked");
        }

        // ---------------------------------------------------------------- what everybody is asked

        [Test]
        public void WhatTheGoalLineAsksEverybodyCanBeDoneByEveryClass()
        {
            foreach (ClassId c in ClassIds.All)
            {
                double hill = Play(DemoAsk.StandOnTheHill, c, 1, 120);
                Assert.Greater(hill, 0, c + " never scored on the hill");
                Assert.Greater(Play(DemoAsk.FeedTheEgg, c, 1, 180), 0, c + " never fed the egg");
                World start = Demo(1, c);
                if (Roles.MayCorrupt(start, c)) Assert.Greater(Play(DemoAsk.FeedCrystals, c, 1, 200), 0, c + " never brought a crystal");
                else   // a Healer: no crystal offers itself to him, and a change of class takes the load away, so the line never comes up
                {
                    foreach (ResourceNode n in start.Nodes) if (n.Kind == NodeKind.Corruption) Assert.IsFalse(SimResources.NodeTakes(start, start.Actors[0], n), c + " is offered a crystal he cannot bring");
                    DemoKit.Run(start, 2, DemoKit.Still());
                    start.Actors[0].Cls = ClassId.Warrior;
                    start.Actors[0].Carry = CarryKind.Corruption;
                    start.Actors[0].CarryAmount = 1;
                    DemoHooks.Queue(start, new DemoCommand(DemoCommandKind.SwitchClass, cls: c, actor: 0));
                    DemoHooks.BeginTick(start);
                    Assert.AreEqual(c, start.Actors[0].Cls);
                    Assert.AreEqual(0, start.Actors[0].CarryAmount, c + " keeps a load he cannot bring");
                }
                Assert.Greater(Play(DemoAsk.DropTheLoad, c, 1, 20, w => Hatched(w, KaijuState.Azure, 5)), 0, c + " never got rid of his load");
                Assert.Greater(Play(DemoAsk.KeepAway, c, 1, 30, w => { Hatched(w, KaijuState.Berserk, 0); Near(w, w.Kaiju.X, w.Kaiju.Z + 8); }, true), 0, c + " never got away");
                Assert.Greater(Play(DemoAsk.PushThemOff, c, 2, 200, w => Enemy(w, 60)), 0, c + " never took the hill back");
                Assert.Greater(Play(DemoAsk.KnockThePillar, c, 1, 60, null, true), 0, c + " never made the ramp");
                if (c != ClassId.Farmer)
                    Assert.Greater(Play(DemoAsk.HandOver, c, 1, 60, w =>
                    {
                        int friend = Enumerable.Range(1, w.ActorCount - 1).First(j => w.Actors[j].Team == TeamId.Azure && !DemoHooks.Benched(w, j));
                        DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.SwitchClass, cls: ClassId.Farmer, actor: friend));
                        DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.AddBiomass, 3, actor: 0));
                        DemoHooks.BeginTick(w);
                    }, true), 0, c + " never handed it over");
            }
        }

        /// <summary>Puts him on the free square nearest to a place.</summary>
        static void Near(World w, double x, double z)
        {
            int best = Enumerable.Range(0, w.Map.Cells.Length).Where(i => MapGrid.IsWalkable(w.Map, i % w.Map.Width, i / w.Map.Width))
                .OrderBy(i => (i % w.Map.Width + 0.5 - x) * (i % w.Map.Width + 0.5 - x) + (i / w.Map.Width + 0.5 - z) * (i / w.Map.Width + 0.5 - z)).First();
            w.X[0] = best % w.Map.Width + 0.5;
            w.Z[0] = best / w.Map.Width + 0.5;
        }

        static void Hatched(World w, KaijuState k, int load)
        {
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.AddBiomass, load, actor: 0));
            DemoHooks.BeginTick(w);
            w.Match.Allegiance.Azure = k == KaijuState.Azure ? 50 : 0;
            w.Match.Allegiance.Crimson = k == KaijuState.Crimson ? 50 : 0;
            if (k == KaijuState.Berserk) DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.SetCorruption, 100));
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.HatchNow));
            DemoKit.Run(w, 30, DemoKit.Still());
            Assert.AreEqual(k, w.Kaiju.State);
        }

        /// <summary>The player waits until the other team has the hill.</summary>
        static void Enemy(World w, double most)
        {
            for (int t = 0; t < most * Hz && w.Match.HillState != HillState.Crimson; t++) DemoKit.Run(w, 1, DemoKit.Still());
            Assert.AreEqual(HillState.Crimson, w.Match.HillState, "nobody to push off");
        }

        [Test]
        public void ABuilderCanBreakHisOwnWallAgain()
        {
            for (int seed = 1; seed <= 3; seed++) Assert.Greater(Play(DemoAsk.BreakMyWall, ClassId.Builder, seed, 90, null, true), 0);
        }

        // ---------------------------------------------------------------- the guide, from the first second to the hatch

        /// <summary>He does what the guide says, step by step. No step may go away undone, and with the demo as it starts today he stands on the
        /// hill, scoring, in the first half minute.</summary>
        [Test]
        public void WhoeverDoesWhatTheGuideSaysFinishesEveryStep([Values] bool jobs, [Values(1, 2)] int seed)
        {
            foreach (ClassId c in ClassIds.All)
            {
                World w = Demo(seed, c);
                var g = new GuidedMatch();
                g.Begin(w, new GuideMemory(), jobs);
                g.Tick(w, 0);
                var p = new Player(w) { Safe = true };
                var asked = new Dictionary<DemoAsk, double>();
                var done = new Dictionary<DemoAsk, double>();
                var marks = new Dictionary<DemoAsk, PointXZ>();
                string path = "";
                GuideStep was = GuideStep.None;
                double here = -1;
                int head = w.EventHead;
                DemoKit.Run(w, 238 * Hz, p.Keys, _ =>
                {
                    g.Tick(w, 0);
                    if (g.Step != was) { was = g.Step; path += $" {was} {w.Match.Time:F0}"; }
                    DemoAsk ask = DemoAsks.OfStep(g.Step);
                    if (ask != DemoAsk.None && !asked.ContainsKey(ask)) asked[ask] = w.Match.Time;
                    bool mark = g.Ground(w, 0, out double x, out double z);
                    p.MarkX = mark ? x : double.NaN;
                    p.MarkZ = z;
                    for (; head < w.EventHead; head++)
                        foreach (DemoAsk a in asked.Keys) if (!done.ContainsKey(a) && DemoAsks.Did(a, w.Events[head % World.EventCapacity], w, 0)) done[a] = w.Match.Time;
                    if (ask != DemoAsk.None && mark) marks[ask] = new PointXZ(x, z);
                    foreach (DemoAsk a in asked.Keys)   // the earlier ones too: the guide goes on in the tick he gets there
                        if (!done.ContainsKey(a) && Stands(a, p, marks.TryGetValue(a, out PointXZ m) ? m.X : double.NaN, m.Z)) done[a] = w.Match.Time;
                    double hx = w.X[0] - w.Map.Hill.X, hz = w.Z[0] - w.Map.Hill.Z;
                    if (here < 0 && hx * hx + hz * hz < w.Config.Hill.Radius * w.Config.Hill.Radius) here = w.Match.Time;
                    p.Do(g.Step == GuideStep.None ? DemoAsk.StandOnTheHill : ask);   // without a step the line is the hill
                });
                Console.WriteLine($"[guide] {c} jobs {jobs} seed {seed}: on the hill at {here:F0} s;{path}");
                foreach (DemoAsk a in asked.Keys)
                {
                    Assert.IsTrue(done.ContainsKey(a), $"{c}: asked for {a} at {asked[a]:F0} s and it was never done;{path}");
                }
                Assert.Contains(DemoAsk.StandOnTheHill, asked.Keys);
                if (!jobs) Assert.That(here, Is.InRange(0, GuidedMatch.OneThingFor), c + " is on the hill in the first half minute");
            }
        }

        // ---------------------------------------------------------------- nothing is left out

        /// <summary>A new step or a new ask fails until somebody has said what it asks for and shown that it can be done.</summary>
        [Test]
        public void EveryStepAndEveryAskIsKnownToThePlayer()
        {
            World w = Demo(1, ClassId.Builder);
            DemoKit.Run(w, 30, DemoKit.Still());
            foreach (GuideStep s in Enum.GetValues(typeof(GuideStep))) Assert.DoesNotThrow(() => DemoAsks.OfStep(s), s.ToString());
            var p = new Player(w) { MarkX = w.X[0] + 3, MarkZ = w.Z[0] };
            foreach (DemoAsk a in Enum.GetValues(typeof(DemoAsk)))
            {
                p.Do(a);
                bool step = ((GuideStep[])Enum.GetValues(typeof(GuideStep))).Any(s => DemoAsks.OfStep(s) == a), cls = ClassIds.All.Any(c => DemoAsks.OfClass(c) == a);
                bool line = Array.IndexOf(new[] { DemoAsk.PushThemOff, DemoAsk.FeedCrystals, DemoAsk.DropTheLoad, DemoAsk.KeepAway, DemoAsk.HandOver }, a) >= 0;
                Assert.IsTrue(step || cls || line, a + " is played by no test of this file");
            }
        }
    }
}
