#if UNITY_EDITOR
using System;
using UnityEngine;

public static class Stage6BReworkRun
{
    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"))
            throw new Exception("Use isolated validation project.");
        int failed = 0;
        void Test(string name, Action action)
        {
            try { action(); Debug.Log("RUNITY_REWORK_PASS " + name); }
            catch (NotSupportedException e) { Debug.LogWarning("RUNITY_REWORK_SKIP " + name + " " + e.Message); }
            catch (Exception e) { failed++; Debug.LogError("RUNITY_REWORK_FAIL " + name); Debug.LogException(e); }
        }
        Test("T05 subscriptions", Stage6Behavior.VideoSubscriptions);
        Test("T05 textures", Stage6Behavior.VideoTextures);
        Test("T06 particles", Stage6Behavior.ParticleUndo);
        Test("T06 prefab", Stage6Behavior.ParticlePrefab);
        Test("T07 colliders", Stage6Behavior.ColliderSelection);
        Test("T08 grid", Stage6Behavior.GridTransform);
        Test("T08 refusal", Stage6Behavior.GridRefusal);
        Test("T10 zone", Stage6Behavior.ZoneZero);
        Test("legacy safety", Stage6BSafety.Run);
        Test("legacy dependencies", Stage6BDependencies.Run);
        Test("stage6 regression", Stage6RegressionRunner.Run);
        Test("UI Undo", Stage6UiUndo.Run);
        Test("editor creation performance", Stage6BPerformance.Run);
        if (failed != 0) throw new Exception("Stage 6B rework failures: " + failed);
    }
}
#endif

