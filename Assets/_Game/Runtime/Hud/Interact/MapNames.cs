using UnityEngine;

namespace CriticalMass.Runtime.Hud.Interact
{
    /// <summary>Where a mark's name goes on the full map so that it lies on nothing. Pure.</summary>
    public static class MapNames
    {
        public const float Air = 3f;

        /// <summary>
        /// Tries the name's own place, then over, right of, left of and under the mark. mark: the mark's middle; own: the middle of
        /// the name from there; half: half the mark; view: half the picture. Returns the place taken, or -1 when all are full
        /// (at is then the name's own place).
        /// </summary>
        public static int Pick(Vector2 mark, Vector2 own, Vector2 size, Vector2 half, Rect[] laid, int n, Vector2 view, out Rect at)
        {
            float up = half.y + size.y * 0.5f + Air, side = half.x + size.x * 0.5f + Air;
            for (int k = 0; k < 5; k++)
            {
                Vector2 c = mark + (k == 0 ? own : k == 1 ? new Vector2(0f, up) : k == 2 ? new Vector2(side, 0f) : k == 3 ? new Vector2(-side, 0f) : new Vector2(0f, -up));
                at = new Rect(c - size * 0.5f, size);
                if (Mathf.Abs(c.x) + size.x * 0.5f > view.x || Mathf.Abs(c.y) + size.y * 0.5f > view.y) continue;
                bool free = true;
                for (int i = 0; i < n && free; i++) free = !laid[i].Overlaps(at);
                if (free) return k;
            }
            at = new Rect(mark + own - size * 0.5f, size);
            return -1;
        }

        /// <summary>Candidates tried after the name's own place: over, under, right, left, then the four corners, then the same
        /// eight a line further out. x, y: the side of the mark (-1, 0, 1); the last: how many extra lines out.</summary>
        static readonly Vector3[] Around =
        {
            new Vector3(0f, 1f, 0f), new Vector3(0f, -1f, 0f), new Vector3(1f, 0f, 0f), new Vector3(-1f, 0f, 0f),
            new Vector3(1f, 1f, 0f), new Vector3(-1f, 1f, 0f), new Vector3(1f, -1f, 0f), new Vector3(-1f, -1f, 0f),
            new Vector3(0f, 1f, 1f), new Vector3(0f, -1f, 1f), new Vector3(1f, 0f, 1f), new Vector3(-1f, 0f, 1f),
            new Vector3(1f, 1f, 1f), new Vector3(-1f, 1f, 1f), new Vector3(1f, -1f, 1f), new Vector3(-1f, -1f, 1f),
        };

        /// <summary>Places tried in all, the name's own place included.</summary>
        public static int Spots => Around.Length + 1;

        /// <summary>
        /// a1-screens-3: where a name goes. own: the middle of the name at its built place; size: its words; mark: everything its
        /// mark draws (the name must not cover it); blocked[0..n): marks and names already laid; bounds: where names may lie. Tries
        /// the own place, then the sixteen around the mark, and returns the first that touches nothing and stays inside, or -1
        /// (at is then the own place). Same answer for the same input, always. All in one set of units, y up.
        /// </summary>
        public static int Place(Vector2 own, Vector2 size, Rect mark, Rect[] blocked, int n, Rect bounds, out Rect at)
        {
            for (int k = 0; k < Spots; k++)
            {
                Vector2 c;
                if (k == 0) c = own;
                else
                {
                    Vector3 d = Around[k - 1];
                    float extra = d.z * (size.y + Air);
                    float x = d.x > 0f ? mark.xMax + Air + size.x * 0.5f + (d.y == 0f ? extra : 0f) : d.x < 0f ? mark.xMin - Air - size.x * 0.5f - (d.y == 0f ? extra : 0f) : mark.center.x;
                    float y = d.y > 0f ? mark.yMax + Air + size.y * 0.5f + extra : d.y < 0f ? mark.yMin - Air - size.y * 0.5f - extra : mark.center.y;
                    c = new Vector2(x, y);
                }
                at = new Rect(c - size * 0.5f, size);
                if (!Inside(at, bounds) || at.Overlaps(mark)) continue;   // a mark always wins, its own too
                bool free = true;
                for (int i = 0; i < n && free; i++) free = !blocked[i].Overlaps(at);
                if (free) return k;
            }
            at = new Rect(own - size * 0.5f, size);
            return -1;
        }

        static bool Inside(Rect r, Rect b) => r.xMin >= b.xMin && r.xMax <= b.xMax && r.yMin >= b.yMin && r.yMax <= b.yMax;
    }
}
