using System;
using System.Buffers;
using System.Collections.Generic;
using UnityEngine;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// A scenery group is one big mesh, up to a whole base. So that StoneGhost can draw a part of it in another way, its triangles lie
    /// sorted by place: a tree of ranges, each half of the one above it. Range 0 is the whole mesh and is all that is drawn otherwise;
    /// the others are further sub-meshes over the same triangles and cost nothing until a renderer is given materials for them.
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
            public bool IsLeaf(int i) => Next == i + 1;
        }

        public readonly List<Range> All = new List<Range>();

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
            All[me] = r;
        }

        static float Middle(List<Vector3> v, List<int> tri, int t, bool x) =>
            x ? (v[tri[t]].x + v[tri[t + 1]].x + v[tri[t + 2]].x) / 3f : (v[tri[t]].z + v[tri[t + 1]].z + v[tri[t + 2]].z) / 3f;
    }
}
