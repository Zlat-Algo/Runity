#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class Stage050EditMode
{
    [Serializable] sealed class Result { public string name, status, detail; }

    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"))
            throw new InvalidOperationException("Use an isolated RunityTemp project.");
        string output = Environment.GetEnvironmentVariable("RUNITY_RESULTS");
        if (string.IsNullOrEmpty(output)) throw new InvalidOperationException("RUNITY_RESULTS is required.");
        int failures = 0;
        foreach (var test in new (string, Action)[] {
            ("image-state", Stage035ImageState.Run), ("shared-sprite", Stage036SharedSprite.Run),
            ("image-workflow", Stage037Workflow.Run), ("migration", Stage038Migration.Run),
            ("transactions", Stage039Transactions.Run), ("events", Stage040Editor.Run),
            ("inspector", Stage041Editor.Run), ("game-data", Stage042GameData.Run),
            ("play-mode-changes", Stage043PlayModeChanges.Run), ("state-machine", Stage044StateMachine.Run),
            ("component-search", Stage048ComponentSearch.Run), ("linker", Stage050Linker.Run),
            ("linker-signatures", Stage051Linker.Run)
        })
        {
            var result = new Result { name = test.Item1, status = "PASS", detail = "" };
            try { test.Item2(); }
            catch (Exception e) { failures++; result.status = "FAIL"; result.detail = e.ToString(); }
            File.AppendAllText(output, JsonUtility.ToJson(result) + "\n");
            Debug.Log("Runity validation " + result.name + " " + result.status);
        }
        EditorApplication.Exit(failures == 0 ? 0 : 1);
    }
}
#endif
