using System;
using System.Collections.Generic;
using System.Linq;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Runtime.View.Dressing;
using UnityEditor;
using UnityEngine;

namespace CriticalMass.Editor.Art
{
    /// <summary>
    /// The import contract for Blender art under Assets/_Game/Art/** (2026-11-12). Every FBX there imports with the same
    /// settings whatever its .meta said before, so a re-import can never drift: scale 1 with file units and baked axis
    /// conversion (the art exports FBX_SCALE_ALL, -Z forward, Y up), normals and vertex colours from the file, no cameras,
    /// lights, colliders, blend shapes or tangents, no imported materials (every renderer gets the shared CM/Toon art
    /// material, Resources/Toon/CMToonArt.mat, vertex-colour mode), Generic rig with its own avatar for the rigged models
    /// in ArtMapping and no rig for the rest, clip names without the FBX take prefix ("Rig|Walk" becomes "Walk"), Loop
    /// Time on ArtMapping.LoopingClips, clips sorted by name.
    /// World art (2026-11-12): the environment kit (Art/Environment) and the bases kit (Art/Bases) are static meshes the
    /// world view combines per chunk, so they import readable; environment FBX keep their material slots by name
    /// (CM_Toon, CM_Ground, CM_GlowDecal, CM_ShadowDecal, CM_Toon_Foliage, CM_Toon_Crystal) and each slot gets its
    /// WorldLook material (Resources/Toon/World); bases renderers get WorldBase (or WorldBaseFlat for ground pools).
    /// Every world mesh gets a smoothed outline direction in UV3 (averaged normals of coincident vertices), so the
    /// constant-pixel hull does not tear at the hard edges, and the waterfall's pool foam band gets its constant-pixel
    /// extrusion direction in UV2 (WorldFoam.Bake).
    /// Art refresh 2 (2026-11-12): face decal PNGs (ModelSpec.FaceTexture) import as clamped sRGB textures with alpha, and
    /// every model with ModelSpec.BakesOutlineWeights gets a per-vertex outline weight in UV4.x (1 lined, 0 no hull): from
    /// the decal's alpha at the vertex's UV0 (Warrior, Kaiju: the painted face carries no hull) or from the outline_w
    /// sidecar (Farmer_OutlineW.json, rest positions of the unlined vertices, matched within OutlineMatchMetres).
    /// </summary>
    public sealed class ArtImportPostprocessor : AssetPostprocessor
    {
        public const string ArtRoot = "Assets/_Game/Art/";
        public const string ArtMaterialPath = "Assets/_Game/Resources/Toon/CMToonArt.mat";

        /// <summary>Bump when the contract changes: Unity re-imports every model this postprocessor touches.</summary>
        public override uint GetVersion() => 26;   // 26: the young kaiju and the egg at twice the grain, a mip limit group so Low keeps the old size; 25: the grown kaiju's skin at 2048, his moss edge in an alpha; 24: the painted kaiju keep their clips closer (a hand stays on the ground); 23: a weapon in the left hand (the new Healer's lantern); 22: the results page's detailed fighters; 21: moving faces (blend shapes, FaceRig, their 512 pictures); 20: the weapon tip is measured in the pose the mesh was built in, also when the file opens in a clip's pose; 19: fix/hit-feel-7 keeps both weapon ends (WeaponTip.OtherEnd); 18: integration batch 10 merged both 17s: fix/hit-feel-5 weapon tip (WeaponTip) + perf/app-size-1 face decals DXT5 on desktop; 16: batch 8 reverted the HY Warrior rig (#86), importer back to the pre-#86 rules; 10: wall-damage-1, the Miner barricade imports readable

        public static bool IsArt(string path) =>
            path.StartsWith(ArtRoot, StringComparison.Ordinal) && path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);

        /// <summary>The ArtMapping spec of an FBX path, or null (an unmapped prop: static mesh rules).</summary>
        public static ModelSpec SpecFor(string path) => ArtMapping.Models.FirstOrDefault(m => m.AssetPath == path);

        private void OnPreprocessModel()
        {
            if (!IsArt(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            ModelSpec spec = SpecFor(assetPath) ?? ArtMapping.ResultHeroOf(assetPath);   // the results page's detailed fighter: the same rig and face
            // rigs-2: a per-class baked clip pack (ModelSpec.ClipSource, e.g. Farmer/Farmer_Clips.fbx) imports as a rig too.
            bool rigged = (spec != null && spec.Rigged) || ArtMapping.Models.Any(m => m.Rigged && m.ClipSource == assetPath)
                || ArtMapping.IsResultClips(assetPath);

            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.useFileUnits = true;
            mi.bakeAxisConversion = true;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importVisibility = false;
            // Only a moving face has shapes (its three expressions, or the one worried look of the juvenile and the grown kaiju). They move points and leave the shading as it is.
            mi.importBlendShapes = spec != null && (spec.LiveFace != null || spec.WorriedShape != null);
            if (mi.importBlendShapes) mi.importBlendShapeNormals = ModelImporterNormals.None;
            mi.importConstraints = false;
            mi.addCollider = false;
            mi.isReadable = false;
            // feat/staged-building-1: the staged build cuts the placed ladder, bridge and barricade meshes into their parts
            // at match start (StagedBuildView.Cut), which needs their vertices on the CPU.
            if (spec != null && CriticalMass.Runtime.View.Mechanics.StagedBuildCore.NeedsReadable(spec.Key))
                mi.isReadable = true;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.None;
            mi.generateSecondaryUV = false;
            mi.preserveHierarchy = true;
            mi.sortHierarchyByName = true;
            mi.materialImportMode = WorldKit.IsEnvironment(assetPath)
                ? ModelImporterMaterialImportMode.ImportViaMaterialDescription
                : ModelImporterMaterialImportMode.None;
            if (WorldKit.IsEnvironment(assetPath) || WorldKit.IsBases(assetPath))
            {
                mi.isReadable = true;
                mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
                mi.materialName = ModelImporterMaterialName.BasedOnMaterialName;
                mi.materialSearch = ModelImporterMaterialSearch.Local;
            }
            // wall-damage-1: the barricade's damage look cuts its deployed mesh into planks and posts at load (BarricadeDamage).
            if (spec != null && spec.Key == ArtMapping.MinerBarricade) mi.isReadable = true;

            mi.animationType = rigged ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            mi.avatarSetup = rigged ? ModelImporterAvatarSetup.CreateFromThisModel : ModelImporterAvatarSetup.NoAvatar;
            mi.optimizeGameObjects = false;
            mi.importAnimation = rigged && ArtMapping.ResultHeroOf(assetPath) == null;
            // The grown kaiju brings 17 clips of up to 7 seconds: Optimal keeps each curve in its smaller form.
            mi.animationCompression = spec != null && spec.GlowMap != null ? ModelImporterAnimationCompression.Optimal
                : ModelImporterAnimationCompression.KeyframeReduction;
            mi.resampleCurves = true;
            // Unity leaves out keys it can guess within half a degree a bone. Down a long arm that put a resting hand up to 6 cm in the
            // ground (Art/_source~/new_models/check_ground.py). A tenth of a degree keeps it within 2 cm for about half as many keys again.
            bool painted = spec != null && spec.Kind == ArtKind.Kaiju && spec.BaseMap != null;
            mi.animationRotationError = mi.animationPositionError = painted ? PaintedKaijuKeyError : 0.5f;
        }

        /// <summary>Degrees, and percent of a bone's place: KEEP in Art/_source~/new_models/landings.py is the same number.</summary>
        public const float PaintedKaijuKeyError = 0.1f;
        public const float OutlineMatchMetres = 0.002f;

        /// <summary>True for a face decal PNG some ModelSpec names.</summary>
        public static bool IsFaceTexture(string path) =>
            ArtMapping.Models.Any(m => m.FaceTexture == path || (m.Expressions != null && Array.IndexOf(m.Expressions, path) >= 0));

        /// <summary>True for the base colour picture of a model that names one (ModelSpec.BaseMap): Art/**/Resources/(path).png.</summary>
        public static bool IsBaseMap(string path) =>
            path.StartsWith(ArtRoot, StringComparison.Ordinal) && ArtMapping.Models.Any(m => m.BaseMap != null
                && path.EndsWith("/Resources/" + m.BaseMap + ".png", StringComparison.Ordinal));

        /// <summary>True for the grown kaiju's light picture, or for its corruption picture.</summary>
        public static bool IsGlowMap(string path) =>
            path.StartsWith(ArtRoot, StringComparison.Ordinal) && ArtMapping.Models.Any(m => m.GlowMap != null && path.EndsWith("/Resources/" + m.GlowMap + ".png", StringComparison.Ordinal));
        public static bool IsCorruptMap(string path) =>
            path.StartsWith(ArtRoot, StringComparison.Ordinal) && ArtMapping.Models.Any(m => m.CorruptMap != null && path.EndsWith("/Resources/" + m.CorruptMap + ".png", StringComparison.Ordinal));

        /// <summary>True for the picture of a moving face (LiveFaceSpec.Picture).</summary>
        public static bool IsLiveFacePicture(string path) =>
            path.StartsWith(ArtRoot, StringComparison.Ordinal) && ArtMapping.Models.Any(m => m.LiveFace != null
                && path.EndsWith("/Resources/" + m.LiveFace.Picture + ".png", StringComparison.Ordinal));

        /// <summary>Longest side of a base colour picture, in texels.</summary>
        public const int BaseMapMax = 1024;
        /// <summary>The same for the results page's detailed fighter, a metre high on the screen: BC7, as many bytes as DXT5 and no colour steps.</summary>
        public const int ResultPictureMax = 2048;
        /// <summary>The kaiju in third person: the grown one fills half the screen, and the hatching is watched from close by. Twice the grain they had: the skins of the
        /// young and the grown one, and the egg.</summary>
        public const int KaijuSkinMax = 2048, KaijuEggMax = 1024;
        /// <summary>These pictures' mip limit group (QualitySettings.asset): Very Low and Low leave the largest step out, so they pay nothing for the finer ones.</summary>
        public const string KaijuCloseGroup = "KaijuClose";

        /// <summary>The settings of a finer kaiju picture. One without a mask has no alpha: DXT1, the same colours as DXT5 in half the bytes.</summary>
        void KaijuSkinSettings(bool egg, bool mask)
        {
            BaseMapSettings(egg ? KaijuEggMax : KaijuSkinMax, smooth: true);
            var ti = (TextureImporter)assetImporter;
            ti.mipmapLimitGroupName = KaijuCloseGroup;
            if (mask) return;
            ti.alphaSource = TextureImporterAlphaSource.None;
            TextureImporterPlatformSettings s = ti.GetPlatformTextureSettings("Standalone");
            s.format = TextureImporterFormat.DXT1;
            ti.SetPlatformTextureSettings(s);
        }

        /// <summary>The same settings as the two textured pilots: colour space on, the alpha kept as a plain number (it is the team
        /// mask, never see-through), mipmaps, 1 byte a texel on desktop.</summary>
        void BaseMapSettings(int max, bool colour = true, bool fine = false, bool smooth = false)
        {
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = colour;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;   // the corruption picture of the grown kaiju has the soft edge of his moss there
            ti.alphaIsTransparency = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.mipmapEnabled = true;
            ti.maxTextureSize = max;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.isReadable = false;
            if (fine) ti.anisoLevel = 4;   // the results page shows bevels nearly edge on
            TextureImporterPlatformSettings s = ti.GetPlatformTextureSettings("Standalone");
            s.overridden = true;
            s.format = colour && !fine && !smooth ? TextureImporterFormat.DXT5 : TextureImporterFormat.BC7;   // three separate numbers a texel: DXT mixes them, BC7 does not
            s.textureCompression = TextureImporterCompression.Compressed;
            s.maxTextureSize = max;
            ti.SetPlatformTextureSettings(s);
        }

        private void OnPreprocessTexture()
        {
            if (ArtMapping.IsResultPicture(assetPath)) { BaseMapSettings(ResultPictureMax, fine: true); return; }
            if (IsBaseMap(assetPath) || IsGlowMap(assetPath))
            {
                if (assetPath.Contains("/KaijuGrown/")) { KaijuSkinSettings(false, true); return; }
                if (assetPath.Contains("/YoungKaiju/")) { KaijuSkinSettings(false, false); return; }
                if (assetPath.Contains("/KaijuEgg/")) { KaijuSkinSettings(true, IsBaseMap(assetPath)); return; }   // its light has a full alpha, as a picture without one reads
            }
            if (IsBaseMap(assetPath)) { BaseMapSettings(BaseMapMax); return; }
            if (IsGlowMap(assetPath)) { BaseMapSettings(BaseMapMax); return; }
            if (IsCorruptMap(assetPath)) { BaseMapSettings(BaseMapMax, false); return; }
            if (IsLiveFacePicture(assetPath)) { BaseMapSettings(LiveFaceSpec.PictureMax); return; }
            if (!IsFaceTexture(assetPath)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.mipmapEnabled = true;
            // perf/app-size-1 (rules 17): DXT5 on desktop, 1 byte a pixel (was uncompressed RGBA32, 4): the seven 512 px
            // kaiju faces were 9.1 MB of the build. The face is drawn at well under 512 px from the game camera.
            ti.textureCompression = TextureImporterCompression.Compressed;
            TextureImporterPlatformSettings s = ti.GetPlatformTextureSettings("Standalone");
            s.overridden = true;
            s.format = TextureImporterFormat.DXT5;
            s.textureCompression = TextureImporterCompression.Compressed;
            s.maxTextureSize = 512;
            ti.SetPlatformTextureSettings(s);
            ti.isReadable = false;
        }

        /// <summary>
        /// UV4.x outline weight per vertex of each renderer mesh of a model (ModelSpec.BakesOutlineWeights). Returns, per
        /// mesh name, how many vertices were set unlined (logged; the import tests check the counts).
        /// </summary>
        private void BakeOutlineWeights(GameObject root, ModelSpec spec)
        {
            Texture2D decal = null;
            OutlineSidecar side = null;
            if (spec.OutlineWeights != null)
            {
                context.DependsOnSourceAsset(spec.OutlineWeights);
                if (System.IO.File.Exists(spec.OutlineWeights))
                    side = JsonUtility.FromJson<OutlineSidecar>(System.IO.File.ReadAllText(spec.OutlineWeights));
                if (side == null) Debug.LogWarning($"[ArtImport] {spec.OutlineWeights} missing: {assetPath} keeps every vertex lined");
            }
            else if (spec.FaceTexture != null)
            {
                context.DependsOnSourceAsset(spec.FaceTexture);
                if (System.IO.File.Exists(spec.FaceTexture))
                {
                    decal = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (!decal.LoadImage(System.IO.File.ReadAllBytes(spec.FaceTexture))) decal = null;
                }
                if (decal == null) Debug.LogWarning($"[ArtImport] {spec.FaceTexture} unreadable: {assetPath} keeps every vertex lined");
            }
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                Mesh mesh = r is SkinnedMeshRenderer smr ? smr.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh == null) continue;
                var w = new List<Vector2>(new Vector2[mesh.vertexCount]);
                for (int i = 0; i < w.Count; i++) w[i] = Vector2.one;
                int unlined = 0;
                if (decal != null)
                {
                    var uv = new List<Vector2>();
                    mesh.GetUVs(0, uv);
                    for (int i = 0; i < uv.Count; i++)
                        if (decal.GetPixelBilinear(uv[i].x, uv[i].y).a > 0.05f) { w[i] = Vector2.zero; unlined++; }
                }
                else if (side != null)
                {
                    OutlineSidecar.Entry e = side.meshes?.FirstOrDefault(x => x.name == r.name);
                    if (e != null && e.unlined != null && e.unlined.Length >= 3)
                    {
                        Vector3[] v = mesh.vertices;
                        // The sidecar is in Unity axes for the art's FBX settings (-x, z, -y). Should an export ever
                        // change the axes or units, the candidate frame that matches the most points wins, and it is logged.
                        int best = -1;
                        bool[] bestHit = null;
                        string bestFrame = null;
                        foreach (var (name, f) in SidecarFrames)
                        {
                            bool[] hit = MatchPoints(v, e.unlined, f, out int listedHit);
                            if (listedHit > best) { best = listedHit; bestHit = hit; bestFrame = name; }
                        }
                        for (int i = 0; i < v.Length; i++) if (bestHit[i]) { w[i] = Vector2.zero; unlined++; }
                        Debug.Log($"[ArtImport] {spec.Key}/{r.name}: sidecar frame {bestFrame}, {best} of {e.unlined.Length / 3} outline_w points matched");
                    }
                }
                mesh.SetUVs(4, w);
                Debug.Log($"[ArtImport] {spec.Key}/{r.name}: outline weights baked, {unlined} of {mesh.vertexCount} vertices unlined");
            }
            if (decal != null) UnityEngine.Object.DestroyImmediate(decal);
        }

        /// <summary>Frames a sidecar point (sx, sy, sz) may need to reach mesh space: the expected one first.</summary>
        static readonly (string, Func<Vector3, Vector3>)[] SidecarFrames =
        {
            ("as-written", p => p),
            ("mirror-x", p => new Vector3(-p.x, p.y, p.z)),
            ("mirror-z", p => new Vector3(p.x, p.y, -p.z)),
            ("mirror-xz", p => new Vector3(-p.x, p.y, -p.z)),
            ("blender-zup", p => new Vector3(-p.x, -p.z, p.y)),
            ("as-written-cm", p => p * 100f),
            ("mirror-x-cm", p => new Vector3(-p.x, p.y, p.z) * 100f),
            ("mirror-xz-cm", p => new Vector3(-p.x, p.y, -p.z) * 100f),
        };

        /// <summary>Mesh vertices within OutlineMatchMetres (scaled with the frame) of a sidecar point; listedHit counts matched points.</summary>
        static bool[] MatchPoints(Vector3[] v, float[] pts, Func<Vector3, Vector3> frame, out int listedHit)
        {
            Vector3 probe = frame(Vector3.one);
            float tol = OutlineMatchMetres * Mathf.Max(1f, Mathf.Abs(probe.y)), cell = tol * 4f;
            var cells = new Dictionary<Vector3Int, List<int>>();
            for (int i = 0; i < v.Length; i++)
            {
                var key = Vector3Int.FloorToInt(v[i] / cell);
                if (!cells.TryGetValue(key, out var l)) cells[key] = l = new List<int>();
                l.Add(i);
            }
            var hit = new bool[v.Length];
            listedHit = 0;
            for (int k = 0; k + 2 < pts.Length; k += 3)
            {
                Vector3 p = frame(new Vector3(pts[k], pts[k + 1], pts[k + 2]));
                Vector3Int c0 = Vector3Int.FloorToInt(p / cell);
                bool any = false;
                for (int dz = -1; dz <= 1; dz++)
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (cells.TryGetValue(c0 + new Vector3Int(dx, dy, dz), out var l))
                        foreach (int i in l)
                            if ((v[i] - p).sqrMagnitude < tol * tol) { hit[i] = true; any = true; }
                if (any) listedHit++;
            }
            return hit;
        }

        [Serializable]
        public sealed class OutlineSidecar
        {
            [Serializable] public sealed class Entry { public string name; public int vertices; public float[] unlined; }
            public string source;
            public Entry[] meshes;
        }

        private void OnPreprocessAnimation()
        {
            if (!IsArt(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            if (!mi.importAnimation) return;
            ModelImporterClipAnimation[] clips = mi.defaultClipAnimations;
            var looping = new HashSet<string>(ArtMapping.LoopingClips);
            foreach (ModelImporterClipAnimation c in clips)
            {
                string name = ClipName(c.takeName);
                c.name = name;
                c.loopTime = looping.Contains(name);
                c.loopPose = false;
                c.lockRootRotation = false;
                c.lockRootHeightY = false;
                c.lockRootPositionXZ = false;
            }
            mi.clipAnimations = clips.OrderBy(c => c.name, StringComparer.Ordinal).ToArray();
        }

        /// <summary>World art: per-slot look materials, smoothed outline directions (UV3), foam extrusion (UV2).</summary>
        private void PostprocessWorld(GameObject root)
        {
            bool env = WorldKit.IsEnvironment(assetPath);
            // Scenery LODs: env_bridge_span_lod1.fbx is baked like env_bridge_span (looks, wood browns, foam).
            string piece = SceneryLod.BasePiece(System.IO.Path.GetFileNameWithoutExtension(assetPath));
            foreach (WorldLook look in WorldKit.AllLooks) context.DependsOnSourceAsset(WorldKit.AssetPath(look));
            bool warned = false;
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = mf.sharedMesh;
                var r = mf.GetComponent<MeshRenderer>();
                if (mesh == null || r == null) continue;
                Material[] src = r.sharedMaterials;
                var mats = new Material[Math.Max(1, mesh.subMeshCount)];
                for (int i = 0; i < mats.Length; i++)
                {
                    WorldLook look = env ? WorldKit.EnvLook(piece, i < src.Length && src[i] != null ? src[i].name : null) : WorldKit.BasesLook(mf.name);
                    mats[i] = AssetDatabase.LoadAssetAtPath<Material>(WorldKit.AssetPath(look));
                    if (mats[i] == null && !warned && (warned = true)) Debug.LogWarning($"[ArtImport] {WorldKit.AssetPath(look)} missing while importing {assetPath}: run ProjectSetup.Apply");
                }
                r.sharedMaterials = mats;
                if (piece.StartsWith("env_bridge_", StringComparison.Ordinal)) WorldMeshBake.KitWoodBrowns(mesh);
                WorldMeshBake.SmoothOutlineDirections(mesh);
                if (piece == "env_waterfall") WorldMeshBake.FoamExtrusion(mesh);
            }
        }

        /// <summary>"Rig|Walk" (Blender all-actions take) -> "Walk"; a plain take name stays.</summary>
        public static string ClipName(string take)
        {
            int bar = take.LastIndexOf('|');
            return bar >= 0 ? take.Substring(bar + 1) : take;
        }

        /// <summary>
        /// fix/hit-feel-5: the held weapon's tip, measured while the vertices are still on the CPU (characters import
        /// without a CPU copy): of the skinned vertices bound at least 90% to the weapon hand ("handslot.r" or "hand.r"),
        /// the one farthest from "handslot.r", in that bone's local space at the bind pose (the pose the mesh was built in). Written on the model
        /// root as a WeaponTip; distance 0 when the hand holds nothing. own: the bone of a weapon that is not in the right hand (ModelSpec.WeaponBone).
        /// </summary>
        private static void MeasureWeaponTip(GameObject root, string own)
        {
            Transform slot = null, hand = null;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == (own ?? "handslot.r")) slot = t;
                else if (own == null && t.name == "hand.r") hand = t;
            }
            Transform at = slot != null ? slot : hand;
            if (at == null) return;
            Vector3 best = Vector3.zero;
            float bestD = 0f;
            int count = 0;
            var pts = new List<Vector3>();
            foreach (SkinnedMeshRenderer smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Mesh mesh = smr.sharedMesh;
                Transform[] bones = smr.bones;
                if (mesh == null || bones == null) continue;
                var weaponBones = new HashSet<int>();
                for (int b = 0; b < bones.Length; b++)
                    if (bones[b] != null && (bones[b] == slot || bones[b] == hand)) weaponBones.Add(b);
                if (weaponBones.Count == 0) continue;
                Vector3[] v = mesh.vertices;
                BoneWeight[] bw = mesh.boneWeights;
                if (bw == null || bw.Length != v.Length) continue;
                // The vertices are in the pose the mesh was built in. A file with its own clips opens in the first clip's pose, so
                // its hand is somewhere else by now: then the hand's place in the built pose (its bind matrix) is the right one.
                Matrix4x4 toSlot = at.worldToLocalMatrix * smr.transform.localToWorldMatrix;
                int atBone = Array.IndexOf(bones, at);
                Matrix4x4[] bind = mesh.bindposes;
                if (atBone >= 0 && atBone < bind.Length && !SamePlace(toSlot, bind[atBone])) toSlot = bind[atBone];
                for (int k = 0; k < v.Length; k++)
                {
                    if (!weaponBones.Contains(bw[k].boneIndex0) || bw[k].weight0 < 0.9f) continue;
                    Vector3 p = toSlot.MultiplyPoint3x4(v[k]);
                    count++;
                    pts.Add(p);
                    float d = p.magnitude;
                    if (d > bestD) { bestD = d; best = p; }
                }
            }
            var tip = root.GetComponent<WeaponTip>();
            if (tip == null) tip = root.AddComponent<WeaponTip>();
            tip.Bone = at.name;
            // a bare hand's own vertices reach about 0.15 u from the slot: no weapon below that
            tip.Distance = bestD > 0.2f ? bestD : 0f;
            tip.Local = bestD > 0.2f ? best : Vector3.zero;
            tip.Vertices = count;
            // fix/hit-feel-7: the far point on the other side of the hand (a two-hand tool held mid-shaft has two ends)
            Vector3 other = Vector3.zero;
            float otherD = 0f;
            if (bestD > 0.2f)
            {
                Vector3 axis = best / bestD;
                foreach (Vector3 p in pts)
                    if (Vector3.Dot(p, axis) < 0f && p.magnitude > otherD) { otherD = p.magnitude; other = p; }
            }
            tip.OtherDistance = otherD > 0.2f ? otherD : 0f;
            tip.OtherEnd = otherD > 0.2f ? other : Vector3.zero;
        }

        /// <summary>The fighter's right and up in the axes of each eye and lid bone, from the pose the face was built in (its bind
        /// matrices: the file itself opens in a clip's pose). Written on the model root as a FaceRig.</summary>
        private static void MeasureFaceRig(GameObject root, ModelSpec spec)
        {
            SkinnedMeshRenderer face = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => FighterLod.RoleOf(r.name) == FighterLod.Role.Face);
            if (face == null || face.sharedMesh == null) { Debug.LogWarning($"[ArtImport] {spec.Key} has no {FighterLod.FaceSuffix} mesh: his face stays still"); return; }
            Vector3 ahead = Quaternion.Euler(0f, -spec.ArtYawDeg, 0f) * Vector3.forward;
            Matrix4x4 toMesh = face.transform.worldToLocalMatrix * root.transform.localToWorldMatrix;
            Vector3 up = toMesh.MultiplyVector(Vector3.up), right = toMesh.MultiplyVector(Vector3.Cross(Vector3.up, ahead));
            Matrix4x4[] bind = face.sharedMesh.bindposes;
            int n = FaceRig.Names.Length;
            var rig = root.GetComponent<FaceRig>();
            if (rig == null) rig = root.AddComponent<FaceRig>();
            rig.Right = new Vector3[n];
            rig.Up = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                int b = Array.FindIndex(face.bones, t => t != null && t.name == FaceRig.Names[i]);
                if (b < 0 || b >= bind.Length)
                {
                    Debug.LogWarning($"[ArtImport] {spec.Key}: {FaceRig.Names[i]} does not move {face.name}: his face stays still");
                    rig.Right = rig.Up = new Vector3[0];
                    return;
                }
                rig.Right[i] = bind[b].MultiplyVector(right).normalized;
                rig.Up[i] = bind[b].MultiplyVector(up).normalized;
            }
        }

        /// <summary>Two matrices put a point a weapon's length away in the same place (to a millimetre or so).</summary>
        private static bool SamePlace(Matrix4x4 a, Matrix4x4 b)
        {
            float size = 1f, off = 0f;
            for (int i = 0; i < 16; i++) { size = Mathf.Max(size, Mathf.Abs(b[i])); off = Mathf.Max(off, Mathf.Abs(a[i] - b[i])); }
            return off <= 1e-3f * size;
        }

        private void OnPostprocessModel(GameObject root)
        {
            if (!IsArt(assetPath)) return;
            if (WorldKit.IsEnvironment(assetPath) || WorldKit.IsBases(assetPath))
            {
                PostprocessWorld(root);
                return;
            }
            context.DependsOnSourceAsset(ArtMaterialPath);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(ArtMaterialPath);
            if (mat == null)
            {
                Debug.LogWarning($"[ArtImport] {ArtMaterialPath} missing while importing {assetPath}: run ProjectSetup.Apply (renderers keep no material)");
                return;
            }
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                Mesh mesh = r is SkinnedMeshRenderer smr ? smr.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                int n = Math.Max(1, mesh != null ? mesh.subMeshCount : 1);
                var mats = new Material[n];
                for (int i = 0; i < n; i++) mats[i] = mat;
                r.sharedMaterials = mats;
            }
            ModelSpec hero = ArtMapping.ResultHeroOf(assetPath), spec = SpecFor(assetPath) ?? hero;
            if (spec != null && spec.BakesOutlineWeights) BakeOutlineWeights(root, spec);
            if (spec != null && spec.Rigged && spec.Kind == ArtKind.Character && hero == null) MeasureWeaponTip(root, spec.WeaponBone);
            if (spec != null && spec.LiveFace != null) MeasureFaceRig(root, spec);
            // Smoothed hull directions in the (skinned) tangent channel: no torn hull or inner crease lines on the
            // bevelled characters and Kaiju at the gameplay camera (CM/Toon _OutlineSource 3).
            if (spec != null && spec.Rigged && spec.OutlinePx > 0f)
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                {
                    Mesh mesh = r is SkinnedMeshRenderer smr ? smr.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                    if (mesh != null) WorldMeshBake.SmoothOutlineTangents(mesh);
                }
        }
    }
}
