using System;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// Hands the memory a world build is finished with back to the system. The collector only lets a free block go once it has
    /// stayed free through several collections; a match makes those by itself, a still menu makes none and kept all of it.
    /// Runs in slices of a few milliseconds a frame, once each time it is asked to begin.
    /// </summary>
    public sealed class HeapTidy
    {
        public const int Collections = 7;
        public const ulong SliceNs = 3000000;
        /// <summary>One collection is given up after this many slices, so it can never run on.</summary>
        public const int MaxSlices = 120;

        /// <summary>The results page's tidy: a third of the slice, so a weak machine's frame there carries 1 ms of it and not 3, and three
        /// times the slices, so one collection may still do as much work before it is given up.</summary>
        public const ulong ResultsSliceNs = SliceNs / 3;
        public const int ResultsMaxSlices = MaxSlices * 3;

        readonly ulong _slice;
        readonly int _most;
        int _left, _slices;
        public bool Busy => _left > 0;

        /// <summary>The nanoseconds of one slice, and the slices one collection may take.</summary>
        public ulong Slice => _slice;
        public int MostSlices => _most;

        public HeapTidy(ulong sliceNs = SliceNs, int mostSlices = MaxSlices)
        {
            _slice = sliceNs;
            _most = mostSlices;
        }

        public void Begin()
        {
            _left = Collections;
            _slices = 0;
        }

        public void Stop() => _left = 0;

        /// <summary>One slice. collect: runs the collector for that many nanoseconds, true while it has more to do.</summary>
        public void Step(Func<ulong, bool> collect)
        {
            if (_left <= 0) return;
            bool more = collect(_slice);
            if (more && ++_slices < _most) return;
            _slices = 0;
            _left--;
        }
    }
}
