#if UNITY_EDITOR
using System;
using System.Collections;
using System.Diagnostics;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

// Запуск в изолированном проверочном проекте. Измеряет редакторские пути, включая reflection overhead.
public static class Stage068EventPerformance
{
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    static void Measure(string label, Func<int> action, int iterations, bool warm = true)
    {
        if (warm) action();
        // Unity Editor не разрешает отключать GC. Дельта heap служит оценкой,
        // точность threadBytes зависит от реализации Mono.
        {
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            long heap = GC.GetTotalMemory(true);
            long mono = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            var watch = Stopwatch.StartNew();
            int count = 0;
            for (int i = 0; i < iterations; i++) count += action();
            watch.Stop();
            bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
            heap = GC.GetTotalMemory(false) - heap;
            mono = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - mono;
            Debug.Log($"RUNITY_BENCH {label} iterations={iterations} ms={watch.Elapsed.TotalMilliseconds:F3} threadBytes={bytes} heapDelta={heap} monoDelta={mono} count={count}");
        }
    }

    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Contains("/RunityTemp/"))
            throw new Exception("Use an isolated validation project.");
        var type = typeof(Событие).Assembly.GetType("СобытиеDrawer");
        var variants = type.GetMethod("ПолучитьВарианты", Flags);
        if (variants == null) throw new Exception("Missing catalog entry point.");
        var objects = new GameObject[301];
        try
        {
            for (int i = 0; i < objects.Length; i++)
            {
                objects[i] = new GameObject("Stage068 target " + i);
                if (i % 3 == 0) objects[i].AddComponent<Stage060Probe>();
                if (i % 5 == 0) objects[i].AddComponent<Rigidbody>();
            }
            var probe = objects[0].GetComponent<Stage060Probe>();
            var names = new[] { "", "Stage068 target 0", "Stage068 missing" };
            probe.события = new События { события = new System.Collections.Generic.List<Событие>() };
            foreach (string name in names)
                probe.события.события.Add(new Событие { поИмени = true, имяОбъекта = name });
            using var catalogData = new SerializedObject(probe);
            var list = catalogData.FindProperty("события").FindPropertyRelative("события");
            var searches = type.GetField("ПоискиИмен", Flags);
            var merges = type.GetField("СлиянияКаталогов", Flags);
            for (int n = 0; n < names.Length; n++)
            {
                string name = names[n];
                var item = probe.события.события[n];
                int parameters = variants.GetParameters().Length;
                var args = parameters == 1 ? new object[] { item } : parameters == 2
                    ? new object[] { item, false } : new object[] { item, list.GetArrayElementAtIndex(n), false };
                if (parameters == 3 && name != "")
                {
                    args[2] = true;
                    Measure("explicit:" + (name.EndsWith("0") ? "found" : "missing"),
                        () => ((ICollection)variants.Invoke(null, args)).Count, 1, false);
                    args[2] = false;
                }
                int beforeFind = searches == null ? 0 : (int)searches.GetValue(null);
                int beforeMerge = merges == null ? 0 : (int)merges.GetValue(null);
                Measure("catalog:" + (name == "" ? "empty" : name.EndsWith("0") ? "found" : "missing"),
                    () => ((ICollection)variants.Invoke(null, args)).Count, 30);
                if (searches != null)
                {
                    Debug.Log($"RUNITY_BENCH counters name={name} searches={(int)searches.GetValue(null) - beforeFind} merges={(int)merges.GetValue(null) - beforeMerge}");
                }
            }
            УсловиеСобытия Tree(int depth)
            {
                var node = new УсловиеСобытия();
                if (depth == 0) return node;
                node.вид = ВидУсловияСобытия.Или;
                for (int i = 0; i < 3; i++) node.условия.Add(Tree(depth - 1));
                return node;
            }
            probe.события = new События { события = new System.Collections.Generic.List<Событие> {
                new Событие { поИмени = true, имяОбъекта = "Stage068 target 0",
                    логика = new ЛогикаСобытия { условие = Tree(4), ветвление = true } } } };
            using var data = new SerializedObject(probe);
            var itemProperty = data.FindProperty("события").FindPropertyRelative("события").GetArrayElementAtIndex(0);
            var summary = typeof(Событие).Assembly.GetType("ПодписиЛогикиСобытия").GetMethod("СводкаСобытия", Flags,
                null, new[] { typeof(SerializedProperty) }, null);
            object[] summaryArgs = { itemProperty };
            Measure("summary:121_conditions", () => ((string)summary.Invoke(null, summaryArgs)).Length, 30);
            Debug.Log("RUNITY_BENCH_PASS");
        }
        finally { foreach (var go in objects) if (go != null) UnityEngine.Object.DestroyImmediate(go); }
    }
}
#endif
