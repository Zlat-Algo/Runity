using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditorInternal;
#endif
using UnityEngine;
using Component = UnityEngine.Component;

[Serializable]
public struct События
{
    public List<Событие> события;

    public void Вызвать() => Вызвать(null);

    /// <summary>
    /// Вызывает все действия. «Другой» - тот, кого коснулись (кто вошёл, в кого попали): действия, выбранные для него, выполняются на нём
    /// </summary>
    public void Вызвать(GameObject другой) => Вызвать(другой, 0);

    internal void Вызвать(GameObject другой, int глубина) => Вызвать(другой, глубина, default);

    /// <summary>Вызывает события с именем и владельцем для журнала диагностики.</summary>
    public void ВызватьИз(Component владелец, string имя, GameObject другой = null)
        => Вызвать(другой, 0, new КонтекстТрассыСобытия(владелец, имя));

    internal void Вызвать(GameObject другой, int глубина, КонтекстТрассыСобытия трасса)
    {
        if (события == null) return;
        for (int i = 0; i < события.Count; i++)
            события[i].Вызвать(другой, глубина, ТрассаСобытий.Включена ? трасса.Вложенный("Действие " + (i + 1)) : default);
    }
}

/// <summary>
/// Помечает События, которые знают, с кем это случилось: кто вошёл, в кого попали, кто подобрал.
/// В таких событиях можно выбрать действие не только с заранее указанным объектом, но и с этим «другим» -
/// даже если его ещё нет на сцене (например, он появится из Спавнера)
/// </summary>
[AttributeUsage(AttributeTargets.Field)]
public class КтоКоснулсяAttribute : Attribute
{
    /// <summary>
    /// Как «другой» называется в инспекторе: «Тот, кто вошёл», «В кого попали» и т.п.
    /// </summary>
    public readonly string подпись;

    /// <summary>
    /// Помечает События, которые знают, с кем это случилось
    /// </summary>
    public КтоКоснулсяAttribute(string подпись = "Тот, кого коснулись") => this.подпись = подпись;
}


[Serializable]
public partial struct Событие
{
    // Учитывает весь синхронный стек, включая повторный вход через пользовательский код.
    const int ПределСинхронныхВызовов = 64;
    [ThreadStatic] static int активныеВызовы;

    /// <summary>Необязательное условие и ветви. Пустое значение сохраняет обычный вызов действия.</summary>
    [SerializeReference] public ЛогикаСобытия логика;
    /// <summary>Необязательные источники аргументов. Остальные аргументы берутся из прежних полей.</summary>
    public List<ПривязкаАргументаСобытия> аргументыИзИсточников;
    public GameObject объект;
    // Старое название сохраняется для чтения ранее записанных сцен и префабов.
    public string компонент;
    public Component компонентЦели;
    public string сигнатура;
    public string типЦели;
    // Если "да", действие выполняется не с объектом, а с тем, кого коснулись (кто вошёл, в кого попали)
    public bool сДругим;
    // Если "да", объект ищется по имени во время игры: так префаб может действовать на объект сцены (например, на счётчик монет)
    public bool поИмени;
    public string имяОбъекта;
    //public string данные;

    public string _string;
    public int _int;
    public bool _bool;
    public float _float;
    public Color _Color;
    public UnityEngine.Object _Object;
    public Vector2 _Vector2;
    public Vector3 _Vector3;
    public Sprite _Sprite;
    public GameObject _GameObject;
    public Transform _Transform;

    public string _string1;
    public int _int1;
    public bool _bool1;
    public float _float1;
    public Color _Color1;
    public UnityEngine.Object _Object1;
    public Vector2 _Vector21;
    public Vector3 _Vector31;
    public Sprite _Sprite1;
    public GameObject _GameObject1;
    public Transform _Transform1;

    public string _string2;
    public int _int2;
    public bool _bool2;
    public float _float2;
    public Color _Color2;
    public UnityEngine.Object _Object2;
    public Vector2 _Vector22;
    public Vector3 _Vector32;
    public Sprite _Sprite2;
    public GameObject _GameObject2;
    public Transform _Transform2;

    public string _string3;
    public int _int3;
    public bool _bool3;
    public float _float3;
    public Color _Color3;
    public UnityEngine.Object _Object3;
    public Vector2 _Vector23;
    public Vector3 _Vector33;
    public Sprite _Sprite3;
    public GameObject _GameObject3;
    public Transform _Transform3;

    public string _string4;
    public int _int4;
    public bool _bool4;
    public float _float4;
    public Color _Color4;
    public UnityEngine.Object _Object4;
    public Vector2 _Vector24;
    public Vector3 _Vector34;
    public Sprite _Sprite4;
    public GameObject _GameObject4;
    public Transform _Transform4;

    // Имена пользовательских сборок могут начинаться с Unity, System или Microsoft.
    internal static bool СистемнаяСборка(Assembly сборка)
    {
        if (сборка == typeof(object).Assembly || сборка == typeof(Enumerable).Assembly
            || сборка == typeof(UnityEngine.Object).Assembly) return true;
#if UNITY_EDITOR
        // Проверяем расположение сборки в установке редактора, сохраняя пользовательские asmdef и DLL.
        if (сборка.IsDynamic) return false;
        try
        {
            string путь = сборка.Location;
            if (string.IsNullOrEmpty(путь)) return false;
            string редактор = System.IO.Path.GetFullPath(UnityEditor.EditorApplication.applicationContentsPath)
                .TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar)
                + System.IO.Path.DirectorySeparatorChar;
            return System.IO.Path.GetFullPath(путь).StartsWith(редактор, StringComparison.OrdinalIgnoreCase);
        }
        catch (NotSupportedException) { return false; }
#else
        return false;
#endif
    }

    static bool МожетБытьНаОбъекте(Type тип) => !СистемнаяСборка(тип.Assembly);

    internal const BindingFlags ФлагиЧленов =
        BindingFlags.Instance |
        BindingFlags.Static |
        BindingFlags.Public |
        BindingFlags.NonPublic |
        BindingFlags.DeclaredOnly;

    // Типы от самого компонента до его родителей-заготовок (Передвижение, ДвижениеКТочке и т.п.)
    internal static IEnumerable<Type> ТипыКомпонента(Type type)
    {
        yield return type;

        for (Type родитель = type.BaseType;
             родитель != null && родитель != typeof(RunityComponent) && родитель != typeof(Компонент) && родитель != typeof(MonoBehaviour) && родитель != typeof(Behaviour) && родитель != typeof(Component);
             родитель = родитель.BaseType)
        {
            if (typeof(Компонент).IsAssignableFrom(родитель)
                || (typeof(MonoBehaviour).IsAssignableFrom(родитель) && !СистемнаяСборка(родитель.Assembly)))
                yield return родитель;
        }
    }

    internal static IEnumerable<MethodInfo> МетодыТипа(Type type)
        => ТипыКомпонента(type).SelectMany(t => t.GetMethods(ФлагиЧленов)).Where(m => !m.IsSpecialName && !m.IsGenericMethod);

    internal static IEnumerable<PropertyInfo> СвойстваТипа(Type type)
        => ТипыКомпонента(type).SelectMany(t => t.GetProperties(ФлагиЧленов));

    // Что можно выбрать в событии: действия с самим объектом, члены его компонентов и включение-выключение компонентов
    internal struct Вариант
    {
        public string название;
        public object цель;
        public MemberInfo член;
        public Component владелец;
        public Type типЦели;
    }

    // В списке действий показывается только то, что компонент открыл для всех: служебные методы (Update, OnCollisionEnter и т.п.)
    // и методы с параметрами, которые в событии не задать, только запутали бы. Старые события со служебными методами продолжают работать
    internal static bool ВидноВСписке(Вариант вариант)
    {
        if (вариант.член.IsDefined(typeof(ObsoleteAttribute), true)) return false;
        if (вариант.член is PropertyInfo свойство) return свойство.GetSetMethod(false) != null && ПоддерживаетсяВСобытии(свойство.PropertyType);
        if (!(вариант.член is MethodInfo метод) || !метод.IsPublic) return false;
        ParameterInfo[] параметры = метод.GetParameters();
        return параметры.Length <= 5 && параметры.All(п => ПоддерживаетсяВСобытии(п.ParameterType));
    }

    static bool ПоддерживаетсяВСобытии(Type тип) =>
        ПолеДляТипа(тип) != ТипПоля.Нет;

#if UNITY_EDITOR
    static List<Вариант> поТипам;

    // Для «другого» объекта, которого ещё нет: действия всех компонентов Runity и своих скриптов, которые могут на нём оказаться
    internal static List<Вариант> ВариантыПоТипам()
    {
        if (поТипам != null) return поТипам;
        поТипам = new List<Вариант>();
        поТипам.AddRange(ВариантыТипа("Объект", null, typeof(ДействияОбъекта), null, typeof(ДействияОбъекта)));
        foreach (Type тип in UnityEditor.TypeCache.GetTypesDerivedFrom<MonoBehaviour>()
            .Where(т => !т.IsAbstract && !т.ContainsGenericParameters && МожетБытьНаОбъекте(т)).OrderBy(т => т.Name))
        {
            string раздел = тип.Namespace == null ? тип.Name : тип.FullName;
            поТипам.AddRange(ВариантыТипа(раздел, null, тип, null, тип));
            поТипам.AddRange(ВариантыТипа(раздел, null, typeof(ДействияКомпонента), null, тип));
        }
        return поТипам;
    }


#endif

    static string Префикс(string имя) => ((Строка)имя).кириллица ? "" : "_/";

    static IEnumerable<Вариант> ВариантыТипа(string раздел, object цель, Type тип, Component владелец, Type типЦели)
    {
        foreach (PropertyInfo свойство in СвойстваТипа(тип))
        {
            if (свойство.GetSetMethod(false) == null || свойство.GetIndexParameters().Length > 0) continue;
            yield return new Вариант { название = $"{Префикс(свойство.Name)}{раздел}/ {свойство.PropertyType.Name} {свойство.Name}", цель = цель, член = свойство, владелец = владелец, типЦели = типЦели };
        }

        foreach (MethodInfo метод in МетодыТипа(тип))
        {
            string аргументы = string.Join(", ", метод.GetParameters().Select(п => $"{п.ParameterType.Name} {п.Name}"));
            yield return new Вариант { название = $"{Префикс(метод.Name)}{раздел}/ {метод.Name} ({аргументы})", цель = цель, член = метод, владелец = владелец, типЦели = типЦели };
        }
    }

    internal static IEnumerable<Вариант> Варианты(GameObject объект)
    {
        foreach (Вариант вариант in ВариантыТипа("Объект", new ДействияОбъекта(объект), typeof(ДействияОбъекта), null, typeof(ДействияОбъекта)))
            yield return вариант;

        // Одинаковые компоненты различаются номером: «Спавнер», «Спавнер 2», «Спавнер 3»
        foreach (var (компонент, раздел) in КомпонентыСНазваниями(объект))
        {
            Type тип = компонент.GetType();

            foreach (Вариант вариант in ВариантыТипа(раздел, компонент, тип, компонент, тип))
                yield return вариант;

            if (компонент is Behaviour || компонент is Renderer || компонент is Collider)
            {
                foreach (Вариант вариант in ВариантыТипа(раздел, new ДействияКомпонента(компонент), typeof(ДействияКомпонента), компонент, тип))
                    yield return вариант;
            }
        }
    }

    static IEnumerable<(Component компонент, string раздел)> КомпонентыСНазваниями(GameObject объект)
    {
        if (объект == null) yield break;
        var количество = new Dictionary<Type, int>();
        foreach (Component компонент in объект.GetComponents<Component>())
        {
            if (компонент == null) continue;
            Type тип = компонент.GetType();
            количество.TryGetValue(тип, out int номер);
            количество[тип] = ++номер;
            yield return (компонент, номер == 1 ? тип.Name : $"{тип.Name} {номер}");
        }
    }

    // Тот же каталог компонентов и подписей, что у событий. Для чтения доступны
    // свойства без сеттера и поля, открытые пользователю.
    internal static IEnumerable<Вариант> ВариантыЧтения(GameObject объект)
    {
        foreach (var (компонент, раздел) in КомпонентыСНазваниями(объект))
        {
            Type тип = компонент.GetType();
            for (Type текущий = тип; текущий != null && текущий != typeof(RunityComponent)
                && текущий != typeof(Компонент) && текущий != typeof(MonoBehaviour)
                && текущий != typeof(Behaviour) && текущий != typeof(Component)
                && текущий != typeof(UnityEngine.Object); текущий = текущий.BaseType)
            {
                const BindingFlags флаги = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
                foreach (PropertyInfo свойство in текущий.GetProperties(флаги))
                    if (свойство.GetGetMethod(false) != null && свойство.GetIndexParameters().Length == 0
                        && !свойство.IsDefined(typeof(ObsoleteAttribute), true) && МожноЧитать(свойство.PropertyType))
                        yield return new Вариант { название = раздел + "/" + свойство.Name, цель = компонент,
                            член = свойство, владелец = компонент, типЦели = тип };
                foreach (FieldInfo поле in текущий.GetFields(флаги))
                    if (!поле.IsStatic && !поле.IsDefined(typeof(HideInInspector), true)
                        && (поле.IsPublic || !СистемнаяСборка(текущий.Assembly)
                        && поле.IsDefined(typeof(SerializeField), true))
                        && (поле.IsPublic || !текущий.GetProperties(флаги).Any(п => п.GetGetMethod(false) != null
                            && string.Equals(п.Name, поле.Name.TrimStart('_'), StringComparison.OrdinalIgnoreCase)))
                        && !поле.IsDefined(typeof(ObsoleteAttribute), true) && МожноЧитать(поле.FieldType))
                        yield return new Вариант { название = раздел + "/" + поле.Name.TrimStart('_'), цель = компонент,
                            член = поле, владелец = компонент, типЦели = тип };
            }
        }
    }

    // Для произвольных пользовательских значений вывод использует ToString().
    // Ссылки на стек, указатели и делегаты читать для отображения нельзя.
    static bool МожноЧитать(Type тип) => тип != typeof(void) && !тип.IsByRef && !тип.IsPointer
        && !тип.ContainsGenericParameters && !typeof(Delegate).IsAssignableFrom(тип);

    // Кэш различает конкретные компоненты и режимы выбора, но не удерживает
    // все созданные за долгую сцену объекты. Периодически освобождаем уничтоженные.
    const int ПределКэша = 512;
    static readonly Dictionary<(GameObject, string, string, string, Component, bool), Вариант> найденные =
        new Dictionary<(GameObject, string, string, string, Component, bool), Вариант>();
    static readonly Dictionary<(GameObject, string, string, string, Component, bool), (float время, string ошибка)> промахи =
        new Dictionary<(GameObject, string, string, string, Component, bool), (float, string)>();
    static readonly Dictionary<(GameObject, string), float> предупреждения = new Dictionary<(GameObject, string), float>();

    static void ОсвободитьКэшПриПереполнении()
    {
        if (найденные.Count < ПределКэша) return;
        foreach (var ключ in найденные.Keys.Where(к => к.Item1 == null ||
            (!object.ReferenceEquals(к.Item5, null) && к.Item5 == null)).ToArray())
            найденные.Remove(ключ);
        // Если все объекты ещё живы, ограничение всё равно сохраняется.
        if (найденные.Count >= ПределКэша) найденные.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ПодготовитьКэш()
    {
        найденные.Clear();
        промахи.Clear();
        предупреждения.Clear();
        поИменам.Clear();
        UnityEngine.SceneManagement.SceneManager.sceneUnloaded -= ПриВыгрузкеСцены;
        UnityEngine.SceneManagement.SceneManager.sceneUnloaded += ПриВыгрузкеСцены;
    }

    static void ПриВыгрузкеСцены(UnityEngine.SceneManagement.Scene сцена)
    {
        найденные.Clear();
        промахи.Clear();
        предупреждения.Clear();
        поИменам.Clear();
    }

    static void Предупредить(GameObject объект, string сообщение)
    {
        var ключ = (объект, сообщение);
        if (предупреждения.TryGetValue(ключ, out float время) && Time.unscaledTime - время < 2) return;
        if (предупреждения.Count > 1000) предупреждения.Clear();
        предупреждения[ключ] = Time.unscaledTime;
        Debug.LogWarning(сообщение, объект);
    }

    public void Вызвать() => Вызвать(null);

    /// <summary>Вызывает действие на указанном объекте, объекте по имени или участнике касания.</summary>
    public void Вызвать(GameObject другой) => Вызвать(другой, 0);

    internal void Вызвать(GameObject другой, int глубина) => Вызвать(другой, глубина, default);

    internal void Вызвать(GameObject другой, int глубина, КонтекстТрассыСобытия трасса)
    {
        if (активныеВызовы >= ПределСинхронныхВызовов)
        {
            string действие = !string.IsNullOrEmpty(компонент) ? компонент : сигнатура;
            Предупредить(объект != null ? объект : другой,
                $"Слишком глубокий синхронный вызов события ({ПределСинхронныхВызовов}). " +
                $"Действие «{действие ?? "не выбрано"}» пропущено. Проверьте цепочку событий на циклические вызовы.");
            return;
        }
        активныеВызовы++;
        try { ВыполнитьСобытие(другой, глубина, трасса); }
        finally { активныеВызовы--; }
    }

    void ВыполнитьСобытие(GameObject другой, int глубина, КонтекстТрассыСобытия трасса)
    {
        if (ТрассаСобытий.Включена)
        {
            if (string.IsNullOrEmpty(трасса.имя)) трасса = new КонтекстТрассыСобытия(объект, "Событие");
            трасса.Записать("Вызов", string.IsNullOrEmpty(компонент) ? сигнатура ?? "" : компонент);
        }
        if (логика == null) { ВызватьДействие(другой, трасса); return; }
        // Защита от циклов, созданных через API или повреждённые данные.
        if (глубина >= 32)
        {
            Предупредить(другой != null ? другой : объект, "Слишком глубокое вложение условий события.");
            трасса.Записать("Пропуск", "Слишком глубокое вложение условий.");
            return;
        }
        bool верно = false;
        string ошибка = null;
        if (логика.условие == null || !логика.условие.ПроверитьСТрассой(другой, трасса, out верно, out ошибка))
        {
            Предупредить(другой != null ? другой : объект, "Не удалось провери…69632 tokens truncated…е запроса.
- Тест — графический тест MouseDown на описании, затем Return, проверка выбранного Type и единственного добавления.

#### CS-002 · P3 · Каталог не включает сторонние компоненты
- Статус — подтверждённое ограничение области поиска. README описывает поиск только компонентов Runity, поэтому это пробел относительно требуемой в аудите полноты стороннего каталога, без заявления о регрессии заявленной функции.
- Версия и коммит — 1.23.0, f9dda28.
- Код — Editor/ComponentSearch.cs:133–160 (Build), 165–169 (IsRunityAssembly); Editor/ComponentSearchWindow.cs:29, 137–138.
- Причина — каталог допускает только две сборки Runity и меню Runity/. Unity и пользовательские сборки фильтруются.
- Воспроизведение — добавить сторонний MonoBehaviour с AddComponentMenu и искать его имя. Результата не будет.
- Последствие — поиск не заменяет штатный Add Component для сторонних компонентов.
- Рекомендация — сохранить текущую границу явно в интерфейсе. Если стратегия потребует стороннего каталога, проектировать отдельный источник метаданных и обработку дубликатов.
- Тест — явная проверка заявленного охвата каталога и исключений.

### Исторические исправления и проверенные сценарии

- 1.22.1, 8bcc53c: выбор режима сустава и точные настройки возвращены. Текущие ветви выбора находятся в Editor/РабочееМестоАниматора.cs:188–197. Тест Stage045WindowChecks проверяет переключение части тела.
- 1.22.2, 7f6e18f: Ctrl+C/V работают с выбранными ключами, копирование полной позы выделено отдельно. Подтверждение замены включает IK-only кадры (Editor/РедакторАнимацийГуманоидов.cs:690–714, 718–729). Stage045WindowChecks проверяет отмену подтверждения и Undo.
- 1.23.1, 9a8ba45 и 1.23.2, 02e4044: обработка стрелок, Enter, сброс выбора при новом запросе и общая модель выбора исправлены в ComponentSearchWindow.cs:10–27, 67–72, 140–165. Stage048ComponentSearch проверяет модель, примеры русских запросов и групповой Undo/Redo. CS-001 относится к оставшемуся пути клика по описанию.
- Stage043PlayModeChanges проверяет обычные поля, ссылки, префаб, две сцены, вложенные поля, частичный массив, Undo/Redo, конфликт исходного поля и исчезнувшие объекты. Stage043PlayModeLifecycle содержит реальные переходы с разными настройками перезагрузки. В AUDIT.md зафиксированы прежние успешные прогоны, текущий анализ их не повторял.
- В актуальном ApplyChanges исходное значение сверяется до записи, ссылки разрешаются заново, изменения группируются по компоненту и Undo. Повторно применённые экземпляры помечаются Applied и исключаются из следующего вызова. Обычный Undo/Redo остаётся в Unity.
- Preview создаёт отдельную иерархию без игровых скриптов, копирует материалы, освобождает граф, копию клипа, HumanPoseHandler, корень и материалы при Dispose. Editor/РедакторПозГуманоидов.cs:59–104, 177–203, 288–296. Окно снимает подписки и закрывает просмотр при выключении, перезагрузке, смене Play Mode и сохранении сцены (Editor/РедакторАнимацийГуманоидов.cs:207–249).
- Поиск строится из TypeCache и атрибутов меню, использует уникальные Type; индекс и выбор сбрасываются при изменении запроса. Для множества объектов используется Undo.AddComponent и проверка DisallowMultipleComponent (ComponentSearchWindow.cs:74–110). Stage048 не проверяет RequireComponent, Prefab Overrides и графический клик.

### Неподтвердившиеся гипотезы и ограничения

- Не установлено, что смена типа SerializeReference может быть перенесена: код явно блокирует её и предлагает ручное восстановление. Совместное использование одной managed reference несколькими полями требует отдельного теста на изменение общей ссылки и изоляцию выбранного поля.
- Не проверены реальные Prefab Variants, одновременное изменение нескольких сцен и повторное применение после Undo в графическом интерфейсе. Stage043 покрывает базовый prefab и две сцены.
- Preview не копирует activeSelf и исходные blendShapeWeights (Editor/РедакторПозГуманоидов.cs:74–104, 161–174). Возможен визуально неверный предпросмотр выключенных частей или морфов. Нужен запуск на модели с такими настройками.
- При исключении внутри конструктора Preview частично созданные объекты/материалы могут остаться без Dispose. Требуется контролируемое воспроизведение ошибки создания preview; статически есть риск, частота не измерена.
- Проверка отключённых/нестандартных Avatar, IK на нулевой длине кости, визуальной точности root motion, частот 24/29,97/60, импортированных клипов и больших сцен требует Unity. Stage045 проверяет движение кисти на одном Humanoid и отмену, но не полный набор.
- ComponentCatalog не имеет собственной процедуры инвалидирования, но доменная перезагрузка при компиляции обычно сбрасывает статическое поле. Установка пакета и изменения справки без перезагрузки требуют проверки. Не установлена воспроизводимая устаревшая запись.
- Предыдущие результаты Stage045DockChecks охватывали программное докирование и максимизацию. Ручная проверка мышью и пользовательские исследования не проводились.


## Инфраструктура и совместимость

### INF-001 · P2 · Чистый проект не изолирует глобальный кеш UPM

Статически подтверждено. Введено при создании единой проверки, точный исходный коммит не установлен. `Tools~/verify.py:49–55, 119–169, 260–265`, `Tools~/unity_validation.py:24–54`. Без offline-lock скрипт очищает Library проекта, но не задаёт отдельный глобальный кеш UPM. Отчёт `project_cache=clean` относится к проекту. Первый запуск на машине с заполненным глобальным кешем может использовать старые пакеты.

Воспроизведение — запустить проверку без offline-lock на машине с заполненным глобальным кешем, сравнить журнал UPM и расположение кеша. Это снижает доказательность чистой установки. Рекомендация — отдельный пустой UPM_CACHE_ROOT с явным контролем перекрывающих переменных и сохранением пути в отчёте. Тест — два запуска с контролируемым заполнением и проверкой журнала. Переменные и их приоритет описаны в [руководстве Unity](https://docs.unity3d.com/cn/6000.0/Manual/upm-config-cache.html).

### INF-002 · P2 · Ошибка Unity может остаться незамеченной

Статически подтверждено чтением кода. `Tools~/unity_validation.py:142–157` ищет только несколько шаблонов ошибок, `Tests~/Stage050EditMode.cs:28–34` считает сценарий успешным при отсутствии исключения. Вызов `Debug.LogError` или исключение, записанное Unity в журнал без выброса в вызывающий код, может сосуществовать с PASS.

Воспроизведение — передать read_log журнал с корректной версией, `NullReferenceException` и маркером завершения. Ожидается FAIL, текущий фильтр допускает такой журнал. Ошибки могут скрыть неполную проверку. Рекомендация — проверять неожиданные Unity Error/Exception/Assert, отдельно разрешать ожидаемые сообщения по сценарию. Тест — синтетические журналы с ошибкой и без неё, а также сценарий с намеренным Debug.LogError.

### INF-003 · P2 · Стандартный запуск не проверяет рабочее место аниматора

Статически подтверждено. `Tools~/verify.py:25–30, 187–193` и `Tests~/Stage050EditMode.cs:18–25` не включают Stage045WindowChecks и Stage045DockChecks. Они существуют отдельно с 1.22.0. Выполнить стандартную команду и сравнить перечень сценариев. Регрессия переключения режимов, копирования и докирования может пройти общий запуск. Подключить подходящие автоматические проверки с отдельным статусом для графических сценариев. Тест — сверка обязательного списка и результатов запуска.

### INF-004 · P3 · Причина зависания после сборки не установлена

Гипотеза, подтверждён только факт зависания из предыдущего отчёта. `Tests~/Stage052Build.cs:58–67` пишет BUILD_PASS до блока finally, восстановления настроек и EditorApplication.Exit. Маркер не локализует остановку. `Tools~/verify.py:237–252` дополнительно требует завершения процесса и успешного игрока. Причина может находиться в восстановлении настроек или завершении редактора. Без дампа и журнала после маркера вывод о причине невозможен. Добавить временные метки вокруг finally и выхода, при повторе снять дамп процесса. Проверить самостоятельное завершение и код возврата.

Длительная компиляция URP/Lit указана в прошлом отчёте. Stage052Build использует CleanBuildCache и полный пакет, что может увеличивать работу по шейдерам. Фактическое число вариантов и вклад отдельных шейдеров в этом аудите не измерены. Масштабная оптимизация сборки не проводилась.

Снимок `build_upm.py` сопоставлен с `runity/upm` (`bf7eb5c`) по 2129 файлам. После нормализации CRLF/LF различий, лишних и отсутствующих файлов нет. Синтетический журнал с NullReferenceException и BUILD_PASS был принят `read_log` без ошибки.

Сопоставление GUID по Git для базы и HEAD показало 1122 исходных GUID, 1147 текущих, ноль удалённых, перемещённых или дублированных. Сравнение изменённых строк public/protected с учётом атрибутов не заменяет семантическую проверку бинарной совместимости. Проверены кандидаты изменений `Счётчик`, `Событие`, `ИсточникЗначения`, окна аниматора и справки. Сигнатуры первых четырёх сохранены, часть видимых различий обусловлена Preserve и изменением тела. У справки старый класс был internal. Полную совместимость всех пользовательских сборок и сериализованных данных этим способом доказать нельзя. Изменения 1.18 массово добавили Preserve, пользовательские типы и пользовательские сборки требуют отдельных тестов stripping.

## Приоритетный план

1. P1 IMG-001 и IMG-002. Высокая сложность. Общий журнал записи, проверка версии перед записью и безопасный откат. Затем тесты аварийного завершения и внешней записи.
2. P1 EVT-001. Средняя сложность. Бюджет синхронных вызовов с восстановлением в finally, тест прямых и косвенных циклов. Не менять семантику независимых событий без проверки совместимости.
3. P1 PM-001. Высокая сложность. Полный снимок сериализованных полей либо явный запрет неполного переноса, затем тесты Undo и вложенных списков.
4. P2 DATA-001, DATA-002, AN-002, AN-003. Средняя или высокая сложность. Использовать общую проверку конфликтов и безопасную транзакцию после решения для изображений.
5. P2 EVT-002, EVT-003, FSM-001, PM-002, PM-003, AN-001, IMG-003, IMG-004. Средняя сложность. Сначала определить поведение при ограничениях, затем проверить граничные случаи. Гипотезы IMG-005 и FSM-002 проверить перед исправлением.
6. P2 INF-001–003. Низкая или средняя сложность. Уточнить изоляцию и результаты проверки до следующего выпуска. Затем P3, графический сценарий CS-001 и проверка ограничений каталога. Для новичков приоритетны явные сообщения о пропущенных изменениях и конфликтах.

## Результаты новых воспроизведений

Целевые Unity-пробы подготовлены в Tests~ и запускаются отдельно от стандартного набора. Первый запуск изолированного проекта остановлен из-за ошибочного адреса локального реестра. Повтор с исправленным локальным ответом UPM превысил лимит 240 секунд. Разрешение пакетов завершилось примерно за 176 секунд, но Unity не достигла вызова AuditRunner.Run до тайм-аута. Целевые проверки событий, Play Mode и аниматора не выполнены, аварийная проба отдельно не запускалась. Статические выводы выше сохраняют этот статус.

После отправки проверены удалённые ссылки main и upm. До заключительного уточнения отчёта main совпадал с локальным пакетом с учётом CRLF/LF, upm оставался на bf7eb5c.
