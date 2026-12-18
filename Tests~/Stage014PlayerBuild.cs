#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Stage014PlayerBuild
{
    public static void Run()
    {
        string проект = System.IO.Directory.GetParent(Application.dataPath)?.Name;
        if (!Application.isBatchMode || проект != "Runity-012-Verification-20261218")
            throw new InvalidOperationException("Нужен отдельный проверочный проект Runity.");
        string имя = "__Runity014Build_" + Guid.NewGuid().ToString("N");
        string папка = "Assets/" + имя;
        try
        {
            AssetDatabase.CreateFolder("Assets", имя);
            var сцена = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var объект = new GameObject("Счётчик");
            объект.AddComponent<Сохраняемый>();
            объект.AddComponent<Счётчик>().начальное = 10;
            new GameObject("Проверка").AddComponent<RunityStage014PlayerProbe>();
            new GameObject("Физическое тело").AddComponent<ФизическоеТело>();
            string путь = папка + "/Test.unity";
            if (!EditorSceneManager.SaveScene(сцена, путь)) throw new InvalidOperationException("Сцена не сохранена.");
            string вывод = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../Builds/Stage014/Runity014.exe"));
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(вывод));
            var отчёт = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { путь },
                locationPathName = вывод,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            });
            if (отчёт.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Сборка не удалась: " + отчёт.summary.result);
            Debug.Log("PASS Runity 014 Windows build");
        }
        finally
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (AssetDatabase.IsValidFolder(папка)) AssetDatabase.DeleteAsset(папка);
        }
    }
}
#endif
