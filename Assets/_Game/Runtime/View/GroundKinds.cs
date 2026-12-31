using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;

namespace CriticalMass.Runtime.View
{
    /// <summary>What a place is made of, for what flies up from it.</summary>
    public enum GroundStuff : byte { Grass = 0, Earth = 1, Stone = 2, Wood = 3, Spoilt = 4, Nothing = 5 }

    /// <summary>
    /// What the ground at a place looks like, one answer per cell: the painted ground's own numbers (paving, bare earth), the
    /// bridges, fallen stone and the corruption. The effects ask it, so dust and pieces take the colour of what they come from.
    /// View only. The painted part is taken once, when the world is made; a question allocates nothing.
    /// </summary>
    public static class GroundKinds
    {
        /// <summary>A cell is paved this close to the middle of a path (u; CMWorldGround paves to 1.1 to 1.7), bare earth from this share.</summary>
        public const float PavedWithin = 1.2f, EarthFrom = 0.5f;

        /// <summary>The corruption island and the stain round the egg as SpoiltGround draws them now: xy middle (world x, z), z reach, w strength.</summary>
        public static Vector4 Island, Stain;
        static byte[] _painted;
        static int _w, _h;

        /// <summary>Keeps one answer per cell from the ground's field (WorldField: R path distance, B bare earth).</summary>
        public static void Remember(Color[] field, int cols, int rows)
        {
            int per = WorldField.TexelsPerUnit;
            _w = cols / per; _h = rows / per;
            _painted = new byte[_w * _h];
            for (int z = 0; z < _h; z++)
            for (int x = 0; x < _w; x++)
                _painted[z * _w + x] = (byte)Painted(field[(z * per + per / 2) * cols + x * per + per / 2]);
        }

        public static GroundStuff Painted(Color f) => f.b > EarthFrom ? GroundStuff.Earth : f.r < PavedWithin ? GroundStuff.Stone : GroundStuff.Grass;

        /// <summary>The stuff of a cell whose painted type was `was` and is `now`; painted is what the ground's paint shows there. Pure.</summary>
        public static GroundStuff Of(byte was, byte now, GroundStuff painted)
        {
            if (was == Cell.Bridge) return GroundStuff.Wood;                                   // a bridge square, dug or whole
            if (now == Cell.Bridge) return GroundStuff.Stone;                                  // void before: the fallen pillar's slabs
            switch (now)
            {
                case Cell.Wall:
                case Cell.LowWall:
                case Cell.BreakableIntact:
                case Cell.BreakableCracked:
                case Cell.BreakableDestroyed: return GroundStuff.Stone;
                case Cell.Water: return GroundStuff.Nothing;
                case Cell.Void: return TerrainEdits.Land(was) ? GroundStuff.Earth : GroundStuff.Nothing;   // a pit's walls are earth
            }
            return TerrainEdits.Land(was) ? painted : GroundStuff.Earth;                       // a placed block is earth
        }

        /// <summary>What sim point (x, z) is made of now.</summary>
        public static GroundStuff At(MapDef map, double x, double z)
        {
            if (map == null || map.Cells == null) return GroundStuff.Nothing;
            int cx = (int)System.Math.Floor(x), cz = (int)System.Math.Floor(z);
            if (cx < 0 || cz < 0 || cx >= map.Width || cz >= map.Height) return GroundStuff.Nothing;
            int i = cz * map.Width + cx;
            GroundStuff painted = _painted != null && _w == map.Width && _h == map.Height ? (GroundStuff)_painted[i] : GroundStuff.Grass;
            GroundStuff s = Of(TerrainEdits.Pristine(map, i), map.Cells[i], painted);
            return (s == GroundStuff.Grass || s == GroundStuff.Stone || s == GroundStuff.Earth) && Spoilt((float)x, (float)-z) ? GroundStuff.Spoilt : s;
        }

        static bool Spoilt(float wx, float wz) => Within(Island, wx, wz, 1f) || Within(Stain, wx, wz, 0.95f);

        /// <summary>Inside a corruption circle (xy middle, z reach, w strength) where it is strong enough to see.</summary>
        public static bool Within(Vector4 c, float wx, float wz, float share)
        {
            float dx = wx - c.x, dz = wz - c.y, r = c.z * share;
            return c.w > 0.4f && dx * dx + dz * dz < r * r;
        }
    }
}
