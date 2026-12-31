using UnityEngine;

namespace CriticalMass.Runtime.Menus
{
    /// <summary>
    /// Where a controller goes next on a board of buttons (pure; tests). Rects are y up. Up and down go to the nearest line of
    /// buttons and keep to the column they started in; left and right stay on their own line. No button there: it stays.
    /// </summary>
    public static class BoardSteer
    {
        /// <summary>Buttons whose edges are this close to the nearest one count as the same line.</summary>
        public const float SameLine = 24f;
        const float Touch = 6f;

        public static int Next(Rect[] at, bool[] usable, int n, int from, int dx, int dy, ref float column)
        {
            if (from < 0 || from >= n || (dx == 0 && dy == 0)) return from;
            Rect f = at[from];
            bool upDown = dy != 0;
            if (!upDown) column = float.NaN;
            else if (float.IsNaN(column)) column = f.center.x;
            float near = float.MaxValue;
            for (int i = 0; i < n; i++)
                if (i != from && usable[i]) { float d = Ahead(f, at[i], dx, dy); if (d >= 0f && d < near) near = d; }
            if (near == float.MaxValue) return from;
            int best = from;
            float bestSide = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (i == from || !usable[i]) continue;
                float d = Ahead(f, at[i], dx, dy);
                if (d < 0f || d > near + SameLine) continue;
                float side = upDown ? Mathf.Max(0f, Mathf.Max(at[i].xMin - column, column - at[i].xMax)) * 10f + Mathf.Abs(at[i].center.x - column) * 0.1f
                    : d * 10f + Mathf.Abs(at[i].center.y - f.center.y);
                if (side >= bestSide) continue;
                bestSide = side;
                best = i;
            }
            return best;
        }

        /// <summary>How far r is in front of f in that direction, or -1 when it is not (sideways it must share the line).</summary>
        static float Ahead(Rect f, Rect r, int dx, int dy)
        {
            if (dy == 0 && (r.yMax <= f.yMin + Touch || r.yMin >= f.yMax - Touch)) return -1f;
            float d = dy > 0 ? r.yMin - f.yMax : dy < 0 ? f.yMin - r.yMax : dx > 0 ? r.xMin - f.xMax : f.xMin - r.xMax;
            return d >= -Touch ? Mathf.Max(0f, d) : -1f;
        }

        /// <summary>The usable button whose middle is nearest to that of from (its own button went to rest).</summary>
        public static int Nearest(Rect[] at, bool[] usable, int n, int from)
        {
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (!usable[i]) continue;
                float d = from >= 0 && from < n ? (at[i].center - at[from].center).sqrMagnitude : i;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }
    }
}
