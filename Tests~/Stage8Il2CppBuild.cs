#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Stage8Il2CppBuild
{
    static string Name(Type t) => t.Assembly.GetName().Name + ":" + t.FullName;

    public static string Prepare()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var actor = new GameObject("Target").AddComponent<Stage8PlayerActor>();
        var source = new GameObject("Source").AddComponent<Stage8PlayerActor>();
        source.Value = 3;
        var probe = new GameObject("Probe").AddComponent<Stage8PlayerProbe>();
        probe.target = actor;
        var member = typeof(Stage8PlayerActor).GetProperty(nameof(Stage8PlayerActor.Value));
        Событие Action() => new Событие {
            объект = actor.gameObject, компонентЦели = actor, компонент = "Actor/Value",
            типЦели = Name(typeof(Stage8PlayerActor)),
            сигнатура = Name(member.DeclaringType) + "|" + member.Name + "|P|" + Name(member.PropertyType),
            числоваяОперация = ЧисловаяОперацияСобытия.Прибавить, _int = 2
        };
        probe.constant = Action();
        var dynamicAction = Action();
        var binding = new ПривязкаАргументаСобытия { режим = РежимАргументаСобытия.ИзКомпонента };
        binding.источник.Назначить(source, member);
        dynamicAction.аргументыИзИсточников = new List<ПривязкаАргументаСобытия> { binding };
        probe.dynamicValue = dynamicAction;
        const string path = "Assets/Stage8Player.unity";
        if (!EditorSceneManager.SaveScene(scene, path)) throw new Exception("Scene save failed.");
        return path;
    }

    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"))
            throw new InvalidOperationException("Use an isolated project.");
        string output = Environment.GetEnvironmentVariable("RUNITY_STAGE8_PLAYER_BUILD");
        if (string.IsNullOrEmpty(output)) throw new InvalidOperationException("Set player build path.");
        var target = NamedBuildTarget.Standalone;
        var backend = PlayerSettings.GetScriptingBackend(target);
        var stripping = PlayerSettings.GetManagedStrippingLevel(target);
        try
        {
            PlayerSettings.SetScriptingBackend(target, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetManagedStrippingLevel(target, ManagedStrippingLevel.High);
            string path = Prepare();
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { path }, locationPathName = output, target = BuildTarget.StandaloneWindows64
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception("IL2CPP build failed: " + report.summary.result);
            Debug.Log("STAGE8_IL2CPP_BUILD PASS");
        }
        finally
        {
            PlayerSettings.SetScriptingBackend(target, backend);
            PlayerSettings.SetManagedStrippingLevel(target, stripping);
        }
    }
}
#endif
