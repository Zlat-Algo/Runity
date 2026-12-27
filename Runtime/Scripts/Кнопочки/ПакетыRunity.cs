#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

// Изменения зависимостей выполняет UPM. Очистка общего кеша требует отдельного подтверждения.
internal sealed class ПакетыRunity : EditorWindow
{
    ListRequest список;
    RemoveRequest удаление;
    AddRequest добавление;
    ClearCacheRequest очистка;
    PackageInfo[] пакеты = Array.Empty<PackageInfo>();
    readonly List<string> корни = new();
    readonly Dictionary<string, List<string>> использование = new();
    readonly List<string> неизвестные = new();
    Vector2 прокрутка;
    string поиск = "", сообщение = "";
    string КлючУстановки => "Runity.ProBuilder.Install." + Application.dataPath;
    bool проверяемУстановку;

    [MenuItem("Runity/Проект/Пакеты и зависимости", false, 301)]
    static void Открыть() => GetWindow<ПакетыRunity>("Пакеты Runity");

    [MenuItem("Runity/Редакторы/Модели и ProBuilder", false, 207)]
    static void Модели()
    {
        var установленные = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages();
        if (установленные.Any(п => п.name == "com.unity.probuilder") &&
            EditorApplication.ExecuteMenuItem("Tools/ProBuilder/ProBuilder Window")) return;
        var окно = GetWindow<ПакетыRunity>("Пакеты Runity");
        окно.сообщение = "ProBuilder — необязательный редактор геометрии. Установите его здесь или откройте через меню Tools → ProBuilder.";
    }

    string КлючКорней => "Runity.PackageRoots." + Application.dataPath;
    void OnEnable()
    {
        корни.Clear();
        корни.AddRange(EditorPrefs.GetString(КлючКорней, "").Split('\n').Where(p => !string.IsNullOrEmpty(p)));
        проверяемУстановку = !string.IsNullOrEmpty(SessionState.GetString(КлючУстановки, ""));
        ОбновитьПроектов();
        Обновить();
    }
    void OnDisable() => EditorApplication.update -= Шаг;
    void Обновить()
    {
        if (список != null || удаление != null || добавление != null || очистка != null) return;
        список = Client.List(true, true);
        EditorApplication.update -= Шаг;
        EditorApplication.update += Шаг;
    }

    void Шаг()
    {
        if (список != null && список.IsCompleted)
        {
            if (список.Status == StatusCode.Success) пакеты = список.Result.ToArray();
            else сообщение = список.Error?.message ?? "Не удалось получить список пакетов.";
            список = null;
        }
        bool обновить = false;
        if (удаление != null && удаление.IsCompleted)
        {
            сообщение = удаление.Status == StatusCode.Success ? "Пакет удалён из проекта." : удаление.Error?.message;
            удаление = null;
            обновить = true;
        }
        if (добавление != null && добавление.IsCompleted)
        {
            bool успешно = добавление.Status == StatusCode.Success;
            сообщение = успешно ? "Пакет получен. Ожидается импорт и перекомпиляция." :
                "Ошибка установки: " + (добавление.Error?.message ?? "Проверьте Package Manager.");
            if (!успешно) { проверяемУстановку = false; SessionState.EraseString(КлючУстановки); }
            добавление = null;
            обновить = true;
        }
        if (очистка != null && очистка.IsCompleted)
        {
            сообщение = очистка.Status == StatusCode.Success ? "Общий кеш UPM очищен." : очистка.Error?.message;
            очистка = null;
            обновить = true;
        }
        if (обновить) { ОбновитьПроектов(); Обновить(); }
        if (проверяемУстановку && список == null && добавление == null && !EditorApplication.isCompiling && !EditorApplication.isUpdating)
        {
            проверяемУстановку = false;
            bool установлен = пакеты.Any(п => п.name == "com.unity.probuilder");
            сообщение = установлен ? "ProBuilder установлен. Можно открыть редактор моделей." :
                "Установка ProBuilder не подтверждена. Проверьте Console и Package Manager, затем повторите установку.";
            SessionState.EraseString(КлючУстановки);
        }
        if (список == null && удаление == null && добавление == null && очистка == null && !проверяемУстановку) EditorApplication.update -= Шаг;
        Repaint();
    }

    void ОбновитьПроектов()
    {
        использование.Clear();
        неизвестные.Clear();
        var проекты = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        проекты.Add(Path.GetFullPath(Path.Combine(Application.dataPath, "..")));
        foreach (string корень in корни)
        {
            try
            {
                if (File.Exists(Path.Combine(корень, "Packages", "manifest.json"))) проекты.Add(корень);
                else foreach (string папка in Directory.EnumerateDirectories(корень))
                    if ((File.GetAttributes(папка) & FileAttributes.ReparsePoint) == 0 &&
                        File.Exists(Path.Combine(папка, "Packages", "manifest.json"))) проекты.Add(папка);
            }
            catch (Exception) { неизвестные.Add(корень); }
        }
        foreach (string проект in проекты)
        {
            try
            {
                string файл = Path.Combine(проект, "Packages", "packages-lock.json");
                if (!File.Exists(файл))
                {
                    неизвестные.Add(проект + " (нет packages-lock.json, видны только прямые зависимости)");
                    файл = Path.Combine(проект, "Packages", "manifest.json");
                }
                var json = ПростойJSON.Разобрать(File.ReadAllText(файл)) as Dictionary<string, object>;
                if (json == null || !json.TryGetValue("dependencies", out object deps) ||
                    deps is not Dictionary<string, object> зависимости) throw new InvalidDataException();
                foreach (string имя in зависимости.Keys)
                {
                    if (!использование.TryGetValue(имя, out List<string> списокПроектов))
                        использование[имя] = списокПроектов = new List<string>();
                    списокПроектов.Add(проект);
                }
            }
            catch (Exception) { неизвестные.Add(проект); }
        }
    }

    bool НуженДругому(string имя) => пакеты.Any(п => п.name != имя &&
        п.dependencies.Any(з => з.name == имя));

    [Serializable]
    sealed class ОписаниеСборки { public string name; }

    // Проверяем сохранённые ссылки проекта и явные упоминания типов и сборок в исходниках.
    // Динамическая загрузка и сгенерированный код требуют ручной проверки.
    static List<string> НайтиСсылки(string имя, out bool завершено)
    {
        string префикс = "Packages/" + имя + "/";
        string[] пути = AssetDatabase.GetAllAssetPaths();
        var имена = new HashSet<string>();
        foreach (string путь in пути.Where(п => п.StartsWith(префикс, StringComparison.Ordinal)))
        {
            if (путь.EndsWith(".asmdef", StringComparison.OrdinalIgnoreCase))
            {
                var описание = AssetDatabase.LoadAssetAtPath<UnityEditorInternal.AssemblyDefinitionAsset>(путь);
                string сборка = описание != null ? JsonUtility.FromJson<ОписаниеСборки>(описание.text)?.name : null;
                if (!string.IsNullOrEmpty(сборка)) имена.Add(сборка);
                имена.Add("GUID:" + AssetDatabase.AssetPathToGUID(путь));
            }
            if (!путь.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) continue;
            var скрипт = AssetDatabase.LoadAssetAtPath<MonoScript>(путь);
            if (скрипт == null) continue;
            foreach (Match совпадение in Regex.Matches(скрипт.text, @"\bnamespace\s+([A-Za-z_][\w.]*)"))
            {
                string пространство = совпадение.Groups[1].Value;
                if (пространство.Contains(".")) имена.Add(пространство);
            }
            Type тип = скрипт.GetClass();
            if (тип != null && string.IsNullOrEmpty(тип.Namespace) && тип.Name.Length >= 5) имена.Add(тип.Name);
        }
        Regex текстовыеСсылки = имена.Count == 0 ? null : new Regex(
            @"(?<![\w.])(?:" + string.Join("|", имена.Select(Regex.Escape)) + @")(?!\w)", RegexOptions.CultureInvariant);
        var найденные = new List<string>();
        string[] проект = пути.Where(п => п.StartsWith("Assets/", StringComparison.Ordinal) && !AssetDatabase.IsValidFolder(п)).ToArray();
        завершено = false;
        try
        {
            for (int i = 0; i < проект.Length; i++)
            {
                string путь = проект[i];
                if (!Application.isBatchMode && i % 50 == 0 && EditorUtility.DisplayCancelableProgressBar("Проверка ссылок", путь, (float)i / проект.Length))
                    return найденные;
                bool ссылка;
                if (путь.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                    ссылка = текстовыеСсылки != null && текстовыеСсылки.IsMatch(AssetDatabase.LoadAssetAtPath<MonoScript>(путь)?.text ?? "");
                else if (путь.EndsWith(".asmdef", StringComparison.OrdinalIgnoreCase))
                    ссылка = текстовыеСсылки != null && текстовыеСсылки.IsMatch(
                        AssetDatabase.LoadAssetAtPath<UnityEditorInternal.AssemblyDefinitionAsset>(путь)?.text ?? "");
                else ссылка = AssetDatabase.GetDependencies(путь, false).Any(з => з.StartsWith(префикс, StringComparison.Ordinal));
                if (ссылка) найденные.Add(путь);
                if (найденные.Count == 12) { завершено = true; return найденные; }
            }
            завершено = true;
            return найденные;
        }
        finally { EditorUtility.ClearProgressBar(); }
    }

    void Удалить(PackageInfo пакет)
    {
        if (!пакет.isDirectDependency || пакет.name == "com.zlatalgo.runity" ||
            пакет.source == PackageSource.BuiltIn || НуженДругому(пакет.name)) return;
        List<string> ссылки;
        bool завершено;
        try { ссылки = НайтиСсылки(пакет.name, out завершено); }
        catch (Exception ошибка)
        {
            сообщение = "Проверка ссылок не завершена. Пакет сохранён. " + ошибка.Message;
            return;
        }
        if (!завершено) { сообщение = "Проверка отменена. Пакет сохранён."; return; }
        if (ссылки.Count > 0)
        {
            сообщение = "Удаление остановлено. Найдены ссылки, проверьте эти файлы:\n" + string.Join("\n", ссылки);
            return;
        }
        if (!EditorUtility.DisplayDialog("Удалить пакет из проекта?",
            "UPM удалит прямую зависимость " + пакет.name + ". Ссылки не найдены. " +
            "Динамическую загрузку и сгенерированный код проверьте вручную. Сохраните изменения проекта.",
            "Удалить из проекта", "Отмена")) return;
        удаление = Client.Remove(пакет.name);
        EditorApplication.update -= Шаг;
        EditorApplication.update += Шаг;
    }

    void УстановитьProBuilder()
    {
        if (!EditorUtility.DisplayDialog("Установить ProBuilder?",
            "UPM добавит com.unity.probuilder и его зависимости в этот проект.", "Установить", "Отмена")) return;
        SessionState.SetString(КлючУстановки, "installing");
        проверяемУстановку = true;
        сообщение = "Установка ProBuilder началась. Выполняется запрос к Package Manager.";
        try { добавление = Client.Add("com.unity.probuilder"); }
        catch (Exception ошибка)
        {
            проверяемУстановку = false;
            SessionState.EraseString(КлючУстановки);
            сообщение = "Не удалось начать установку: " + ошибка.Message;
            return;
        }
        EditorApplication.update -= Шаг;
        EditorApplication.update += Шаг;
    }

    void ОчиститьКеш()
    {
        if (!EditorUtility.DisplayDialog("Очистить общий кеш UPM?",
            "Unity очистит общий кеш всех пакетов реестра. Проекты сохранят свои зависимости, но при следующей установке пакеты могут потребовать интернет. Список проектов ограничен указанными папками.",
            "Очистить общий кеш", "Отмена")) return;
        очистка = Client.ClearCache();
        EditorApplication.update -= Шаг;
        EditorApplication.update += Шаг;
    }

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Список показывает зависимости выбранных проектов. Перед удалением проверяются ссылки из ассетов и явные упоминания в коде. Динамические ссылки требуют ручной проверки. Очистка кеша действует на всю Unity.", MessageType.Info);
        bool занят = список != null || удаление != null || добавление != null || очистка != null;
        using (new EditorGUI.DisabledScope(занят))
        {
            if (GUILayout.Button("Обновить список")) { ОбновитьПроектов(); Обновить(); }
            if (GUILayout.Button("Добавить папку с проектами"))
            {
                string путь = EditorUtility.OpenFolderPanel("Папка с проектами Unity", "", "");
                if (!string.IsNullOrEmpty(путь) && !корни.Contains(путь))
                {
                    корни.Add(путь);
                    EditorPrefs.SetString(КлючКорней, string.Join("\n", корни));
                    ОбновитьПроектов();
                }
            }
            for (int i = корни.Count - 1; i >= 0; i--)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(корни[i], EditorStyles.miniLabel);
                bool убрать = GUILayout.Button("Убрать", GUILayout.Width(65));
                EditorGUILayout.EndHorizontal();
                if (!убрать) continue;
                корни.RemoveAt(i);
                EditorPrefs.SetString(КлючКорней, string.Join("\n", корни));
                ОбновитьПроектов();
            }
            if (GUILayout.Button("Очистить общий кеш UPM")) ОчиститьКеш();
            if (!пакеты.Any(п => п.name == "com.unity.probuilder") && GUILayout.Button("Установить ProBuilder")) УстановитьProBuilder();
            if (пакеты.Any(п => п.name == "com.unity.probuilder") && GUILayout.Button("Открыть ProBuilder"))
                if (!EditorApplication.ExecuteMenuItem("Tools/ProBuilder/ProBuilder Window"))
                    сообщение = "Откройте инструменты ProBuilder в меню Tools.";
        }
        if (проверяемУстановку || добавление != null)
            EditorGUILayout.HelpBox(EditorApplication.isCompiling || EditorApplication.isUpdating
                ? "Ожидается импорт или перекомпиляция Unity."
                : "Выполняется установка ProBuilder. После перезагрузки домена состояние будет проверено.", MessageType.Info);
        if (!string.IsNullOrEmpty(сообщение)) EditorGUILayout.HelpBox(сообщение, MessageType.None);
        if (неизвестные.Count > 0) EditorGUILayout.HelpBox("Не удалось прочитать: " + string.Join(", ", неизвестные), MessageType.Warning);
        поиск = EditorGUILayout.TextField("Поиск пакета", поиск);
        прокрутка = EditorGUILayout.BeginScrollView(прокрутка);
        foreach (PackageInfo пакет in пакеты.OrderBy(п => п.name))
        {
            if (!пакет.name.Contains(поиск, StringComparison.OrdinalIgnoreCase)) continue;
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(пакет.name + "  " + пакет.version, EditorStyles.boldLabel);
            if (использование.TryGetValue(пакет.name, out var проекты))
                foreach (string проект in проекты) EditorGUILayout.LabelField(проект, EditorStyles.miniLabel);
            else EditorGUILayout.LabelField("В проверенных проектах не найден", EditorStyles.miniLabel);
            bool защищён = пакет.name == "com.zlatalgo.runity" || пакет.source == PackageSource.BuiltIn || НуженДругому(пакет.name);
            if (пакет.isDirectDependency)
                using (new EditorGUI.DisabledScope(занят || защищён))
                    if (GUILayout.Button(защищён ? "Нужен другим пакетам или защищён" : "Удалить из текущего проекта")) Удалить(пакет);
            EditorGUILayout.EndVertical();
        }
        EditorGUILayout.EndScrollView();
    }
}
#endif
