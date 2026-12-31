using UnityEngine;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// World finish (demo/world-look): the paint tiles of the ground, made by tools/art/world_finish/paint.py, loaded once and
    /// handed to the materials. A missing tile or a switch turned off leaves the look as it was. View only.
    /// </summary>
    public static class WorldFinish
    {
        public const string Dir = "World/Finish/";
        public const string PaintedKeyword = "_PAINTED";

        /// <summary>Shader property and tile of the painted ground.</summary>
        public static readonly (string prop, string tile)[] GroundTiles =
        {
            ("_GrassTex", "ground_grass"), ("_StoneTex", "ground_stone"), ("_StoneIdTex", "ground_stone_id"), ("_DirtTex", "ground_dirt"),
        };

        public static Texture2D Tile(string name) => Resources.Load<Texture2D>(Dir + name);

        /// <summary>The ground is painted on this run: the switch is on and every tile is there. Main thread (Resources).</summary>
        public static bool GroundPainted
        {
            get
            {
                if (!WorldSwitches.On(WorldSwitch.Ground)) return false;
                foreach (var (_, tile) in GroundTiles) if (Tile(tile) == null) return false;
                return true;
            }
        }

        /// <summary>Turns a ground material into the painted one (false: left as it is).</summary>
        public static bool BindGround(Material m)
        {
            if (m == null || !GroundPainted) return false;
            foreach (var (prop, tile) in GroundTiles) m.SetTexture(prop, Tile(tile));
            m.EnableKeyword(PaintedKeyword);
            return true;
        }
    }
}
