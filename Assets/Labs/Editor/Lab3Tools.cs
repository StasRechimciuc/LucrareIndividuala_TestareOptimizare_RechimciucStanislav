using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Labs.Editor
{
    /// <summary>
    /// Lab3: statistici despre scena (randare, materiale, ierarhie) si despre setarile de import.
    /// -executeMethod Labs.Editor.Lab3Tools.Report -lab3Out "<fisier.md>"
    /// </summary>
    public static class Lab3Tools
    {
        const string ScenePath = "Assets/FPS/Scenes/MainScene.unity";

        public static void Report()
        {
            string outPath = Arg("-lab3Out");
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var sb = new StringBuilder();
            sb.AppendLine($"# Statistici scena `{ScenePath}`\n");

            var renderers = Object.FindObjectsOfType<Renderer>(true);
            var meshRenderers = renderers.OfType<MeshRenderer>().ToArray();
            var mats = renderers.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().ToArray();
            var shaders = mats.Select(m => m.shader).Distinct().ToArray();
            var meshes = meshRenderers.Select(r => r.GetComponent<MeshFilter>()?.sharedMesh).Where(m => m != null).Distinct().ToArray();
            long tris = meshRenderers.Sum(r => { var m = r.GetComponent<MeshFilter>()?.sharedMesh; return m == null ? 0 : (long)m.triangles.Length / 3; });
            long verts = meshRenderers.Sum(r => { var m = r.GetComponent<MeshFilter>()?.sharedMesh; return m == null ? 0 : (long)m.vertexCount; });
            int staticBatch = meshRenderers.Count(r => GameObjectUtility.AreStaticEditorFlagsSet(r.gameObject, StaticEditorFlags.BatchingStatic));
            int shadowCasters = renderers.Count(r => r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off);
            int instancing = mats.Count(m => m.enableInstancing);

            sb.AppendLine("| Indicator | Valoare |\n|---|---|");
            sb.AppendLine($"| Renderere (total / MeshRenderer) | {renderers.Length} / {meshRenderers.Length} |");
            sb.AppendLine($"| Materiale unice | {mats.Length} |");
            sb.AppendLine($"| Shadere unice | {shaders.Length} ({string.Join(", ", shaders.Select(s => s.name))}) |");
            sb.AppendLine($"| Mesh-uri unice | {meshes.Length} |");
            sb.AppendLine($"| Triunghiuri / vertecși în scenă (toate MeshRenderer) | {tris} / {verts} |");
            sb.AppendLine($"| MeshRenderer cu Batching Static | {staticBatch} |");
            sb.AppendLine($"| Renderere care aruncă umbre | {shadowCasters} |");
            sb.AppendLine($"| Materiale cu GPU Instancing | {instancing} |");

            var lights = Object.FindObjectsOfType<Light>(true);
            sb.AppendLine($"| Lumini | {lights.Length}: {string.Join("; ", lights.GroupBy(l => (l.type, l.shadows)).Select(g => $"{g.Count()}× {g.Key.type} shadows={g.Key.shadows}"))} |");

            // ierarhie
            var all = Object.FindObjectsOfType<Transform>(true);
            int maxDepth = all.Max(Depth);
            var emptyChains = all.Where(t => t.GetComponents<Component>().Length == 1 && t.childCount == 1 && t.parent != null).ToArray();
            sb.AppendLine($"| GameObject-uri | {all.Length} |");
            sb.AppendLine($"| Adâncime maximă ierarhie | {maxDepth} |");
            sb.AppendLine($"| GameObject-uri goale cu un singur copil (imbricare inutilă) | {emptyChains.Length} |");

            sb.AppendLine("\n## Rădăcini (root) și câte renderere au\n\n| Root | Renderere | Static | Rigidbody/Animator/scripturi care mișcă |\n|---|---|---|---|");
            foreach (var root in scene.GetRootGameObjects().OrderByDescending(g => g.GetComponentsInChildren<MeshRenderer>(true).Length))
            {
                var mr = root.GetComponentsInChildren<MeshRenderer>(true);
                int st = mr.Count(r => GameObjectUtility.AreStaticEditorFlagsSet(r.gameObject, StaticEditorFlags.BatchingStatic));
                int dyn = root.GetComponentsInChildren<Rigidbody>(true).Length + root.GetComponentsInChildren<Animator>(true).Length + root.GetComponentsInChildren<Animation>(true).Length;
                sb.AppendLine($"| {root.name} | {mr.Length} | {st} | {dyn} |");
            }

            sb.AppendLine("\n## Materiale cele mai folosite\n\n| Material | Shader | Renderere |\n|---|---|---|");
            foreach (var g in renderers.SelectMany(r => r.sharedMaterials).Where(m => m != null).GroupBy(m => m).OrderByDescending(g => g.Count()).Take(15))
                sb.AppendLine($"| {g.Key.name} | {g.Key.shader.name} | {g.Count()} |");

            // import settings
            var modelImporters = AssetDatabase.FindAssets("t:Model", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath).Select(p => AssetImporter.GetAtPath(p) as ModelImporter).Where(i => i != null).ToArray();
            var texImporters = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath).Select(p => AssetImporter.GetAtPath(p) as TextureImporter).Where(i => i != null).ToArray();
            sb.AppendLine("\n## Setări de import\n\n| Indicator | Valoare |\n|---|---|");
            sb.AppendLine($"| Modele (FBX) | {modelImporters.Length} |");
            sb.AppendLine($"| Modele cu Read/Write | {modelImporters.Count(i => i.isReadable)} |");
            sb.AppendLine($"| Modele fără Mesh Compression | {modelImporters.Count(i => i.meshCompression == ModelImporterMeshCompression.Off)} |");
            sb.AppendLine($"| Modele cu BlendShapes importate | {modelImporters.Count(i => i.importBlendShapes)} |");
            sb.AppendLine($"| Modele cu Rig (animationType != None) | {modelImporters.Count(i => i.animationType != ModelImporterAnimationType.None)} |");
            sb.AppendLine($"| Texturi | {texImporters.Length} |");
            sb.AppendLine($"| Texturi cu Read/Write | {texImporters.Count(i => i.isReadable)} |");
            sb.AppendLine($"| Texturi necomprimate | {texImporters.Count(i => i.textureCompression == TextureImporterCompression.Uncompressed)} |");
            sb.AppendLine($"| Texturi cu Max Size > 2048 | {texImporters.Count(i => i.maxTextureSize > 2048)} |");
            sb.AppendLine($"| Texturi cu mipmaps / cu Mipmap Streaming | {texImporters.Count(i => i.mipmapEnabled)} / {texImporters.Count(i => i.streamingMipmaps)} |");
            sb.AppendLine($"| Quality: Mipmap Streaming activ | {QualitySettings.streamingMipmapsActive} |");
            sb.AppendLine($"| Player: Static Batching (Standalone) | {GetStaticBatching()} |");

            File.WriteAllText(outPath, sb.ToString());
            Debug.Log($"[Lab3Tools] Raport scris: {outPath}");
            EditorApplication.Exit(0);
        }

        // ---------------- Pasul A: setari de import (mesh + texturi + mipmap streaming) ----------------
        public static void ApplyImport()
        {
            string outPath = Arg("-lab3Out");
            var log = new StringBuilder("# Lab3 pas A — modificări de import\n\n");

            // mesh-uri care trebuie sa ramana Read/Write: folosite de ParticleSystem (shape / render mode Mesh)
            var keepReadable = new HashSet<string>();
            var avatarUsers = new HashSet<string>();
            var prefabPaths = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).ToList();
            void Scan(GameObject root)
            {
                foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var sh = ps.shape;
                    if (sh.mesh != null) keepReadable.Add(AssetDatabase.GetAssetPath(sh.mesh));
                    if (sh.meshRenderer != null) keepReadable.Add(AssetDatabase.GetAssetPath(sh.meshRenderer.GetComponent<MeshFilter>()?.sharedMesh));
                    if (sh.skinnedMeshRenderer != null) keepReadable.Add(AssetDatabase.GetAssetPath(sh.skinnedMeshRenderer.sharedMesh));
                    var pr = ps.GetComponent<ParticleSystemRenderer>();
                    if (pr != null && pr.renderMode == ParticleSystemRenderMode.Mesh)
                    {
                        var arr = new Mesh[4];
                        int n = pr.GetMeshes(arr);
                        for (int i = 0; i < n; i++) if (arr[i] != null) keepReadable.Add(AssetDatabase.GetAssetPath(arr[i]));
                    }
                }
                foreach (var an in root.GetComponentsInChildren<Animator>(true))
                    if (an.avatar != null) avatarUsers.Add(AssetDatabase.GetAssetPath(an.avatar));
            }
            foreach (var p in prefabPaths) { var go = AssetDatabase.LoadAssetAtPath<GameObject>(p); if (go != null) Scan(go); }
            var scene = EditorSceneManager.OpenScene(ScenePath);
            foreach (var r in scene.GetRootGameObjects()) Scan(r);
            log.AppendLine($"Mesh-uri păstrate Read/Write (folosite de ParticleSystem): {string.Join(", ", keepReadable.Where(s => !string.IsNullOrEmpty(s)).Distinct())}\n");

            int rw = 0, comp = 0, bs = 0, rig = 0;
            foreach (var path in AssetDatabase.FindAssets("t:Model", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath))
            {
                if (!(AssetImporter.GetAtPath(path) is ModelImporter mi)) continue;
                var subs = AssetDatabase.LoadAllAssetsAtPath(path);
                bool changed = false;
                if (mi.isReadable && !keepReadable.Contains(path)) { mi.isReadable = false; rw++; changed = true; }
                if (mi.meshCompression == ModelImporterMeshCompression.Off) { mi.meshCompression = ModelImporterMeshCompression.Medium; comp++; changed = true; }
                bool hasBlendShapes = subs.OfType<Mesh>().Any(m => m.blendShapeCount > 0);
                if (mi.importBlendShapes && !hasBlendShapes) { mi.importBlendShapes = false; bs++; changed = true; }
                bool hasClips = subs.OfType<AnimationClip>().Any(c => !c.name.StartsWith("__preview__"));
                bool hasSkinned = subs.OfType<GameObject>().Any(g => g.GetComponentInChildren<SkinnedMeshRenderer>(true) != null);
                if (mi.animationType != ModelImporterAnimationType.None && !hasClips && !hasSkinned && !avatarUsers.Contains(path))
                { mi.animationType = ModelImporterAnimationType.None; rig++; changed = true; }
                if (changed) mi.SaveAndReimport();
            }
            log.AppendLine($"- Modele: Read/Write oprit la {rw}, Mesh Compression = Medium la {comp}, BlendShapes oprit la {bs} (fără blend shapes), Rig = None la {rig} (fără animații / skinning / Avatar folosit)");

            int tex = 0, stream = 0;
            foreach (var path in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath))
            {
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                bool changed = false;
                if (ti.maxTextureSize > 2048) { ti.maxTextureSize = 2048; tex++; changed = true; }
                if (ti.isReadable) { ti.isReadable = false; changed = true; }
                if (ti.mipmapEnabled && !ti.streamingMipmaps) { ti.streamingMipmaps = true; stream++; changed = true; }
                if (changed) ti.SaveAndReimport();
            }
            log.AppendLine($"- Texturi: Max Size 4096 → 2048 la {tex}, Mipmap Streaming activat la {stream} texturi cu mipmaps");

            var qs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            var levels = qs.FindProperty("m_QualitySettings");
            for (int i = 0; i < levels.arraySize; i++)
            {
                var l = levels.GetArrayElementAtIndex(i);
                l.FindPropertyRelative("streamingMipmapsActive").boolValue = true;
                l.FindPropertyRelative("streamingMipmapsMemoryBudget").floatValue = 512;
            }
            qs.ApplyModifiedPropertiesWithoutUndo();
            log.AppendLine("- Quality Settings: Texture Streaming (Mipmap Streaming) activ, buget 512 MB, pe toate nivelurile");

            AssetDatabase.SaveAssets();
            File.WriteAllText(outPath, log.ToString());
            Debug.Log("[Lab3Tools] ApplyImport gata");
            EditorApplication.Exit(0);
        }

        // ---------------- Pasul B: Static Batching pentru Standalone ----------------
        public static void ApplyStaticBatching()
        {
            var m = typeof(PlayerSettings).GetMethod("SetBatchingForPlatform", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            m.Invoke(null, new object[] { BuildTarget.StandaloneWindows64, 1, 0 });
            AssetDatabase.SaveAssets();
            Debug.Log($"[Lab3Tools] Static batching Standalone = {GetStaticBatching()}");
            EditorApplication.Exit(0);
        }

        // ---------------- Pasul C: ierarhie — elimina parintii goli cu un singur copil din Level ----------------
        public static void ApplyHierarchy()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var level = scene.GetRootGameObjects().First(g => g.name == "Level");
            int unpacked = 0;
            foreach (var t in level.GetComponentsInChildren<Transform>(true))
            {
                if (t == null) continue;
                var root = PrefabUtility.GetOutermostPrefabInstanceRoot(t.gameObject);
                if (root != null && PrefabUtility.IsPartOfPrefabInstance(root))
                { PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction); unpacked++; }
            }

            int depthBefore = level.GetComponentsInChildren<Transform>(true).Max(Depth);
            int removed = 0;
            bool any = true;
            while (any)
            {
                any = false;
                foreach (var t in level.GetComponentsInChildren<Transform>(true).ToArray())
                {
                    if (t == level.transform || t.childCount != 1 || t.GetComponents<Component>().Length != 1) continue;
                    var child = t.GetChild(0);
                    int idx = t.GetSiblingIndex();
                    child.SetParent(t.parent, true);
                    child.SetSiblingIndex(idx);
                    Object.DestroyImmediate(t.gameObject);
                    removed++;
                    any = true;
                }
            }
            int depthAfter = level.GetComponentsInChildren<Transform>(true).Max(Depth);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Lab3Tools] Ierarhie: prefab-uri despachetate {unpacked}, parinti goli eliminati {removed}, adancime Level {depthBefore} -> {depthAfter}");
            EditorApplication.Exit(0);
        }

        static bool GetStaticBatching()
        {
            var m = typeof(PlayerSettings).GetMethod("GetBatchingForPlatform", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            if (m == null) return false;
            var args = new object[] { BuildTarget.StandaloneWindows64, 0, 0 };
            m.Invoke(null, args);
            return (int)args[1] == 1;
        }

        static int Depth(Transform t)
        {
            int d = 0;
            while (t.parent != null) { d++; t = t.parent; }
            return d;
        }

        static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++)
                if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
