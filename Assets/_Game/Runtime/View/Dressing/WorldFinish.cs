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

        // ------------------------------------------------------------------------------------------- step 3: the grain
        public const string GrainTile = "grain";
        /// <summary>The island's rock sides: big plain faces, so they take the most.</summary>
        public const float CliffGrain = 0.85f;
        /// <summary>The cut rock of dug and placed blocks.</summary>
        public const float BlockGrain = 0.34f;

        /// <summary>
        /// The grain sheet, null when it is missing. A software renderer reads it without the sideways sharpness (anisotropic): the
        /// sheet is read from the side a face looks to most, so where that side changes the place on the sheet jumps, by the world
        /// position over the tile. A graphics chip goes by the steps CMGrain hands it. Mesa's llvmpipe works the steps out again from
        /// the places, then adds up every texel in between, and it does so for fighters too, whose amount is 0. Measured with Mesa
        /// 23.2.1: a ball 64 pixels wide took 0.16 s 50 u from the middle of the world and 10.7 s 4000 u from it; without, 0.04 s.
        /// The picture runs on GitHub stood still on it. Players without a graphics chip play on Very Low, where it is off anyway.
        /// </summary>
        public static Texture2D GrainSheet()
        {
            Texture2D sheet = Tile(GrainTile);
            if (sheet != null && sheet.anisoLevel != 0 && Game.FramePolicy.IsSoftwareRenderer(SystemInfo.graphicsDeviceName)) sheet.anisoLevel = 0;
            return sheet;
        }

        static readonly int GrainTexId = Shader.PropertyToID("_CMGrainTex"), GrainAmountId = Shader.PropertyToID("_GrainAmount"), HillFloorId = Shader.PropertyToID("_CMHillFloor");
        /// <summary>The hill's stone floor: Unity x, z, reach squared, and the share of the grain its flat faces keep.</summary>
        public static Vector4 HillFloor => new Vector4((float)WorldField.HillX, -(float)WorldField.HillZ, (float)(WorldField.RingEdge * WorldField.RingEdge), 0.33f);

        /// <summary>How strongly each look takes the grain (0: not at all: leaves, water, crystals, decals, the ground).</summary>
        public static float GrainOf(WorldLook look)
        {
            switch (look)
            {
                case WorldLook.Structure:
                case WorldLook.Base: return 0.34f;
                case WorldLook.Sky: return 0.4f;
                case WorldLook.Prop: return 0.26f;
                case WorldLook.BaseFlat: return 0.2f;
                case WorldLook.Flat: return 0.16f;
                case WorldLook.Fringe: return 0.1f;
                default: return 0f;
            }
        }

        static readonly int FinishId = Shader.PropertyToID("_Finish");

        /// <summary>World finish 6: what a scenery look takes besides grain (CMFinish.hlsl): x worn edges, y cliff, z 1 water 2 clouds,
        /// w lines in its own colour. Crystals keep the full navy line: they are part of the game, not of the scenery.</summary>
        public static Vector4 FinishOf(WorldLook look)
        {
            var f = Vector4.zero;
            bool stone = look == WorldLook.Structure || look == WorldLook.Base || look == WorldLook.Prop;
            if (stone && WorldSwitches.On(WorldSwitch.Edges)) f.x = 1f;
            if (look == WorldLook.Water && WorldSwitches.On(WorldSwitch.Water) && Tile(GrainTile) != null) f.z = 1f;
            if (look == WorldLook.Flat && WorldSwitches.On(WorldSwitch.Clouds)) f.z = 2f;
            if ((stone || look == WorldLook.Foliage || look == WorldLook.Fringe || look == WorldLook.Sky) && WorldSwitches.On(WorldSwitch.Lines)) f.w = 1f;
            return f;
        }

        /// <summary>The island's sides and the blocks: cliff paint (sides only) and the softer line.</summary>
        public static Vector4 RockFinish(bool cliff) =>
            new Vector4(0f, cliff && WorldSwitches.On(WorldSwitch.Cliff) && Tile(GrainTile) != null ? 1f : 0f, 0f, WorldSwitches.On(WorldSwitch.Lines) ? 1f : 0f);

        /// <summary>Sets _Finish on a material of our own. False: nothing to do for it.</summary>
        public static bool AddFinish(Material m, Vector4 f)
        {
            if (m == null || !m.HasProperty(FinishId)) return false;
            if (f.y > 0f || f.z == 1f) Shader.SetGlobalTexture(GrainTexId, GrainSheet());   // these read the sheet too, grain on or off
            m.SetVector(FinishId, f);
            return f != Vector4.zero;
        }

        static readonly int LifeId = Shader.PropertyToID("_CMLife");

        /// <summary>World finish 7: the extra motion on or off (all of it in the shader; reduced motion still scales it).</summary>
        public static void ApplyLife() => Shader.SetGlobalFloat(LifeId, WorldSwitches.On(WorldSwitch.Life) ? 1f : 0f);

        /// <summary>Gives a material of our own (never an asset) its grain. False: switched off, no sheet, or not a CM/Toon one.</summary>
        public static bool AddGrain(Material m, float amount)
        {
            if (m == null || !m.HasProperty(GrainAmountId)) return false;
            Texture2D sheet = amount > 0f && WorldSwitches.On(WorldSwitch.Grain) ? GrainSheet() : null;
            if (sheet != null)
            {
                Shader.SetGlobalTexture(GrainTexId, sheet);
                Shader.SetGlobalVector(HillFloorId, HillFloor);
            }
            m.SetFloat(GrainAmountId, sheet != null ? amount : 0f);
            return sheet != null;
        }
    }
}
