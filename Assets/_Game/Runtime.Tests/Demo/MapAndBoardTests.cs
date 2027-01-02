using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Interact;
using CriticalMass.Runtime.Hud.Mechanics;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.View.Mechanics;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Maps;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The full map and the scoreboard of the demo: every mark lies on its own place in the picture whichever way the
    /// camera looks, and the board says the six classes in letters that can be read at 720p.</summary>
    public sealed class MapAndBoardTests
    {
        readonly List<GameObject> _made = new List<GameObject>();
        double? _pin;

        [SetUp]
        public void SetUp()
        {
            _pin = CameraHeading.Pin;
            DemoBuild.On = true;
        }

        [TearDown]
        public void TearDown()
        {
            MatchScreenTwo.Override = null;
            CameraHeading.Pin = _pin;
            DemoBuild.On = false;
            DepthNames.Unbind();
            foreach (GameObject go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
        }

        GameObject Host()
        {
            var go = new GameObject("Map And Board Host", typeof(RectTransform));
            go.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            _made.Add(go);
            return go;
        }

        FullMapView Map(World w)
        {
            var view = new FullMapView();
            view.Build((RectTransform)Host().transform, 2);
            view.Show(w, 0, null);
            return view;
        }

        // ---- the picture under the marks ----

        /// <summary>The colour of the shipped picture under a point of the open map, read through the objects as they lie on the screen.</summary>
        static Color32 Under(FullMapView view, Texture2D picture, Vector2 at)
        {
            Vector3 p = view.Picture.InverseTransformPoint(view.Viewport.TransformPoint(at));
            Vector2 size = view.Picture.rect.size;
            int x = Mathf.FloorToInt(p.x / size.x * picture.width), up = Mathf.FloorToInt((1f + p.y / size.y) * picture.height);
            Assert.IsTrue(x >= 0 && up >= 0 && x < picture.width && up < picture.height, "beside the picture: " + at);
            return picture.GetPixel(x, up);
        }

        static bool Sky(Color32 c) => Mathf.Abs(c.r - 30) + Mathf.Abs(c.g - 45) + Mathf.Abs(c.b - 74) < 30;

        static IEnumerable<(string Name, double X, double Z)> Places(World w)
        {
            yield return ("the Azure base", w.Map.Pads[0].X, w.Map.Pads[0].Z);
            yield return ("the Crimson base", w.Map.Pads[1].X, w.Map.Pads[1].Z);
            yield return ("the hill", w.Map.Hill.X, w.Map.Hill.Z);
            yield return ("the shrine", w.Map.Shrine.X, w.Map.Shrine.Z);
            int n = 0;
            foreach (SkybreakBasinMap.Bridge b in SkybreakBasinMap.Bridges)
            {
                n++;
                yield return ($"bridge {n}, one end", b.X0, b.Z0);
                yield return ($"bridge {n}, the other end", b.X1, b.Z1);
                if (!b.Mirror) continue;
                yield return ($"bridge {n} on the other side, one end", w.Map.Width - b.X0, b.Z0);
                yield return ($"bridge {n} on the other side, the other end", w.Map.Width - b.X1, b.Z1);
            }
        }

        [TestCase(CameraHeading.Creator)]
        [TestCase(CameraHeading.Classic)]
        public void EveryPlaceIsOnLandInThePicture(double heading)
        {
            CameraHeading.Pin = heading;
            World w = MenuLookTests.Sandbox();
            FullMapView view = Map(w);
            Assert.IsNotNull(view.Texture, "there is a picture the moment the map opens");
            var picture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.IsTrue(picture.LoadImage(File.ReadAllBytes("Assets/_Game/Resources/UI/Minimap/minimap@4x.png")));
            try
            {
                foreach (float zoom in new[] { 1f, 2.5f })
                {
                    view.SetView(zoom, new Vector2(90f, 110f));
                    view.Reposition();
                    foreach ((string name, double x, double z) in Places(w))
                        Assert.IsFalse(Sky(Under(view, picture, view.SimToView(x, z))), $"{name} is in the sky at heading {heading}, zoom {zoom}");
                }
                // The bases by their colours: a picture turned half round would have land there too.
                Color32 azure = Ring(view, picture, w.Map.Pads[0]), crimson = Ring(view, picture, w.Map.Pads[1]);
                Assert.Greater(azure.b, azure.r, "Azure's mark is on the blue base");
                Assert.Greater(crimson.r, crimson.b, "Crimson's mark is on the red base");
            }
            finally { Object.DestroyImmediate(picture); }
        }

        /// <summary>The middle colour of a base's painted ring.</summary>
        static Color32 Ring(FullMapView view, Texture2D picture, CriticalMass.Sim.Grid.PadDef pad)
        {
            int r = 0, g = 0, b = 0, n = 0;
            for (double dx = -1.5; dx <= 1.5; dx += 0.5)
                for (double dz = -1.5; dz <= 1.5; dz += 0.5)
                {
                    Color32 c = Under(view, picture, view.SimToView(pad.X + dx, pad.Z + dz));
                    r += c.r; g += c.g; b += c.b; n++;
                }
            return new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), 255);
        }

        [TestCase(CameraHeading.Creator)]
        [TestCase(CameraHeading.Classic)]
        public void AClickTheWheelAndADragAgreeWithTheMarks(double heading)
        {
            CameraHeading.Pin = heading;
            World w = MenuLookTests.Sandbox();
            FullMapView view = Map(w);
            void Same(Vector2 at, double x, double z, string what)
            {
                view.ViewToSim(at, out double gx, out double gz);
                Assert.AreEqual(x, gx, 0.01, what);
                Assert.AreEqual(z, gz, 0.01, what);
            }
            double hx = w.Map.Hill.X, hz = w.Map.Hill.Z;
            Assert.Less(Vector2.Distance(view.HillView, view.SimToView(hx, hz)), 0.01f);
            Same(view.HillView, hx, hz, "a click on the hill's mark");
            for (int t = 0; t < 2; t++) Same(view.BaseView(t), w.Map.Pads[t].X, w.Map.Pads[t].Z, "a click on a base's mark");
            Vector2 cursor = view.SimToView(hx, hz);
            view.ZoomAt(3f, cursor);
            view.Reposition();
            Same(cursor, hx, hz, "the wheel keeps the place under the cursor");
            Assert.Less(Vector2.Distance(view.HillView, cursor), 0.05f, "and its mark");
            view.PanBy(new Vector2(60f, -35f));
            view.Reposition();
            Same(cursor + new Vector2(60f, -35f), hx, hz, "the map follows a drag");
            Assert.Less(Vector2.Distance(view.HillView, cursor + new Vector2(60f, -35f)), 0.05f, "and so does the mark");
        }

        [Test]
        public void AMapBuiltBeforeTheCameraTurnedTurnsWhenItOpens()
        {
            CameraHeading.Pin = CameraHeading.Classic;
            World w = MenuLookTests.Sandbox();
            var view = new FullMapView();
            view.Build((RectTransform)Host().transform, 2);
            CameraHeading.Pin = CameraHeading.Creator;
            view.Show(w, 0, null);
            MinimapProjection p = MinimapGeometry.Projection;
            float k = Mathf.Min(FullMapView.ViewW / p.Width, FullMapView.ViewH / p.Height);
            Vector2 px = p.ToPixel(w.Map.Pads[0].X, w.Map.Pads[0].Z);
            Assert.Less(Vector2.Distance(view.BaseView(0), new Vector2(k * (px.x - p.Width * 0.5f), -k * (px.y - p.Height * 0.5f))), 0.1f);
            Assert.Greater(view.BaseView(0).x, 0f, "with this camera Azure's base is top right, as on the small map");
            Assert.Greater(view.BaseView(0).y, 0f);
        }

        // ---- words ----

        /// <summary>The size a line was built with (a long one may be shown a little smaller).</summary>
        static int Size(Text t)
        {
            ContainedText c = ContainedText.Of(t);
            return c != null ? c.MaxSize : t.fontSize;
        }

        [Test]
        public void TheMapNamesTheFightersAsTheBoardDoes()
        {
            World w = MenuLookTests.Sandbox();
            FullMapView view = Map(w);
            int seen = 0;
            for (int i = 1; i < w.ActorCount; i++)
            {
                if (!view.ActorShown(i) || w.Actors[i].Team != w.Actors[0].Team) continue;
                Assert.AreEqual(DepthNames.Name(i), view.ActorName(i), "fighter " + i);
                seen++;
            }
            Assert.Greater(seen, 2);
        }

        [Test]
        public void NoNameOnTheMapCoversAnotherNameOrAMarkAtEverySizeWithTvSizeOffAndOn()
        {
            Vector2[] sizes = { new Vector2(1280f, 720f), new Vector2(1920f, 1080f), new Vector2(2560f, 1080f), new Vector2(3440f, 1440f), new Vector2(1920f, 1200f) };
            World w = MenuLookTests.Sandbox();
            FullMapView view = Map(w);
            GameObject host = _made[_made.Count - 1];
            Rect bounds = FullMapView.NameBounds;
            try
            {
                foreach (bool tv in new[] { false, true })
                    foreach (Vector2 size in sizes)
                    {
                        TvSize.Override = tv;
                        TvSize.ScaleOverride = HudLayout.Scale(size.x, size.y);
                        foreach (TvSpace s in host.GetComponentsInChildren<TvSpace>(true)) s.Refresh();
                        view.Reposition();
                        string at = size.x + "x" + size.y + (tv ? " TV SIZE" : "") + ": ";
                        Assert.AreEqual(0, view.MustMissed, at + "YOU, HILL, the egg and the bases always find a clear place");
                        int must = 0;
                        bool hill = false;
                        var first = new List<Rect>();
                        for (int i = 0; i < view.NameCount; i++)
                        {
                            Rect r = view.NameRect(i);
                            string who = at + "'" + view.NameText(i).text + "' ";
                            first.Add(r);
                            if (view.NameMust(i)) must++;
                            if (view.NameText(i).transform.parent.name == "Hill") hill = true;
                            Assert.IsTrue(r.xMin >= bounds.xMin - 0.01f && r.xMax <= bounds.xMax + 0.01f && r.yMin >= bounds.yMin - 0.01f && r.yMax <= bounds.yMax + 0.01f, who + "inside the map " + r);
                            for (int k = 0; k < view.IconCount; k++)
                                Assert.IsFalse(r.Overlaps(view.IconRect(k)), who + "covers a mark " + view.IconRect(k));
                            for (int j = 0; j < i; j++)
                                Assert.IsFalse(r.Overlaps(view.NameRect(j)), who + "covers '" + view.NameText(j).text + "'");
                        }
                        Assert.IsTrue(hill, at + "HILL is named");
                        Assert.GreaterOrEqual(must, 3, at + "HILL and both bases at least");
                        view.Reposition();
                        for (int i = 0; i < view.NameCount; i++) Assert.AreEqual(first[i], view.NameRect(i), at + "the same every time");
                        Debug.Log("map names " + at + view.NameCount + " laid, " + view.IconCount + " marks");
                    }
            }
            finally
            {
                TvSize.Override = null;
                TvSize.ScaleOverride = null;
            }
        }

        /// <summary>a1-hunt M3: the names are measured and laid again only when something they are laid from changed, and the
        /// laying put back is the one a new laying would make.</summary>
        [Test]
        public void TheMapLaysItsNamesAgainOnlyWhenSomethingMoved()
        {
            World w = MenuLookTests.Sandbox();
            FullMapView view = Map(w);
            view.Refresh(w, 0);
            view.Reposition();
            view.Refresh(w, 0);
            view.Reposition();
            int laid = view.Layouts;
            var first = new List<Rect>();
            var shown = new List<bool>();
            for (int i = 0; i < view.NameCount; i++) { first.Add(view.NameRect(i)); shown.Add(view.NameText(i).gameObject.activeSelf); }
            Assert.Greater(view.NameCount, 0);
            for (int round = 0; round < 3; round++)
            {
                view.Refresh(w, 0);
                view.Reposition();
            }
            Assert.AreEqual(laid, view.Layouts, "nothing moved: the names are not measured again");
            Assert.AreEqual(first.Count, view.NameCount);
            for (int i = 0; i < view.NameCount; i++)
            {
                Assert.AreEqual(first[i], view.NameRect(i), "the same place as before");
                Assert.AreEqual(shown[i], view.NameText(i).gameObject.activeSelf, "a name that waited waits again after a refresh");
            }
            Assert.AreEqual(0, view.MustMissed);
            w.X[0] += 12;   // he walks
            view.Refresh(w, 0);
            view.Reposition();
            Assert.Greater(view.Layouts, laid, "he moved: laid again");
        }

        [Test]
        public void AMapNameTakesTheFirstClearPlaceAroundItsMarkAndWaitsWhenThereIsNone()
        {
            var bounds = new Rect(-500f, -500f, 1000f, 1000f);
            var mark = new Rect(-10f, -10f, 20f, 20f);
            var size = new Vector2(60f, 20f);
            var own = new Vector2(0f, -25f);   // under the mark, as built
            var blocked = new Rect[MapNames.Spots + 2];
            blocked[0] = mark;
            Assert.AreEqual(0, MapNames.Place(own, size, mark, blocked, 1, bounds, out Rect a));
            blocked[1] = a;
            Assert.AreEqual(1, MapNames.Place(own, size, mark, blocked, 2, bounds, out Rect b), "taken: over the mark");
            Assert.IsFalse(b.Overlaps(mark) || b.Overlaps(a));
            Assert.AreEqual(-1, MapNames.Place(own, size, mark, new[] { bounds }, 1, bounds, out _), "nothing clear: it waits");
            Assert.AreNotEqual(0, MapNames.Place(Vector2.zero, size, mark, blocked, 0, bounds, out _), "its own place on its mark is never taken");
        }

        [Test]
        public void TheMapsWordsCanBeReadAt720p()
        {
            var view = new FullMapView();
            GameObject host = Host();
            view.Build((RectTransform)host.transform, 2);
            foreach (Text t in host.GetComponentsInChildren<Text>(true))
            {
                Assert.GreaterOrEqual(Size(t), t.name.StartsWith("Legend") ? 22 : 20, t.name + ": " + t.text);
            }
        }

        [Test]
        public void TheListNamesAThingOnlyWhileItsClassIsInTheMatch()
        {
            World w = MenuLookTests.Sandbox();
            FullMapView view = Map(w);
            GameObject host = Host();
            host.SetActive(false);   // only the list is wanted, not the whole layer
            MechanicsHud hud = host.AddComponent<MechanicsHud>();
            void Call(string method, params object[] with) =>
                typeof(MechanicsHud).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud, with);
            Call("BuildLegend", view);
            void Team(ClassId third)
            {
                for (int i = 0; i < w.ActorCount; i++) w.Actors[i].Cls = i == 0 ? third : ClassId.Farmer;
                Call("ShowLegend", w, w.Actors[0].Team, false, false, false);
            }
            bool[] Shown() => Enumerable.Range(0, hud.LegendRows).Select(hud.LegendRow).ToArray();   // ladder or bridge, mine, TNT
            Team(ClassId.Warrior);
            CollectionAssert.AreEqual(new[] { false, false, false }, Shown());
            Team(ClassId.Builder);
            CollectionAssert.AreEqual(new[] { true, false, false }, Shown());
            Team(ClassId.Demolitions);
            CollectionAssert.AreEqual(new[] { false, true, true }, Shown());
            Assert.IsFalse(hud.LegendRow(hud.LegendRows), "a row it does not have");
            Assert.IsFalse(hud.LegendRow(-1));
            float bottom = -FullMapView.PanelH;
            foreach (RectTransform row in view.Panel)
                if (row.name.StartsWith("Legend Row ") && row.gameObject.activeSelf)
                {
                    Assert.Greater(row.anchoredPosition.y - row.sizeDelta.y * 0.5f, bottom, row.name + " is on the panel");
                    Assert.AreEqual(0f, row.anchoredPosition.x - row.sizeDelta.x * 0.5f, 0.01f, row.name);
                }
        }

        [Test]
        public void TheBoardSaysTheSixClassesAndNeverHowTheyPlay()
        {
            World w = MenuLookTests.Sandbox();
            var tally = new CombatTally();
            tally.Bind(w);
            Scoreboard board = Host().AddComponent<Scoreboard>();
            board.Build();
            board.Refresh(w, tally, 0);
            string[] classes = { "Warrior", "Farmer", "Miner", "Demolitionist", "Builder", "Healer" };
            foreach (TeamId team in TeamIds.All)
            {
                Assert.GreaterOrEqual(board.RowCount(team), 5);
                for (int r = 0; r < board.RowCount(team); r++)
                {
                    int id = board.RowActor(team, r), cls = (int)w.Actors[id].Cls;
                    StringAssert.EndsWith(classes[cls].ToUpperInvariant(), board.Cell(team, r, 0).ToUpperInvariant());
                    StringAssert.DoesNotMatch("(?i)brawler|harvester|sapper|guard", board.Cell(team, r, 0));
                    StringAssert.StartsWith(id == 0 ? "YOU" : DepthNames.Name(id), board.Cell(team, r, 0).ToUpperInvariant());
                    Assert.AreEqual(BoldLook.Figure((ClassId)cls, team), board.Portrait(team, r).name, "the class's own picture");
                }
            }
            // A change of class changes the word.
            w.Actors[1].Cls = ClassId.Demolitions;
            board.Refresh(w, tally, 0);
            for (int r = 0; r < board.RowCount(w.Actors[1].Team); r++)
                if (board.RowActor(w.Actors[1].Team, r) == 1) StringAssert.EndsWith("DEMOLITIONIST", board.Cell(w.Actors[1].Team, r, 0).ToUpperInvariant());
        }

        [Test]
        public void TheBoardLeavesOutDamageAndHealingAndIsLargeEnough([Values] bool two)
        {
            MatchScreenTwo.Override = two;
            GameObject host = Host();
            Scoreboard board = host.AddComponent<Scoreboard>();
            board.Build();
            Text[] words = host.GetComponentsInChildren<Text>(true);
            string[] heads = words.Where(t => t.name.StartsWith("Heading ") && t.transform.parent.name == "Azure Table").Select(t => t.text).ToArray();
            CollectionAssert.AreEquivalent(two ? new[] { "Fighter", "Hill seconds", "Knock-outs", "Fed the egg" }
                : new[] { "Fighter", "KO", "Assists", "Deaths", "Hill sec", "Biomass", "Corruption" }, heads);
            foreach (Text t in words)
            {
                if (t.name.StartsWith("Heading ")) Assert.GreaterOrEqual(Size(t), 22, t.text);
                if (t.name.StartsWith("Cell ") && t.gameObject.activeSelf) Assert.GreaterOrEqual(Size(t), 26, t.name);
            }
        }

        [Test]
        public void ANormalBuildKeepsItsBoard()
        {
            DemoBuild.On = false;
            GameObject host = Host();
            Scoreboard board = host.AddComponent<Scoreboard>();
            board.Build();
            Assert.AreEqual(9, host.GetComponentsInChildren<Text>(true).Count(t => t.name.StartsWith("Heading ") && t.transform.parent.name == "Azure Table"));
            Assert.IsNull(board.Portrait(TeamId.Azure, 0));
        }

        // ---- the film's frame times ----

        [Test]
        public void TheFilmKeepsTheFramesAroundTheWhistle()
        {
            DemoTour.PageTimes.Clear();
            StringAssert.Contains("no frames", DemoTour.PageTimes.Words());
            for (int i = 0; i < 200; i++) DemoTour.PageTimes.Match(i < 110 ? 500 : 10);
            DemoTour.PageTimes.After(80, false);
            for (int i = 0; i < 200; i++) DemoTour.PageTimes.After(i == 5 ? 60 : i < 90 ? 20 : 900, true);
            string said = DemoTour.PageTimes.Words();
            StringAssert.Contains("last 3 s of the match 90 frames, 10.0 ms on average, 10.0 at worst, 0 over 33 ms", said);
            StringAssert.Contains("whistle to page 1 frames, 80.0 ms", said);
            StringAssert.Contains("first 3 s of the page 90 frames, 20.4 ms on average, 60.0 at worst, 1 over 33 ms", said);
            DemoTour.PageTimes.Clear();
        }
    }
}
