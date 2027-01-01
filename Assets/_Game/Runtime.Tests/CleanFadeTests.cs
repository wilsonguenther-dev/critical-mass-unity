using System;
using System.IO;
using System.Linq;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using CriticalMass.Sim.Maps;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>What stands before a hidden body opens in one clean window: no dots, no holes in the ground or in a body, the kaiju too.</summary>
    public class CleanFadeTests
    {
        static string Text(string path) => File.ReadAllText(Path.Combine(Application.dataPath, "_Game", path));

        static WorldPlan PlanOf(MapDef map) => WorldDresser.Plan(map, BasesFile.Load(), WorldKitCatalog.Load().Centroid, WorldKitCatalog.Load().Body);

        [Test]
        public void NoShaderThinsScreensOutInDots()
        {
            foreach (string f in new[] { "Art/Shaders/CMFadeVolumes.hlsl", "Art/Shaders/CMToonCommon.hlsl", "Runtime/View/Atmosphere/Resources/CMWallDress.shader" })
                StringAssert.DoesNotContain("InterleavedGradientNoise", Text(f), f);
            StringAssert.Contains("CMAboveGround(p) < y.z", Text("Art/Shaders/CMFadeVolumes.hlsl"), "the ground is never opened");
            StringAssert.Contains("CMToonIsBody", Text("Art/Shaders/CMToonCommon.hlsl"), "nor a body");
        }

        /// <summary>The covered player is marked where he is seen himself before the fill is drawn, so his own limbs never show through him.</summary>
        [Test]
        public void TheSilhouetteNeverPaintsOverHisOwnBody()
        {
            string s = Text("Runtime/Camera/Resources/CMCameraSeeThrough.shader");
            int own = s.IndexOf("Name \"OwnBody\"", StringComparison.Ordinal), fill = s.IndexOf("Name \"Fill\"", StringComparison.Ordinal), edge = s.IndexOf("Name \"Edge\"", StringComparison.Ordinal);
            Assert.Greater(own, 0);
            Assert.Greater(fill, own);
            Assert.Greater(edge, fill);
            StringAssert.Contains("Comp Always Pass Replace", s.Substring(own, fill - own));
            StringAssert.Contains("Comp NotEqual Pass Replace", s.Substring(fill, edge - fill));
            StringAssert.Contains("Comp NotEqual Pass Replace", s.Substring(edge));
            Assert.AreEqual(3, SeeThrough.ShaderPasses);
        }

        /// <summary>A crown beside the line to the fighter but near the lens fills the picture without covering him: it goes. One behind him, behind
        /// the lens, far to the side or small stays, and it comes back later than it went, so it never flickers.</summary>
        [Test]
        public void ACrownThatFillsThePictureIsTakenAway()
        {
            double share(double x, double z, double r, double y0 = 0, double y1 = 4) => GroundCollision.ViewShare(0, 3, 0, 4.4, 1.8, 0, new SeeThroughCylinder { X = x, Z = z, R = r, Y0 = y0, Y1 = y1, Soft = true }, 50, 16.0 / 9.0);
            Assert.Greater(share(2.0, 1.7, 1.3), GroundView.CrownFills, "beside the lens");
            Assert.AreEqual(share(2.0, 1.7, 1.3), share(2.0, -1.7, 1.3), 1e-9, "on either side");
            Assert.AreEqual(0, share(-2.5, 0, 1.3), "behind the lens");
            Assert.AreEqual(0, share(8, 1, 1.3), "behind the fighter");
            Assert.Less(share(2.0, 6, 1.3), GroundView.CrownClears, "far to the side");
            Assert.Less(share(3.2, 0.9, 0.25, 0, 1), GroundView.CrownClears, "a post");
            Assert.LessOrEqual(share(0.5, 0.2, 3), 1);
            Assert.Less(GroundView.CrownClears, GroundView.CrownFills);
        }

        /// <summary>A step in the small picture of the hurt edge is a staircase of blocks on the screen.</summary>
        [Test]
        public void TheHurtEdgeHasNoSteps()
        {
            float most = 0f;
            for (int i = 1; i < 64; i++) most = Mathf.Max(most, Mathf.Abs(CriticalMass.Runtime.View.Effects.CombatFx.EdgeAlpha(i / 48f) - CriticalMass.Runtime.View.Effects.CombatFx.EdgeAlpha((i - 1) / 48f)));
            Assert.Less(most, 0.09f);
            Assert.AreEqual(0f, CriticalMass.Runtime.View.Effects.CombatFx.EdgeAlpha(0.7f));
            Assert.AreEqual(0.85f, CriticalMass.Runtime.View.Effects.CombatFx.EdgeAlpha(1.2f), 1e-4f);
        }

        [Test]
        public void TheGroundKeptIsTheHighestBesideACell()
        {
            byte[] cells = { Cell.Void, Cell.Floor, Cell.Floor, Cell.Void, Cell.Void, Cell.Floor };
            double[] h = { 0, 1, 3, 0, 0, 0 };
            Assert.AreEqual(3f, FadeGround.Top(6, 1, cells, h, null, 1, 1, 0), "the foot of a terrace counts as the terrace: its side stays whole");
            Assert.AreEqual(1f, FadeGround.Top(6, 1, cells, h, null, 1, 0, 0), "an island's hanging edge too");
            Assert.AreEqual(0f, FadeGround.Top(6, 1, cells, h, new sbyte[] { 0, 0, 0, 0, 0, -1 }, 1, 5, 0), "a pit's rim");
            Assert.AreEqual(2f, FadeGround.Top(6, 1, cells, h, new sbyte[] { 0, 0, 0, 0, 0, 2 }, 1, 5, 0), "a raised square is ground");
        }

        [Test]
        public void AWindowOpensFromNothingAndStaysAboveTheFeet()
        {
            var a = new Vector4[2];
            var b = new Vector4[2];
            FadeWindow w = FadeWindow.Fighter(10, 2, 20);
            w.Write(0f, 0.6f, a, b, 0);
            Assert.AreEqual(0f, a[0].z);
            w.Write(1f, 0.6f, a, b, 1);
            Assert.AreEqual(FadeWindow.FighterRadius, a[1].z, 1e-5f);
            Assert.AreEqual(10f, a[1].x, 1e-5f);
            Assert.AreEqual(-20f, a[1].y, 1e-5f);
            Assert.Greater(b[1].y, 2f);
            Assert.AreEqual(0f, b[1].w, "a window, not a whole piece");
        }

        static void Lens(double yaw, double pitch, double x, double y, double z, out double lx, out double ly, out double lz)
        {
            double flat = Math.Cos(pitch * Math.PI / 180) * 23.4;
            lx = x - Math.Sin(yaw) * flat; ly = y + Math.Sin(pitch * Math.PI / 180) * 23.4; lz = z + Math.Cos(yaw) * flat;
        }

        /// <summary>An arch as big as he is, right in front of him: hidden without the window, at least 60 percent of him seen with it.</summary>
        [Test]
        public void TheKaijuBehindAnArchIsSeen()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            double r = cfg.Kaiju.Radius, h = cfg.Render.KaijuHeight;
            foreach (double pitch in new[] { 38.0, 55.0 })
            {
                Lens(Math.PI / 4, pitch, 0, 0, 0, out double lx, out double ly, out double lz);
                double d = Math.Sqrt(lx * lx + lz * lz);
                var arch = new SeeThroughCylinder[7];
                for (int i = 0; i < arch.Length; i++)
                {
                    double s = (i - 3) * 0.8;
                    arch[i] = new SeeThroughCylinder { X = lx / d * 2.4 - lz / d * s, Z = lz / d * 2.4 + lx / d * s, R = 0.8, Y0 = SceneryFade.FootKept, Y1 = 7, Wide = true };
                }
                float before = SceneryFade.Covered(arch, lx, ly, lz, 0, 0, 0, r, h, 0f);
                Assert.Greater(before, 0.6f, pitch + ": the arch hides him");
                float after = SceneryFade.Covered(arch, lx, ly, lz, 0, 0, 0, r, h, FadeWindow.Big(0, 0, 0, r, h).Radius);
                Assert.LessOrEqual(after, 0.4f, pitch + ": with the window");
            }
        }

        /// <summary>On the real map: where he hatches, and all round the egg's place.</summary>
        [Test]
        public void TheKaijuAtTheHatchIsSeen()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            MapDef map = SkybreakBasinMap.BuildSkybreakBasin(cfg);
            SeeThroughCylinder[] all = SceneryFade.Gather(PlanOf(map), WorldKitCatalog.Load());
            double r = cfg.Kaiju.Radius, h = cfg.Render.KaijuHeight, yaw = WorldDresser.MatchCameraYaw * Math.PI / 180;
            float worst = 0f, bare = 0f;
            for (int i = 0; i < 25; i++)
            {
                double x = map.Shrine.X + (i % 5 - 2) * 1.5, z = map.Shrine.Z + (i / 5 - 2) * 1.5, y = GroundHeight.At(map, x, z);
                Lens(yaw, 55, x, y, z, out double lx, out double ly, out double lz);
                bare = Mathf.Max(bare, SceneryFade.Covered(all, lx, ly, lz, x, y, z, r, h, 0f));
                worst = Mathf.Max(worst, SceneryFade.Covered(all, lx, ly, lz, x, y, z, r, h, FadeWindow.Big(x, y, z, r, h).Radius));
            }
            Debug.Log("[CleanFade] kaiju at the egg: at most " + bare + " covered, " + worst + " with the window");
            Assert.LessOrEqual(worst, 0.4f);
        }

        [Test]
        public void NothingFloatsOverTheHillAndTheEgg()
        {
            WorldPlan plan = PlanOf(SkybreakBasinMap.BuildSkybreakBasin(GameConfig.CreateDefault()));
            Assert.AreEqual(0, plan.Placements.Count(p => p.Piece == WorldDresser.FloatingMarker));
            Assert.Greater(plan.Placements.Count(p => p.Piece == WorldDresser.CrownPiece), 0, "the hill keeps its crown");
        }
    }
}
