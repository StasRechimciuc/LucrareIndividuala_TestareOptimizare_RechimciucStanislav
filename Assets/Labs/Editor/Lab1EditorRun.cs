using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Profiling;

namespace Labs.Editor
{
    /// <summary>
    /// Lab1: acelasi scenariu de benchmark (Autopilot + PerfRecorder), dar rulat in Editor (Play Mode),
    /// cu Profiler-ul pornit. Pornire din linia de comanda (fara -batchmode, Play Mode cere Editor cu fereastra):
    /// Unity.exe -projectPath 05_Project -lab1EditorRun -benchmark -benchOut "<dir>"
    /// La final salveaza captura Profiler (.data) in &lt;dir&gt; si inchide Editor-ul.
    /// </summary>
    [InitializeOnLoad]
    public static class Lab1EditorRun
    {
        const string Flag = "-lab1EditorRun";
        const string KeyStarted = "lab1_started";
        const string KeyProfiling = "lab1_profiling";
        const string KeyDone = "lab1_done";

        static Lab1EditorRun()
        {
            if (!Environment.GetCommandLineArgs().Contains(Flag))
                return;
            EditorApplication.update += Tick;
        }

        static string OutDir
        {
            get
            {
                var args = Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length - 1; i++)
                    if (args[i] == "-benchOut")
                        return args[i + 1];
                return null;
            }
        }

        static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            string outDir = OutDir;

            if (!SessionState.GetBool(KeyStarted, false))
            {
                SessionState.SetBool(KeyStarted, true);
                Directory.CreateDirectory(outDir);
                EditorSceneManager.OpenScene("Assets/FPS/Scenes/MainScene.unity");
                SetProfilerFrameCount(2000);
                Debug.Log("[Lab1EditorRun] Intru in Play Mode.");
                EditorApplication.isPlaying = true;
                return;
            }

            if (EditorApplication.isPlaying && !SessionState.GetBool(KeyProfiling, false))
            {
                SessionState.SetBool(KeyProfiling, true);
                ProfilerDriver.profileEditor = false;
                ProfilerDriver.enabled = true;
                Profiler.logFile = Path.Combine(outDir, "editor_run");
                Profiler.enableBinaryLog = true;
                Profiler.enabled = true;
                Debug.Log("[Lab1EditorRun] Profiler pornit.");
                return;
            }

            if (EditorApplication.isPlaying && !SessionState.GetBool(KeyDone, false)
                && File.Exists(Path.Combine(outDir, "summary.json")))
            {
                SessionState.SetBool(KeyDone, true);
                Profiler.enabled = false;
                Profiler.enableBinaryLog = false;
                Profiler.logFile = "";
                ProfilerDriver.enabled = false;
                string data = Path.Combine(outDir, "editor_run_last2000frames.data");
                ProfilerDriver.SaveProfile(data);
                Debug.Log($"[Lab1EditorRun] Captura salvata: {data}. Ies din Play Mode.");
                EditorApplication.isPlaying = false;
                return;
            }

            if (!EditorApplication.isPlaying && SessionState.GetBool(KeyDone, false))
            {
                EditorApplication.update -= Tick;
                Debug.Log("[Lab1EditorRun] Gata.");
                EditorApplication.Exit(0);
            }
        }

        static void SetProfilerFrameCount(int n)
        {
            try
            {
                var t = typeof(ProfilerDriver).Assembly.GetType("UnityEditor.Profiling.ProfilerUserSettings");
                var p = t?.GetProperty("frameCount", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                p?.SetValue(null, n);
                Debug.Log($"[Lab1EditorRun] Profiler frameCount = {p?.GetValue(null)}");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Lab1EditorRun] Nu am putut seta frameCount: {e.Message}");
            }
        }
    }
}
