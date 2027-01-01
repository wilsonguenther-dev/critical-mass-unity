// Demo tools: the way to the hill, for the line, the mark at the screen's edge and the trail on the ground. Pure sim and read only, so that the
// player in the tests who knows nothing of the map (FindTheHillTests) follows the very arrow the screen shows.
using System;
using System.Collections.Generic;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Sim.Core
{
    /// <summary>Which way to walk to the hill now, and how far it is. It looks a few steps along the way that can be
    /// walked: an arrow straight at the hill points over a gap or through a wall from many places. From the healing spot the two are
    /// nearly the same, and who walks straight at it gets there as well.</summary>
    public sealed class HillWay
    {
        /// <summary>The arrow points at the place he reaches after so many metres of the way.</summary>
        public const double Ahead = 5;
        /// <summary>Walls come and go: the way is looked for again after this many ticks at the earliest, and only when the ground has changed.</summary>
        public const int LookAgain = 60;
        const double Stride = 0.25;

        World _world;
        int _version = -1, _tick;
        FlowField _field;
        readonly List<PointXZ> _ring = new List<PointXZ>();

        void Find(World w)
        {
            if (w == _world && w.Tick >= _tick && (w.GridVersion == _version || w.Tick - _tick < LookAgain)) return;
            if (w != _world) _ring.Clear();
            _world = w;
            _version = w.GridVersion;
            _tick = w.Tick;
            HillDef hill = w.Map.Hill;
            double r = w.Config.Hill.Radius;
            if (_ring.Count == 0)
                for (int z = (int)(hill.Z - r); z <= hill.Z + r; z++)
                    for (int x = (int)(hill.X - r); x <= hill.X + r; x++)
                    {
                        double dx = x + 0.5 - hill.X, dz = z + 0.5 - hill.Z;
                        if (dx * dx + dz * dz <= r * r) _ring.Add(new PointXZ(x + 0.5, z + 0.5));
                    }
            _field = FlowField.ComputeFlowField(w.Map, _ring, _field, w.GridVersion);
        }

        /// <summary>From (x, z): the place the arrow points at, and the metres to the edge of the hill along the way. Walled off, or in the air over a gap:
        /// straight at it. False: there is no hill.</summary>
        public bool Look(World w, double x, double z, out double ax, out double az, out double metres)
        {
            ax = az = metres = 0;
            if (w == null || w.Config.Hill.Radius <= 0) return false;
            Find(w);
            double here = Far(w, x, z);
            ax = x;
            az = z;
            if (double.IsPositiveInfinity(here) || !Walk(w, ref ax, ref az, Ahead))
            {
                ax = w.Map.Hill.X;
                az = w.Map.Hill.Z;
            }
            double sx = w.Map.Hill.X - x, sz = w.Map.Hill.Z - z, straight = Math.Max(0, Math.Sqrt(sx * sx + sz * sz) - w.Config.Hill.Radius);
            metres = double.IsPositiveInfinity(here) ? straight : here;
            return true;
        }

        double Far(World w, double x, double z)
        {
            int cx = (int)Math.Floor(x), cz = (int)Math.Floor(z);
            return cx < 0 || cz < 0 || cx >= w.Map.Width || cz >= w.Map.Height ? double.PositiveInfinity : _field.Dist[cz * w.Map.Width + cx];
        }

        /// <summary>Goes so many metres along the way, or less where the hill begins; false when there is no way from here.</summary>
        public bool Walk(World w, ref double x, ref double z, double metres)
        {
            bool moved = false;
            for (double gone = 0; gone < metres; gone += Stride)
            {
                double step = Math.Min(Stride, metres - gone);
                if (_field == null || !FlowField.SampleFlowDir(_field, w.Map, x, z, out double dx, out double dz)) break;
                x += dx * step;
                z += dz * step;
                moved = true;
            }
            return moved;
        }
    }

    /// <summary>Where he is, seen from the hill, and whether he is getting there. Match time; a frozen match waits.</summary>
    public sealed class HillLead
    {
        /// <summary>He goes nowhere near for so long, or stands still for so long: then he is shown the way again.</summary>
        public const double Patience = 10;
        /// <summary>So much nearer counts as on his way; so far from where he stood counts as having moved.</summary>
        public const double Nearer = 3, Moved = 2.5;

        World _world;
        double _last, _best, _bestAt, _stoodX, _stoodZ, _stoodAt;

        /// <summary>He has been on the hill in this match.</summary>
        public bool Been { get; private set; }
        /// <summary>He came no nearer for Patience seconds; true until he is there again.</summary>
        public bool Lost { get; private set; }
        /// <summary>He has stood on one spot, and not on the hill, for Patience seconds.</summary>
        public bool Still { get; private set; }

        /// <summary>The way on the ground: until he has been there once, and again when he is lost.</summary>
        public bool Shows => !Been || Lost;

        public void Tick(World w, int me, double metres)
        {
            double now = w.Match.Time;
            if (w != _world || now < _last) { _world = w; Been = false; Again(w, me, metres, now); }
            _last = now;
            if (!w.Actors[me].Alive) { Again(w, me, metres, now); return; }
            if (OnIt(w, me)) { Been = true; Again(w, me, metres, now); return; }
            if (metres < _best - Nearer) { _best = metres; _bestAt = now; }
            else if (now - _bestAt >= Patience) { Lost = true; _best = metres; _bestAt = now; }
            double dx = w.X[me] - _stoodX, dz = w.Z[me] - _stoodZ;
            if (dx * dx + dz * dz > Moved * Moved) { _stoodX = w.X[me]; _stoodZ = w.Z[me]; _stoodAt = now; }
            Still = now - _stoodAt >= Patience;
        }

        void Again(World w, int me, double metres, double now)
        {
            _best = metres;
            _bestAt = _stoodAt = now;
            _stoodX = w.X[me];
            _stoodZ = w.Z[me];
            Lost = Still = false;
        }

        /// <summary>He stands in the ring, where it counts.</summary>
        public static bool OnIt(World w, int me, double slack = 0)
        {
            double dx = w.X[me] - w.Map.Hill.X, dz = w.Z[me] - w.Map.Hill.Z, r = w.Config.Hill.Radius + slack;
            return w.Actors[me].Alive && dx * dx + dz * dz <= r * r;
        }

        /// <summary>He stands on the healing spot of his base, which is round and in the colour of his team, like a hill that is held.</summary>
        public static bool OnPad(World w, int me)
        {
            int t = (int)w.Actors[me].Team;
            if (w.Map.Pads == null || t >= w.Map.Pads.Length) return false;
            PadDef p = w.Map.Pads[t];
            double dx = w.X[me] - p.X, dz = w.Z[me] - p.Z, r = p.R + 0.6;
            return w.Actors[me].Alive && dx * dx + dz * dz <= r * r;
        }
    }
}
