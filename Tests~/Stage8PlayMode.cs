#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class Stage8PlayMode
{
    const string Key = "Runity.Stage8.PlayMode";

    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"))
            throw new InvalidOperationException("Use an isolated batch project.");
        string output = Environment.GetEnvironmentVariable("RUNITY_STAGE8_PLAYER_RESULT");
        if (string.IsNullOrEmpty(output) || File.Exists(output)) throw new InvalidOperationException("Use a new result path.");
        Stage8Il2CppBuild.Prepare();
        SessionState.SetBool(Key, true);
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    static void Resume()
    {
        if (SessionState.GetBool(Key, false)) EditorApplication.update += Check;
    }

    static void Check()
    {
        string output = Environment.GetEnvironmentVariable("RUNITY_STAGE8_PLAYER_RESULT");
        if (string.IsNullOrEmpty(output) || !File.Exists(output)) return;
        EditorApplication.update -= Check;
        SessionState.SetBool(Key, false);
        string result = File.ReadAllText(output);
        Debug.Log("STAGE8_PLAY_MODE " + result);
        EditorApplication.Exit(result.StartsWith("PASS", StringComparison.Ordinal) ? 0 : 1);
    }
}
#endif
