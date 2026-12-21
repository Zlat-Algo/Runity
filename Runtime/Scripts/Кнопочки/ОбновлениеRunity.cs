#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Подгоняет проект под новую версию Runity, чтобы ничего не приходилось править руками.
/// Переименованные компоненты Unity исправляет в скриптах сам (атрибут MovedFrom), переименованные поля не теряются (FormerlySerializedAs),
/// а всё остальное делают шаги обновления ниже: они выполняются один раз, когда проект открывается с новой версией Runity
/// </summary>
[InitializeOnLoad]
public static class ОбновлениеRunity
{
    const string файлВерсии = "ProjectSettings/RunityВерсия.txt";
    const string файлХода = "ProjectSettings/RunityОбновление.txt";

    // Шаги обновления: с какой версии шаг нужен, что он делает и сам шаг. Новые шаги добавляются в конец
    static readonly (string версия, string описание, Action шаг)[] шаги =
    {
        ("1.3.0", "модели glTF и .blend переимпортированы: у них новые настройки (матовая поверхность, скелет, анимации)", ПереимпортироватьМодели),
        ("1.3.0", "у сетевых образцов восстановлены Сетевой мост и синхронизация положения (раньше они терялись при сохранении образца)", ПочинитьСетевыеОбразцы),
        ("1.9.0", "предложено записать настройки сцен и префабов в новом виде (меню Runity - Обновить проект)", () => ОбновлениеПроекта.Предложить("1.9.0")),
        ("1.11.3", "предложено обновить однозначные прямые привязки событий (меню Runity - Обновить проект)", () => ОбновлениеПроекта.Предложить("1.11.3")),
    };

    static ОбновлениеRunity()
    {
        EditorApplication.delayCall += Проверить;
    }

    /// <summary>
    /// Версия Runity, которая сейчас стоит в проекте
    /// </summary>
    public static string текущаяВерсия
    {
        get
        {
            string файл = НайтиОписаниеПакета(ЭтотФайл());
            if (файл == null) return "0.0.0";
            Match версия = Regex.Match(File.ReadAllText(файл), "\"version\"\\s*:\\s*\"(?<v>[^\"]+)\"");
            return версия.Success ? версия.Groups["v"].Value : "0.0.0";
        }
    }

    [MenuItem("Runity/Повторить обновление версии", false, 52)]
    static void Проверить()
    {
        string новая = текущаяВерсия;
        // Проект открыт с Runity впервые - обновлять нечего
        if (!File.Exists(файлВерсии))
        {
            File.WriteAllText(файлВерсии, новая);
            return;
        }

        string старая = File.ReadAllText(файлВерсии).Trim();
        if (Сравнить(старая, новая) >= 0) return;

        // Журнал относится только к этой паре версий. Записываем индекс после каждого шага,
        // чтобы после ошибки не повторять уже завершённые действия той же версии.
        string заголовок = старая + " -> " + новая;
        string[] журнал = File.Exists(файлХода) ? File.ReadAllLines(файлХода) : Array.Empty<string>();
        HashSet<int> завершены = журнал.Length > 0 && журнал[0] == заголовок
            ? new HashSet<int>(журнал.Skip(1).Select(строка => int.TryParse(строка, out int i) ? i : -1))
            : new HashSet<int>();
        List<string> сделано = new List<string>();
        for (int i = 0; i < шаги.Length; i++)
        {
            (string версия, string описание, Action шаг) = шаги[i];
            if (Сравнить(версия, старая) <= 0 || Сравнить(версия, новая) > 0 || завершены.Contains(i)) continue;
            try
            {
                шаг();
                завершены.Add(i);
                File.WriteAllLines(файлХода, new[] { заголовок }.Concat(завершены.OrderBy(n => n).Select(n => n.ToString())));
                сделано.Add(описание);
            }
            catch (Exception ошибка)
            {
                Debug.LogWarning($"Runity: шаг обновления «{описание}» не выполнен: {ошибка.Message}. Версия не изменена; повторите через меню Runity - Повторить обновление версии или при следующем запуске редактора.");
                return;
            }
        }

        ПроверитьПотерянныеСкрипты();
        File.WriteAllText(файлВерсии, новая);
        if (File.Exists(файлХода)) File.Delete(файлХода);
        Debug.Log($"Runity обновлён с версии {старая} до {новая}." + (сделано.Count > 0 ? " Проект подогнан сам:\n- " + string.Join("\n- ", сделано) : ""));
    }

    /// <summary>
    /// Сравнивает версии вида 1.2.0: меньше нуля - первая старше, больше - новее
    /// </summary>
    public static int Сравнить(string первая, string вторая)
    {
        int[] Числа(string версия) => версия.Split('.').Select(часть => int.TryParse(new string(часть.TakeWhile(char.IsDigit).ToArray()), out int число) ? число : 0).ToArray();
        int[] a = Числа(первая), b = Числа(вторая);
        for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
        {
            int x = i < a.Length ? a[i] : 0, y = i < b.Length ? b[i] : 0;
            if (x != y) return x.CompareTo(y);
        }
        return 0;
    }

    static void ПереимпортироватьМодели()
    {
        foreach (string путь in AssetDatabase.GetAllAssetPaths().Where(п => ОбновлениеПроекта.МожноИзменять(п) && (п.EndsWith(".glb") || п.EndsWith(".gltf") || п.EndsWith(".blend"))))
            AssetDatabase.ImportAsset(путь, ImportAssetOptions.ForceUpdate);
    }

    // Сетевой мост и синхронизация жили в чужом файле, и Unity не сохранял их в образцах: на их месте остались потерянные скрипты
    static void ПочинитьСетевыеОбразцы()
    {
        Type сетевойОбъект = Type.GetType("СетевойОбъект, com.zlatalgo.runity.network");
        if (сетевойОбъект == null) return;
        Type мост = Type.GetType("СетевойМост, com.zlatalgo.runity.network");
        Type синхронизация = Type.GetType("ВладельческаяСинхронизация, com.zlatalgo.runity.network");
        if (мост == null || синхронизация == null)
            throw new InvalidOperationException("Не найдены компоненты сетевого обновления Runity");

        bool нужнаРучнаяПроверка = false;
        foreach (string путь in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath))
        {
            if (!ОбновлениеПроекта.МожноИзменять(путь) || !путь.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) continue;
            GameObject образец = AssetDatabase.LoadAssetAtPath<GameObject>(путь);
            if (образец == null || образец.GetComponentInChildren(сетевойОбъект, true) == null) continue;

            GameObject содержимое = PrefabUtility.LoadPrefabContents(путь);
            try
            {
                Component[] объекты = содержимое.GetComponentsInChildren(сетевойОбъект, true);
                if (содержимое.GetComponentsInChildren<Transform>(true).Any(часть => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(часть.gameObject) > 0))
                {
                    Debug.LogWarning($"Runity: в {путь} есть неизвестные отсутствующие скрипты. Автоматически определить их принадлежность и обновить префаб нельзя; данные сохранены, проверьте префаб вручную.");
                    нужнаРучнаяПроверка = true;
                    continue;
                }
                bool изменён = false;
                foreach (Component объект in объекты)
                {
                    GameObject носитель = объект.gameObject;
                    if (носитель.GetComponent(мост) == null)
                    {
                        if (носитель.AddComponent(мост) == null) throw new InvalidOperationException($"Не удалось добавить сетевой мост в {путь}");
                        изменён = true;
                    }
                    bool синхронизировать = new SerializedObject(объект).FindProperty("_синхронизироватьПоложение")?.FindPropertyRelative("значение")?.boolValue ?? true;
                    if (синхронизировать && носитель.GetComponent(синхронизация) == null)
                    {
                        if (носитель.AddComponent(синхронизация) == null) throw new InvalidOperationException($"Не удалось добавить синхронизацию в {путь}");
                        изменён = true;
                    }
                }
                if (изменён && PrefabUtility.SaveAsPrefabAsset(содержимое, путь) == null)
                    throw new IOException($"Не удалось сохранить префаб {путь}");
            }
            finally { PrefabUtility.UnloadPrefabContents(содержимое); }
        }
        if (нужнаРучнаяПроверка)
            throw new InvalidOperationException("Сетевые префабы с неизвестными отсутствующими скриптами требуют ручной проверки");
    }

    // Если после обновления на открытых сценах есть объекты с потерянными скриптами - сообщаем, где они
    static void ПроверитьПотерянныеСкрипты()
    {
        int потеряно = 0;
        for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
        {
            foreach (GameObject корень in UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).GetRootGameObjects())
                foreach (Transform часть in корень.GetComponentsInChildren<Transform>(true))
                    if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(часть.gameObject) > 0)
                    {
                        потеряно++;
                        Debug.LogWarning($"У объекта «{часть.name}» потерян скрипт - возможно, компонент переименован или удалён", часть.gameObject);
                    }
        }
        if (потеряно > 0) Debug.LogWarning($"Runity: объектов с потерянными скриптами: {потеряно}. Щёлкните по сообщениям выше, чтобы найти их");
    }

    static string ЭтотФайл([CallerFilePath] string путь = "") => путь;

    static string НайтиОписаниеПакета(string откуда)
    {
        for (DirectoryInfo папка = File.Exists(откуда) ? new FileInfo(откуда).Directory : null; папка != null; папка = папка.Parent)
        {
            string файл = Path.Combine(папка.FullName, "package.json");
            if (File.Exists(файл) && File.ReadAllText(файл).Contains("\"com.zlatalgo.runity\"")) return файл;
        }
        return null;
    }
}
#endif
