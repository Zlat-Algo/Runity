#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

// Копируется отдельно в пустой проект без Runity для проверки Unity Search.
[InitializeOnLoad]
public static class Stage059SearchIsolation
{
    const string Key = "Runity.Stage059.SearchIsolation";
    static int ticks;
    static Stage059SearchIsolation()
    {
        if (SessionState.GetBool(Key, false)) Hook();
    }
    static void Hook()
    {
        EditorApplication.playModeStateChanged -= Changed;
        EditorApplication.playModeStateChanged += Changed;
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
    }
    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"))
            throw new InvalidOperationException("Use an isolated RunityTemp project.");
        SessionState.SetBool(Key, true);
        Hook();
        EditorApplication.isPlaying = true;
    }
    static void Changed(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode) { ticks = 1; }
        if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Key, false))
        {
            SessionState.EraseBool(Key);
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= Changed;
            Debug.Log("STAGE059 SEARCH ISOLATION PASS");
            EditorApplication.Exit(0);
        }
    }
    static void Tick()
    {
        if (ticks > 0 && EditorApplication.isPlaying && ++ticks >= 5)
        {
            ticks = 0;
            EditorApplication.isPlaying = false;
        }
    }
}
#endif
