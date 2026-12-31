using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace CriticalMass.Editor
{
    /// <summary>
    /// The living-room console build (a Universal Windows Platform project: IL2CPP, x64, D3D window). Everything here is set in
    /// the build machine's own copy of the project and never saved to the repository, so the Windows and Mac players do not
    /// change. This file knows nothing about the game: the tiny proof project (tools/console/probe) uses the same file.
    /// The workflow .github/workflows/console-build.yml calls it; tools/console has the rest.
    /// </summary>
    public static class ConsoleBuild
    {
        public const string Tag = "[CM.Console]";
        const string PlatformName = "Windows Store Apps";

        public static string Arg(string flag, string fallback)
        {
            string[] a = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < a.Length; i++)
                if (string.Equals(a[i], flag, StringComparison.OrdinalIgnoreCase)) return a[i + 1];
            return fallback;
        }

        /// <summary>The player settings of this platform. Prints what Unity accepted: the graphics APIs above all.</summary>
        public static void Configure(string displayName, string packageName, string lowPipelineAsset)
        {
            NamedBuildTarget wsa = NamedBuildTarget.WindowsStoreApps;
            PlayerSettings.productName = displayName;
            PlayerSettings.SetScriptingBackend(wsa, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetIl2CppCompilerConfiguration(wsa, Il2CppCompilerConfiguration.Master);
            PlayerSettings.SetManagedStrippingLevel(wsa, ManagedStrippingLevel.Minimal);
            PlayerSettings.SetApiCompatibilityLevel(wsa, PlayerSettings.GetApiCompatibilityLevel(NamedBuildTarget.Standalone));
            // The same symbols as the PC players, or the simulation would be another one.
            PlayerSettings.SetScriptingDefineSymbols(wsa, PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Standalone));

            PlayerSettings.WSA.packageName = packageName;
            PlayerSettings.WSA.applicationDescription = displayName;
            PlayerSettings.WSA.tileShortName = displayName;
            string count = Arg("-buildCount", "0");
            int.TryParse(count, out int n);
            // The fourth number of a package version is kept for the store; a higher number installs over a lower one.
            PlayerSettings.WSA.packageVersion = new Version(1, n / 60000, n % 60000, 0);
            foreach (PlayerSettings.WSACapability c in Enum.GetValues(typeof(PlayerSettings.WSACapability)))
                PlayerSettings.WSA.SetCapability(c, false);   // solo play needs none
            foreach (PlayerSettings.WSATargetFamily f in Enum.GetValues(typeof(PlayerSettings.WSATargetFamily)))
                PlayerSettings.WSA.SetTargetDeviceFamily(f, false);   // none ticked = Windows.Universal: the console and a PC

            EditorUserBuildSettings.wsaUWPBuildType = WSAUWPBuildType.D3D;
            GraphicsApis();
            LowPictures(lowPipelineAsset);
            Print(typeof(EditorUserBuildSettings), "wsa");
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = asm.GetType("UnityEditor.UWP.UserBuildSettings") ?? asm.GetType("UnityEditor.WSA.UserBuildSettings");
                if (t != null) Print(t, "");
            }
            AssetDatabase.SaveAssets();
        }

        static void GraphicsApis()
        {
            MethodInfo supported = typeof(PlayerSettings).GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                .FirstOrDefault(m => m.Name == "GetSupportedGraphicsAPIs" && m.GetParameters().Length == 1);
            try
            {
                if (supported?.Invoke(null, new object[] { BuildTarget.WSAPlayer }) is GraphicsDeviceType[] all)
                    Debug.Log($"{Tag} Unity {Application.unityVersion} supports these graphics APIs for this platform: {string.Join(", ", all)}");
            }
            catch (Exception e) { Debug.Log($"{Tag} supported graphics APIs could not be read: {e.Message}"); }
            Debug.Log($"{Tag} graphics APIs by default: {string.Join(", ", PlayerSettings.GetGraphicsAPIs(BuildTarget.WSAPlayer))}");
            var want = Arg("-consoleApis", "Direct3D12,Direct3D11").Split(',')
                .Select(x => (GraphicsDeviceType)Enum.Parse(typeof(GraphicsDeviceType), x)).ToArray();
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.WSAPlayer, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.WSAPlayer, want);
            Debug.Log($"{Tag} graphics APIs asked for: {string.Join(", ", want)}; Unity keeps: {string.Join(", ", PlayerSettings.GetGraphicsAPIs(BuildTarget.WSAPlayer))}");
        }

        /// <summary>
        /// Low pictures from the first frame, and no level above Medium in the package: those use the Forward+ renderer, Low and
        /// Medium the Forward one.
        /// </summary>
        static void LowPictures(string lowPipelineAsset)
        {
            var low = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(lowPipelineAsset);
            if (low == null) throw new BuildFailedException($"no pipeline asset at {lowPipelineAsset}");
            GraphicsSettings.defaultRenderPipeline = low;
            string[] names = QualitySettings.names;
            int lowLevel = Array.IndexOf(names, "Low"), medium = Array.IndexOf(names, "Medium");
            var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            SerializedProperty levels = so.FindProperty("m_QualitySettings");
            for (int i = medium + 1; i < levels.arraySize; i++)
            {
                SerializedProperty not = levels.GetArrayElementAtIndex(i).FindPropertyRelative("excludedTargetPlatforms");
                not.InsertArrayElementAtIndex(not.arraySize);
                not.GetArrayElementAtIndex(not.arraySize - 1).stringValue = PlatformName;
            }
            SerializedProperty map = so.FindProperty("m_PerPlatformDefaultQuality");
            bool set = false;
            for (int i = 0; i < map.arraySize; i++)
            {
                SerializedProperty pair = map.GetArrayElementAtIndex(i);
                if (pair.FindPropertyRelative("first").stringValue != PlatformName) continue;
                pair.FindPropertyRelative("second").intValue = lowLevel;
                set = true;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            QualitySettings.SetQualityLevel(lowLevel, false);
            Debug.Log($"{Tag} default picture level: {names[lowLevel]} ({(set ? "set" : "NOT set: no entry for this platform")}); in the package: " +
                      string.Join(", ", names.Take(medium + 1)));
        }

        static void Print(Type t, string prefix)
        {
            foreach (PropertyInfo p in t.GetProperties(BindingFlags.Static | BindingFlags.Public))
            {
                if (!p.Name.StartsWith(prefix, StringComparison.Ordinal) || !p.CanRead) continue;
                try { Debug.Log($"{Tag} {t.Name}.{p.Name} = {p.GetValue(null)}"); }
                catch (Exception) { /* a setting this Unity no longer answers for */ }
            }
        }

        /// <summary>Writes the Visual Studio project. Exits the editor with a code above 0 when it fails.</summary>
        public static void Export(string[] scenes, string output, string[] defines)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WSA, BuildTarget.WSAPlayer))
                throw new BuildFailedException("this editor has no Universal Windows Platform support");
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = output,
                target = BuildTarget.WSAPlayer,
                targetGroup = BuildTargetGroup.WSA,
                options = BuildOptions.None,
                extraScriptingDefines = defines ?? Array.Empty<string>(),
            });
            BuildSummary s = report.summary;
            Debug.Log($"{Tag} export result={s.result} errors={s.totalErrors} seconds={s.totalTime.TotalSeconds:F0} output={Path.GetFullPath(output)}");
            if (s.result != BuildResult.Succeeded) throw new BuildFailedException($"export result {s.result}");
        }

        /// <summary>Runs a build step; any exception ends the editor with code 1 and its text in the log.</summary>
        public static void Guard(Action step)
        {
            try { step(); }
            catch (Exception e)
            {
                Debug.LogException(e);
                Debug.LogError($"{Tag} FAILED: {e.Message}");
                EditorApplication.Exit(1);
            }
        }
    }
}
