#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Характер взаимодействия компонентов, установленный правилом диагностики.</summary>
public enum КатегорияВзаимодействия
{
    НеОпределено, СовместнаяРабота, ВозможныйКонфликт, Несовместимость
}

/// <summary>Описание проблемы без выполнения игровых методов и свойств.</summary>
public sealed class ПроблемаRunity
{
    public readonly Component компонент;
    public readonly string поле, причина, последствия, исправление;
    public readonly MessageType важность;
    public readonly КатегорияВзаимодействия взаимодействие;
    internal readonly Action исправить;
    public bool МожноИсправить => исправить != null && компонент != null && !EditorUtility.IsPersistent(компонент) && !EditorApplication.isPlayingOrWillChangePlaymode;

    internal ПроблемаRunity(Component компонент, string поле, string причина, string последствия, string исправление,
        MessageType важность, Action исправить, КатегорияВзаимодействия взаимодействие = КатегорияВзаимодействия.НеОпределено)
    {
        this.компонент = компонент; this.поле = поле; this.причина = причина;
        this.последствия = последствия; this.исправление = исправление;
        this.важность = важность; this.исправить = исправить;
        this.взаимодействие = взаимодействие;
    }

    /// <summary>Применяет предложенное исправление после явного нажатия кнопки.</summary>
    public void Исправить()
    {
        if (!МожноИсправить) return;
        исправить();
    }
}

/// <summary>Контекст правила. Изменения сериализованных полей поддерживают Undo.</summary>
public sealed class КонтекстДиагностики
{
    public readonly Component компонент;
    public readonly SerializedObject данные;
    readonly List<ПроблемаRunity> проблемы;
    internal КонтекстДиагностики(Component компонент, SerializedObject данные, List<ПроблемаRunity> проблемы)
    { this.компонент = компонент; this.данные = данные; this.проблемы = проблемы; }

    /// <summary>Добавляет сообщение. Исправление получает новый SerializedObject при нажатии.</summary>
    public void Сообщить(string поле, string причина, string последствия, string исправление,
        MessageType важность = MessageType.Warning, Action<SerializedObject> изменить = null)
    {
        Component цель = компонент;
        Action действие = null;
        if (изменить != null) действие = () =>
        {
            if (цель == null) return;
            using var свежие = new SerializedObject(цель);
            Undo.RecordObject(цель, "Исправить настройку Runity");
            изменить(свежие);
            свежие.ApplyModifiedProperties();
            PrefabUtility.RecordPrefabInstancePropertyModifications(цель);
        };
        Добавить(поле, причина, последствия, исправление, важность, действие);
    }

    internal void СообщитьВзаимодействие(string поле, КатегорияВзаимодействия вид, string причина,
        string последствия, string исправление)
    {
        проблемы.Add(new ПроблемаRunity(компонент, поле, причина, последствия, исправление,
            вид == КатегорияВзаимодействия.Несовместимость ? MessageType.Error
            : вид == КатегорияВзаимодействия.СовместнаяРабота ? MessageType.Info : MessageType.Warning, null, вид));
    }

    internal void Добавить(string поле, string причина, string последствия, string исправление, MessageType важность, Action действие = null)
        => проблемы.Add(new ПроблемаRunity(компонент, поле, причина, последствия, исправление, важность, действие));
}

/// <summary>Общий анализатор компонентов. Новые правила регистрируются по типу компонента.</summary>
public static partial class ДиагностикаRunity
{
    static readonly List<(Type тип, Action<Component, КонтекстДиагностики> правило)> правила = new();
    static readonly List<(Type тип, Func<SerializedObject, string, bool> активно)> активность = new();
    static readonly Dictionary<(Type, string), FieldInfo> поля = new();
    const BindingFlags Флаги = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    static ДиагностикаRunity()
    {
        ЗарегистрироватьВзаимодействия();
        Регистрировать<МашинаСостояний>((c, d) =>
        {
            string ошибка = c.ОшибкаКонфигурации();
            if (ошибка != null)
                d.Сообщить("_состояния", ошибка, "Машина не запустится с этой настройкой.",
                    "Проверьте состояния, начальное состояние и переходы.", MessageType.Error);
        });
        РегистрироватьАктивность<МашинаСостояний>((s, p) =>
        {
            const string конец = ".условие";
            if (!p.StartsWith("_переходы.", StringComparison.Ordinal) || !p.EndsWith(конец, StringComparison.Ordinal))
                return true;
            SerializedProperty проверка = s.FindProperty(p.Substring(0, p.Length - конец.Length) + ".проверятьУсловие");
            return проверка == null || проверка.boolValue;
        });
        РегистрироватьАктивность<Наведение>((s, p) => p != "_цель" ||
            (ЦельНаведения)s.FindProperty("_наЧто").intValue == ЦельНаведения.Объект);
        РегистрироватьАктивность<БлокИнвентаря>((s, p) => p != "_инвентарь");
        РегистрироватьАктивность<ВыводЗначения>((s, p) =>
            p != "_объект" && p != "_источникЗначения" && p != "_второйИсточник");
        РегистрироватьАктивность<Картинка>((s, p) => p != "_значениеИз");
        Регистрировать<Наведение>((c, d) =>
        {
            if ((ЦельНаведения)d.данные.FindProperty("_наЧто").intValue == ЦельНаведения.Замеченный
                && c.GetComponent<ПолеЗрения>() == null)
                d.Сообщить("_наЧто", "Для наведения на замеченного нужно Поле зрения на этом объекте.",
                    "Наведение не получит цель.", "Добавьте Поле зрения или выберите другой режим.");
        });
        Регистрировать<БлокИнвентаря>((c, d) =>
        {
            if (d.данные.FindProperty("_инвентарь").objectReferenceValue != null || !c.gameObject.scene.IsValid()) return;
            int число = Object.FindObjectsByType<Инвентарь>(FindObjectsInactive.Exclude).Length;
            if (число == 0)
                d.Сообщить("_инвентарь", "Инвентарь не указан и не найден на сцене.",
                    "Блок не сможет показать предметы.", "Укажите инвентарь.");
            else if (число > 1)
                d.Сообщить("_инвентарь", "На сценах несколько инвентарей, а источник не указан.",
                    "Блок может показать содержимое другого инвентаря.", "Укажите нужный инвентарь явно.");
        });
        Регистрировать<ВыводЗначения>((c, d) =>
        {
            var основной = ПолучитьИсточник(c, "_источникЗначения");
            if (основной != null && основной.выбран)
            {
                ПроверитьИсточник(основной, "_источникЗначения", d);
                if (d.данные.FindProperty("_объект").objectReferenceValue != null
                    || !string.IsNullOrEmpty(d.данные.FindProperty("_поле").stringValue))
                    d.Сообщить("_источникЗначения", "Одновременно заполнена старая привязка значения.",
                        "При выводе используется новая привязка.", "Проверьте выбранный источник и удалите лишнюю старую привязку.");
            }
            else
            {
                var объект = d.данные.FindProperty("_объект").objectReferenceValue as GameObject;
                string поле = d.данные.FindProperty("_поле").stringValue;
                int число = объект == null || string.IsNullOrEmpty(поле) ? 0
                    : ВыводЗначения.Варианты(объект).Count(в => в.название == поле);
                if (число != 1)
                    d.Сообщить("_источникЗначения", число > 1 ? "Старая привязка соответствует нескольким полям."
                        : "Источник выводимого значения не выбран или удалён.",
                        "Текст покажет обозначение недоступного значения.", "Выберите источник значения заново.");
            }
            if ((ФорматВыводаЗначения)d.данные.FindProperty("_формат").intValue == ФорматВыводаЗначения.ДваЗначения)
                ПроверитьИсточник(ПолучитьИсточник(c, "_второйИсточник"), "_второйИсточник", d);
        });
        Регистрировать<Картинка>((c, d) =>
        {
            var источник = ПолучитьИсточник(c, "_значениеИз");
            var image = c.GetComponent<UnityEngine.UI.Image>();
            if (источник == null || !источник.выбран || image == null) return;
            using var данныеКартинки = new SerializedObject(image);
            if (данныеКартинки.FindProperty("m_Type") is SerializedProperty тип && тип.intValue == (int)UnityEngine.UI.Image.Type.Filled)
                ПроверитьИсточник(источник, "_значениеИз", d);
        });
        Регистрировать<Здоровье>((c, d) =>
        {
            var текущее = d.данные.FindProperty("_текущее");
            var максимум = d.данные.FindProperty("_максимальное");
            if (максимум.intValue <= 0)
                d.Сообщить(максимум.propertyPath, "Максимальное здоровье равно нулю или меньше.",
                    "Объект не сможет иметь положительное здоровье.", "Укажите положительный максимум.");
            if (максимум.intValue > 0 && (текущее.intValue < 0 || текущее.intValue > максимум.intValue))
                d.Сообщить(текущее.propertyPath, "Текущее здоровье выходит за допустимые границы.",
                    "При изменении здоровья значение будет ограничено.", "Приведите его к диапазону от нуля до максимума.",
                    MessageType.Warning, s =>
                    {
                        var a = s.FindProperty("_текущее"); var b = s.FindProperty("_максимальное");
                        if (b.intValue > 0) a.intValue = Mathf.Clamp(a.intValue, 0, b.intValue);
                    });
            if ((ДействиеПриПотереЗдоровья)d.данные.FindProperty("_действиеПриПотереЗдоровья").intValue == ДействиеПриПотереЗдоровья.УказанноеДействие)
            {
                var события = d.данные.FindProperty("_когдаЗакончилосьЗдоровье").FindPropertyRelative("события");
                if (события == null || события.arraySize == 0)
                    d.Сообщить("_когдаЗакончилосьЗдоровье", "При потере здоровья выбрано указанное действие, но список событий пуст.",
                        "После потери здоровья ничего не произойдёт.", "Добавьте действие в событие или выберите другое поведение.");
            }
        });
        Регистрировать<Спавнер>((c, d) =>
        {
            ПроверитьИнтервал(d, "_времяДоСпавнаМинимальное", "_времяДоСпавнаМаксимальное", "_времяДоСпавнаСлучайное");
            ПроверитьИнтервал(d, "_времяМеждуСпавномМинимальное", "_времяМеждуСпавномМаксимальное", "_времяМеждуСпавномСлучайное");
            var образец = d.данные.FindProperty("_когоКопирует").objectReferenceValue as GameObject;
            if (образец != null && c.transform.IsChildOf(образец.transform))
                d.Сообщить("_когоКопирует", "Спавнер находится внутри своего образца.",
                    "Копирование может создавать новые спавнеры и быстро увеличить число объектов.", "Выберите образец, который не содержит этот спавнер.");
        });
        Регистрировать<Таймер>((c, d) =>
        {
            var длительность = d.данные.FindProperty("_длительность");
            if ((СчётТаймера)d.данные.FindProperty("_счёт").intValue == СчётТаймера.ОбратныйОтсчёт && длительность.floatValue <= 0)
                d.Сообщить("_длительность", "Обратный отсчёт имеет неположительную длительность.",
                    "Таймер не сможет отсчитывать заданный интервал.", "Укажите длительность больше нуля.");
        });
        Регистрировать<ПроверкаПредмета>((c, d) =>
        {
            var инвентарь = d.данные.FindProperty("_инвентарь");
            if (инвентарь.objectReferenceValue == null && c.GetComponent<Инвентарь>() == null)
                d.Сообщить("_инвентарь", "Инвентарь не указан и отсутствует на этом объекте.",
                    "Проверка количества вещи завершится ошибкой.", "Укажите инвентарь или добавьте его на объект.");
            if (d.данные.FindProperty("_вещь").objectReferenceValue == null)
                d.Сообщить("_вещь", "Не выбрана вещь для проверки.",
                    "Количество вещи определить не удастся.", "Укажите вещь из инвентаря.");
        });
    }

    static void ПроверитьИнтервал(КонтекстДиагностики d, string минимум, string максимум, string случайный)
    {
        float а = d.данные.FindProperty(минимум).floatValue, б = d.данные.FindProperty(максимум).floatValue;
        if (а < 0 || d.данные.FindProperty(случайный).boolValue && (б < 0 || б < а))
            d.Сообщить(минимум, "Интервал спавна содержит отрицательное время или перепутанные границы.",
                "Копии могут появляться раньше ожидаемого.", "Укажите неотрицательное время и максимум не меньше минимума.");
    }

    /// <summary>Регистрирует проверку для типа и его наследников. Правило не должно менять данные при проверке.</summary>
    public static void Регистрировать<T>(Action<T, КонтекстДиагностики> правило) where T : Component
    {
        if (правило == null) throw new ArgumentNullException(nameof(правило));
        правила.Add((typeof(T), (c, d) => правило((T)c, d)));
    }

    /// <summary>Указывает, какие сериализованные поля участвуют в проверке при текущем режиме.</summary>
    public static void РегистрироватьАктивность<T>(Func<SerializedObject, string, bool> активно) where T : Component
    {
        if (активно == null) throw new ArgumentNullException(nameof(активно));
        активность.Add((typeof(T), активно));
    }

    /// <summary>Показывает, участвует ли компонент в общей диагностике.</summary>
    public static bool Поддерживает(Component c) => c != null && (c is Компонент || правила.Any(p => p.тип.IsInstanceOfType(c)));

    static ИсточникЗначения ПолучитьИсточник(Component c, string путь)
    { НайтиПоле(c, путь, out object значение); return значение as ИсточникЗначения; }

    /// <summary>Проверяет один компонент без изменения сцены.</summary>
    public static List<ПроблемаRunity> Проверить(Component компонент)
    {
        var результат = new List<ПроблемаRunity>();
        if (компонент == null) return результат;
        using var данные = new SerializedObject(компонент);
        var контекст = new КонтекстДиагностики(компонент, данные, результат);
        ПроверитьТребования(компонент, контекст);
        foreach (var правило in правила)
        {
            if (!правило.тип.IsInstanceOfType(компонент)) continue;
            try { правило.правило(компонент, контекст); }
            catch (Exception e)
            {
                Debug.LogException(e, компонент);
                контекст.Сообщить("", "Не удалось выполнить правило диагностики " + правило.тип.Name + ".",
                    "Часть настроек осталась без проверки.", "Посмотрите исключение в Console.", MessageType.Error);
            }
        }
        SerializedProperty p = данные.GetIterator();
        bool внутрь = true;
        var ссылки = new HashSet<long>();
        var ошибкиАктивности = new HashSet<Type>();
        while (p.Next(внутрь))
        {
            внутрь = true;
            if (p.depth > 32 || p.propertyPath == "m_Script") { внутрь = false; continue; }
            bool полеАктивно = true;
            foreach (var a in активность)
            {
                if (!a.тип.IsInstanceOfType(компонент) || ошибкиАктивности.Contains(a.тип)) continue;
                try { if (!a.активно(данные, p.propertyPath)) { полеАктивно = false; break; } }
                catch (Exception e)
                {
                    ошибкиАктивности.Add(a.тип);
                    Debug.LogException(e, компонент);
                    контекст.Сообщить("", "Не удалось проверить режим поля " + a.тип.Name + ".",
                        "Часть настроек могла быть проверена без учёта режима.", "Посмотрите исключение в Console.", MessageType.Error);
                }
            }
            if (!полеАктивно) { внутрь = false; continue; }
            if (p.propertyType == SerializedPropertyType.ManagedReference && !ссылки.Add(p.managedReferenceId))
            { внутрь = false; continue; }
            FieldInfo поле = НайтиПоле(компонент, p.propertyPath, out object значение);
            if (поле == null) continue;
            ПроверитьАтрибуты(компонент.GetType(), поле, p, контекст);
            if (значение is Событие событие) { ПроверитьСобытие(событие, p.propertyPath, контекст, 0); внутрь = false; }
            else if (значение is ИсточникЗначения источник) { ПроверитьИсточник(источник, p.propertyPath, контекст); внутрь = false; }
            else if (значение is УсловиеСобытия условие)
            { ПроверитьУсловие(условие, p.propertyPath, контекст, new HashSet<УсловиеСобытия>(), 0); внутрь = false; }
        }
        return результат;
    }

    static void ПроверитьТребования(Component c, КонтекстДиагностики d)
    {
        var типы = new HashSet<Type>();
        foreach (RequireComponent требование in c.GetType().GetCustomAttributes(typeof(RequireComponent), true))
            foreach (Type тип in new[] { требование.m_Type0, требование.m_Type1, требование.m_Type2 })
                if (тип != null) типы.Add(тип);
        foreach (Type тип in типы)
        {
            if (c.GetComponent(тип) != null) continue;
            GameObject объект = c.gameObject;
            Action добавить = null;
            if (typeof(Component).IsAssignableFrom(тип) && !тип.IsAbstract && !typeof(Transform).IsAssignableFrom(тип))
                добавить = () => { if (объект != null && объект.GetComponent(тип) == null) Undo.AddComponent(объект, тип); };
            d.Добавить("", "Отсутствует обязательный компонент " + тип.Name + ".",
                "Компонент Runity может не запуститься или обратиться к отсутствующему компоненту.",
                "Добавьте " + тип.Name + " на этот объект.", MessageType.Error, добавить);
        }
    }

    static FieldInfo ПолеТипа(Type тип, string имя)
    {
        if (поля.TryGetValue((тип, имя), out FieldInfo поле)) return поле;
        for (Type т = тип; т != null; т = т.BaseType)
            if ((поле = т.GetField(имя, Флаги)) != null) break;
        поля[(тип, имя)] = поле;
        return поле;
    }

    static FieldInfo НайтиПоле(object корень, string путь, out object значение)
    {
        значение = корень;
        FieldInfo поле = null;
        string[] части = путь.Split('.');
        for (int i = 0; i < части.Length; i++)
        {
            if (значение == null) return null;
            if (части[i] == "Array" && i + 1 < части.Length && части[i + 1].StartsWith("data[", StringComparison.Ordinal))
            {
                string индекс = части[++i];
                if (!int.TryParse(индекс.Substring(5, индекс.Length - 6), out int n) || !(значение is IList список) || n >= список.Count) return null;
                значение = список[n]; поле = null;
                continue;
            }
            поле = ПолеТипа(значение.GetType(), части[i]);
            if (поле == null) return null;
            значение = поле.GetValue(значение);
        }
        // Элемент списка сам может быть событием или условием.
        return поле ?? (значение != null ? typeof(ДиагностикаRunity).GetField(nameof(маркер), BindingFlags.Static | BindingFlags.NonPublic) : null);
    }
    static object маркер;

    static void ПроверитьАтрибуты(Type тип, FieldInfo поле, SerializedProperty p, КонтекстДиагностики d)
        => ПроверитьАтрибуты(тип, поле, p, (п, причина, последствия, исправление, важность) =>
            d.Сообщить(п, причина, последствия, исправление, важность));

    static void ПроверитьАтрибуты(Type тип, FieldInfo поле, SerializedProperty p,
        Action<string, string, string, string, MessageType> сообщить)
    {
        if (поле.DeclaringType == typeof(ДиагностикаRunity)) return;
        PropertyInfo свойство = поле.DeclaringType != null && поле.DeclaringType.IsAssignableFrom(тип)
            ? тип.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .FirstOrDefault(x => string.Equals(x.Name, поле.Name.TrimStart('_'), StringComparison.OrdinalIgnoreCase)) : null;
        bool Есть<T>() where T : Attribute => поле.IsDefined(typeof(T), true) || свойство != null && свойство.IsDefined(typeof(T), true);
        T Атрибут<T>() where T : Attribute => поле.GetCustomAttribute<T>(true) ?? свойство?.GetCustomAttribute<T>(true);
        var внутри = ОтрисовкаАтрибутов.Внутреннее(p);
        if (Есть<ОбязательноеAttribute>() && ОтрисовкаАтрибутов.Пустое(p))
            сообщить(p.propertyPath, "Обязательное поле «" + p.displayName + "» не заполнено.",
                "Объект может не выполнить своё действие.", "Заполните поле в инспекторе.", MessageType.Error);
        if (внутри.propertyType != SerializedPropertyType.Float && внутри.propertyType != SerializedPropertyType.Integer) return;
        double число = внутри.propertyType == SerializedPropertyType.Float ? внутри.doubleValue : внутри.longValue;
        if (double.IsNaN(число) || double.IsInfinity(число))
        {
            сообщить(p.propertyPath, "Число не имеет конечного значения.", "Расчёты могут перестать работать.",
                "Введите конечное число.", MessageType.Error);
            return;
        }
        var диапазон = Атрибут<ДиапазонAttribute>(); var минимум = Атрибут<МинимумAttribute>();
        var диапазонUnity = Атрибут<RangeAttribute>(); var минимумUnity = Атрибут<MinAttribute>();
        if (диапазон != null && (число < диапазон.минимум || число > диапазон.максимум)
            || минимум != null && число < минимум.минимум
            || диапазонUnity != null && (число < диапазонUnity.min || число > диапазонUnity.max)
            || минимумUnity != null && число < минимумUnity.min)
            сообщить(p.propertyPath, "Число «" + p.displayName + "» вне допустимых границ.",
                "Поведение объекта может отличаться от ожидаемого.", "Введите значение в указанном диапазоне.", MessageType.Warning);
    }

    static Type ТипИзИмени(string имя)
    {
        int разделитель = (имя ?? "").IndexOf(':');
        if (разделитель < 0) return null;
        try { return Type.GetType(имя.Substring(разделитель + 1) + ", " + имя.Substring(0, разделитель)); }
        catch (Exception) { return null; }
    }

    // Проверяем только метаданные. Чтение свойства может запустить игровую логику.
    static MemberInfo ЧленИзПодписи(string подпись)
    {
        string[] части = (подпись ?? "").Split('|');
        if (части.Length < 3) return null;
        Type тип = ТипИзИмени(части[0]);
        if (тип == null) return null;
        foreach (MemberInfo член in тип.GetMember(части[1], Флаги | BindingFlags.Static))
            if (Событие.Подпись(new Событие.Вариант { член = член }) == подпись) return член;
        return null;
    }

    static void ПроверитьИсточник(ИсточникЗначения источник, string путь, КонтекстДиагностики d)
    {
        if (источник == null || !источник.выбран)
        {
            d.Сообщить(путь, "Источник значения не выбран.", "Условие или действие не получит значение.",
                "Выберите поле или свойство компонента.", MessageType.Error);
            return;
        }
        if (источник.сДругим)
        {
            Type тип = ТипИзИмени(источник.ТипДругогоДляДиагностики);
            MemberInfo член = ЧленИзПодписи(ИсточникПодпись(источник));
            if (тип == null || !typeof(Component).IsAssignableFrom(тип) || член == null || !член.DeclaringType.IsAssignableFrom(тип))
                d.Сообщить(путь, "Поле участника события больше не найдено.", "Значение не удастся прочитать.",
                    "Выберите поле участника заново.", MessageType.Error);
            return;
        }
        if (источник.компонент != null && источник.объект == null)
        {
            string объектПуть = путь + "._объект", компонентПуть = путь + "._компонент";
            d.Сообщить(путь, "У источника отсутствует объект выбранного компонента.",
                "Значение не удастся прочитать.", "Восстановите объект компонента.", MessageType.Error, s =>
                {
                    var о = s.FindProperty(объектПуть); var к = s.FindProperty(компонентПуть);
                    if (о != null && к?.objectReferenceValue is Component c && о.objectReferenceValue == null)
                        о.objectReferenceValue = c.gameObject;
                });
            return;
        }
        if (источник.НайтиЧлен() == null)
            d.Сообщить(путь, "Объект, компонент или выбранное поле источника недоступны.",
                "Условие или действие не получит значение.", "Выберите источник заново.", MessageType.Error);
    }

    static string ИсточникПодпись(ИсточникЗначения источник)
    {
        // Подпись доступна без чтения значения через сериализацию обычного объекта.
        return источник.ПодписьДляДиагностики;
    }

    static void ПроверитьСобытие(Событие событие, string путь, КонтекстДиагностики d, int глубина)
    {
        if (глубина >= 32)
        {
            d.Сообщить(путь, "Слишком глубокая или циклическая логика события.", "Вложенное действие будет пропущено.",
                "Уберите цикл или сократите вложенность.", MessageType.Error);
            return;
        }
        bool естьДействие = !string.IsNullOrEmpty(событие.компонент) || !string.IsNullOrEmpty(событие.сигнатура);
        if (!естьДействие && (событие.логика == null || !событие.логика.ветвление
            || (событие.логика.далее.события == null || событие.логика.далее.события.Count == 0)
            && (событие.логика.иначе.события == null || событие.логика.иначе.события.Count == 0)))
            d.Сообщить(путь, "В событии не выбрано действие.", "Эта запись ничего не выполняет.",
                "Выберите действие или удалите пустую запись.");
        if (естьДействие)
        {
            if (событие.сДругим && событие.поИмени)
                d.Сообщить(путь, "Одновременно выбраны участник и поиск по имени.",
                    "При вызове будет использован участник.", "Оставьте один способ выбора объекта.");
            if (!событие.сДругим && событие.поИмени && string.IsNullOrWhiteSpace(событие.имяОбъекта))
                d.Сообщить(путь, "Не указано имя объекта для поиска.", "Действие не найдёт объект.",
                    "Укажите имя или выберите объект напрямую.", MessageType.Error);
            MemberInfo член = null;
            if (!событие.сДругим && !событие.поИмени)
            {
                if (событие.объект == null && событие.компонентЦели != null)
                {
                    string объектПуть = путь + ".объект", компонентПуть = путь + ".компонентЦели";
                    d.Сообщить(путь, "У действия отсутствует объект выбранного компонента.",
                        "Действие не будет вызвано.", "Восстановите объект компонента.", MessageType.Error, s =>
                        {
                            var о = s.FindProperty(объектПуть); var к = s.FindProperty(компонентПуть);
                            if (о != null && к?.objectReferenceValue is Component c && о.objectReferenceValue == null)
                                о.objectReferenceValue = c.gameObject;
                        });
                }
                else if (!событие.ПопробоватьНайти(событие.объект, false, out Событие.Вариант вариант, out string ошибка))
                    d.Сообщить(путь, ошибка ?? "Объект или действие события не найдены.",
                        "Действие не будет вызвано.", "Укажите объект и выберите действие заново.", MessageType.Error);
                else член = вариант.член;
            }
            else if (!string.IsNullOrEmpty(событие.сигнатура))
            {
                член = ЧленИзПодписи(событие.сигнатура);
                Type тип = ТипИзИмени(событие.типЦели);
                bool подходит = член != null && тип != null && (член.DeclaringType.IsAssignableFrom(тип)
                    || член.DeclaringType == typeof(ДействияКомпонента) && typeof(Component).IsAssignableFrom(тип)
                    || член.DeclaringType == typeof(ДействияОбъекта) && тип == typeof(ДействияОбъекта));
                if (!подходит)
                    d.Сообщить(путь, "Выбранное динамическое действие больше не найдено.",
                        "Событие не сможет вызвать действие на найденном объекте.", "Выберите действие заново.", MessageType.Error);
            }
            else
            {
                bool известно = событие.ПроверитьСтароеДинамическоеДействие(out bool доступно);
                if (известно && !доступно)
                    d.Сообщить(путь, "Старое динамическое действие отсутствует или неоднозначно.",
                        "Событие может пропустить действие.", "Выберите действие заново.", MessageType.Error);
            }
            if (член != null && событие.аргументыИзИсточников != null)
            {
                Type[] типы = член is PropertyInfo свойство ? new[] { свойство.PropertyType }
                    : член is MethodInfo метод ? метод.GetParameters().Select(p => p.ParameterType).ToArray() : Array.Empty<Type>();
                for (int i = 0; i < Math.Min(типы.Length, событие.аргументыИзИсточников.Count); i++)
                {
                    var привязка = событие.аргументыИзИсточников[i];
                    if (привязка == null || привязка.режим == РежимАргументаСобытия.ВведённоеЗначение) continue;
                    string место = путь + ".аргументыИзИсточников.Array.data[" + i + "]";
                    Type типИсточника = привязка.режим == РежимАргументаСобытия.ОбъектСобытия ? typeof(GameObject) : привязка.источник?.ТипЗначения;
                    if (привязка.режим == РежимАргументаСобытия.ИзКомпонента)
                        ПроверитьИсточник(привязка.источник, место + ".источник", d);
                    if (типИсточника != null && !Событие.МожноПривязать(типИсточника, типы[i]))
                        d.Сообщить(место, "Тип источника не подходит аргументу " + (i + 1) + ".",
                            "Действие завершится ошибкой при передаче значения.", "Выберите источник подходящего типа.", MessageType.Error);
                }
            }
        }
        if (событие.логика == null) return;
        ПроверитьУсловие(событие.логика.условие, путь + ".логика.условие", d, new HashSet<УсловиеСобытия>(), 0);
        if (!событие.логика.ветвление) return;
        ПроверитьВетвь(событие.логика.далее, путь + ".логика.далее", d, глубина + 1);
        ПроверитьВетвь(событие.логика.иначе, путь + ".логика.иначе", d, глубина + 1);
    }

    static void ПроверитьВетвь(События ветвь, string путь, КонтекстДиагностики d, int глубина)
    {
        if (ветвь.события == null) return;
        for (int i = 0; i < ветвь.события.Count; i++)
            ПроверитьСобытие(ветвь.события[i], путь + ".события.Array.data[" + i + "]", d, глубина);
    }

    static Type НормальныйТип(Type тип)
    {
        if (тип == typeof(Число) || тип == typeof(Дробное) || тип == typeof(int) || тип == typeof(float)
            || тип == typeof(double) || тип == typeof(decimal) || тип == typeof(byte) || тип == typeof(sbyte)
            || тип == typeof(short) || тип == typeof(ushort) || тип == typeof(uint) || тип == typeof(long) || тип == typeof(ulong))
            return typeof(double);
        if (тип == typeof(Флажок)) return typeof(bool);
        if (тип == typeof(Строка)) return typeof(string);
        if (тип == typeof(Цвет)) return typeof(Color);
        if (тип == typeof(Направление2D)) return typeof(Vector2);
        if (тип == typeof(Направление3D)) return typeof(Vector3);
        if (тип == typeof(Объект) || тип == typeof(Трансформация) || тип == typeof(Спрайт)
            || тип != null && typeof(Object).IsAssignableFrom(тип)) return typeof(Object);
        return тип;
    }

    static void ПроверитьУсловие(УсловиеСобытия условие, string путь, КонтекстДиагностики d, HashSet<УсловиеСобытия> путьУсловий, int глубина)
    {
        void Ошибка(string причина, string решение) => d.Сообщить(путь, причина, "Действие события не будет выполнено.", решение, MessageType.Error);
        if (условие == null) { Ошибка("Условие отсутствует.", "Добавьте условие."); return; }
        if (глубина >= 16 || !путьУсловий.Add(условие)) { Ошибка("Условие содержит цикл или слишком глубоко вложено.", "Уберите цикл или сократите вложенность."); return; }
        try
        {
            if (условие.вид == ВидУсловияСобытия.Сравнение)
            {
                var а = условие.левый; var б = условие.правый;
                if (а == null || б == null) { Ошибка("Не заполнены обе стороны сравнения.", "Укажите оба значения."); return; }
                if (а.вид == ВидОперандаУсловия.Источник) ПроверитьИсточник(а.источник, путь + ".левый.источник", d);
                if (б.вид == ВидОперандаУсловия.Источник) ПроверитьИсточник(б.источник, путь + ".правый.источник", d);
                Type тА = НормальныйТип(а.ТипЗначения()), тБ = НормальныйТип(б.ТипЗначения());
                if (а.вид == ВидОперандаУсловия.Перечисление && тБ?.IsEnum == true)
                { тА = тБ; if (!Enum.IsDefined(тБ, а.имяВарианта ?? "")) Ошибка("Вариант перечисления не найден.", "Выберите существующий вариант."); }
                if (б.вид == ВидОперандаУсловия.Перечисление && тА?.IsEnum == true)
                { тБ = тА; if (!Enum.IsDefined(тА, б.имяВарианта ?? "")) Ошибка("Вариант перечисления не найден.", "Выберите существующий вариант."); }
                if (тА == null || тБ == null) { Ошибка("Тип одной из сторон сравнения неизвестен.", "Выберите источник или вариант перечисления."); return; }
                if (тА != тБ) { Ошибка("Типы сторон сравнения несовместимы.", "Выберите значения одного типа."); return; }
                int операция = (int)условие.сравнение;
                if (операция < 0 || операция > 8 || операция > 1 && (тА != typeof(double) && тА != typeof(string)
                    || тА == typeof(double) && операция > 5))
                    Ошибка("Операция не подходит типу значений.", "Выберите подходящий способ сравнения.");
                return;
            }
            if (условие.вид != ВидУсловияСобытия.И && условие.вид != ВидУсловияСобытия.Или && условие.вид != ВидУсловияСобытия.Не)
            { Ошибка("Неизвестный вид условия.", "Выберите вид условия заново."); return; }
            if (условие.условия == null || условие.условия.Count == 0
                || условие.вид == ВидУсловияСобытия.Не && условие.условия.Count != 1)
            { Ошибка("Группа условий заполнена неправильно.", "Добавьте условия. Для «Не» требуется одно условие."); return; }
            for (int i = 0; i < условие.условия.Count; i++)
                ПроверитьУсловие(условие.условия[i], путь + ".условия.Array.data[" + i + "]", d, путьУсловий, глубина + 1);
        }
        finally { путьУсловий.Remove(условие); }
    }
}
#endif
