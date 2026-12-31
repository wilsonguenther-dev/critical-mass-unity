using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Affordance;
using CriticalMass.Runtime.View.B13;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using CriticalMass.Sim.Maps;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>Signs that say one thing: gold is only you, what you are sent to is never see-through, the pillar's fan and the Builder's
    /// ghost wait for a yes. How they look needs a person.</summary>
    public class PlainSignsTests
    {
        [TearDown]
        public void Back()
        {
            CMTokens.ColourBlindTeams = false;
            PillarMarks.ResetForTests();
            GhostBlock.ResetForTests();
        }

        static float Hue(Color c) { Color.RGBToHSV(c, out float h, out _, out _); return h * 360f; }
        static float Saturation(Color c) { Color.RGBToHSV(c, out _, out float s, out _); return s; }
        static float Apart(float a, float b) { float d = Mathf.Abs(a - b) % 360f; return d > 180f ? 360f - d : d; }

        [Test]
        public void TheRingUnderTheKaijuHasTheColourOfHisSideAndIsNeverGold()
        {
            Assert.AreEqual((Color32)CMTokens.Team(TeamId.Azure), KaijuTypeView.HaloColour(KaijuState.Azure));
            Assert.AreEqual((Color32)CMTokens.Team(TeamId.Crimson), KaijuTypeView.HaloColour(KaijuState.Crimson));
            Assert.Less(Saturation(KaijuTypeView.HaloColour(KaijuState.Neutral)), 0.12f, "nobody's: stone grey");
            Assert.That(Hue(KaijuTypeView.HaloColour(KaijuState.Berserk)), Is.InRange(250f, 290f), "wild: purple");
            foreach (KaijuState s in new[] { KaijuState.Neutral, KaijuState.Berserk })
            {
                Assert.IsTrue(ColorUtility.TryParseHtmlString(CriticalMass.Runtime.View.B16.UnderRings.NoSideHex(s), out Color foot));
                Assert.AreEqual((Color32)foot, KaijuTypeView.HaloColour(s), "the same as his footprint");
            }
            float gold = Hue(CMTokens.ToolBrass.Color);
            foreach (KaijuState s in new[] { KaijuState.Azure, KaijuState.Crimson, KaijuState.Neutral, KaijuState.Berserk })
            {
                Color32 c = KaijuTypeView.HaloColour(s);
                Assert.That(Saturation(c) < 0.12f || Apart(Hue(c), gold) > 25f, s + " is not gold");
            }
        }

        [Test]
        public void TheRingFollowsTheColourBlindTeams()
        {
            Color32 plain = KaijuTypeView.HaloColour(KaijuState.Crimson);
            CMTokens.ColourBlindTeams = true;
            Assert.AreEqual((Color32)CMTokens.Team(TeamId.Crimson), KaijuTypeView.HaloColour(KaijuState.Crimson));
            Assert.AreEqual((Color32)CMTokens.Team(TeamId.Azure), KaijuTypeView.HaloColour(KaijuState.Azure));
            Assert.AreNotEqual(plain, KaijuTypeView.HaloColour(KaijuState.Crimson));
        }

        [Test]
        public void TheRingsColourLiesOnlyWhereItsShapeIs()
        {
            var ring = new Color32(10, 200, 250, 255);
            Color32 off = KaijuTypeView.HaloPoint(ring, 0f, 0.8f), on = KaijuTypeView.HaloPoint(ring, 1f, 0.8f), none = KaijuTypeView.HaloPoint(ring, 0f, 0f);
            Assert.Less(off.b, 80, "between the shape: the dark shadow under him");
            Assert.AreEqual(204, off.a);
            Assert.AreEqual(ring.b, on.b);
            Assert.AreEqual(Mathf.RoundToInt(KaijuTypeView.HaloGlowAlpha * 255f), on.a);
            Assert.AreEqual(0, none.a);
        }

        // ------------------------------------------------------------------------------------------------ never opened

        [Test]
        public void WhatThePlayerIsSentToIsKnownByItsPiece()
        {
            Assert.AreEqual(KeepWhole.Pillar, KeepWhole.Of(DecorationView.ColumnPiece, "decor"));
            Assert.AreEqual(KeepWhole.None, KeepWhole.Of(DecorationView.ColumnPiece, "landmark"), "the same column as a ruin somewhere else may open");
            Assert.AreEqual(KeepWhole.None, KeepWhole.Of("cm_hill_arc_a", "base"), "an enemy behind it must be seen");
            Assert.AreEqual(KeepWhole.None, KeepWhole.Of("cm_hill_horn_r", "base"));
            Assert.AreEqual(KeepWhole.EggStand, KeepWhole.Of("cm_shrine_core", "base"));
            Assert.AreEqual(KeepWhole.None, KeepWhole.Of("env_tree_round_l", "tree"));
            Assert.AreEqual(KeepWhole.None, KeepWhole.Of("cm_tower", "base"));
            Assert.AreEqual(KeepWhole.None, KeepWhole.Of(null, null));
        }

        static SeeThroughCylinder At(double x, double z, double r, byte keep, bool wide = false) =>
            new SeeThroughCylinder { X = x, Z = z, R = r, Y0 = 0.6, Y1 = 4, Soft = true, Wide = wide, Keep = keep };

        [Test]
        public void TheCirclesCoverThePillarsTheHillsStonesAndTheEggsStandUntilTheHatch()
        {
            MapDef map = SkybreakBasinMap.BuildSkybreakBasin(GameConfig.CreateDefault());
            double hx = map.Hill.X, hz = map.Hill.Z, sx = map.Shrine.X, sz = map.Shrine.Z;
            var all = new[] { At(5, 5, 1, KeepWhole.None), At(hx + 7, hz, 1, KeepWhole.Hill, true), At(hx, hz - 6, 1, KeepWhole.Hill, true), At(hx - 9, hz, 0.8, KeepWhole.Hill), At(sx + 2, sz, 0.7, KeepWhole.EggStand, true) };
            var into = new Vector4[KeepWhole.Most];
            int egg = KeepWhole.Build(all, map, true, into), pillars = map.Decorations.Length;
            Assert.AreEqual(pillars + 3, egg, "every pillar, one slim stone, the ring of the hill, the stand");
            bool In(double x, double z, int n) { for (int i = 0; i < n; i++) { double dx = x - into[i].x, dz = -z - into[i].y; if (dx * dx + dz * dz < into[i].z * into[i].z) return true; } return false; }
            foreach (DecorationDef d in map.Decorations) Assert.IsTrue(In(d.Cx + 0.5, d.Cz + 0.5, egg), "a pillar");
            Assert.IsTrue(In(hx + 7.9, hz, egg), "to the far side of the ring's stones");
            Assert.IsTrue(In(hx - 9.7, hz, egg), "the slim stone");
            Assert.IsTrue(In(sx + 2.6, sz, egg), "the arch");
            Assert.IsFalse(In(5, 5, egg), "a tree is not kept");
            Assert.IsFalse(In(sx + 6, sz, egg));
            int hatched = KeepWhole.Build(all, map, false, into);
            Assert.AreEqual(pillars + 2, hatched, "after the hatch the arch may open for the kaiju again");
            Assert.IsFalse(In(sx + 2, sz, hatched));
        }

        [Test]
        public void TheRealWorldFitsTheShadersList()
        {
            MapDef map = SkybreakBasinMap.BuildSkybreakBasin(GameConfig.CreateDefault());
            WorldKitCatalog kit = WorldKitCatalog.Load();
            SeeThroughCylinder[] all = SceneryFade.Gather(WorldDresser.Plan(map, BasesFile.Load(), kit.Centroid, kit.Body), kit);
            Assert.IsTrue(all.Any(c => c.Keep == KeepWhole.EggStand), "the egg's stand is in the dressed world");
            Assert.IsFalse(all.Any(c => c.Keep == KeepWhole.Hill), "the hill's tall stones open for the fight behind them");
            var into = new Vector4[KeepWhole.Most];
            int n = KeepWhole.Build(all, map, true, into);
            Debug.Log("[kept whole] " + n + " circles: " + string.Join(", ", into.Take(n).Select(v => v.ToString("F1"))));
            Assert.Less(n, KeepWhole.Most, "none was left out");
            Assert.IsTrue(into.Take(n).All(v => v.z < 13f), "no circle wider than the hill and its stones");
        }

        [Test]
        public void AKeptPieceAsksForNoWindow()
        {
            SeeThroughCylinder pillar = At(0, 0, 1, KeepWhole.Pillar), arch = At(0, 0, 1, KeepWhole.EggStand), tree = At(0, 0, 1, KeepWhole.None);
            Assert.IsTrue(KeepWhole.Holds(pillar, false));
            Assert.IsTrue(KeepWhole.Holds(arch, true));
            Assert.IsFalse(KeepWhole.Holds(arch, false));
            Assert.IsFalse(KeepWhole.Holds(tree, true));
            float hides = SceneryFade.Covered(new[] { arch }, 0, 12, 10, 0, 0, -2, 1.2, 3, 0f, true);
            Assert.Greater(hides, 0f, "the arch in front of the hatched kaiju still opens");
            Assert.AreEqual(0f, SceneryFade.Covered(new[] { pillar }, 0, 12, 10, 0, 0, -2, 1.2, 3, 0f, true), "a pillar does not");
        }

        [Test]
        public void TheShadersAskBeforeTheyCut()
        {
            string s = File.ReadAllText(Path.Combine(Application.dataPath, "_Game", "Art/Shaders/CMFadeVolumes.hlsl"));
            StringAssert.Contains("CMAboveGround(p) < y.z || CMKeptWhole(p)", s, "a window");
            StringAssert.Contains("> 0.6 && !CMKeptWhole(p)", s, "the low views' line");
            StringAssert.Contains("_CMKeepWhole[" + KeepWhole.Most + "]", s);
        }

        // ------------------------------------------------------------------------------------------------ the two that wait

        [Test]
        public void BothNewSignsWaitForTheOwnersYes()
        {
            Assert.IsFalse(PillarMarks.Default);
            Assert.IsFalse(PillarMarks.On);
            Assert.IsFalse(GhostBlock.Default);
            Assert.IsFalse(GhostBlock.On);
            Assert.AreEqual(PillarMarks.Flag, PillarMarks.Flag.ToLowerInvariant(), "the flag test compares lower case");
            Assert.AreEqual(GhostBlock.Flag, GhostBlock.Flag.ToLowerInvariant());
        }

        [Test]
        public void ThePillarsFanIsFlatStoneOnSolidGroundWhereHeIsHitFrom()
        {
            MapDef map = SkybreakBasinMap.BuildSkybreakBasin(GameConfig.CreateDefault());
            foreach (DecorationDef d in map.Decorations)
            {
                var v = new List<Vector3>();
                var c = new List<Color32>();
                var t = new List<int>();
                PillarMarks.Shape(d.Ramp, d.Block, v, c, t);
                Assert.AreEqual(v.Count, c.Count);
                Assert.LessOrEqual(t.Count / 3, 160, "triangles");
                Assert.IsTrue(v.All(p => p.y > 0.02f && p.y < 0.07f), "flat on the ground");
                for (int i = 0; i < t.Count; i += 3) Assert.Greater(Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).y, 0f, "every face looks up");
                foreach (Vector3 p in v)
                {
                    double x = d.Cx + 0.5 + p.x, z = d.Cz + 0.5 - p.z;
                    Assert.IsTrue(ClearFloor.Usable(map, x, z), "over the drop at " + x + ", " + z);
                }
                foreach (Color32 one in c.Distinct()) Assert.Less(Mathf.Max(one.r, one.g, one.b) - Mathf.Min(one.r, one.g, one.b), 40, "no team's colour");
                // the picture lies in the half from which the simulation makes that thing
                Assert.AreEqual(Topple.Ramp, Topple.ModeFor(d, d.Cx + 0.5 - d.Ramp.Dx * PillarMarks.IconAt, d.Cz + 0.5 - d.Ramp.Dz * PillarMarks.IconAt));
                Assert.AreEqual(Topple.Block, Topple.ModeFor(d, d.Cx + 0.5 - d.Block.Dx * PillarMarks.IconAt, d.Cz + 0.5 - d.Block.Dz * PillarMarks.IconAt));
            }
        }

        [Test]
        public void TheGhostIsTheTeamsColourOrGreyAndSaysWhy()
        {
            foreach (TeamId team in new[] { TeamId.Azure, TeamId.Crimson })
            {
                Color yes = GhostBlock.Colour(team, true), no = GhostBlock.Colour(team, false);
                Assert.AreEqual(GhostBlock.Solid, yes.a, 1e-4f);
                Assert.AreEqual(CMTokens.Team(team).r, yes.r, 1e-4f);
                Assert.Less(Saturation(no), 0.12f, "grey, never red");
            }
            Assert.AreEqual("Too high", GhostBlock.Reason(TerrainHeight.RefusedTooHigh, "too high"));
            Assert.AreEqual("No room", GhostBlock.Reason(BuilderWalls.RefusedOccupied, "blocked"));
            Assert.AreEqual("No room", GhostBlock.Reason(TerrainHeight.RefusedSomeone, null));
            Assert.AreEqual("Step back", GhostBlock.Reason(TerrainHeight.RefusedSomeone, AffWords.StepBack));
            Assert.IsNull(GhostBlock.Reason(BuilderWalls.RefusedRate, "wait"), "a moment's wait is no reason");
        }
    }
}
