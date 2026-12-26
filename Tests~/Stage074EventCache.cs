#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class Stage074EventCache
{
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Contains("/RunityTemp/"))
            throw new Exception("Use an isolated validation project.");
        var target = new GameObject("Stage074 first");
        var owner = new GameObject("Stage074 owner");
        try
        {
            target.AddComponent<Rigidbody>();
            var probe = owner.AddComponent<Stage060Probe>();
            probe.события = new События { события = new System.Collections.Generic.List<Событие> {
                new Событие { поИмени = true, имяОбъекта = target.name } } };
            using var data = new SerializedObject(probe);
            var field = data.FindProperty("события.события.Array.data[0]");
            var drawer = typeof(Событие).Assembly.GetType("СобытиеDrawer");
            var variants = drawer.GetMethod("ПолучитьВарианты", Flags);
            var clear = drawer.GetMethod("ОчиститьКэшРедактора", Flags);
            var searches = drawer.GetField("ПоискиИмен", Flags);
            var merges = drawer.GetField("СлиянияКаталогов", Flags);
            var item = probe.события.события[0];
            void Invoke(bool explicitSearch) => variants.Invoke(null, new object[] { item, field, explicitSearch });
            int Count(FieldInfo counter) => (int)counter.GetValue(null);
            clear.Invoke(null, null);
            int initialSearch = Count(searches), initialMerge = Count(merges);
            Invoke(true);
            if (Count(searches) != initialSearch + 1 || Count(merges) != initialMerge + 1)
                throw new Exception("Cold lookup did not search and merge.");
            for (int i = 0; i < 30; i++) Invoke(false);
            if (Count(searches) != initialSearch + 1 || Count(merges) != initialMerge + 1)
                throw new Exception("Warm lookup repeated expensive work.");
            target.name = item.имяОбъекта = "Stage074 renamed";
            clear.Invoke(null, null);
            Invoke(true);
            if (Count(searches) != initialSearch + 2 || Count(merges) != initialMerge + 2)
                throw new Exception("Invalidation did not refresh the renamed target.");
            Debug.Log("RUNITY_074_CACHE PASS");
        }
        finally { UnityEngine.Object.DestroyImmediate(owner); UnityEngine.Object.DestroyImmediate(target); }
    }
}
#endif
