using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;

namespace Labs.Editor
{
    /// <summary>
    /// Citeste o captura Profiler (.raw sau .data) si exporta, pe Main Thread:
    ///  - timpul mediu pe cadru al fiecarui marker (cale ierarhica, adancime limitata)
    ///  - GC.Alloc atribuit metodei parinte (cine aloca memorie)
    /// Apel: Unity.exe -batchmode -projectPath 05_Project -executeMethod Labs.Editor.ProfilerExport.Run
    ///        -profIn "<fisier>" -profOut "<prefix>" [-lastFrames N] [-maxDepth D]
    /// </summary>
    public static class ProfilerExport
    {
        class Stat
        {
            public double TotalMs, SelfMs, GcBytes, Calls;
            public int Depth;
        }

        public static void Run()
        {
            var args = Environment.GetCommandLineArgs();
            string input = Arg(args, "-profIn");
            string outPrefix = Arg(args, "-profOut");
            int lastFrames = int.Parse(Arg(args, "-lastFrames") ?? "0");
            int maxDepth = int.Parse(Arg(args, "-maxDepth") ?? "6");

            try
            {
                var t = typeof(ProfilerDriver).Assembly.GetType("UnityEditor.Profiling.ProfilerUserSettings");
                var p = t?.GetProperty("frameCount", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                p?.SetValue(null, 2000);
                Debug.Log($"[ProfilerExport] frameCount = {p?.GetValue(null)}");
            }
            catch (Exception e) { Debug.LogWarning(e.Message); }

            if (!ProfilerDriver.LoadProfile(input, false))
            {
                Debug.LogError($"[ProfilerExport] Nu pot incarca {input}");
                EditorApplication.Exit(1);
                return;
            }

            int first = ProfilerDriver.firstFrameIndex;
            int last = ProfilerDriver.lastFrameIndex;
            last -= 5; // ultimele cadre = scriere CSV + inchidere, nu fac parte din scenariu
            if (lastFrames > 0)
                first = Math.Max(first, last - lastFrames + 1);
            Debug.Log($"[ProfilerExport] {input}: cadre {first}..{last}");

            var stats = new Dictionary<string, Stat>();
            var gcByParent = new Dictionary<string, Stat>();
            var children = new List<int>();
            var frameRows = new StringBuilder("frame,frame_ms,gc_bytes\n");
            int frames = 0;
            double frameMsSum = 0;

            for (int f = first; f <= last; f++)
            {
                using (var view = ProfilerDriver.GetHierarchyFrameDataView(f, 0,
                           HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName,
                           HierarchyFrameDataView.columnTotalTime, false))
                {
                    if (view == null || !view.valid)
                        continue;
                    frames++;
                    frameMsSum += view.frameTimeMs;
                    double frameGc = 0;

                    var stack = new Stack<(int id, string path, int depth)>();
                    stack.Push((view.GetRootItemID(), "", 0));
                    while (stack.Count > 0)
                    {
                        var (id, path, depth) = stack.Pop();
                        children.Clear();
                        view.GetItemChildren(id, children);
                        foreach (int c in children)
                        {
                            string name = view.GetItemName(c);
                            string p = path.Length == 0 ? name : path + " / " + name;
                            double total = view.GetItemColumnDataAsDouble(c, HierarchyFrameDataView.columnTotalTime);
                            double self = view.GetItemColumnDataAsDouble(c, HierarchyFrameDataView.columnSelfTime);
                            double gc = view.GetItemColumnDataAsDouble(c, HierarchyFrameDataView.columnGcMemory);
                            double calls = view.GetItemColumnDataAsDouble(c, HierarchyFrameDataView.columnCalls);

                            if (name == "GC.Alloc")
                            {
                                frameGc += gc;
                                string parent = path.Length == 0 ? "(root)" : path;
                                if (!gcByParent.TryGetValue(parent, out var g))
                                    gcByParent[parent] = g = new Stat { Depth = depth };
                                g.GcBytes += gc;
                                g.Calls += calls;
                                continue;
                            }

                            if (depth < maxDepth)
                            {
                                if (!stats.TryGetValue(p, out var s))
                                    stats[p] = s = new Stat { Depth = depth + 1 };
                                s.TotalMs += total;
                                s.SelfMs += self;
                                s.GcBytes += gc;
                                s.Calls += calls;
                            }

                            stack.Push((c, p, depth + 1));
                        }
                    }

                    frameRows.Append(f).Append(',')
                        .Append(view.frameTimeMs.ToString("F3", CultureInfo.InvariantCulture)).Append(',')
                        .Append(frameGc.ToString("F0", CultureInfo.InvariantCulture)).Append('\n');
                }
            }

            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder("depth,avg_total_ms,avg_self_ms,avg_gc_bytes,avg_calls,path\n");
            foreach (var kv in stats.OrderByDescending(k => k.Value.TotalMs).Take(400))
                sb.Append(kv.Value.Depth).Append(',')
                  .Append((kv.Value.TotalMs / frames).ToString("F4", inv)).Append(',')
                  .Append((kv.Value.SelfMs / frames).ToString("F4", inv)).Append(',')
                  .Append((kv.Value.GcBytes / frames).ToString("F1", inv)).Append(',')
                  .Append((kv.Value.Calls / frames).ToString("F2", inv)).Append(",\"")
                  .Append(kv.Key.Replace("\"", "'")).Append("\"\n");
            File.WriteAllText(outPrefix + "_markers.csv", sb.ToString());

            var gb = new StringBuilder("avg_gc_bytes_per_frame,avg_alloc_calls_per_frame,allocating_method_path\n");
            foreach (var kv in gcByParent.OrderByDescending(k => k.Value.GcBytes))
                gb.Append((kv.Value.GcBytes / frames).ToString("F1", inv)).Append(',')
                  .Append((kv.Value.Calls / frames).ToString("F2", inv)).Append(",\"")
                  .Append(kv.Key.Replace("\"", "'")).Append("\"\n");
            File.WriteAllText(outPrefix + "_gcalloc.csv", gb.ToString());
            File.WriteAllText(outPrefix + "_frames.csv", frameRows.ToString());

            Debug.Log($"[ProfilerExport] Gata: {frames} cadre, frame avg {frameMsSum / Math.Max(1, frames):F3} ms -> {outPrefix}_*.csv");
            EditorApplication.Exit(0);
        }

        static string Arg(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name)
                    return args[i + 1];
            return null;
        }
    }
}
