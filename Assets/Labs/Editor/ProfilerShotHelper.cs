using System;
using System.IO;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;

namespace Labs.Editor
{
    /// <summary>
    /// Ajutor pentru capturile de ecran din laburi: Editor-ul deschis citeste comenzi din Temp/lab_cmd.txt
    /// (format: cale|offsetCadru|modul|markerDeSelectat) si incarca captura in fereastra Profiler.
    /// Screenshot-ul se face apoi din afara (captura reala a ferestrei).
    /// </summary>
    [InitializeOnLoad]
    public static class ProfilerShotHelper
    {
        const string CmdFile = "Temp/lab_cmd.txt";
        const string LogFile = "Temp/lab_cmd_result.txt";

        static ProfilerShotHelper()
        {
            EditorApplication.update += Poll;
        }

        static void Poll()
        {
            if (!File.Exists(CmdFile)) return;
            string cmd = File.ReadAllText(CmdFile).Trim();
            File.Delete(CmdFile);
            string result;
            try { result = Execute(cmd); }
            catch (Exception e) { result = "EROARE: " + e; }
            File.WriteAllText(LogFile, result);
        }

        static string Execute(string cmd)
        {
            var p = cmd.Split('|');
            string path = p[0];
            int offset = int.Parse(p[1]);
            string module = p[2];
            string marker = p.Length > 3 ? p[3] : "";

            var w = EditorWindow.GetWindow<ProfilerWindow>();
            var res = Screen.currentResolution;
            w.position = new Rect(0, 30, res.width / EditorGUIUtility.pixelsPerPoint, (res.height - 80) / EditorGUIUtility.pixelsPerPoint);
            w.Focus();

            if (!ProfilerDriver.LoadProfile(path, false)) return "nu pot incarca " + path;
            long frame = ProfilerDriver.firstFrameIndex + offset;
            if (frame > ProfilerDriver.lastFrameIndex) frame = ProfilerDriver.lastFrameIndex - 5;

            string modInfo = SelectModule(w, module == "render" ? "Rendering" : "CPU");
            w.selectedFrameIndex = frame;

            string sel = "";
            if (!string.IsNullOrEmpty(marker))
            {
                using (var raw = ProfilerDriver.GetRawFrameDataView((int)frame, 0))
                {
                    for (int i = 0; i < raw.sampleCount; i++)
                    {
                        if (raw.GetSampleName(i) != marker) continue;
                        var ctrl = w.GetFrameTimeViewSampleSelectionController(ProfilerWindow.cpuModuleIdentifier);
                        ctrl.SetSelection(new ProfilerTimeSampleSelection(frame, raw.threadGroupName, raw.threadName, raw.threadId, i, marker));
                        sel = $" selectat {marker} (sample {i})";
                        break;
                    }
                }
            }

            w.Repaint();
            return $"OK cadru {frame} ({ProfilerDriver.firstFrameIndex}..{ProfilerDriver.lastFrameIndex}) {modInfo}{sel}";
        }

        static string SelectModule(ProfilerWindow w, string nameStart)
        {
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            var t = typeof(ProfilerWindow);
            var field = t.GetField("m_AllModules", F) ?? t.GetField("m_ProfilerModules", F);
            var list = field?.GetValue(w) as System.Collections.IEnumerable;
            if (list == null) return "fara lista module; campuri: " + string.Join(",", Array.ConvertAll(t.GetFields(F), f => f.Name));
            object target = null; var names = new System.Text.StringBuilder();
            foreach (var m in list)
            {
                var dn = m.GetType().GetProperty("DisplayName", F)?.GetValue(m) as string ?? m.GetType().Name;
                names.Append(dn).Append(';');
                if (target == null && dn.StartsWith(nameStart)) target = m;
            }
            if (target == null) return "modul negasit; module: " + names;

            // doar CPU / Rendering / Memory vizibile; CPU pe vederea Hierarchy; panou de detalii mare
            var info = new System.Text.StringBuilder();
            foreach (var m in list)
            {
                var mt = m.GetType();
                var dn = mt.GetProperty("DisplayName", F)?.GetValue(m) as string ?? mt.Name;
                bool keep = dn.StartsWith("CPU") || dn.StartsWith("Rendering") || dn.StartsWith("Memory");
                try { mt.GetProperty("active", F)?.SetValue(m, keep); } catch (Exception e) { info.Append("active:" + e.GetType().Name + ";"); }
                if (dn.StartsWith("CPU"))
                {
                    var vt = mt.GetProperty("ViewType", F);
                    if (vt != null)
                        try { vt.SetValue(m, Enum.Parse(vt.PropertyType, "Hierarchy")); } catch (Exception e) { info.Append("view:" + e.GetType().Name + ";"); }
                    else info.Append("fara ViewType;");
                }
            }
            try
            {
                var split = t.GetField("m_VertSplit", F)?.GetValue(w);
                var rs = split?.GetType().GetField("relativeSizes", F);
                if (rs != null) rs.SetValue(split, new float[] { 0.3f, 0.7f });
                else info.Append("fara split;");
            }
            catch (Exception e) { info.Append("split:" + e.GetType().Name + ";"); }
            foreach (var mi in t.GetMethods(F))
            {
                if (mi.Name != "SelectModule") continue;
                var ps = mi.GetParameters();
                if (ps.Length == 1 && ps[0].ParameterType.IsInstanceOfType(target)) { mi.Invoke(w, new[] { target }); return "modul " + nameStart + " " + info; }
            }
            return "fara SelectModule; metode: " + string.Join(",", Array.ConvertAll(t.GetMethods(F), x => x.Name));
        }
    }
}
