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
    /// Two players play it all: one who knows the buttons, and one who reads: he presses only what the screen names at that moment.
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
            /// <summary>He has never played: he goes to what the line names until the screen names a button, needs a moment to read it, and presses
            /// nothing else. What the screen names is DemoAsks.AtHand (the prompt) and DemoAsks.KeyOf (line, prompt or the picture of his weapon);
            /// that the words on the screen are just these is held by Runtime.Tests/Demo/DemoAskWordsTests.</summary>
            public bool Reads;
            /// <summary>He reads, and the prompt offers the throw: he throws at the egg as soon as he is near enough.</summary>
            public bool Throws;
            /// <summary>He knows nothing of the map: what the line names he finds only by the mark that leads to it (GoalMark), and without one he
            /// goes to the hill, whose mark is always there. The egg has its own mark as soon as he holds something.</summary>
            public bool Follows;
            /// <summary>The screen as it was: a line, and no mark.</summary>
            public bool NoMark;
            /// <summary>For how many ticks a bulb has offered itself to him.</summary>
            public int AtABulb;
            readonly GoalMark _lead = new GoalMark();
            /// <summary>The screen as it was: at the egg it names only the throw.</summary>
            public bool NoEggPrompt;
            const int ReadTicks = 10;
            /// <summary>An enemy this near is in the picture, u.</summary>
            const double OnScreen = 11;
            HandJob _hand;
            int _handFor;
            DemoAsk _ask;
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

            /// <summary>Where the screen points for this ask.</summary>
            bool Led(DemoAsk ask, out double x, out double z)
            {
                x = W.Map.Hill.X;
                z = W.Map.Hill.Z;
                if (NoMark || !_lead.Look(W, 0, ask, out double mx, out double mz)) return false;
                x = mx;
                z = mz;
                return true;
            }

            bool Node(NodeKind kind, out double x, out double z)
            {
                if (Follows && kind == NodeKind.Biomass)
                {
                    Led(DemoAsk.FeedTheEgg, out x, out z);   // without a mark he goes to the hill
                    return true;
                }
                ResourceNode n = W.Nodes.Where(k => k.Kind == kind && k.Charges > 0).OrderBy(k => To(k.X, k.Z)).FirstOrDefault();
                x = n == null ? 0 : n.X;
                z = n == null ? 0 : n.Z;
                return n != null;
            }

            bool Foe(int j) => W.Actors[j].Team != Me.Team;
            bool OnHill(double x, double z) => (x - W.Map.Hill.X) * (x - W.Map.Hill.X) + (z - W.Map.Hill.Z) * (z - W.Map.Hill.Z) < W.Config.Hill.Radius * W.Config.Hill.Radius;

            void CarryByTheWords(NodeKind kind, bool full)
            {
                bool food = kind == NodeKind.Biomass;
                if (_hand == (food ? HandJob.FeedBiomass : HandJob.FeedCrystals) || (!full && _hand == (food ? HandJob.PickUpBiomass : HandJob.PickUpCrystals))) { Keys.Interact = true; return; }
                if (!full) { if (Node(kind, out double x, out double z)) Go(x, z, 0.3); return; }
                double ex = W.Map.Shrine.X, ez = W.Map.Shrine.Z;
                if (Throws && food && To(ex, ez) < 6) { Aimed(ex + 0.8, ez - 0.5, 0); return; }
                Go(ex, ez, 0.3);
            }

            /// <summary>The throw button, pointed at a place: amount 0 = held, everything.</summary>
            public void Aimed(double x, double z, int amount) => DemoHooks.Queue(W, new DemoCommand(DemoCommandKind.ThrowBiomass, amount, actor: 0, x: x, z: z));

            void Carry(NodeKind kind)
            {
                int room = (int)Math.Min(3, kind == NodeKind.Biomass ? 3 : W.Config.Class(Me.Cls).CarryCapacity);   // of crystals he can carry only so many
                bool other = Me.CarryAmount > 0 && Me.Carry != (kind == NodeKind.Biomass ? CarryKind.Biomass : CarryKind.Corruption);   // first away with what he has, as the line says
                bool full = other || Me.CarryAmount >= room;
                if (Reads) { CarryByTheWords(kind, full); return; }
                if (full || (Me.CarryAmount > 0 && To(W.Map.Shrine.X, W.Map.Shrine.Z) < 8))
                    Keys.Interact = Go(W.Map.Shrine.X, W.Map.Shrine.Z, W.Config.KaijuFeed.ShrineInteractRange - 0.3);
                else if (Node(kind, out double x, out double z)) Keys.Interact = Go(x, z, W.Config.Resources.NodeInteractRange + Collide.ActorRadius(W, 0) - 0.1);   // where the prompt comes up
            }

            /// <summary>One tick of doing what the line asks.</summary>
            public void Do(DemoAsk ask)
            {
                HandJob hand = DemoAsks.AtHand(W, 0);
                if (NoEggPrompt && (hand == HandJob.FeedBiomass || hand == HandJob.FeedCrystals)) hand = HandJob.None;
                _handFor = hand == _hand ? _handFor + 1 : 0;
                _hand = hand;
                if (hand == HandJob.PickUpBiomass) AtABulb++;
                Act(ask);
                if (!Reads) return;
                bool pass = Me.CarryAmount > 0 && Me.Cls != ClassId.Farmer && Roles.HandoffTarget(W, 0) >= 0;   // the prompt "Pass to the Farmer"
                Keys.Interact &= pass || (_hand != HandJob.None && _handFor >= ReadTicks);
                KeyPlace key = DemoAsks.KeyOf(_ask);
                Keys.Attack &= DemoAsks.ButtonOf(_ask) == AskButton.Attack && (key == KeyPlace.Line || key == KeyPlace.Weapon);
                Keys.Terraform &= DemoAsks.ButtonOf(_ask) == AskButton.DigPlace && key == KeyPlace.Line;
                Keys.TerraformSwitch &= _ask == DemoAsk.PutBack;
            }

            void Act(DemoAsk ask)
            {
                _ask = ask;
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
                        if (OnHill(X, Z) && (W.Match.HillState == HillState.Crimson || W.Match.HillState == HillState.Contested)) Act(DemoAsk.PushThemOff);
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
                    case DemoAsk.PickItUp:
                    {
                        BiomassDemoState piles = W.Demo.Biomass;
                        for (int k = 0; k < BiomassDemoState.PileCapacity; k++)
                            if (piles.PileUnits[k] > 0 && piles.PileOwner[k] == 0) { Go(piles.PileX[k], piles.PileZ[k], 0.2); return; }
                        return;
                    }
                    case DemoAsk.DropTheLoad:
                        if (Me.CarryAmount > 0 && W.Tick % 14 == 0) DemoHooks.Queue(W, new DemoCommand(DemoCommandKind.ThrowBiomass, 0, actor: 0, x: X + 4, z: Z));
                        return;
                    case DemoAsk.KeepAway:
                    {
                        _refuge = _refuge ?? W.Map.Pads.OrderByDescending(q => (q.X - W.Kaiju.X) * (q.X - W.Kaiju.X) + (q.Z - W.Kaiju.Z) * (q.Z - W.Kaiju.Z)).First();
                        Go(_refuge.X, _refuge.Z, 1);   // one way, and he keeps to it
                        return;
                    }
                    case DemoAsk.KnockItDown:
                        Keys.Attack = Go(W.Kaiju.X, W.Kaiju.Z, W.Config.Kaiju.Radius + 1.2) && Tap;
                        return;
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
                        if (Follows)
                        {
                            if (Led(ask, out double wx, out double wz)) Keys.Attack = Go(wx, wz, 1.2) && Tap;
                            else Go(hill.X, hill.Z, 1.5);
                            return;
                        }
                        int best = -1, width = W.Map.Width;
                        for (int i = 0; i < W.Map.Cells.Length; i++)
                            if ((W.Map.Cells[i] == Cell.BreakableIntact || W.Map.Cells[i] == Cell.BreakableCracked) && Beside(i % width + 0.5, i / width + 0.5).Count > 0
                                && (best < 0 || To(i % width + 0.5, i / width + 0.5) < To(best % width + 0.5, best / width + 0.5))) best = i;
                        if (best >= 0) Keys.Attack = Go(best % width + 0.5, best / width + 0.5, 1.2) && Tap;
                        return;
                    }
                    case DemoAsk.HitWithTnt:
                        j = Nearest(k => Foe(k) && (!Follows || To(W.X[k], W.Z[k]) < OnScreen));
                        if (j < 0) Go(hill.X, hill.Z, 1.5);
                        else Keys.Terraform = Go(W.X[j], W.Z[j], 5) && Tap;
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
                        if (Follows && Led(ask, out double fx, out double fz)) { Keys.Attack = Go(fx, fz, 1.8) && Tap; return; }
                        j = Follows ? -1 : Nearest(k => !Foe(k) && W.Actors[k].Hp < W.Actors[k].MaxHp - 1);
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
                        else if (!_builtOne) Act(DemoAsk.BuildAWall);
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
                case DemoAsk.PickItUp: return w.Actors[0].CarryAmount > 0;
                case DemoAsk.KeepAway: dx = w.Kaiju.X - w.X[0]; dz = w.Kaiju.Z - w.Z[0]; return dx * dx + dz * dz > 16 * 16;   // HudState.NearLetsGo
                case DemoAsk.WalkToTheBridge: return Terraform.CircleHitsCell(w.X[0], w.Z[0], w.Config.Abilities.MinerTerraform.Reach, (int)markX, (int)markZ);
                case DemoAsk.StayWithAFriend: return dx * dx + dz * dz < 9;
                case DemoAsk.BreakMyWall: return p.BrokeMine;
                default: return false;
            }
        }

        /// <summary>Plays one ask; how many seconds he took, or -1.</summary>
        static double Play(DemoAsk ask, ClassId cls, int seed, double seconds, Action<World> before = null, bool safe = false, bool reads = true, Action<Player> who = null)
        {
            World w = Demo(seed, cls);
            before?.Invoke(w);
            var p = new Player(w) { Safe = safe, Reads = reads };
            who?.Invoke(p);
            double from = w.Match.Time, done = -1;
            int head = w.EventHead;
            DemoKit.Run(w, (int)(seconds * Hz), p.Keys, _ =>
            {
                if (done >= 0) return;
                for (; head < w.EventHead; head++) if (DemoAsks.Did(ask, w.Events[head % World.EventCapacity], w, 0)) done = w.Match.Time - from;
                if (done < 0 && Stands(ask, p, double.NaN, double.NaN)) done = w.Match.Time - from;
                if (done < 0) p.Do(ask);
            });
            Console.WriteLine($"[can be done] {ask} {cls} seed {seed}{(reads ? ", reading" : "")}: {(done < 0 ? "NEVER" : done.ToString("F0") + " s")}");
            return done;
        }

        // ---------------------------------------------------------------- the goal of each class

        [Test]
        public void TheGoalOfEveryClassCanBeFinishedFromTheStartOfAMatch([Values(1, 2, 3)] int seed, [Values] bool reads)
        {
            foreach (ClassId c in ClassIds.All)
            {
                double took = Play(DemoAsks.OfClass(c), c, seed, 235, null, false, reads, p => p.Follows = reads);   // who reads goes only where the screen points
                Assert.Greater(took, 0, c + ": " + DemoAsks.OfClass(c) + " was never finished before the hatch");
                Assert.Less(took, reads ? 200 : 180, c + " needed too long for a first goal");
            }
        }

        /// <summary>The fault this was written for: "Hold E at a bush" and no mark. Who has only the words goes past every bulb on his way to the hill, and
        /// the same player with the mark feeds the egg. The Miner needs his mark less: the walls stand round the hill he is sent to.</summary>
        [Test]
        public void WithoutTheMarkNobodyFindsTheBulb()
        {
            Player lost = null, led = null;   // biomass that somebody dropped on the hill may still come to him: so it is the bulb that is counted
            Play(DemoAsk.FeedTheEgg, ClassId.Farmer, 1, 120, null, true, true, p => { lost = p; p.Follows = true; p.NoMark = true; });
            Assert.AreEqual(0, lost.AtABulb, "this player knows something the screen did not say");
            Assert.That(Play(DemoAsk.FeedTheEgg, ClassId.Farmer, 1, 120, null, true, true, p => { led = p; p.Follows = true; }), Is.InRange(0.01, 60), "with the mark");
            Assert.Greater(led.AtABulb, 0);
        }

        /// <summary>The mark stands on a thing that can be used now, the nearest one; it stays there until that is used up.</summary>
        [Test]
        public void TheMarkLeadsToSomethingThatHasSomething()
        {
            World w = Demo(1, ClassId.Farmer);
            var mark = new GoalMark();
            var seen = new HashSet<(double, double)>();
            int bulbs = w.Nodes.Count(n => n.Kind == NodeKind.Biomass && n.Charges > 0);
            Assert.Greater(bulbs, 1);
            for (int k = 0; k < bulbs; k++)
            {
                Assert.IsTrue(mark.Look(w, 0, DemoAsk.FeedTheEgg, out double x, out double z));
                ResourceNode at = w.Nodes.Single(n => n.Kind == NodeKind.Biomass && n.X == x && n.Z == z);
                Assert.Greater(at.Charges, 0);
                Assert.IsTrue(seen.Add((x, z)));
                double Far(ResourceNode n) => Math.Sqrt((n.X - w.X[0]) * (n.X - w.X[0]) + (n.Z - w.Z[0]) * (n.Z - w.Z[0]));
                Assert.LessOrEqual(Far(at), w.Nodes.Where(n => n.Kind == NodeKind.Biomass && n.Charges > 0).Min(Far) + 1e-9, "the nearest");
                at.Charges = 0;
                w.Tick += GoalMark.EveryTicks;
            }
            Assert.IsFalse(mark.Look(w, 0, DemoAsk.FeedTheEgg, out _, out _), "nothing left: no mark");
            Assert.IsFalse(DemoAsks.Now(DemoAsk.FeedTheEgg, w, 0), "and no line");

            w = Demo(1, ClassId.Miner);
            Assert.IsTrue(mark.Look(w, 0, DemoAsk.OpenTheHillWall, out double wx, out double wz));
            int cell = (int)wz * w.Map.Width + (int)wx;
            Assert.IsTrue(w.Map.Cells[cell] == Cell.BreakableIntact || w.Map.Cells[cell] == Cell.BreakableCracked);
            Assert.Less(Math.Sqrt((wx - w.Map.Hill.X) * (wx - w.Map.Hill.X) + (wz - w.Map.Hill.Z) * (wz - w.Map.Hill.Z)), 12, "by the hill, as the line says, not at the egg");
            Assert.IsFalse(mark.Look(w, 0, DemoAsk.StandOnTheHill, out _, out _), "the hill has its own mark");
        }

        [Test]
        public void TheMarkDoesNotJumpBetweenTwoThatAreEquallyFar()
        {
            World w = Demo(1, ClassId.Farmer);
            ResourceNode[] two = w.Nodes.Where(n => n.Kind == NodeKind.Biomass && n.Charges > 0).Take(2).ToArray();
            foreach (ResourceNode n in w.Nodes) if (n.Kind == NodeKind.Biomass && Array.IndexOf(two, n) < 0) n.Charges = 0;
            var mark = new GoalMark();
            double mx = (two[0].X + two[1].X) / 2, mz = (two[0].Z + two[1].Z) / 2, dx = (two[1].X - two[0].X) * 0.03, dz = (two[1].Z - two[0].Z) * 0.03;
            double first = double.NaN;
            for (int k = 0; k < 10; k++)
            {
                w.X[0] = mx + (k % 2 == 0 ? dx : -dx);
                w.Z[0] = mz + (k % 2 == 0 ? dz : -dz);
                w.Tick += GoalMark.EveryTicks;
                Assert.IsTrue(mark.Look(w, 0, DemoAsk.FeedTheEgg, out double x, out double z));
                if (k == 0) first = x + z * 1000;
                Assert.AreEqual(first, x + z * 1000, 1e-9, "step " + k);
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
                Assert.Greater(Play(DemoAsk.KnockItDown, c, 1, 150, w => { Hatched(w, KaijuState.Crimson, 0); Near(w, w.Kaiju.X, w.Kaiju.Z + 4); }), 0, c + " and his friends never knocked it down");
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
        public void WhoeverDoesWhatTheGuideSaysFinishesEveryStep([Values] bool jobs, [Values(1, 2)] int seed, [Values] bool reads)
        {
            foreach (ClassId c in ClassIds.All)
            {
                World w = Demo(seed, c);
                var g = new GuidedMatch();
                g.Begin(w, new GuideMemory(), jobs);
                g.Tick(w, 0);
                var p = new Player(w) { Safe = true, Reads = reads };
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
                Console.WriteLine($"[guide] {c} jobs {jobs} seed {seed}{(reads ? ", reading" : "")}: on the hill at {here:F0} s;{path}");
                foreach (DemoAsk a in asked.Keys)
                {
                    Assert.IsTrue(done.ContainsKey(a), $"{c}: asked for {a} at {asked[a]:F0} s and it was never done;{path}");
                }
                Assert.Contains(DemoAsk.StandOnTheHill, asked.Keys);
                if (!jobs) Assert.That(here, Is.InRange(0, GuidedMatch.OneThingFor), c + " is on the hill in the first half minute");
            }
        }

        // ---------------------------------------------------------------- the egg, by a player who only reads

        /// <summary>He stands at the egg with a load.</summary>
        static void AtTheEgg(World w, CarryKind kind)
        {
            Near(w, w.Map.Shrine.X, w.Map.Shrine.Z + 2.4);
            w.Actors[0].Carry = kind;
            w.Actors[0].CarryAmount = 1;
        }

        /// <summary>The fault this was written for: the prompt at the egg named only the throw, and a player who pressed what it named never fed it. The
        /// same player feeds it at once now.</summary>
        [Test]
        public void AtTheEggTheScreenHasToNameTheButton([Values(CarryKind.Biomass, CarryKind.Corruption)] CarryKind kind)
        {
            DemoAsk ask = kind == CarryKind.Biomass ? DemoAsk.FeedTheEgg : DemoAsk.FeedCrystals;
            foreach (ClassId c in ClassIds.All)
            {
                World start = Demo(1, c);
                if (!Roles.MayDeliver(start, start.Actors[0], kind)) { Assert.AreEqual(CarryKind.Corruption, kind, c + " may not feed the egg"); continue; }
                Assert.Less(Play(ask, c, 1, 45, w => AtTheEgg(w, kind), true, true, p => p.NoEggPrompt = true), 0, c + ": this player knows something the screen did not say");
                Assert.That(Play(ask, c, 1, 45, w => AtTheEgg(w, kind), true), Is.InRange(0.01, 25), c + " and the prompt");
            }
        }

        [Test]
        public void WhoThrowsAtTheEggAsThePromptOffersFeedsIt()
        {
            foreach (ClassId c in ClassIds.All) Assert.Greater(Play(DemoAsk.FeedTheEgg, c, 2, 180, null, true, true, p => p.Throws = true), 0, c + " threw at the egg");
        }

        /// <summary>He misses, reads that it lies on the ground, picks it up and feeds the egg after all; until then the guide does not call it done.</summary>
        [Test]
        public void AMissedThrowIsPickedUpAndFedAfterAll()
        {
            foreach (ClassId c in ClassIds.All)
            {
                World w = Demo(1, c);
                foreach (Actor a in w.Actors) if (a.Id != 0) { a.Alive = false; a.Hp = 0; a.RespawnIn = 1e9; }   // nobody takes it away
                Near(w, w.Map.Shrine.X, w.Map.Shrine.Z + 6);
                DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.AddBiomass, 8, actor: 0));
                DemoHooks.BeginTick(w);
                var g = new GuidedMatch();
                g.Begin(w, new GuideMemory(), false);
                var p = new Player(w) { Reads = true, Safe = true };
                bool missed = false, again = false;
                double fed = -1;
                int head = w.EventHead;
                DemoKit.Run(w, 60 * Hz, p.Keys, _ =>
                {
                    g.Tick(w, 0);
                    for (; head < w.EventHead; head++) if (fed < 0 && DemoAsks.Did(DemoAsk.FeedTheEgg, w.Events[head % World.EventCapacity], w, 0)) fed = w.Match.Time;
                    if (fed >= 0) { p.Do(DemoAsk.None); return; }
                    if (w.Tick == 30) p.Aimed(w.Map.Shrine.X - 5, w.Map.Shrine.Z, 0);   // well beside it
                    DemoHooks.LooseLoad loose = DemoHooks.Loose(w, 0);
                    missed |= loose == DemoHooks.LooseLoad.MissedTheEgg;
                    again |= missed && w.Actors[0].CarryAmount > 0;
                    p.Do(w.Tick < 32 ? DemoAsk.None : w.Actors[0].CarryAmount == 0 && loose != DemoHooks.LooseLoad.None ? DemoAsk.PickItUp : DemoAsk.FeedTheEgg);
                });
                Assert.IsTrue(missed, c + ": it was no miss");
                Assert.IsTrue(again, c + " never got it back");
                Assert.Greater(fed, 0, c + " never fed it");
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
                bool line = Array.IndexOf(new[] { DemoAsk.PushThemOff, DemoAsk.FeedCrystals, DemoAsk.PickItUp, DemoAsk.DropTheLoad, DemoAsk.KeepAway, DemoAsk.KnockItDown, DemoAsk.HandOver }, a) >= 0;
                Assert.IsTrue(step || cls || line, a + " is played by no test of this file");
            }
        }
    }
}
