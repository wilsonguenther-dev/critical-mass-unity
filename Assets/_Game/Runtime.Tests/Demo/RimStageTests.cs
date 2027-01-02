using System;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menus;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The film of the leap (-tourPart edge-fall) without the game running: the keys go through the same walking help as a player's.</summary>
    public sealed class RimStageTests
    {
        [TearDown]
        public void Back() => EdgeFall.Override = null;

        static World Match(bool on)
        {
            EdgeFall.Override = on;
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            EdgeFall.ApplyTo(cfg);
            World w = World.CreateWorld(new WorldOptions { Config = cfg, Seed = 7, TeamSize = DemoRules.TeamSize(cfg), HumanTeam = TeamId.Azure, HumanClass = ClassId.Warrior });
            Go(w, new HumanInputState(), 180);
            w.Demo.Roster.Frozen = true;
            return w;
        }

        static void Go(World w, HumanInputState keys, int ticks)
        {
            InputFrame f = SimInput.EmptyInput(), scratch = SimInput.EmptyInput();
            for (int t = 0; t < ticks; t++)
            {
                keys.Fill(f);
                MatchTick.Advance(w, f, scratch);
            }
        }

        static void Tap(World w, HumanInputState keys)
        {
            keys.ButtonDown(HumanInputState.HumanButton.Jump);
            Go(w, keys, 3);
            keys.ButtonUp(HumanInputState.HumanButton.Jump);
            Go(w, keys, 5);
        }

        /// <summary>Put there, and pushing with these keys for a second and a half.</summary>
        static HumanInputState Push(World w, double x, double z, int right, int up)
        {
            w.X[0] = w.PrevX[0] = x;
            w.Z[0] = w.PrevZ[0] = z;
            w.Vx[0] = w.Vz[0] = 0;
            w.Actors[0].SpawnProtect = 0;
            var keys = new HumanInputState();
            keys.BindWorld(w);
            keys.SetMove(right, up, true);
            Go(w, keys, 45);
            return keys;
        }

        static bool FirstHeld(World w, bool[] sky, out RimStage.Spot at, out HumanInputState keys)
        {
            at = default;
            keys = null;
            foreach (RimStage.Spot s in RimStage.Spots(w, sky))
            {
                keys = Push(w, s.X, s.Z, s.Right, s.Up);
                if (!RimStage.LeansOut(w, sky, 0)) continue;
                at = s;
                return true;
            }
            return false;
        }

        [Test]
        public void AtThePlaceOfTheFilmTwoPressesLeap()
        {
            World w = Match(true);
            bool[] sky = EdgeDemoState.OpenSky(w.Map);
            Assert.IsTrue(FirstHeld(w, sky, out RimStage.Spot at, out HumanInputState keys), "no rim of the map holds him");
            string where = at.X + ", " + at.Z;
            Tap(w, keys);
            Assert.IsTrue(w.Actors[0].Alive, where + ": the first press is refused");
            Assert.AreEqual(0, w.Actors[0].AirLen, where + ": and is no hop");
            Assert.IsTrue(DemoHooks.LeapOffered(w, 0), where + ": and the next one is offered");
            Assert.IsTrue(DemoHooks.NextPressLeaps(w, 0), where);
            Tap(w, keys);
            Assert.IsFalse(w.Actors[0].Alive, where + ": the second one leaps");
        }

        [Test]
        public void WithoutTheRuleItIsTheSamePlaceAndHeStaysUp()
        {
            World on = Match(true), off = Match(false);
            Assert.IsTrue(FirstHeld(on, EdgeDemoState.OpenSky(on.Map), out RimStage.Spot a, out _));
            Assert.IsTrue(FirstHeld(off, EdgeDemoState.OpenSky(off.Map), out RimStage.Spot b, out HumanInputState keys));
            Assert.AreEqual((a.X, a.Z), (b.X, b.Z));
            Tap(off, keys);
            Tap(off, keys);
            Assert.IsTrue(off.Actors[0].Alive);
            Assert.AreEqual(0, off.Actors[0].AirLen);
        }

        /// <summary>The place the film had before: W alone took him along the rim and onto the bridge, so the press was refused there and no leap was offered.</summary>
        [Test]
        public void AtTheOldPlaceTheHeldKeyWalksHimAway()
        {
            World w = Match(true);
            Push(w, 46.5, 50.5, 0, 1);
            double dx = w.X[0] - 46.5, dz = w.Z[0] - 50.5;
            Assert.Greater(Math.Sqrt(dx * dx + dz * dz), 2, "he does not stay at the rim");
        }
    }
}
