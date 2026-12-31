using System.Collections.Generic;
using System.Text.RegularExpressions;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.Progression;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Runtime.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The six classes have one name each, from KillWords.ClassNames, and no older name reaches a page of the demo.</summary>
    public sealed class OneNameTests
    {
        static readonly string[] Six = { "Warrior", "Farmer", "Miner", "Demolitionist", "Builder", "Healer" };
        /// <summary>Earlier class names, and the words for how a bot likes to play that once stood where the class belongs.</summary>
        static readonly Regex Old = new Regex(@"\b(brawler|harvester|sapper|guard|demolitions|demolition|engineer|medic)s?\b", RegexOptions.IgnoreCase);

        readonly List<GameObject> _made = new List<GameObject>();
        bool _demo;

        [SetUp]
        public void SetUp() => _demo = DemoBuild.On;

        [TearDown]
        public void TearDown()
        {
            DemoBuild.On = _demo;
            foreach (GameObject go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
        }

        static void NoOldName(string page, GameObject host, List<string> bad)
        {
            foreach (Text t in host.GetComponentsInChildren<Text>(true))
                if (Old.IsMatch(t.text)) bad.Add(page + ": " + t.name + " '" + t.text + "'");
        }

        [Test]
        public void EveryPlaceThatSaysAClassSaysTheSameName()
        {
            CollectionAssert.AreEqual(Six, KillWords.ClassNames);
            foreach (ClassId c in ClassIds.All)
            {
                string upper = Six[(int)c].ToUpperInvariant();
                Assert.AreEqual(upper, KillWords.ClassUpper[(int)c]);
                Assert.AreEqual(upper, FlowWords.ClassName(c));
                Assert.AreEqual(upper, ProgressionWords.ClassNames[(int)c]);
            }
        }

        [Test]
        public void NoOldNameReachesAPageOfTheDemo()
        {
            var bad = new List<string>();
            int pages = 0;
            ScreenContainmentTests.EachDemoPage((page, host) => { pages++; NoOldName(page, host, bad); });
            Assert.Greater(pages, 15, "the pages were built");
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        /// <summary>A sandbox match is enough: the board must not need the demo's own build switch to name a class.</summary>
        [Test]
        public void TheScoreboardNamesTheClassInEverySandboxMatch([Values] bool demoBuild)
        {
            DemoBuild.On = demoBuild;
            World w = MenuLookTests.Sandbox();
            var tally = new CombatTally();
            tally.Bind(w);
            var go = new GameObject("Board", typeof(RectTransform));
            _made.Add(go);
            Scoreboard board = go.AddComponent<Scoreboard>();
            board.Build();
            foreach (ClassId c in ClassIds.All)
            {
                for (int i = 0; i < w.ActorCount; i++) w.Actors[i].Cls = c;
                board.Refresh(w, tally, 0);
                foreach (TeamId team in TeamIds.All)
                    for (int r = 0; r < board.RowCount(team); r++)
                        StringAssert.EndsWith(Six[(int)c].ToUpperInvariant(), board.Cell(team, r, 0).ToUpperInvariant());
                var bad = new List<string>();
                NoOldName("scoreboard", go, bad);
                Assert.IsEmpty(bad, string.Join("\n", bad));
            }
        }
    }
}
