using System.Collections;
using System.Collections.Generic;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.View.Dressing;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CriticalMass.Runtime.PlayTests
{
    /// <summary>The world as it is built for a match: no triangle of a joined scenery group runs from one piece to another or out of the place its
    /// own piece stands in, and no cell of a breakable wall reaches into the cell beside it.</summary>
    public sealed class WallShapePlayTests
    {
        /// <summary>What the finishing may add round a model (u): bent walls 0.4 at most, tiles on a roof.</summary>
        const float Slack = 0.6f;

        [TearDown]
        public void TearDown() => WorldView.GroupForTests = null;

        [UnityTest]
        public IEnumerator NothingOfTheBuiltWorldIsStretched()
        {
            int groups = 0, walls = 0;
            long triangles = 0;
            var bad = new List<string>();
            WorldView.GroupForTests = (name, v, tri, first, boxes) =>
            {
                groups++;
                var part = new int[v.Count];
                for (int k = 0; k < first.Length; k++)
                    for (int i = first[k], e = k + 1 < first.Length ? first[k + 1] : v.Count; i < e; i++) part[i] = k;
                string said = null;
                for (int i = 0; i < v.Count && said == null; i++)
                {
                    Bounds? box = boxes[part[i]];
                    if (box == null) continue;
                    Bounds at = box.Value;
                    at.Expand(2f * Slack);
                    if (!at.Contains(v[i])) said = $"{name}: a point at {v[i]} of a piece that stands in {box.Value}";
                }
                for (int i = 0; i < tri.Count && said == null; i += 3)
                {
                    triangles++;
                    if (part[tri[i]] != part[tri[i + 1]] || part[tri[i]] != part[tri[i + 2]]) said = name + ": a triangle joins two pieces";
                }
                if (said != null) bad.Add(said);
            };
            SceneManager.LoadScene("Assets/_Game/Scenes/Boot.unity");
            yield return null;
            yield return null;
            WorldView view = null;
            for (int i = 0; i < 3000 && (view == null || view.Plan == null || WorldView.Building); i++)
            {
                view = Object.FindAnyObjectByType<WorldView>();
                yield return null;
            }
            if (view == null || view.Plan == null) Assert.Ignore("no dressed world (kit not imported)");
            yield return null;
            foreach (MeshFilter mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                if (!mf.name.StartsWith("Cell ") || mf.sharedMesh == null || !int.TryParse(mf.name.Substring(5), out int own)) continue;
                walls++;
                int open = OpenSides(mf.sharedMesh);
                if (open > 0) bad.Add($"{mf.transform.parent.name}, cell {own}: {open} open sides, one looks into the stones");
                int width = Object.FindAnyObjectByType<SimDriverBehaviour>().World.Map.Width;
                var me = new Vector2(own % width + 0.5f, own / width + 0.5f);
                foreach (Transform other in mf.transform.parent)
                {
                    if (!other.name.StartsWith("Cell ") || !int.TryParse(other.name.Substring(5), out int next) || next == own) continue;
                    var it = new Vector2(next % width + 0.5f, next / width + 0.5f);
                    float over = 0f;
                    foreach (Vector3 v in mf.sharedMesh.vertices)
                    {
                        Vector3 p = mf.transform.TransformPoint(v);
                        over = Mathf.Max(over, Vector2.Dot(new Vector2(p.x, -p.z) - (it + me) * 0.5f, (it - me).normalized));
                    }
                    if (over > 0.5f) bad.Add($"{mf.transform.parent.name}, cell {own}: reaches {over:0.00} u into cell {next}");
                }
            }
            Debug.Log($"[WallShape] {groups} groups, {triangles} triangles, {walls} wall cells, {bad.Count} faults");
            Assert.Greater(groups, 50, "the search finds them");
            Assert.Greater(walls, 10);
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        /// <summary>Sides of triangles that no other triangle closes, points taken together to a thousandth. A triangle that lies flat is no witness:
        /// the joints painted on the roofs are single sheets. A missing side of a stone still shows at the upright faces beside it.</summary>
        static int OpenSides(Mesh m)
        {
            Vector3[] v = m.vertices;
            int[] t = m.triangles;
            var sides = new Dictionary<(Vector3Int, Vector3Int), int>();
            Vector3Int At(int i) => Vector3Int.RoundToInt(v[t[i]] * 1000f);
            for (int i = 0; i < t.Length; i++)
            {
                Vector3Int a = At(i), b = At(i % 3 == 2 ? i - 2 : i + 1);
                if (a == b || At(i - i % 3).y == At(i - i % 3 + 1).y && a.y == b.y && At(i - i % 3).y == At(i - i % 3 + 2).y) continue;
                sides.TryGetValue((a, b), out int n);
                sides[(a, b)] = n + 1;
            }
            int open = 0;
            foreach (var s in sides)
            {
                if (s.Key.Item1.y == s.Key.Item2.y) continue;   // its other side may be one of those
                sides.TryGetValue((s.Key.Item2, s.Key.Item1), out int back);
                open += Mathf.Max(0, s.Value - back);
            }
            return open;
        }
    }
}
