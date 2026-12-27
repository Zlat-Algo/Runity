#if UNITY_EDITOR
using System;
using UnityEngine;

public static class Stage6RegressionRunner
{
    public static void Run()
    {
        int failures = 0;
        void RunTest(string name, Action test)
        {
            try { test(); Debug.Log("RUNITY_STAGE6_TEST_PASS " + name); }
            catch (Exception error) { failures++; Debug.LogError("RUNITY_STAGE6_TEST_FAIL " + name); Debug.LogException(error); }
        }
        RunTest(nameof(Stage6Acceptance), Stage6Acceptance.Run);
        RunTest(nameof(Stage127CompositionPhysics), Stage127CompositionPhysics.Run);
        RunTest(nameof(Stage127CompositionValues), Stage127CompositionValues.Run);
        RunTest(nameof(Stage127Movement), Stage127Movement.Run);
        RunTest(nameof(Stage127ContextCopy), Stage127ContextCopy.Run);
        RunTest(nameof(Stage127ProjectContext), Stage127ProjectContext.Run);
        if (failures != 0) throw new Exception("Stage 6 regression failures: " + failures);
    }
}
#endif
