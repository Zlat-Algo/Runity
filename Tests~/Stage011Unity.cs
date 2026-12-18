#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Скопируйте в Assets/Editor чистого проекта с Runity. Запускайте без -quit.
public static class Stage011Unity
{
    const string Active = "Runity.Stage011.Active", Folder = "Runity.Stage011.Folder",
        Result = "Runity.Stage011.Result", Code = "Runity.Stage011.Code";
    const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks, loads;
    static IEnumerator test;
    static double deadline;
    static string Path => SessionState.GetString(Folder, "");
    static string Slot => "Stage011." + SessionState.GetString(Code, "");

    static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        checks++;
    }

    static Type PackageType(string name) => typeof(Событие).Assembly.GetType(name, true);

    static void Bind(SerializedProperty property, Component target, string method, Type[] parameters)
    {
        var variants = (IEnumerable)typeof(Событие).GetMethod("Варианты", Static)
            .Invoke(null, new object[] { target.gameObject });
        object selected = null;
        foreach (object variant in variants)
        {
            Type type = variant.GetType();
            var owner = (Component)type.GetField("владелец").GetValue(variant);
            var member = type.GetField("член").GetValue(variant) as MethodInfo;
            if (owner == target && member != null && member.Name == method &&
                member.GetParameters().Select(p => p.ParameterType).SequenceEqual(parameters))
            {
                selected = variant;
                break;
            }
        }
        Check(selected != null, "Действие отсутствует в списке: " + method);
        PackageType("СобытиеDrawer").GetMethod("ВыбратьДействие", Static)
            .Invoke(null, new[] { (object)property, selected, false });
        property.FindPropertyRelative("объект").objectReferenceValue = target.gameObject;
    }

    [MenuItem("Runity/Проверки/Этап 011 (пустой проект)")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.sceneCount != 1 ||
            SceneManager.GetActiveScene().rootCount != 0 || SceneManager.GetActiveScene().isDirty ||
            EditorBuildSettings.scenes.Length != 0 ||
            AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }).Length != 0 ||
            AssetDatabase.FindAssets("t:Задание", new[] { "Assets" }).Length != 0)
            throw new InvalidOperationException("Нужен отдельный пустой проект без сцен и заданий.");
        checks = 0;
        var help = PackageType("Справка").GetMethod("Описание", Static, null, new[] { typeof(Type), typeof(string) }, null)
            .Invoke(null, new object[] { typeof(Счётчик), "начальное" }) as string;
        Check(!string.IsNullOrWhiteSpace(help), "Описание поля из установленного пакета");
        string code = Guid.NewGuid().ToString("N");
        string folder = "Assets/__RunityStage011_" + code;
        AssetDatabase.CreateFolder("Assets", "__RunityStage011_" + code);
        SessionState.SetString(Folder, folder);
        SessionState.SetString(Code, code);
        var a = MakeQuest(folder + "/А.asset");
        var b = MakeQuest(folder + "/Б.asset");
        PackageType("ПодготовкаЗаданий").GetMethod("Подготовить", Static).Invoke(null, null);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camera = new GameObject("Камера", typeof(Camera));
        camera.tag = "MainCamera";
        Selection.activeObject = null;
        Check(EditorApplication.ExecuteMenuItem("GameObject/Runity/Интерфейс/Элементы/Текст"), "Меню текста");
        var text = Selection.activeGameObject;
        Check(text != null && text.GetComponent<Текст>() != null, "Создан русский текст");
        text.name = "Очки";
        var counter = text.AddComponent<Счётчик>();
        counter.текстДо = "Очки: ";
        counter.сохранятьПодИменем = "Stage011." + code;
        text.AddComponent<Сохраняемый>();
        ((RectTransform)text.transform).anchoredPosition = new Vector2(0, 80);
        Selection.activeObject = null;
        Check(EditorApplication.ExecuteMenuItem("GameObject/Runity/Интерфейс/Элементы/Кнопка"), "Меню кнопки");
        var button = Selection.activeGameObject.GetComponent<КнопкаИнтерфейса>();
        Check(button != null, "Создана русская кнопка");
        ((RectTransform)button.transform).anchoredPosition = new Vector2(0, -40);
        var so = new SerializedObject(button);
        var events = so.FindProperty("_приНажатии");
        var items = events.FindPropertyRelative("события");
        items.arraySize = 1;
        var first = items.GetArrayElementAtIndex(0);
        Bind(first, counter, "Прибавить", new[] { typeof(Число) });
        first.FindPropertyRelative("_int").intValue = 1;
        var drawer = Activator.CreateInstance(PackageType("СобытияDrawer"), true);
        var list = (ReorderableList)drawer.GetType().GetMethod("Init", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(drawer, new object[] { events, new GUIContent("При нажатии") });
        list.onAddCallback(list);
        Check(items.arraySize == 2 && string.IsNullOrEmpty(items.GetArrayElementAtIndex(1)
            .FindPropertyRelative("компонент").stringValue) &&
            items.GetArrayElementAtIndex(1).FindPropertyRelative("объект").objectReferenceValue == null &&
            items.GetArrayElementAtIndex(1).FindPropertyRelative("_int").intValue == 0,
            "Новое действие пустое");
        Check(items.GetArrayElementAtIndex(0).FindPropertyRelative("объект").objectReferenceValue == text,
            "Первое действие не изменилось");
        items.arraySize = 1;
        so.ApplyModifiedPropertiesWithoutUndo();

        var journal = new GameObject("Журнал").AddComponent<ЖурналЗаданий>();
        journal.сохранять = true;
        journal.сразуВзятые.Add(a);
        journal.сразуВзятые.Add(b);
        var journalData = new SerializedObject(journal);
        var available = journalData.FindProperty("_доступныеЗадания");
        available.arraySize = 2;
        available.GetArrayElementAtIndex(0).objectReferenceValue = a;
        available.GetArrayElementAtIndex(1).objectReferenceValue = b;
        journalData.ApplyModifiedPropertiesWithoutUndo();
        journal.gameObject.SetActive(false);
        var parent = new GameObject("Родитель");
        parent.AddComponent<Сохраняемый>();
        var child = new GameObject("Ребёнок");
        child.transform.SetParent(parent.transform);
        child.AddComponent<Сохраняемый>();
        var prototype = new GameObject("Составной");
        prototype.AddComponent<Сохраняемый>();
        new GameObject("Часть").transform.SetParent(prototype.transform);
        prototype.transform.GetChild(0).gameObject.AddComponent<Сохраняемый>();
        var prefab = PrefabUtility.SaveAsPrefabAsset(prototype, folder + "/Составной.prefab");
        Object.DestroyImmediate(prototype);
        var root = prefab.GetComponent<Сохраняемый>();
        typeof(Сохраняемый).GetMethod("ПодготовитьПрефаб", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(root, new object[] { AssetDatabase.AssetPathToGUID(folder + "/Составной.prefab") });
        PrefabUtility.SavePrefabAsset(prefab);
        var registry = new GameObject("Префабы").AddComponent<ПрефабыСохранений>();
        var registryData = new SerializedObject(registry);
        var prefabs = registryData.FindProperty("_префабы");
        prefabs.arraySize = 1;
        prefabs.GetArrayElementAtIndex(0).objectReferenceValue = root;
        registryData.ApplyModifiedPropertiesWithoutUndo();
        Check(EditorSceneManager.SaveScene(scene, folder + "/Игра.unity"), "Сохранена учебная сцена");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(folder + "/Игра.unity", true) };
        SessionState.SetBool(Active, true);
        SessionState.SetInt(Result, 1);
        EditorApplication.EnterPlaymode();
    }

    static Задание MakeQuest(string path)
    {
        var quest = ScriptableObject.CreateInstance<Задание>();
        quest.цели.Clear();
        quest.цели.Add(new ЦельЗадания { метка = "А", описание = "Собрать", сколько = 5 });
        AssetDatabase.CreateAsset(quest, path);
        return quest;
    }

    [InitializeOnLoadMethod]
    static void Connect()
    {
        EditorApplication.playModeStateChanged -= OnMode;
        EditorApplication.playModeStateChanged += OnMode;
    }

    static void OnMode(PlayModeStateChange mode)
    {
        if (!SessionState.GetBool(Active, false)) return;
        if (mode == PlayModeStateChange.EnteredPlayMode)
        {
            checks = 0;
            loads = 0;
            Сохраняемый.играЗагружена += () => loads++;
            test = Checks();
            deadline = EditorApplication.timeSinceStartup + 120;
            EditorApplication.update += Step;
        }
        if (mode == PlayModeStateChange.EnteredEditMode)
        {
            int result = SessionState.GetInt(Result, 1);
            SessionState.SetBool(Active, false);
            EditorBuildSettings.scenes = EditorBuildSettings.scenes
                .Where(сцена => !сцена.path.StartsWith(Path + "/", StringComparison.Ordinal)).ToArray();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            PlayerPrefs.DeleteKey("Runity.Игра." + Slot);
            PlayerPrefs.DeleteKey("Runity.Игра." + Slot + ".B");
            PlayerPrefs.DeleteKey("Runity.Игра." + Slot + ".N");
            PlayerPrefs.DeleteKey(Сохранения.КлючПрогресса("Счётчик.Stage011." + SessionState.GetString(Code, "")));
            if (AssetDatabase.IsValidFolder(Path)) AssetDatabase.DeleteAsset(Path);
            if (Application.isBatchMode) EditorApplication.Exit(result);
        }
    }

    static void Step()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException();
            if (test.MoveNext()) return;
            Debug.Log("PASS Runity 011 Unity: " + checks + " checks");
            SessionState.SetInt(Result, 0);
        }
        catch (Exception error) { Debug.LogException(error); }
        EditorApplication.update -= Step;
        EditorApplication.ExitPlaymode();
    }

    static T Find<T>() where T : Component => Object.FindObjectsByType<T>(FindObjectsInactive.Include).Single();

    static IEnumerator Checks()
    {
        int frame = Time.frameCount + 3;
        while (Time.frameCount < frame) yield return null;
        var button = Find<КнопкаИнтерфейса>();
        var counter = Find<Счётчик>();
        button.оригинал.onClick.Invoke();
        Check((int)counter.значение == 1, "Нажатие вызывает выбранное действие");
        button.оригинал.onClick.Invoke();
        Check((int)counter.значение == 2, "Повторное нажатие");
        counter.Установить(5);
        var journal = Find<ЖурналЗаданий>();
        Check(!journal.gameObject.activeSelf, "Журнал изначально выключен");
        journal.gameObject.SetActive(true);
        frame = Time.frameCount + 2;
        while (Time.frameCount < frame) yield return null;
        var a = AssetDatabase.LoadAssetAtPath<Задание>(Path + "/А.asset");
        var b = AssetDatabase.LoadAssetAtPath<Задание>(Path + "/Б.asset");
        Check(journal.Взято(a) && journal.Взято(b), "Начальные задания");
        journal.Отметить("А", 2);
        Сохраняемый.СохранитьИгру(Slot);
        string saved = PlayerPrefs.GetString("Runity.Игра." + Slot);
        var nested = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Path + "/Составной.prefab"));
        Сохраняемый.СохранитьИгру(Slot);
        Check(PlayerPrefs.GetString("Runity.Игра." + Slot) == saved,
            "Неподдерживаемый префаб не перезаписывает слот");
        Object.Destroy(nested);
        counter.Установить(9);
        journal.Отметить("А", 2);
        int before = loads;
        Сохраняемый.ЗагрузитьИгру(Slot);
        while (loads == before) yield return null;
        journal = Find<ЖурналЗаданий>();
        counter = Find<Счётчик>();
        Check(!journal.gameObject.activeSelf, "Журнал остался выключенным");
        journal.gameObject.SetActive(true);
        frame = Time.frameCount + 2;
        while (Time.frameCount < frame) yield return null;
        Check((int)journal.Прогресс(a, 0) == 2 && (int)journal.Прогресс(b, 0) == 2,
            "Прогресс восстановлен до активации журнала");
        Check((int)counter.значение == 5 && PlayerPrefs.GetInt(Сохранения.КлючПрогресса(
            "Счётчик.Stage011." + SessionState.GetString(Code, ""))) == 5, "Именованный счётчик восстановлен");
        var data = new SerializedObject(journal);
        var items = data.FindProperty("_приПрогрессе").FindPropertyRelative("события");
        items.arraySize = 1;
        var action = items.GetArrayElementAtIndex(0);
        Bind(action, journal, "Отказаться", new[] { typeof(Задание) });
        action.FindPropertyRelative("_Object").objectReferenceValue = b;
        data.ApplyModifiedPropertiesWithoutUndo();
        journal.Отметить("А", 1);
        Check((int)journal.Прогресс(a, 0) == 3 && !journal.Взято(b), "Удаление задания из события");
        float time = Время.времяИгрыБезУчётаСкорости;
        float scale = Time.timeScale;
        Time.timeScale = 0;
        frame = Time.frameCount + 3;
        while (Time.frameCount < frame) yield return null;
        Check(Время.времяИгрыБезУчётаСкорости > time, "Несмасштабированное время идёт на паузе");
        Time.timeScale = scale;
        var parent = GameObject.Find("Родитель");
        var child = GameObject.Find("Ребёнок");
        child.transform.SetParent(null, true);
        Object.Destroy(parent);
        frame = Time.frameCount + 2;
        while (Time.frameCount < frame) yield return null;
        Сохраняемый.СохранитьИгру(Slot + ".B");
        before = loads;
        Сохраняемый.ЗагрузитьИгру(Slot + ".B");
        while (loads == before) yield return null;
        frame = Time.frameCount + 2;
        while (Time.frameCount < frame) yield return null;
        Check(GameObject.Find("Родитель") == null && GameObject.Find("Ребёнок") != null,
            "Ребёнок пережил удаление исходного родителя");
        var gameType = typeof(Сохраняемый).GetNestedType("СнимокИгры", BindingFlags.NonPublic);
        var entryType = typeof(Сохраняемый).GetNestedType("Снимок", BindingFlags.NonPublic);
        var game = JsonUtility.FromJson(saved, gameType);
        var entry = Activator.CreateInstance(entryType, true);
        entryType.GetField("номер").SetValue(entry, "runtime:Stage011.nested");
        entryType.GetField("динамический").SetValue(entry, true);
        entryType.GetField("включён").SetValue(entry, true);
        entryType.GetField("префаб").SetValue(entry, AssetDatabase.AssetPathToGUID(Path + "/Составной.prefab"));
        ((IList)gameType.GetField("объекты").GetValue(game)).Add(entry);
        PlayerPrefs.SetString("Runity.Игра." + Slot + ".N", JsonUtility.ToJson(game));
        before = loads;
        Сохраняемый.ЗагрузитьИгру(Slot + ".N");
        while (loads == before) yield return null;
        Check(GameObject.Find("Составной(Clone)") == null, "Составной префаб не дублируется");
        Сохраняемый.СохранитьИгру(Slot + ".N");
        Check(PlayerPrefs.GetString("Runity.Игра." + Slot + ".N").Contains("runtime:Stage011.nested"),
            "Неприменённая запись сохраняется");
    }
}
#endif
