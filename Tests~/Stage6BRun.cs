#if UNITY_EDITOR
using System;
using UnityEngine;

public static class Stage6BRun
{
    public static void Run()
    {
        int failures = 0;
        void Test(string name, Action action)
        {
            try { action(); Debug.Log("RUNITY_STAGE6B_PASS " + name); }
            catch (Exception e) { failures++; Debug.LogError("RUNITY_STAGE6B_FAIL " + name); Debug.LogException(e); }
        }
        Test(nameof(Stage6BSafety), Stage6BSafety.Run);
        Test(nameof(Stage6BDependencies), Stage6BDependencies.Run);
        Test(nameof(Stage6RegressionRunner), Stage6RegressionRunner.Run);
        Test(nameof(Stage6UiUndo), Stage6UiUndo.Run);
        Test(nameof(Stage6BPerformance), Stage6BPerformance.Run);
        if (failures != 0) throw new Exception("Stage 6B failed: " + failures);
    }
}
#endif
