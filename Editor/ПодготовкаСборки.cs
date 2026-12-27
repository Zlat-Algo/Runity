#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Краткая проверка и сборка с настройками активного профиля Unity.</summary>
public sealed class ПодготовкаСборки : EditorWindow
{
    string отчёт = "";
    MessageType типОтчёта;
    Vector2 прокрутка;
    BuildProfile[] профили;

    void OnEnable() { EditorApplication.projectChanged += ОбновитьПрофили; ОбновитьПрофили(); }
    void OnDisable() { EditorApplication.projectChanged -= ОбновитьПрофили; }
    void ОбновитьПрофили() { профили = null; Repaint(); }

    [MenuItem("Runity/Проект/Подготовка и сборка игры", false, 302)]
    public static void Открыть() => GetWindow<ПодготовкаСборки>("Сборка игры");

    public static BuildProfile[] Профили() => AssetDatabase.FindAssets("t:BuildProfile", new[] { "Assets" })
        .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<BuildProfile>)
        .Where(p => p != null).OrderBy(AssetDatabase.GetAssetPath, StringComparer.Ordinal).ToArray();

    public static string КлючВывода()
    {
        var профиль = BuildProfile.GetActiveBuildProfile();
        string id = профиль != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(профиль))
            : "platform-" + EditorUserBuildSettings.activeBuildTarget;
        return "Runity.BuildOutput." + Application.dataPath + "." + id;
    }

    public static string ПутьВывода
    {
        get => EditorPrefs.GetString(КлючВывода(), "");
        set => EditorPrefs.SetString(КлючВывода(), value ?? "");
    }

    public static string[] Сцены() => EditorBuildSettings.scenes
        .Where(s => s.enabled).Select(s => s.path).ToArray();

    public static string[] Проверить()
    {
        var ошибки = new System.Collections.Generic.List<string>();
        var target = EditorUserBuildSettings.activeBuildTarget;
        if (!BuildPipeline.IsBuildTargetSupported(BuildPipeline.GetBuildTargetGroup(target), target))
            ошибки.Add("Для активной платформы не установлен модуль сборки Unity.");
        var scenes = Сцены();
        if (scenes.Length == 0) ошибки.Add("В активном профиле нет включённых сцен.");
        foreach (string path in scenes)
            if (string.IsNullOrEmpty(path) || AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
                ошибки.Add("Сцена недоступна: " + path);
        if (scenes.Distinct(StringComparer.OrdinalIgnoreCase).Count() != scenes.Length)
            ошибки.Add("В списке есть повторяющиеся сцены.");
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer)
            ошибки.Add("Unity выполняет компиляцию, импорт или сборку. Дождитесь завершения.");
        return ошибки.ToArray();
    }

    static string Расширение(BuildTarget target)
    {
        switch (target)
        {
            case BuildTarget.StandaloneWindows:
            case BuildTarget.StandaloneWindows64: return "exe";
            case BuildTarget.StandaloneOSX: return "app";
            case BuildTarget.StandaloneLinux64: return "x86_64";
            case BuildTarget.Android:
                return EditorUserBuildSettings.exportAsGoogleAndroidProject ? "" :
                    EditorUserBuildSettings.buildAppBundle ? "aab" : "apk";
            default: return "";
        }
    }

    void ВыбратьПуть()
    {
        var target = EditorUserBuildSettings.activeBuildTarget;
        string ext = Расширение(target);
        string current = ПутьВывода;
        string parent = string.IsNullOrEmpty(current) ? "" : Path.GetDirectoryName(current);
        if (string.IsNullOrEmpty(ext))
        {
            string folder = EditorUtility.OpenFolderPanel("Папка для сборки", parent, "");
            if (!string.IsNullOrEmpty(folder)) ПутьВывода = Path.Combine(folder, БезопасноеИмя(Application.productName));
        }
        else
        {
            string path = EditorUtility.SaveFilePanel("Файл сборки", parent, БезопасноеИмя(Application.productName), ext);
            if (!string.IsNullOrEmpty(path)) ПутьВывода = path;
        }
    }

    static string БезопасноеИмя(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        name = name.Trim().TrimEnd('.');
        return string.IsNullOrEmpty(name) ? "Game" : name;
    }

    public static BuildReport Собрать(string path)
    {
        var errors = Проверить();
        if (errors.Length != 0) throw new InvalidOperationException(string.Join("\n", errors));
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path))
            throw new ArgumentException("Укажите полный путь сборки.");
        var profile = BuildProfile.GetActiveBuildProfile();
        BuildOptions options = BuildOptions.None;
        if (EditorUserBuildSettings.development)
        {
            options |= BuildOptions.Development;
            if (EditorUserBuildSettings.allowDebugging) options |= BuildOptions.AllowDebugging;
            if (EditorUserBuildSettings.connectProfiler) options |= BuildOptions.ConnectWithProfiler;
            if (EditorUserBuildSettings.buildWithDeepProfilingSupport) options |= BuildOptions.EnableDeepProfilingSupport;
            if (EditorUserBuildSettings.buildWithCodeCoverage) options |= BuildOptions.EnableCodeCoverage;
            if (EditorUserBuildSettings.waitForPlayerConnection) options |= BuildOptions.WaitForPlayerConnection;
        }
        if (profile != null)
            return BuildPipeline.BuildPlayer(new BuildPlayerWithProfileOptions
            {
                buildProfile = profile, locationPathName = path, options = options
            });
        return BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = Сцены(), target = EditorUserBuildSettings.activeBuildTarget,
            locationPathName = path, options = options
        });
    }

    void НачатьСборку()
    {
        if (string.IsNullOrEmpty(ПутьВывода)) { ВыбратьПуть(); if (string.IsNullOrEmpty(ПутьВывода)) return; }
        string path = ПутьВывода;
        string dataFolder = Path.Combine(Path.GetDirectoryName(path) ?? "", Path.GetFileNameWithoutExtension(path) + "_Data");
        if ((File.Exists(path) || Directory.Exists(path) || Directory.Exists(dataFolder)) &&
            !EditorUtility.DisplayDialog("Существующая сборка", "Unity может заменить файлы по выбранному пути. Продолжить?\n" + path, "Собрать", "Отмена")) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        try
        {
            var report = Собрать(path);
            типОтчёта = report.summary.result == BuildResult.Succeeded ? MessageType.Info : MessageType.Error;
            отчёт = $"Результат Unity: {report.summary.result}. Ошибок: {report.summary.totalErrors}, предупреждений: {report.summary.totalWarnings}.\n{path}";
        }
        catch (Exception e) { типОтчёта = MessageType.Error; отчёт = e.Message; Debug.LogException(e); }
    }

    void OnGUI()
    {
        прокрутка = EditorGUILayout.BeginScrollView(прокрутка);
        try
        {
            EditorGUILayout.LabelField("Подготовка игры", EditorStyles.boldLabel);
            var active = BuildProfile.GetActiveBuildProfile();
            var profiles = профили ??= Профили();
            var labels = new[] { "Профиль платформы" }.Concat(profiles.Select(AssetDatabase.GetAssetPath)).ToArray();
            int index = active == null ? 0 : Array.IndexOf(profiles, active) + 1;
            if (active != null && index == 0)
            {
                EditorGUILayout.LabelField("Активный профиль", active.name);
            }
            else
            {
                int selected = EditorGUILayout.Popup("Профиль", index, labels);
                if (selected != index && !EditorApplication.isCompiling && !BuildPipeline.isBuildingPlayer)
                {
                    try { BuildProfile.SetActiveBuildProfile(selected == 0 ? null : profiles[selected - 1]); }
                    catch (Exception e) { типОтчёта = MessageType.Error; отчёт = e.Message; }
                }
            }
            EditorGUILayout.LabelField("Платформа", EditorUserBuildSettings.activeBuildTarget.ToString());
            EditorGUILayout.LabelField("Тип", EditorUserBuildSettings.development ? "Для разработки" : "Обычная сборка");
            if (GUILayout.Button("Открыть Build Profiles Unity"))
                if (!EditorApplication.ExecuteMenuItem("File/Build Profiles") &&
                    !EditorApplication.ExecuteMenuItem("File/Build Profiles..."))
                    EditorUtility.DisplayDialog("Профили сборки", "Откройте File → Build Profiles в Unity.", "ОК");
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Сцены сборки", EditorStyles.boldLabel);
            var scenes = Сцены();
            for (int i = 0; i < scenes.Length; i++)
                EditorGUILayout.LabelField(i == 0 ? "Старт" : (i + 1).ToString(), scenes[i]);
            var errors = Проверить();
            foreach (string error in errors) EditorGUILayout.HelpBox(error, MessageType.Warning);
            if (errors.Length == 0) EditorGUILayout.HelpBox("Основные проверки пройдены.", MessageType.Info);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Вывод", EditorStyles.boldLabel);
            EditorGUILayout.SelectableLabel(string.IsNullOrEmpty(ПутьВывода) ? "Путь ещё не выбран" : ПутьВывода,
                EditorStyles.textField, GUILayout.Height(EditorGUIUtility.singleLineHeight));
            if (GUILayout.Button("Выбрать путь…")) ВыбратьПуть();
            using (new EditorGUI.DisabledScope(errors.Length != 0))
                if (GUILayout.Button("Собрать игру", GUILayout.Height(28))) НачатьСборку();
            if (!string.IsNullOrEmpty(отчёт)) EditorGUILayout.HelpBox(отчёт, типОтчёта);
        }
        finally { EditorGUILayout.EndScrollView(); }
    }
}
#endif
