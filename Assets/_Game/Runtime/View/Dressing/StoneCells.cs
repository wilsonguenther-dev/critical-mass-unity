using System;
using System.Buffers;
using System.Collections.Generic;
using UnityEngine;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// A scenery group is one big mesh, up to a whole base. So that StoneGhost can draw a part of it in another way, its triangles lie
    /// sorted by place: a tree of ranges, each half of the one above it. Sub-mesh 0 is the whole mesh and is all that is drawn otherwise.
    /// The smallest ranges (the leaves) are further sub-meshes, in a second copy of the indices behind the first: Unity allows no two sub-meshes
    /// over the same indices. They cost that memory, and no time until a renderer is given materials for them.
    /// Made on the worker that builds the group; only reads and writes the lists it is given.
    /// </summary>
    public sealed class StoneCells
    {
        /// <summary>A mesh of fewer triangles stays one piece; a range is halved down to Leaf triangles (more in a very big mesh, so that there are
        /// about Ranges at most) or Side u.</summary>
        public const int Whole = 1500, Leaf = 1500, Ranges = 24;
        public const float Side = 1.2f;

        public struct Range
        {
            /// <summary>Its first index and how many; the range that follows when this one and all below it are done.</summary>
            public int Start, Count, Next;
            public int FirstVertex, Vertices;
            public Bounds Box;
            /// <summary>The sub-mesh that draws it: 1 and up for a leaf, 0 for a range that only holds others.</summary>
            public int Part;
            public bool IsLeaf(int i) => Next == i + 1;
        }

        public readonly List<Range> All = new List<Range>();
        /// <summary>How many sub-meshes the mesh has: the whole and every leaf.</summary>
        public int Parts { get; private set; } = 1;

        /// <summary>Where each sub-mesh lies in the index buffer (first index, how many): the whole in the first copy, the leaves side by side in the
        /// second. This is all that SetSubMesh is ever told.</summary>
        public List<(int start, int count)> Layout()
        {
            var l = new List<(int, int)> { (0, All[0].Count) };
            for (int i = 0; i < All.Count; i++) if (All[i].Part > 0) l.Add((All[0].Count + All[i].Start, All[i].Count));
            return l;
        }

        /// <summary>The first two of these ranges that share an index, or (-1, -1). Unity warns of every such pair, and will refuse them.</summary>
        public static (int a, int b) Shared(IReadOnlyList<(int start, int count)> parts)
        {
            for (int a = 0; a < parts.Count; a++)
                for (int b = a + 1; b < parts.Count; b++)
                    if (parts[a].count > 0 && parts[b].count > 0 && parts[a].start < parts[b].start + parts[b].count && parts[b].start < parts[a].start + parts[a].count) return (a, b);
            return (-1, -1);
        }

        /// <summary>Sorts the triangles in place; null for a small mesh. Triangles of one range keep their order.</summary>
        public static StoneCells Sort(List<Vector3> v, List<int> tri)
        {
            int n = tri.Count / 3;
            if (n < Whole) return null;
            int[] order = ArrayPool<int>.Shared.Rent(n), spare = ArrayPool<int>.Shared.Rent(3 * n), t = ArrayPool<int>.Shared.Rent(3 * n);
            Vector3[] p = ArrayPool<Vector3>.Shared.Rent(v.Count);
            float[] x = ArrayPool<float>.Shared.Rent(n), z = ArrayPool<float>.Shared.Rent(n);
            try
            {
                tri.CopyTo(0, t, 0, 3 * n);
                v.CopyTo(p);
                for (int i = 0, k = 0; i < n; i++, k += 3)
                {
                    Vector3 a = p[t[k]], b = p[t[k + 1]], c = p[t[k + 2]];
                    order[i] = i;
                    x[i] = (a.x + b.x + c.x) / 3f;
                    z[i] = (a.z + b.z + c.z) / 3f;
                }
                var w = new Work { O = new StoneCells(), P = p, T = t, Order = order, Spare = spare, X = x, Z = z, Leaf = Math.Max(Leaf, n / Ranges) };
                w.Halve(0, n, out _);
                for (int i = 0, k = 0; i < n; i++) for (int from = 3 * order[i], e = from + 3; from < e; from++) tri[k++] = t[from];
                return w.O;
            }
            finally
            {
                ArrayPool<int>.Shared.Return(order); ArrayPool<int>.Shared.Return(spare); ArrayPool<int>.Shared.Return(t);
                ArrayPool<Vector3>.Shared.Return(p);
                ArrayPool<float>.Shared.Return(x); ArrayPool<float>.Shared.Return(z);
            }
        }

        struct Reach { public Vector3 Lo, Hi; public int First, Last; }

        /// <summary>One sort. The middles of the triangles are worked out once; the corners are read once, in the leaves, and a range that holds
        /// others reaches as far as they do.</summary>
        struct Work
        {
            public StoneCells O;
            public Vector3[] P;
            public int[] T, Order, Spare;
            public float[] X, Z;
            public int Leaf;

            public void Halve(int from, int to, out Reach reach)
            {
                List<Range> all = O.All;
                int me = all.Count, near = from;
                all.Add(default);
                if (to - from > Leaf)
                {
                    float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
                    for (int i = from; i < to; i++)
                    {
                        float x = X[Order[i]], z = Z[Order[i]];
                        if (x < x0) x0 = x;
                        if (x > x1) x1 = x;
                        if (z < z0) z0 = z;
                        if (z > z1) z1 = z;
                    }
                    if (Math.Max(x1 - x0, z1 - z0) > Side)
                    {
                        bool alongX = x1 - x0 >= z1 - z0;
                        float cut = alongX ? 0.5f * (x0 + x1) : 0.5f * (z0 + z1);
                        float[] at = alongX ? X : Z;
                        int far = 0;
                        for (int i = from; i < to; i++)
                        {
                            int t = Order[i];
                            if (at[t] < cut) Order[near++] = t;
                            else Spare[far++] = t;
                        }
                        Array.Copy(Spare, 0, Order, near, far);
                    }
                }
                if (near > from && near < to)
                {
                    Halve(from, near, out Reach a);
                    Halve(near, to, out Reach b);
                    reach = new Reach { Lo = Vector3.Min(a.Lo, b.Lo), Hi = Vector3.Max(a.Hi, b.Hi), First = Math.Min(a.First, b.First), Last = Math.Max(a.Last, b.Last) };
                }
                else Measure(from, to, out reach);
                var box = new Bounds();
                box.SetMinMax(reach.Lo, reach.Hi);
                var r = new Range { Start = 3 * from, Count = 3 * (to - from), FirstVertex = reach.First, Vertices = reach.Last - reach.First + 1, Box = box, Next = all.Count };
                if (r.IsLeaf(me)) r.Part = O.Parts++;
                all[me] = r;
            }

            void Measure(int from, int to, out Reach reach)
            {
                Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
                int first = int.MaxValue, last = -1;
                for (int i = from; i < to; i++)
                    for (int k = 3 * Order[i], e = k + 3; k < e; k++)
                    {
                        int j = T[k];
                        Vector3 q = P[j];
                        if (q.x < lo.x) lo.x = q.x;
                        if (q.y < lo.y) lo.y = q.y;
                        if (q.z < lo.z) lo.z = q.z;
                        if (q.x > hi.x) hi.x = q.x;
                        if (q.y > hi.y) hi.y = q.y;
                        if (q.z > hi.z) hi.z = q.z;
                        if (j < first) first = j;
                        if (j > last) last = j;
                    }
                reach = new Reach { Lo = lo, Hi = hi, First = first, Last = last };
            }
        }
    }
}
