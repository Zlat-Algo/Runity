#if UNITY_EDITOR
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Runity.ComponentSearch;
using UnityEngine;
using Debug = UnityEngine.Debug;

public static class Stage6Performance
{
    [Serializable] public class Result
    {
        public string query, first;
        public int count, repetitions;
        public double medianMs, p95Ms, bytesPerSearch;
    }
    [Serializable] public class Report
    {
        public double catalogMs;
        public long catalogBytes;
        public Result[] results;
    }

    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"))
            throw new Exception("Use an isolated validation project.");
        string output = Environment.GetEnvironmentVariable("RUNITY_STAGE6_BENCH_OUT");
        if (string.IsNullOrEmpty(output)) throw new Exception("Set RUNITY_STAGE6_BENCH_OUT.");
        typeof(ComponentCatalog).GetField("entries", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, null);
        long startBytes = GC.GetAllocatedBytesForCurrentThread();
        var watch = Stopwatch.StartNew();
        var entries = ComponentCatalog.Entries;
        watch.Stop();
        var report = new Report { catalogMs = watch.Elapsed.TotalMilliseconds,
            catalogBytes = GC.GetAllocatedBytesForCurrentThread() - startBytes };
        var health = ComponentSearch.Find(entries, "здоровье на экране");
        if (!health.Any(e => e.Type == typeof(Картинка)) || !health.Any(e => e.Type == typeof(ОтображениеЗначения)))
            throw new Exception("Screen health task aliases are missing.");
        if (ComponentSearch.Find(entries, "несуществующийзапрос123").Count != 0)
            throw new Exception("Unexpected results for an unknown query.");
        string[] queries = { "лечение", "движение", "текст", "здоровье на экране", "анимация", "состояния", "а", "" };
        const int repeats = 100;
        report.results = new Result[queries.Length];
        for (int q = 0; q < queries.Length; q++)
        {
            string query = queries[q];
            var matches = ComponentSearch.Find(entries, query);
            double[] times = new double[repeats];
            startBytes = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < repeats; i++)
            {
                long begin = Stopwatch.GetTimestamp();
                ComponentSearch.Find(entries, query);
                times[i] = (Stopwatch.GetTimestamp() - begin) * 1000.0 / Stopwatch.Frequency;
            }
            long bytes = GC.GetAllocatedBytesForCurrentThread() - startBytes;
            Array.Sort(times);
            report.results[q] = new Result { query = query, first = matches.Count == 0 ? "" : matches[0].Name,
                count = matches.Count, repetitions = repeats, medianMs = (times[49] + times[50]) / 2,
                p95Ms = times[94], bytesPerSearch = bytes / (double)repeats };
        }
        File.WriteAllText(output, JsonUtility.ToJson(report, true));
        Debug.Log("RUNITY_STAGE6_BENCH_PASS");
    }
}
#endif
