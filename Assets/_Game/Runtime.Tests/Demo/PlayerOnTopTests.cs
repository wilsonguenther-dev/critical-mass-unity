using System.IO;
using System.Text.RegularExpressions;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>When the player's own fighter lies over the others, and that everything that draws him knows it.</summary>
    public sealed class PlayerOnTopTests
    {
        [SetUp] public void Off() => PlayerOnTop.Set(false);
        [TearDown] public void Back() => PlayerOnTop.ResetForTests();

        [Test]
        public void ItWaitsForTheYesAloneAndIsNotTheColours()
        {
            string[] film = { "Game", "-demoTour", "-playerOnTop" };
            Assert.IsFalse(PlayerOnTop.Default);
            Assert.IsTrue(FilmLooks.Asked(film, FilmLooks.OnTop));
            Assert.IsFalse(FilmLooks.Asked(film, FilmLooks.Knot), "one without the other");
            Assert.IsFalse(FilmLooks.Asked(new[] { "Game", "-demoTour", "-clearKnot" }, FilmLooks.OnTop));
            Assert.IsFalse(FilmLooks.Asked(new[] { "Game", "-playerOnTop" }, FilmLooks.OnTop), "a player's start is never changed");
        }

        [Test]
        public void HeLiesOverThoseCloseToHimAndNobodyElse()
        {
            World w = World.CreateWorld(new WorldOptions { Config = GameConfig.CreateDefault(), Seed = 7, TeamSize = 2 });
            double x = w.Map.Hill.X, z = w.Map.Hill.Z;
            for (int i = 1; i < w.ActorCount; i++) Put(w, i, x + 20, z + 20);
            Put(w, 0, x, z);
            Assert.IsFalse(PlayerOnTop.Over(w, 0, 0, 1, false), "alone");
            Put(w, 1, x + 2.5, z);
            Assert.IsTrue(PlayerOnTop.Over(w, 0, 0, 1, false));
            Put(w, 1, x + 3.0, z);
            Assert.IsFalse(PlayerOnTop.Over(w, 0, 0, 1, false), "not yet");
            Assert.IsTrue(PlayerOnTop.Over(w, 0, 0, 1, true), "no flicker at the edge");
            Put(w, 1, x + 3.3, z);
            Assert.IsFalse(PlayerOnTop.Over(w, 0, 0, 1, true));
            Put(w, 1, x + 1, z);
            w.Match.Hatched = true;
            w.Kaiju.X = x - 3;
            w.Kaiju.Z = z;
            Assert.IsFalse(PlayerOnTop.Over(w, 0, 0, 1, true), "never cut out of the kaiju");
            w.Match.Hatched = false;
            w.Map.Cells[(int)(z + 1) * w.Map.Width + (int)x] = Cell.Wall;
            Assert.IsFalse(PlayerOnTop.Over(w, 0, 0, 1, true), "behind a wall he stays behind it");
            Assert.IsTrue(PlayerOnTop.Over(w, 0, 0, -1, true), "the wall is not before him");
            w.Actors[0].Alive = false;
            Assert.IsFalse(PlayerOnTop.Over(w, 0, 0, -1, true));
        }

        static void Put(World w, int id, double x, double z)
        {
            w.X[id] = x;
            w.Z[id] = z;
        }

        /// <summary>The place in the depth is made by one function for the surface, its depth, its normals and its line, or he would be drawn full of holes;
        /// and for the shape that shows him behind a tree: on 1 January it took his own body, 2.5 u nearer, for cover and painted him flat blue.</summary>
        [Test]
        public void WhoeverDrawsHimLaysHimEquallyNear()
        {
            string common = File.ReadAllText("Assets/_Game/Art/Shaders/CMToonCommon.hlsl"), shader = File.ReadAllText("Assets/_Game/Art/Shaders/CMToon.shader");
            string shape = File.ReadAllText("Assets/_Game/Runtime/Camera/Resources/CMCameraSeeThrough.shader"), draws = File.ReadAllText("Assets/_Game/Runtime/Camera/SeeThrough.cs");
            foreach (string s in new[] { shader, shape }) StringAssert.Contains(PlayerOnTop.Property + " (", s);
            foreach (string s in new[] { common, shape })
            {
                StringAssert.Contains("CMOwnNear.hlsl\"", s);
                StringAssert.Contains("float " + PlayerOnTop.Property + ";", s.Substring(0, s.IndexOf("CBUFFER_END")));
            }
            Assert.AreEqual(2, Regex.Matches(common, @"positionCS = CMOwnNear\(.*_OwnNear").Count, "the surface and the line");
            Assert.AreEqual(4, Regex.Matches(shader, @"output\.positionCS = CMToonPositionCS\(input\)").Count, "lit, the line's own surface, depth, normals");
            Assert.AreEqual(1, Regex.Matches(shape, @"TransformWorldToHClip\(").Count, "no pass of the shape finds its place alone");
            StringAssert.Contains("CMOwnNear(TransformWorldToHClip(ws), ws, _OwnNear)", shape);
            StringAssert.Contains("m.SetFloat(OwnNearId, View.Demo.PlayerOnTop.Worn)", draws);
        }
    }
}
