#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Stage052Build
{
    static string TypeId(Type type) => type.Assembly.GetName().Name + ":" + type.FullName;

    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"))
            throw new InvalidOperationException("Use an isolated RunityTemp project.");
        string output = Environment.GetEnvironmentVariable("RUNITY_PLAYER_BUILD");
        if (string.IsNullOrEmpty(output)) throw new InvalidOperationException("Missing player build path.");
        var target = NamedBuildTarget.Standalone;
        var backend = PlayerSettings.GetScriptingBackend(target);
        var stripping = PlayerSettings.GetManagedStrippingLevel(target);
        var scenes = EditorBuildSettings.scenes;
        int exitCode = 1;
        try
        {
            Debug.Log("RUNITY_IL2CPP_BUILD_START");
            PlayerSettings.SetScriptingBackend(target, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetManagedStrippingLevel(target, ManagedStrippingLevel.High);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("Runity IL2CPP probe");
            var actor = go.AddComponent<Stage052Actor>();
            actor.seed = 11;
            var player = go.AddComponent<Stage052Player>();
            player.actor = actor;
            string type = TypeId(actor.GetType());
            string signature = type + "|Apply|M|" + TypeId(typeof(int));
            Событие Action(int number, bool dynamic) => new Событие {
                объект = dynamic ? null : go, компонентЦели = dynamic ? null : actor,
                типЦели = type, сигнатура = signature, сДругим = dynamic, _int = number
            };
            player.actions = new События { события = new List<Событие> { Action(5, false) } };
            player.dynamicActions = new События { события = new List<Событие> { Action(9, true) } };
            var property = actor.GetType().GetProperty("Score");
            player.source = new ИсточникЗначения();
            player.source.Назначить(actor, property);
            player.dynamicSource = new ИсточникЗначения();
            player.dynamicSource.НазначитьДругой(actor, property);
            const string scenePath = "Assets/RunityValidation/Probe.unity";
            if (!EditorSceneManager.SaveScene(scene, scenePath)) throw new Exception("Scene save failed.");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            bool retry = Environment.GetEnvironmentVariable("RUNITY_IL2CPP_INCREMENTAL") == "1";
            if (retry) Debug.Log("RUNITY_IL2CPP_INCREMENTAL_RETRY");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { scenePath }, locationPathName = output,
                target = BuildTarget.StandaloneWindows64, options = retry ? BuildOptions.None : BuildOptions.CleanBuildCache
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception("IL2CPP build: " + report.summary.result + ", errors " + report.summary.totalErrors);
            Debug.Log("RUNITY_IL2CPP_BUILD_PASS");
            exitCode = 0;
        }
        catch (Exception e) { Debug.LogException(e); }
        finally
        {
            Debug.Log("RUNITY_IL2CPP_RESTORE_BEGIN");
            PlayerSettings.SetScriptingBackend(target, backend);
            PlayerSettings.SetManagedStrippingLevel(target, stripping);
            EditorBuildSettings.scenes = scenes;
            Debug.Log("RUNITY_IL2CPP_RESTORE_END");
        }
        Debug.Log("RUNITY_IL2CPP_EXIT_REQUESTED");
        EditorApplication.Exit(exitCode);
    }
}
#endif
