using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using CriticalMass.Runtime.Game;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace CriticalMass.Editor
{
    /// <summary>
    /// Command-line player builds. Run with:
    /// Unity -batchmode -quit -projectPath . -executeMethod CriticalMass.Editor.Build.MacOS
    /// Every failure path exits the editor with a non-zero code.
    /// DG-05: every player carries a version stamp (BuildInfo: bundleVersion.commitCount, short commit, dirty flag, UTC
    /// time), written to Assets/_Game/Resources/BuildInfo.txt for the length of the build and deleted after it, so the
    /// tree stays clean. Command-line options after -executeMethod: -buildOutput PATH (relative to the project; default
    /// below), -demoBuild (the paid demo's short menus) and -development (a development player: profiler markers for the F3 overlay and the autoplay report).
    /// </summary>
    public static class Build
    {
        public const string DefaultMacOutput = "Builds/macOS/CriticalMass.app";
        public const string DefaultWindowsOutput = "Builds/Windows/CriticalMass.exe";
        public const string StampAssetPath = "Assets/_Game/Resources/" + BuildInfo.ResourcePath + ".txt";

        public static void MacOS() => Run(BuildTarget.StandaloneOSX, DefaultMacOutput);

        public static void Windows() => Run(BuildTarget.StandaloneWindows64, DefaultWindowsOutput);

        /// <summary>The value after flag on the command line, or null.</summary>
        static string Arg(string flag)
        {
            string[] a = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < a.Length; i++)
                if (string.Equals(a[i], flag, StringComparison.OrdinalIgnoreCase)) return a[i + 1];
            return null;
        }

        /// <summary>A 7-character commit id from a full or short SHA, or null.</summary>
        internal static string Short(string sha)
        {
            if (string.IsNullOrEmpty(sha)) return null;
            sha = sha.Trim();
            if (sha.Length < 7 || !sha.All(Uri.IsHexDigit)) return null;
            return sha.Substring(0, 7).ToLowerInvariant();
        }

        /// <summary>A non-negative whole number as text, or null.</summary>
        internal static string Number(string v) =>
            int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n >= 0 ? n.ToString(CultureInfo.InvariantCulture) : null;

        static bool Flag(string flag) =>
            Environment.GetCommandLineArgs().Any(x => string.Equals(x, flag, StringComparison.OrdinalIgnoreCase));

        static string Git(string root, string args)
        {
            try
            {
                var psi = new ProcessStartInfo("git", args)
                {
                    WorkingDirectory = root,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
                using (Process p = Process.Start(psi))
                {
                    string o = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(10000);
                    return p.ExitCode == 0 ? o.Trim() : null;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Writes the BuildInfo stamp for this build (deleted again by DeleteStamp).</summary>
        internal static void WriteStamp(BuildTarget target, bool development)
        {
            string root = Directory.GetParent(Application.dataPath).FullName;
            // polish-audit-1: inside the CI build container git can fail (another user owns the checkout, or a shallow
            // clone), and the CI player showed "v1.0.0 (unknown)" on the title. -buildCommit SHA and -buildCount N (the
            // workflow passes both) are used when git gives nothing.
            string commit = Git(root, "rev-parse --short=7 HEAD") ?? Short(Arg("-buildCommit")) ?? "unknown";
            string count = Git(root, "rev-list --count HEAD") ?? Number(Arg("-buildCount")) ?? "0";
            string status = Git(root, "status --porcelain --untracked-files=no");
            bool dirty = !string.IsNullOrEmpty(status);
            string version = PlayerSettings.bundleVersion + "." + count;
            string stamp = BuildInfo.Serialize(version, commit, dirty,
                DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture), target.ToString(), development, Flag("-demoBuild"));
            File.WriteAllText(Path.Combine(root, StampAssetPath), stamp);
            AssetDatabase.ImportAsset(StampAssetPath, ImportAssetOptions.ForceSynchronousImport);
            Debug.Log($"[CriticalMass.Build] stamp {BuildInfo.Format(version, commit + (dirty ? "+dirty" : ""), development)}");
        }

        internal static void DeleteStamp()
        {
            if (AssetDatabase.LoadAssetAtPath<TextAsset>(StampAssetPath) != null) AssetDatabase.DeleteAsset(StampAssetPath);
            string root = Directory.GetParent(Application.dataPath).FullName;
            foreach (string f in new[] { StampAssetPath, StampAssetPath + ".meta" })
                if (File.Exists(Path.Combine(root, f))) File.Delete(Path.Combine(root, f));
        }

        static void Run(BuildTarget target, string defaultOutput)
        {
            string outputPath = Arg("-buildOutput") ?? defaultOutput;
            bool development = Flag("-development");
            try
            {
                // rigs-2 (2026-11-13): the player ships the art catalog as the ArtMapping specs say now (a class's
                // ClipSource can point at its own baked clip pack); idempotent, an unchanged catalog is not re-saved.
                Art.ArtCatalogBuilder.Build();
                var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
                if (scenes.Length == 0)
                {
                    Fail(2, "no enabled scenes in Build Settings");
                    return;
                }

                var group = BuildPipeline.GetBuildTargetGroup(target);
                if (!BuildPipeline.IsBuildTargetSupported(group, target))
                {
                    Fail(3, $"build target {target} is not installed in this editor");
                    return;
                }

                var options = new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = outputPath,
                    target = target,
                    targetGroup = group,
                    options = development ? BuildOptions.Development : BuildOptions.None,
                };

                // -demoBuild adds CM_DEMO_BUILD (Runtime/Demo/DemoBuild.cs) for this player only; ProjectSettings stay untouched.
                if (Flag("-demoBuild"))
                {
                    options.extraScriptingDefines = new[] { "CM_DEMO_BUILD" };
                    Debug.Log("[CriticalMass.Build] -demoBuild: extra scripting define CM_DEMO_BUILD for this build");
                }

                WriteStamp(target, development);
                BuildReport report;
                try
                {
                    report = BuildPipeline.BuildPlayer(options);
                }
                finally
                {
                    DeleteStamp();
                }
                BuildSummary summary = report.summary;
                Debug.Log($"[CriticalMass.Build] target={target} result={summary.result} " +
                          $"errors={summary.totalErrors} sizeBytes={summary.totalSize} seconds={summary.totalTime.TotalSeconds:F0} " +
                          $"development={development} output={summary.outputPath}");

                if (summary.result == BuildResult.Succeeded) LogSizes(report);
                if (summary.result != BuildResult.Succeeded)
                {
                    Fail(1, $"build result {summary.result}");
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Fail(1, "exception during build");
            }
        }

        /// <summary>
        /// perf/start-hitch-1: the Mac build carries 817 MB in resources.assets.resS (1.0 GB app), and the first launch of
        /// a freshly copied app sat about 6 s at zero CPU before the engine started (the system checking the bundle).
        /// One line per packed file and the 25 largest assets name what makes it big.
        /// </summary>
        static void LogSizes(BuildReport report)
        {
            try
            {
                var all = report.packedAssets.SelectMany(f => f.contents.Select(c => (file: Path.GetFileName(f.shortPath), c))).ToList();
                foreach (var g in all.GroupBy(x => x.file).OrderByDescending(g => g.Sum(x => (long)x.c.packedSize)))
                    Debug.Log($"[CriticalMass.Build] size {g.Key}: {g.Sum(x => (long)x.c.packedSize) / 1048576.0:F1} MB in {g.Count()} objects");
                foreach (var t in all.GroupBy(x => x.c.type != null ? x.c.type.Name : "?").OrderByDescending(g => g.Sum(x => (long)x.c.packedSize)).Take(8))
                    Debug.Log($"[CriticalMass.Build] size type {t.Key}: {t.Sum(x => (long)x.c.packedSize) / 1048576.0:F1} MB in {t.Count()} objects");
                foreach (var a in all.GroupBy(x => x.c.sourceAssetPath).Select(g => (path: g.Key, size: g.Sum(x => (long)x.c.packedSize)))
                             .OrderByDescending(a => a.size).Take(25))
                    Debug.Log($"[CriticalMass.Build] size asset {a.size / 1048576.0:F1} MB {a.path}");
            }
            catch (Exception e)
            {
                Debug.Log($"[CriticalMass.Build] size breakdown skipped: {e.Message}");
            }
        }

        static void Fail(int code, string reason)
        {
            Debug.LogError($"[CriticalMass.Build] FAILED ({code}): {reason}");
            EditorApplication.Exit(code);
        }
    }
}
