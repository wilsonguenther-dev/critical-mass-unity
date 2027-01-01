using System;
using System.Collections.Generic;
using UnityEngine;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// The working lists one combined mesh is made in. They are used again for the next mesh instead of being made new: a
    /// world build makes about a thousand meshes, and a fresh set for each was 150 to 200 MB of memory for a second's work,
    /// all of it alive at once and some of it never handed back.
    /// </summary>
    public sealed class GroupStreams
    {
        public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(), UV2 = new List<Vector3>();
        /// <summary>The line's direction, and whose the vertex is (FadeOwner).</summary>
        public readonly List<Vector4> UV3 = new List<Vector4>();
        public readonly List<Color32> C = new List<Color32>();
        public readonly List<Vector2> UV = new List<Vector2>();
        /// <summary>Sway: only filled (and only then given room) for a mesh whose material moves.</summary>
        public readonly List<Vector4> UV5 = new List<Vector4>();
        public readonly List<int> Tri = new List<int>();
        /// <summary>Source vertex to combined vertex, for the part being added.</summary>
        public readonly Dictionary<int, int> Map = new Dictionary<int, int>(1024);

        /// <summary>Empties every list and makes room for a mesh of this size.</summary>
        public void Begin(int vertices, int indices, bool sway)
        {
            Room(V, vertices);
            Room(N, vertices);
            Room(C, vertices);
            Room(UV, vertices);
            Room(UV2, vertices);
            Room(UV3, vertices);
            Room(UV5, sway ? vertices : 0);
            Room(Tri, indices);
            Map.Clear();
        }

        static void Room<T>(List<T> list, int count)
        {
            list.Clear();
            if (list.Capacity < count) list.Capacity = count;
        }
    }

    /// <summary>The sets of working lists a build shares. Main thread only: a worker is handed its set, it never takes one.</summary>
    public sealed class StreamPool
    {
        /// <summary>A set that grew past this many vertices is let go instead of kept (about 2 MB a set).</summary>
        public const int KeepVertices = 20000;

        readonly Stack<GroupStreams> _free = new Stack<GroupStreams>();
        /// <summary>Sets made so far (tests).</summary>
        public int Made { get; private set; }
        public int Free => _free.Count;

        public GroupStreams Take()
        {
            if (_free.Count > 0) return _free.Pop();
            Made++;
            return new GroupStreams();
        }

        public void Give(GroupStreams s)
        {
            if (s != null && s.V.Capacity <= KeepVertices && s.Tri.Capacity <= KeepVertices * 4) _free.Push(s);
        }
    }

    /// <summary>
    /// Starts a list of jobs a few ahead of the one being finished, never all at once, so only that many results are in
    /// memory. Nothing ever waits in it: a build that is dropped half way simply stops asking for more.
    /// </summary>
    public sealed class JobsAhead
    {
        readonly int _count, _window;
        readonly Action<int> _start;
        public int Started { get; private set; }

        public JobsAhead(int count, int window, Action<int> start)
        {
            _count = count;
            _window = Math.Max(1, window);
            _start = start;
        }

        /// <summary>Job "current" is about to be finished: it and the window behind it are started.</summary>
        public void Reach(int current)
        {
            while (Started < _count && Started < current + _window) _start(Started++);
        }
    }
}
