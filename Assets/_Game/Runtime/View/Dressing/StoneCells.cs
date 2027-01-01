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
            var o = new StoneCells();
            int[] order = ArrayPool<int>.Shared.Rent(n), spare = ArrayPool<int>.Shared.Rent(3 * n);
            try
            {
                for (int i = 0; i < n; i++) order[i] = i;
                o.Halve(v, tri, order, spare, 0, n, Math.Max(Leaf, n / Ranges));
                for (int i = 0; i < n; i++) for (int k = 0; k < 3; k++) spare[3 * i + k] = tri[3 * order[i] + k];
                for (int i = 0; i < 3 * n; i++) tri[i] = spare[i];
            }
            finally { ArrayPool<int>.Shared.Return(order); ArrayPool<int>.Shared.Return(spare); }
            return o;
        }

        void Halve(List<Vector3> v, List<int> tri, int[] order, int[] spare, int from, int to, int leaf)
        {
            Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            int a = int.MaxValue, b = -1;
            for (int i = from; i < to; i++)
            {
                int t = 3 * order[i];
                for (int k = 0; k < 3; k++)
                {
                    int j = tri[t + k];
                    lo = Vector3.Min(lo, v[j]);
                    hi = Vector3.Max(hi, v[j]);
                    a = Math.Min(a, j);
                    b = Math.Max(b, j);
                }
                float x = Middle(v, tri, t, true), z = Middle(v, tri, t, false);
                x0 = Math.Min(x0, x); x1 = Math.Max(x1, x);
                z0 = Math.Min(z0, z); z1 = Math.Max(z1, z);
            }
            var box = new Bounds();
            box.SetMinMax(lo, hi);
            int me = All.Count;
            All.Add(new Range { Start = 3 * from, Count = 3 * (to - from), FirstVertex = a, Vertices = b - a + 1, Box = box });
            bool alongX = x1 - x0 >= z1 - z0;
            if (to - from > leaf && Math.Max(x1 - x0, z1 - z0) > Side)
            {
                float cut = alongX ? 0.5f * (x0 + x1) : 0.5f * (z0 + z1);
                int near = from, far = 0;
                for (int i = from; i < to; i++)
                {
                    int t = order[i];
                    if (Middle(v, tri, 3 * t, alongX) < cut) order[near++] = t;
                    else spare[far++] = t;
                }
                for (int i = 0; i < far; i++) order[near + i] = spare[i];
                if (near > from && near < to)
                {
                    Halve(v, tri, order, spare, from, near, leaf);
                    Halve(v, tri, order, spare, near, to, leaf);
                }
            }
            Range r = All[me];
            r.Next = All.Count;
            if (r.IsLeaf(me)) r.Part = Parts++;
            All[me] = r;
        }

        static float Middle(List<Vector3> v, List<int> tri, int t, bool x) =>
            x ? (v[tri[t]].x + v[tri[t + 1]].x + v[tri[t + 2]].x) / 3f : (v[tri[t]].z + v[tri[t + 1]].z + v[tri[t + 2]].z) / 3f;
    }
}
