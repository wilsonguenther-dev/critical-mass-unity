using System.IO;
using System.Text.RegularExpressions;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>A knot that can be read from above: off it changes nothing; on, when the player's own fighter lies over the others.</summary>
    public sealed class ClearKnotTests
    {
        [SetUp] public void Off() => ClearKnot.Set(false);
        [TearDown] public void Back() => ClearKnot.ResetForTests();

        [Test]
        public void ItWaitsForTheYesAndOffChangesNothing()
        {
            Assert.IsFalse(ClearKnot.Default);
            Assert.IsTrue(FilmLooks.Asked(new[] { "Game", "-demoTour", "-tourPart", "clear-knot", "-clearKnot" }, FilmLooks.Knot));
            Assert.IsFalse(FilmLooks.Asked(new[] { "Game", "-clearKnot" }, FilmLooks.Knot), "a player's start is never changed");
            Assert.AreEqual(0.52f, ClearKnot.TopTint(true, 0.52f));
            Assert.AreEqual(0.36f, ClearKnot.TopTint(false, 0.36f));
        }

        [Test]
        public void OnlyAPaintedFighterKeepsHisOwnColours()
        {
            ClearKnot.Set(true);
            Assert.AreEqual(0f, ClearKnot.TopTint(true, 0.52f));
            Assert.AreEqual(0.36f, ClearKnot.TopTint(false, 0.36f), "without a picture nothing but the tint says his team from above");
        }

        [Test]
        public void HeLiesOverThoseCloseToHimAndNobodyElse()
        {
            World w = World.CreateWorld(new WorldOptions { Config = GameConfig.CreateDefault(), Seed = 7, TeamSize = 2 });
            double x = w.Map.Hill.X, z = w.Map.Hill.Z;
            for (int i = 1; i < w.ActorCount; i++) Put(w, i, x + 20, z + 20);
            Put(w, 0, x, z);
            Assert.IsFalse(ClearKnot.Over(w, 0, 0, 1, false), "alone");
            Put(w, 1, x + 2.5, z);
            Assert.IsTrue(ClearKnot.Over(w, 0, 0, 1, false));
            Put(w, 1, x + 3.0, z);
            Assert.IsFalse(ClearKnot.Over(w, 0, 0, 1, false), "not yet");
            Assert.IsTrue(ClearKnot.Over(w, 0, 0, 1, true), "no flicker at the edge");
            Put(w, 1, x + 3.3, z);
            Assert.IsFalse(ClearKnot.Over(w, 0, 0, 1, true));
            Put(w, 1, x + 1, z);
            w.Match.Hatched = true;
            w.Kaiju.X = x - 3;
            w.Kaiju.Z = z;
            Assert.IsFalse(ClearKnot.Over(w, 0, 0, 1, true), "never cut out of the kaiju");
            w.Match.Hatched = false;
            w.Map.Cells[(int)(z + 1) * w.Map.Width + (int)x] = Cell.Wall;
            Assert.IsFalse(ClearKnot.Over(w, 0, 0, 1, true), "behind a wall he stays behind it");
            Assert.IsTrue(ClearKnot.Over(w, 0, 0, -1, true), "the wall is not before him");
            w.Actors[0].Alive = false;
            Assert.IsFalse(ClearKnot.Over(w, 0, 0, -1, true));
        }

        static void Put(World w, int id, double x, double z)
        {
            w.X[id] = x;
            w.Z[id] = z;
        }

        /// <summary>The place in the depth is made by one function for the surface, its depth and its normals, and the line goes with it: else he would be
        /// drawn full of holes.</summary>
        [Test]
        public void EveryPassLaysHimEquallyNear()
        {
            string root = "Assets/_Game/Art/Shaders/", common = File.ReadAllText(root + "CMToonCommon.hlsl"), shader = File.ReadAllText(root + "CMToon.shader");
            StringAssert.Contains(ClearKnot.Property + " (", shader);
            StringAssert.Contains("float " + ClearKnot.Property + ";", common.Substring(0, common.IndexOf("CBUFFER_END")));
            StringAssert.Contains("positionCS = CMToonOwnNear(TransformWorldToHClip(positionWS), positionWS);", common);
            StringAssert.Contains("(behind - " + ClearKnot.Property + ")", common);
            Assert.AreEqual(4, Regex.Matches(shader, @"output\.positionCS = CMToonPositionCS\(input\)").Count, "lit, the line's own surface, depth, normals");
        }
    }
}
