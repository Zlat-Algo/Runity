#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Копируется вместе с RunityStage008Probe.cs в Runtime/Scripts отдельного пустого проекта.
// Запуск: -batchmode -nographics -executeMethod Stage008Unity.Run (без -quit).
public static class Stage008Unity
{
    const string Активна = "Runity.Stage008.Active";
    const string Папка = "Runity.Stage008.Folder";
    const string Код = "Runity.Stage008.Code";
    static int проверок, загрузок;
    static IEnumerator тест;
    static double крайнийСрок;
    static readonly BindingFlags Поля = BindingFlags.Instance | BindingFlags.NonPublic;

    static void Проверить(bool условие, string описание)
    {
        if (!условие) throw new InvalidOperationException(описание);
        проверок++;
    }

    static void Поле(object объект, string имя, object значение)
        => объект.GetType().GetField(имя, Поля).SetValue(объект, значение);

    static T Значение<T>(object объект, string имя)
        => (T)объект.GetType().GetField(имя, Поля).GetValue(объект);

    static string Каталог => SessionState.GetString(Папка, "");
    static string Суффикс => SessionState.GetString(Код, "");
    static string Слот(string имя) => "Stage008." + Суффикс + "." + имя;
    static string СтараяКлавиша(string имя, int индекс) => "Runity.Задание." + имя + "." + индекс;
    static T Ассет<T>(string имя) where T : Object => AssetDatabase.LoadAssetAtPath<T>(Каталог + "/" + имя);
    static GameObject Объект(string имя) => GameObject.Find(имя);

    static Задание СоздатьЗадание(string путь)
    {
        var задание = ScriptableObject.CreateInstance<Задание>();
        задание.цели.Clear();
        задание.цели.Add(new ЦельЗадания { метка = "А", описание = "Первая", сколько = 5 });
        задание.цели.Add(new ЦельЗадания { метка = "Б", описание = "Вторая", сколько = 5 });
        AssetDatabase.CreateAsset(задание, путь);
        return задание;
    }

    [MenuItem("Runity/Проверки/Этап 008 (пустой проект)")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.sceneCount != 1
            || SceneManager.GetActiveScene().rootCount != 0 || SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Запустите в отдельном пустом проекте.");

        string код = Guid.NewGuid().ToString("N");
        string имя = "__RunityStage008_" + код;
        string папка = "Assets/" + имя;
        AssetDatabase.CreateFolder("Assets", имя);
        SessionState.SetString(Папка, папка);
        SessionState.SetString(Код, код);
        AssetDatabase.CreateFolder(папка, "A");
        AssetDatabase.CreateFolder(папка, "B");

        var задание = СоздатьЗадание(папка + "/Quest_" + код + ".asset");
        string староеИмя = задание.name;
        var а = СоздатьЗадание(папка + "/A/Одинаковое.asset");
        var б = СоздатьЗадание(папка + "/B/Одинаковое.asset");
        ПодготовкаЗаданий.Подготовить();
        Проверить(!string.IsNullOrEmpty(задание.идентификатор), "Номер задания");
        Проверить(!а.можноПеренестиСтарое && !б.можноПеренестиСтарое, "Совпадающие имена блокируют перенос");
        PlayerPrefs.SetInt(СтараяКлавиша(староеИмя, 0), 2);
        PlayerPrefs.SetInt(СтараяКлавиша(староеИмя, 1), 1);
        PlayerPrefs.SetInt(СтараяКлавиша("Одинаковое", 0), 4);
        AssetDatabase.RenameAsset(AssetDatabase.GetAssetPath(задание), "Renamed_" + код);
        задание.цели.Reverse();
        EditorUtility.SetDirty(задание);
        ПодготовкаЗаданий.Подготовить();
        AssetDatabase.SaveAssets();

        var образец = new GameObject("Enemy");
        образец.AddComponent<Сохраняемый>();
        образец.AddComponent<Счётчик>();
        var префаб = PrefabUtility.SaveAsPrefabAsset(образец, папка + "/Enemy.prefab");
        Object.DestroyImmediate(образец);
        var компонентПрефаба = префаб.GetComponent<Сохраняемый>();

        var сцена = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var оригинал = new GameObject("Original");
        оригинал.AddComponent<Сохраняемый>();
        var первый = оригинал.AddComponent<Счётчик>();
        var второй = оригинал.AddComponent<Счётчик>();
        первый.начальное = 3;
        второй.начальное = 4;
        Проверить(!string.IsNullOrEmpty(первый.идентификатор) && первый.идентификатор != второй.идентификатор,
            "Разные номера счётчиков");
        ComponentUtility.MoveComponentUp(второй);
        оригинал.AddComponent<RunityStage008Probe>();
        оригинал.AddComponent<Инвентарь>();
        var один = new GameObject("Single");
        один.AddComponent<Сохраняемый>();
        один.AddComponent<Счётчик>().начальное = 7;
        new GameObject("Deleted").AddComponent<Сохраняемый>();

        var каталог = new GameObject("Registry").AddComponent<ПрефабыСохранений>();
        Поле(каталог, "_префабы", new List<Сохраняемый> { компонентПрефаба });
        typeof(ПрефабыСохранений).GetMethod("ПодготовитьПрефабы", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        Проверить(компонентПрефаба.ключПрефаба == AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(префаб)),
            "Каталог подготовил номер префаба");
        var журнал = new GameObject("Journal").AddComponent<ЖурналЗаданий>();
        журнал.сохранять = true;
        журнал.сразуВзятые.Add(задание);
        EditorUtility.SetDirty(журнал);
        EditorSceneManager.MarkSceneDirty(сцена);
        EditorSceneManager.SaveScene(сцена, папка + "/TestScene.unity");
        AssetDatabase.SaveAssets();
        SessionState.SetBool(Активна, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void Подключить()
    {
        EditorApplication.playModeStateChanged -= ПриСменеРежима;
        EditorApplication.playModeStateChanged += ПриСменеРежима;
    }

    static void ПриСменеРежима(PlayModeStateChange режим)
    {
        if (!SessionState.GetBool(Активна, false)) return;
        if (режим == PlayModeStateChange.EnteredPlayMode)
        {
            проверок = 0;
            загрузок = 0;
            Сохраняемый.играЗагружена += () => загрузок++;
            тест = Проверки();
            крайнийСрок = EditorApplication.timeSinceStartup + 120;
            EditorApplication.update += Шаг;
        }
        if (режим == PlayModeStateChange.EnteredEditMode)
        {
            int код = SessionState.GetInt(Код + ".result", 1);
            SessionState.SetBool(Активна, false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (AssetDatabase.IsValidFolder(Каталог)) AssetDatabase.DeleteAsset(Каталог);
            if (Application.isBatchMode) EditorApplication.Exit(код);
        }
    }

    static void Шаг()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > крайнийСрок) throw new TimeoutException("Время проверки истекло");
            if (тест.MoveNext()) return;
            Debug.Log($"PASS Runity 008: {проверок} проверок");
            SessionState.SetInt(Код + ".result", 0);
        }
        catch (Exception ошибка)
        {
            Debug.LogException(ошибка);
            SessionState.SetInt(Код + ".result", 1);
        }
        EditorApplication.update -= Шаг;
        EditorApplication.ExitPlaymode();
    }

    static int Врагов() => Object.FindObjectsByType<Сохраняемый>(FindObjectsInactive.Include)
        .Count(с => с.gameObject.name.StartsWith("Enemy", StringComparison.Ordinal));

    static IEnumerator Проверки()
    {
        int кадр = Time.frameCount + 3;
        while (Time.frameCount < кадр) yield return null;
        var задание = Ассет<Задание>("Renamed_" + Суффикс + ".asset");
        var журнал = ЖурналЗаданий.главный;
        Проверить(журнал != null && журнал.Взято(задание), "Начальное задание");
        Проверить((int)журнал.Прогресс(задание, 0) == 1 && (int)журнал.Прогресс(задание, 1) == 2,
            "Старый прогресс после переименования и перестановки");
        var а = Ассет<Задание>("A/Одинаковое.asset");
        var б = Ассет<Задание>("B/Одинаковое.asset");
        журнал.Взять(а); журнал.Взять(б);
        Проверить((int)журнал.Прогресс(а, 0) == 0 && (int)журнал.Прогресс(б, 0) == 0
            && PlayerPrefs.GetInt(СтараяКлавиша("Одинаковое", 0)) == 4, "Неоднозначный старый ключ сохранён");
        журнал.Отказаться(а); журнал.Отказаться(б);
        журнал.Отметить((Строка)"А", 1);

        var оригинал = Объект("Original");
        var счётчики = оригинал.GetComponents<Счётчик>();
        string первыйНомер = счётчики[0].идентификатор, второйНомер = счётчики[1].идентификатор;
        счётчики[0].Установить(11); счётчики[1].Установить(22);
        оригинал.GetComponent<Инвентарь>().ВосстановитьЯчейки(
            new List<string> { "Пропавшая вещь" }, new List<int> { 2 }, new List<string> { "missing-item-" + Суффикс });
        var враг = Object.Instantiate(Ассет<GameObject>("Enemy.prefab"));
        Проверить(!string.IsNullOrEmpty(враг.GetComponent<Сохраняемый>().ключПрефаба), "Копия имеет номер префаба");
        враг.transform.position = new Vector3(3, 4, 5);
        Object.Destroy(Объект("Deleted"));
        кадр = Time.frameCount + 2;
        while (Time.frameCount < кадр) yield return null;

        string настройка = "Stage008.Setting." + Суффикс;
        PlayerPrefs.SetString(настройка, "настройка");
        Сохраняемый.СохранитьИгру(Слот("A"));
        string jsonA = PlayerPrefs.GetString("Runity.Игра." + Слот("A"));
        счётчики[0].Установить(99);
        Сохраняемый.СохранитьИгру(Слот("B"));
        string jsonB = PlayerPrefs.GetString("Runity.Игра." + Слот("B"));
        Проверить(jsonA != jsonB && jsonA.Contains("missing-item-" + Суффикс), "Независимые слоты и номер отсутствующей вещи");

        int до = загрузок;
        Сохраняемый.ЗагрузитьИгру(Слот("A"));
        while (загрузок == до) yield return null;
        оригинал = Объект("Original");
        счётчики = оригинал.GetComponents<Счётчик>();
        Проверить(счётчики.Single(с => с.идентификатор == первыйНомер).значение == (Число)11
            && счётчики.Single(с => с.идентификатор == второйНомер).значение == (Число)22, "Счётчики по номерам");
        Проверить(оригинал.GetComponent<RunityStage008Probe>().увидел == 11, "Состояние доступно в Start");
        Проверить(Объект("Deleted") == null && Врагов() == 1, "Удалённый объект и один враг");
        var живой = Object.FindObjectsByType<Сохраняемый>(FindObjectsInactive.Include)
            .Single(с => с.gameObject.name.StartsWith("Enemy", StringComparison.Ordinal));
        Проверить(живой.transform.position == new Vector3(3, 4, 5), "Положение динамического объекта");
        Проверить((int)ЖурналЗаданий.главный.Прогресс(задание, 1) == 3, "Прогресс задания в слоте");
        Проверить(PlayerPrefs.GetString(настройка) == "настройка"
            && PlayerPrefs.GetString("Runity.Игра." + Слот("B")) == jsonB, "Настройки и другой слот сохранены");

        var типСнимка = typeof(Сохраняемый).GetNestedType("СнимокИгры", BindingFlags.NonPublic);
        var применить = typeof(Сохраняемый).GetMethod("Применить", BindingFlags.Static | BindingFlags.NonPublic);
        var снимок = JsonUtility.FromJson(jsonA, типСнимка);
        применить.Invoke(null, new object[] { снимок, SceneManager.GetActiveScene() });
        применить.Invoke(null, new object[] { снимок, SceneManager.GetActiveScene() });
        Проверить(Врагов() == 1, "Повторное применение снимка не дублирует объект");

        Сохраняемый.СохранитьИгру(Слот("A"));
        Проверить(PlayerPrefs.GetString("Runity.Игра." + Слот("A")).Contains("missing-item-" + Суффикс),
            "Повторная запись сохраняет номер отсутствующей вещи");
        до = загрузок;
        Сохраняемый.ЗагрузитьИгру(Слот("A"));
        while (загрузок == до) yield return null;
        Проверить(Врагов() == 1, "Повторная загрузка не дублирует объект");

        string ключA = "Runity.Игра." + Слот("A");
        string текущий = PlayerPrefs.GetString(ключA);
        string номерПрефаба = Ассет<GameObject>("Enemy.prefab").GetComponent<Сохраняемый>().ключПрефаба;
        Проверить(!string.IsNullOrEmpty(номерПрефаба) && текущий.Contains(номерПрефаба), "Номер префаба в слоте");
        PlayerPrefs.SetString("Runity.Игра." + Слот("Missing"), текущий.Replace(номерПрефаба, "missing-prefab"));
        до = загрузок;
        Сохраняемый.ЗагрузитьИгру(Слот("Missing"));
        while (загрузок == до) yield return null;
        Проверить(Врагов() == 0, "Отсутствующий префаб не создаётся");
        Сохраняемый.СохранитьИгру(Слот("Missing"));
        string пропуск = PlayerPrefs.GetString("Runity.Игра." + Слот("Missing"));
        Проверить(пропуск.Contains("missing-prefab"), "Данные отсутствующего префаба сохранены");
        PlayerPrefs.SetString("Runity.Игра." + Слот("Missing"), пропуск.Replace("missing-prefab", номерПрефаба));
        до = загрузок;
        Сохраняемый.ЗагрузитьИгру(Слот("Missing"));
        while (загрузок == до) yield return null;
        Проверить(Врагов() == 1, "Возвращённый префаб восстанавливается");

        string номерОригинала = Значение<string>(Объект("Original").GetComponent<Сохраняемый>(), "_номер");
        string номерОдного = Значение<string>(Объект("Single").GetComponent<Сохраняемый>(), "_номер");
        var старое = new СтарыйСлот { сцена = "TestScene", объекты = new List<СтарыйОбъект>
        {
            new СтарыйОбъект { номер = номерОригинала, включён = true, счётчики = new List<int> { 40, 50 } },
            new СтарыйОбъект { номер = номерОдного, включён = true, счётчики = new List<int> { 60 } }
        } };
        PlayerPrefs.SetString("Runity.Игра." + Слот("Old"), JsonUtility.ToJson(старое));
        до = загрузок;
        Сохраняемый.ЗагрузитьИгру(Слот("Old"));
        while (загрузок == до) yield return null;
        Проверить((int)Объект("Single").GetComponent<Счётчик>().значение == 60, "Старый однозначный счётчик");
        Проверить((int)Объект("Original").GetComponent<Счётчик>().значение != 40, "Старые неоднозначные счётчики не перепутаны");
        Сохраняемый.СохранитьИгру(Слот("Old"));
        Проверить(PlayerPrefs.GetString("Runity.Игра." + Слот("Old")).Contains("[40,50]"), "Старые значения сохранены");
        foreach (string имя in new[] { "A", "B", "Missing", "Old" }) PlayerPrefs.DeleteKey("Runity.Игра." + Слот(имя));
        PlayerPrefs.DeleteKey(настройка);
        PlayerPrefs.DeleteKey(СтараяКлавиша(задание.староеИмя, 0));
        PlayerPrefs.DeleteKey(СтараяКлавиша(задание.староеИмя, 1));
        PlayerPrefs.DeleteKey(СтараяКлавиша("Одинаковое", 0));
        PlayerPrefs.Save();
    }

    [Serializable] class СтарыйСлот { public string сцена; public List<СтарыйОбъект> объекты; }
    [Serializable] class СтарыйОбъект
    {
        public string номер;
        public bool включён;
        public int здоровье = -1;
        public List<int> счётчики;
    }
}
#endif
