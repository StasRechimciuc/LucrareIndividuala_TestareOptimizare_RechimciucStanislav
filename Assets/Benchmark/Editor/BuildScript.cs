using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Benchmark.Editor
{
    /// <summary>
    /// Build Development Windows x64 al scenei principale, apelabil din linia de comanda cu
    /// -executeMethod Benchmark.Editor.BuildScript.Build -bundleVersion 0.1.0 -buildLabel baseline
    /// Scrie in 04_Builds/&lt;eticheta&gt;/
    /// </summary>
    public static class BuildScript
    {
        public static void Build()
        {
            bool ok = BuildInternal();
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>Construieste fara sa inchida procesul Editor-ului; folosit si de build-urile de diagnostic.</summary>
        public static bool BuildInternal()
        {
            string[] args = Environment.GetCommandLineArgs();
            string bundleVersion = GetArgValue(args, "-bundleVersion") ?? PlayerSettings.bundleVersion;
            string label = GetArgValue(args, "-buildLabel") ?? "build";

            PlayerSettings.bundleVersion = bundleVersion;

            // Activeaza Frame Timing Stats daca API-ul e disponibil in aceasta versiune de Unity.
            TryEnableFrameTimingStats();

            string[] scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled)
                .Select(s => s.path)
                .ToArray();

            if (scenes.Length == 0)
            {
                Debug.LogError("[BuildScript] Nicio scena activa in Build Settings. Adauga MainScene (si celelalte) in Build Settings inainte de build.");
                return false;
            }

            // Proiectul e in 05_Project/, deliverables sunt in parintele lui.
            string projectRoot = Directory.GetParent(Application.dataPath).FullName; // .../05_Project
            string deliverablesRoot = Directory.GetParent(projectRoot).FullName; // .../LucrareIndividuala...
            string outDir = Path.Combine(deliverablesRoot, "04_Builds", label);
            Directory.CreateDirectory(outDir);
            string exePath = Path.Combine(outDir, "FPSMicrogame.exe");

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            };

            Debug.Log($"[BuildScript] Build '{label}' v{bundleVersion} -> {exePath}");
            var report = BuildPipeline.BuildPlayer(options);

            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                Debug.LogError($"[BuildScript] Build esuat: {report.summary.result}");
                return false;
            }

            Debug.Log($"[BuildScript] Build reusit: {report.summary.totalSize} bytes, {report.summary.totalTime}");
            return true;
        }

        static void TryEnableFrameTimingStats()
        {
            try
            {
                var prop = typeof(PlayerSettings).GetProperty("enableFrameTimingStats",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (prop != null && prop.CanWrite)
                {
                    prop.SetValue(null, true);
                    Debug.Log("[BuildScript] PlayerSettings.enableFrameTimingStats = true");
                }
                else
                {
                    Debug.LogWarning("[BuildScript] enableFrameTimingStats nu e disponibil prin API in aceasta versiune de Unity. Verifica manual Player Settings > Other Settings > Frame Timing Stats.");
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[BuildScript] Nu am putut seta Frame Timing Stats automat: {e.Message}. Verifica manual in Player Settings.");
            }
        }

        static string GetArgValue(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == name)
                    return args[i + 1];
            }

            return null;
        }
    }
}
