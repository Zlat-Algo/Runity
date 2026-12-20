#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class Stage023Editor
{
    const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    static void Guard() => Check(Application.isBatchMode && Application.dataPath.Contains("/RunityTemp/Runity-1134-Verify/"),
        "Запускайте только в проверочном проекте RunityTemp.");
    static object Call(Type t, object obj, string name, params object[] args) =>
        t.GetMethod(name, Any).Invoke(obj, args);
    static Type Internal(string name) => typeof(RunityComponent).Assembly.GetType(name, true);
    static object[] Options(GameObject obj) =>
        ((IEnumerable)Call(typeof(Событие), null, "ВариантыЧтения", obj)).Cast<object>().ToArray();
    static object Owner(object option) => option.GetType().GetField("владелец", Any).GetValue(option);
    static MemberInfo Member(object option) => (MemberInfo)option.GetType().GetField("член", Any).GetValue(option);
    static object Option(GameObject obj, Component owner, string name) =>
        Options(obj).Single(v => (Component)Owner(v) == owner && Member(v).Name == name);
    static void Select(ИсточникЗначения source, object option) => Call(typeof(ИсточникЗначения), source, "Выбрать", option);

    static void Inspector()
    {
        Type links = Internal("СвязиИнспектора");
        bool Own(Type t, string p, string f) => (bool)Call(links, null, "СвоёПоле", t, p, f);
        bool Native(Type t, string p, Type native, string path) =>
            (bool)Call(links, null, "НастройкаUnity", t, p, native, path);
        Check(Own(typeof(Здоровье), "текущее", "_текущее"), "Повтор собственного поля");
        Check(!Own(typeof(Здоровье), "текущее", "_максимальное"), "Скрыто другое поле");
        Check(Native(typeof(Спрайтер), "спрайт", typeof(SpriteRenderer), "m_Sprite"), "Спрайт");
        Check(Native(typeof(Текст), "размер", typeof(Text), "m_FontData.m_FontSize"), "Размер шрифта");
        Check(!Native(typeof(Текст), "размер", typeof(Text), "m_FontData.m_FontStyle"), "Другая настройка шрифта");
        Check(Native(typeof(Картинка), "цвет", typeof(Image), "m_Color"), "Цвет картинки");
        Check(!Native(typeof(Картинка), "цвет", typeof(Image), "m_RaycastTarget"), "Нажатия сохранены");
        var mappings = (Dictionary<string, HashSet<string>>)Call(Internal("СвязиСUnity"), null, "Связи", typeof(Частицы));
        Check(mappings["цвет"].Contains("ParticleSystem|InitialModule.startColor"), "Цвет частиц");
        Check(mappings["повторять"].Contains("ParticleSystem|looping"), "Повтор частиц");
        Type policy = Internal("ПолитикаИнспектора");
        Check((bool)Call(policy, null, "ВПрочем", typeof(Здоровье), "неуязвимостьПослеУрона"), "Редкая настройка");
        Check(!(bool)Call(policy, null, "ВПрочем", typeof(Здоровье), "текущее"), "Основная настройка");
    }

    static void Sources()
    {
        var source = new GameObject("Источники");
        var textObject = new GameObject("Текст", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        var tmpObject = new GameObject("TMP", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        var imageObject = new GameObject("Картинка", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        try
        {
            var first = source.AddComponent<Stage023Fixture>(); first.очки = 3;
            var second = source.AddComponent<Stage023Fixture>(); second.очки = 7.5f;
            var display = textObject.AddComponent<ОтображениеЗначения>();
            display.текст = textObject.GetComponent<Text>();
            Select(display.источник, Option(source, second, "очки"));
            display.текстДо = "Очки: ";
            display.знаковПослеЗапятой = 1;
            Call(typeof(ВыводЗначения), display, "LateUpdate");
            Check(textObject.GetComponent<Text>().text == "Очки: " + 7.5f.ToString("F1"), "Вывод второго компонента");
            second.очки = 8.5f;
            Call(typeof(ВыводЗначения), display, "LateUpdate");
            Check(textObject.GetComponent<Text>().text == "Очки: " + 8.5f.ToString("F1"), "Обновление");
            display.формат = ФорматВыводаЗначения.Проценты;
            second.очки = .5f;
            Call(typeof(ВыводЗначения), display, "LateUpdate");
            Check(textObject.GetComponent<Text>().text == "Очки: " + 50f.ToString("F1") + "%", "Проценты");
            display.формат = ФорматВыводаЗначения.ДваЗначения;
            Select(display.второйИсточник, Option(source, first, "очки"));
            Call(typeof(ВыводЗначения), display, "LateUpdate");
            Check(textObject.GetComponent<Text>().text == "Очки: " + .5f.ToString("F1") + " / " + 3f.ToString("F1"), "Пара чисел");
            display.формат = ФорматВыводаЗначения.Значение;
            second.очки = 8.5f;
            Select(display.источник, Option(source, first, "активен"));
            Call(typeof(ВыводЗначения), display, "LateUpdate");
            Check(textObject.GetComponent<Text>().text == "Очки: да", "Свойство только чтение");
            Select(display.источник, Option(source, first, "Пользовательское"));
            Call(typeof(ВыводЗначения), display, "LateUpdate");
            Check(textObject.GetComponent<Text>().text == "Очки: Готово", "Пользовательский тип");
            Select(display.источник, Option(source, first, "жетоны"));
            Check((int)display.значение == 0, "Сериализованное поле");
            Check(!Options(source).Any(v => (Component)Owner(v) == first && Member(v).Name == "_жетоны"), "Повтор поля");
            Select(display.источник, Option(source, first, "_скрытыеМонеты"));
            Check((int)display.значение == 0, "Поле без свойства");
            Select(display.источник, Option(source, first, "Ошибка"));
            Check(display.значение == null, "Ошибка свойства не прерывает кадр");
            Object.DestroyImmediate(first);
            Check(display.значение == null, "Удалённый компонент");
            Select(display.источник, Option(source, second, "очки"));
            display.текст = tmpObject.GetComponent<TextMeshProUGUI>();
            Call(typeof(ВыводЗначения), display, "LateUpdate");
            Check(tmpObject.GetComponent<TextMeshProUGUI>().text == "Очки: " + 8.5f.ToString("F1"), "TextMeshPro");

            var health = source.AddComponent<Здоровье>();
            health.максимальное = 10; health.текущее = 6;
            var image = imageObject.AddComponent<Картинка>();
            Select(image.значениеИз, Option(source, health, "доля"));
            Call(typeof(Картинка), image, "ВзятьИзИсточника");
            Check(Mathf.Abs((float)image.значение - .6f) < .001f, "Полоска по общему источнику");
            image.источник = health;
            Call(typeof(Картинка), image, "ВзятьИзИсточника");
            Check(Mathf.Abs((float)image.значение - 6) < .001f && (float)image.максимум == 10, "Старая полоска");

            var old = new GameObject("Старый вывод");
            try
            {
                var legacy = old.AddComponent<ВыводЗначения>();
                legacy.объект = source; legacy.поле = "Здоровье/текущее";
                Check((int)legacy.значение == 6, "Старая строковая привязка");
            }
            finally { Object.DestroyImmediate(old); }
        }
        finally { Object.DestroyImmediate(source); Object.DestroyImmediate(textObject); Object.DestroyImmediate(tmpObject); Object.DestroyImmediate(imageObject); }
    }

    public static void Run()
    {
        Guard(); Inspector(); Sources();
        Debug.Log("RUNITY_STAGE023_EDITOR_PASS");
        EditorApplication.Exit(0);
    }

    public static void BuildIl2Cpp() => Build(true);
    public static void BuildMono() => Build(false);

    static void Build(bool il2cpp)
    {
        Guard();
        const string folder = "Assets/Stage023Build";
        const string scenePath = folder + "/Probe.unity";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "Stage023Build");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var source = new GameObject("Источник").AddComponent<Stage023Fixture>();
        source.очки = 21;
        var textObject = new GameObject("Вывод", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        var display = textObject.AddComponent<ОтображениеЗначения>();
        display.текст = textObject.GetComponent<Text>();
        Select(display.источник, Option(source.gameObject, source, "ТолькоЧтение"));
        display.формат = ФорматВыводаЗначения.ДваЗначения;
        Select(display.второйИсточник, Option(source.gameObject, source, "ДругойСчёт"));
        var customText = new GameObject("Пользовательский вывод", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        var customDisplay = customText.AddComponent<ОтображениеЗначения>();
        customDisplay.текст = customText.GetComponent<Text>();
        Select(customDisplay.источник, Option(source.gameObject, source, "Пользовательское"));
        var probe = new GameObject("Проверка").AddComponent<Stage023PlayerProbe>();
        probe.вывод = display;
        probe.второйВывод = customDisplay;
        probe.источник = source;
        EditorSceneManager.SaveScene(scene, scenePath);
        AssetDatabase.SaveAssets();
        var target = NamedBuildTarget.Standalone;
        var backend = PlayerSettings.GetScriptingBackend(target);
        var stripping = PlayerSettings.GetManagedStrippingLevel(target);
        try
        {
            PlayerSettings.SetScriptingBackend(target, il2cpp ? ScriptingImplementation.IL2CPP : ScriptingImplementation.Mono2x);
            PlayerSettings.SetManagedStrippingLevel(target, ManagedStrippingLevel.High);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { scenePath },
                target = BuildTarget.StandaloneWindows64,
                locationPathName = @"D:\UnityProject\RunityTemp\Results\Stage023-UX\Player\Stage023.exe",
                options = BuildOptions.None
            });
            Check(report.summary.result == BuildResult.Succeeded, "Сборка: " + report.summary.result);
            Debug.Log(il2cpp ? "RUNITY_STAGE023_IL2CPP_BUILT" : "RUNITY_STAGE023_MONO_BUILT");
        }
        finally
        {
            PlayerSettings.SetScriptingBackend(target, backend);
            PlayerSettings.SetManagedStrippingLevel(target, stripping);
        }
        EditorApplication.Exit(0);
    }

    [Serializable] sealed class Record { public string component, member, place; }
    [Serializable] sealed class Records { public Record[] items; }
    [Serializable] sealed class NativeField
    {
        public string component, path, unityLabel, label, description, representedBy;
    }
    [Serializable] sealed class NativeFields { public List<NativeField> items = new(); public List<string> errors = new(); }

    public static void AuditNative()
    {
        Guard();
        const string root = @"D:\UnityProject\RunityTemp\Results\Stage023-UX";
        var records = JsonUtility.FromJson<Records>("{\"items\":" + File.ReadAllText(Path.Combine(root, "inventory.json")) + "}").items;
        var output = new NativeFields();
        var assembly = typeof(RunityComponent).Assembly;
        Type links = Internal("СвязиИнспектора"), explicitLinks = Internal("СвязиСUnity"), descriptions = Internal("ОписаниеНастроек");
        var wrappers = new Dictionary<Type, List<Type>>();
        foreach (Type t in assembly.GetTypes().Where(t => !t.IsAbstract && typeof(RunityComponent).IsAssignableFrom(t)))
        {
            var native = new HashSet<Type>();
            Type original = t.GetProperty("оригинал", Any)?.PropertyType;
            if (original != null) native.Add(original);
            foreach (RequireComponent r in t.GetCustomAttributes<RequireComponent>(true))
                foreach (Type n in new[] { r.m_Type0, r.m_Type1, r.m_Type2 }) if (n != null) native.Add(n);
            foreach (Type n in native.Where(n => typeof(Component).IsAssignableFrom(n) && !typeof(Компонент).IsAssignableFrom(n)
                && !typeof(Transform).IsAssignableFrom(n) && n != typeof(Collider) && n != typeof(Collider2D)
                && n != typeof(Joint) && n != typeof(Joint2D) && n != typeof(Effector2D) && !n.IsAbstract))
            {
                if (!wrappers.TryGetValue(n, out var list)) wrappers[n] = list = new List<Type>();
                list.Add(t);
            }
        }
        foreach (var (native, types) in wrappers)
        {
            var go = new GameObject("Проверка настроек") { hideFlags = HideFlags.HideAndDontSave };
            go.SetActive(false);
            try
            {
                Component c = go.AddComponent(native);
                if (c == null) { output.errors.Add(native.FullName); continue; }
                using var serialized = new SerializedObject(c);
                var p = serialized.GetIterator();
                for (bool more = p.NextVisible(true); more; more = p.NextVisible(
                    !p.isArray && p.propertyType == SerializedPropertyType.Generic && p.hasVisibleChildren))
                {
                    if (p.name == "m_Script" || p.name == "m_ObjectHideFlags") continue;
                    var description = ((string, string))Call(descriptions, null, "Найти", native.Name, p.displayName);
                    var represented = new List<string>();
                    foreach (Type wrapper in types)
                    {
                        var map = (Dictionary<string, HashSet<string>>)Call(explicitLinks, null, "Связи", wrapper);
                        foreach (var item in records.Where(r => r.component == wrapper.Name && r.place == "Основные"))
                        {
                            bool match = map.TryGetValue(item.member, out var paths) && paths.Contains(native.Name + "|" + p.propertyPath);
                            match |= (bool)Call(links, null, "НастройкаUnity", wrapper, item.member, native, p.propertyPath);
                            if (match) represented.Add(wrapper.Name + "." + item.member);
                        }
                    }
                    output.items.Add(new NativeField { component = native.Name, path = p.propertyPath, unityLabel = p.displayName,
                        label = description.Item1, description = description.Item2, representedBy = string.Join(", ", represented.Distinct()) });
                }
            }
            catch (Exception e) { output.errors.Add(native.FullName + ": " + e.GetBaseException().Message); }
            finally { Object.DestroyImmediate(go); }
        }
        File.WriteAllText(Path.Combine(root, "native.json"), JsonUtility.ToJson(output, true));
        Debug.Log("RUNITY_STAGE023_NATIVE_AUDIT " + output.items.Count + " fields, " + output.errors.Count + " errors");
        EditorApplication.Exit(0);
    }
}
#endif
