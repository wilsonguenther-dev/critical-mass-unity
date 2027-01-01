using System;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Effects;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using CriticalMass.Sim.Maps;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>The four looks behind HitLooks2, as far as numbers can hold them. Whether they look right needs a person.</summary>
    public class HitLooks2Tests
    {
        [TearDown]
        public void Back()
        {
            HitLooks2.ResetForTests();
            CMTokens.ColourBlindTeams = false;
        }

        static float Hue(Color c) { Color.RGBToHSV(c, out float h, out _, out _); return h * 360f; }
        static float Apart(float a, float b) { float d = Mathf.Abs(a - b) % 360f; return d > 180f ? 360f - d : d; }

        static World Match(TeamId me = TeamId.Azure)
        {
            GameConfig cfg = GameConfig.CreateDefault();
            return World.CreateWorld(new WorldOptions { Seed = cfg.Seed, TeamSize = cfg.TeamSize, HumanTeam = me, HumanClass = ClassId.Warrior, Config = cfg });
        }

        [Test]
        public void ItWaitsForAYes()
        {
            Assert.IsFalse(HitLooks2.Default);
            Assert.AreEqual(HitLooks2.Flag, HitLooks2.Flag.ToLowerInvariant(), "the command line is read in small letters");
        }

        [Test]
        public void AContestedHillHasBothTeamsColoursAndNeverGold()
        {
            Color gold = CMTokens.ToolBrass.Color;
            foreach (bool blind in new[] { false, true })
            {
                CMTokens.ColourBlindTeams = blind;
                (Color a, Color b) = HitLooks2.RingColours(HillState.Contested, gold);
                Assert.AreEqual((Color32)CMTokens.Team(TeamId.Azure), (Color32)a);
                Assert.AreEqual((Color32)CMTokens.Team(TeamId.Crimson), (Color32)b);
                Assert.Greater(Apart(Hue(a), Hue(b)), 90f);
            }
            CMTokens.ColourBlindTeams = false;
            (Color first, Color second) = HitLooks2.RingColours(HillState.Contested, gold);
            Assert.Greater(Apart(Hue(first), Hue(gold)), 25f);
            Assert.Greater(Apart(Hue(second), Hue(gold)), 25f);
            (Color x, Color y) = HitLooks2.RingColours(HillState.Crimson, Color.red);
            Assert.AreEqual(x, y, "held: one colour");
            Assert.AreEqual(Color.red, x, "held: as it was");
        }

        [Test]
        public void TheRingTakesTurnsAndItsSecondHalfGoesOnWhereTheFirstStops()
        {
            // the model: half a ring of 24 pieces of 7.5 degrees with a small gap between them, lying flat on y
            for (int up = 0; up < 3; up++)
            {
                var v = new Vector3[24 * 4];
                var c = new Color32[v.Length];
                for (int k = 0; k < 24; k++)
                    for (int e = 0; e < 4; e++)
                    {
                        float a = (-90f + 7.5f * k + (e < 2 ? 0.2f : 7.3f)) * Mathf.Deg2Rad, r = (e & 1) == 0 ? 5.47f : 6.03f;
                        Vector3 p = default;
                        p[up] = (e & 1) * 0.09f; p[(up + 1) % 3] = Mathf.Cos(a) * r; p[(up + 2) % 3] = Mathf.Sin(a) * r;
                        v[k * 4 + e] = p;
                        c[k * 4 + e] = new Color32(128, 240, 250, 191);
                    }
                HitLooks2.InTurns(v, c);
                int first = 0, turns = 0;
                for (int k = 0; k < 24; k++)
                {
                    for (int e = 1; e < 4; e++) Assert.AreEqual(c[k * 4].a, c[k * 4 + e].a, "one piece, one colour");
                    Assert.That(c[k * 4].a, Is.EqualTo(HitLooks2.FirstCode).Or.EqualTo(HitLooks2.SecondCode));
                    if (c[k * 4].a == HitLooks2.FirstCode) first++;
                    if (k > 0 && c[k * 4].a != c[k * 4 - 4].a) turns++;
                }
                Assert.AreEqual(12, first, "half of it is each team's");
                Assert.AreEqual(HitLooks2.RingTurns / 2 - 1, turns);
                Assert.AreNotEqual(c[0].a, c[v.Length - 1].a, "the other half is this one turned round: it starts with the other colour");
            }
            Assert.AreEqual(3, Mathf.RoundToInt(HitLooks2.FirstCode * 8f / 255f));
            Assert.AreEqual(7, Mathf.RoundToInt(HitLooks2.SecondCode * 8f / 255f));
        }

        [Test]
        public void OnlyTheKaijusOwnSideIsSpared()
        {
            foreach (TeamId me in new[] { TeamId.Azure, TeamId.Crimson })
            {
                World w = Match(me);
                foreach (KaijuState s in new[] { KaijuState.Egg, KaijuState.Neutral, KaijuState.Azure, KaijuState.Crimson, KaijuState.Berserk })
                {
                    w.Kaiju.State = s;
                    bool ours = s == KaijuState.Azure && me == TeamId.Azure || s == KaijuState.Crimson && me == TeamId.Crimson;
                    Assert.AreEqual(ours, HitLooks2.SlamSpares(w, 0), me + " sees " + s);
                    if (ours) Assert.IsFalse(Kaiju.KaijuHostileTo(w, 0));
                }
                Assert.IsFalse(HitLooks2.SlamSpares(w, -1), "nobody sits here: the full warning");
            }
        }

        [Test]
        public void TheLightOnAStruckBodyKeepsHisTeamAndHisShape()
        {
            foreach (TeamId t in new[] { TeamId.Azure, TeamId.Crimson })
            {
                // what a struck cloth in his team's colour looks like: the shader mixes the light in by this share
                Color team = CMTokens.Team(t), struck = Color.Lerp(team.linear, HitLooks2.FlashLight.linear, HitLooks2.FlashShare).gamma;
                Assert.Less(Apart(Hue(team), Hue(struck)), 20f, t + " keeps his hue");
                Color.RGBToHSV(HitLooks2.FlashLight, out _, out float light, out float bright);
                Assert.Less(light, 0.25f, "the light itself is nobody's colour: red is Crimson");
                Assert.Greater(bright, 0.95f);
            }
            Assert.LessOrEqual(HitLooks2.FlashShareOf(false, true), 0.5f, "more than half of him is still his own shading");
            Assert.Less(HitLooks2.FlashShareOf(true, true), HitLooks2.FlashShareOf(false, true));
            Assert.LessOrEqual(HitLooks2.FlashShareOf(true, false), HitLooks2.FlashShareOf(true, true));
        }

        /// <summary>What one frame of the effects draws: the ground layer and the air layer.</summary>
        static (FxMeshBuilder ground, FxMeshBuilder air) Draw(World w, GameConfig cfg, FxEvent? hit, double after)
        {
            var scene = new FxScene(cfg, w.Map);
            var ground = new FxMeshBuilder("g", CombatFx.GroundVerts, CombatFx.GroundVerts * 3);
            var air = new FxMeshBuilder("a", CombatFx.AirVerts, CombatFx.AirVerts * 3);
            var solid = new FxMeshBuilder("s", CombatFx.SolidVerts, CombatFx.SolidVerts * 3);
            double now = 0;
            if (hit.HasValue)
            {
                FxEvent e = hit.Value;
                scene.OnFx(ref e, w);
                now = e.Tick / cfg.SimHz;
            }
            now += scene.S(after);
            scene.Advance(now);
            scene.Build(now, w, Vector3.right, Vector3.forward, ground, air, solid);   // seen from straight above
            return (ground, air);
        }

        [Test]
        public void ABlowOpensTheWayItGoes()
        {
            World w = Match();
            GameConfig cfg = w.Config;
            double x = w.X[1], z = w.Z[1];
            foreach ((double dx, double dz) in new[] { (1.0, 0.0), (0.0, 1.0), (-0.6, 0.8) })
                foreach (byte tier in new byte[] { 0, 1 })
                {
                    var e = new FxEvent { Kind = FxKind.Hit, Tick = 30, A = 1, B = 0, X = x, Z = z, DirX = dx, DirZ = dz, Value = 20, Tier = tier, Local = true };
                    HitLooks2.Set(false);
                    int before = Draw(w, cfg, e, 0.05).air.IndexCount;
                    HitLooks2.Set(true);
                    FxMeshBuilder air = Draw(w, cfg, e, 0.05).air;
                    Assert.Less(air.IndexCount, before, "fewer triangles than the star and the arc");
                    var way = new Vector3((float)dx, 0f, -(float)dz);
                    Vector3 from = new Vector3((float)x, 0f, -(float)z);
                    float ahead = 0f, back = 0f;
                    for (int i = 0; i < air.VertCount; i++)
                    {
                        float a = Vector3.Dot(air.PosAt(i) - from, way);
                        ahead = Mathf.Max(ahead, a); back = Mathf.Max(back, -a);
                    }
                    Assert.Greater(ahead, back, "it reaches further behind him than in front");
                }
        }

        [Test]
        public void ASlamThatSparesMeIsTheSameCircleButEmptyAndBroken()
        {
            World w = Match();
            GameConfig cfg = w.Config;
            w.Kaiju.TelegraphX = w.X[0]; w.Kaiju.TelegraphZ = w.Z[0];
            w.Kaiju.TelegraphIn = Telegraphs.SlamTotalSim(w) * 0.5;
            float r = (float)cfg.Kaiju.SlamRadius;
            var c = new Vector3((float)w.X[0], 0f, -(float)w.Z[0]);
            (int inside, float far, int tris) Ring(KaijuState s, bool on)
            {
                w.Kaiju.State = s;
                HitLooks2.Set(on);
                FxMeshBuilder g = Draw(w, cfg, null, 0.0).ground;
                int inner = 0;
                float most = 0f;
                for (int i = 0; i < g.VertCount; i++)
                {
                    Vector3 p = g.PosAt(i) - c; p.y = 0f;
                    if (p.magnitude < r * 0.9f) inner++;
                    most = Mathf.Max(most, p.magnitude);
                }
                return (inner, most, g.IndexCount / 3);
            }
            var theirs = Ring(KaijuState.Crimson, true);
            Assert.AreEqual(Ring(KaijuState.Crimson, false), theirs, "the warning for those it hits is the one of before");
            Assert.Greater(theirs.inside, 0);
            var ours = Ring(KaijuState.Azure, true);
            Assert.AreEqual(0, ours.inside, "nothing filled");
            Assert.That(ours.far, Is.EqualTo(r).Within(0.1f), "the same circle");
            Assert.Less(ours.tris, theirs.tris);
        }

        [Test]
        public void AHoleInABridgeIsOpenToTheSky()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            MapDef map = SkybreakBasinMap.BuildSkybreakBasin(cfg);
            byte[] was = (byte[])map.Cells.Clone();
            int found = 0;
            for (int i = 0; i < was.Length && found < 40; i++)
            {
                int x = i % map.Width, z = i / map.Width;
                if (was[i] != Cell.Bridge || x < 1 || z < 1 || x >= map.Width - 1 || z >= map.Height - 1) continue;
                found++;
                var now = (byte[])was.Clone();
                now[i] = Cell.Void;
                var dug = new bool[was.Length];
                dug[i] = true;
                int closed = 0, open = 0;
                for (int k = 0; k < 2; k++)
                {
                    HitLooks2.Set(k == 1);
                    var m = new TerrainEditMesh();
                    m.Build(map.Width, map.Height, now, map.Height01, was, dug, x, z, x + 1, z + 1);
                    Assert.AreEqual(1, m.BridgeHoles);
                    float deep = 0f, deck = (float)map.Height01[i];
                    foreach (Vector3 p in m.Verts) deep = Mathf.Max(deep, deck - p.y);
                    if (k == 0) { closed = m.Tris.Count / 3; continue; }
                    open = m.Tris.Count / 3;
                    Assert.Less(deep, 0.35f, x + "," + z + ": nothing hangs under the deck but the boards and beams");
                    // nothing of the hole's own lies under its middle
                    var mid = new Vector2(x + 0.5f, -(z + 0.5f));
                    for (int t = 0; t < m.Tris.Count; t += 3)
                        Assert.IsFalse(Inside(mid, m.Verts[m.Tris[t]], m.Verts[m.Tris[t + 1]], m.Verts[m.Tris[t + 2]]), x + "," + z + ": the middle is open");
                }
                Assert.Less(open, closed, "fewer triangles than before");
            }
            Assert.Greater(found, 20);
        }

        static bool Inside(Vector2 p, Vector3 a, Vector3 b, Vector3 c)
        {
            float s(Vector3 u, Vector3 v) => (v.x - u.x) * (p.y - u.z) - (v.z - u.z) * (p.x - u.x);
            float x = s(a, b), y = s(b, c), z = s(c, a);
            return x > 1e-6f && y > 1e-6f && z > 1e-6f || x < -1e-6f && y < -1e-6f && z < -1e-6f;
        }
    }
}
