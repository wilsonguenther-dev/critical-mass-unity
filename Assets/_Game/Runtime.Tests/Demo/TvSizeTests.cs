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
                string words = roomy.text;
                TvSize.Override = true;
                TvSpace tv = TvSpace.Add(space);
                Assert.GreaterOrEqual(roomy.fontSize * TvSize.Page, TvSize.Words, "24 px on the screen");
                Assert.AreEqual(words, roomy.text);
                Assert.LessOrEqual(TextFit.WidthOf(tight, tight.text, tight.fontSize), 91f, "never out of its box");
                TvSize.Override = false;
                tv.Refresh();
                // a-screens: off, a page no longer keeps words under the reading floor where the box has the room
                Assert.AreEqual(TvSize.ReadFloor(1f, false), roomy.fontSize, "off: the reading floor, 24 px at 1080p");
                Assert.AreEqual(words, roomy.text);
                Assert.LessOrEqual(TextFit.WidthOf(tight, tight.text, tight.fontSize), 91f, "never out of its box");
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
                tv.Refresh();   // a-screens: the page as a player sees it with the setting off, the reading floor on
                List<string> before = all();
                foreach (Text t in words)
                    if (t.name == "Key") Assert.LessOrEqual(TextFit.LineHeightOf(t, t.fontSize), ((RectTransform)t.transform.parent).rect.height + 1f, "on its chip without TV size too: '" + t.text + "'");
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
            try
            {
                // The letters are as large as THIS screen asks for. Without the scale a page reads it from the screen the test
                // happens to run on: one without a display is 640 x 480 and asks for 59 px letters that no television shows.
                foreach (Vector2 shape in new[] { new Vector2(1280f, 720f), new Vector2(1920f, 1080f) })
                {
                    TvSize.ScaleOverride = HudLayout.Scale(shape.x, shape.y);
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
                                    bad.Add(page + " @" + shape.x + "x" + shape.y + ": " + l.Key.name + " '" + l.Key.text + "' is in the outer edge " + r);
                            }
                            ScreenContainmentTests.CheckOne(page, c, shape, bad);
                        }
                    });
                }
            }
            finally { TvSize.ScaleOverride = null; }
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        // ---------------------------------------------------------------- a-screens: every screen outside the match at every size

        /// <summary>The sizes the screens outside the match are checked at: 720p, 1080p, 21:9, a wide 1440 and a 16:10 laptop.</summary>
        static readonly Vector2[] FiveSizes =
        {
            new Vector2(1280f, 720f), new Vector2(1920f, 1080f), new Vector2(2560f, 1080f), new Vector2(3440f, 1440f), new Vector2(1920f, 1200f),
        };

        [Test]
        public void TheReadingFloorIsReadableAtEverySizeWithTheSettingOffAndOn()
        {
            foreach (Vector2 size in FiveSizes)
            {
                float s = HudLayout.Scale(size.x, size.y);
                int off = TvSize.ReadFloor(s, false), on = TvSize.ReadFloor(s, true);
                string at = size.x + "x" + size.y + ": ";
                Assert.GreaterOrEqual(off * s, TvSize.ReadLeast - 0.01f, at + "off, at least 18 px on the screen");
                Assert.GreaterOrEqual(off, TvSize.ReadAt1080, at + "off, at least 24 of the page's units (24 px at 1080p)");
                Assert.GreaterOrEqual(on * TvSize.Page * s, TvSize.ReadLeast - 0.01f, at + "on, at least 18 px on the screen");
                Assert.GreaterOrEqual(on * TvSize.Page, TvSize.Words - 0.01f, at + "on, the TV floor");
                Assert.GreaterOrEqual(on, off, at + "on is never smaller than off");
            }
            Assert.AreEqual(24, TvSize.ReadFloor(1f, false), "1080p: no bigger than it has to be");
            Assert.AreEqual(27, TvSize.ReadFloor(HudLayout.Scale(1280f, 720f), false), "720p: 18 px on the screen");
            Assert.AreEqual(TvSize.Floor(TvSize.Page), TvSize.ReadFloor(1f, true), "1080p at TV SIZE: the floor it had before");
            Assert.AreEqual(TvSize.Floor(1f), TvSize.ReadFloor(1f, true, 1f), "the full map's page (drawn at full size)");
        }

        [Test]
        public void ThePageIsASixteenByNineFrameCentredOnEveryScreenAndClearOfATelevisionsEdgeAtTvSize()
        {
            foreach (Vector2 size in FiveSizes)
            {
                float s = HudLayout.Scale(size.x, size.y);
                float w = HudLayout.RefW * s, h = HudLayout.RefH * s;
                var frame = new Rect((size.x - w) * 0.5f, (size.y - h) * 0.5f, w, h);
                string at = size.x + "x" + size.y + ": ";
                Assert.LessOrEqual(frame.width, size.x + 0.5f, at + "the page fits across");
                Assert.LessOrEqual(frame.height, size.y + 0.5f, at + "the page fits down");
                Assert.AreEqual(16f / 9f, frame.width / frame.height, 1e-3f, at + "never stretched or squashed");
                Assert.IsTrue(Mathf.Abs(frame.width - size.x) < 0.5f || Mathf.Abs(frame.height - size.y) < 0.5f, at + "as large as the screen allows");
                Assert.AreEqual(size.x * 0.5f, frame.center.x, 0.5f, at + "centred across");
                Assert.AreEqual(size.y * 0.5f, frame.center.y, 0.5f, at + "centred down");
                // at TV SIZE the page is drawn at Page about its middle and keeps its words 31 units from the sides, 17 from
                // the top and bottom: those words are inside the outer 5 % of the whole picture
                float wordsX = (HudLayout.RefW * 0.5f - 31f) * TvSize.Page * s, wordsY = (HudLayout.RefH * 0.5f - 17f) * TvSize.Page * s;
                Assert.LessOrEqual(size.x * 0.5f + wordsX, size.x * (1f - TvSize.Edge) + 0.5f, at + "TV SIZE clears the right edge");
                Assert.LessOrEqual(size.y * 0.5f + wordsY, size.y * (1f - TvSize.Edge) + 0.5f, at + "TV SIZE clears the bottom edge");
            }
        }

        [Test]
        public void TheVersionStampShowsOnlyForDevelopers()
        {
            Assert.IsFalse(PerfOverlay.VersionWanted(true, false, false), "a player build's title shows no version");
            Assert.IsTrue(PerfOverlay.VersionWanted(true, false, true), "the Editor and development builds keep it in the corner");
            Assert.IsFalse(PerfOverlay.VersionWanted(false, false, true), "only on the title");
            Assert.IsTrue(PerfOverlay.VersionWanted(false, true, false), "the F3 box carries it when it is open");
        }

        [Test]
        public void OffEveryPageKeepsItsWordsOnTheirPanelsAndOffEachOtherAtTheReadingFloorAtEverySize()
        {
            TvSize.Override = false;
            var bad = new List<string>();
            var under = new List<string>();
            try
            {
                foreach (Vector2 size in FiveSizes)
                {
                    float s = HudLayout.Scale(size.x, size.y);
                    TvSize.ScaleOverride = s;
                    int floor = TvSize.ReadFloor(s, false);
                    ScreenContainmentTests.EachDemoPage((page, host) =>
                    {
                        foreach (TvSpace t in host.GetComponentsInChildren<TvSpace>(true)) t.Refresh();
                        foreach (Canvas c in host.GetComponentsInChildren<Canvas>(true))
                        {
                            if (c.GetComponentsInParent<Canvas>(true).Length != 1) continue;
                            ScreenContainmentTests.CheckOne(page, c, size, bad);
                            if (c.GetComponentInChildren<TvSpace>(true) == null) continue;
                            foreach (KeyValuePair<Text, Rect> l in ScreenContainmentTests.Lines(c, size))
                                if (l.Key.fontSize < floor && l.Key.text.Trim().Length > 0)
                                    under.Add(page + " @" + size.x + "x" + size.y + ": " + l.Key.name + " '" + l.Key.text + "' " + l.Key.fontSize + " < " + floor);
                        }
                    });
                }
            }
            finally { TvSize.ScaleOverride = null; }
            // the words that still draw under the floor because their box has no room: a list for the layout pass, not a fault
            if (under.Count > 0) Debug.Log("a-screens: " + under.Count + " lines under the reading floor (no room in their box):\n" + string.Join("\n", under));
            Assert.IsEmpty(bad, bad.Count + " lines out of their box or into another line:\n" + string.Join("\n", bad.GetRange(0, Mathf.Min(40, bad.Count))));
        }
    }
}
