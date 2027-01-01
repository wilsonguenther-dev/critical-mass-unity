using System.Collections.Generic;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.Menu;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>TV SIZE: off it changes nothing; on, every word is inside the outer 5 % and small ones grow.</summary>
    public sealed class TvSizeTests
    {
        static readonly DemoBox[] All =
        {
            DemoBox.Score, DemoBox.Line, DemoBox.Kaiju, DemoBox.Load, DemoBox.Player, DemoBox.Map, DemoBox.Tag, DemoBox.Prompt, DemoBox.Frozen, DemoBox.Wood,
        };

        [SetUp]
        public void SetUp() => TvSize.Override = null;

        [TearDown]
        public void TearDown() => TvSize.Override = null;

        [Test]
        public void ItIsOffUntilSomebodyTurnsItOn()
        {
            int was = CmPrefs.GetInt(SettingsExtras.TvSizeKey, 0);
            try
            {
                CmPrefs.DeleteKey(SettingsExtras.TvSizeKey);
                Assert.IsFalse(TvSize.On);
                SettingsExtras.TvSize = true;
                Assert.IsTrue(TvSize.On);
                CollectionAssert.Contains(SettingsExtras.AllKeys, SettingsExtras.TvSizeKey, "a reset turns it off");
            }
            finally { SettingsExtras.TvSize = was != 0; }
        }

        [Test]
        public void OffEveryBoxOfTheMatchStandsWhereItWasApproved([Values(false, true)] bool hot, [Values(false, true)] bool panel)
        {
            TvSize.Override = false;
            foreach (DemoBox b in All)
            {
                Assert.AreEqual(DemoHudLayout.Approved(b, hot, panel), DemoHudLayout.Of(b, hot, panel), b.ToString());
                Assert.AreEqual(1f, DemoHudLayout.Zoom(b));
            }
            Assert.AreEqual(Vector2.zero, DemoHudLayout.MapShift);
        }

        [Test]
        public void OnEveryBoxIsInsideTheEdgeAndOffTheOthers([Values(false, true)] bool hot, [Values(false, true)] bool panel)
        {
            TvSize.Override = true;
            var safe = Rect.MinMaxRect(TvSize.EdgeX - 0.1f, TvSize.EdgeY - 0.1f, HudLayout.RefW - TvSize.EdgeX + 0.1f, HudLayout.RefH - TvSize.EdgeY + 0.1f);
            var at = new List<Rect>();
            foreach (DemoBox b in All)
            {
                if (!DemoHudLayout.Shown(b, panel)) continue;
                Rect r = DemoHudLayout.Of(b, hot, panel);
                Assert.IsTrue(r.xMin >= safe.xMin && r.xMax <= safe.xMax && r.yMin >= safe.yMin && r.yMax <= safe.yMax, b + " " + r);
                foreach (Rect o in at) Assert.IsFalse(r.Overlaps(o), b + " " + r + " on " + o);
                if (panel) Assert.IsFalse(r.Overlaps(DemoHudLayout.PanelBoard), b + " under the demo controls");
                at.Add(r);
            }
        }

        [Test]
        public void ASmallLabelGrowsWhereItsBoxHasTheRoomAndGoesBack()
        {
            var go = new GameObject("Page", typeof(RectTransform));
            try
            {
                var space = (RectTransform)go.transform;
                Text roomy = Menu.MenuUi.Label(space, "Roomy", CMTokens.Ui, 18, Color.white, TextAnchor.MiddleLeft, 0f, 0f, 900f, 60f, "Hold the hill");
                Text tight = Menu.MenuUi.Label(space, "Tight", CMTokens.Ui, 18, Color.white, TextAnchor.MiddleLeft, 0f, 80f, 90f, 24f, "Hold the hill");
                int small = tight.fontSize, was = roomy.fontSize;
                string words = roomy.text;
                TvSize.Override = true;
                TvSpace tv = TvSpace.Add(space);
                Assert.GreaterOrEqual(roomy.fontSize * TvSize.Page, TvSize.Words, "24 px on the screen");
                Assert.AreEqual(words, roomy.text);
                Assert.LessOrEqual(TextFit.WidthOf(tight, tight.text, tight.fontSize), 91f, "never out of its box");
                TvSize.Override = false;
                tv.Refresh();
                Assert.AreEqual(was, roomy.fontSize);
                Assert.AreEqual(small, tight.fontSize);
                Assert.AreEqual(Vector3.one, space.localScale);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void TheTableOfAllControlsIsReadableOnATelevisionAndAsItWasWithTheSettingOff()
        {
            var go = new GameObject("Page", typeof(RectTransform));
            bool demo = DemoBuild.On;
            try
            {
                DemoBuild.On = true;   // the lines a player of the demo sees
                TvSize.Override = false;
                var space = (RectTransform)go.transform;
                var tv = TvSpace.Add(space);
                Menus.ControlsCard card = Menus.ControlsCard.Build(space, 260f, 130f, 1400f, 720f);
                tv.OnLaid(on => card.LayForTv(on, 816f));
                Text[] words = card.Root.GetComponentsInChildren<Text>(true);
                System.Func<List<string>> all = () =>
                {
                    var o = new List<string>();
                    foreach (Text t in words) o.Add(t.transform.parent.name + "/" + t.name + " " + t.text + " " + t.fontSize + " " + t.rectTransform.anchoredPosition + " " + t.rectTransform.sizeDelta + " " + ((RectTransform)t.transform.parent).sizeDelta);
                    return o;
                };
                List<string> before = all();
                TvSize.Override = true;
                tv.Refresh();
                foreach (Text t in words)
                {
                    if (t.name != "Key" || t.text.Length > 8) continue;   // a long name is as large as its chip is wide
                    Assert.GreaterOrEqual(t.fontSize * TvSize.Page, TvSize.Words - 0.01f, t.transform.parent.name + " '" + t.text + "'");
                    Assert.LessOrEqual(TextFit.LineHeightOf(t, t.fontSize), ((RectTransform)t.transform.parent).rect.height + 1f, "on its chip");
                }
                TvSize.Override = false;
                tv.Refresh();
                CollectionAssert.AreEqual(before, all());
            }
            finally
            {
                DemoBuild.On = demo;
                Object.DestroyImmediate(go);
            }
        }

        [TestCase(0f, 540f)]
        [TestCase(1920f, 540f)]
        [TestCase(960f, 0f)]
        [TestCase(960f, 1080f)]
        [TestCase(0f, 0f)]
        public void AMarkerAtTheScreensSideStandsClearOfTheEdge(float x, float y)
        {
            Vector2 half = HudEdgeMarkers.MarkerHalf;
            Vector2 at = HudEdgeMarkers.Place(new Vector2(x, y), half, 1920f, 1080f, 1f, HudEdgeMarkers.TvInset(60f, half, 1f), new Rect[0], 0);
            Assert.GreaterOrEqual(at.x - half.x, TvSize.EdgeX - 0.01f);
            Assert.LessOrEqual(at.x + half.x, 1920f - TvSize.EdgeX + 0.01f);
            Assert.GreaterOrEqual(at.y - half.y, TvSize.EdgeY - 0.01f);
            Assert.LessOrEqual(at.y + half.y, 1080f - TvSize.EdgeY + 0.01f);
        }

        [Test]
        public void OnEveryPageKeepsItsWordsInsideTheEdgeOnTheirPanelsAndOffEachOther()
        {
            TvSize.Override = true;
            var bad = new List<string>();
            var shape = new Vector2(1920f, 1080f);
            ScreenContainmentTests.EachDemoPage((page, host) =>
            {
                foreach (TvSpace s in host.GetComponentsInChildren<TvSpace>(true)) s.Refresh();
                foreach (Canvas c in host.GetComponentsInChildren<Canvas>(true))
                {
                    if (c.GetComponentsInParent<Canvas>(true).Length != 1) continue;
                    foreach (KeyValuePair<Text, Rect> l in ScreenContainmentTests.Lines(c, shape))
                    {
                        Rect r = l.Value;
                        if (r.xMin < -864f - 2f || r.xMax > 864f + 2f || r.yMin < -486f - 2f || r.yMax > 486f + 2f)
                            bad.Add(page + ": " + l.Key.name + " '" + l.Key.text + "' is in the outer edge " + r);
                    }
                    ScreenContainmentTests.CheckOne(page, c, shape, bad);
                }
            });
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }
    }
}
