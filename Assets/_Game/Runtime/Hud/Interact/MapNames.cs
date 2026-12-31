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
    }
}
