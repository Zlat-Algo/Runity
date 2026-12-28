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
        public double firstMs, medianMs, p95Ms, bytesPerCreate;
        public int samples;
    }
    [Serializable] public class Report { public Entry[] entries; }

    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"))
            throw new Exception("Use an isolated validation project.");
        string output = Environment.GetEnvironmentVariable("RUNITY_STAGE6B_BENCH_OUT");
        if (string.IsNullOrEmpty(output)) throw new Exception("Set RUNITY_STAGE6B_BENCH_OUT.");
        Type[] types = { typeof(АниматорИгрока), typeof(Касание), typeof(ВыводЗначения),
            typeof(ГруппаЭлементов), typeof(Шарнир2D), typeof(Вода) };
        var report = new Report { entries = new Entry[types.Length] };
        for (int t = 0; t < types.Length; t++)
        {
            var root = new GameObject("Benchmark " + types[t].Name);
            try
            {
                var component = root.AddComponent(types[t]);
                double Measure()
                {
                    long start = Stopwatch.GetTimestamp();
                    var editor = Editor.CreateEditor(component);
                    double ms = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
                    Object.DestroyImmediate(editor);
                    return ms;
                }
                double first = Measure();
                var times = new double[30];
                long bytes = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < times.Length; i++) times[i] = Measure();
                bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
                Array.Sort(times);
                report.entries[t] = new Entry { type = types[t].Name, firstMs = first,
                    medianMs = (times[14] + times[15]) / 2, p95Ms = times[28],
                    bytesPerCreate = bytes / 30.0, samples = 30 };
            }
            finally { Object.DestroyImmediate(root); }
        }
        File.WriteAllText(output, JsonUtility.ToJson(report, true));
        UnityEngine.Debug.Log("RUNITY_STAGE6B_BENCH_PASS");
    }
}
#endif
