using System.Collections.Generic;
using CriticalMass.Runtime.View;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using CriticalMass.Sim.Maps;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>A dug bridge square is a clear hole (torn boards, a dark drop) and a mended one is whole again, on every bridge of the map.</summary>
    public class DugBridgeTests
    {
        static MapDef Map() => SkybreakBasinMap.BuildSkybreakBasin(GameConfig.CreateDefault());

        static TerrainEditMesh Built(MapDef map, int i, byte now)
        {
            var cells = (byte[])map.Cells.Clone();
            var pristine = (byte[])map.Cells.Clone();
            var touched = new bool[cells.Length];
            cells[i] = now;
            touched[i] = true;
            int x = i % map.Width, z = i / map.Width;
            var m = new TerrainEditMesh();
            m.Build(map.Width, map.Height, cells, map.Height01, pristine, touched, x, z, x + 1, z + 1);
            return m;
        }

        static IEnumerable<int> BridgeCells(MapDef map)
        {
            for (int i = 0; i < map.Cells.Length; i++) if (map.Cells[i] == Cell.Bridge) yield return i;
        }

        [Test]
        public void ASquareIsWholeDugOrMended()
        {
            Assert.AreEqual(DugBridges.State.Whole, DugBridges.Of(Cell.Bridge, Cell.Bridge));
            Assert.AreEqual(DugBridges.State.Hole, DugBridges.Of(Cell.Bridge, Cell.Void));
            Assert.AreEqual(DugBridges.State.Mended, DugBridges.Of(Cell.Bridge, Cell.Floor));
            Assert.AreEqual(DugBridges.State.Whole, DugBridges.Of(Cell.Bridge, Cell.Wall), "the deck runs on under the fallen pillar");
            Assert.AreEqual(DugBridges.State.Whole, DugBridges.Of(Cell.Floor, Cell.Void), "a pit in the ground is not a bridge's");
            Assert.AreEqual(DugBridges.State.Whole, DugBridges.Of(Cell.Void, Cell.Bridge), "the fallen pillar's slabs");
        }

        [Test]
        public void EveryDugSquareHasTornBoardsAndIsOpenToTheSky()
        {
            MapDef map = Map();
            int seen = 0;
            foreach (int i in BridgeCells(map))
            {
                int x = i % map.Width, z = i / map.Width;
                TerrainEditMesh m = Built(map, i, Cell.Void);
                Assert.AreEqual(1, m.BridgeHoles, x + "," + z);
                Assert.LessOrEqual(m.Tris.Count / 3, TerrainEditMesh.MaxTrisPerBridgeHole, x + "," + z);
                Assert.Greater(m.TornBoards, 2, x + "," + z + ": torn ends");
                float top = (float)map.Height01[i], lowest = float.MaxValue;
                for (int v = 0; v < m.Verts.Count; v++)
                {
                    Vector3 p = m.Verts[v];
                    Assert.That(p.x, Is.InRange(x - 0.35f, x + 1.35f), "stays by its square");
                    Assert.That(-p.z, Is.InRange(z - 0.35f, z + 1.35f), "stays by its square");
                    lowest = Mathf.Min(lowest, p.y);
                    // The middle of the square is open: nothing at the deck's height covers it.
                    if (p.y > top - 0.1f) Assert.Greater(Mathf.Max(Mathf.Abs(p.x - x - 0.5f), Mathf.Abs(-p.z - z - 0.5f)), 0.15f, x + "," + z + ": the hole's middle");
                }
                Assert.Greater(lowest, top - 0.4f, x + "," + z + ": nothing hangs under the deck but the boards and beams");
                // and nothing of the hole's own lies under its middle, at any height: one sees through it
                var mid = new Vector2(x + 0.5f, -(z + 0.5f));
                for (int t = 0; t < m.Tris.Count; t += 3)
                    Assert.IsFalse(Inside(mid, m.Verts[m.Tris[t]], m.Verts[m.Tris[t + 1]], m.Verts[m.Tris[t + 2]]), x + "," + z + ": the middle is open");
                seen++;
            }
            Assert.Greater(seen, 100);
        }

        static bool Inside(Vector2 p, Vector3 a, Vector3 b, Vector3 c)
        {
            float s(Vector3 u, Vector3 v) => (v.x - u.x) * (p.y - u.z) - (v.z - u.z) * (p.x - u.x);
            float x = s(a, b), y = s(b, c), z = s(c, a);
            return x > 1e-6f && y > 1e-6f && z > 1e-6f || x < -1e-6f && y < -1e-6f && z < -1e-6f;
        }

        [Test]
        public void AMendedSquareIsClosedWithNewBoards()
        {
            MapDef map = Map();
            foreach (int i in BridgeCells(map))
            {
                int x = i % map.Width, z = i / map.Width;
                TerrainEditMesh m = Built(map, i, Cell.Floor);
                Assert.AreEqual(0, m.BridgeHoles);
                Assert.LessOrEqual(m.Tris.Count / 3, TerrainEditMesh.MaxTrisPerMendedSquare, x + "," + z);
                double area = 0;
                for (int t = 0; t < m.Tris.Count; t += 3)
                {
                    Vector3 a = m.Verts[m.Tris[t]], b = m.Verts[m.Tris[t + 1]], c = m.Verts[m.Tris[t + 2]];
                    if (m.Normals[m.Tris[t]].y < 0.7f) continue;
                    area += Mathf.Abs((b.x - a.x) * (c.z - a.z) - (b.z - a.z) * (c.x - a.x)) * 0.5f;
                }
                Assert.Greater(area, 0.85, x + "," + z + ": boards cover the square");
            }
        }

        /// <summary>A square of bridge the pillar came down on: its stones and nothing else, so the squares beside it stay as they were.</summary>
        [Test]
        public void TheFallenPillarOnABridgeStaysInItsOwnSquare()
        {
            MapDef map = Map();
            foreach (int i in BridgeCells(map))
            {
                int x = i % map.Width, z = i / map.Width;
                TerrainEditMesh m = Built(map, i, Cell.Wall);
                Assert.AreEqual(1, m.FallenCells, x + "," + z);
                Assert.AreEqual(0, m.PatchCells + m.BridgeHoles, x + "," + z + ": no boards under the stones");
                foreach (Vector3 p in m.Verts)
                    Assert.IsTrue(p.x >= x - 1e-3f && p.x <= x + 1.001f && -p.z >= z - 1e-3f && -p.z <= z + 1.001f, x + "," + z + ": inside the square, " + p.x + ", " + -p.z);
            }
        }

        [Test]
        public void TheShaderNeverCutsTheBoardsThatMendAHole()
        {
            // The mended boards wear the paint grain like the scenery, and the shader took every grained surface for a deck:
            // a filled hole was solid in the match and still drawn as a hole.
            Material boards = TerrainEditMesh.Material();
            Assert.AreEqual(1f, boards.GetFloat("_OutlineWeightUV4"), "the boards' own mark");
            string hlsl = System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "_Game", "Art", "Shaders", "CMToonCommon.hlsl"));
            StringAssert.Contains("&& _OutlineWeightUV4 < 0.5) CMDugBridgeClip(positionWS);", hlsl, "the cut passes them by");
            Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(hlsl, @"CMDugBridgeClip\(positionWS\)").Count, "one place cuts, for every pass");
        }

        [Test]
        public void DustAndPiecesAreWhatTheGroundIsMadeOf()
        {
            Assert.AreEqual(GroundStuff.Wood, GroundKinds.Of(Cell.Bridge, Cell.Void, GroundStuff.Grass));
            Assert.AreEqual(GroundStuff.Wood, GroundKinds.Of(Cell.Bridge, Cell.Floor, GroundStuff.Grass));
            Assert.AreEqual(GroundStuff.Stone, GroundKinds.Of(Cell.Void, Cell.Bridge, GroundStuff.Grass));
            Assert.AreEqual(GroundStuff.Stone, GroundKinds.Of(Cell.BreakableIntact, Cell.BreakableDestroyed, GroundStuff.Grass));
            Assert.AreEqual(GroundStuff.Earth, GroundKinds.Of(Cell.Floor, Cell.Void, GroundStuff.Grass));
            Assert.AreEqual(GroundStuff.Stone, GroundKinds.Of(Cell.Floor, Cell.Floor, GroundStuff.Stone));
            Assert.AreEqual(GroundStuff.Nothing, GroundKinds.Of(Cell.Void, Cell.Void, GroundStuff.Grass));
            Assert.AreEqual(GroundStuff.Earth, GroundKinds.Painted(new Color(0f, 0f, 1f)));
            Assert.AreEqual(GroundStuff.Stone, GroundKinds.Painted(new Color(0.2f, 0f, 0f)));
            Assert.AreEqual(GroundStuff.Grass, GroundKinds.Painted(new Color(4f, 0f, 0f)));
        }
    }
}
