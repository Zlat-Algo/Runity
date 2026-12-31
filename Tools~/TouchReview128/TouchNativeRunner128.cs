using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
[InitializeOnLoad]
public static class TouchNativeRunner128
{
    const string Result="D:/UnityProject/RunityTemp/TouchNative128Result.txt";
    static TouchNativeRunner128() { if(SessionState.GetBool("TouchNativeActive",false)) EditorApplication.update+=Poll; }
    public static void Run()
    {
        if(!Application.isBatchMode || !Application.dataPath.Contains("TouchNative128")) throw new Exception("isolated only");
        File.WriteAllText(Result,"");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        new GameObject("test").AddComponent<TouchNative128>();
        EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(),"Assets/TouchNative.unity");
        SessionState.SetBool("TouchNativeActive",true);
        SessionState.SetString("TouchNativeStart",DateTime.UtcNow.Ticks.ToString());
        EditorApplication.update+=Poll;
        EditorApplication.EnterPlaymode();
    }
    static void Poll()
    {
        if(File.Exists(Result) && File.ReadAllText(Result).Contains("DONE")) { EditorApplication.Exit(0); return; }
        if(long.TryParse(SessionState.GetString("TouchNativeStart",""),out long ticks) && DateTime.UtcNow.Ticks-ticks>TimeSpan.FromMinutes(3).Ticks) EditorApplication.Exit(2);
    }
}
