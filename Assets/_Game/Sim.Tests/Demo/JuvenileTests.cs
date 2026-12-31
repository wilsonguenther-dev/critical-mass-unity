using System;
using CriticalMass.Net;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>
    /// The young kaiju on its walk. Whole bot matches, ten minutes on each of 20 seeds: it is never in a wall or over a hole,
    /// never stands still longer than six seconds, visits at least four areas, spends its time evenly between the two sides,
    /// never stands on the hill, in a base or in the shrine, and turns and moves smoothly.
    /// </summary>
    [TestFixture]
    public sealed class JuvenileTests
    {
        const int Hz = 30, Minutes = 10;

        static void Stroll(int seed)
        {
            World w = DemoKit.Sandbox(seed);
            JuvenileDemoState s = DemoHooks.YoungKaiju(w);
            Assert.IsNotNull(s, "a sandbox match has a young kaiju");
            double ax = s.X, az = s.Z, far = 0, lastSpeed = 0, fastest = 0, slide = 0, crab = 0;
            int hardStops = 0;
            int since = 0, worstStill = 0, brushing = 0, worstBrush = 0, badGround = 0, hops = 0;
            string where = "";
            DemoKit.Run(w, Minutes * 60 * Hz, null, x =>
            {
                bool hopped = s.Hops != hops;
                hops = s.Hops;
                if (!MapGrid.IsWalkable(x.Map, JsMath.FloorToInt(s.X), JsMath.FloorToInt(s.Z)) || !JuvenileWalk.Fits(x.Map, s.X, s.Z, 0.4))
                {
                    badGround++;
                    where = $"({s.X:F2}, {s.Z:F2}) at tick {x.Tick}";
                }
                brushing = JuvenileWalk.Fits(x.Map, s.X, s.Z, JuvenileWalk.WalkR - 0.02) ? 0 : brushing + 1;
                worstBrush = Math.Max(worstBrush, brushing);
                Assert.IsFalse(JuvenileWalk.KeepsOut(x, s.X, s.Z), $"seed {seed} tick {x.Tick}: on the hill, in a base, in the shrine or in a bush at ({s.X:F1}, {s.Z:F1})");

                double dx = s.X - ax, dz = s.Z - az;
                if (dx * dx + dz * dz > 0.25) { ax = s.X; az = s.Z; since = x.Tick; }
                worstStill = Math.Max(worstStill, x.Tick - since);

                double mx = s.X - s.PrevX, mz = s.Z - s.PrevZ, step = Math.Sqrt(mx * mx + mz * mz);
                far += step;
                double turn = Math.Abs(PhysicsFeel.AngleDelta(s.Facing, s.PrevFacing)) * 180 / Math.PI * Hz;
                Assert.LessOrEqual(turn, 121, $"seed {seed} tick {x.Tick}: turns with weight, never snaps");
                if (hopped) { lastSpeed = 0; return; }
                fastest = Math.Max(fastest, step * Hz);
                Assert.LessOrEqual(step * Hz - lastSpeed, 0.2, $"seed {seed} tick {x.Tick}: eases into its walk");
                if (lastSpeed - step * Hz > 0.5) hardStops++;
                lastSpeed = step * Hz;
                // Feet do not slide sideways: it goes where it faces.
                if (step > 1e-6)
                {
                    double off = Math.Abs(PhysicsFeel.AngleDelta(JsMath.Atan2(mz, mx), s.Facing));
                    slide = Math.Max(slide, off * 180 / Math.PI);
                    crab += step * JsMath.Sin(Math.Min(off, Math.PI / 2));
                }
            });
            int areas = 0, west = 0, east = 0;
            for (int a = 0; a < s.Visits.Length; a++)
            {
                if (s.Visits[a] > 0) areas++;
                int side = JuvenileWalk.SideOfArea(a);
                if (side < 0) west += s.Visits[a]; else if (side > 0) east += s.Visits[a];
            }
            Console.WriteLine($"[young kaiju] seed {seed}: {w.Tick} ticks, walked {far:F0} u, top speed {fastest:F2}, visits {string.Join("/", s.Visits)} (west {west}, east {east}), " +
                              $"longest still {worstStill / (double)Hz:F1} s, hops {s.Hops}, longest brush {worstBrush} ticks, hard stops {hardStops}, worst sideways step {slide:F0} deg, sideways {crab:F1} u in all, bad ground {badGround} {where}");
            Assert.AreEqual(0, badGround, "never in a wall or over a hole: " + where);
            Assert.LessOrEqual(worstBrush, Hz, "a wall put up against it is shuffled away from within a second");
            Assert.LessOrEqual(worstStill, 6 * Hz, "never still for longer than six seconds");
            Assert.GreaterOrEqual(areas, 4, "it visits at least four areas");
            Assert.LessOrEqual(Math.Abs(west - east), 3, "both sides get their turn");
            Assert.LessOrEqual(slide, 10, "it walks the way it faces");
            Assert.LessOrEqual(s.Hops, 1, "it only hops when the ground goes away");
            Assert.LessOrEqual(hardStops, 1, "it slows into a stop");
        }

        [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)]
        public void ItStrollsForTenMinutes_A(int seed) => Stroll(seed);

        [TestCase(6)] [TestCase(7)] [TestCase(8)] [TestCase(9)] [TestCase(10)]
        public void ItStrollsForTenMinutes_B(int seed) => Stroll(seed);

        [TestCase(11)] [TestCase(12)] [TestCase(13)] [TestCase(14)] [TestCase(15)]
        public void ItStrollsForTenMinutes_C(int seed) => Stroll(seed);

        [TestCase(16)] [TestCase(17)] [TestCase(18)] [TestCase(19)] [TestCase(20)]
        public void ItStrollsForTenMinutes_D(int seed) => Stroll(seed);
    }

    /// <summary>The rest of lane 3: what the young kaiju never touches, how it reacts, and the corruption number.</summary>
    public sealed class JuvenileRulesTests
    {
        const int Hz = 30;

        static void Send(World w, DemoCommandKind kind, int amount)
        {
            Assert.IsTrue(DemoHooks.Queue(w, new DemoCommand(kind, amount)));
            DemoKit.Run(w, 1);
        }

        [Test]
        public void EverySpotIsOpenGroundAndCanBeWalkedToFromEveryOther()
        {
            World w = DemoKit.Sandbox();
            JuvenileDemoState s = DemoHooks.YoungKaiju(w);
            for (int i = 0; i < JuvenileWalk.Stops.Length; i++)
            {
                JuvenileWalk.Stop p = JuvenileWalk.Stops[i];
                Assert.IsTrue(JuvenileWalk.Fits(w.Map, p.X, p.Z, 1.5), $"spot {i} has room round it");
                Assert.IsFalse(JuvenileWalk.KeepsOut(w, p.X, p.Z), $"spot {i} is not on the hill, in a base, in the shrine or in a bush");
            }
            FlowField f = FlowField.ComputeFlowField(s.Nav.Clear, new[] { new PointXZ(JuvenileWalk.Stops[0].X, JuvenileWalk.Stops[0].Z) });
            for (int i = 0; i < JuvenileWalk.Stops.Length; i++)
                Assert.Less(f.Dist[(int)JuvenileWalk.Stops[i].Z * w.Map.Width + (int)JuvenileWalk.Stops[i].X], 1000, $"spot {i} can be reached");
        }

        [Test]
        public void ANormalMatchHasNone()
        {
            Assert.IsNull(DemoHooks.YoungKaiju(DemoKit.Normal()));
            World off = DemoKit.Sandbox(4242, tweak: c => c.Depth.Demo.Juvenile.On = false);
            Assert.IsNull(DemoHooks.YoungKaiju(off));
            DemoKit.Run(off, 90);
        }

        [Test]
        public void NothingElseInTheMatchNoticesIt()
        {
            World with = DemoKit.Sandbox(7), without = DemoKit.Sandbox(7, tweak: c => c.Depth.Demo.Juvenile.On = false);
            for (int t = 0; t < 60 * Hz; t++)
            {
                DemoKit.Run(with, 1);
                DemoKit.Run(without, 1);
                for (int i = 0; i < with.ActorCount; i++)
                {
                    Assert.AreEqual(without.X[i], with.X[i], $"fighter {i} at tick {with.Tick}");
                    Assert.AreEqual(without.Z[i], with.Z[i], $"fighter {i} at tick {with.Tick}");
                    Assert.AreEqual(without.Actors[i].Hp, with.Actors[i].Hp, $"fighter {i} at tick {with.Tick}");
                }
            }
            Assert.AreEqual(KaijuState.Egg, with.Kaiju.State, "the egg is still the egg");
        }

        [Test]
        public void TheSameMatchTwiceIsTheSameWalkAndARestartStartsItOver()
        {
            World a = DemoKit.Sandbox(11), b = DemoKit.Sandbox(11);
            ulong start = StateHash.Of(a);
            DemoKit.Run(a, 40 * Hz);
            DemoKit.Run(b, 40 * Hz);
            Assert.AreEqual(StateHash.Of(a), StateHash.Of(b));
            JuvenileDemoState s = DemoHooks.YoungKaiju(a), fresh = DemoHooks.YoungKaiju(DemoKit.Sandbox(11));
            Assert.AreNotEqual(start, StateHash.Of(a));
            World.ResetWorld(a, a.Opts);
            Assert.AreEqual(fresh.X, s.X);
            Assert.AreEqual(fresh.Z, s.Z);
            Assert.AreEqual(fresh.Facing, s.Facing);
            Assert.AreEqual(0, s.Draws);
            Assert.AreEqual(0, s.Hops);
        }

        [Test]
        public void TheGroundGoingAwayUnderItMakesItHopToSafety()
        {
            World w = DemoKit.Sandbox();
            JuvenileDemoState s = DemoHooks.YoungKaiju(w);
            DemoKit.Run(w, 30);
            int cx = JsMath.FloorToInt(s.X), cz = JsMath.FloorToInt(s.Z);
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                    MapGrid.SetCell(w, cx + dx, cz + dz, Cell.Void);
            DemoKit.Run(w, 1);
            Assert.AreEqual(1, s.Hops);
            Assert.IsTrue(JuvenileWalk.Fits(w.Map, s.X, s.Z, JuvenileWalk.BodyR), "on firm ground the same tick");
            double x = s.X, z = s.Z;
            DemoKit.Run(w, 6 * Hz);
            Assert.Greater(Math.Abs(s.X - x) + Math.Abs(s.Z - z), 0.5, "and it strolls on");
        }

        [Test]
        public void CutOffFromEverywhereItJumpsTheGapAndStrollsOn()
        {
            World w = DemoKit.Sandbox();
            JuvenileDemoState s = DemoHooks.YoungKaiju(w);
            // Both ways off the south island: the bridge north and the two bridges west and east.
            for (int cz = 0; cz < w.Map.Height; cz++)
                for (int cx = 0; cx < w.Map.Width; cx++)
                    if (w.Map.Cells[cz * w.Map.Width + cx] == Cell.Bridge && ((cz >= 53 && cx > 50 && cx < 62) || (cz >= 57 && cx > 36 && cx < 76))) MapGrid.SetCell(w, cx, cz, Cell.Void);
            DemoKit.Run(w, 90 * Hz);
            Assert.AreEqual(1, s.Hops);
            int areas = 0;
            foreach (int v in s.Visits) if (v > 0) areas++;
            Assert.GreaterOrEqual(areas, 1, "it got somewhere");
        }

        [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void HolesAndWallsComingAndGoingRoundItNeverCatchIt(int seed)
        {
            World w = DemoKit.Sandbox(seed);
            JuvenileDemoState s = DemoHooks.YoungKaiju(w);
            var rnd = new Random(seed);
            var at = new System.Collections.Generic.Queue<(int x, int z, byte was)>();
            for (int t = 0; t < 180 * Hz; t++)
            {
                if (t % 10 == 0)
                {
                    int cx = JsMath.FloorToInt(s.X) + rnd.Next(-3, 4), cz = JsMath.FloorToInt(s.Z) + rnd.Next(-3, 4);
                    if (MapGrid.IsWalkable(w.Map, cx, cz))
                    {
                        at.Enqueue((cx, cz, w.Map.Cells[cz * w.Map.Width + cx]));
                        MapGrid.SetCell(w, cx, cz, rnd.Next(2) == 0 ? Cell.Void : Cell.Barricade);
                    }
                    if (at.Count > 12) { var c = at.Dequeue(); MapGrid.SetCell(w, c.x, c.z, c.was); }
                }
                DemoKit.Run(w, 1);
                Assert.IsTrue(MapGrid.IsWalkable(w.Map, JsMath.FloorToInt(s.X), JsMath.FloorToInt(s.Z)), $"tick {w.Tick}: on ground at ({s.X:F2}, {s.Z:F2})");
                Assert.IsTrue(JuvenileWalk.Fits(w.Map, s.X, s.Z, 0.4), $"tick {w.Tick}: clear of walls at ({s.X:F2}, {s.Z:F2})");
            }
            Console.WriteLine($"[young kaiju] changing ground, seed {seed}: hops {s.Hops}, visits {string.Join("/", s.Visits)}");
        }

        [Test]
        public void ASwingMakesItStopAndLookButNeverHurtsOrPinsIt()
        {
            World w = DemoKit.Sandbox();
            JuvenileDemoState s = DemoHooks.YoungKaiju(w);
            for (int t = 0; t < 60 * Hz && s.Mode != JuvenileMode.Walk; t++) DemoKit.Run(w, 1, DemoKit.Still());
            DemoKit.Run(w, Hz + 2, DemoKit.Still());   // properly under way: a walk only just begun is left alone
            Assert.AreEqual(JuvenileMode.Walk, s.Mode);
            Actor a = w.Actors[0];
            w.X[0] = s.X - 1;
            w.Z[0] = s.Z;
            a.SwingFacing = 0;
            a.SwingWindup = 0;
            a.SwingTick = w.Tick;
            JuvenileWalk.FeelSwings(w, s);
            Assert.AreEqual(w.Tick, s.GrumbleTick);
            Assert.AreEqual(0, s.GrumbleBy, "it knows who did it");
            Assert.AreEqual(JuvenileMode.Pause, s.Mode);
            Assert.AreEqual(JuvenileGesture.Grumble, s.Gesture);
            int first = s.GrumbleTick;
            DemoKit.Run(w, 1, DemoKit.Still());
            a.SwingTick = w.Tick;
            JuvenileWalk.FeelSwings(w, s);
            Assert.AreEqual(first, s.GrumbleTick, "hitting it again and again cannot hold it in place");
        }

        // ------------------------------------------------------------------ the corruption number

        [Test]
        public void TheNumberGoesWhereTheButtonsSayAndStaysBetweenZeroAndAHundred()
        {
            World w = DemoKit.Sandbox();
            Assert.AreEqual(0, DemoHooks.CorruptionNumber(w));
            foreach (int v in new[] { 30, 0, 99, 100, 50 })
            {
                Send(w, DemoCommandKind.SetCorruption, v);
                Assert.AreEqual(v, DemoHooks.CorruptionNumber(w));
            }
            Send(w, DemoCommandKind.AddCorruption, 10);
            Assert.AreEqual(60, DemoHooks.CorruptionNumber(w));
            Send(w, DemoCommandKind.AddCorruption, -500);
            Assert.AreEqual(0, DemoHooks.CorruptionNumber(w));
            Send(w, DemoCommandKind.SetCorruption, 9999);
            Assert.AreEqual(100, DemoHooks.CorruptionNumber(w));
            Send(w, DemoCommandKind.SetCorruption, -3);
            Assert.AreEqual(0, DemoHooks.CorruptionNumber(w));
        }

        [Test]
        public void AHundredLocksTheEggWildAndTwentyFreesIt()
        {
            World w = DemoKit.Sandbox();
            Send(w, DemoCommandKind.SetCorruption, 100);
            Assert.IsTrue(w.Match.BerserkLocked);
            Send(w, DemoCommandKind.SetCorruption, 20);
            Assert.IsFalse(w.Match.BerserkLocked, "below the line the egg is calm again");
            DemoKit.Run(w, 60);
            Assert.IsFalse(w.Match.BerserkLocked, "and stays calm");
            Send(w, DemoCommandKind.HatchNow, 0);
            Assert.IsTrue(w.Match.Hatched);
            Assert.AreNotEqual(KaijuState.Berserk, w.Kaiju.State, "a calm egg hatches calm");
        }

        [Test]
        public void AHundredThenTheHatchIsAWildKaijuAndTheDialRestsAfterwards()
        {
            World w = DemoKit.Sandbox();
            Send(w, DemoCommandKind.SetCorruption, 100);
            Send(w, DemoCommandKind.HatchNow, 0);
            Assert.AreEqual(KaijuState.Berserk, w.Kaiju.State);
            Assert.IsFalse(DemoHooks.CorruptionOpen(w));
            Send(w, DemoCommandKind.SetCorruption, 10);
            Assert.AreEqual(100, DemoHooks.CorruptionNumber(w), "after the hatch the number stands");
            Assert.IsTrue(w.Match.BerserkLocked);
            Assert.AreEqual(KaijuState.Berserk, w.Kaiju.State);
        }

        [Test]
        public void OverfeedingPastTheLineStillComesDownFromAHundred()
        {
            World w = DemoKit.Sandbox();
            for (int i = 0; i < 20; i++) SimResources.ApplyDelivery(w, TeamId.Azure, CarryKind.Corruption, 1);
            Assert.Greater(w.Match.Instability, 100);
            Assert.AreEqual(100, DemoHooks.CorruptionNumber(w));
            Assert.IsTrue(w.Match.BerserkLocked);
            Send(w, DemoCommandKind.AddCorruption, -10);
            Assert.AreEqual(90, DemoHooks.CorruptionNumber(w), "one press of -10 always shows ten less");
            Assert.IsFalse(w.Match.BerserkLocked);
        }

        [Test]
        public void ARestartClearsTheNumber()
        {
            World w = DemoKit.Sandbox();
            Send(w, DemoCommandKind.SetCorruption, 100);
            World.ResetWorld(w, w.Opts);
            Assert.AreEqual(0, DemoHooks.CorruptionNumber(w));
            Assert.IsFalse(w.Match.BerserkLocked);
        }
    }
}
