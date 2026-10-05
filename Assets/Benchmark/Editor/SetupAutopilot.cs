using Unity.FPS.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Benchmark.Editor
{
    /// <summary>
    /// Adauga/configureaza Autopilot pe Player in MainScene, cu traseul validat in
    /// 03_Performance/scene_analysis3.log (pozitii reale din scena, nu inventate).
    /// Apelabil cu -executeMethod Benchmark.Editor.SetupAutopilot.Run
    /// </summary>
    public static class SetupAutopilot
    {
        static readonly Vector3[] k_WaypointPositions =
        {
            new Vector3(12.09f, 0.50f, 4.25f),
            new Vector3(12.09f, 0.50f, -5.75f),
            new Vector3(3.75f, 0.50f, -0.88f)
        };

        public static void Run()
        {
            string scenePath = "Assets/FPS/Scenes/MainScene.unity";
            var scene = EditorSceneManager.OpenScene(scenePath);

            var player = Object.FindObjectOfType<PlayerCharacterController>();
            if (player == null)
            {
                Debug.LogError("[SetupAutopilot] Nu gasesc PlayerCharacterController in MainScene.");
                EditorApplication.Exit(1);
                return;
            }

            // container pentru waypoint-uri, separat de restul ierarhiei originale
            var containerGo = GameObject.Find("AutopilotWaypoints");
            if (containerGo == null)
            {
                containerGo = new GameObject("AutopilotWaypoints");
            }
            else
            {
                for (int i = containerGo.transform.childCount - 1; i >= 0; i--)
                    Object.DestroyImmediate(containerGo.transform.GetChild(i).gameObject);
            }

            var autopilot = player.GetComponent<Autopilot>();
            if (autopilot == null)
                autopilot = player.gameObject.AddComponent<Autopilot>();

            autopilot.Waypoints.Clear();
            for (int i = 0; i < k_WaypointPositions.Length; i++)
            {
                var wpGo = new GameObject($"WP_{i}");
                wpGo.transform.SetParent(containerGo.transform);
                wpGo.transform.position = k_WaypointPositions[i];

                autopilot.Waypoints.Add(new AutopilotWaypoint
                {
                    Point = wpGo.transform,
                    FireWhileApproaching = true
                });
            }

            autopilot.LoopPath = true;
            autopilot.TurnSpeedDegPerSec = 180f;
            autopilot.ArrivalRadius = 1.5f;

            EditorUtility.SetDirty(player.gameObject);
            EditorUtility.SetDirty(containerGo);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log($"[SetupAutopilot] Autopilot configurat pe '{player.gameObject.name}' cu {autopilot.Waypoints.Count} waypoint-uri. Scena salvata.");
            EditorApplication.Exit(0);
        }
    }
}
