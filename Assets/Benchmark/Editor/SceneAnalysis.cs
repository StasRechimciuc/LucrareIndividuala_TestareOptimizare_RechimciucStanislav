using System.Linq;
using Unity.FPS.AI;
using Unity.FPS.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Benchmark.Editor
{
    /// <summary>
    /// Utilitar de analiza, folosit o singura data pentru a gasi pozitiile reale ale inamicilor
    /// si a jucatorului in MainScene, ca baza pentru traseul Autopilot (nu valori inventate).
    /// Apelabil cu -executeMethod Benchmark.Editor.SceneAnalysis.LogPositions
    /// </summary>
    public static class SceneAnalysis
    {
        public static void LogPositions()
        {
            LogPositionsForScene("Assets/FPS/Scenes/MainScene.unity");
            LogPositionsForScene("Assets/FPS/Scenes/SecondaryScene.unity");
            EditorApplication.Exit(0);
        }

        static void LogPositionsForScene(string scenePath)
        {
            Debug.Log($"[SceneAnalysis] === {scenePath} ===");
            EditorSceneManager.OpenScene(scenePath);

            var enemies = Object.FindObjectsOfType<EnemyController>();
            Debug.Log($"[SceneAnalysis] Inamici gasiti: {enemies.Length}");
            foreach (var e in enemies.OrderBy(x => x.name))
            {
                Vector3 p = e.transform.position;
                Debug.Log($"[SceneAnalysis] Enemy '{e.gameObject.name}' pos=({p.x:F2},{p.y:F2},{p.z:F2})");
            }

            var patrolPaths = Object.FindObjectsOfType<PatrolPath>();
            Debug.Log($"[SceneAnalysis] PatrolPath gasite: {patrolPaths.Length}");
            foreach (var pp in patrolPaths)
            {
                Debug.Log($"[SceneAnalysis] PatrolPath '{pp.gameObject.name}' la pos=({pp.transform.position.x:F2},{pp.transform.position.y:F2},{pp.transform.position.z:F2}), waypoints copii={pp.transform.childCount}");
                for (int i = 0; i < pp.transform.childCount; i++)
                {
                    Transform c = pp.transform.GetChild(i);
                    Debug.Log($"[SceneAnalysis]   waypoint[{i}] '{c.name}' worldPos=({c.position.x:F2},{c.position.y:F2},{c.position.z:F2})");
                }
            }

            var player = Object.FindObjectOfType<PlayerCharacterController>();
            if (player != null)
            {
                Vector3 p = player.transform.position;
                Debug.Log($"[SceneAnalysis] Player start pos=({p.x:F2},{p.y:F2},{p.z:F2})");
            }
            else
            {
                Debug.Log("[SceneAnalysis] Nu am gasit PlayerCharacterController in scena.");
            }
        }
    }
}
