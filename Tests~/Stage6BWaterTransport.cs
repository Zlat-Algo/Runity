#if UNITY_EDITOR
using System;
using UnityEngine;
using Object = UnityEngine.Object;

public static class Stage6BWaterTransport
{
    static void Check(bool success, string scenario)
    {
        if (!success) throw new InvalidOperationException(scenario);
    }

    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Contains("/RunityTemp/"))
            throw new InvalidOperationException("Use an isolated validation project.");

        var root = new GameObject("Water transport");
        try
        {
            var water = root.AddComponent<Вода>();
            water.высотаВолн = 0.2f;
            water.направлениеВолн = Vector3.right;
            water.скоростьПереноса = 3f;

            foreach (var mode in new[] { РежимПереносаВоды.ПоНаправлениюВолн, РежимПереносаВоды.СВолнами })
            {
                water.режимПереноса = mode;
                water.рисоватьВолны = true;
                var before = (Vector3)water.течение;
                Check(before.x > 0, mode + ": expected initial transport");
                water.рисоватьВолны = false;
                Check((Vector3)water.течение == Vector3.zero, mode + ": transport must pause");
                Check(water.режимПереноса == mode && Mathf.Approximately(water.скоростьПереноса, 3f),
                    mode + ": configuration must survive");
                water.рисоватьВолны = true;
                Check((Vector3)water.течение == before, mode + ": transport must resume");
                water.высотаВолн = 0f;
                Check((Vector3)water.течение == Vector3.zero, mode + ": zero height must pause transport");
                water.высотаВолн = 0.2f;
            }

            water.рисоватьВолны = false;
            water.течение = Vector3.forward * 2f;
            Check(water.режимПереноса == РежимПереносаВоды.НезависимоеНаправление &&
                (Vector3)water.течение == Vector3.forward * 2f, "Independent legacy current must persist");
            water.режимПереноса = РежимПереносаВоды.Отключён;
            Check((Vector3)water.течение == Vector3.zero, "Disabled transport must be zero");
            Debug.Log("RUNITY_STAGE6B_WATER_TRANSPORT_PASS");
        }
        finally { Object.DestroyImmediate(root); }
    }
}
#endif
