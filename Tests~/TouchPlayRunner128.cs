using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
[InitializeOnLoad]
public static class TouchPlayRunner128
{
    const string Result = "D:/UnityProject/RunityTemp/Touch128PlayResult.txt";
    static TouchPlayRunner128() { if (SessionState.GetBool("Touch128Active", false)) EditorApplication.update += Poll; }
    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Contains("RunityTemp")) throw new Exception("batch only");
        TouchBatch128.Run(); if (File.Exists(Result)) File.Delete(Result);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("Touch test").AddComponent<TouchPlay128>();
        EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), "Assets/Touch128Scene.unity");
        SessionState.SetBool("Touch128Active", true);
        SessionState.SetString("Touch128Start", DateTime.UtcNow.Ticks.ToString());
        EditorApplication.update += Poll;
        EditorApplication.EnterPlaymode();
    }
    static void Poll()
    {
        if (File.Exists(Result)) { Debug.Log("TOUCH128_PLAY " + File.ReadAllText(Result)); EditorApplication.Exit(File.ReadAllText(Result).StartsWith("PASS") ? 0 : 1); }
        else if (long.TryParse(SessionState.GetString("Touch128Start", ""), out long ticks) && DateTime.UtcNow.Ticks - ticks > TimeSpan.FromMinutes(3).Ticks)
        { Debug.LogError("TOUCH128_PLAY timeout"); EditorApplication.Exit(1); }
    }
}
