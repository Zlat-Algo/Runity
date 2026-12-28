#if UNITY_EDITOR
using System;
using UnityEngine;

// Run only against an isolated, deliberately mutated package copy.
public static class Stage6BMutationProbe
{
    static void ExpectFailure(string name, Action test, string expected)
    {
        try { test(); }
        catch (Exception e) when (e.Message.Contains(expected))
        {
            Debug.Log("RUNITY_MUTATION_DETECTED " + name + " " + e.Message);
            return;
        }
        throw new Exception("Mutation was not detected: " + name);
    }

    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/Stage6BValidation")
            || Environment.GetEnvironmentVariable("RUNITY_MUTATION_PROBE") != "1")
            throw new Exception("Use an isolated mutation project.");
        ExpectFailure("T10", Stage6Behavior.ZoneZero, "Zero must clear timers");
        ExpectFailure("T06", Stage6Behavior.ParticleUndo, "Preset Undo failed");
    }
}
#endif
