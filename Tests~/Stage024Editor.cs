#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class Stage024Editor
{
    const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    static void Guard() => Check(Application.isBatchMode && Application.dataPath.Contains("/RunityTemp/Stage024-Verify/"),
        "Запускайте в отдельном проекте Stage024-Verify.");
    static Type Internal(string name) => typeof(RunityComponent).Assembly.GetType(name, true);
    static object Call(Type type, string name, params object[] args) => type.GetMethod(name, Flags).Invoke(null, args);

    public static void Run()
    {
        Guard();
        Type editor = typeof(RunityComponent).Assembly.GetTypes().Single(t => t.Name == "RunityEditor`1").MakeGenericType(typeof(Здоровье));
        bool Visible(Type t, string field, params string[] shown) => (bool)Call(editor, "ПоказыватьСвоёПоле", t, field, shown);
        Check(Visible(typeof(Здоровье), "_неуязвимостьПослеУрона"), "Нарисованное только в Прочем поле доступно");
        Check(!Visible(typeof(Здоровье), "_текущее", "текущее"), "Повтор собственного поля");
        Check(Visible(typeof(Здоровье), "_максимальное", "текущее"), "Другое поле остаётся доступным");
        Check(!Visible(typeof(Здоровье), "m_Script"), "Служебное поле");
        Type links = Internal("СвязиИнспектора");
        Check(!(bool)Call(links, "СвоёПоле", typeof(Stage024Fixture), "первое", "_первое"), "Имя не доказывает связь");
        Check((bool)Call(links, "СвоёПоле", typeof(Stage024Fixture), "первое", "_второе"), "Связь через getter");
        Check(!(bool)Call(links, "СвоёПоле", typeof(Stage024Fixture), "сумма", "_второе"), "Составная настройка не скрывает часть");
        Check(!(bool)Call(links, "СвоёПоле", typeof(Stage024Fixture), "сПобочнымИзменением", "_первое"), "Побочный эффект сеттера не скрывает поле");
        Check(!(bool)Call(links, "СвоёПоле", typeof(Stage024Fixture), "статическое", "_статическое"), "Статическое свойство не скрывает поле объекта");
        var jointObject = new GameObject("Шарнир");
        try
        {
            var joint = jointObject.AddComponent<HingeJoint>();
            var linksType = Internal("СвязиСUnity");
            var mapping = (Dictionary<string, HashSet<string>>)Call(linksType, "Связи", typeof(Шарнир));
            var occupied = new HashSet<string>(mapping["скоростьМотора"]);
            occupied.UnionWith(mapping["силаМотора"]);
            occupied.UnionWith(mapping["минимальныйУгол"]);
            occupied.UnionWith(mapping["максимальныйУгол"]);
            using var data = new SerializedObject(joint);
            bool Shown(string path) => (bool)Call(editor, "ЕстьНастройкаUnity",
                data.FindProperty(path) ?? throw new Exception("Нет пути " + path), "HingeJoint", occupied);
            Check(!Shown("m_Motor.targetVelocity") && !Shown("m_Limits.min"), "Нет повтора частей");
            Check(Shown("m_Motor.freeSpin") && Shown("m_Limits.bounciness"), "Остальные части доступны");
            Check(Shown("m_Motor") && Shown("m_Limits"), "Составные настройки доступны");
        }
        finally { Object.DestroyImmediate(jointObject); }

        var go = new GameObject("Источник");
        var text = new GameObject("Текст", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Text));
        try
        {
            var health = go.AddComponent<Здоровье>();
            var inspector = UnityEditor.Editor.CreateEditor(health);
            try
            {
                var move = editor.GetMethod("ПеренестиВПрочее", Flags);
                var scope = editor.GetMethod("ВРежимеПрочего", Flags);
                Check((bool)move.Invoke(inspector, new object[] { "неуязвимостьПослеУрона", (Action)(() => { }) }), "Перенос в Прочее");
                bool movedAgain = true;
                scope.Invoke(inspector, new object[] { (Action)(() => movedAgain = (bool)move.Invoke(inspector,
                    new object[] { "неуязвимостьПослеУрона", (Action)(() => { }) })) });
                Check(!movedAgain, "Внутри Прочее поле не переносится повторно");
            }
            finally { Object.DestroyImmediate(inspector); }
            var first = go.AddComponent<Stage024Fixture>();
            var second = go.AddComponent<Stage024Fixture>(); second.очки = 7;
            var display = text.AddComponent<ОтображениеЗначения>();
            display.текст = text.GetComponent<UnityEngine.UI.Text>();
            display.НазначитьИсточник(second, "очки");
            Check(display.источник.Прочитать(out object value) == СостояниеИсточника.Доступен && (int)value == 7, "Назначение по имени");
            display.источник.Назначить(first, typeof(Stage024Fixture).GetProperty("пусто"));
            Check(display.источник.Прочитать(out _) == СостояниеИсточника.ПустоеЗначение, "Пустое значение");
            display.источник.Назначить(first, "ошибка");
            Check(display.источник.Прочитать(out _) == СостояниеИсточника.ОшибкаЧтения, "Ошибка getter");
            try { display.источник.Назначить(second, "нетТакогоПоля"); throw new Exception("Принят неверный источник"); }
            catch (ArgumentException) { }
            Check(display.источник.компонент == first, "Ошибка назначения сохранила прежнюю связь");
            display.НазначитьИсточник(second, "очки");
            Object.DestroyImmediate(second);
            Check(display.источник.Прочитать(out _) == СостояниеИсточника.Недоступен, "Удалённый компонент");
            display.еслиНедоступно = "Нет данных";
            typeof(ВыводЗначения).GetMethod("LateUpdate", Flags).Invoke(display, null);
            Check(text.GetComponent<UnityEngine.UI.Text>().text == "Нет данных", "Запасная надпись");
            display.источник.Очистить();
            Check(display.источник.Прочитать(out _) == СостояниеИсточника.НеВыбран, "Очистка");
            var image = new GameObject("Полоса", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
            try
            {
                var bar = image.AddComponent<Картинка>();
                first.очки = 4; bar.максимум = 10; bar.НазначитьИсточник(first, "очки");
                MethodInfo read = typeof(Картинка).GetMethod("ВзятьИзИсточника", Flags);
                read.Invoke(bar, null); Check(Mathf.Abs((float)bar.значение - 4) < .001f, "Числовой источник полосы");
                Object.DestroyImmediate(first); read.Invoke(bar, null);
                Check(Mathf.Abs((float)bar.значение - 4) < .001f, "Полоса сохраняет последнее значение");
                try { bar.значениеИз.Назначить(go.AddComponent<Stage024Fixture>(), "пусто"); throw new Exception("Принят нечисловой источник"); }
                catch (ArgumentException) { }
            }
            finally { Object.DestroyImmediate(image); }
        }
        finally { Object.DestroyImmediate(go); Object.DestroyImmediate(text); }
        Debug.Log("RUNITY_STAGE024_PASS"); EditorApplication.Exit(0);
    }

    [Serializable] public sealed class Binding { public string component, member; public List<string> fields = new(), native = new(); }
    [Serializable] public sealed class Bindings { public List<Binding> items = new(); public List<string> errors = new(); }

    public static void Audit()
    {
        Guard();
        string root = @"D:\UnityProject\RunityTemp\Stage024-Results";
        Directory.CreateDirectory(root);
        string[] lines = File.ReadAllLines(Path.Combine(root, "inventory.md"));
        var result = new Bindings();
        Type links = Internal("СвязиИнспектора"), explicitLinks = Internal("СвязиСUnity");
        var types = TypeCache.GetTypesDerivedFrom<Компонент>().Concat(new[] { typeof(Компонент) })
            .GroupBy(t => t.Name).ToDictionary(g => g.Key, g => g.First());
        var nativePaths = new Dictionary<string, HashSet<string>>();
        foreach (string line in lines.Where(l => l.StartsWith("| ")))
        {
            string[] cells = line.Trim('|').Split('|').Select(s => s.Trim()).ToArray();
            if (cells.Length == 2 && cells[0] != "Компонент Unity")
            {
                if (!nativePaths.TryGetValue(cells[0], out var paths)) nativePaths[cells[0]] = paths = new();
                paths.Add(cells[1]);
            }
        }
        string component = "";
        foreach (string line in lines.Concat(new[] { "## ВыводЗначения", "| еслиНедоступно | Надпись | Подсказка |",
            "## ОтображениеЗначения", "| еслиНедоступно | Надпись | Подсказка |" }))
        {
            if (line.StartsWith("## ")) { component = line.Substring(3).Trim(); continue; }
            if (!line.StartsWith("| ") || !types.TryGetValue(component, out Type type)) continue;
            string[] cells = line.Trim('|').Split('|').Select(s => s.Trim()).ToArray();
            if (cells.Length != 3 || cells[0] == "Поле") continue;
            string member = cells[0];
            var entry = new Binding { component = component, member = member };
            for (Type t = type; t != null && t != typeof(MonoBehaviour); t = t.BaseType)
                foreach (FieldInfo field in t.GetFields(Flags | BindingFlags.DeclaredOnly))
                    if (!field.IsStatic && !field.IsNotSerialized && (field.IsPublic || field.IsDefined(typeof(SerializeField), true))
                        && (bool)Call(links, "СвоёПоле", type, member, field.Name)) entry.fields.Add(field.Name);
            var native = new HashSet<Type>();
            Type original = type.GetProperty("оригинал", Flags)?.PropertyType;
            if (original != null) native.Add(original);
            foreach (RequireComponent r in type.GetCustomAttributes<RequireComponent>(true))
                foreach (Type t in new[] { r.m_Type0, r.m_Type1, r.m_Type2 }) if (t != null) native.Add(t);
            var map = (Dictionary<string, HashSet<string>>)Call(explicitLinks, "Связи", type);
            foreach (Type t in native)
                if (nativePaths.TryGetValue(t.Name, out var paths))
                    foreach (string path in paths)
                        if (map.TryGetValue(member, out var known) ? known.Contains(t.Name + "|" + path) :
                            (bool)Call(links, "НастройкаUnity", type, member, t, path)) entry.native.Add(t.Name + "/" + path);
            result.items.Add(entry);
        }
        Check(result.items.Count > 1000, "Неполный реестр связей");
        File.WriteAllText(Path.Combine(root, "bindings.json"), JsonUtility.ToJson(result, true));
        Debug.Log("RUNITY_STAGE024_AUDIT_PASS"); EditorApplication.Exit(0);
    }
}
#endif
