#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

public static class Stage8Suite
{
    public static void Run()
    {
        var failures = new List<string>();
        void Check(string name, Action test)
        {
            try { test(); Debug.Log("STAGE8_RESULT " + name + " PASS"); }
            catch (Exception e) { failures.Add(name + ": " + e.Message); Debug.LogError("STAGE8_RESULT " + name + " FAIL " + e); }
        }
        Check("arithmetic", Stage8Arithmetic.Run);
        Check("event integration and prefab undo", Stage8EventIntegration.Run);
        Check("directions", Stage8DirectionContracts.Run);
        Check("movement", Stage8Movement.Run);
        Check("inventory coverage", Stage084InventoryCoverage.Run);
        Check("contract snapshot", RunityStage8ContractSnapshot.Run);
        Check("visual fixture", Stage8VisualSetup.Run);
        if (failures.Count > 0) throw new Exception(string.Join("\n", failures));
    }
}
#endif
