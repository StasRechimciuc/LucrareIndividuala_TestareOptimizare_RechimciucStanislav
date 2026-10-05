using UnityEditor;

namespace Benchmark.Editor
{
    /// <summary>Inregistreaza scenele FPS Microgame in Build Settings, daca lipsesc.</summary>
    public static class SetupBuildSettings
    {
        public static void Run()
        {
            // MainScene e pe indexul 0 in mod deliberat: build-urile de benchmark trebuie sa porneasca
            // direct in gameplay, nu in IntroMenu, ca masurarea sa nu includa timpul din meniu.
            var scenes = new[]
            {
                "Assets/FPS/Scenes/MainScene.unity",
                "Assets/FPS/Scenes/WinScene.unity",
                "Assets/FPS/Scenes/LoseScene.unity",
                "Assets/FPS/Scenes/IntroMenu.unity"
            };

            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>();
            foreach (var s in scenes)
                list.Add(new EditorBuildSettingsScene(s, true));

            EditorBuildSettings.scenes = list.ToArray();
            UnityEngine.Debug.Log($"[SetupBuildSettings] {list.Count} scene inregistrate in Build Settings.");
            EditorApplication.Exit(0);
        }
    }
}
