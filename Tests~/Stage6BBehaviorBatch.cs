#if UNITY_EDITOR
using System;
using UnityEngine;
public static class Stage6BehaviorBatch
{
    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"))
            throw new Exception("Use isolated batch project");
        int failed = 0, skipped = 0;
        void Test(string name, Action test)
        {
            try { test(); Debug.Log("RUNITY_BEHAVIOR_PASS " + name); }
            catch (NotSupportedException e) { skipped++; Debug.LogWarning("RUNITY_BEHAVIOR_SKIP " + name + " " + e.Message); }
            catch (Exception e) { failed++; Debug.LogError("RUNITY_BEHAVIOR_FAIL " + name); Debug.LogException(e); }
        }
        Test("T06 particle roundtrip", Stage6Behavior.ParticleRoundTrip);
        Test("T06 prefab reopen", Stage6Behavior.ParticlePrefab);
        Test("T07 collider", Stage6Behavior.ColliderSelection);
        Test("T08 grid", Stage6Behavior.GridTransform);
        Test("T08 grid refusal", Stage6Behavior.GridRefusal);
        Test("T10 zero", Stage6Behavior.ZoneZero);
        Test("Legacy scenes", Stage6Behavior.LegacyScenes);
        Debug.Log("RUNITY_BEHAVIOR_SUMMARY failed=" + failed + " skipped=" + skipped);
        if (failed != 0 || skipped != 0) throw new Exception("Behavior acceptance incomplete");
    }
}
#endif