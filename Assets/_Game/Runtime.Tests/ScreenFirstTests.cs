using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Hud;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>
    /// Nothing of the world hides the screen (ScreenFirst.cs). Read from the code itself, so that a new canvas or a new effect cannot bring it back:
    /// world (order 0), the forgotten depth (ScreenFirst.Order), canvases (ScreenFirst.UnderTheHud and up).
    /// </summary>
    public sealed class ScreenFirstTests
    {
        static readonly Regex SetsOrder = new Regex(@"([\w.]+)\.sortingOrder\s*=\s*([^;,]+)"), SetsPlane = new Regex(@"planeDistance\s*=\s*([^;]+)"),
            Makes = new Regex(@"(?:FeedUi|InteractUi|ProgressionUi)\.Make(?:Hud)?Canvas\([^,]+,\s*""[^""]*"",\s*(-?\d+)|(?:OverlayUi|MenuCanvas)\.Make\([^,]+,\s*""[^""]*"",\s*(-?\d+)"),
            IsCamera = new Regex(@"renderMode\s*=(?!=)[^;]*RenderMode\.ScreenSpaceCamera"), Named = new Regex(@"const int [^;]*;"), OneNamed = new Regex(@"(\w*Sorting\w*|\w+Order)\s*=\s*(-?\d+)"), Number = new Regex(@"\d+(?:\.\d+)?(?=f)");

        static IEnumerable<(string file, string code)> Code()
        {
            foreach (string f in Directory.GetFiles(Path.Combine(Application.dataPath, "_Game/Runtime"), "*.cs", SearchOption.AllDirectories))
                yield return (Path.GetFileName(f), File.ReadAllText(f));
        }

        [Test]
        public void EveryCanvasIsDrawnAfterTheWorldsDepthIsForgotten()
        {
            Assert.Greater(ScreenFirst.Order, 0, "after the world");
            Assert.Greater(ScreenFirst.UnderTheHud, ScreenFirst.Order);
            int canvases = 0, orders = 0;
            foreach ((string file, string code) in Code())
            {
                if (file == "ScreenFirst.cs") continue;
                bool camera = IsCamera.IsMatch(code);
                if (camera)
                {
                    canvases++;
                    Assert.IsTrue(code.Contains("sortingOrder"), file + " makes a camera canvas and gives it no order: it would be drawn among the world");
                }
                foreach (Match m in SetsOrder.Matches(code))
                {
                    orders++;
                    StringAssert.IsMatch(@"(?i)canvas$|^c$", m.Groups[1].Value, file + ": only canvases have an order; a thing of the world would be drawn over the screen, through walls");
                    if (camera && int.TryParse(m.Groups[2].Value, out int order)) Assert.GreaterOrEqual(order, ScreenFirst.UnderTheHud, file);
                }
                foreach (Match m in Makes.Matches(code)) Assert.GreaterOrEqual(int.Parse(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value), ScreenFirst.UnderTheHud, file);
                foreach (Match line in Named.Matches(code))
                    foreach (Match m in OneNamed.Matches(line.Value)) Assert.GreaterOrEqual(int.Parse(m.Groups[2].Value), ScreenFirst.UnderTheHud, file + " " + m.Groups[1].Value);
            }
            Assert.Greater(canvases, 20, "the search finds them");
            Assert.Greater(orders, 25);
        }

        /// <summary>A canvas nearer than the lens begins to see would not be there at all. (How far before or behind the world's nearest stone it lies no longer matters.)</summary>
        [Test]
        public void EveryCanvasLiesBeyondWhereTheLensBegins()
        {
            int planes = 0;
            foreach ((string file, string code) in Code())
                foreach (Match m in SetsPlane.Matches(code))
                    foreach (Match n in Number.Matches(m.Groups[1].Value))
                    {
                        float at = float.Parse(n.Value, System.Globalization.CultureInfo.InvariantCulture);
                        if (at > 1f) continue;   // the factor on a camera's own near plane
                        planes++;
                        Assert.Greater(at, GroundCamera.NearClip * 2f, file + ": " + m.Value);
                        Assert.Greater(at, GameplayCamera.NearClip, file + ": " + m.Value);
                    }
            Assert.Greater(planes, 25, "the search finds them");
        }

        [Test]
        public void ItsShaderForgetsTheDepthAndPaintsNothing()
        {
            string code = File.ReadAllText(Path.Combine(Application.dataPath, "_Game/Resources/UI/Shaders/CMScreenFirst.shader"));
            foreach (string must in new[] { "ZTest Always", "ZWrite On", "ColorMask 0", "UNITY_RAW_FAR_CLIP_VALUE" }) StringAssert.Contains(must, code);
            StringAssert.DoesNotContain("discard", code);
        }
    }
}
