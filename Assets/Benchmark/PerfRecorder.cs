using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Profiling;
using UnityEngine;

namespace Benchmark
{
    /// <summary>
    /// Pornit automat doar daca build-ul primeste argumentul -benchmark.
    /// 30s incalzire + 60s inregistrare exacta, apoi scrie CSV + summary.json si inchide aplicatia.
    /// Nu modifica nicio logica de gameplay; e instrumentare pura de masurare.
    /// </summary>
    public class PerfRecorder : MonoBehaviour
    {
        const float WarmupSeconds = 30f;
        const float RecordSeconds = 60f;
        const int RandomSeed = 12345;

        struct FrameSample
        {
            public float FrameTimeMs;
            public float CpuMainMs;
            public float GpuMs;
            public long GcAllocBytes;
            public long SystemUsedMemoryBytes;
            public long Batches;
            public long SetPassCalls;
            public long Triangles;
            public long Vertices;
            public bool GcSpike;
        }

        string m_OutDir;
        float m_PhaseTimer;
        bool m_Recording;
        bool m_Finished;
        int m_LastGcCollectionCount;
        readonly List<FrameSample> m_Samples = new List<FrameSample>(60 * 300);
        readonly HashSet<int> m_ScreenshotSecondsTaken = new HashSet<int>();

        ProfilerRecorder m_GcAllocRecorder;
        ProfilerRecorder m_SystemMemRecorder;
        ProfilerRecorder m_BatchesRecorder;
        ProfilerRecorder m_SetPassRecorder;
        ProfilerRecorder m_TrianglesRecorder;
        ProfilerRecorder m_VerticesRecorder; // [Lab3]

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (!args.Contains("-benchmark"))
                return;

            string outDir = GetArgValue(args, "-benchOut");
            if (string.IsNullOrEmpty(outDir))
            {
                Debug.LogError("[PerfRecorder] -benchmark a fost dat fara -benchOut <cale>. Opresc.");
                return;
            }

            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 300;
            UnityEngine.Random.InitState(RandomSeed);

            var go = new GameObject("~PerfRecorder");
            UnityEngine.Object.DontDestroyOnLoad(go);
            // GameObject-ul e dezactivat inainte de AddComponent, ca OnEnable() sa nu ruleze
            // inainte sa apucam sa setam m_OutDir (AddComponent invoca OnEnable sincron).
            go.SetActive(false);
            var rec = go.AddComponent<PerfRecorder>();
            rec.m_OutDir = outDir;
            go.SetActive(true);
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

        void OnEnable()
        {
            m_GcAllocRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            m_SystemMemRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
            m_BatchesRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            m_SetPassRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            m_TrianglesRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            m_VerticesRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Vertices Count");
            m_LastGcCollectionCount = GC.CollectionCount(0);
            Directory.CreateDirectory(m_OutDir);
            Debug.Log($"[PerfRecorder] Pornit. Incalzire {WarmupSeconds}s, apoi inregistrare {RecordSeconds}s. Out: {m_OutDir}");
        }

        void OnDisable()
        {
            m_GcAllocRecorder.Dispose();
            m_SystemMemRecorder.Dispose();
            m_BatchesRecorder.Dispose();
            m_SetPassRecorder.Dispose();
            m_TrianglesRecorder.Dispose();
            m_VerticesRecorder.Dispose();
        }

        // [Lab2] marker pentru citirea FrameTimingManager
        // [Lab2] FIX: tabloul e alocat o singura data, nu la fiecare cadru
        readonly FrameTiming[] m_Timings = new FrameTiming[1];
        static readonly ProfilerMarker s_FrameTimingMarker = new ProfilerMarker("Lab2.PerfRecorder.FrameTiming");

        void Update()
        {
            if (m_Finished)
                return;

            float cpuMainMs, gpuMs;
            using (s_FrameTimingMarker.Auto())
            {
                FrameTimingManager.CaptureFrameTimings();
                var timings = m_Timings;
                uint got = FrameTimingManager.GetLatestTimings(1, timings);
                cpuMainMs = got > 0 ? (float)timings[0].cpuFrameTime : 0f;
                gpuMs = got > 0 ? (float)timings[0].gpuFrameTime : 0f;
            }

            m_PhaseTimer += Time.unscaledDeltaTime;

            if (!m_Recording)
            {
                if (m_PhaseTimer >= WarmupSeconds)
                {
                    m_Recording = true;
                    m_PhaseTimer = 0f;
                    Debug.Log("[PerfRecorder] Incalzire terminata. Incepe inregistrarea.");
                }

                return;
            }

            // --- faza de inregistrare ---
            int gcNow = GC.CollectionCount(0);
            bool gcSpike = gcNow != m_LastGcCollectionCount;
            m_LastGcCollectionCount = gcNow;

            var sample = new FrameSample
            {
                FrameTimeMs = Time.unscaledDeltaTime * 1000f,
                CpuMainMs = cpuMainMs,
                GpuMs = gpuMs,
                GcAllocBytes = m_GcAllocRecorder.Valid ? m_GcAllocRecorder.LastValue : 0,
                SystemUsedMemoryBytes = m_SystemMemRecorder.Valid ? m_SystemMemRecorder.LastValue : 0,
                Batches = m_BatchesRecorder.Valid ? m_BatchesRecorder.LastValue : 0,
                SetPassCalls = m_SetPassRecorder.Valid ? m_SetPassRecorder.LastValue : 0,
                Triangles = m_TrianglesRecorder.Valid ? m_TrianglesRecorder.LastValue : 0,
                Vertices = m_VerticesRecorder.Valid ? m_VerticesRecorder.LastValue : 0,
                GcSpike = gcSpike
            };
            m_Samples.Add(sample);

            int second = Mathf.FloorToInt(m_PhaseTimer);
            if ((second == 10 || second == 30 || second == 50) && !m_ScreenshotSecondsTaken.Contains(second))
            {
                m_ScreenshotSecondsTaken.Add(second);
                string path = Path.Combine(m_OutDir, $"screenshot_s{second}.png");
                ScreenCapture.CaptureScreenshot(path);
                Debug.Log($"[PerfRecorder] Captura la secunda {second}: {path}");
            }

            if (m_PhaseTimer >= RecordSeconds)
            {
                m_Finished = true;
                WriteOutputAndQuit();
            }
        }

        void WriteOutputAndQuit()
        {
            Debug.Log($"[PerfRecorder] Inregistrare terminata, {m_Samples.Count} cadre. Scriu CSV + summary.json...");
            WriteCsv();
            WriteSummary();
            Application.Quit();
        }

        void WriteCsv()
        {
            string path = Path.Combine(m_OutDir, "frames.csv");
            var sb = new StringBuilder();
            sb.AppendLine("frame_index,frame_time_ms,cpu_main_ms,gpu_ms,gc_alloc_bytes,system_used_memory_bytes,batches,setpass_calls,triangles,gc_spike,vertices");
            for (int i = 0; i < m_Samples.Count; i++)
            {
                var s = m_Samples[i];
                sb.AppendLine(string.Join(",",
                    i.ToString(CultureInfo.InvariantCulture),
                    s.FrameTimeMs.ToString("F4", CultureInfo.InvariantCulture),
                    s.CpuMainMs.ToString("F4", CultureInfo.InvariantCulture),
                    s.GpuMs.ToString("F4", CultureInfo.InvariantCulture),
                    s.GcAllocBytes.ToString(CultureInfo.InvariantCulture),
                    s.SystemUsedMemoryBytes.ToString(CultureInfo.InvariantCulture),
                    s.Batches.ToString(CultureInfo.InvariantCulture),
                    s.SetPassCalls.ToString(CultureInfo.InvariantCulture),
                    s.Triangles.ToString(CultureInfo.InvariantCulture),
                    s.GcSpike ? "1" : "0",
                    s.Vertices.ToString(CultureInfo.InvariantCulture)));
            }

            File.WriteAllText(path, sb.ToString());
        }

        void WriteSummary()
        {
            int n = m_Samples.Count;
            double totalSeconds = m_Samples.Sum(s => s.FrameTimeMs) / 1000.0;
            double fps = totalSeconds > 0 ? n / totalSeconds : 0;

            List<float> frameTimes = m_Samples.Select(s => s.FrameTimeMs).OrderBy(v => v).ToList();
            double avg = frameTimes.Count > 0 ? frameTimes.Average() : 0;
            double median = Percentile(frameTimes, 0.50);
            double p95 = Percentile(frameTimes, 0.95);
            double p99 = Percentile(frameTimes, 0.99);
            int over1667 = m_Samples.Count(s => s.FrameTimeMs > 16.67f);
            int over3333 = m_Samples.Count(s => s.FrameTimeMs > 33.33f);
            double cpuAvg = n > 0 ? m_Samples.Average(s => s.CpuMainMs) : 0;
            double gpuAvg = n > 0 ? m_Samples.Average(s => s.GpuMs) : 0;
            double gcAllocAvg = n > 0 ? m_Samples.Average(s => s.GcAllocBytes) : 0;
            int gcSpikes = m_Samples.Count(s => s.GcSpike);
            long peakMemory = n > 0 ? m_Samples.Max(s => s.SystemUsedMemoryBytes) : 0;
            double batchesAvg = n > 0 ? m_Samples.Average(s => s.Batches) : 0;
            double trianglesAvg = n > 0 ? m_Samples.Average(s => s.Triangles) : 0;
            double setPassAvg = n > 0 ? m_Samples.Average(s => s.SetPassCalls) : 0;
            double verticesAvg = n > 0 ? m_Samples.Average(s => s.Vertices) : 0;

            var json = new StringBuilder();
            json.AppendLine("{");
            json.AppendLine($"  \"frame_count\": {n},");
            json.AppendLine($"  \"duration_seconds\": {totalSeconds.ToString("F4", CultureInfo.InvariantCulture)},");
            json.AppendLine($"  \"fps\": {fps.ToString("F4", CultureInfo.InvariantCulture)},");
            json.AppendLine($"  \"frame_time_avg_ms\": {avg.ToString("F4", CultureInfo.InvariantCulture)},");
            json.AppendLine($"  \"frame_time_median_ms\": {median.ToString("F4", CultureInfo.InvariantCulture)},");
            json.AppendLine($"  \"frame_time_p95_ms\": {p95.ToString("F4", CultureInfo.InvariantCulture)},");
            json.AppendLine($"  \"frame_time_p99_ms\": {p99.ToString("F4", CultureInfo.InvariantCulture)},");
            json.AppendLine($"  \"frames_over_16_67ms\": {over1667},");
            json.AppendLine($"  \"frames_over_33_33ms\": {over3333},");
            json.AppendLine($"  \"cpu_main_avg_ms\": {cpuAvg.ToString("F4", CultureInfo.InvariantCulture)},");
            json.AppendLine($"  \"gpu_avg_ms\": {gpuAvg.ToString("F4", CultureInfo.InvariantCulture)},");
            json.AppendLine($"  \"gc_alloc_avg_bytes_per_frame\": {gcAllocAvg.ToString("F2", CultureInfo.InvariantCulture)},");
            json.AppendLine($"  \"gc_spikes\": {gcSpikes},");
            json.AppendLine($"  \"peak_system_used_memory_bytes\": {peakMemory},");
            json.AppendLine($"  \"batches_avg\": {batchesAvg.ToString("F2", CultureInfo.InvariantCulture)},");
            json.AppendLine($"  \"triangles_avg\": {trianglesAvg.ToString("F2", CultureInfo.InvariantCulture)},");
            json.AppendLine($"  \"setpass_avg\": {setPassAvg.ToString("F2", CultureInfo.InvariantCulture)},");
            json.AppendLine($"  \"vertices_avg\": {verticesAvg.ToString("F2", CultureInfo.InvariantCulture)},");
            json.AppendLine($"  \"random_seed\": {RandomSeed},");
            json.AppendLine($"  \"warmup_seconds\": {WarmupSeconds},");
            json.AppendLine($"  \"record_seconds\": {RecordSeconds},");
            json.AppendLine($"  \"unity_version\": \"{Application.unityVersion}\",");
            json.AppendLine($"  \"platform\": \"{Application.platform}\",");
            json.AppendLine($"  \"product_name\": \"{Application.productName}\",");
            json.AppendLine($"  \"bundle_version\": \"{Application.version}\"");
            json.AppendLine("}");

            File.WriteAllText(Path.Combine(m_OutDir, "summary.json"), json.ToString());
        }

        static double Percentile(List<float> sortedAsc, double p)
        {
            if (sortedAsc.Count == 0)
                return 0;
            double rank = p * (sortedAsc.Count - 1);
            int lo = (int)Math.Floor(rank);
            int hi = (int)Math.Ceiling(rank);
            if (lo == hi)
                return sortedAsc[lo];
            double frac = rank - lo;
            return sortedAsc[lo] * (1 - frac) + sortedAsc[hi] * frac;
        }
    }
}
