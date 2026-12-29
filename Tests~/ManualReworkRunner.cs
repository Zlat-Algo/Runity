#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class ManualReworkRunner
{
    const string PlayKey = "Runity.ManualRework.Contact";
    static readonly Stack<IEnumerator> steps = new Stack<IEnumerator>();
    static float waitForFixedTime;

    static ManualReworkRunner() { EditorApplication.update += Tick; }

    public static void OpenManual()
    {
        if (!Application.dataPath.Contains("/RunityTemp/") ||
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Open in an isolated project with a clean scene.");
        EditorSceneManager.OpenScene("Assets/Stage6BManual/Stage6B_Manual.unity");
        Selection.activeGameObject = GameObject.Find("02 Value output");
    }

    public static void Edit()
    {
        RequireIsolatedBatch();
        int failed = 0;
        foreach (Action run in new Action[] { Stage6BValueSources.Run, Stage127Contact.LegacyPrefab,
            Stage6BSpecialized.Run, Stage6BWaterTransport.Run, Stage127ContextCopy.Run,
            Stage6Behavior.ParticleRoundTrip, Stage6Behavior.ParticlePrefab, Stage6Behavior.ColliderSelection,
            Stage6Behavior.GridTransform, Stage6Behavior.GridRefusal, Stage6Behavior.ZoneZero,
            Stage6Behavior.LegacyPackagedScenes, Stage6BPerformance.Run })
        {
            try { run(); Debug.Log("RUNITY_MANUAL_EDIT_PASS " + run.Method.DeclaringType.Name + "." + run.Method.Name); }
            catch (Exception ex) { failed++; Debug.LogException(ex); }
        }
        Debug.Log("RUNITY_MANUAL_EDIT_FAILURES " + failed);
        EditorApplication.Exit(failed == 0 ? 0 : 1);
    }

    public static void Play()
    {
        RequireIsolatedBatch();
        SessionState.SetBool(PlayKey, true);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        EditorApplication.isPlaying = true;
    }

    static void RequireIsolatedBatch()
    {
        if (!Application.isBatchMode || !Application.dataPath.Contains("/RunityTemp/"))
            throw new InvalidOperationException("Use an isolated batch project.");
    }

    static void Tick()
    {
        if (!SessionState.GetBool(PlayKey, false) || !EditorApplication.isPlaying) return;
        try
        {
            if (steps.Count == 0) steps.Push(Stage127Contact.Run());
            if (Time.fixedTime < waitForFixedTime) return;
            while (steps.Count > 0)
            {
                IEnumerator step = steps.Peek();
                if (!step.MoveNext())
                {
                    (steps.Pop() as IDisposable)?.Dispose();
                    continue;
                }
                if (step.Current is IEnumerator child) { steps.Push(child); continue; }
                if (step.Current is WaitForFixedUpdate) waitForFixedTime = Time.fixedTime + Time.fixedDeltaTime * .5f;
                return;
            }
            Finish(0);
        }
        catch (Exception ex) { Debug.LogException(ex); Finish(1); }
    }

    static void Finish(int exit)
    {
        SessionState.SetBool(PlayKey, false);
        while (steps.Count > 0) (steps.Pop() as IDisposable)?.Dispose();
        EditorApplication.isPlaying = false;
        EditorApplication.delayCall += () => EditorApplication.Exit(exit);
    }
}
#endif
