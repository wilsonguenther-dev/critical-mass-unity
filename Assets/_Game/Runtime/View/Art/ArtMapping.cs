using System;
using System.Collections.Generic;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;

namespace CriticalMass.Runtime.View.Art
{
    /// <summary>What a model is, for import settings, materials and the views.</summary>
    public enum ArtKind { Character, Kaiju, Prop }

    /// <summary>Kaiju v4 face expressions (one decal atlas each, ArtMapping.KaijuExpressionTextures; order is the index).</summary>
    public enum KaijuExpression { Neutral, Happy, Angry, Berserk, Hurt, Sleepy, Blink }

    /// <summary>
    /// One team-channel swatch (sRGB hex): the colours CM/Toon's vertex-colour mode swaps to (code 8 cloth, codes 5 and 6
    /// glow, code 4 dark), or, as a model's Authored swatch, the colours the Blender art baked into those channels.
    /// </summary>
    public readonly struct TeamSwatch
    {
        public readonly string Cloth, Glow, Dark;
        public TeamSwatch(string cloth, string glow, string dark) { Cloth = cloth; Glow = glow; Dark = dark; }
    }

    /// <summary>One imported Blender model: where it lives, how it imports, what it must contain, its team colours.</summary>
    public sealed class ModelSpec
    {
        public string Key;
        /// <summary>
        /// feat/light-weapons-2: the class's light weapon is modelled into this character mesh already (the Builder's mallet
        /// rigid on handslot.r, the Healer's lantern in her left hand: art/fighter-lods d536d30 folded them into every LOD).
        /// False (every new model unless it says so): Anim.WeaponProps attaches the prop to the hand slot at run time.
        /// </summary>
        public bool HeldWeaponInMesh;
        /// <summary>Project path of the FBX (Assets/_Game/Art/**).</summary>
        public string AssetPath;
        public ArtKind Kind;
        /// <summary>Generic rig with an avatar; false imports a static mesh with no rig and no clips.</summary>
        public bool Rigged;
        /// <summary>Bones (transforms under the rig root) the FBX must carry; 0 for static meshes.</summary>
        public int Bones;
        /// <summary>Clips the model's own FBX must carry (after the importer's renaming).</summary>
        public string[] OwnClips = new string[0];
        /// <summary>FBX whose clips drive this model (same rig, bound by path), or null for its own clips.</summary>
        public string ClipSource;
        /// <summary>Renderer object names (FBX model nodes) the import must produce, all on the one CM/Toon art material; the first is the body measured for Height.</summary>
        public string[] Meshes = new string[0];
        /// <summary>Mask codes (eighths of vertex alpha) the art must carry at least once.</summary>
        public int[] MaskCodes = new int[0];
        /// <summary>
        /// b15 Kaiju parts: swap-in part sets in the one FBX on the one rig. A renderer whose name holds "_" + variant + "_"
        /// (Kaiju_Grove_LOD0) belongs to that variant; every other renderer is the default set (ELDER: Kaiju_LOD0). ModelView
        /// draws only the active set (ModelView.SetVariant). Null: one set, everything draws as before.
        /// </summary>
        public string[] Variants;
        public float OutlinePx;
        /// <summary>b13 r3 integrator: metres a prop is authored sunk below its ground pivot (a rock outcrop set into the ground); 0 = feet on the ground.</summary>
        public float GroundSink;
        public float Rim;
        /// <summary>Team channel colours as authored in the FBX (the Azure values; the Kaiju's stage default glow).</summary>
        public TeamSwatch Authored;
        /// <summary>The Crimson swap values (characters and props; the Kaiju uses KaijuGlow).</summary>
        public TeamSwatch Crimson;
        /// <summary>Body height in metres (bind-pose mesh bounds of Meshes[0]) the art reports, with tolerance HeightTolerance.</summary>
        public float Height;
        public const float HeightTolerance = 0.12f;
        /// <summary>Leg length of this model's own joints over the KayKit skeleton's (hip to ankle): the locomotion stride
        /// scales by it so the planted foot holds. 1 for every model on the plain KayKit joints.</summary>
        /// <summary>The face is painted in the vertex colour (HY exports): no decal texture, every vertex lined.</summary>
        public bool VertexColourFace;
        public float StrideScale = 1f;
        /// <summary>The bone the class's weapon hangs on when that is not the right hand's slot (the new Healer's lantern swings on two
        /// bones of its own from her left fist), or null. Everything that follows the weapon asks Anim.WeaponProps.Hand.</summary>
        public string WeaponBone;
        /// <summary>Resources path of the model's base colour picture (with the team mask in its alpha), or null: the colour is
        /// in the vertices. A vertex of mask code 2 on such a model glows by itself in the picture's own colours.</summary>
        public string BaseMap;
        /// <summary>The grown kaiju's other two pictures, or null: its light (stone and hide marked in the alpha; the crystals are marked
        /// in BaseMap's alpha) and where corruption spreads. A model that has them wears a KaijuLook.</summary>
        public string GlowMap, CorruptMap;
        /// <summary>The blend shape of a worried face, driven by corruption, or null. A file without it just keeps its face.</summary>
        public string WorriedShape;
        /// <summary>Seconds into Slam when the fist is on the ground, and into Roar when the mouth is open; below 0: the game measures the
        /// one and knows the other.</summary>
        public double SlamLandsAt = -1, RoarMouthAt = -1;
        /// <summary>The KO clip is the whole fall, down to lying flat: the game adds no tipping of its own (KaijuDownPose).</summary>
        public bool FallsByItself;
        /// <summary>The model's moving face (its _Near and _Face meshes), or null: its face is painted and still.</summary>
        public LiveFaceSpec LiveFace;
        /// <summary>How much of the team tint from above (ArtMaterials.TeamTopTint) this model takes: 1 all of it, 0 none.
        /// Lower for a painted model whose shirt already shows the team.</summary>
        public float TeamTopShare = 1f;
        /// <summary>True: the walk and run speeds come from this file's own rows in Anim.ClassStrides (clips that were not made
        /// from the shared set, so StrideScale cannot describe them).</summary>
        public bool MeasuredStride;
        /// <summary>Painted face decal (PNG next to the FBX, UV0 of Meshes[0]), or null.</summary>
        public string FaceTexture;
        /// <summary>-1: the decal is mixed over the main material (every face that shows no face maps to a transparent
        /// texel; Warrior, Kaiju). 0 or more: the decal is its own material slot (submesh) of Meshes[0], drawn by a face
        /// material with no hull (Miner: CM_FaceDecal is slot 1).</summary>
        public int FaceSlot = -1;
        /// <summary>
        /// Yaw in degrees that turns this model's art so its face is on the root's +Z, the side the view turns toward the
        /// sim facing (ModelView.SetFacing). 0 when the art already faces +Z. Measured per model by ModelFacingTests (face
        /// decal and toes), never assumed per family. Measured 2026-11-12 (idle pose): Warrior face 179 / toes 176, Miner face
        /// 179 / toes 176, Farmer toes 176 (no face decal), Kaiju_Hatchling face 178, Kaiju_Adult face 178: each art file
        /// faces the root's -Z, so each carries 180.
        /// Art landing (2026-11-12): every fighter FBX now comes from the LOD build (art/fighter-lods d536d30), which re-exports
        /// with the class recipe unchanged (cm_art/export.py: authored facing Blender -Y, axis_forward -Z, axis_up Y,
        /// FBX_SCALE_ALL, bake_space_transform True), and the Kaiju with build_kaiju.py export() (same axes, but
        /// bake_space_transform False; with bakeAxisConversion on it should land the same way, the one thing to check in a
        /// facing capture). Demolitions, Builder and Healer use that same recipe, so they arrive facing the root's -Z like
        /// the Warrior and carry 180 too.
        /// </summary>
        public float ArtYawDeg;
        /// <summary>Sidecar of unlined vertices (tools/art/outline_weights.py from the .blend's outline_w group), or null.</summary>
        public string OutlineWeights;
        /// <summary>
        /// Face expression atlases indexed by <see cref="KaijuExpression"/> (Kaiju v4: same UV layout as FaceTexture, which
        /// is entry 0), or null. The view swaps the material's face texture per state (ArtMaterials.ForGlow).
        /// </summary>
        public string[] Expressions;
        /// <summary>True when the importer bakes UV4.x outline weights (0 on the face) and the material reads them.</summary>
        public bool BakesOutlineWeights => OutlineWeights != null || (FaceTexture != null && FaceSlot < 0);
    }

    /// <summary>
    /// THE mapping table from sim entities to Blender models (art import, 2026-11-12). Every sim-to-model choice the views
    /// make is a lookup here: class to character model (null = the grey-box capsule), Kaiju state to stage model, resource
    /// node to prop, barricade to the Miner barricade. Swatches are the art branches' palettes (warrior cm_art/palette.py,
    /// miner miner_art/mpal.py, props props_art/core.py, kaiju kaiju_palette.py), copied as data with their source.
    /// Re-importing a newer art file needs no change here as long as its file name and contract stay the same.
    /// </summary>
    public static class ArtMapping
    {
        public const string Warrior = "Warrior";
        /// <summary>
        /// Batch 12 AB textured Warrior pilot: the Warrior rebuilt from the generator's original 4K download with UVs and a
        /// 1024 base colour (team mask in its alpha), on the Warrior's own 41-bone rig and clips. Selected by
        /// <c>-warriorTex 1</c>; the old Warrior stays the default until the owner sees the side by side.
        /// </summary>
        public const string WarriorTex = "WarriorTex";
        public const string WarriorTexFlag = "-warriorTex";
        /// <summary>Resources path of the pilot's base map (Art/Characters/WarriorTex/Resources/WarriorTex/WarriorTex_Base.png).</summary>
        public const string WarriorTexBaseMap = "WarriorTex/WarriorTex_Base";
        static int _warriorTex = -1;

        /// <summary>True when the command line says <c>-warriorTex 1</c> (read once).</summary>
        public static bool WarriorTexOn
        {
            get
            {
                if (_warriorTex < 0) _warriorTex = WarriorTexArg(Environment.GetCommandLineArgs()) ? 1 : 0;
                return _warriorTex == 1;
            }
        }

        /// <summary><c>-warriorTex 1</c> anywhere in the arguments (pure; tests). Anything else, or no flag: the old Warrior.</summary>
        public static bool WarriorTexArg(string[] args)
        {
            if (args == null) return false;
            int i = Array.IndexOf(args, WarriorTexFlag);
            return i >= 0 && i + 1 < args.Length && args[i + 1].Trim() == "1";
        }

        /// <summary>Tests only: force the pilot on or off (null reads the command line again).</summary>
        public static void SetWarriorTexForTests(bool? on) => _warriorTex = on == null ? -1 : on.Value ? 1 : 0;
        /// <summary>
        /// Batch 12 textured Builder pilot (art/builder-tex-1): the Builder rebuilt from the generator's textured download
        /// (290k triangles, 2048 base colour) by _source~/builder_tex/build_char_tex.py: collapse-decimated LODs that keep the
        /// arm, glove and leg shells off the torso, a 1024 base colour baked from the original texture (team mask in its
        /// alpha), weights limited per limb, the back pack rigid on the chest, on the Builder's 41-bone rig and
        /// Builder_Clips. Selected by <c>-builderTex 1</c>; the old Builder stays the default until the owner sees it in game.
        /// </summary>
        public const string BuilderTex = "BuilderTex";
        public const string BuilderTexFlag = "-builderTex";
        /// <summary>Resources path of the pilot's base map (Art/Characters/BuilderTex/Resources/BuilderTex/BuilderTex_Base.png).</summary>
        public const string BuilderTexBaseMap = "BuilderTex/BuilderTex_Base";
        static int _builderTex = -1;

        /// <summary>True when the command line says <c>-builderTex 1</c> (read once).</summary>
        public static bool BuilderTexOn
        {
            get
            {
                if (_builderTex < 0) _builderTex = BuilderTexArg(Environment.GetCommandLineArgs()) ? 1 : 0;
                return _builderTex == 1;
            }
        }

        /// <summary><c>-builderTex 1</c> anywhere in the arguments (pure; tests). Anything else, or no flag: the old Builder.</summary>
        public static bool BuilderTexArg(string[] args)
        {
            if (args == null) return false;
            int i = Array.IndexOf(args, BuilderTexFlag);
            return i >= 0 && i + 1 < args.Length && args[i + 1].Trim() == "1";
        }

        /// <summary>Tests only: force the pilot on or off (null reads the command line again).</summary>
        public static void SetBuilderTexForTests(bool? on) => _builderTex = on == null ? -1 : on.Value ? 1 : 0;
        public const string Miner = "Miner";
        public const string Farmer = "Farmer";
        public const string Demolitions = "Demolitions";
        public const string Builder = "Builder";
        public const string Healer = "Healer";
        /// <summary>Class props (authored static meshes; one child mesh per state).</summary>
        public const string DemolitionsProps = "DemolitionsProps", HealerProps = "HealerProps", BuilderLadder = "BuilderLadder",
            BuilderRopeBridge = "BuilderRopeBridge", BuilderBuildGlow = "BuilderBuildGlow";
        public const string MineBuried = "Demolitions_Mine_Buried", MineArmed = "Demolitions_Mine_Armed",
            MineOwnerRing = "Demolitions_Mine_Armed_OwnerRing", MineTriggered = "Demolitions_Mine_Triggered",
            TntFlight = "Demolitions_TNT_Flight", CraterRim = "Demolitions_CraterRim", Explosion = "Demolitions_Explosion";
        public const string BuilderBlocks = "BuilderBlocks";
        public const string LadderCarried = "BuilderLadder_Carried", LadderPlaced = "BuilderLadder_Placed", LadderDamaged = "BuilderLadder_Damaged";
        public const string RopeBridgeCarried = "BuilderRopeBridge_Carried", RopeBridgePlaced = "BuilderRopeBridge_Placed",
            RopeBridgeDamaged = "BuilderRopeBridge_Damaged";
        public const string HealerGauntlet = "Healer_BloomGauntlet_Prop", HealerLantern = "Healer_Lantern_Prop";
        public const string KaykitClips = "KayKit_Clips";
        public const string MinerBarricade = "MinerBarricade";
        /// <summary>
        /// The new Miner (Art/_source~/new_models/build_fighter.py): one painted 1024 picture, his own rig with extra bones for the
        /// beard, helmet, pack, shoulder pad and belt bags, a moving face for close by, his own idle, look about, run, chop, hit and carry, and the old
        /// Miner's other clips moved onto his skeleton.
        /// </summary>
        public const string MinerNew = "MinerNew";

        /// <summary>THE SWITCH for the new Miner. true: he plays in sandbox matches. false: the old Miner is back everywhere.</summary>
        public const bool NewMinerInSandbox = true;

        static bool _sandboxOnScreen;
        static bool? _newMinerForTests;

        /// <summary>
        /// The new Warrior, made the same way (cleaver and shield, scarf, topknot and belt cloth on bones of their own): his own idle,
        /// look about, run, sweep, hit and carry, the old Warrior's other clips moved onto his skeleton, the shield held in front to block.
        /// </summary>
        public const string WarriorNew = "WarriorNew";

        /// <summary>THE SWITCH for the new Warrior, the same as the Miner's.</summary>
        public const bool NewWarriorInSandbox = true;

        static bool? _newWarriorForTests;

        /// <summary>Tests and captures only: force the new Warrior on or off (null = the switch decides).</summary>
        public static void SetNewWarriorForTests(bool? on) => _newWarriorForTests = on;

        /// <summary>The new Warrior or the old one, from the switch and the kind of match (pure).</summary>
        public static string WarriorModel(bool newWarrior, bool sandbox) => newWarrior && sandbox ? WarriorNew : Warrior;

        /// <summary>ActorViews says here whether the match on screen is a sandbox match, and clears it when the match goes.</summary>
        public static void SetSandboxOnScreen(bool on) => _sandboxOnScreen = on;

        /// <summary>Tests and captures only: force the new Miner on or off (null = the switch decides).</summary>
        public static void SetNewMinerForTests(bool? on) => _newMinerForTests = on;

        /// <summary>The new Miner or the old one, from the switch and the kind of match (pure).</summary>
        public static string MinerModel(bool newMiner, bool sandbox) => newMiner && sandbox ? MinerNew : Miner;

        /// <summary>
        /// The new Farmer (seed staff; hair, tank, sprout and belt bags on bones of their own) and the new Demolitions Expert (pry bar;
        /// pigtails, cap flaps, keg, fuse and bags), made the same way. Everything teal on them is the team's; the lime of the Farmer's tank
        /// and seeds and the green of the keg are the same in both teams. The art kit calls the second one the Demolitionist.
        /// </summary>
        public const string FarmerNew = "FarmerNew", DemolitionsNew = "DemolitionsNew";

        /// <summary>THE SWITCHES for these two, the same as the Miner's. false: the old body is back everywhere.</summary>
        public const bool NewFarmerInSandbox = true, NewDemolitionsInSandbox = true;

        static bool? _newFarmerForTests, _newDemolitionsForTests;

        /// <summary>Tests and captures only: force the new body on or off (null = the switch decides).</summary>
        public static void SetNewFarmerForTests(bool? on) => _newFarmerForTests = on;
        /// <summary>Tests and captures only: force the new body on or off (null = the switch decides).</summary>
        public static void SetNewDemolitionsForTests(bool? on) => _newDemolitionsForTests = on;

        /// <summary>The new Farmer or the old one, from the switch and the kind of match (pure).</summary>
        public static string FarmerModel(bool newFarmer, bool sandbox) => newFarmer && sandbox ? FarmerNew : Farmer;
        /// <summary>The new Demolitions Expert or the old one, from the switch and the kind of match (pure).</summary>
        public static string DemolitionsModel(bool newDemolitions, bool sandbox) => newDemolitions && sandbox ? DemolitionsNew : Demolitions;

        /// <summary>
        /// The new Builder (stone mallet; long apron, moustache, bags and the ladder on his back on bones of their own), made the same way.
        /// Everything teal on him is the team's; the lime stone in the mallet and the navy shirt are the same in both teams.
        /// </summary>
        public const string BuilderNew = "BuilderNew";

        /// <summary>THE SWITCH for him, the same as the Miner's. false: the old Builder is back everywhere.</summary>
        public const bool NewBuilderInSandbox = true;

        static bool? _newBuilderForTests;

        /// <summary>Tests and captures only: force the new Builder on or off (null = the switch decides).</summary>
        public static void SetNewBuilderForTests(bool? on) => _newBuilderForTests = on;

        /// <summary>The new Builder or the old one, from the switch and the kind of match (pure).</summary>
        public static string BuilderModel(bool newBuilder, bool sandbox) => newBuilder && sandbox ? BuilderNew : Builder;

        /// <summary>
        /// The new Healer (lantern in her left hand on a chain of its own; braid, ribbons, tabard, skirt and bags on bones of their own), made
        /// the same way. Scarf and ribbons are the team's; her skin and eyes, the lantern's cream light and the lime gems are the same in both teams.
        /// </summary>
        public const string HealerNew = "HealerNew";

        /// <summary>THE SWITCH for her, the same as the Miner's. false: the old Healer is back everywhere.</summary>
        public const bool NewHealerInSandbox = true;

        static bool? _newHealerForTests;

        /// <summary>Tests and captures only: force the new Healer on or off (null = the switch decides).</summary>
        public static void SetNewHealerForTests(bool? on) => _newHealerForTests = on;

        /// <summary>The new Healer or the old one, from the switch and the kind of match (pure).</summary>
        public static string HealerModel(bool newHealer, bool sandbox) => newHealer && sandbox ? HealerNew : Healer;

        /// <summary>The young kaiju's two new models (Art/_source~/new_models/build_young_kaiju.py). Demo.JuvenileModel chooses.</summary>
        public const string YoungKaijuHatchling = "YoungKaijuHatchling", YoungKaijuJuvenile = "YoungKaijuJuvenile";

        public const string KaijuEgg = "Kaiju_Egg", KaijuEggPainted = "Kaiju_Egg_Painted";
        public const string KaijuHatchling = "Kaiju_Hatchling";
        public const string KaijuAdult = "Kaiju_Adult";
        /// <summary>
        /// b15 Kaiju parts (art/b15-kaiju-parts, ~/cm-art-trial/parts-kaiju): the adult is five part sets on the one 46-bone
        /// rig, every vertex rigid on one bone. ELDER is the default set (Kaiju_Hero, _LOD0, _LOD1, _Shadow); the hatch-picked
        /// type swaps in its own set (Kaiju_Grove_LOD0 ...): a real silhouette per type (GROVE tree canopy, BRUTE horns,
        /// TIMBER antlers and log spines, MIRE sail and gill fronds, ELDER stone plates and crown), same clips, same height.
        /// </summary>
        public static readonly string[] KaijuAdultVariants = { "Grove", "Brute", "Timber", "Mire" };
        public static string[] KaijuAdultMeshes()
        {
            string[] roles = { "Hero", "LOD0", "LOD1", "Shadow" };
            var names = new string[roles.Length * (KaijuAdultVariants.Length + 1)];
            int n = 0;
            foreach (string r in roles) names[n++] = "Kaiju_" + r;          // Meshes[0] = Kaiju_Hero: the body measured for Height
            foreach (string v in KaijuAdultVariants)
                foreach (string r in roles) names[n++] = "Kaiju_" + v + "_" + r;
            return names;
        }
        public const string KaijuShards = "Kaiju_BerserkShards";
        public const string KaijuSpikes = "Kaiju_TelegraphSpikes";
        public const string BiomassS = "prop_biomass_plant_s";
        public const string BiomassM = "prop_biomass_plant_m";
        public const string BiomassL = "prop_biomass_plant_l";
        public const string BiomassSprout = "prop_biomass_sprout";
        public const string CorruptionS = "prop_corruption_growth_s";
        public const string CorruptionL = "prop_corruption_growth_l";
        /// <summary>The carried cargo prop (DG-71, CarryProp): props_art p14, 0.55 u tall.</summary>
        public const string CarriedBundle = "prop_carried_bundle";
        /// <summary>The heavy loads, put together from the props (Anim.CarriedLoads; Art/Loads/_source~).</summary>
        public const string CarriedLoads = "CarriedLoads";

        /// <summary>
        /// CM b13 r3 ART: the Blacksmith hut, ore vein, carried ore lump and level-up effect pieces, built by script on the props
        /// pipeline (Art/Blacksmith/_source~/build_blacksmith.py, manifest.json beside it). The hut is one FBX with six stage
        /// meshes: _L0 always drawn, _L1.._L5 drawn while the hut level is at least n (ridge gem n lights with each), so the level
        /// reads at a glance. The vein swaps Full for Depleted at zero charges. The Fx pieces are all glow (no hull).
        /// </summary>
        public const string BlacksmithHut = "BlacksmithHut", BlacksmithOreVein = "BlacksmithOreVein",
            BlacksmithOreLump = "BlacksmithOreLump", BlacksmithFx = "BlacksmithFx";
        public static readonly string[] BlacksmithHutStages =
            { "BlacksmithHut_L0", "BlacksmithHut_L1", "BlacksmithHut_L2", "BlacksmithHut_L3", "BlacksmithHut_L4", "BlacksmithHut_L5" };
        public const string OreVeinFull = "BlacksmithOreVein_Full", OreVeinDepleted = "BlacksmithOreVein_Depleted";
        public const string BlacksmithFxRing = "BlacksmithFx_Ring", BlacksmithFxSpark = "BlacksmithFx_Spark";

        /// <summary>Barricade states: child mesh names of MinerBarricade.fbx.</summary>
        public const string BarricadeFolded = "Miner_Barricade_Folded";
        public const string BarricadeDeployed = "Miner_Barricade_Deployed";
        public const string BarricadeDamaged = "Miner_Barricade_Damaged";

        /// <summary>Clip names after import (ArtImportPostprocessor strips the FBX take prefix "Rig|").</summary>
        /// <summary>The young kaiju's own clips (Demo.JuvenileModel).</summary>
        public const string TurnLeft = "TurnLeft", TurnRight = "TurnRight", LookAround = "LookAround";
        public const string Idle = "Idle", Walk = "Walk", Run = "Run", Attack = "Attack", Gather = "Gather", Hit = "Hit",
            Death = "Death", Cheer = "Cheer", Shake = "Shake", Roar = "Roar", SlamWindup = "SlamWindup", Slam = "Slam",
            Berserk = "Berserk", KO = "KO";

        /// <summary>
        /// Character clips added by the animation pass (2026-11-12, DG-72): tools/art/kaykit_clip_map.tsv maps each KayKit
        /// clip to these names, build_kaykit_clips.py exports them into KayKit_Clips.fbx, measure_clips.py writes their facts
        /// (Resources/Anim/clip_facts.json). Every view falls back to the original 8 clips when one is missing.
        /// </summary>
        public const string StrafeL = "StrafeL", StrafeR = "StrafeR", WalkBack = "WalkBack", JumpStart = "JumpStart",
            JumpAir = "JumpAir", JumpLand = "JumpLand", KnockDown = "KnockDown", GetUp = "GetUp", HitHeavy = "HitHeavy",
            Block = "Block", Blocking = "Blocking", BlockHit = "BlockHit", DeathB = "DeathB", AttackSlice = "AttackSlice",
            Attack2HChop = "Attack2HChop", Attack2HSlice = "Attack2HSlice", Cast = "Cast", UseItem = "UseItem", Throw = "Throw",
            Mend = "Mend", PickUp = "PickUp", Carry = "Carry", IdleLook = "IdleLook", SitDown = "SitDown", SitIdle = "SitIdle";

        /// <summary>Kaiju clips the Kaiju art branch adds (art/kaiju-blender, DG-91); used when present, else the old poses.</summary>
        public const string Swipe = "Swipe", SwipeWindup = "SwipeWindup", Flinch = "Flinch", Hatch = "Hatch";

        /// <summary>rig-kaiju-2: the green-crystal adult's bridge walk (same cycle and stride as Walk, fists tucked, stance
        /// narrowed to about 1.6 m): blended over Walk by KaijuAnimator.Squeeze (feat/kaiju-bridges-1) once that lands.</summary>
        public const string WalkSqueeze = "WalkSqueeze";

        /// <summary>The 24 clips beyond the original 8 that KayKit_Clips.fbx carries once build_kaykit_clips.py is re-run.</summary>
        public static readonly string[] KaykitExtraClips =
        {
            StrafeL, StrafeR, WalkBack, JumpStart, JumpAir, JumpLand, KnockDown, GetUp, HitHeavy, Block, Blocking, BlockHit, DeathB,
            AttackSlice, Attack2HChop, Attack2HSlice, Cast, UseItem, Throw, PickUp, Carry, IdleLook, SitDown, SitIdle,
        };

        /// <summary>
        /// The clips a fighter plays on the results page (Victory, VictoryLoop, Defeat, DefeatLoop, Art/_source~/new_models/build_victory.py):
        /// a file beside his model, "(model)_Victory.fbx". Adding the file is all it takes: the catalog build packs it for the page
        /// (Resources/ResultFigures) and he turns there; a model without it keeps his still picture.
        /// </summary>
        public const string ResultClipsEnd = "_Victory.fbx";
        public static string ResultClips(ModelSpec s) =>
            s == null || s.Kind != ArtKind.Character || !s.Rigged ? null : s.AssetPath.Substring(0, s.AssetPath.Length - ".fbx".Length) + ResultClipsEnd;
        public static bool IsResultClips(string path)
        {
            if (path == null || !path.EndsWith(ResultClipsEnd, System.StringComparison.Ordinal)) return false;
            foreach (ModelSpec m in Models) if (ResultClips(m) == path) return true;
            return false;
        }

        /// <summary>
        /// The detailed fighter for the results page (Art/_source~/new_models/build_hero.py: about 25,000 triangles, two 2048 pictures), three
        /// files beside his model on the same skeleton. Only that page's pack points at them, so a match never loads them. Without them the
        /// page shows the match's model.
        /// </summary>
        public const string ResultHeroEnd = "_Hero.fbx", ResultPaintEnd = "_HeroBase.png", ResultFaceEnd = "_HeroFace.png";
        static string Beside(ModelSpec s, string end)
        {
            string clips = ResultClips(s);
            return clips == null ? null : clips.Substring(0, clips.Length - ResultClipsEnd.Length) + end;
        }
        public static string ResultHero(ModelSpec s) => Beside(s, ResultHeroEnd);
        public static string ResultPaint(ModelSpec s) => Beside(s, ResultPaintEnd);
        public static string ResultFace(ModelSpec s) => Beside(s, ResultFaceEnd);
        /// <summary>Whose detailed model this file is, or null.</summary>
        public static ModelSpec ResultHeroOf(string path)
        {
            if (path == null || !path.EndsWith(ResultHeroEnd, System.StringComparison.Ordinal)) return null;
            foreach (ModelSpec m in Models) if (m.LiveFace != null && ResultHero(m) == path) return m;
            return null;
        }
        public static bool IsResultPicture(string path)
        {
            if (path == null || !(path.EndsWith(ResultPaintEnd, System.StringComparison.Ordinal) || path.EndsWith(ResultFaceEnd, System.StringComparison.Ordinal))) return false;
            foreach (ModelSpec m in Models) if (ResultPaint(m) == path || ResultFace(m) == path) return true;
            return false;
        }

        /// <summary>Clips that loop (Loop Time on import).</summary>
        public static readonly string[] LoopingClips =
        {
            Idle, Walk, Run, Gather, Shake, Berserk, WalkSqueeze, StrafeL, StrafeR, WalkBack, JumpAir, Blocking, Carry, IdleLook, SitIdle,
            TurnLeft, TurnRight,
            Anim.KaijuGait.WakeIdle, Anim.KaijuGait.WakeWalk, Anim.KaijuGait.WakeWalkHalf, Anim.KaijuGait.CorruptIdle, Anim.KaijuGait.CorruptIdleHalf,
            Anim.KaijuGait.CorruptWalk, Anim.KaijuGait.CorruptWalkHalf,
        };

        /// <summary>
        /// Clips that may play on the upper-body layer (ModelView, AvatarMask from "spine" up): attacks, abilities, light and
        /// blocked hits, the carry pose and the cheer. Each gets two playables there so a re-trigger can cross-fade.
        /// </summary>
        public static readonly string[] UpperBodyClips =
        {
            Attack, AttackSlice, Attack2HChop, Attack2HSlice, Block, Blocking, BlockHit, Cast, UseItem, Throw, Hit, Carry, Cheer, Mend,
        };

        /// <summary>Per-class clip choice (DG-74): attack, ability (and its hold loop), gather and its rate. Missing clips fall back.</summary>
        public readonly struct ClassClipSet
        {
            public readonly string Attack, Ability, AbilityHold, Gather;
            public readonly float GatherRate;
            public ClassClipSet(string attack, string ability, string abilityHold, string gather, float gatherRate)
            {
                Attack = attack; Ability = ability; AbilityHold = abilityHold; Gather = gather; GatherRate = gatherRate;
            }
        }

        /// <summary>
        /// Warrior: horizontal cleave (matches the 120 degree crescent), shield = Block then Blocking. Miner: two-hand chop,
        /// barricade = Use_Item, gather = the chop at 0.7 rate on rock. Farmer: two-hand staff sweep, roots = Spellcast_Shoot,
        /// gather = PickUp on plants. Art landing (2026-11-12), the three new classes on the same 32-clip KayKit set (no new
        /// clips): Demolitions has no melee weapon, so her attack is the TNT Throw and the mine plant is PickUp (the crouch to
        /// the ground her plant pose shows); Builder swings the one-hand mallet (Attack, the 1H chop) and builds with Use_Item;
        /// Healer mends on attack with the gauntlet orb (Cast, Spellcast_Shoot) and raises the lantern for the healing pulse
        /// (Use_Item). All three gather with the reach (Gather).
        /// </summary>
        public static ClassClipSet ClassClips(ClassId cls)
        {
            switch (cls)
            {
                case ClassId.Warrior: return new ClassClipSet(AttackSlice, Block, Blocking, Gather, 1f);
                case ClassId.Miner: return new ClassClipSet(Attack2HChop, UseItem, null, Attack2HChop, 0.7f);
                case ClassId.Farmer: return new ClassClipSet(Attack2HSlice, Cast, null, PickUp, 1f);
                // feat/light-weapons-1: her attack is the pry-bar swing on the shared one-hand Attack clip (the TNT throw plays
                // Throw from its own skill cue, SkillAnimCues; it never used the attack slot's clip).
                case ClassId.Demolitions: return new ClassClipSet(Attack, PickUp, null, Gather, 1f);
                case ClassId.Builder: return new ClassClipSet(Attack, UseItem, null, Gather, 1f);
                case ClassId.Healer: return new ClassClipSet(Cast, UseItem, null, Gather, 1f);
                default: return new ClassClipSet(Attack, null, null, Gather, 1f);
            }
        }

        /// <summary>Seconds after the hatch the view shows the hatchling before the adult (view only: the sim has no stage).</summary>
        public const double HatchlingSeconds = 8.0;

        /// <summary>
        /// Inverted-hull width (px at 1080p) of characters and Kaiju (art refresh 2): the art previews draw a thin hull for
        /// inner creases (Farmer and Warrior 1.5 px, Kaiju 2.0 px) plus a silhouette-only dilation to 3 px outer. CM/Toon has
        /// no silhouette pass, so a 3 px hull drew every inner crease at 3 px and the characters read busy at the gameplay
        /// camera; 2 px matches the Kaiju's authored hull and keeps the silhouette readable.
        /// </summary>
        public const float CharacterHullPx = 2f;
        /// <summary>
        /// b15 view polish (Editor review item 1): the hatchling and the adult Kaiju carry the characters' team rim (0.6
        /// authored, 0.3 drawn with the rim sharpness switch), in their allegiance glow colour (ArtMaterials.ForGlow). CM/Toon
        /// treats "rim above 0" as a character: the world look's character lift (CharFill / CharGain) and the time-of-day
        /// skip (CharacterLift) only apply to it. Without it the Kaiju took the full world grade (the night key on its body,
        /// no fill, no gain) and read -0.19..0.00 against the hill at Day/Dusk; the comments in KaijuAnimator assumed it had one.
        /// </summary>
        public const float KaijuRim = 0.6f;

        // Swatches (sRGB). Warrior: cm_art/palette.py team_cloth / team_glow / team_dark and TEAM_SWAP.
        static readonly TeamSwatch WarriorAzure = new TeamSwatch("#2A95AE", "#4FE3F0", "#2A374D");
        static readonly TeamSwatch WarriorCrimson = new TeamSwatch("#E46753", "#FF7461", "#652D2F");
        // Miner: miner_art/mpal.py kerchief / crystal (team dark unused: navy stays) and TEAM_SWAP.
        static readonly TeamSwatch MinerAzure = new TeamSwatch("#3E78C6", "#2E9BE6", "#23375F");
        static readonly TeamSwatch MinerCrimson = new TeamSwatch("#EF674E", "#FA743D", "#23375F");
        // Farmer: farmer_art/fpalette.py team cloth teal #4999A5 -> coral #E9705F (README "Conventions"); no team glow or
        // team dark on the Farmer (the 0.25 biomass glow is fixed, never swapped), so those channels keep the Warrior's.
        static readonly TeamSwatch FarmerAzure = new TeamSwatch("#4999A5", "#4FE3F0", "#2A374D");
        static readonly TeamSwatch FarmerCrimson = new TeamSwatch("#E9705F", "#FF7461", "#652D2F");
        // Demolitions: demo_art/dpal.py reuses the Miner's team values ("so both classes swap identically"). Healer:
        // healer_art/hpal.py "same contract and team values as the Miner". Builder: builder_art/bpal.py team #2A9DBA,
        // team_glow #4FE3F0, TEAM_SWAP cloth #E46753 / glow #FF7461; no team dark, so the Warrior's dark channels.
        static readonly TeamSwatch BuilderAzure = new TeamSwatch("#2A9DBA", "#4FE3F0", "#2A374D");
        static readonly TeamSwatch BuilderCrimson = new TeamSwatch("#E46753", "#FF7461", "#652D2F");
        // Props: props_art/core.py TEAM_CLOTH / TEAM_GLOW / TEAM_DARK and TEAM_SWAP (1.0 / 0.75 / 0.5).
        static readonly TeamSwatch PropAzure = new TeamSwatch("#127EC0", "#4FE3F0", "#1D6A8C");
        static readonly TeamSwatch PropCrimson = new TeamSwatch("#FC725A", "#FF7461", "#9B4132");
        // Kaiju: kaiju_palette.py GLOW (allegiance) and STAGE_DEFAULT_GLOW (egg and hatchling lime, adult and shards Azure).
        public const string GlowNeutral = "#B8E833", GlowAzure = "#13F1F4", GlowCrimson = "#F2563F", GlowBerserk = "#EE2CC0";
        static TeamSwatch KaijuDefault(string glow) => new TeamSwatch(glow, glow, glow);
        /// <summary>One 256 px atlas for both creature stages (adult top half, hatchling bottom half) on UVMap.</summary>
        public const string KaijuFace = "Assets/_Game/Art/Kaiju/Kaiju_Face.png";

        /// <summary>
        /// Kaiju v4 expression atlases (512 px, adult top half, hatchling bottom half, same UVs as Kaiju_Face.png), indexed by
        /// KaijuExpression. Neutral is the default goofy face; Blink is the default with the lids shut.
        /// </summary>
        public static readonly string[] KaijuExpressionTextures =
        {
            KaijuFace, "Assets/_Game/Art/Kaiju/Kaiju_Face_Happy.png", "Assets/_Game/Art/Kaiju/Kaiju_Face_Angry.png",
            "Assets/_Game/Art/Kaiju/Kaiju_Face_Berserk.png", "Assets/_Game/Art/Kaiju/Kaiju_Face_Hurt.png",
            "Assets/_Game/Art/Kaiju/Kaiju_Face_Sleepy.png", "Assets/_Game/Art/Kaiju/Kaiju_Face_Blink.png",
        };

        /// <summary>Bones of the green-crystal adult rig (rig-kaiju-2; the FBX exports every bone, Root included).</summary>
        public const int KaijuAdultBones = 46;

        /// <summary>THE SWITCH for the grown kaiju. true: the new body, which wakes up and gets confused. false: the old one is back
        /// everywhere. Only the chosen one goes into the game, so the other costs no memory (the catalog follows by itself).</summary>
        public const bool NewKaijuAdult = true;

        /// <summary>THE SWITCH for the baby that climbs out of the egg. true: the round young kaiju. false: the old one is back. Only the
        /// chosen one goes into the game, as for the grown one.</summary>
        public const bool NewKaijuHatchling = true;

        /// <summary>The painted egg or the old one, from the switch and the kind of match (pure).</summary>
        public static bool PaintedEggIn(bool newEgg, bool sandbox) => newEgg && sandbox;

        /// <summary>The painted egg's model for this match; null = the old egg stands there.</summary>
        public static ArtEntry PaintedEggFor(World w) => w != null && PaintedEggIn(NewKaijuEgg.On, DemoHooks.On(w)) ? ArtCatalog.Load()?.Find(KaijuEggPainted) : null;

        /// <summary>The painted egg (Art/_source~/new_models/build_kaiju_egg.py): 49 pieces of shell on bones of their own, the glowing heart, and the
        /// puddle and rubble it lies in. It wears the grown kaiju's material, so the same number turns it purple.</summary>
        public static ModelSpec KaijuEggPaintedSpec() => new ModelSpec
        {
            Key = KaijuEggPainted, AssetPath = "Assets/_Game/Art/Kaiju/Egg/Kaiju_Egg_Painted.fbx", Kind = ArtKind.Kaiju, Rigged = true, Bones = 52,
            OwnClips = new[] { Idle, Shake, "Crack1", "Crack2", "Crack3", "Burst" }, Meshes = new[] { "Kaiju_Egg_Painted" }, MaskCodes = new[] { 0, 2 },
            BaseMap = "KaijuEgg/Kaiju_Egg_Painted_Base", GlowMap = "KaijuEgg/Kaiju_Egg_Painted_Glow", CorruptMap = "KaijuEgg/Kaiju_Egg_Painted_Corrupt",
            OutlinePx = CharacterHullPx, Rim = KaijuRim, Authored = KaijuDefault(GlowNeutral), Height = 1.78f, VertexColourFace = true,
        };

        /// <summary>How tall the hatchling stands in the world, whichever body it has; the grown kaiju starts to grow from here.</summary>
        public const float HatchlingHeight = 2.235f;
        /// <summary>The new hatchling's Run at full size: the ground its planted feet cover in a second, and when each foot comes down
        /// (share of the clip; 0 = left). Measured on the sole of the model.</summary>
        public const double HatchlingRunSpeed = 2.48;
        public static readonly double[] HatchlingRunLands = { 0.03, 0.95 };

        /// <summary>The first seconds of the hatchling stage show the sleepy face (egg-fresh).</summary>
        public const double HatchlingSleepySeconds = 3.0;
        /// <summary>The hurt face holds this long after the Kaiju loses health or is knocked out.</summary>
        public const double KaijuHurtSeconds = 0.5;
        /// <summary>The Kaiju blinks (Blink atlas) for BlinkSeconds every BlinkPeriodSeconds while its face is neutral.</summary>
        public const double BlinkPeriodSeconds = 3.7, BlinkSeconds = 0.125;

        /// <summary>
        /// The Kaiju face per state (pure; view only, nothing feeds back into the sim). Priority: berserk, then hurt (a recent
        /// health loss or a knock-out), then angry while it attacks (slam telegraph, melee wind-up, the strike itself), then
        /// sleepy for the first HatchlingSleepySeconds after the hatch, then happy when it is allied to a team or was just
        /// fed, else neutral with a blink on a timer. The egg shows no face (Neutral).
        /// </summary>
        public static KaijuExpression KaijuExpressionFor(KaijuState state, double secondsSinceHatch, bool attacking, bool hurt, bool fed, double viewSeconds)
        {
            if (state == KaijuState.Egg) return KaijuExpression.Neutral;
            if (state == KaijuState.Berserk) return KaijuExpression.Berserk;
            if (hurt) return KaijuExpression.Hurt;
            if (attacking) return KaijuExpression.Angry;
            if (secondsSinceHatch >= 0 && secondsSinceHatch < HatchlingSleepySeconds) return KaijuExpression.Sleepy;
            if (fed || state == KaijuState.Azure || state == KaijuState.Crimson) return KaijuExpression.Happy;
            return Blinking(viewSeconds) ? KaijuExpression.Blink : KaijuExpression.Neutral;
        }

        /// <summary>True during the blink window of the timer (pure).</summary>
        public static bool Blinking(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds)) return false;
            double t = seconds % BlinkPeriodSeconds;
            if (t < 0) t += BlinkPeriodSeconds;
            return t >= BlinkPeriodSeconds - BlinkSeconds;
        }

        /// <summary>Project path of an expression atlas.</summary>
        public static string KaijuFaceOf(KaijuExpression e) => KaijuExpressionTextures[(int)e];

        /// <summary>Every model of the game. Only these go into the art catalog, and so into memory.</summary>
        public static readonly ModelSpec[] Models = new[]
        {
            new ModelSpec { Key = Warrior, AssetPath = "Assets/_Game/Art/Characters/Warrior.fbx", Kind = ArtKind.Character, Rigged = true,
                Bones = 41, ClipSource = "Assets/_Game/Art/Characters/Warrior_Clips.fbx",
                Meshes = new[] { "Warrior_Hero", "Warrior_LOD0", "Warrior_LOD1", "Warrior_Shadow" }, MaskCodes = new[] { 0, 6, 8 },
                OutlinePx = CharacterHullPx, Rim = 0.6f, Authored = WarriorAzure, Crimson = WarriorCrimson, Height = 2.16f,
                VertexColourFace = true, StrideScale = 1.118f, ArtYawDeg = 180f },   // art/parts-characters: rebuilt from clean parts (cm-art-trial parts-game-ready), same 41-bone rig, Hero bind-pose height 2.161 m (spiked hair). rig-warrior-1: HY Warrior (art/characters-hy-rig ef9d2eb, shins +0.06 m so the ankles sit at KayKit height above his soles; StrideScale = the bake motion scale, hip height over KayKit 0.519 m) on its own clips baked with foot IK (Warrior_Clips.fbx, bake_clips.py); pre-HY: FaceTexture Warrior_Face.png, KayKit_Clips.fbx (Characters/_fallback~)
            // Batch 12 AB textured Warrior pilot (-warriorTex 1): UV-mapped LOD0 (~6,000 tris) and LOD1 with a 1024 base colour, the
            // old Warrior_Shadow proxy, the Warrior's skeleton, clips, swatches, stride and facing (build_warrior_tex.py).
            new ModelSpec { Key = WarriorTex, AssetPath = "Assets/_Game/Art/Characters/WarriorTex/WarriorTex.fbx", Kind = ArtKind.Character, Rigged = true,
                Bones = 41, ClipSource = "Assets/_Game/Art/Characters/Warrior_Clips.fbx",
                Meshes = new[] { "WarriorTex_LOD0", "WarriorTex_LOD1", "WarriorTex_Shadow" }, MaskCodes = new[] { 0 },
                OutlinePx = CharacterHullPx, Rim = 0.6f, Authored = WarriorAzure, Crimson = WarriorCrimson, Height = 2.0f,
                StrideScale = 1.118f, ArtYawDeg = 180f },
            new ModelSpec { Key = Miner, AssetPath = "Assets/_Game/Art/Miner/Miner.fbx", Kind = ArtKind.Character, Rigged = true,
                Bones = 41, ClipSource = "Assets/_Game/Art/Miner/Miner_Clips.fbx",
                Meshes = new[] { "Miner_Hero", "Miner_LOD0", "Miner_LOD1", "Miner_Shadow" }, MaskCodes = new[] { 0, 2, 8 },   // parts r2: the helmet lamp is a fixed glow (2), never team glow (6) inside the face
                // Height: the Hero mesh's bind-pose bounds, 2.127 m: the pick head raised in his right hand (2.115) above the
                // helmet. rig-miner-3 scaled the whole rig by 0.9831 so his BODY (soles to helmet top, crest and pick left out)
                // is 2.0 m; the crest tops out at 2.07.
                OutlinePx = CharacterHullPx, Rim = 0.6f, Authored = MinerAzure, Crimson = MinerCrimson, Height = 2.13f,
                VertexColourFace = true, StrideScale = 0.796f, ArtYawDeg = 180f },   // rig-miner-3: scaled 0.9831, re-baked, hip-height ratio 0.796. rig-miner-1: HY Miner (art/characters-hy-rig), whole rig lifted 0.10 m (lift_rig_fbx.py), own clips baked with foot IK (Miner_Clips.fbx, bake_clips.py, leg ratio 0.809); pre-HY: FaceTexture MinerFace.png, FaceSlot 1, KayKit_Clips.fbx (Miner/_fallback~)
            // The new Miner: 2.00 m from soles to lamp in his rest pose, pick in the right hand. Code 2 = the blue crystals, code 3 =
            // eyes, lids, lashes and brows: painted and lit like the rest, no outline.
            new ModelSpec { Key = MinerNew, AssetPath = "Assets/_Game/Art/MinerNew/MinerNew.fbx", Kind = ArtKind.Character, Rigged = true,
                Bones = 55, ClipSource = "Assets/_Game/Art/MinerNew/MinerNew.fbx",
                Meshes = new[] { "MinerNew_LOD0", "MinerNew_LOD1", "MinerNew_Shadow", "MinerNew_Near", "MinerNew_Face" }, MaskCodes = new[] { 0, 2, 3 },
                BaseMap = "MinerNew/MinerNew_Base", TeamTopShare = 0.35f, MeasuredStride = true,
                LiveFace = new LiveFaceSpec { Picture = "MinerNew/MinerNew_FaceBase", UpperDeg = 80f, LowerDeg = 48f,
                    Effort = new UnityEngine.Vector3(0.36f, 0.48f, 0.7f), Cheer = new UnityEngine.Vector3(0.10f, 0.42f, 0f) },
                OutlinePx = CharacterHullPx, Rim = 0.6f, Authored = MinerAzure, Crimson = MinerCrimson, Height = 2.0f, ArtYawDeg = 180f },
            // The new Warrior: 2.00 m from soles to topknot in his rest pose, cleaver in the right hand, shield on the left arm.
            new ModelSpec { Key = WarriorNew, AssetPath = "Assets/_Game/Art/WarriorNew/WarriorNew.fbx", Kind = ArtKind.Character, Rigged = true,
                Bones = 59, ClipSource = "Assets/_Game/Art/WarriorNew/WarriorNew.fbx",
                Meshes = new[] { "WarriorNew_LOD0", "WarriorNew_LOD1", "WarriorNew_Shadow", "WarriorNew_Near", "WarriorNew_Face" }, MaskCodes = new[] { 0, 2, 3 },
                BaseMap = "WarriorNew/WarriorNew_Base", TeamTopShare = 0.35f, MeasuredStride = true,
                LiveFace = new LiveFaceSpec { Picture = "WarriorNew/WarriorNew_FaceBase", UpperDeg = 74f, LowerDeg = 38f,
                    Effort = new UnityEngine.Vector3(0.32f, 0.46f, 0.8f), Cheer = new UnityEngine.Vector3(0.08f, 0.36f, 0f) },
                OutlinePx = CharacterHullPx, Rim = 0.6f, Authored = WarriorAzure, Crimson = WarriorCrimson, Height = 2.0f, ArtYawDeg = 180f },
            // The new Farmer: 2.00 m from soles to topknot, seed staff in the right hand. Code 2 = the lime seeds in the staff; the tank on her
            // back has its light in the picture and keeps its outline.
            new ModelSpec { Key = FarmerNew, AssetPath = "Assets/_Game/Art/FarmerNew/FarmerNew.fbx", Kind = ArtKind.Character, Rigged = true,
                Bones = 54, ClipSource = "Assets/_Game/Art/FarmerNew/FarmerNew.fbx",
                Meshes = new[] { "FarmerNew_LOD0", "FarmerNew_LOD1", "FarmerNew_Shadow", "FarmerNew_Near", "FarmerNew_Face" }, MaskCodes = new[] { 0, 2, 3 },
                BaseMap = "FarmerNew/FarmerNew_Base", TeamTopShare = 0.35f, MeasuredStride = true,
                LiveFace = new LiveFaceSpec { Picture = "FarmerNew/FarmerNew_FaceBase", UpperDeg = 77f, LowerDeg = 38f,
                    Effort = new UnityEngine.Vector3(0.28f, 0.42f, 0.8f), Cheer = new UnityEngine.Vector3(0.08f, 0.40f, 0f) },
                OutlinePx = CharacterHullPx, Rim = 0.6f, Authored = WarriorAzure, Crimson = WarriorCrimson, Height = 2.0f, ArtYawDeg = 180f },
            // The new Demolitions Expert: 2.00 m from soles to pigtails, pry bar in the right hand, the keg on her back. Nothing on her glows.
            new ModelSpec { Key = DemolitionsNew, AssetPath = "Assets/_Game/Art/DemolitionsNew/DemolitionsNew.fbx", Kind = ArtKind.Character, Rigged = true,
                Bones = 56, ClipSource = "Assets/_Game/Art/DemolitionsNew/DemolitionsNew.fbx",
                Meshes = new[] { "DemolitionsNew_LOD0", "DemolitionsNew_LOD1", "DemolitionsNew_Shadow", "DemolitionsNew_Near", "DemolitionsNew_Face" }, MaskCodes = new[] { 0, 3 },
                BaseMap = "DemolitionsNew/DemolitionsNew_Base", TeamTopShare = 0.35f, MeasuredStride = true,
                LiveFace = new LiveFaceSpec { Picture = "DemolitionsNew/DemolitionsNew_FaceBase", UpperDeg = 72f, LowerDeg = 38f,
                    Effort = new UnityEngine.Vector3(0.30f, 0.44f, 0.8f), Cheer = new UnityEngine.Vector3(0.06f, 0.36f, 0f) },
                OutlinePx = CharacterHullPx, Rim = 0.6f, Authored = WarriorAzure, Crimson = WarriorCrimson, Height = 2.0f, ArtYawDeg = 180f,
                HeldWeaponInMesh = true },
            // The new Builder: 2.00 m from soles to cap, mallet in the right hand, ladder and pack on his back. Code 2 = the lime stone in the mallet.
            new ModelSpec { Key = BuilderNew, AssetPath = "Assets/_Game/Art/BuilderNew/BuilderNew.fbx", Kind = ArtKind.Character, Rigged = true,
                Bones = 58, ClipSource = "Assets/_Game/Art/BuilderNew/BuilderNew.fbx",
                Meshes = new[] { "BuilderNew_LOD0", "BuilderNew_LOD1", "BuilderNew_Shadow", "BuilderNew_Near", "BuilderNew_Face" }, MaskCodes = new[] { 0, 2, 3 },
                BaseMap = "BuilderNew/BuilderNew_Base", TeamTopShare = 0.35f, MeasuredStride = true,
                LiveFace = new LiveFaceSpec { Picture = "BuilderNew/BuilderNew_FaceBase", UpperDeg = 74f, LowerDeg = 41f,
                    Effort = new UnityEngine.Vector3(0.34f, 0.46f, 0.7f), Cheer = new UnityEngine.Vector3(0.08f, 0.38f, 0f) },
                OutlinePx = CharacterHullPx, Rim = 0.6f, Authored = WarriorAzure, Crimson = WarriorCrimson, Height = 2.0f, ArtYawDeg = 180f,
                HeldWeaponInMesh = true },
            // The new Healer: 2.00 m from soles to hair, the lantern in the LEFT hand, leaf wings on six bones of their own (the same green in both teams). Code 2 = the lantern's cream light.
            new ModelSpec { Key = HealerNew, AssetPath = "Assets/_Game/Art/HealerNew/HealerNew.fbx", Kind = ArtKind.Character, Rigged = true,
                Bones = 70, ClipSource = "Assets/_Game/Art/HealerNew/HealerNew.fbx",
                Meshes = new[] { "HealerNew_LOD0", "HealerNew_LOD1", "HealerNew_Shadow", "HealerNew_Near", "HealerNew_Face" }, MaskCodes = new[] { 0, 2, 3 },
                BaseMap = "HealerNew/HealerNew_Base", TeamTopShare = 0.35f, MeasuredStride = true,
                LiveFace = new LiveFaceSpec { Picture = "HealerNew/HealerNew_FaceBase", UpperDeg = 77f, LowerDeg = 38f,
                    Effort = new UnityEngine.Vector3(0.28f, 0.42f, 0.8f), Cheer = new UnityEngine.Vector3(0.10f, 0.42f, 0f) },
                OutlinePx = CharacterHullPx, Rim = 0.6f, Authored = WarriorAzure, Crimson = WarriorCrimson, Height = 2.0f, ArtYawDeg = 180f,
                HeldWeaponInMesh = true, WeaponBone = "ToolLantern" },
            new ModelSpec { Key = Farmer, AssetPath = "Assets/_Game/Art/Farmer/Farmer.fbx", Kind = ArtKind.Character, Rigged = true,
                Bones = 41, ClipSource = "Assets/_Game/Art/Farmer/Farmer_Clips.fbx",
                Meshes = new[] { "Farmer_Hero", "Farmer_LOD0", "Farmer_LOD1", "Farmer_Shadow" }, MaskCodes = new[] { 0, 2, 8 },
                OutlinePx = CharacterHullPx, Rim = 0.6f, Authored = FarmerAzure, Crimson = FarmerCrimson, Height = 2.19f,
                VertexColourFace = true, StrideScale = 0.731f, ArtYawDeg = 180f },   // rigs-2 (leg ratio 0.731, bake_clips.py): clips baked per class with foot IK (Farmer_Clips.fbx, bake_clips.py). HY (2026-11-13; legs 0.267 vs KayKit 0.374 hip to ankle); pre-HY: OutlineWeights Farmer_OutlineW.json + FaceTexture Farmer_Face.png (Farmer/_fallback~)
            // Art landing (2026-11-12): the three new classes, LOD files from art/fighter-lods d536d30 (weapons folded into
            // every level). Each body carries CM_Toon plus CM_FaceDecal on slot 1, the Miner's decal method (class READMEs).
            // rig-demolitions-1 (2026-11-14): the generated Demolitions body (octree shell + 4 mm voxel rebuild + collapse; Hero
            // 21,586, LOD0 3,946, LOD1 1,406, Shadow 820 tris incl. 26 for the eyes and brows, added geometry on the head bone) on the shared 41 skeleton names, whole-hand weights (fingerless
            // gloves; fingers merge at this budget), weights from a voxel proxy (rig_body.py; the barrel behind her back is a
            // separate piece held rigid on the chest, the hair buns ride the head), clips baked per class with foot IK
            // (Demolitions_Clips.fbx, bake_clips.py; hip-height ratio = StrideScale). Empty hands: the game hangs the pry bar on
            // handslot.r, held upright at idle. Face painted in the vertex colour. Pre-batch-b files: Demolitions/_fallback~.
            new ModelSpec { Key = Demolitions, AssetPath = "Assets/_Game/Art/Demolitions/Demolitions.fbx", Kind = ArtKind.Character, Rigged = true,
                Bones = 41, ClipSource = "Assets/_Game/Art/Demolitions/Demolitions_Clips.fbx",
                Meshes = new[] { "Demolitions_Hero", "Demolitions_LOD0", "Demolitions_LOD1", "Demolitions_Shadow" }, MaskCodes = new[] { 0, 8 },
                OutlinePx = CharacterHullPx, Rim = 0.6f, Authored = MinerAzure, Crimson = MinerCrimson, Height = 2.0f,
                VertexColourFace = true, StrideScale = 1.271f, ArtYawDeg = 180f, HeldWeaponInMesh = true },   // art/parts-characters: the pry bar (handslot.r) and the barrel are modelled
            // art/parts-characters: rebuilt from clean parts on the BuilderTex skeleton (rig-builder-4), so it plays that rig's own
            // Builder_Clips (hip-height ratio 1.31) instead of KayKit_Clips; the face is painted in the vertex colour (no decal
            // slot). Height: the Hero bind-pose top, the ladder on his back (2.392 m). Pre-parts: KayKit_Clips, BuilderFace.png
            // on FaceSlot 1, Height 2.33 (git history).
            new ModelSpec { Key = Builder, AssetPath = "Assets/_Game/Art/Builder/Builder.fbx", Kind = ArtKind.Character, Rigged = true,
                Bones = 41, ClipSource = "Assets/_Game/Art/Builder/Builder_Clips.fbx",
                Meshes = new[] { "Builder_Hero", "Builder_LOD0", "Builder_LOD1", "Builder_Shadow" }, MaskCodes = new[] { 0, 8 },
                OutlinePx = CharacterHullPx, Rim = 0.6f, Authored = BuilderAzure, Crimson = BuilderCrimson, Height = 2.39f,
                StrideScale = 1.31f, FaceTexture = null, FaceSlot = -1, VertexColourFace = true, ArtYawDeg = 180f, HeldWeaponInMesh = true },
            // Batch 12 textured Builder pilot (-builderTex 1, build_char_tex.py): UV-mapped LOD0 (~7,000 tris), LOD1 (~1,800) and Shadow
            // (<800) with a 1024 base colour (team cloth in its alpha), on the rig-builder-4 skeleton and its Builder_Clips (baked per
            // class with foot IK, hip-height ratio 1.31 = StrideScale). Empty hands: the game hangs the mallet on handslot.r
            // (HeldWeaponInMesh false). Height: the bind-pose LOD0 top, the chair on his back (2.3143 m).
            // EXPERIMENTAL: weights at the inner thigh above the knee, the front of the shin and the right armpit are imperfect
            // (see _source~/builder_tex/README.md); selected only by -builderTex 1.
            new ModelSpec { Key = BuilderTex, AssetPath = "Assets/_Game/Art/Characters/BuilderTex/BuilderTex.fbx", Kind = ArtKind.Character, Rigged = true,
                Bones = 41, ClipSource = "Assets/_Game/Art/Builder/Builder_Clips.fbx",
                Meshes = new[] { "BuilderTex_LOD0", "BuilderTex_LOD1", "BuilderTex_Shadow" }, MaskCodes = new[] { 0 },
                OutlinePx = CharacterHullPx, Rim = 0.6f, Authored = BuilderAzure, Crimson = BuilderCrimson, Height = 2.3143f,
                StrideScale = 1.31f, ArtYawDeg = 180f },
            // rig-healer-1 (2026-11-14): the generated Healer body (octree shell; Hero 21.6k, LOD0 3.9k, LOD1 1.5k, Shadow 0.7k
            // tris) on the shared 41 skeleton names, whole-hand weights, leaf wings rigid on the chest (rig_body.py), clips baked
            // per class with foot IK (Healer_Clips.fbx; hip-height ratio = StrideScale). Empty hands: the game hangs the
            // lantern on handslot.r. Face in the vertex colour; no glow code (6) in this body. Pre-batch-b: Healer/_fallback~.
            // rig-healer-3: back strip deleted and capped in the dress colour, eyes and brows painted dark (code 0), buns rigid on
            // the head, run stance anchored at the ground speed and run lean halved (hmw_run.py rig, GitHub run of bbe6e85).
            new ModelSpec { Key = Healer, AssetPath = "Assets/_Game/Art/Healer/Healer.fbx", Kind = ArtKind.Character, Rigged = true,
                Bones = 41, ClipSource = "Assets/_Game/Art/Healer/Healer_Clips.fbx",
                Meshes = new[] { "Healer_Hero", "Healer_LOD0", "Healer_LOD1", "Healer_Shadow" }, MaskCodes = new[] { 0, 6, 8 },
                OutlinePx = CharacterHullPx, Rim = 0.6f, Authored = MinerAzure, Crimson = MinerCrimson, Height = 1.89f,
                VertexColourFace = true, StrideScale = 1.194f, ArtYawDeg = 180f, HeldWeaponInMesh = true },   // art/parts-characters: the lantern is modelled (glow code 6), bind-pose height 1.89 m
            new ModelSpec { Key = DemolitionsProps, AssetPath = "Assets/_Game/Art/Demolitions/DemolitionsProps.fbx", Kind = ArtKind.Prop,
                Meshes = new[] { MineBuried, MineArmed, MineOwnerRing, MineTriggered, TntFlight, CraterRim, Explosion },
                OutlinePx = 2.5f, Authored = MinerAzure, Crimson = MinerCrimson },
            new ModelSpec { Key = BuilderLadder, AssetPath = "Assets/_Game/Art/Builder/BuilderLadder.fbx", Kind = ArtKind.Prop,
                Meshes = new[] { LadderCarried, LadderPlaced, LadderDamaged }, OutlinePx = 2.5f, Authored = BuilderAzure, Crimson = BuilderCrimson },
            new ModelSpec { Key = BuilderRopeBridge, AssetPath = "Assets/_Game/Art/Builder/BuilderRopeBridge.fbx", Kind = ArtKind.Prop,
                Meshes = new[] { RopeBridgeCarried, RopeBridgePlaced, RopeBridgeDamaged }, OutlinePx = 2.5f, Authored = BuilderAzure, Crimson = BuilderCrimson },
            // The Builder's block set: walls in both team colours, whole, cracked and broken, and the courses and top of a stack.
            new ModelSpec { Key = BuilderBlocks, AssetPath = "Assets/_Game/Art/Builder/BuilderBlocks.fbx", Kind = ArtKind.Prop,
                Meshes = B13.BuilderBlocks.Names, MaskCodes = new[] { 0 }, OutlinePx = 2f },
            new ModelSpec { Key = BuilderBuildGlow, AssetPath = "Assets/_Game/Art/Builder/BuilderBuildGlow.fbx", Kind = ArtKind.Prop,
                Meshes = new[] { BuilderBuildGlow }, OutlinePx = 0f, Authored = BuilderAzure, Crimson = BuilderCrimson },
            new ModelSpec { Key = HealerProps, AssetPath = "Assets/_Game/Art/Healer/HealerProps.fbx", Kind = ArtKind.Prop,
                Meshes = new[] { HealerGauntlet, HealerLantern }, OutlinePx = 2.5f, Authored = MinerAzure, Crimson = MinerCrimson },
            new ModelSpec { Key = KaykitClips, AssetPath = "Assets/_Game/Art/Characters/KayKit_Clips.fbx", Kind = ArtKind.Character, Rigged = true,
                Bones = 41, OwnClips = new[] { Idle, Walk, Run, Attack, Gather, Hit, Death, Cheer } },
            new ModelSpec { Key = MinerBarricade, AssetPath = "Assets/_Game/Art/Miner/MinerBarricade.fbx", Kind = ArtKind.Prop,
                Meshes = new[] { BarricadeDamaged, BarricadeDeployed, BarricadeFolded }, MaskCodes = new[] { 0 },
                OutlinePx = 2.5f, Authored = MinerAzure, Crimson = MinerCrimson },
            new ModelSpec { Key = KaijuEgg, AssetPath = "Assets/_Game/Art/Kaiju/Kaiju_Egg.fbx", Kind = ArtKind.Kaiju, Rigged = true,
                Bones = 2, OwnClips = new[] { Idle, Shake }, Meshes = new[] { "KaijuMesh" }, MaskCodes = new[] { 0, 6 },
                OutlinePx = CharacterHullPx, Authored = KaijuDefault(GlowNeutral), Height = 1.7f },
            KaijuHatchlingSpec(NewKaijuHatchling),
            KaijuEggPaintedSpec(),   // in the game whatever its switch says, so that a film can turn it on (NewKaijuEgg)
            YoungKaiju(YoungKaijuHatchling, 2.266f, "Troubled"),
            YoungKaiju(YoungKaijuJuvenile, 3.648f, "Troubled"),
            // rig-kaiju-2 (2026-11-14, owner: "Switch, I love it"): the green-crystal adult from art/gen-models-2, rigged by
            // script (Kaiju/_rig2~/kr2_build.py): KAIJU_ADULT_BONES bones (the old names kept: Root, Hips, Spine, Chest, Neck,
            // Head, Jaw, Tail1.., Arm/Forearm/Fist, Thigh/Shin/Foot, plus Spine2/3, Shoulder, 3 knuckles a fist, Toes, Tail4..7
            // and one bone per back crystal cluster). Its face is painted in the vertex colour (no decal, no expression
            // atlases): anger reads through the jaw and a head dip (KaijuAnimator) and the glow eyes take the allegiance colour.
            // Fallback: Kaiju/_fallback~/Kaiju_Adult.fbx (the pre-switch file; same .meta) with Bones = 22,
            // Authored = KaijuDefault(GlowAzure), FaceTexture = KaijuFace, Expressions = KaijuExpressionTextures, no VertexColourFace.
            KaijuAdultSpec(NewKaijuAdult),
            new ModelSpec { Key = KaijuShards, AssetPath = "Assets/_Game/Art/Kaiju/Kaiju_BerserkShards.fbx", Kind = ArtKind.Kaiju,
                Meshes = new[] { "Kaiju_BerserkShards" }, MaskCodes = new[] { 6 }, OutlinePx = 0f, Authored = KaijuDefault(GlowAzure) },
            new ModelSpec { Key = KaijuSpikes, AssetPath = "Assets/_Game/Art/Kaiju/Kaiju_TelegraphSpikes.fbx", Kind = ArtKind.Kaiju,
                Meshes = new[] { "Kaiju_TelegraphSpikes" }, OutlinePx = 0f, Authored = KaijuDefault(GlowAzure) },
            Prop(BiomassS, 0.5f), Prop(BiomassM, 0.8f), Prop(BiomassL, 1.2f), Prop(BiomassSprout, 0.25f),
            Prop(CorruptionS, 0.6f), Prop(CorruptionL, 1.2f), Prop(CarriedBundle, 0.55f),
            new ModelSpec { Key = CarriedLoads, AssetPath = "Assets/_Game/Art/Loads/CarriedLoads.fbx", Kind = ArtKind.Prop, Meshes = Anim.CarriedLoads.Names,
                MaskCodes = new[] { 0, 1, 2 }, OutlinePx = 2f, Authored = PropAzure, Crimson = PropCrimson },
            // CM b13 r3 ART (heights: Art/Blacksmith/_source~/manifest.json; triangles all six hut stages 4136, L0 2084).
            new ModelSpec { Key = BlacksmithHut, AssetPath = "Assets/_Game/Art/Blacksmith/BlacksmithHut.fbx", Kind = ArtKind.Prop,
                Meshes = BlacksmithHutStages, MaskCodes = new[] { 0, 2, 4, 5, 8 }, OutlinePx = 2f,
                Authored = PropAzure, Crimson = PropCrimson, Height = 3.185f },
            new ModelSpec { Key = BlacksmithOreVein, AssetPath = "Assets/_Game/Art/Blacksmith/BlacksmithOreVein.fbx", Kind = ArtKind.Prop,
                Meshes = new[] { OreVeinFull, OreVeinDepleted }, MaskCodes = new[] { 0, 1 }, OutlinePx = 2.5f,
                Authored = PropAzure, Crimson = PropCrimson, Height = 1.027f, GroundSink = 0.18f },   // the outcrop's rocks sit 0.178 m into the ground (manifest min z)
            new ModelSpec { Key = BlacksmithOreLump, AssetPath = "Assets/_Game/Art/Blacksmith/BlacksmithOreLump.fbx", Kind = ArtKind.Prop,
                Meshes = new[] { BlacksmithOreLump }, MaskCodes = new[] { 0, 1 }, OutlinePx = 2.5f,
                Authored = PropAzure, Crimson = PropCrimson, Height = 0.5f },
            new ModelSpec { Key = BlacksmithFx, AssetPath = "Assets/_Game/Art/Blacksmith/BlacksmithFx.fbx", Kind = ArtKind.Prop,
                Meshes = new[] { BlacksmithFxRing, BlacksmithFxSpark }, MaskCodes = new[] { 2 }, OutlinePx = 0f,
                Authored = PropAzure, Crimson = PropCrimson },
        };

        static ModelSpec Prop(string key, float height) => new ModelSpec
        {
            Key = key, AssetPath = "Assets/_Game/Art/Props/" + key + ".fbx", Kind = ArtKind.Prop, Meshes = new[] { key },
            OutlinePx = 2.5f, Authored = PropAzure, Crimson = PropCrimson, Height = height,
        };

        /// <summary>The grown kaiju, new or old, under the one key. The new one is a painted body on 36 bones, one mesh for every type
        /// (the types are colours, KaijuLook), with its waking and corrupted moves; built by Art/_source~/new_models/build_kaiju_adult.py.</summary>
        public static ModelSpec KaijuAdultSpec(bool grown) => grown
            ? new ModelSpec { Key = KaijuAdult, AssetPath = "Assets/_Game/Art/Kaiju/Grown/Kaiju_Grown.fbx", Kind = ArtKind.Kaiju, Rigged = true, Bones = 36,
                OwnClips = new[] { Idle, Walk, WalkSqueeze, Roar, SlamWindup, Slam, Swipe, Berserk, Flinch, KO, Anim.KaijuGait.WakeIdle, Anim.KaijuGait.WakeWalk,
                    Anim.KaijuGait.WakeWalkHalf, Anim.KaijuGait.CorruptIdle, Anim.KaijuGait.CorruptIdleHalf, Anim.KaijuGait.CorruptWalk, Anim.KaijuGait.CorruptWalkHalf },
                Meshes = new[] { "Kaiju_Grown_LOD0", "Kaiju_Grown_LOD1", "Kaiju_Grown_Shadow" }, MaskCodes = new[] { 0 },
                BaseMap = "KaijuGrown/Kaiju_Grown_Base", GlowMap = "KaijuGrown/Kaiju_Grown_Glow", CorruptMap = "KaijuGrown/Kaiju_Grown_Corrupt",
                OutlinePx = CharacterHullPx, Rim = KaijuRim, Authored = KaijuDefault(GlowNeutral), Height = 5.08f, VertexColourFace = true, ArtYawDeg = 180f,
                WorriedShape = "Troubled", SlamLandsAt = 0.2, RoarMouthAt = 1.23 }
            : new ModelSpec { Key = KaijuAdult, AssetPath = "Assets/_Game/Art/Kaiju/Kaiju_Adult.fbx", Kind = ArtKind.Kaiju, Rigged = true,
                        Bones = KaijuAdultBones,
                        OwnClips = new[] { Idle, Walk, Roar, SlamWindup, Slam, Swipe, Berserk, KO }, Meshes = KaijuAdultMeshes(),
                        MaskCodes = new[] { 0, 2, 6, 8 }, OutlinePx = CharacterHullPx, Rim = KaijuRim, Authored = KaijuDefault(GlowNeutral), Height = 5.0f,
                        VertexColourFace = true, ArtYawDeg = 180f, Variants = KaijuAdultVariants };

        /// <summary>The baby of the hatch. The new one has no SlamWindup, Slam, Berserk or KO yet: KaijuAnimator fills in for them, and
        /// plays them by itself once the file has them and they are listed here.</summary>
        public static ModelSpec KaijuHatchlingSpec(bool young)
        {
            if (!young)
                return new ModelSpec { Key = KaijuHatchling, AssetPath = "Assets/_Game/Art/Kaiju/Kaiju_Hatchling.fbx", Kind = ArtKind.Kaiju, Rigged = true,
                    Bones = 20, OwnClips = new[] { Idle, Walk, Roar, SlamWindup, Slam, Swipe, Berserk, KO }, Meshes = new[] { "Kaiju_Hero", "Kaiju_LOD0", "Kaiju_LOD1", "Kaiju_Shadow" },
                    MaskCodes = new[] { 0, 6 }, OutlinePx = CharacterHullPx, Rim = KaijuRim, Authored = KaijuDefault(GlowNeutral), Height = HatchlingHeight, FaceTexture = KaijuFace,
                    Expressions = KaijuExpressionTextures, ArtYawDeg = 180f };
            ModelSpec s = YoungKaiju(YoungKaijuHatchling, 2.266f, "Troubled");
            s.Key = KaijuHatchling;
            s.OwnClips = new[] { Idle, Walk, Run, LookAround, Roar, Hatch, Swipe, Flinch, SlamWindup, Slam, Berserk, KO };
            s.RoarMouthAt = 1.4;
            s.SlamLandsAt = 0.2333;
            s.FallsByItself = true;
            return s;
        }

        /// <summary>A young kaiju model. Code 2 = the crystals and eyes, lit by themselves in their own painted colours.</summary>
        static ModelSpec YoungKaiju(string key, float height, string worried = null) => new ModelSpec
        {
            Key = key, AssetPath = "Assets/_Game/Art/YoungKaiju/" + key + ".fbx", Kind = ArtKind.Kaiju, Rigged = true, Bones = 36,
            OwnClips = new[] { Idle, Walk, TurnLeft, TurnRight, LookAround, Roar }, Meshes = new[] { key + "_LOD0", key + "_LOD1", key + "_Shadow" },
            MaskCodes = new[] { 0, 2 }, BaseMap = "YoungKaiju/" + key + "_Base", OutlinePx = CharacterHullPx, Rim = KaijuRim,
            Authored = KaijuDefault(GlowNeutral), Height = height, ArtYawDeg = 180f, WorriedShape = worried,
        };

        static Dictionary<string, ModelSpec> _byKey;

        public static ModelSpec Spec(string key)
        {
            if (_byKey == null)
            {
                var d = new Dictionary<string, ModelSpec>();
                foreach (ModelSpec m in Models) d[m.Key] = m;
                _byKey = d;
            }
            return key != null && _byKey.TryGetValue(key, out ModelSpec s) ? s : null;
        }

        /// <summary>Character model per class (all six have art since the art landing); null keeps the grey-box capsule.</summary>
        public static string ClassModel(ClassId cls)
        {
            switch (cls)
            {
                case ClassId.Warrior: return WarriorTexOn ? WarriorTex : _newWarriorForTests != null ? (_newWarriorForTests.Value ? WarriorNew : Warrior) : WarriorModel(NewWarriorInSandbox, _sandboxOnScreen);
                case ClassId.Miner: return _newMinerForTests != null ? (_newMinerForTests.Value ? MinerNew : Miner) : MinerModel(NewMinerInSandbox, _sandboxOnScreen);
                case ClassId.Farmer: return _newFarmerForTests != null ? (_newFarmerForTests.Value ? FarmerNew : Farmer) : FarmerModel(NewFarmerInSandbox, _sandboxOnScreen);
                case ClassId.Demolitions: return _newDemolitionsForTests != null ? (_newDemolitionsForTests.Value ? DemolitionsNew : Demolitions) : DemolitionsModel(NewDemolitionsInSandbox, _sandboxOnScreen);
                case ClassId.Builder: return BuilderTexOn ? BuilderTex : _newBuilderForTests != null ? (_newBuilderForTests.Value ? BuilderNew : Builder) : BuilderModel(NewBuilderInSandbox, _sandboxOnScreen);
                case ClassId.Healer: return _newHealerForTests != null ? (_newHealerForTests.Value ? HealerNew : Healer) : HealerModel(NewHealerInSandbox, _sandboxOnScreen);
                default: return null;
            }
        }

        /// <summary>Kaiju stage model: the egg until the hatch, the hatchling for HatchlingSeconds after it, then the adult.</summary>
        public static string KaijuModel(KaijuState state, double secondsSinceHatch)
        {
            if (state == KaijuState.Egg) return KaijuEgg;
            return secondsSinceHatch < HatchlingSeconds ? KaijuHatchling : KaijuAdult;
        }

        /// <summary>Allegiance glow per Kaiju state (Egg and Neutral: the lime the egg and hatchling are authored in).</summary>
        public static string KaijuGlow(KaijuState state)
        {
            switch (state)
            {
                case KaijuState.Azure: return GlowAzure;
                case KaijuState.Crimson: return GlowCrimson;
                case KaijuState.Berserk: return GlowBerserk;
                default: return GlowNeutral;
            }
        }

        /// <summary>The same for the hatchling: green as painted, red only when it fights for Crimson. With the lime crystals switched on, blue is Azure's alone.</summary>
        public static string HatchlingGlow(KaijuState state) =>
            state == KaijuState.Crimson ? GlowCrimson : state == KaijuState.Azure && KaijuLook.Lime ? GlowAzure : GlowNeutral;

        /// <summary>Resource node prop by kind and charges; null hides the node (a spent corruption node).</summary>
        public static string NodeModel(NodeKind kind, int charges)
        {
            if (kind == NodeKind.Biomass) return charges >= 3 ? BiomassL : charges == 2 ? BiomassM : charges == 1 ? BiomassS : BiomassSprout;
            return charges >= 2 ? CorruptionL : charges == 1 ? CorruptionS : null;
        }

        /// <summary>Barricade state mesh: deployed, damaged under half of MaxHp.</summary>
        public static string BarricadeState(double hp, double maxHp) => hp < 0.5 * maxHp ? BarricadeDamaged : BarricadeDeployed;

        /// <summary>The team swatch a model wears.</summary>
        public static TeamSwatch Swatch(ModelSpec spec, TeamId team) => team == TeamId.Azure ? spec.Authored : spec.Crimson;
    }
}
