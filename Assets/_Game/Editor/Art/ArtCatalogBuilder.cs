using System;
using System.Linq;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Runtime.View.Dressing;
using UnityEditor;
using UnityEngine;

namespace CriticalMass.Editor.Art
{
    /// <summary>
    /// Writes Resources/Art/ArtCatalog.asset from ArtMapping and the imported FBX files: each mapped model with its clips
    /// (its own, or its ClipSource's). Idempotent: an unchanged catalog is not re-saved, so git stays clean.
    /// </summary>
    public static class ArtCatalogBuilder
    {
        public static ArtCatalog Build()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Game/Resources/Art")) AssetDatabase.CreateFolder("Assets/_Game/Resources", "Art");
            var cat = AssetDatabase.LoadAssetAtPath<ArtCatalog>(ArtCatalog.AssetPath);
            bool created = cat == null;
            if (created)
            {
                cat = ScriptableObject.CreateInstance<ArtCatalog>();
                cat.name = "ArtCatalog";
            }

            var entries = ArtMapping.Models
                .Select(spec => new ArtEntry
                {
                    Key = spec.Key,
                    Model = AssetDatabase.LoadAssetAtPath<GameObject>(spec.AssetPath),
                    Clips = Clips(spec.ClipSource ?? spec.AssetPath),
                    Face = spec.FaceTexture != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(spec.FaceTexture) : null,
                    Expressions = spec.Expressions == null ? new Texture2D[0]
                        : spec.Expressions.Select(p => AssetDatabase.LoadAssetAtPath<Texture2D>(p)).ToArray(),
                })
                .Where(e => e.Model != null)
                .ToArray();

            if (created) AssetDatabase.CreateAsset(cat, ArtCatalog.AssetPath);
            if (created || !Same(cat.Entries, entries))
            {
                cat.Entries = entries;
                EditorUtility.SetDirty(cat);
                AssetDatabase.SaveAssetIfDirty(cat);
            }
            foreach (ModelSpec spec in ArtMapping.Models)
            {
                ArtEntry e = entries.FirstOrDefault(x => x.Key == spec.Key);
                Debug.Log(e == null
                    ? $"[ArtCatalog] {spec.Key}: MISSING {spec.AssetPath} (view falls back to grey-box)"
                    : $"[ArtCatalog] {spec.Key}: {spec.AssetPath} clips=[{string.Join(",", e.Clips.Select(c => c.name))}]");
            }
            BuildWorld();
            BuildResultFigures();
            return cat;
        }

        const string ResultFolder = "Assets/_Game/Resources/ResultFigures";
        static string ResultPack(ModelSpec spec) => ResultFolder + "/" + spec.Key + ".asset";

        /// <summary>What goes in a fighter's pack: the detailed model with its two pictures when all three files are there, else the match's model.</summary>
        static ArtEntry ResultEntry(ModelSpec spec)
        {
            var e = new ArtEntry { Key = spec.Key, Clips = Clips(ArtMapping.ResultClips(spec)) };
            var hero = AssetDatabase.LoadAssetAtPath<GameObject>(ArtMapping.ResultHero(spec));
            Texture2D paint = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtMapping.ResultPaint(spec)), face = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtMapping.ResultFace(spec));
            bool all = hero != null && paint != null && face != null;
            e.Model = all ? hero : AssetDatabase.LoadAssetAtPath<GameObject>(spec.AssetPath);
            e.Paint = all ? paint : null;
            e.Face = all ? face : null;
            return e;
        }

        /// <summary>
        /// One small pack for each fighter with clips for the results page (ArtMapping.ResultClips): his model and those four clips, and
        /// nothing else. The page loads it and lets it go again (ResultFigure), so the clips are not in the catalog, which stays loaded.
        /// </summary>
        public static void BuildResultFigures()
        {
            foreach (ModelSpec spec in ArtMapping.Models)
            {
                string clips = ArtMapping.ResultClips(spec);
                if (clips == null) continue;
                var pack = AssetDatabase.LoadAssetAtPath<ArtCatalog>(ResultPack(spec));
                ArtEntry entry = ResultEntry(spec);
                if (entry.Model == null || entry.Clips.Length == 0)
                {
                    if (pack != null) AssetDatabase.DeleteAsset(ResultPack(spec));
                    continue;
                }
                var entries = new[] { entry };
                if (pack != null && Same(pack.Entries, entries)) continue;
                if (!AssetDatabase.IsValidFolder(ResultFolder)) AssetDatabase.CreateFolder("Assets/_Game/Resources", "ResultFigures");
                bool made = pack == null;
                if (made) pack = ScriptableObject.CreateInstance<ArtCatalog>();
                pack.name = spec.Key;
                pack.Entries = entries;
                if (made) AssetDatabase.CreateAsset(pack, ResultPack(spec));
                EditorUtility.SetDirty(pack);
                AssetDatabase.SaveAssetIfDirty(pack);
                Debug.Log($"[ArtCatalog] results page: {spec.Key} plays [{string.Join(",", entry.Clips.Select(c => c.name))}]");
            }
        }

        /// <summary>A fighter has clips for the results page and no pack yet, a pack and no clips any more, or a pack with other files in it.</summary>
        public static bool ResultFiguresStale() => ArtMapping.Models.Any(spec =>
        {
            if (ArtMapping.ResultClips(spec) == null) return false;
            var pack = AssetDatabase.LoadAssetAtPath<ArtCatalog>(ResultPack(spec));
            bool clips = AssetDatabase.LoadAssetAtPath<GameObject>(ArtMapping.ResultClips(spec)) != null;
            return clips != (pack != null) || (clips && !Same(pack.Entries, new[] { ResultEntry(spec) }));
        });

        /// <summary>
        /// Writes Resources/World/WorldKitCatalog.asset: every FBX under Art/Environment and Art/Bases by file name, sorted
        /// (the world view's model lookup). Idempotent like the art catalog.
        /// </summary>
        public static WorldKitCatalog BuildWorld()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Game/Resources/World")) AssetDatabase.CreateFolder("Assets/_Game/Resources", "World");
            var pairs = AssetDatabase.FindAssets("t:Model", new[] { "Assets/_Game/Art/Environment", "Assets/_Game/Art/Bases" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => WorldKit.IsEnvironment(p) || WorldKit.IsBases(p))
                .Select(p => (name: System.IO.Path.GetFileNameWithoutExtension(p), model: AssetDatabase.LoadAssetAtPath<GameObject>(p)))
                .Where(x => x.model != null)
                .OrderBy(x => x.name, StringComparer.Ordinal).ToArray();
            var cat = AssetDatabase.LoadAssetAtPath<WorldKitCatalog>(WorldKitCatalog.AssetPath);
            bool created = cat == null;
            if (created)
            {
                cat = ScriptableObject.CreateInstance<WorldKitCatalog>();
                cat.name = "WorldKitCatalog";
                AssetDatabase.CreateAsset(cat, WorldKitCatalog.AssetPath);
            }
            string[] names = pairs.Select(x => x.name).ToArray();
            GameObject[] models = pairs.Select(x => x.model).ToArray();
            if (created || !cat.Names.SequenceEqual(names) || !cat.Models.SequenceEqual(models))
            {
                cat.Names = names;
                cat.Models = models;
                EditorUtility.SetDirty(cat);
                AssetDatabase.SaveAssetIfDirty(cat);
            }
            Debug.Log($"[ArtCatalog] world kit: {names.Length} models");
            return cat;
        }

        public static AnimationClip[] Clips(string path) =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal))
                .OrderBy(c => c.name, StringComparer.Ordinal).ToArray();

        static bool Same(ArtEntry[] a, ArtEntry[] b)
        {
            if (a == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i].Key != b[i].Key || a[i].Model != b[i].Model || a[i].Face != b[i].Face || a[i].Paint != b[i].Paint) return false;
                if ((a[i].Clips?.Length ?? 0) != b[i].Clips.Length) return false;
                if ((a[i].Expressions?.Length ?? 0) != b[i].Expressions.Length) return false;
                for (int j = 0; j < b[i].Expressions.Length; j++) if (a[i].Expressions[j] != b[i].Expressions[j]) return false;
                for (int j = 0; j < b[i].Clips.Length; j++) if (a[i].Clips[j] != b[i].Clips[j]) return false;
            }
            return true;
        }
    }

    /// <summary>
    /// rigs-2 (2026-11-13): when the committed catalog no longer matches the specs (a class's ClipSource now points at its
    /// own baked pack), rebuild it once the editor is idle after load, so tests and builds play what ArtMapping says.
    /// Idempotent: a matching catalog is left alone and nothing is saved.
    /// </summary>
    [InitializeOnLoad]
    static class ArtCatalogFreshness
    {
        static ArtCatalogFreshness() { EditorApplication.delayCall += Check; }

        static void Check()
        {
            ArtCatalog cat = AssetDatabase.LoadAssetAtPath<ArtCatalog>(ArtCatalog.AssetPath);
            if (cat == null) return;
            // A switch in ArtMapping picked another file for a key (the grown kaiju, new or old): the catalog holds the one that is off.
            foreach (ModelSpec spec in ArtMapping.Models)
            {
                ArtEntry e = cat.Find(spec.Key);
                if (e == null || AssetDatabase.GetAssetPath(e.Model) == spec.AssetPath || AssetDatabase.LoadAssetAtPath<GameObject>(spec.AssetPath) == null) continue;
                Debug.Log($"[ArtCatalog] {spec.Key} is {spec.AssetPath} now: rebuilding the catalog");
                ArtCatalogBuilder.Build();
                return;
            }
            // rig-kaiju-2 (2026-11-14): a model re-exported with its own clips (a new clip, or its face atlases dropped)
            // also makes the committed catalog stale: rebuild once so tests see what a player build ships.
            // A painted model that is in the project but not in the committed catalog yet (the new Miner, the young kaiju).
            foreach (ModelSpec spec in ArtMapping.Models)
            {
                if (spec.BaseMap == null || cat.Find(spec.Key) != null || AssetDatabase.LoadAssetAtPath<GameObject>(spec.AssetPath) == null) continue;
                Debug.Log($"[ArtCatalog] {spec.Key} is new: rebuilding the catalog");
                ArtCatalogBuilder.Build();
                return;
            }
            if (ArtCatalogBuilder.ResultFiguresStale())
            {
                Debug.Log("[ArtCatalog] the results page's fighters changed: packing them again");
                ArtCatalogBuilder.BuildResultFigures();
            }
            foreach (ModelSpec spec in ArtMapping.Models)
            {
                if (!spec.Rigged || spec.ClipSource != null) continue;
                ArtEntry e = cat.Find(spec.Key);
                if (e == null) continue;
                int own = ArtCatalogBuilder.Clips(spec.AssetPath).Length;
                if (own > 0 && ((e.Clips?.Length ?? 0) != own || (e.Expressions?.Length ?? 0) != (spec.Expressions?.Length ?? 0)))
                {
                    Debug.Log($"[ArtCatalog] {spec.Key} clips or faces changed: rebuilding the catalog");
                    ArtCatalogBuilder.Build();
                    return;
                }
            }
            foreach (ModelSpec spec in ArtMapping.Models)
            {
                if (!spec.Rigged || spec.ClipSource == null) continue;
                ArtEntry e = cat.Find(spec.Key);
                AnimationClip c = e != null && e.Clips != null && e.Clips.Length > 0 ? e.Clips[0] : null;
                if (c == null || AssetDatabase.GetAssetPath(c) == spec.ClipSource) continue;
                if (AssetDatabase.LoadAllAssetsAtPath(spec.ClipSource).OfType<AnimationClip>().Any())
                {
                    Debug.Log($"[ArtCatalog] {spec.Key} plays {spec.ClipSource} now: rebuilding the catalog");
                    ArtCatalogBuilder.Build();
                }
                return;
            }
        }
    }

    /// <summary>Batch entry for tools/art-sync.sh: force re-import of every FBX under Assets/_Game/Art, then rebuild the catalog.</summary>
    public static class ArtSync
    {
        public static void Reimport()
        {
            try
            {
                ProjectSetup.Apply();
                string[] paths = AssetDatabase.FindAssets("t:Model", new[] { "Assets/_Game/Art" })
                    .Select(AssetDatabase.GUIDToAssetPath).Where(ArtImportPostprocessor.IsArt).OrderBy(p => p, StringComparer.Ordinal).ToArray();
                AssetDatabase.StartAssetEditing();
                try
                {
                    foreach (string p in paths) AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
                }
                finally
                {
                    AssetDatabase.StopAssetEditing();
                }
                AssetDatabase.Refresh();
                ArtCatalogBuilder.Build();
                AssetDatabase.SaveAssets();
                Debug.Log($"[ArtSync] re-imported {paths.Length} FBX file(s)");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }
    }
}
