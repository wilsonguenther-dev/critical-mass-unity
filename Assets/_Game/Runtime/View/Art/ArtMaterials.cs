using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Game;
using CriticalMass.Sim.Config;
using UnityEngine;

namespace CriticalMass.Runtime.View.Art
{
    /// <summary>
    /// CM/Toon materials in vertex-colour mode for the imported art, one per (model, swatch, rim colour): shared by every
    /// instance of that combination (SRP Batcher friendly, no per-instance copies). Cloned from Resources/Toon/CMToonArt.
    /// </summary>
    public static class ArtMaterials
    {
        public const string ArtPath = "Toon/CMToonArt";
        private static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
        private static Material _base;

        public static Material For(ModelSpec spec, TeamSwatch target, string rimHex)
        {
            string key = spec.Key + spec.GlowMap + "|" + target.Cloth + target.Glow + target.Dark + "|" + rimHex;
            // Domain reload is off on entering Play Mode: Unity's == null catches a destroyed cached material.
            if (Cache.TryGetValue(key, out Material cached) && cached != null) return cached;
            if (_base == null)
            {
                _base = Resources.Load<Material>(ArtPath);
                if (_base == null) throw new InvalidOperationException("Resources/" + ArtPath + " missing: run ProjectSetup.Apply");
            }
            var m = new Material(_base) { name = "CMToonArt " + key };
            m.SetFloat("_ColorMode", 1f);
            m.SetColor("_DefaultCloth", Hex(spec.Authored.Cloth));
            m.SetColor("_DefaultGlow", Hex(spec.Authored.Glow));
            m.SetColor("_DefaultDark", Hex(spec.Authored.Dark));
            m.SetColor("_TeamCloth", Hex(target.Cloth));
            m.SetColor("_TeamGlow", Hex(target.Glow));
            m.SetColor("_TeamDark", Hex(target.Dark));
            m.SetColor("_DefaultMarker", Hex(MarkerAzure));
            m.SetColor("_DefaultMarkerDark", Hex(MarkerDarkAzure));
            m.SetColor("_TeamColor", Hex(rimHex));
            m.SetFloat("_RimStrength", SharpSwitches.RimFor(spec.Rim, SharpSwitches.Rim));   // sharpness switch "rim" (batch 12 AB): 0.6 -> 0.3
            if (AsPainted(spec))
            {
                m.SetFloat("_RimWidth", 0f);   // no light edge on its plates; the strength above stays, it also says how much of the night it takes
                m.SetVector(Anim.KaijuTypeLook.ToneProperty, Vector4.one);   // a kaiju to CM/Toon: not the fighters' extra light, which washed it out
            }
            m.SetFloat("_OutlinePx", spec.OutlinePx);
            // Rigged models carry smoothed hull directions in TANGENT (ArtImportPostprocessor): no torn hull, no crease lines.
            m.SetFloat("_OutlineSource", spec.Rigged ? 3f : 0f);
            // outline_px 0 in the art manifest: no hull at all (crystals, shards, all-glow pieces).
            m.SetShaderPassEnabled("SRPDefaultUnlit", spec.OutlinePx > 0f);
            // Art refresh 2: the face decal mixed over the main material (FaceSlot -1), the baked UV4 outline weights.
            Texture2D face = FaceOf(spec);
            m.SetFloat("_DecalOn", face != null && spec.FaceSlot < 0 ? 1f : 0f);
            if (face != null) m.SetTexture("_FaceTex", face);
            m.SetFloat("_OutlineWeightUV4", spec.BakesOutlineWeights ? 1f : 0f);
            // Textured Warrior pilot (batch 12 AB): the base map and its keyword, only for a model that has one.
            Texture2D baseMap = BaseMapOf(spec);
            if (baseMap != null)
            {
                m.SetTexture("_BaseMap", baseMap);
                m.SetFloat("_NoMask", spec.Kind == ArtKind.Kaiju && spec.GlowMap == null ? 1f : 0f);   // the young kaiju: a picture without alpha, half the bytes
                m.EnableKeyword(BaseMapKeyword);
            }
            else m.DisableKeyword(BaseMapKeyword);
            if (spec.GlowMap != null)
            {
                m.SetTexture("_KaijuGlowMap", Resources.Load<Texture2D>(spec.GlowMap));
                m.SetTexture("_KaijuCorruptMap", Resources.Load<Texture2D>(spec.CorruptMap));
            }
            m.SetFloat("_Berserk", 0f);
            // Sharpness switch "normals" (batch 12 AB): the by-position smoothed normals SharpNormalsPostprocessor bakes into UV3.
            m.SetFloat("_SmoothNormals", BakesSmoothNormals(spec) ? SharpSwitches.SmoothNormalsFor(SharpSwitches.Normals) : 0f);
            Cache[key] = m;
            return m;
        }

        /// <summary>Models whose meshes carry the smoothed normals in UV3 (the rigged characters with a hull, whose TANGENT
        /// carries the smoothed outline directions the UV3 frame is built on). The importer and the material both ask this.</summary>
        public static bool BakesSmoothNormals(ModelSpec spec) =>
            spec != null && spec.Kind == ArtKind.Character && spec.Rigged && spec.OutlinePx > 0f;

        /// <summary>The kaiju that are shown in their painted colours, with thin dark lines and no coloured light along their edges: the
        /// young ones and the new grown one.</summary>
        public static bool AsPainted(ModelSpec spec) =>
            spec != null && spec.Kind == ArtKind.Kaiju && (spec.BaseMap != null || spec.Key == ArtMapping.KaijuHatchling);

        /// <summary>CM/Toon's base-map keyword (shader_feature_local in the lit pass).</summary>
        public const string BaseMapKeyword = "_CMTOON_BASEMAP";

        /// <summary>The model's base colour texture (ModelSpec.BaseMap), or null.</summary>
        public static Texture2D BaseMapOf(ModelSpec spec)
        {
            string path = BaseMapPathOf(spec);
            return path == null ? null : Resources.Load<Texture2D>(path);
        }

        /// <summary>Resources path of the model's base map, or null for every vertex-colour model.</summary>
        public static string BaseMapPathOf(ModelSpec spec) =>
            spec?.BaseMap;

        static Texture2D FaceOf(ModelSpec spec) => spec.FaceTexture == null ? null : ArtCatalog.Load()?.Find(spec.Key)?.Face;

        /// <summary>
        /// The face material of a model whose decal is its own slot (ModelSpec.FaceSlot, the Miner's CM_FaceDecal): the body
        /// material with the decal on and no hull (per-material outline suppression). Null when the model has no face slot.
        /// </summary>
        public static Material Face(ModelSpec spec, Material body)
        {
            if (spec == null || spec.FaceSlot < 0 || body == null) return null;
            Texture2D face = FaceOf(spec);
            if (face == null) return null;
            string key = "face|" + body.name;
            if (Cache.TryGetValue(key, out Material cached) && cached != null) return cached;
            var m = new Material(body) { name = "CMToonArt face " + body.name };
            m.SetFloat("_DecalOn", 1f);
            m.SetTexture("_FaceTex", face);
            m.SetFloat("_OutlinePx", 0f);
            m.SetFloat("_OutlineWeightUV4", 0f);
            m.SetShaderPassEnabled("SRPDefaultUnlit", false);
            Cache[key] = m;
            return m;
        }

        static readonly Dictionary<Material, Material> LiveFaceCache = new Dictionary<Material, Material>();

        /// <summary>The body's material with the moving face's own picture (ModelSpec.LiveFace). One per body material, flashes
        /// included. The body material itself when the model has no moving face or its picture is missing.</summary>
        public static Material LiveFace(ModelSpec spec, Material body)
        {
            if (spec == null || spec.LiveFace == null || body == null) return body;
            if (LiveFaceCache.TryGetValue(body, out Material cached) && cached != null) return cached;
            Texture2D picture = Resources.Load<Texture2D>(spec.LiveFace.Picture);
            if (picture == null) return body;
            var m = new Material(body) { name = body.name + " (Live Face)" };
            m.SetTexture("_BaseMap", picture);
            LiveFaceCache[body] = m;
            return m;
        }

        /// <summary>A character or prop in its team's colours, rim in the team core colour (characters only).</summary>
        static readonly Dictionary<string, Material> Asleep = new Dictionary<string, Material>();

        /// <summary>A bush nothing wants any more (the demo after the hatch): its own material pulled to a dull leaf green, so that its
        /// fruit, which is painted to light itself, calls nobody. Made once per bush model, when the bush is (ActorViews.SyncNodes).</summary>
        public static Material ForSleepingBush(ModelSpec spec)
        {
            if (Asleep.TryGetValue(spec.Key, out Material m) && m != null) return m;
            m = new Material(ForTeam(spec, TeamId.Azure)) { name = "CMToonArt " + spec.Key + " asleep" };
            m.SetVector("_HitFlash", new Vector4(0.05f, 0.15f, 0.035f, 0.65f));   // linear; the shader's last mix, over the self-lit parts too
            Asleep[spec.Key] = m;
            return m;
        }

        public static Material ForTeam(ModelSpec spec, TeamId team)
        {
            Material m = For(spec, ArtMapping.Swatch(spec, team), team == TeamId.Azure ? Palette.Azure : Palette.Crimson);
            // Props v2 marker codes 3 and 7 (authored Azure #27F8F8 / #43C2C5; Crimson #E6A595 / #D6594F).
            m.SetColor("_TeamMarker", Hex(team == TeamId.Azure ? MarkerAzure : MarkerCrimson));
            m.SetColor("_TeamMarkerDark", Hex(team == TeamId.Azure ? MarkerDarkAzure : MarkerDarkCrimson));
            // b14 polish (team read from above): characters draw their ink in a dark team colour and lay the team cloth over
            // their top-facing fixed colours (headgear, shoulders). b14 final look (seen in engine, 16v16 at night): Azure lays
            // more cloth (TeamTopTintAzure) because cyan over the warm brown hair and hats mixes toward grey while red over
            // brown stays red: at the same share Crimson read clearly and Azure read as brown with teal ink.
            m.SetFloat(CarriedGear, IsCarriedGear(spec) ? 1f : 0f);
            if (spec.Kind == ArtKind.Character)
            {
                m.SetColor("_OutlineColor", Hex(TeamInk(team)));
                m.SetFloat(CrystalRed, RedCrystals(spec, team) ? 1f : 0f);
                bool two = spec.Rigged && spec.OutlinePx > 0f && Dressing.WorldSwitches.On(Dressing.WorldSwitch.Fighters);
                m.SetFloat("_TeamTopTint", Demo.ClearKnot.TopTint(spec.BaseMap != null, (team == TeamId.Azure ? TeamTopTintAzure : TeamTopTint) * (two ? Mathf.Max(spec.TeamTopShare, TwoLinesTopShare) : spec.TeamTopShare)));
                if (Demo.ClearKnot.On && m.GetFloat(BackTint) <= 0f) SetBack(m, spec, team);
                if (two)
                {
                    float feet = FeetUnderRoot(spec);
                    m.SetColor("_OutlineColor", Hex(TeamOuter(team)));
                    m.SetColor("_LineInside", Hex(InkInside));
                    m.SetVector("_LineBody", new Vector4(feet, feet + 1f, 0.8f, 1.4f));
                }
            }
            return m;
        }

        /// <summary>ClearKnot: where his pack and his back are, and his team's share on them; once per material.</summary>
        const string BackTint = "_BackTint";
        static void SetBack(Material m, ModelSpec spec, TeamId team)
        {
            string path = Demo.ClearKnot.BackOf(spec.BaseMap);
            Texture2D where = path == null ? null : Resources.Load<Texture2D>(path);
            if (where != null) m.SetTexture("_BackMap", where);
            m.SetFloat(BackTint, Mathf.Max(1e-4f, where == null ? 0f : Demo.ClearKnot.BackTint(team, true)));   // never asked for again
        }

        /// <summary>A load is part of the fighter under it. Without this the round window that shows a hidden fighter was cut into his own load
        /// as well: the camera saw his empty hands and the back half of the pile (film 18, the loads of 10 and 100).</summary>
        public const string CarriedGear = "_CarriedGear";
        public static bool IsCarriedGear(ModelSpec spec) =>
            spec.Key == ArtMapping.CarriedLoads || spec.Key == ArtMapping.CarriedBundle || spec.Key == ArtMapping.BlacksmithOreLump;

        /// <summary>The new Miner's crystals are painted blue on his picture; on the red team the shader turns them red.</summary>
        public const string CrystalRed = "_CrystalRed";
        public static bool RedCrystals(ModelSpec spec, TeamId team) => team == TeamId.Crimson && spec.Key == ArtMapping.MinerNew;

        /// <summary>b14 polish: share of team cloth over a character's top-facing fixed colours (CMToonTeamTop).</summary>
        public const float TeamTopTint = 0.45f;
        /// <summary>b14 final look: Azure's share (cyan over warm fixed colours greys out at 0.45; 0.65 matches Crimson's read).</summary>
        public const float TeamTopTintAzure = 0.65f;
        /// <summary>b14 polish: a character's outline ink per team (dark, saturated, near-equal luma; the self rim still wins).</summary>
        public const string InkAzure = "#0E6178", InkCrimson = "#8A1F2B";
        /// <summary>World polish 1: the line inside a fighter's body (navy brown, both teams), and the line round its outside: the team's
        /// own hue, brighter than the old ink because it now does the team's work alone. With them every fighter takes at least this share of
        /// the team tint from above: measured in a crowd of 22, the teams stay as far apart as with team lines everywhere.</summary>
        public const string InkInside = "#2B2533", OuterAzure = "#0A86AB", OuterCrimson = "#CC2438";
        public const float TwoLinesTopShare = 0.8f;
        public static string TeamOuter(TeamId team) => team == TeamId.Azure ? OuterAzure : OuterCrimson;

        /// <summary>Height of a model's feet over the bone its skin hangs on (0, or below 0 when that is the hips): the shader measures from it.</summary>
        static float FeetUnderRoot(ModelSpec spec)
        {
            GameObject model = ArtCatalog.Load()?.Find(spec.Key)?.Model;
            SkinnedMeshRenderer skin = model == null ? null : model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            return skin == null || skin.rootBone == null ? 0f : model.transform.position.y - skin.rootBone.position.y;
        }

        public static string TeamInk(TeamId team) => team == TeamId.Azure ? InkAzure : InkCrimson;

        public const string MarkerAzure = "#27F8F8", MarkerDarkAzure = "#43C2C5", MarkerCrimson = "#E6A595", MarkerDarkCrimson = "#D6594F";

        /// <summary>A Kaiju stage in an allegiance glow.</summary>
        public static Material ForGlow(ModelSpec spec, string glowHex)
        {
            Material m = For(spec, new TeamSwatch(glowHex, glowHex, glowHex), glowHex);
            // Kaiju v3: the berserk glow also darkens the fixed plates of the creature stages (rigged; not shards or spikes) (_Berserk, CMToonCommon.hlsl). The cache key holds
            // the glow, so the berserk material is its own shared instance.
            m.SetFloat("_Berserk", spec.Kind == ArtKind.Kaiju && spec.Rigged && spec.GlowMap == null && glowHex == ArtMapping.GlowBerserk ? 1f : 0f);
            if (spec.GlowMap != null) (spec.Key == ArtMapping.KaijuEggPainted ? KaijuLook.Painted : KaijuLook.OfGlow(glowHex)).Apply(m);
            else if (spec.Kind == ArtKind.Kaiju && spec.BaseMap != null) (KaijuLook.Lime ? KaijuLook.OfGlow(glowHex) : KaijuLook.Painted).ApplyCrystals(m);
            return m;
        }

        static readonly Dictionary<(Material, int), Material> ExpressionCache = new Dictionary<(Material, int), Material>();

        /// <summary>
        /// A Kaiju stage in an allegiance glow wearing an expression (Kaiju v4 face swap): the ForGlow material with the
        /// expression's atlas as _FaceTex (same UVs). Neutral, a model without expressions, or a missing atlas returns the
        /// plain ForGlow material. Cached per (glow material, expression): at most 2 stages x 4 glows x 7 faces; no allocation
        /// once warm beyond what ForGlow does.
        /// </summary>
        public static Material ForGlow(ModelSpec spec, string glowHex, KaijuExpression expression)
        {
            Material m = ForGlow(spec, glowHex);
            if (expression == KaijuExpression.Neutral || spec.Expressions == null || m == null) return m;
            if (ExpressionCache.TryGetValue((m, (int)expression), out Material cached) && cached != null) return cached;
            Texture2D face = ArtCatalog.Load()?.Find(spec.Key)?.Expression((int)expression);
            if (face == null) return m;
            var e = new Material(m) { name = m.name + " face " + expression };
            e.SetTexture("_FaceTex", face);
            ExpressionCache[(m, (int)expression)] = e;
            return e;
        }

        public static Color Hex(string hex)
        {
            if (!ColorUtility.TryParseHtmlString(hex, out Color c)) throw new ArgumentException("not an html colour: " + hex, nameof(hex));
            return c;
        }
    }
}
