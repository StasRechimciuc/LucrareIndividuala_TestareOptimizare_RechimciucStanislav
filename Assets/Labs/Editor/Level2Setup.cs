using System.Linq;
using Unity.FPS.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Labs.Editor
{
    /// <summary>
    /// Adauga Nivelul 2: dupa victoria din MainScene se incarca SecondaryScene (scena existenta in proiect,
    /// nefolosita pana acum: 6 HoverBot, 1 Turret, Jetpack, Shotgun, Launcher). Victoria din nivelul 2 -> WinScene.
    /// -executeMethod Labs.Editor.Level2Setup.Run
    /// </summary>
    public static class Level2Setup
    {
        const string Main = "Assets/FPS/Scenes/MainScene.unity";
        const string Level2 = "Assets/FPS/Scenes/SecondaryScene.unity";

        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(Main);
            var gfm = Object.FindObjectOfType<GameFlowManager>(true);
            gfm.WinSceneName = "SecondaryScene";
            EditorUtility.SetDirty(gfm);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            var s2 = EditorSceneManager.OpenScene(Level2);
            var gfm2 = Object.FindObjectOfType<GameFlowManager>(true);
            Debug.Log($"[Level2Setup] Nivel 2: WinScene = {gfm2?.WinSceneName}, LoseScene = {gfm2?.LoseSceneName}");

            var list = EditorBuildSettings.scenes.ToList();
            if (!list.Any(s => s.path == Level2))
            {
                int idx = list.FindIndex(s => s.path == Main) + 1;
                list.Insert(idx, new EditorBuildSettingsScene(Level2, true));
                EditorBuildSettings.scenes = list.ToArray();
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[Level2Setup] MainScene WinSceneName = {gfm.WinSceneName}; scene in build: {string.Join(", ", EditorBuildSettings.scenes.Select(s => s.path))}");
            EditorApplication.Exit(0);
        }
    }
}
