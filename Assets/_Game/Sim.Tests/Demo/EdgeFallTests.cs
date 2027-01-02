using System;
using CriticalMass.Net;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>The rule behind -edgeFall (DemoConfig.Edge): a stomp throws fighters off the island, a player can leap off it, and nothing else crosses the rim.</summary>
    public sealed class EdgeFallTests
    {
        const int Hz = 30;
        /// <summary>A step from the sky at the south rim of the shrine's island, and the way out.</summary>
        const double RimX = 56, RimZ = 3.47;

        static World Match(bool on, int seed = 77, ClassId cls = ClassId.Farmer) => DemoKit.Sandbox(seed, cls, c => c.Depth.Demo.Edge.On = on);

        static InputFrame Out(bool jump = false, double x = 0, double z = -1)
        {
            InputFrame f = DemoKit.Still();
            f.MoveX = x;
            f.MoveZ = z;
            f.Jump = jump;
            return f;
        }

        static void Put(World w, int id, double x = RimX, double z = RimZ)
        {
            w.X[id] = w.PrevX[id] = (float)x;
            w.Z[id] = w.PrevZ[id] = (float)z;
            w.Actors[id].SpawnProtect = 0;
            w.Actors[id].StandUp = 0;
        }

        /// <summary>The player at the rim, everybody else held still, the first seconds of the match over.</summary>
        static World AtTheRim(bool on, ClassId cls = ClassId.Farmer)
        {
            World w = Match(on, 77, cls);
            DemoKit.Run(w, 6 * Hz, DemoKit.Still());
            w.Demo.Roster.Frozen = true;
            Put(w, 0);
            DemoKit.Run(w, 10, Out());
            Assert.IsTrue(w.Actors[0].Alive);
            return w;
        }

        static void Leap(World w)
        {
            DemoKit.Run(w, 1, Out(true));
            DemoKit.Run(w, 8, Out());
            Assert.IsTrue(w.Actors[0].Alive, "the first press is refused");
            Assert.AreEqual(w.Demo.Edge != null, DemoHooks.LeapOffered(w, 0), "and the second one is offered");
            DemoKit.Run(w, 1, Out(true));
        }

        static int Foe(World w)
        {
            int id = 1;
            while (w.Actors[id].Team == w.Actors[0].Team || !w.Actors[id].Alive || DemoHooks.Benched(w, id)) id++;
            return id;
        }

        static SimEvent Last(World w, SimEventType type)
        {
            for (int e = w.EventHead - 1; e >= Math.Max(0, w.EventHead - World.EventCapacity); e--) if (w.Events[e % World.EventCapacity].Type == type) return w.Events[e % World.EventCapacity];
            return null;
        }

        /// <summary>The grown kaiju of this side stomps with this point as its middle, now.</summary>
        static void Stomp(World w, KaijuState whose, double x, double z)
        {
            w.Demo.Roster.Frozen = false;   // a held field holds the kaiju too
            Kaiju k = w.Kaiju;
            k.State = whose;
            k.KoIn = 0;
            k.X = w.Map.Hill.X;
            k.Z = w.Map.Hill.Z;
            k.TelegraphX = x;
            k.TelegraphZ = z;
            k.TelegraphIn = 0.01;
        }

        static World Hatched(bool on, ClassId cls = ClassId.Farmer)
        {
            World w = Match(on, 77, cls);
            DemoKit.Run(w, 30, DemoKit.Still());
            w.ForceHatch = true;
            DemoKit.Run(w, 8 * Hz, DemoKit.Still());
            Assert.IsTrue(w.Match.Hatched);
            w.Demo.Roster.Frozen = true;
            for (int i = 0; i < w.ActorCount; i++) w.Actors[i].SpawnProtect = 0;
            return w;
        }

        // ------------------------------------------------------------------ off

        [Test]
        public void OffIsTheOldMatchBitForBit()
        {
            Assert.IsFalse(new DemoConfig().Edge.On);
            Assert.IsFalse(DemoKit.Sandbox().Config.Depth.Demo.Edge.On);
            Assert.IsFalse(GameConfig.CreateDefault().Depth.Demo.Edge.On);
            World a = Match(false), b = DemoKit.Sandbox(77, ClassId.Farmer, c => { c.Depth.Demo.Edge.SlamThrow = 9; c.Depth.Demo.Edge.FallSeconds = 3; });
            Assert.AreEqual(ConfigHash.Of(a.Config), ConfigHash.Of(b.Config), "off: its numbers are in no fingerprint");
            Assert.AreNotEqual(ConfigHash.Of(a.Config), ConfigHash.Of(Match(true).Config));
            Assert.IsNull(a.Demo.Edge);
            Assert.IsNull(DemoKit.Normal().Demo, "the full game has none of it");
            for (int t = 0; t < 60; t++)
            {
                DemoKit.Run(a, Hz);
                DemoKit.Run(b, Hz);
                Assert.AreEqual(StateHash.Of(a), StateHash.Of(b), "second " + t);
            }
        }

        [Test]
        public void TheSameSeedTwiceIsTheSameMatch()
        {
            World a = Match(true), b = Match(true);
            Assert.AreEqual(ConfigHash.Of(a.Config), ConfigHash.Of(b.Config));
            for (int t = 0; t < 300; t++)
            {
                DemoKit.Run(a, Hz);
                DemoKit.Run(b, Hz);
                Assert.AreEqual(StateHash.Of(a), StateHash.Of(b), "second " + t);
            }
            World c = AtTheRim(true), d = AtTheRim(true);
            Leap(c);
            Leap(d);
            DemoKit.Run(c, 7 * Hz, DemoKit.Still());
            DemoKit.Run(d, 7 * Hz, DemoKit.Still());
            Assert.AreEqual(1, c.Actors[0].Deaths);
            Assert.AreEqual(StateHash.Of(c), StateHash.Of(d), "with a leap in it");
        }

        // ------------------------------------------------------------------ the question for the words on the screen

        static readonly double[] WayX = { 1, 1, 0, -1, -1, -1, 0, 1 }, WayZ = { 0, 1, 1, 1, 0, -1, -1, -1 };

        /// <summary>The player alive and on his feet again in the middle of this cell, with no jump told.</summary>
        static void Again(World w, double x, double z)
        {
            Actor a = w.Actors[0];
            if (!a.Alive) a.RespawnIn = 0.01;
            for (int t = 0; t < 3 * Hz && (!a.Alive || a.AirLen > 0); t++) DemoKit.Run(w, 1, DemoKit.Still());
            Assert.IsTrue(a.Alive);
            a.HitStunTicks = 0;
            a.JumpBuffer = 0;
            a.Hp = a.MaxHp;
            w.Demo.Edge.ToldTick[0] = World.NeverTick;
            Put(w, 0, x, z);
            DemoKit.Run(w, 6, DemoKit.Still());
        }

        [Test]
        public void TheQuestionAnswersWhatThePressThenDoesAllRoundTheRim()
        {
            World w = AtTheRim(true);
            int yes = 0, no = 0, offeredNo = 0, seen = 0, wide = w.Map.Width;
            for (int c = 0; c < w.Map.Cells.Length; c++)
            {
                double x = c % wide + 0.5, z = c / wide + 0.5;
                if (!Collide.FootprintClear(w, 0, x, z)) continue;
                if (!DemoHooks.OpenSky(w, x + 1, z) && !DemoHooks.OpenSky(w, x - 1, z) && !DemoHooks.OpenSky(w, x, z + 1) && !DemoHooks.OpenSky(w, x, z - 1)) continue;
                if (seen++ % 8 != 0) continue;   // every eighth rim cell, eight ways each
                for (int d = 0; d < 8; d++)
                {
                    Again(w, x, z);
                    DemoKit.Run(w, 10, Out(false, WayX[d], WayZ[d]));
                    DemoKit.Run(w, 1, Out(true, WayX[d], WayZ[d]));
                    DemoKit.Run(w, 6, Out(false, WayX[d], WayZ[d]));
                    int e = (d + (d + seen) % 3) % 8;   // on the same way, or turned by 45 or 90 degrees
                    DemoKit.Run(w, 8, Out(false, WayX[e], WayZ[e]));
                    string at = "cell " + x + "/" + z + ", way " + d + " then " + e;
                    Assert.IsTrue(w.Actors[0].Alive, at);
                    ulong before = StateHash.Of(w);
                    bool offered = DemoHooks.LeapOffered(w, 0), says = DemoHooks.NextPressLeaps(w, 0);
                    Assert.AreEqual(before, StateHash.Of(w), "asking changes nothing: " + at);
                    DemoKit.Run(w, 1, Out(true, WayX[e], WayZ[e]));
                    Assert.AreEqual(says, !w.Actors[0].Alive, at);
                    if (says) yes++; else no++;
                    if (offered && !says) offeredNo++;
                }
            }
            TestContext.WriteLine("next press: " + yes + " leaps, " + no + " not, " + offeredNo + " of them although a first press was just refused");
            Assert.Greater(yes, 50);
            Assert.Greater(no, 50);
            Assert.Greater(offeredNo, 10, "the cases the words were wrong in");
        }

        [Test]
        public void TheQuestionIsNoWhileSomethingHoldsHisJump()
        {
            World w = DemoKit.Sandbox(77, ClassId.Farmer, c => { c.Depth.Demo.Edge.On = true; c.Depth.Moves.JumpEvade = true; });
            Assert.IsFalse(DemoHooks.NextPressLeaps(w, 0));
            Assert.IsFalse(DemoHooks.NextPressLeaps(w, -1));
            Assert.IsFalse(DemoHooks.NextPressLeaps(null, 0));
            DemoKit.Run(w, 6 * Hz, DemoKit.Still());
            w.Demo.Roster.Frozen = true;
            Put(w, 0);
            DemoKit.Run(w, 10, Out());
            DemoKit.Run(w, 1, Out(true));
            DemoKit.Run(w, 8, Out());
            Assert.IsTrue(DemoHooks.NextPressLeaps(w, 0));

            w.Actors[0].HitStunTicks = 3;
            Assert.IsFalse(DemoHooks.NextPressLeaps(w, 0), "staggered");
            w.Actors[0].HitStunTicks = 0;
            w.Moves.Movement.JumpRelockUntil[0] = w.Tick + 2;
            Assert.IsFalse(DemoHooks.NextPressLeaps(w, 0), "the jump is locked");
            DemoKit.Run(w, 1, Out());
            Assert.IsTrue(DemoHooks.NextPressLeaps(w, 0), "the next step is the first one free");
            w.Moves.Movement.JumpRelockUntil[0] = w.Tick + 2;
            DemoKit.Run(w, 1, Out(true));
            Assert.IsTrue(w.Actors[0].Alive, "and the press in it did not leap");

            World far = AtTheRim(true);
            DemoKit.Run(far, 1, Out(true));
            DemoKit.Run(far, 2 * Hz, Out());
            Assert.IsFalse(DemoHooks.NextPressLeaps(far, 0), "forgotten");
            World off = AtTheRim(false);
            DemoKit.Run(off, 1, Out(true));
            DemoKit.Run(off, 8, Out());
            Assert.IsFalse(DemoHooks.NextPressLeaps(off, 0));
        }

        [Test]
        public void ASlideThatStopsAtTheRimNeverEndsInALeapInThatSameTick()
        {
            World w = DemoKit.Sandbox(77, ClassId.Farmer, c => { c.Depth.Demo.Edge.On = true; c.Depth.Moves.Slide = true; });
            DemoKit.Run(w, 6 * Hz, DemoKit.Still());
            w.Demo.Roster.Frozen = true;
            Put(w, 0);
            DemoKit.Run(w, 10, Out());
            DemoKit.Run(w, 1, Out(true));
            DemoKit.Run(w, 8, Out());
            Assert.IsTrue(DemoHooks.NextPressLeaps(w, 0), "without a slide the next press leaps");

            MovementMovesState m = w.Moves.Movement;
            m.SlideStart[0] = w.Tick;   // in the middle of a slide, straight at the rim he stands at
            m.SlideDirX[0] = 0;
            m.SlideDirZ[0] = -1;
            Assert.IsFalse(DemoHooks.NextPressLeaps(w, 0), "no warning is up");
            DemoKit.Run(w, 1, Out(true));
            Assert.AreEqual(-1, m.SlideStart[0], "the rim stopped the slide, and the walk had the same tick");
            Assert.IsTrue(w.Actors[0].Alive, "so the press in it is no leap");
            Assert.AreEqual(0, w.Actors[0].AirLen);

            Assert.IsTrue(DemoHooks.NextPressLeaps(w, 0), "the next tick is like any other: the warning is up");
            DemoKit.Run(w, 1, Out());
            Assert.IsTrue(w.Actors[0].Alive, "the press that was refused does not come back as a leap");
            Assert.IsTrue(DemoHooks.NextPressLeaps(w, 0));
            DemoKit.Run(w, 1, Out(true));
            Assert.IsFalse(w.Actors[0].Alive, "a new press leaps");
        }

        [Test]
        public void AMatchThatIsAskedEveryTickIsTheSameMatch()
        {
            World a = Match(true), b = Match(true);
            DemoKit.Run(a, 6 * Hz, DemoKit.Still());
            DemoKit.Run(b, 6 * Hz, DemoKit.Still());
            Put(a, 0);
            Put(b, 0);
            int yes = 0;
            for (int t = 0; t < 60 * Hz; t++)
            {
                InputFrame press = Out(t % (2 * Hz) == 20);   // always a first press: the offer runs out in between
                DemoKit.Run(a, 1, press);
                DemoKit.Run(b, 1, Out(t % (2 * Hz) == 20));
                for (int i = 0; i < b.ActorCount; i++) if (DemoHooks.NextPressLeaps(b, i)) yes++;
                if (t % 10 == 0) Assert.AreEqual(StateHash.Of(a), StateHash.Of(b), "tick " + t);
            }
            Assert.Greater(yes, 100, "the whole sum was asked for, not only its first line");
        }

        // ------------------------------------------------------------------ the sky

        [Test]
        public void OnlyTheEmptinessRoundTheIslandsIsSky()
        {
            World w = Match(true);
            Assert.IsTrue(DemoHooks.OpenSky(w, RimX, 2.5));
            Assert.IsTrue(DemoHooks.OpenSky(w, RimX, -3), "off the map");
            Assert.IsFalse(DemoHooks.OpenSky(w, RimX, 4.5), "ground");
            MapGrid.SetCell(w, 50, 10, Cell.Void);
            Assert.IsFalse(DemoHooks.OpenSky(w, 50.5, 10.5), "a hole somebody dug");
            MapGrid.SetCell(w, 56, 3, Cell.Void);
            Assert.IsFalse(DemoHooks.OpenSky(w, 56.5, 3.5), "also one that breaks the rim");

            string[] rows = { "      ", " .... ", " .  . ", " .~ . ", " .... ", "  ==  ", "      " };
            var m = new MapDef { Width = 6, Height = rows.Length, Cells = new byte[6 * rows.Length] };
            for (int i = 0; i < m.Cells.Length; i++)
            {
                char c = rows[i / 6][i % 6];
                m.Cells[i] = c == '.' ? Cell.Floor : c == '~' ? Cell.Water : c == '=' ? Cell.Bridge : Cell.Void;
            }
            bool[] sky = EdgeDemoState.OpenSky(m);
            Assert.IsTrue(sky[0]);
            Assert.IsFalse(sky[2 * 6 + 2], "empty, with ground all round it");
            Assert.IsFalse(sky[3 * 6 + 2], "water");
            Assert.IsTrue(sky[5 * 6 + 2], "under a bridge");
        }

        // ------------------------------------------------------------------ the leap

        [Test]
        public void OnlyTheSecondPressTheSameWayLeaps()
        {
            World w = AtTheRim(true);
            DemoKit.Run(w, 1, Out(true));
            DemoKit.Run(w, 8, Out());
            Assert.IsTrue(w.Actors[0].Alive);
            Assert.IsNotNull(Last(w, SimEventType.JumpRefused), "refused and said, as ever");
            DemoKit.Run(w, 2 * Hz, Out());
            Assert.IsFalse(DemoHooks.LeapOffered(w, 0), "after a second and a half it is forgotten");
            DemoKit.Run(w, 1, Out(true));
            DemoKit.Run(w, 8, Out());
            Assert.IsTrue(w.Actors[0].Alive, "so this is a first press again");

            DemoKit.Run(w, 2 * Hz, Out());
            DemoKit.Run(w, 1, Out(true));
            DemoKit.Run(w, 8, Out());
            Assert.IsTrue(DemoHooks.LeapOffered(w, 0));
            DemoKit.Run(w, 8, Out(false, 0, 1));
            DemoKit.Run(w, 1, Out(true, 0, 1));
            DemoKit.Run(w, 20, Out(false, 0, 1));
            Assert.IsTrue(w.Actors[0].Alive, "another way is another jump");
            Assert.AreEqual(0, w.Actors[0].Deaths);

            World runs = AtTheRim(true);
            Put(runs, 0, 53.5, RimZ);
            for (int i = 0; i < 3 * Hz && runs.X[0] < 58; i++) DemoKit.Run(runs, 1, Out(i % 8 == 0, 1, -0.5));
            Assert.IsTrue(runs.Actors[0].Alive, "who runs along the rim and hops is not at it to leap");

            World held = AtTheRim(true);
            DemoKit.Run(held, 3 * Hz, Out(true));
            Assert.IsTrue(held.Actors[0].Alive, "a key that only stays down is one press");

            World off = AtTheRim(false);
            for (int i = 0; i < 10; i++) { DemoKit.Run(off, 1, Out(true)); DemoKit.Run(off, 8, Out()); }
            Assert.IsTrue(off.Actors[0].Alive, "without the rule he can press as often as he likes");
        }

        [Test]
        public void WhoLeapsWithNoEnemyAtHimComesBackBesideTheSpotAndNotInHisBase()
        {
            World w = AtTheRim(true);
            Leap(w);
            Actor a = w.Actors[0];
            Assert.IsFalse(a.Alive);
            Assert.AreEqual(1, a.Deaths, "a full knock-out");
            Assert.AreEqual(DamageCause.Fall, a.LastCause);
            Assert.AreEqual(-1, a.LastAttacker);
            Assert.AreEqual(-1, Last(w, SimEventType.Death).B);
            Assert.IsTrue(DemoHooks.Falling(w, 0));
            Assert.IsTrue(DemoHooks.BackBeside(w, 0));
            Assert.AreEqual(w.Config.Respawn.DelaySeconds + 1, a.RespawnIn, 0.05, "the fall and the whole wait");
            Assert.IsFalse(DemoHooks.OpenSky(w, w.X[0], w.Z[0]), "where he is asked for is still the island");
            DemoKit.Run(w, Hz + 1, DemoKit.Still());
            Assert.IsFalse(DemoHooks.Falling(w, 0), "a second");
            int down = 0;
            while (!a.Alive && down < 20 * Hz) { DemoKit.Run(w, 1, DemoKit.Still()); down++; }
            Assert.Greater(down, 4.8 * Hz);
            double x = w.X[0] - RimX, z = w.Z[0] - RimZ;
            Assert.Less(Math.Sqrt(x * x + z * z), 5, "beside the spot");
            Assert.Less(Math.Sqrt(x * x + z * z) / w.Config.Class(a.Cls).MoveSpeed, 5, "and on foot he had been there sooner");
            Assert.IsTrue(Collide.FootprintClear(w, 0, w.X[0], w.Z[0]));
            Assert.AreEqual(a.MaxHp, a.Hp);
            // the next one is an ordinary one again
            a.SpawnProtect = 0;
            a.StandUp = 0;
            Damage.ApplyHit(w, 0, 999, Foe(w), w.X[0], w.Z[0], DamageCause.Melee, 0, -1, 0, 0);
            Assert.IsFalse(DemoHooks.BackBeside(w, 0));
            Assert.IsFalse(DemoHooks.Falling(w, 0));
            DemoKit.Run(w, 8 * Hz, DemoKit.Still());
            PadDef pad = w.Map.Pads[(int)a.Team];
            Assert.Less(Math.Abs(w.X[0] - pad.X) + Math.Abs(w.Z[0] - pad.Z), 14);
        }

        [Test]
        public void AfterAnEnemysHitItIsThatEnemysKnockOut()
        {
            foreach (bool late in new[] { false, true })
            {
                World w = AtTheRim(true);
                int foe = Foe(w), kills = w.Actors[foe].Kills;
                Assert.Greater(Damage.ApplyHit(w, 0, 5, foe, RimX, RimZ + 1, DamageCause.Melee, 0, -1, 0, 0), 0);
                DemoKit.Run(w, late ? 5 * Hz + 2 : 3 * Hz, Out());
                Leap(w);
                Actor a = w.Actors[0];
                Assert.AreEqual(1, a.Deaths);
                Assert.AreEqual(late ? -1 : foe, a.LastAttacker);
                Assert.AreEqual(late ? kills : kills + 1, w.Actors[foe].Kills);
                Assert.AreEqual(late ? -1 : foe, Last(w, SimEventType.Death).B);
                DemoKit.Run(w, 8 * Hz, DemoKit.Still());
                Assert.IsTrue(a.Alive);
                PadDef pad = w.Map.Pads[(int)a.Team];
                double d = Math.Sqrt((w.X[0] - pad.X) * (w.X[0] - pad.X) + (w.Z[0] - pad.Z) * (w.Z[0] - pad.Z));
                if (late) Assert.Greater(d, 30, "nobody hit him for five seconds: beside the spot");
                else Assert.Less(d, 10, "his base");
            }
        }

        [Test]
        public void AFullBagGoesDownWithHim()
        {
            World w = AtTheRim(true);
            Actor a = w.Actors[0];
            a.Carry = CarryKind.Biomass;
            a.CarryAmount = 12;
            int piles = Piles(w);
            Leap(w);
            Assert.AreEqual(CarryKind.None, a.Carry);
            Assert.AreEqual(0, a.CarryAmount);
            Assert.AreEqual(0, a.CarryMeat);
            Assert.AreEqual(12, a.LostCargo.Amount, "the board can say what it was");
            DemoKit.Run(w, 7 * Hz, DemoKit.Still());
            Assert.IsTrue(a.Alive);
            Assert.AreEqual(0, a.CarryAmount);
            Assert.AreEqual(piles, Piles(w), "nothing lies at the rim for him to pick up again");
        }

        static int Piles(World w)
        {
            int n = 0;
            foreach (int u in w.Demo.Biomass.PileUnits) n += u;
            return n;
        }

        [Test]
        public void TheLastSecondAndTheHatchFindHimInTheAir()
        {
            World w = AtTheRim(true);
            w.Match.Time = w.Config.MatchSeconds - 0.9;
            w.Demo.Roster.Frozen = false;   // and the clock
            Leap(w);
            Assert.AreEqual(1, w.Actors[0].Deaths);
            DemoKit.Run(w, 5 * Hz, DemoKit.Still());
            Assert.AreEqual(MatchPhase.Ended, w.Match.Phase);
            Assert.AreEqual(1, w.Actors[0].Deaths);

            w = AtTheRim(true);
            Leap(w);
            w.ForceHatch = true;
            DemoKit.Run(w, 9 * Hz, DemoKit.Still());
            Assert.IsTrue(w.Match.Hatched);
            Assert.IsTrue(w.Actors[0].Alive);
            Assert.Less(w.Z[0], 10, "beside the spot, hatch or not");
        }

        [Test]
        public void AClassPickedOnTheBoardDoesNotBringHimBackSooner()
        {
            World w = AtTheRim(true);
            Leap(w);
            DemoKit.Run(w, 2 * Hz, DemoKit.Still());
            double left = w.Actors[0].RespawnIn;
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.SwitchClass, 0, ClassId.Warrior, 0));
            DemoKit.Run(w, 1, DemoKit.Still());
            Assert.IsFalse(w.Actors[0].Alive);
            Assert.AreEqual(left, w.Actors[0].RespawnIn, 0.1);
            DemoKit.Run(w, 5 * Hz, DemoKit.Still());
            Assert.IsTrue(w.Actors[0].Alive);
            Assert.AreEqual(ClassId.Warrior, w.Actors[0].Cls);
            Assert.Less(w.Z[0], 10);

            // an enemy's knock-out: the pick brings him back at once, as after every other one, only not out of the air
            w = AtTheRim(true);
            Damage.ApplyHit(w, 0, 5, Foe(w), RimX, RimZ + 1, DamageCause.Melee, 0, -1, 0, 0);
            DemoKit.Run(w, Hz, Out());
            Leap(w);
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.SwitchClass, 0, ClassId.Warrior, 0));
            DemoKit.Run(w, 20, DemoKit.Still());
            Assert.IsFalse(w.Actors[0].Alive, "he still falls");
            DemoKit.Run(w, 15, DemoKit.Still());
            Assert.IsTrue(w.Actors[0].Alive);
            Assert.Greater(w.Z[0], 20, "in his base");
        }

        [Test]
        public void AComputerFighterNeverLeaps()
        {
            World w = AtTheRim(true);
            w.Actors[0].IsHuman = false;
            for (int i = 0; i < 10; i++) { DemoKit.Run(w, 1, Out(true)); DemoKit.Run(w, 8, Out()); }
            Assert.IsTrue(w.Actors[0].Alive);
            Assert.IsFalse(DemoHooks.LeapOffered(w, 0));
        }

        // ------------------------------------------------------------------ the stomp

        [Test]
        public void AStompThrowsAnEnemyOverTheRimAndNobodyOfItsOwnSide()
        {
            foreach (bool on in new[] { false, true })
            {
                World w = Hatched(on);
                Put(w, 0);
                Stomp(w, KaijuState.Crimson, RimX, RimZ + 0.4);
                DemoKit.Run(w, 20, DemoKit.Still());
                Actor a = w.Actors[0];
                Assert.Less(a.Hp, a.MaxHp, "it hit him");
                Assert.AreEqual(!on, a.Alive);
                if (!on) { Assert.GreaterOrEqual(w.Z[0], 3.4, "the rim stops him"); continue; }
                Assert.AreEqual(DamageCause.Fall, a.LastCause);
                Assert.AreEqual(Damage.KaijuSource, a.LastAttacker);
                Assert.IsFalse(DemoHooks.BackBeside(w, 0), "an enemy did it: he comes back in his base");
                Assert.Less(Last(w, SimEventType.Death).DirZ, -0.9, "outward");

                World own = Hatched(true);
                Put(own, 0);
                Stomp(own, KaijuState.Azure, RimX, RimZ + 0.4);
                DemoKit.Run(own, 20, DemoKit.Still());
                Assert.IsTrue(own.Actors[0].Alive);
                Assert.AreEqual(own.Actors[0].MaxHp, own.Actors[0].Hp, 1e-9, "his own side's kaiju does not even hurt him");
                Assert.AreEqual(RimZ, own.Z[0], 0.1);
            }
        }

        [Test]
        public void AStompThrowIsTheKaijusEvenAfterAFightersHit()
        {
            World w = Hatched(true);
            Put(w, 0);
            int foe = Foe(w), kills = w.Actors[foe].Kills;
            Damage.ApplyHit(w, 0, 5, foe, RimX, RimZ + 1, DamageCause.Melee, 0, -1, 0, 0);
            Stomp(w, KaijuState.Crimson, RimX, RimZ + 0.4);
            DemoKit.Run(w, 20, DemoKit.Still());
            Assert.IsFalse(w.Actors[0].Alive);
            // hunt 4 H1 (the integrator's ruling): the 5 s rule is for leaps only; the stomp threw him, so the kaiju has the knock-out
            Assert.AreEqual(Damage.KaijuSource, w.Actors[0].LastAttacker);
            Assert.AreEqual(kills, w.Actors[foe].Kills, "the fighter who hit him before gets no knock-out for it");
        }

        [Test]
        public void AStompIntoAHoleOrTooFarFromTheRimThrowsNobodyOver()
        {
            World w = Hatched(true);
            for (int x = 53; x < 60; x++) MapGrid.SetCell(w, x, 9, Cell.Void);
            Put(w, 0, 56, 10.47);
            Stomp(w, KaijuState.Crimson, 56, 10.9);
            DemoKit.Run(w, 40, DemoKit.Still());
            Assert.Less(w.Actors[0].Hp, w.Actors[0].MaxHp);
            Assert.IsTrue(w.Actors[0].Alive, "a hole in the island is not the sky");

            w = Hatched(true);
            Put(w, 0, RimX, RimZ + 1.5);
            Stomp(w, KaijuState.Crimson, RimX, RimZ + 1.9);
            DemoKit.Run(w, 40, DemoKit.Still());
            Assert.Less(w.Actors[0].Hp, w.Actors[0].MaxHp);
            Assert.IsTrue(w.Actors[0].Alive, "the push ends before the rim");
            Assert.IsTrue(Collide.FootprintClear(w, 0, w.X[0], w.Z[0]));
        }

        [Test]
        public void WhatSavesHimFromTheStompSavesHimFromTheFall()
        {
            World w = Hatched(true);
            Put(w, 0);
            InputFrame dash = Out(false, 1, 0);
            dash.Dodge = true;
            DemoKit.Run(w, 1, dash);
            Stomp(w, KaijuState.Crimson, w.X[0], w.Z[0] + 0.4);
            DemoKit.Run(w, 30, Out(false, 1, 0));
            Assert.IsTrue(w.Actors[0].Alive);
            Assert.AreEqual(w.Actors[0].MaxHp, w.Actors[0].Hp, 1e-9, "the dash took him out of it");

            w = Hatched(true);
            Put(w, 0);
            DemoKit.Run(w, 6, Out(false, 1, 0));
            DemoKit.Run(w, 2, Out(true, 1, 0));
            Assert.Greater(w.Actors[0].AirLen, 0);
            Stomp(w, KaijuState.Crimson, w.X[0], w.Z[0] + 0.4);
            DemoKit.Run(w, 1, Out(false, 1, 0));
            Assert.IsTrue(w.Actors[0].Alive);
            Assert.AreEqual(w.Actors[0].MaxHp, w.Actors[0].Hp, 1e-9, "he jumped over it");
        }

        // ------------------------------------------------------------------ everything else stops at the rim

        [Test]
        public void NoWalkDashWeaponOrBlastCrossesTheRim()
        {
            World w = AtTheRim(true);
            Actor a = w.Actors[0];
            int foe = Foe(w);
            void Stands(string what)
            {
                Assert.IsTrue(a.Alive, what);
                Assert.GreaterOrEqual(w.Z[0], 3.39, what);
                Put(w, 0);
                a.Hp = a.MaxHp;
            }
            DemoKit.Run(w, 3 * Hz, Out());
            Stands("walking");
            InputFrame dash = Out();
            dash.Dodge = true;
            DemoKit.Run(w, 1, dash);
            DemoKit.Run(w, Hz, Out());
            Stands("a dash");
            foreach (DamageCause cause in new[] { DamageCause.Melee, DamageCause.Explosion, DamageCause.KaijuMelee })
            {
                Damage.ApplyHit(w, 0, 5, cause == DamageCause.KaijuMelee ? Damage.KaijuSource : foe, RimX, RimZ + 1, cause, 0, -1, 6, 10);
                DemoKit.Run(w, Hz, DemoKit.Still());
                Stands("a push of " + cause);
            }
        }
    }
}
