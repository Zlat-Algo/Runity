#if UNITY_EDITOR
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class Stage6BPerformance
{
    [Serializable] public class Entry
    {
        public string type;
        public int series;
        public double medianMs, p95Ms, bytesPerCreate;
        public double[] rawMs;
        public bool allocationSupported;
    }
    [Serializable] public class Report { public string scope = "Editor.CreateEditor only; destruction excluded from timing"; public Entry[] entries; }

    public static void Run()
    {
        if (!Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/Stage6BValidation/"))
            throw new Exception("Use an isolated validation project.");
        string output = Environment.GetEnvironmentVariable("RUNITY_STAGE6B_BENCH_OUT");
        if (string.IsNullOrEmpty(output)) throw new Exception("Set RUNITY_STAGE6B_BENCH_OUT.");
        Type[] types = { typeof(ВыводЗначения), typeof(АниматорИгрока), typeof(Шарнир2D), typeof(Вода) };
        var entries = new System.Collections.Generic.List<Entry>();
        // Verify that the counter actually responds before reporting allocations.
        long probeStart = GC.GetAllocatedBytesForCurrentThread();
        var probe = new byte[4096];
        long probeBytes = GC.GetAllocatedBytesForCurrentThread() - probeStart;
        GC.KeepAlive(probe);
        bool supported = probeBytes >= 4096;
        foreach (Type type in types)
        {
            var root = new GameObject("Benchmark " + type.Name);
            try
            {
                var component = root.AddComponent(type);
                void Warm()
                {
                    var editor = Editor.CreateEditor(component);
                    Object.DestroyImmediate(editor);
                }
                for (int i = 0; i < 30; i++) Warm();
                for (int series = 0; series < 3; series++)
                {
                    var raw = new double[300];
                    long allocated = supported ? GC.GetAllocatedBytesForCurrentThread() : 0;
                    for (int i = 0; i < raw.Length; i++)
                    {
                        long start = Stopwatch.GetTimestamp();
                        var editor = Editor.CreateEditor(component);
                        raw[i] = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
                        Object.DestroyImmediate(editor);
                    }
                    if (supported) allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
                    var sorted = (double[])raw.Clone();
                    Array.Sort(sorted);
                    entries.Add(new Entry { type = type.Name, series = series + 1,
                        medianMs = (sorted[149] + sorted[150]) / 2, p95Ms = sorted[284],
                        bytesPerCreate = supported ? allocated / 300.0 : -1,
                        allocationSupported = supported, rawMs = raw });
                }
            }
            finally { Object.DestroyImmediate(root); }
        }
        File.WriteAllText(output, JsonUtility.ToJson(new Report { entries = entries.ToArray() }, true));
        UnityEngine.Debug.Log("RUNITY_STAGE6B_BENCH_PASS");
    }
}
#endif
