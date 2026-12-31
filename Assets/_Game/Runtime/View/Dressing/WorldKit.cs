using System;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// The material "looks" of the world art (environment kit v3 and bases kit v1, 2026-11-12). Each look is one
    /// material asset under Resources/Toon/World (made by ProjectSetup.ApplyWorldMaterials) with its own constant-pixel
    /// outline width: 2 px structures, 2.5 px props, 4 px the ledge and rim fringe, none on ground, water or decals.
    /// </summary>
    public enum WorldLook
    {
        Ground, Structure, Fringe, Prop, Flat, Sky, Water, Foliage, Crystal, GlowDecal, ShadowDecal, Base, BaseFlat, Pool,
    }

    /// <summary>Which look each kit piece and FBX material slot takes, and the outline width of each look.</summary>
    public static class WorldKit
    {
        /// <summary>The three leaf tones: lit, middle, shade (kit README v3).</summary>
        public static readonly string[] LeafTones = { "#86BD4E", "#5E9A45", "#3F6E36" };

        /// <summary>Tone 1 (middle) or 2 (shade) over the lit leaf colour, in linear light: what the shader multiplies by.</summary>
        public static UnityEngine.Color LeafRatioLinear(int tone)
        {
            UnityEngine.ColorUtility.TryParseHtmlString(LeafTones[0], out UnityEngine.Color a);
            UnityEngine.ColorUtility.TryParseHtmlString(LeafTones[tone], out UnityEngine.Color b);
            a = a.linear;
            b = b.linear;
            return new UnityEngine.Color(b.r / a.r, b.g / a.g, b.b / a.b, 1f);
        }

        /// <summary>The value to store in the material's colour property so that the shader reads LeafRatioLinear.</summary>
        public static UnityEngine.Color LeafRatio(int tone) => LeafRatioLinear(tone).gamma;

        /// <summary>What was stored before the world finish (-worldOff leaves).</summary>
        public static UnityEngine.Color LeafRatioOld(int tone) => LeafRatioLinear(tone);

        public const string EnvDir = "Assets/_Game/Art/Environment/";
        public const string BasesDir = "Assets/_Game/Art/Bases/";
        public const string MaterialResourceDir = "Toon/World/";
        public const string MaterialAssetDir = "Assets/_Game/Resources/" + MaterialResourceDir;

        public static readonly WorldLook[] AllLooks = (WorldLook[])Enum.GetValues(typeof(WorldLook));

        public static string ResourcePath(WorldLook look) => MaterialResourceDir + "World" + look;
        public static string AssetPath(WorldLook look) => MaterialAssetDir + "World" + look + ".mat";

        public static bool IsEnvironment(string assetPath) =>
            assetPath.StartsWith(EnvDir, StringComparison.Ordinal) && assetPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);

        public static bool IsBases(string assetPath) =>
            assetPath.StartsWith(BasesDir, StringComparison.Ordinal) && assetPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);

        /// <summary>Constant screen width at 1080p of each look's inverted hull (0 = no hull).</summary>
        public static float OutlinePx(WorldLook look)
        {
            switch (look)
            {
                case WorldLook.Structure:
                case WorldLook.Base:
                    return 2f;
                case WorldLook.Prop:
                case WorldLook.Foliage:
                case WorldLook.Crystal:
                    return 2.5f;
                case WorldLook.Fringe:
                    return 4f;
                case WorldLook.Sky:
                    return 1f;
                default:
                    return 0f;
            }
        }

        /// <summary>True for looks whose materials swap the team channels (Crimson clones at run time).</summary>
        public static bool TeamSwapped(WorldLook look) =>
            look == WorldLook.Crystal || look == WorldLook.GlowDecal || look == WorldLook.Base || look == WorldLook.BaseFlat;

        /// <summary>True for looks that cast shadows.</summary>
        public static bool CastsShadows(WorldLook look) =>
            look == WorldLook.Structure || look == WorldLook.Prop || look == WorldLook.Foliage || look == WorldLook.Crystal ||
            look == WorldLook.Base || look == WorldLook.Fringe;

        /// <summary>
        /// The look of one environment piece's FBX material slot (kit README "Materials": CM_Toon, CM_Ground, CM_GlowDecal,
        /// CM_ShadowDecal, CM_Toon_Foliage, CM_Toon_Crystal). CM_Toon slots take the piece's outline class.
        /// </summary>
        public static WorldLook EnvLook(string piece, string slot)
        {
            string s = slot ?? "";
            if (s.StartsWith("CM_Ground", StringComparison.Ordinal)) return WorldLook.Ground;
            if (s.StartsWith("CM_GlowDecal", StringComparison.Ordinal)) return WorldLook.GlowDecal;
            if (s.StartsWith("CM_ShadowDecal", StringComparison.Ordinal)) return WorldLook.ShadowDecal;
            if (s.StartsWith("CM_Toon_Foliage", StringComparison.Ordinal)) return WorldLook.Foliage;
            if (s.StartsWith("CM_Toon_Crystal", StringComparison.Ordinal)) return WorldLook.Crystal;
            return EnvToonLook(piece);
        }

        /// <summary>The CM_Toon slot look of an environment piece (its outline class).</summary>
        public static WorldLook EnvToonLook(string piece)
        {
            piece = SceneryLod.BasePiece(piece) ?? ""; // a lighter level (env_bush_lod1) takes its piece's look
            if (piece.StartsWith("env_lip_", StringComparison.Ordinal)) return WorldLook.Fringe;
            if (piece.StartsWith("env_ledge_", StringComparison.Ordinal) || piece == "env_bridge_cell" || piece == "env_grass_tuft" ||
                piece == "env_flowers" || piece.StartsWith("env_cloud_", StringComparison.Ordinal) || piece == "env_ground_cell" ||
                piece == "env_ground_fill_tri" || IsV4GroundDecal(piece)) return WorldLook.Flat;
            if (WorldPolish2.IsFlat(piece)) return WorldLook.Flat;
            if (piece == "env_waterfall") return WorldLook.Water;
            if (piece.StartsWith("env_sky_rock_", StringComparison.Ordinal)) return WorldLook.Sky;
            if (piece == "env_pebbles" || piece == "env_stump" || piece == "env_bush" || IsV4SmallProp(piece)) return WorldLook.Prop;
            return WorldLook.Structure;
        }

        /// <summary>Environment v4 flat ground decals (painted patches, ruts, puddles): no hull, no shadow, like the ground.</summary>
        public static bool IsV4GroundDecal(string piece) =>
            piece == "env_ground_patch_light" || piece == "env_ground_patch_dark" || piece == "env_moss_patch" || piece == "env_dirt_patch" ||
            piece == "env_path_ruts" || piece == "env_puddle";

        /// <summary>Environment v4 small scatter (the Prop look: lined, never casts, QualityTable.PropShadows).</summary>
        public static bool IsV4SmallProp(string piece) =>
            piece == "env_grass_clump" || piece == "env_flower_clump_a" || piece == "env_flower_clump_b" || piece == "env_moss_rocks" ||
            piece == "env_mushrooms" || piece == "env_edge_stones" || piece == "env_ruin_rubble" || piece == "env_camp_sacks" ||
            piece == "env_campfire" || piece == "env_reeds" || piece == "env_bush_berry" || piece == "env_woodpile" ||
            piece == "env_float_chunk_s" || piece == "env_float_chunk_m";

        /// <summary>
        /// World reactions: how a piece moves in CMToonSwayOffset (UV5.w): 0 still, 1 grass and flowers, 2 bush, 3 tree,
        /// 4 banner, 5 bridge deck (sags under weight), 6 lantern (pendulum; no kit piece yet: art), 7 water (stripes and
        /// ripples, no vertex motion), 8 a banner whose model carries its own frame (only the cloth moves).
        /// </summary>
        public static byte SwayKind(string piece)
        {
            if (piece == null) return 0;
            piece = SceneryLod.BasePiece(piece);
            if (piece == "env_grass_tuft" || piece == "env_flowers" || piece == "env_grass_clump" || piece == "env_flower_clump_a" ||
                piece == "env_flower_clump_b" || piece == "env_reeds") return 1;
            if (WorldPolish2.Sways(piece)) return 1;
            if (piece == "env_bush" || piece == "env_bush_berry") return 2;
            if (piece == "env_banner_worship") return 4;
            if (piece == "env_bridge_span_damaged") return 5;   // same deck sag as the tile it replaces (SpanA/SpanB kept)
            if (piece == "env_lantern_post") return 0;          // a post stands still; only the hanging lantern swings
            if (piece.StartsWith("env_tree_", StringComparison.Ordinal)) return 3;
            if (piece == "env_banner") return 4;
            if (piece == "cm_banner") return WorldSwitches.On(WorldSwitch.Life) ? (byte)8 : (byte)0;   // world finish 7: its frame stands, its cloth moves
            if (piece == "env_bridge_span" || piece == "env_bridge_cell") return 5;
            if (piece.StartsWith("env_lantern", StringComparison.Ordinal)) return 6;
            if (piece == "env_waterfall") return 7;
            return 0;
        }

        /// <summary>The look of one bases-kit renderer: ground pools are flat decals (no hull), the rest 2 px structures.</summary>
        public static WorldLook BasesLook(string rendererName)
        {
            string n = rendererName ?? "";
            if (n.Contains("light_pool") || n.Contains("egg_pool")) return WorldLook.Pool; // translucent ground light (35%)
            return n.Contains("flagstones") ? WorldLook.BaseFlat : WorldLook.Base;
        }

        /// <summary>Bases kit authored team colours (Azure, sRGB hex; bases_art/pal.py TEAM_SETS) and the swap targets.</summary>
        public const string BaseAuthoredCloth = "#16C7D9", BaseAuthoredDark = "#0E8E9E", BaseAuthoredGlow = "#7FF0FA";
        public const string BaseCrimsonCloth = "#FF5A5F", BaseCrimsonDark = "#B83A44", BaseCrimsonGlow = "#FF7C7C";
        public const string BaseNeutralCloth = "#A3977D", BaseNeutralDark = "#7B705C", BaseNeutralGlow = "#C79245";
        /// <summary>Environment kit team channels: authored Azure, Crimson swap (env_art/palette.py TEAM_SWAP); the Crimson
        /// crystal glow decal is #FF7461 (kit README "Materials").</summary>
        public const string EnvAuthoredCloth = "#127EC0", EnvAuthoredGlow = "#4FE3F0", EnvAuthoredDark = "#1D6A8C";
        public const string EnvCrimsonCloth = "#FC725A", EnvCrimsonGlow = "#FF7461", EnvCrimsonDark = "#9B4132";
        public const string CrimsonGlowDecal = "#FF7461";
    }
}
