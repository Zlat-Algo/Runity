#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

// Описание строится только по сохранённым полям. Значения компонентов здесь не читаются.
internal static class ПодписиЛогикиСобытия
{
    static readonly Dictionary<string, string> имена = new();
    internal static string Имя(string имя)
    {
        if (string.IsNullOrEmpty(имя)) return "?";
        if (имена.TryGetValue(имя, out string готовое)) return готовое;
        string текст = ObjectNames.NicifyVariableName(имя.TrimStart('_'));
        текст = Regex.Replace(текст, @"(?<=[а-яё])([А-ЯЁ])(?=[а-яё])", м => " " + м.Value.ToLowerInvariant());
        имена[имя] = текст;
        return текст;
    }
    internal static string Объект(SerializedProperty поле)
    {
        if (поле == null) return "не выбран";
        if (поле.objectReferenceValue != null) return поле.objectReferenceValue.name;
        return "не выбран или ссылка потеряна";
    }

    internal static string Член(string подпись)
    {
        string[] части = (подпись ?? "").Split('|');
        return части.Length > 1 ? Имя(части[1]) : "не выбран";
    }

    internal static string Источник(SerializedProperty поле)
    {
        if (поле == null) return "источник не выбран";
        bool другой = поле.FindPropertyRelative("_сДругим").boolValue;
        string сигнатура = поле.FindPropertyRelative("_сигнатура").stringValue;
        if (string.IsNullOrEmpty(сигнатура)) return "источник не выбран";
        string цель = другой ? "участник события" : Объект(поле.FindPropertyRelative("_объект"));
        var компонент = поле.FindPropertyRelative("_компонент");
        if (!другой && (компонент.objectReferenceValue == null || поле.FindPropertyRelative("_объект").objectReferenceValue == null))
            return цель + " · источник недоступен";
        string тип = другой ? поле.FindPropertyRelative("_типДругого").stringValue : компонент.objectReferenceValue.GetType().Name;
        if (другой && !string.IsNullOrEmpty(тип))
        {
            тип = тип.Substring(тип.LastIndexOf(':') + 1);
            тип = тип.Substring(тип.LastIndexOf('.') + 1);
        }
        string ошибка = ИсточникЗначенияDrawer.ПроверитьПривязку(поле);
        return цель + " / " + Имя(тип) + "." + Член(сигнатура) + (ошибка == null ? "" : " · " + ошибка);
    }

    static GameObject Владелец(SerializedProperty поле)
    {
        var цель = поле.serializedObject.targetObject;
        return цель is Component компонент ? компонент.gameObject : цель as GameObject;
    }

    internal static string КороткийИсточник(SerializedProperty поле)
    {
        if (поле == null) return "источник не выбран";
        string подпись = поле.FindPropertyRelative("_сигнатура").stringValue;
        if (string.IsNullOrEmpty(подпись)) return "источник не выбран";
        string ошибка = ИсточникЗначенияDrawer.ПроверитьПривязку(поле);
        if (ошибка != null) return "источник недоступен · " + ошибка;
        bool другой = поле.FindPropertyRelative("_сДругим").boolValue;
        var объект = поле.FindPropertyRelative("_объект");
        string уточнение = другой ? " · участник" :
            объект.objectReferenceValue != Владелец(поле) ? " · " + Объект(объект) : "";
        return Член(подпись) + уточнение;
    }

    static string Значение(SerializedProperty поле)
    {
        if (поле == null) return "не задано";
        switch (поле.propertyType)
        {
            case SerializedPropertyType.String: return "«" + поле.stringValue + "»";
            case SerializedPropertyType.Boolean: return поле.boolValue ? "да" : "нет";
            case SerializedPropertyType.Integer: return поле.longValue.ToString(CultureInfo.CurrentCulture);
            case SerializedPropertyType.Float: return поле.doubleValue.ToString("G", CultureInfo.CurrentCulture);
            case SerializedPropertyType.ObjectReference: return Объект(поле);
            case SerializedPropertyType.Color: return "RGBA(" + ColorUtility.ToHtmlStringRGBA(поле.colorValue) + ")";
            case SerializedPropertyType.Vector2: return поле.vector2Value.ToString();
            case SerializedPropertyType.Vector3: return поле.vector3Value.ToString();
            default: return "не задано";
        }
    }

    internal static string Условие(SerializedProperty поле) => Условие(поле, 0, new HashSet<long>());
    static string Условие(SerializedProperty поле, int глубина, HashSet<long> путь)
    {
        if (поле == null || поле.propertyType == SerializedPropertyType.ManagedReference && поле.managedReferenceValue == null)
            return "условие не задано";
        if (глубина >= 16) return "слишком глубокое условие";
        long id = поле.propertyType == SerializedPropertyType.ManagedReference ? поле.managedReferenceId : -1;
        if (id >= 0 && !путь.Add(id)) return "цикл условий";
        try
        {
            var вид = (ВидУсловияСобытия)поле.FindPropertyRelative("вид").enumValueIndex;
            if (вид == ВидУсловияСобытия.Сравнение)
            {
                string[] операции = { "=", "≠", ">", "<", "≥", "≤", "содержит", "начинается с", "заканчивается на" };
                int op = поле.FindPropertyRelative("сравнение").enumValueIndex;
                return Операнд(поле.FindPropertyRelative("левый")) + " " +
                    (op >= 0 && op < операции.Length ? операции[op] : "неизвестное сравнение") + " " + Операнд(поле.FindPropertyRelative("правый"));
            }
            var дети = поле.FindPropertyRelative("условия");
            if (дети == null || дети.arraySize == 0)
                return вид == ВидУсловияСобытия.Не ? "НЕ (условие не задано)" :
                    вид == ВидУсловияСобытия.И ? "И (нет условий)" :
                    вид == ВидУсловияСобытия.Или ? "ИЛИ (нет условий)" : "неизвестный вид условия";
            if (вид == ВидУсловияСобытия.Не)
                return дети.arraySize == 1 ? "Условие не выполнено" : "Для «Не» требуется одно условие";
            if (вид != ВидУсловияСобытия.И && вид != ВидУсловияСобытия.Или) return "неизвестный вид условия";
            return (вид == ВидУсловияСобытия.И ? "Все условия" : "Хотя бы одно условие") + " · " + дети.arraySize;
        }
        finally { if (id >= 0) путь.Remove(id); }
    }

    static string Операнд(SerializedProperty поле)
    {
        if (поле == null) return "не задано";
        switch ((ВидОперандаУсловия)поле.FindPropertyRelative("вид").enumValueIndex)
        {
            case ВидОперандаУсловия.Источник: return КороткийИсточник(поле.FindPropertyRelative("источник"));
            case ВидОперандаУсловия.Число: return Значение(поле.FindPropertyRelative("число"));
            case ВидОперандаУсловия.Текст: return Значение(поле.FindPropertyRelative("текст"));
            case ВидОперандаУсловия.Флажок: return Значение(поле.FindPropertyRelative("флажок"));
            case ВидОперандаУсловия.Объект: return Значение(поле.FindPropertyRelative("объект"));
            case ВидОперандаУсловия.Цвет: return Значение(поле.FindPropertyRelative("цвет"));
            case ВидОперандаУсловия.Направление2D: return Значение(поле.FindPropertyRelative("направление2D"));
            case ВидОперандаУсловия.Направление3D: return Значение(поле.FindPropertyRelative("направление3D"));
            case ВидОперандаУсловия.УчастникСобытия: return "участник события";
            case ВидОперандаУсловия.Перечисление: return "вариант «" + поле.FindPropertyRelative("имяВарианта").stringValue + "»";
            default: return "неизвестное значение";
        }
    }

    internal static Type Тип(string имя)
    {
        int граница = (имя ?? "").IndexOf(':');
        if (граница < 0) return null;
        try { return Type.GetType(имя.Substring(граница + 1) + ", " + имя.Substring(0, граница)); }
        catch (Exception) { return null; }
    }

    static readonly Dictionary<string, string[]> именаПараметров = new();
    internal static string НазваниеТипа(Type тип) => тип == typeof(int) || тип == typeof(Число) ? "число" :
        тип == typeof(float) || тип == typeof(Дробное) ? "дробное" :
        тип == typeof(bool) || тип == typeof(Флажок) ? "флажок" :
        тип == typeof(string) || тип == typeof(Строка) ? "текст" : Имя(тип.Name);

    static string[] Параметры(string подпись, string[] части)
    {
        if (именаПараметров.TryGetValue(подпись, out var имена)) return имена;
        имена = Array.Empty<string>();
        Type тип = Тип(части[0]);
        if (тип != null)
        {
            MethodInfo[] методы = тип.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public
                | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            int перегрузок = 0;
            foreach (MethodInfo метод in методы) if (метод.Name == части[1] && !метод.IsGenericMethod) перегрузок++;
            foreach (MethodInfo метод in методы)
            {
                if (метод.Name != части[1] || метод.IsGenericMethod) continue;
                var вариант = new Событие.Вариант { член = метод };
                if (Событие.Подпись(вариант) != подпись) continue;
                var параметры = метод.GetParameters();
                имена = new string[параметры.Length];
                for (int i = 0; i < параметры.Length; i++) имена[i] = Имя(параметры[i].Name)
                    + (перегрузок > 1 ? " (" + НазваниеТипа(параметры[i].ParameterType) + ")" : "");
                break;
            }
        }
        именаПараметров[подпись] = имена;
        return имена;
    }

    static string Действие(SerializedProperty поле)
    {
        string подпись = поле.FindPropertyRelative("сигнатура").stringValue;
        string старое = поле.FindPropertyRelative("компонент").stringValue;
        if (string.IsNullOrEmpty(подпись) && string.IsNullOrEmpty(старое))
        {
            if (поле.FindPropertyRelative("сДругим").boolValue) return "Участник события → Выберите действие";
            if (поле.FindPropertyRelative("поИмени").boolValue)
            {
                string имяЦели = поле.FindPropertyRelative("имяОбъекта").stringValue;
                return string.IsNullOrEmpty(имяЦели) ? "Укажите имя объекта" : имяЦели + " → Выберите действие";
            }
            var объект = поле.FindPropertyRelative("объект");
            if (объект.objectReferenceValue != null) return объект.objectReferenceValue.name + " → Выберите действие";
            return объект.objectReferenceEntityIdValue.IsValid() ? "Ссылка на объект потеряна" : "действие не выбрано";
        }
        bool найдено = СобытиеDrawer.НайтиДляСводки(поле, out var выбор, out string сообщение);
        if (найдено && string.IsNullOrEmpty(подпись)) подпись = Событие.Подпись(выбор);
        string цель = поле.FindPropertyRelative("сДругим").boolValue ? "участник события" :
            поле.FindPropertyRelative("поИмени").boolValue ? "по имени «" + поле.FindPropertyRelative("имяОбъекта").stringValue + "»" :
            Объект(поле.FindPropertyRelative("объект"));
        string типЦели = поле.FindPropertyRelative("типЦели").stringValue;
        if (найдено && выбор.типЦели != null) типЦели = выбор.типЦели.Name;
        else if (!string.IsNullOrEmpty(типЦели))
        {
            типЦели = типЦели.Substring(типЦели.LastIndexOf(':') + 1);
            типЦели = типЦели.Substring(типЦели.LastIndexOf('.') + 1);
        }
        bool свояЦель = !поле.FindPropertyRelative("сДругим").boolValue && !поле.FindPropertyRelative("поИмени").boolValue
            && поле.FindPropertyRelative("объект").objectReferenceValue == Владелец(поле);
        if (!string.IsNullOrEmpty(типЦели) && типЦели != nameof(ДействияОбъекта) && !свояЦель)
        {
            string название = Имя(типЦели);
            if (найдено && выбор.владелец != null)
            {
                Component[] компоненты = выбор.владелец.gameObject.GetComponents(выбор.владелец.GetType());
                if (компоненты.Length > 1)
                    for (int i = 0; i < компоненты.Length; i++)
                        if (компоненты[i] == выбор.владелец) { название += " " + (i + 1); break; }
            }
            цель += " / " + название;
        }
        if (string.IsNullOrEmpty(подпись)) return цель + " → " + старое + " · " + сообщение;
        string[] части = подпись.Split('|');
        if (части.Length < 3) return цель + " → привязка повреждена. Выберите действие заново";
        var аргументы = поле.FindPropertyRelative("аргументыИзИсточников");
        int число = (части[2] == "P" || части[2] == "F") && части.Length > 3 ? 1 : части[2] == "M" && части.Length > 3 && части[3].Length > 0 ? части.Length - 3 : 0;
        string[] имена = части[2] == "M" && число > 0 ? Параметры(подпись, части) : Array.Empty<string>();
        var значения = new List<string>();
        for (int i = 0; i < число && i < 5; i++)
        {
            var привязка = i < аргументы.arraySize ? аргументы.GetArrayElementAtIndex(i) : null;
            int режим = привязка == null ? 0 : привязка.FindPropertyRelative("режим").enumValueIndex;
            if (режим == 1) значения.Add("из " + КороткийИсточник(привязка.FindPropertyRelative("источник")));
            else if (режим == 2) значения.Add("участник события");
            else if (режим == 0)
            {
                Type тип = Тип(части[2] == "P" || части[2] == "F" ? части[3] : части[i + 3]);
                var вид = тип == null ? Событие.ТипПоля.Нет : Событие.ПолеДляТипа(тип);
                значения.Add(вид == Событие.ТипПоля.Нет && ЧисловыеОперацииСобытия.Поддерживается(тип)
                    ? (string.IsNullOrEmpty(поле.FindPropertyRelative("числоваяКонстанта").stringValue) ? "0" : поле.FindPropertyRelative("числоваяКонстанта").stringValue)
                    : вид == Событие.ТипПоля.Нет ? "значение не определено" :
                    Значение(поле.FindPropertyRelative(вид + (i == 0 ? "" : i.ToString()))));
            }
            else значения.Add("неизвестный источник");
            if (части[2] == "M" && число > 1 && i < имена.Length) значения[i] = имена[i] + " = " + значения[i];
        }
        string имя = Член(подпись);
        int операция = поле.FindPropertyRelative("числоваяОперация").enumValueIndex;
        string знак = операция switch { 1 => " += ", 2 => " -= ", 3 => " *= ", 4 => " /= ", _ => " = " };
        string действие = части[2] == "P" || части[2] == "F" ? имя + знак + string.Join(", ", значения) :
            имя + (значения.Count == 0 ? "" : " (" + string.Join(", ", значения) + ")");
        string результат = свояЦель ? действие : цель + " → " + действие;
        if (сообщение != null) результат += " · " + сообщение;
        return результат;
    }

    // Сводка выбирает сведения до построения текста. Вложенные действия не форматируются.
    sealed class Статистика
    {
        public int условий, действий, незавершено, узлов;
        public bool группа, ветви, предел;
        public readonly HashSet<string> ошибки = new HashSet<string>();
        public void Ошибка(string текст)
        {
            if (!string.IsNullOrEmpty(текст) && ошибки.Count < 16) ошибки.Add(текст);
        }
    }

    static readonly Dictionary<string, (uint hash, int dirty, string текст, bool ошибка)> сводки = new();
    static readonly Dictionary<string, (float view, float width)> ширины = new();
    static readonly Dictionary<(UnityEngine.Object target, string path), (int dirty, string key)> ключи = new();
    static readonly Dictionary<(string key, int length), (uint hash, int dirty, string text)> примеры = new();
    internal static void ОчиститьКэш()
    {
        сводки.Clear();
        ключи.Clear();
        примеры.Clear();
    }
    internal static float ШиринаОкна => Event.current == null ? 640 : EditorGUIUtility.currentViewWidth;
    internal static int ВерсияРаскрытия { get; private set; }
    internal static int ВерсияШирины { get; private set; }
    internal static void ЗапомнитьШирину(SerializedProperty p, float width)
    {
        // GUILayout returns a placeholder rectangle during Layout. Its width
        // must never replace the last real Inspector rectangle.
        if (Event.current == null || Event.current.type == EventType.Layout
            || Event.current.type == EventType.Used || width <= 40) return;
        string ключ = Ключ(p);
        float view = ШиринаОкна;
        width = Mathf.Max(40, width);
        if (ширины.TryGetValue(ключ, out var last) && last.view == view && last.width == width) return;
        if (!ширины.ContainsKey(ключ) && ширины.Count >= 4096) return;
        ширины[ключ] = (view, width);
        ВерсияШирины++;
    }
    // Ширина передаётся от родителя при измерении и рисовании вложенных полей.
    static float ширинаИзмерения = -1;
    internal readonly struct ШиринаПоля : System.IDisposable
    {
        readonly float предыдущая;
        internal ШиринаПоля(float ширина)
        {
            предыдущая = ширинаИзмерения;
            ширинаИзмерения = Mathf.Max(40, ширина);
        }
        public void Dispose() => ширинаИзмерения = предыдущая;
    }
    internal static float ДоступнаяШирина(SerializedProperty p)
    {
        if (ширинаИзмерения >= 0) return ширинаИзмерения;
        float view = ШиринаОкна;
        if (ширины.TryGetValue(Ключ(p), out var last))
            return Mathf.Max(40, last.width + view - last.view);
        return Mathf.Max(40, view - 128 - EditorGUI.indentLevel * 15 - p.depth * 2);
    }
    static ПодписиЛогикиСобытия()
    {
        EditorApplication.hierarchyChanged += ОчиститьКэш;
        EditorApplication.projectChanged += ОчиститьКэш;
        Undo.undoRedoPerformed += ОчиститьКэш;
        EditorApplication.playModeStateChanged += _ => ОчиститьКэш();
    }

    static void УсловиеСтатистика(SerializedProperty p, Статистика s, HashSet<long> путь, int глубина)
    {
        if (p == null || p.propertyType == SerializedPropertyType.ManagedReference && p.managedReferenceValue == null)
        { s.незавершено++; return; }
        if (++s.узлов > 4096 || глубина >= 16) { s.предел = true; return; }
        long id = p.propertyType == SerializedPropertyType.ManagedReference ? p.managedReferenceId : -1;
        if (id >= 0 && !путь.Add(id)) { s.Ошибка("Цикл условий"); return; }
        try
        {
            var вид = (ВидУсловияСобытия)p.FindPropertyRelative("вид").enumValueIndex;
            if (вид == ВидУсловияСобытия.Сравнение)
            {
                s.условий++;
                string ошибка = УсловиеСобытияDrawer.ОшибкаСравнения(p);
                if (ошибка != null)
                {
                    if (УсловиеСобытияDrawer.ТипСообщения(ошибка) == MessageType.Warning) s.Ошибка(ошибка);
                    else s.незавершено++;
                }
                return;
            }
            s.группа = true;
            var дети = p.FindPropertyRelative("условия");
            if (вид == ВидУсловияСобытия.Не && дети.arraySize > 1) s.Ошибка("Для «Не» требуется одно условие.");
            if (дети.arraySize == 0) s.незавершено++;
            for (int i = 0; i < дети.arraySize && !s.предел; i++)
                УсловиеСтатистика(дети.GetArrayElementAtIndex(i), s, путь, глубина + 1);
        }
        finally { if (id >= 0) путь.Remove(id); }
    }

    static void СобытиеСтатистика(SerializedProperty p, Статистика s, HashSet<long> путь, int глубина)
    {
        if (p == null) { s.незавершено++; return; }
        if (++s.узлов > 4096 || глубина >= 32) { s.предел = true; return; }
        var объект = p.FindPropertyRelative("объект");
        if (объект.objectReferenceValue == null && объект.objectReferenceEntityIdValue.IsValid()
            && !p.FindPropertyRelative("поИмени").boolValue && !p.FindPropertyRelative("сДругим").boolValue)
            s.Ошибка("Ссылка на объект потеряна");
        if (string.IsNullOrEmpty(p.FindPropertyRelative("сигнатура").stringValue)
            && string.IsNullOrEmpty(p.FindPropertyRelative("компонент").stringValue)) s.незавершено++;
        else
        {
            s.действий++;
            СобытиеDrawer.НайтиДляСводки(p, out _, out string сообщение);
            if (сообщение != null && !сообщение.StartsWith("Выберите", StringComparison.Ordinal)
                && !сообщение.StartsWith("Укажите", StringComparison.Ordinal)) s.Ошибка(сообщение);
        }
        var логика = p.FindPropertyRelative("логика");
        if (логика == null || логика.managedReferenceValue == null) return;
        long id = логика.managedReferenceId;
        if (id >= 0 && !путь.Add(id)) { s.Ошибка("Цикл событий"); return; }
        try
        {
            УсловиеСтатистика(логика.FindPropertyRelative("условие"), s, путь, 0);
            if (!логика.FindPropertyRelative("ветвление").boolValue) return;
            s.ветви = true;
            foreach (string ветвь in new[] { "далее", "иначе" })
            {
                var список = логика.FindPropertyRelative(ветвь).FindPropertyRelative("события");
                for (int i = 0; i < список.arraySize && !s.предел; i++)
                    СобытиеСтатистика(список.GetArrayElementAtIndex(i), s, путь, глубина + 1);
            }
        }
        finally { if (id >= 0) путь.Remove(id); }
    }

    static string Ограничить(string текст, int длина) => текст.Length <= длина ? текст : текст.Substring(0, длина - 1) + "…";

    internal static string ПримерУсловия(SerializedProperty p, int длина)
    {
        if (p == null) return "…";
        var ключ = (Ключ(p), длина);
        uint hash = p.contentHash;
        int dirty = EditorUtility.GetDirtyCount(p.serializedObject.targetObject);
        if (примеры.TryGetValue(ключ, out var запись) && запись.hash == hash && запись.dirty == dirty)
            return запись.text;
        string текст = ПримерУсловияВнутри(p, длина, 0);
        if (примеры.Count < 1024) примеры[ключ] = (hash, dirty, текст);
        return текст;
    }

    static string ПримерУсловияВнутри(SerializedProperty p, int длина, int глубина)
    {
        if (p == null || глубина >= 3 || p.propertyType == SerializedPropertyType.ManagedReference
            && p.managedReferenceValue == null) return "…";
        var вид = (ВидУсловияСобытия)p.FindPropertyRelative("вид").enumValueIndex;
        if (вид == ВидУсловияСобытия.Сравнение) return Ограничить(Условие(p), длина);
        var дети = p.FindPropertyRelative("условия");
        if (дети.arraySize == 0) return "условие не задано";
        string пример = ПримерУсловияВнутри(дети.GetArrayElementAtIndex(0), длина, глубина + 1);
        string префикс = вид == ВидУсловияСобытия.Не ? "Не " :
            вид == ВидУсловияСобытия.И ? "Все: " : "Любое: ";
        return Ограничить(префикс + пример + (дети.arraySize > 1 ? " …" : ""), длина);
    }

    static (string текст, bool ошибка) ПостроитьСводку(SerializedProperty поле, int длина)
    {
        var s = new Статистика();
        СобытиеСтатистика(поле, s, new HashSet<long>(), 0);
        var логика = поле.FindPropertyRelative("логика");
        bool естьЛогика = логика != null && логика.managedReferenceValue != null;
        string текст;
        if (!s.группа && !s.ветви && s.условий <= 1 && s.действий <= 1 && !s.предел)
        {
            string действие = Ограничить(Действие(поле), длина);
            if (действие == "действие не выбрано") действие = "Выберите объект и действие";
            текст = естьЛогика
                ? "Если " + Ограничить(Условие(логика.FindPropertyRelative("условие")), длина)
                    + "\nТогда " + действие
                : действие;
        }
        else
        {
            var условие = логика?.FindPropertyRelative("условие");
            var вид = условие == null ? ВидУсловияСобытия.Сравнение :
                (ВидУсловияСобытия)условие.FindPropertyRelative("вид").enumValueIndex;
            текст = s.ветви ? "Если с веткой «иначе»" : вид == ВидУсловияСобытия.И ? "Если выполнены все условия" :
                вид == ВидУсловияСобытия.Или ? "Если выполнено хотя бы одно условие" :
                вид == ВидУсловияСобытия.Не ? "Если условие не выполнено" : "Если выполнено условие";
            текст += "\n" + ПримерУсловия(условие, длина);
            if (s.ветви)
            {
                string тогда = Действие(поле);
                if (тогда != "действие не выбрано") текст += "\nТогда " + Ограничить(тогда, длина);
                var иначе = логика.FindPropertyRelative("иначе").FindPropertyRelative("события");
                if (иначе.arraySize > 0)
                    текст += "\nИначе " + Ограничить(Действие(иначе.GetArrayElementAtIndex(0)), длина);
            }
            текст += "\n" + s.условий + " усл. · " + s.действий + " действ." + (s.предел ? " · просмотр ограничен" : "");
            if (s.незавершено > 0) текст += " · не завершено: " + s.незавершено;
        }
        if (s.ошибки.Count > 0)
        {
            var ошибки = new List<string>(s.ошибки);
            ошибки.Sort(StringComparer.Ordinal);
            for (int i = 0; i < Math.Min(2, ошибки.Count); i++) текст += "\n⚠ " + Ограничить(ошибки[i], длина);
            if (ошибки.Count > 2) текст += "\nДругих видов ошибок: " + (ошибки.Count - 2);
        }
        if (s.предел) { текст += "\n⚠ Проверьте глубину и циклы логики"; }
        return (текст, s.ошибки.Count > 0 || s.предел);
    }

    static (string текст, bool ошибка) Сводка(SerializedProperty поле)
    {
        if (поле == null) return ("Событие недоступно", true);
        int длина = ДоступнаяШирина(поле) < 300 ? 48 : 100;
        string ключ = Ключ(поле) + ":" + длина;
        uint hash = поле.contentHash;
        int dirty = EditorUtility.GetDirtyCount(поле.serializedObject.targetObject);
        if (сводки.TryGetValue(ключ, out var запись) && запись.hash == hash && запись.dirty == dirty)
            return (запись.текст, запись.ошибка);
        var результат = ПостроитьСводку(поле, длина);
        if (сводки.Count >= 256) сводки.Clear();
        сводки[ключ] = (hash, dirty, результат.текст, результат.ошибка);
        return результат;
    }

    internal static string СводкаСобытия(SerializedProperty поле) => Сводка(поле).текст;

    internal static bool ЕстьПредупреждение(SerializedProperty поле) => Сводка(поле).ошибка;

    static GUIContent предупреждение;
    // Foldout получает уже сдвинутый прямоугольник. Unity не должна применять отступ повторно.
    internal static bool Раскрытие(Rect rect, bool открыто, GUIContent подпись)
    {
        rect = EditorGUI.IndentedRect(rect);
        rect.height = EditorGUIUtility.singleLineHeight;
        int отступ = EditorGUI.indentLevel;
        try
        {
            EditorGUI.indentLevel = 0;
            return EditorGUI.Foldout(rect, открыто, подпись, true);
        }
        finally { EditorGUI.indentLevel = отступ; }
    }
    internal static void ЗначокПредупреждения(Rect rect)
    {
        предупреждение ??= EditorGUIUtility.IconContent("console.warnicon.sml");
        GUI.Label(new Rect(rect.x, rect.y, 16, EditorGUIUtility.singleLineHeight), предупреждение);
    }

    internal static string Ключ(SerializedProperty поле)
    {
        var цель = поле.serializedObject.targetObject;
        string путь = поле.propertyPath;
        int dirty = EditorUtility.GetDirtyCount(цель);
        if (ключи.TryGetValue((цель, путь), out var готовый) && готовый.dirty == dirty) return готовый.key;
#if UNITY_6000_5_OR_NEWER
        string id = цель.GetEntityId().ToString();
#else
        string id = цель.GetInstanceID().ToString();
#endif
        string ключ = "Runity.Logic." + id + "." + поле.propertyPath;
        for (int i = путь.IndexOf('.'); i >= 0; i = путь.IndexOf('.', i + 1))
        {
            var предок = поле.serializedObject.FindProperty(путь.Substring(0, i));
            if (предок != null && предок.propertyType == SerializedPropertyType.ManagedReference)
                ключ += "|" + предок.managedReferenceId;
        }
        if (поле.propertyType == SerializedPropertyType.ManagedReference) ключ += "|" + поле.managedReferenceId;
        if (ключи.Count < 4096 || ключи.ContainsKey((цель, путь))) ключи[(цель, путь)] = (dirty, ключ);
        return ключ;
    }
    internal static bool Раскрыто(SerializedProperty поле, bool поУмолчанию) => SessionState.GetBool(Ключ(поле), поУмолчанию);
    static bool ожидаетсяОбновление;
    internal static void ОбновитьРаскладку()
    {
        if (Event.current != null) GUI.changed = true;
        if (ожидаетсяОбновление) return;
        ожидаетсяОбновление = true;
        EditorApplication.delayCall += () =>
        {
            ожидаетсяОбновление = false;
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        };
    }
    internal static void Раскрыть(SerializedProperty поле, bool значение)
    {
        string ключ = Ключ(поле);
        if (SessionState.GetBool(ключ, !значение) == значение) return;
        SessionState.SetBool(ключ, значение);
        ВерсияРаскрытия++;
        ОбновитьРаскладку();
    }
}
#endif
