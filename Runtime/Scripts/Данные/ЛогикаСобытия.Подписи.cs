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
                string[] операции = { "равно", "не равно", "больше", "меньше", "больше или равно", "меньше или равно", "содержит", "начинается с", "заканчивается на" };
                int op = поле.FindPropertyRelative("сравнение").enumValueIndex;
                return Операнд(поле.FindPropertyRelative("левый")) + " " +
                    (op >= 0 && op < операции.Length ? операции[op] : "неизвестное сравнение") + " " + Операнд(поле.FindPropertyRelative("правый"));
            }
            var дети = поле.FindPropertyRelative("условия");
            if (дети == null || дети.arraySize == 0)
                return вид == ВидУсловияСобытия.Не ? "НЕ (условие не задано)" :
                    вид == ВидУсловияСобытия.И ? "И (нет условий)" :
                    вид == ВидУсловияСобытия.Или ? "ИЛИ (нет условий)" : "неизвестный вид условия";
            var части = new List<string>();
            for (int i = 0; i < дети.arraySize; i++) части.Add(Условие(дети.GetArrayElementAtIndex(i), глубина + 1, путь));
            if (вид == ВидУсловияСобытия.Не)
                return части.Count == 1 ? "НЕ (" + части[0] + ")" : "НЕ требует одного условия (" + string.Join("; ", части) + ")";
            if (вид != ВидУсловияСобытия.И && вид != ВидУсловияСобытия.Или) return "неизвестный вид условия";
            return "(" + string.Join(вид == ВидУсловияСобытия.И ? " И " : " ИЛИ ", части) + ")";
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
        if (string.IsNullOrEmpty(подпись) && string.IsNullOrEmpty(старое)) return "действие не выбрано";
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
        int число = части[2] == "P" && части.Length > 3 ? 1 : части[2] == "M" && части.Length > 3 && части[3].Length > 0 ? части.Length - 3 : 0;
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
                Type тип = Тип(части[2] == "P" ? части[3] : части[i + 3]);
                var вид = тип == null ? Событие.ТипПоля.Нет : Событие.ПолеДляТипа(тип);
                значения.Add(вид == Событие.ТипПоля.Нет ? "значение не определено" :
                    Значение(поле.FindPropertyRelative(вид + (i == 0 ? "" : i.ToString()))));
            }
            else значения.Add("неизвестный источник");
            if (части[2] == "M" && число > 1 && i < имена.Length) значения[i] = имена[i] + " = " + значения[i];
        }
        string имя = Член(подпись);
        string действие = части[2] == "P" ? имя + " = " + string.Join(", ", значения) :
            имя + (значения.Count == 0 ? "" : " (" + string.Join(", ", значения) + ")");
        string результат = свояЦель ? действие : действие + " · " + цель;
        if (сообщение != null) результат += " · " + сообщение;
        return результат;
    }

    internal static string СводкаСобытия(SerializedProperty поле) => СводкаСобытия(поле, 0, new HashSet<long>());
    static string СводкаСобытия(SerializedProperty поле, int глубина, HashSet<long> путь)
    {
        if (поле == null) return "событие недоступно";
        string действие = Действие(поле);
        var логика = поле.FindPropertyRelative("логика");
        if (логика == null || логика.managedReferenceValue == null)
            return действие == "действие не выбрано" ? "Выберите объект и действие" : действие;
        if (глубина >= 32 || !путь.Add(логика.managedReferenceId)) return "цикл или слишком глубокая логика";
        try
        {
            string условие = УсловиеСобытияDrawer.ТекстСводки(логика.FindPropertyRelative("условие"));
            string результат = "Если " + условие + "\n  " + (действие == "действие не выбрано" ? "Выберите действие" : действие);
            if (логика.FindPropertyRelative("ветвление").boolValue)
            {
                string далее = Список(логика.FindPropertyRelative("далее"), глубина + 1, путь);
                string иначе = Список(логика.FindPropertyRelative("иначе"), глубина + 1, путь);
                if (далее != null) результат += "\n  Затем\n" + далее;
                if (иначе != null) результат += "\nиначе\n" + иначе;
            }
            return результат;
        }
        finally { путь.Remove(логика.managedReferenceId); }
    }

    static string Список(SerializedProperty поле, int глубина, HashSet<long> путь)
    {
        var список = поле?.FindPropertyRelative("события");
        if (список == null || список.arraySize == 0) return null;
        var части = new List<string>();
        for (int i = 0; i < список.arraySize; i++)
            части.Add("  " + (i + 1) + ". " + СводкаСобытия(список.GetArrayElementAtIndex(i), глубина, путь).Replace("\n", "\n  "));
        return string.Join("\n", части);
    }

    internal static bool ЕстьПредупреждение(SerializedProperty поле) => ЕстьПредупреждение(поле, 0, new HashSet<long>());
    static bool ЕстьПредупреждение(SerializedProperty поле, int глубина, HashSet<long> путь)
    {
        if (поле == null || глубина >= 32) return глубина >= 32;
        СобытиеDrawer.НайтиДляСводки(поле, out _, out string сообщение);
        if (сообщение != null && !сообщение.StartsWith("Выберите", StringComparison.Ordinal)
            && !сообщение.StartsWith("Укажите", StringComparison.Ordinal)) return true;
        var логика = поле.FindPropertyRelative("логика");
        if (логика == null || логика.managedReferenceValue == null) return false;
        long id = логика.managedReferenceId;
        if (!путь.Add(id)) return true;
        try
        {
            if (УсловиеСобытияDrawer.ЕстьПредупреждение(логика.FindPropertyRelative("условие"))) return true;
            if (!логика.FindPropertyRelative("ветвление").boolValue) return false;
            foreach (string ветвь in new[] { "далее", "иначе" })
            {
                var список = логика.FindPropertyRelative(ветвь).FindPropertyRelative("события");
                for (int i = 0; i < список.arraySize; i++)
                    if (ЕстьПредупреждение(список.GetArrayElementAtIndex(i), глубина + 1, путь)) return true;
            }
            return false;
        }
        finally { путь.Remove(id); }
    }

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
#if UNITY_6000_5_OR_NEWER
        string id = цель.GetEntityId().ToString();
#else
        string id = цель.GetInstanceID().ToString();
#endif
        string ключ = "Runity.Logic." + id + "." + поле.propertyPath;
        string путь = поле.propertyPath;
        for (int i = путь.IndexOf('.'); i >= 0; i = путь.IndexOf('.', i + 1))
        {
            var предок = поле.serializedObject.FindProperty(путь.Substring(0, i));
            if (предок != null && предок.propertyType == SerializedPropertyType.ManagedReference)
                ключ += "|" + предок.managedReferenceId;
        }
        if (поле.propertyType == SerializedPropertyType.ManagedReference) ключ += "|" + поле.managedReferenceId;
        return ключ;
    }
    internal static bool Раскрыто(SerializedProperty поле, bool поУмолчанию) => SessionState.GetBool(Ключ(поле), поУмолчанию);
    internal static void Раскрыть(SerializedProperty поле, bool значение) => SessionState.SetBool(Ключ(поле), значение);
}
#endif
