#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class Functional149Runner
{
    const string Key = "Runity.Functional149.Scene";
    static readonly string[] Scenes = {
        "Packages/com.zlatalgo.runity/Примеры/Демо-игра/Башня.unity",
        "Packages/com.zlatalgo.runity/Примеры/Демо-игра/Деревня.unity",
        "Packages/com.zlatalgo.runity/Примеры/Демо-игра/Меню.unity",
        "Packages/com.zlatalgo.runity/Примеры/Демо-игра/Сетевая игра.unity" };
    static int index = -1, frames, exceptions, lastFrame = -1;
    static Functional149Runner()
    {
        EditorApplication.update += Tick;
        Application.logMessageReceived += (message, stack, type) => {
            if (SessionState.GetInt(Key, -1) >= 0 && EditorApplication.isPlaying &&
                (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)) exceptions++;
        };
    }
    static void Require()
    {
        if (!Application.isBatchMode || !Application.dataPath.Replace('\\','/').Contains("/RunityTemp/"))
            throw new Exception("Isolated batch only");
    }
    public static void Copy()
    {
        Require();
        try { Stage127ContextCopy.Run(); Debug.Log("FUNCTIONAL149_COPY_PASS"); EditorApplication.Exit(0); }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
    public static void Play()
    {
        Require();
        SessionState.SetInt(Key, 0);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        EditorApplication.isPlaying = true;
    }
    static void Tick()
    {
        int requested = SessionState.GetInt(Key, -1);
        if (requested < 0 || !EditorApplication.isPlaying) return;
        try
        {
            if (index != requested)
            {
                index = requested; frames = 0; lastFrame = -1;
                if (index == Scenes.Length)
                {
                    SessionState.SetInt(Key, -1);
                    if (exceptions != 0) throw new Exception("Runtime errors: " + exceptions);
                    Debug.Log("FUNCTIONAL149_SCENES_COMPLETED");
                    EditorApplication.isPlaying = false;
                    EditorApplication.delayCall += () => EditorApplication.Exit(0);
                    return;
                }
                EditorSceneManager.LoadSceneInPlayMode(Scenes[index], new LoadSceneParameters(LoadSceneMode.Single));
                Debug.Log("FUNCTIONAL149_SCENE_STARTED " + Scenes[index]);
            }
            if (Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            if (++frames < 120) return;
            var scene = SceneManager.GetActiveScene();
            if (!scene.isLoaded || scene.path != Scenes[index]) throw new Exception("Scene did not load");
            int components = 0;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) != 0)
                        throw new Exception("Missing script " + t.name);
                    components += t.GetComponents<Component>().Length;
                }
            Debug.Log("FUNCTIONAL149_SCENE_PLAY_PASS " + scene.path + " components=" + components + " runtimeFrames=" + frames);
            SessionState.SetInt(Key, index + 1);
        }
        catch (Exception e)
        {
            Debug.LogException(e); SessionState.SetInt(Key, -1);
            EditorApplication.isPlaying = false;
            EditorApplication.delayCall += () => EditorApplication.Exit(1);
        }
    }
}
#endif
