using System.Collections;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menu;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CriticalMass.Runtime.PlayTests.Demo
{
    /// <summary>
    /// The first real build had blank planks in every menu: in play, a label's first words wait for the next canvas rebuild, and
    /// dressing the label in the same frame put back the empty words from before. Edit mode applies words at once, so only a
    /// play mode test sees it.
    /// </summary>
    public sealed class MenuWordsPlayTests
    {
        GameObject _root;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Words Canvas", typeof(Canvas));
            _root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        }

        [TearDown]
        public void TearDown() => Object.Destroy(_root);

        [UnityTest]
        public IEnumerator ALabelKeepsItsFirstWordsWhenItIsDressedInTheSameFrame()
        {
            Text t = MenuUi.Label(_root.transform, "Label", CMTokens.Display, 30, CMTokens.WarmCream.Color, TextAnchor.MiddleLeft, 0f, 0f, 600f, 60f, "HOW TO PLAY");
            MenuLook.Dress(t, CMTokens.WarmCream.Color);
            Assert.AreEqual("How to play", t.text, "right after dressing");
            yield return null;
            yield return null;
            Assert.AreEqual("How to play", t.text, "after the canvas rebuild");
            Assert.AreEqual("HOW TO PLAY", ContainedText.SourceOf(t), "the game's own words are kept");
        }

        [UnityTest]
        public IEnumerator WordsSetInThisFrameSurviveAReapply()
        {
            Text t = HudText.Make(_root.transform, "Label", CMTokens.Ui, 24, Color.white, TextAnchor.MiddleLeft);
            MenuUi.Place(t.rectTransform, 0f, 0f, 600f, 40f);
            t.text = "First";
            yield return null;
            yield return null;
            t.text = "Second";
            ContainedText.Of(t).Reapply();
            Assert.AreEqual("Second", t.text);
            yield return null;
            Assert.AreEqual("Second", t.text);
        }
    }
}
