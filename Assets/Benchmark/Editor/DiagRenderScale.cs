using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Benchmark.Editor
{
    /// <summary>
    /// Build de diagnostic temporar: seteaza Render Scale la 50% pe URP Asset, apoi restaureaza
    /// valoarea originala. Folosit o singura data pentru a confirma daca scenariul e GPU-bound
    /// (daca GPU time scade puternic la jumatate de rezolutie randata). NU se pastreaza in proiect.
    /// -executeMethod Benchmark.Editor.DiagRenderScale.BuildWithHalfRenderScale
    /// </summary>
    public static class DiagRenderScale
    {
        const string AssetPath = "Assets/Rendering/Default_PipelineAsset.asset";

        public static void BuildWithHalfRenderScale()
        {
            var urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetPath);
            float original = urpAsset.renderScale;
            urpAsset.renderScale = 0.5f;
            EditorUtility.SetDirty(urpAsset);
            AssetDatabase.SaveAssets();

            bool ok;
            try
            {
                ok = BuildScript.BuildInternal();
            }
            finally
            {
                urpAsset.renderScale = original;
                EditorUtility.SetDirty(urpAsset);
                AssetDatabase.SaveAssets();
            }

            EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
