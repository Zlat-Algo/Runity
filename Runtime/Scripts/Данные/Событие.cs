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
        // Изменения списка во время вызова вступают в силу при следующем вызове.
        if (события.Count == 1)
        {
            события[0].Вызвать(другой, глубина, трасса.Действие(1));
            return;
        }
        Событие[] снимок = события.ToArray();
        for (int i = 0; i < снимок.Length; i++)
            снимок[i].Вызвать(другой, глубина, трасса.Действие(i + 1));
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
    /// <summary>Операция для числового назначения. По умолчанию сохраняется присваивание.</summary>
    public ЧисловаяОперацияСобытия числоваяОперация;
    /// <summary>Числовая константа для типов без старого слота int или float.</summary>
    public string числоваяКонстанта;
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

    // Роли используются только при выборе и отображении. Подписи и разрешение
    // сохранённых привязок не зависят от роли и остаются прежними.
    internal enum РольКаталога { Действие, Настройка, Состояние, Событие, Технический }

    static readonly Dictionary<MemberInfo, РольКаталога> ролиКаталога = new();

    internal static РольКаталога РольЧленаКаталога(MemberInfo член)
    {
        if (член == null) return РольКаталога.Технический;
        if (ролиКаталога.TryGetValue(член, out var роль)) return роль;
        роль = ОпределитьРоль(член);
        if (ролиКаталога.Count < 32768) ролиКаталога[член] = роль;
        return роль;
    }

    static РольКаталога ОпределитьРоль(MemberInfo член)
    {
        if (член.IsDefined(typeof(ObsoleteAttribute), true) || член.IsDefined(typeof(СкрытьAttribute), true)
            || член.IsDefined(typeof(HideInInspector), true)) return РольКаталога.Технический;

        // Прямой API Unity остаётся доступен в расширенном разделе.
        // Для Runity и пользовательских компонентов сохраняем обычные правила.
        Type объявляющий = член.DeclaringType;
        if (объявляющий == typeof(ComponentKiller)) return РольКаталога.Технический;
        if (объявляющий != null && объявляющий.Namespace != null
            && объявляющий.Namespace.StartsWith("UnityEngine", StringComparison.Ordinal)
            && СистемнаяСборка(объявляющий.Assembly)) return РольКаталога.Технический;

        // Ссылки на оболочки Unity и методы жизненного цикла не являются игровыми действиями.
        string имя = член.Name.TrimStart('_');
        if (имя == "оригинал" || имя == "оригинальныйКомпонент" || имя == "оригиналФильтр"
            || имя == "оригиналОтрисовщик" || имя == "gameObject" || имя == "transform"
            || имя == "hideFlags" || имя == "name" || имя == "tag") return РольКаталога.Технический;

        if (член is PropertyInfo свойство)
        {
            if (свойство.IsDefined(typeof(ТекущееСостояниеAttribute), true)) return РольКаталога.Состояние;
            if (typeof(Delegate).IsAssignableFrom(свойство.PropertyType)) return РольКаталога.Технический;
            if (свойство.GetGetMethod(false) == null || свойство.GetIndexParameters().Length != 0)
                return РольКаталога.Технический;
            if (свойство.PropertyType == typeof(События) || свойство.PropertyType == typeof(Событие) || typeof(UnityEngine.Events.UnityEventBase).IsAssignableFrom(свойство.PropertyType))
                return РольКаталога.Событие;
            if (свойство.IsDefined(typeof(ТолькоДляЧтенияAttribute), true) || свойство.GetSetMethod(false) == null)
                return РольКаталога.Состояние;
            return РольКаталога.Настройка;
        }
        if (член is FieldInfo поле)
        {
            if (typeof(Delegate).IsAssignableFrom(поле.FieldType)) return РольКаталога.Технический;
            if (!поле.IsPublic || поле.IsLiteral || поле.IsInitOnly) return РольКаталога.Состояние;
            if (поле.FieldType == typeof(События) || поле.FieldType == typeof(Событие) || typeof(UnityEngine.Events.UnityEventBase).IsAssignableFrom(поле.FieldType)) return РольКаталога.Событие;
            if (поле.IsDefined(typeof(ТолькоДляЧтенияAttribute), true)) return РольКаталога.Состояние;
            return РольКаталога.Настройка;
        }
        if (член is MethodInfo метод)
        {
            if (!метод.IsPublic || метод.IsSpecialName || метод.IsGenericMethod) return РольКаталога.Технический;
            if (метод.IsDefined(typeof(КнопкаAttribute), true)) return РольКаталога.Действие;
            // Возвращающие методы не являются читаемыми свойствами. Запросы и
            // инфраструктурные вызовы остаются доступны в расширенном каталоге.
            if (метод.ReturnType != typeof(void) && (имя.StartsWith("Get", StringComparison.Ordinal)
                || имя.StartsWith("Найти", StringComparison.Ordinal) || имя.StartsWith("Получить", StringComparison.Ordinal)))
                return РольКаталога.Технический;
            switch (имя)
            {
                case "Awake": case "Start": case "Update": case "FixedUpdate": case "LateUpdate":
                case "OnEnable": case "OnDisable": case "OnDestroy": case "OnValidate": case "Reset":
                case "OnGUI": case "OnDrawGizmos": case "OnDrawGizmosSelected":
                case "OnPointerClick": case "OnPointerDown": case "OnPointerUp":
                case "OnBeginDrag": case "OnDrag": case "OnEndDrag": case "OnReanticipate":
                case "СуммарнаяСкоростьВоздуха":
                case "ToString": case "GetHashCode": case "Equals":
                case "SendMessage": case "SendMessageUpwards": case "BroadcastMessage":
                case "Invoke": case "InvokeRepeating": case "CancelInvoke":
                case "StartCoroutine": case "StopCoroutine": case "StopAllCoroutines":
                    return РольКаталога.Технический;
            }
            return РольКаталога.Действие;
        }
        return РольКаталога.Технический;
    }

    internal static string НазваниеРоли(РольКаталога роль) => роль switch
    {
        РольКаталога.Действие => "Действия",
        РольКаталога.Настройка => "Настройки",
        РольКаталога.Состояние => "Текущее состояние",
        РольКаталога.Событие => "События",
        _ => "Технический API"
    };

    internal static bool ВидноКакИсточник(MemberInfo член)
    {
        var роль = РольЧленаКаталога(член);
        return (роль == РольКаталога.Настройка || роль == РольКаталога.Состояние)
            && (член is PropertyInfo п && п.GetGetMethod(false) != null && п.GetIndexParameters().Length == 0
                || член is FieldInfo ф && ф.IsPublic);
    }

    // Что можно выбрать в событии: действия и изменяемые значения. Старые
    // привязки разрешаются по полному каталогу независимо от этой видимости.
    internal struct Вариант
    {
        public string название;
        public object цель;
        public MemberInfo член;
        public Component владелец;
        public Type типЦели;
    }

    internal static bool МожноВыбратьРасширенно(Вариант вариант)
    {
        if (вариант.член == null || вариант.член.IsDefined(typeof(ObsoleteAttribute), true)) return false;
        if (вариант.член is PropertyInfo свойство)
            return свойство.GetSetMethod(false) != null && свойство.GetIndexParameters().Length == 0
                && (ПоддерживаетсяВСобытии(свойство.PropertyType) || ЧисловыеОперацииСобытия.Поддерживается(свойство.PropertyType));
        if (вариант.член is FieldInfo поле)
            return поле.IsPublic && !поле.IsInitOnly && !поле.IsLiteral
                && (ПоддерживаетсяВСобытии(поле.FieldType) || ЧисловыеОперацииСобытия.Поддерживается(поле.FieldType));
        if (вариант.член is not MethodInfo метод || !метод.IsPublic) return false;
        // Эти функции возвращают результат, который вызов события не использует.
        // Для ветвления в событии предусмотрен редактор условий.
        if (метод.DeclaringType == typeof(Компонент) &&
            (метод.Name == nameof(Компонент.И) || метод.Name == nameof(Компонент.Или) || метод.Name == nameof(Компонент.Не))) return false;
        ParameterInfo[] параметры = метод.GetParameters();
        return !метод.IsSpecialName && !метод.IsGenericMethod && параметры.Length <= 5
            && параметры.All(п => ПоддерживаетсяВСобытии(п.ParameterType));
    }

    internal static bool ВидноВСписке(Вариант вариант)
    {
        if (!МожноВыбратьРасширенно(вариант)) return false;
        // Коллекции передаются по ссылке из другого компонента. Обычная
        // настройка списка остаётся в Inspector; здесь доступна явная привязка.
        Type тип = вариант.член is PropertyInfo п ? п.PropertyType
            : вариант.член is FieldInfo ф ? ф.FieldType : null;
        if (КоллекцияИзИсточника(тип)) return false;
        var роль = РольЧленаКаталога(вариант.член);
        return роль == РольКаталога.Действие || роль == РольКаталога.Настройка;
    }

    // Для этих типов существующая привязка может передать значение из источника.
    // Литералы не хранятся в старых слотах события.
    static bool КоллекцияИзИсточника(Type тип) => тип != null && !тип.ContainsGenericParameters
        && (тип.IsArray && тип.GetArrayRank() == 1
            || тип.IsGenericType && тип.GetGenericTypeDefinition() == typeof(List<>))
        && !typeof(Delegate).IsAssignableFrom(тип.IsArray ? тип.GetElementType() : тип.GetGenericArguments()[0]);

    internal static bool ТолькоИзИсточника(Type тип) => тип == typeof(Теги) || тип == typeof(AnimationCurve)
        || тип == typeof(Gradient) || тип == typeof(Rect) || тип == typeof(Quaternion)
        || КоллекцияИзИсточника(тип);

    static bool ПоддерживаетсяВСобытии(Type тип) =>
        ПолеДляТипа(тип) != ТипПоля.Нет || ТолькоИзИсточника(тип);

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

        foreach (Type объявляющий in ТипыКомпонента(тип))
            foreach (FieldInfo поле in объявляющий.GetFields(ФлагиЧленов))
                if (поле.IsPublic && !поле.IsInitOnly && !поле.IsLiteral)
                    yield return new Вариант { название = $"{Префикс(поле.Name)}{раздел}/ {поле.FieldType.Name} {поле.Name}", цель = цель, член = поле, владелец = владелец, типЦели = типЦели };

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
    static readonly Dictionary<Type, MemberInfo[]> читаемыеЧлены = new();

    // Общий каталог метаданных для конкретных объектов и будущих участников.
    // Значения свойств при построении каталога не читаются.
    internal static IEnumerable<MemberInfo> ЧитаемыеЧлены(Type тип)
    {
        if (тип == null || !typeof(Component).IsAssignableFrom(тип)) yield break;
        if (!читаемыеЧлены.TryGetValue(тип, out var результат))
        {
            var список = new List<MemberInfo>();
            for (Type текущий = тип; текущий != null && текущий != typeof(RunityComponent)
                && текущий != typeof(Компонент) && текущий != typeof(MonoBehaviour)
                && текущий != typeof(Behaviour) && текущий != typeof(Component)
                && текущий != typeof(UnityEngine.Object); текущий = текущий.BaseType)
            {
                const BindingFlags флаги = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
                var свойства = текущий.GetProperties(флаги);
                foreach (PropertyInfo свойство in свойства)
                    if (свойство.GetGetMethod(false) != null && свойство.GetIndexParameters().Length == 0
                        && !свойство.IsDefined(typeof(ObsoleteAttribute), true) && МожноЧитать(свойство.PropertyType))
                        список.Add(свойство);
                foreach (FieldInfo поле in текущий.GetFields(флаги))
                    if (!поле.IsStatic && !поле.IsDefined(typeof(HideInInspector), true)
                        && (поле.IsPublic || !СистемнаяСборка(текущий.Assembly)
                        && поле.IsDefined(typeof(SerializeField), true))
                        && (поле.IsPublic || !свойства.Any(п => п.GetGetMethod(false) != null
                            && string.Equals(п.Name, поле.Name.TrimStart('_'), StringComparison.OrdinalIgnoreCase)))
                        && !поле.IsDefined(typeof(ObsoleteAttribute), true) && МожноЧитать(поле.FieldType))
                        список.Add(поле);
            }
            результат = список.ToArray();
            if (читаемыеЧлены.Count < 512) читаемыеЧлены[тип] = результат;
        }
        foreach (MemberInfo член in результат) yield return член;
    }

    internal static IEnumerable<Вариант> ВариантыЧтения(GameObject объект)
    {
        foreach (var (компонент, раздел) in КомпонентыСНазваниями(объект))
            foreach (MemberInfo член in ЧитаемыеЧлены(компонент.GetType()))
                yield return new Вариант { название = раздел + "/" + член.Name.TrimStart('_'),
                    цель = компонент, член = член, владелец = компонент, типЦели = компонент.GetType() };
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
    static readonly Dictionary<(UnityEngine.Object, string), string> ошибкиУсловий = new();

    static void СообщитьОбОшибкеУсловия(КонтекстТрассыСобытия трасса, GameObject запасной, string ошибка)
    {
        if (ошибка == null && ошибкиУсловий.Count == 0) return;
        UnityEngine.Object владелец = трасса.владелец != null ? трасса.владелец : запасной;
        var ключ = (владелец, трасса.ПолноеИмя ?? "Событие");
        if (ошибка == null) { ошибкиУсловий.Remove(ключ); return; }
        if (ошибкиУсловий.TryGetValue(ключ, out string прежняя) && прежняя == ошибка) return;
        if (ошибкиУсловий.Count >= 1000) ошибкиУсловий.Clear();
        ошибкиУсловий[ключ] = ошибка;
        Component компонентВладельца = владелец as Component;
        Transform часть = компонентВладельца != null ? компонентВладельца.transform : (владелец as GameObject)?.transform;
        string путь = "";
        while (часть != null)
        {
            путь = часть.name + (путь.Length == 0 ? "" : " → " + путь);
            часть = часть.parent;
        }
        if (компонентВладельца != null) путь += " → " + компонентВладельца.GetType().Name;
        if (!string.IsNullOrEmpty(трасса.ПолноеИмя)) путь += (путь.Length == 0 ? "" : " → ") + трасса.ПолноеИмя.Replace("/", " → ");
        Debug.LogWarning((путь.Length == 0 ? "" : путь + " → ") + "Не удалось проверить условие события: " + ошибка, владелец);
    }

    static void ОсвободитьЧастьКэша<TKey, TValue>(Dictionary<TKey, TValue> кэш)
    {
        // Пакетное вытеснение оставляет остальные живые привязки доступными.
        var ключи = кэш.Keys.Take(Math.Max(1, ПределКэша / 8)).ToArray();
        foreach (TKey ключ in ключи) кэш.Remove(ключ);
    }

    static void ОсвободитьКэшПриПереполнении()
    {
        if (найденные.Count < ПределКэша) return;
        foreach (var ключ in найденные.Keys.Where(к => к.Item1 == null ||
            (!object.ReferenceEquals(к.Item5, null) && к.Item5 == null)).ToArray())
            найденные.Remove(ключ);
        if (найденные.Count >= ПределКэша) ОсвободитьЧастьКэша(найденные);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ПодготовитьКэш()
    {
        найденные.Clear();
        промахи.Clear();
        предупреждения.Clear();
        ошибкиУсловий.Clear();
        поИменам.Clear();
        UnityEngine.SceneManagement.SceneManager.sceneUnloaded -= ПриВыгрузкеСцены;
        UnityEngine.SceneManagement.SceneManager.sceneUnloaded += ПриВыгрузкеСцены;
    }

    static void ПриВыгрузкеСцены(UnityEngine.SceneManagement.Scene сцена)
    {
        найденные.Clear();
        промахи.Clear();
        предупреждения.Clear();
        ошибкиУсловий.Clear();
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
            if (string.IsNullOrEmpty(трасса.ПолноеИмя)) трасса = new КонтекстТрассыСобытия(объект, "Событие");
            трасса.Записать("Вызов", string.IsNullOrEmpty(компонент) ? сигнатура ?? "" : компонент);
        }
        if (логика == null)
        {
            if (ошибкиУсловий.Count != 0) СообщитьОбОшибкеУсловия(трасса, объект != null ? объект : другой, null);
            ВызватьДействие(другой, трасса);
            return;
        }
        // Пустая строка списка иногда содержит созданную Unity заготовку логики.
        // Она не выполняет действий. Любая выбранная или повреждённая привязка
        // остаётся предметом обычной проверки.
        if (!логика.ветвление && string.IsNullOrEmpty(компонент) && string.IsNullOrEmpty(сигнатура)
            && логика.условие != null && логика.условие.ИсходноеСостояние)
        {
            СообщитьОбОшибкеУсловия(трасса, объект, null);
            return;
        }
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
            СообщитьОбОшибкеУсловия(трасса, объект != null ? объект : другой,
                логика.условие == null ? "Условие отсутствует." : ошибка);
            трасса.Записать("Пропуск", логика.условие == null ? "Условие отсутствует." : ошибка);
            return;
        }
        СообщитьОбОшибкеУсловия(трасса, объект != null ? объект : другой, null);
        if (ТрассаСобытий.Включена) трасса.Записать("Ветвь", верно
            ? (логика.ветвление ? "Условие выполнено, выбрана ветвь «Далее»." : "Условие выполнено.")
            : логика.ветвление ? "Выбрана ветвь «Иначе»." : "Условие ложно, действие пропущено.");
        if (верно)
        {
            ВызватьДействие(другой, трасса);
            if (логика.ветвление) логика.далее.Вызвать(другой, глубина + 1, трасса.Вложенный("Далее"));
        }
        else if (логика.ветвление) логика.иначе.Вызвать(другой, глубина + 1, трасса.Вложенный("Иначе"));
    }

    void ВызватьДействие(GameObject другой, КонтекстТрассыСобытия трасса)
    {
        if (string.IsNullOrEmpty(компонент) && string.IsNullOrEmpty(сигнатура))
        { трасса.Записать("Пропуск", "Действие не выбрано."); return; }
        if (поИмени && !сДругим)
        {
            GameObject найденный = НайтиПоИмени(имяОбъекта);
            if (найденный != null) ВызватьНа(найденный, true, другой, трасса);
            else
            {
                Предупредить(null, $"Событие ищет объект «{имяОбъекта}», а его нет на сцене (или он выключен)");
                трасса.Записать("Пропуск", "Объект по имени не найден.");
            }
            return;
        }
        if (!сДругим)
        {
            ВызватьНа(объект, false, другой, трасса);
            return;
        }
        if (другой == null) { трасса.Записать("Пропуск", "Участник события не передан."); return; }
        for (Transform часть = другой.transform; часть != null; часть = часть.parent)
        {
            if (НайтиНа(часть.gameObject, true, out Вариант действие, out string ошибка))
            {
                Выполнить(действие.цель, действие.член, часть.gameObject, другой, трасса);
                return;
            }
            if (ошибка != null)
            {
                Предупредить(часть.gameObject, ошибка);
                трасса.Записать("Пропуск", ошибка);
                return;
            }
        }
        трасса.Записать("Пропуск", "У участника события не найдено выбранное действие.");
    }

    static readonly Dictionary<string, GameObject> поИменам = new Dictionary<string, GameObject>();

    static GameObject НайтиПоИмени(string имя)
    {
        if (string.IsNullOrEmpty(имя)) return null;
        if (поИменам.TryGetValue(имя, out GameObject найденный) && найденный != null && найденный.name == имя && найденный.activeInHierarchy) return найденный;
        найденный = GameObject.Find(имя);
        if (поИменам.Count >= ПределКэша) ОсвободитьЧастьКэша(поИменам);
        поИменам[имя] = найденный;
        return найденный;
    }

    bool НайтиНа(GameObject где, bool динамическая, out Вариант действие, out string ошибка)
    {
        действие = default;
        ошибка = null;
        if (где == null) return false;
        var ключ = (где, компонент, сигнатура, типЦели, компонентЦели, динамическая);
        if (найденные.TryGetValue(ключ, out Вариант сохранённое))
        {
            if (сохранённое.владелец != null || сохранённое.типЦели == typeof(ДействияОбъекта))
            {
                string типВыбора = типЦели;
                if ((динамическая || string.IsNullOrEmpty(сигнатура)) && сохранённое.владелец != null
                    && (динамическая && !string.IsNullOrEmpty(сигнатура)
                        ? где.GetComponents<Component>().Count(к => к != null && СовместимыйТип(к.GetType(), типВыбора))
                        : где.GetComponents(сохранённое.типЦели).Count(к => к != null && к.GetType() == сохранённое.типЦели)) != 1)
                {
                    ошибка = "Привязка неоднозначна: на объекте несколько компонентов одного типа.";
                    return false;
                }
                действие = сохранённое;
                return true;
            }
            // Удалённый компонент нельзя заменять соседним компонентом того же типа.
            ошибка = "Компонент выбранного действия удалён. Выберите действие заново.";
            return false;
        }
        if (сДругим && !динамическая && промахи.TryGetValue(ключ, out var промах) && Time.unscaledTime - промах.время < 1)
        {
            ошибка = промах.ошибка;
            return false;
        }
        if (!ПопробоватьНайти(где, динамическая, out действие, out ошибка))
        {
            if (сДругим && !динамическая)
            {
                if (промахи.Count > 1000) промахи.Clear();
                промахи[ключ] = (Time.unscaledTime, ошибка);
            }
            return false;
        }
        промахи.Remove(ключ);
        ОсвободитьКэшПриПереполнении();
        найденные[ключ] = действие;
        return true;
    }

    void ВызватьНа(GameObject объект, bool динамическая, GameObject другой, КонтекстТрассыСобытия трасса)
    {
        if (объект == null) { трасса.Записать("Пропуск", "Объект действия не назначен."); return; }
        if (НайтиНа(объект, динамическая, out Вариант действие, out string ошибка))
            Выполнить(действие.цель, действие.член, объект, другой, трасса);
        else
        {
            string сообщение = ошибка ?? $"Не удалось найти выбранное действие: {компонент}";
            Предупредить(объект, сообщение);
            трасса.Записать("Пропуск", сообщение);
        }
    }

    void Выполнить(object цель, MemberInfo член, GameObject объект, GameObject другой, КонтекстТрассыСобытия трасса)
    {
        {
            try
            {
                Type числовойТип = ЧисловыеОперацииСобытия.ТипЧлена(член);
                bool числовой = ЧисловыеОперацииСобытия.Поддерживается(числовойТип);
                bool старыйСлот = числовойТип == typeof(int) || числовойТип == typeof(float)
                    || числовойТип == typeof(Число) || числовойТип == typeof(Дробное);
                if (числовой && (числоваяОперация != 0 || !старыйСлот))
                {
                    if (член is PropertyInfo п && числоваяОперация != 0 && п.GetGetMethod(false) == null)
                        throw new InvalidOperationException("Для операции нужно доступное для чтения свойство.");
                    var свойствоЧисла = член as PropertyInfo;
                    var полеЧисла = член as FieldInfo;
                    object владелец = свойствоЧисла != null
                        ? (свойствоЧисла.SetMethod.IsStatic ? null : цель)
                        : (полеЧисла.IsStatic ? null : цель);
                    object текущее = числоваяОперация == 0 ? null : свойствоЧисла != null
                        ? свойствоЧисла.GetValue(владелец) : полеЧисла.GetValue(владелец);
                    object аргумент;
                    var привязка = аргументыИзИсточников != null && аргументыИзИсточников.Count > 0
                        ? аргументыИзИсточников[0] : null;
                    if (привязка != null && привязка.режим != РежимАргументаСобытия.ВведённоеЗначение)
                    {
                        if (привязка.режим != РежимАргументаСобытия.ИзКомпонента || привязка.источник == null
                            || привязка.источник.Прочитать(другой, out аргумент) != СостояниеИсточника.Доступен)
                            throw new InvalidOperationException("Числовой источник недоступен.");
                    }
                    else аргумент = старыйСлот ? ЗначениеДляТипа(числовойТип, 0)
                        : ЧисловыеОперацииСобытия.ИзСтроки(числоваяКонстанта, числовойТип);
                    object результат = ЧисловыеОперацииСобытия.Рассчитать(числовойТип, текущее, аргумент, числоваяОперация);
                    if (свойствоЧисла != null) свойствоЧисла.SetValue(владелец, результат);
                    else полеЧисла.SetValue(владелец, результат);
                }
                else if (член is PropertyInfo свойство)
                {
                    свойство.SetValue(свойство.SetMethod.IsStatic ? null : цель, ЗначениеАргумента(свойство.PropertyType, 0, другой));
                }
                else if (член is FieldInfo поле)
                {
                    поле.SetValue(поле.IsStatic ? null : цель, ЗначениеАргумента(поле.FieldType, 0, другой));
                }
                else if (член is MethodInfo method)
                {
                    ParameterInfo[] parameters = method.GetParameters();
                    object[] values = new object[parameters.Length];
                    for (int i = 0; i < parameters.Length; i++)
                        values[i] = ЗначениеАргумента(parameters[i].ParameterType, i, другой);

                    method.Invoke(method.IsStatic ? null : цель, values);
                }
                трасса.Записать("Выполнено", член.Name);
            }
            catch (TargetInvocationException e)
            {
                Debug.LogException(e.InnerException ?? e, объект);
                трасса.Записать("Ошибка действия", (e.InnerException ?? e).Message);
            }
            catch (Exception e)
            {
                Debug.LogException(e, объект);
                трасса.Записать("Ошибка действия", e.Message);
            }
        }
    }

    // Отражение не применяет неявные преобразования, поэтому int в параметр Число нужно превратить самим
    private static object ПреобразоватьВТипRunity(object value, Type type)
    {
        if (type == typeof(Строка)) return (Строка)(string)value;
        if (type == typeof(Число)) return (Число)(int)value;
        if (type == typeof(Флажок)) return (Флажок)(bool)value;
        if (type == typeof(Дробное)) return (Дробное)(float)value;
        if (type == typeof(Цвет)) return (Цвет)(Color)value;
        if (type == typeof(Направление2D)) return (Направление2D)(Vector2)value;
        if (type == typeof(Направление3D)) return (Направление3D)(Vector3)value;
        if (type == typeof(Спрайт)) return (Спрайт)(Sprite)value;
        if (type == typeof(Объект)) return (Объект)(GameObject)value;
        if (type == typeof(Трансформация)) return (Трансформация)(Transform)value;
        return value;
    }



}

#if UNITY_EDITOR
[CustomPropertyDrawer(typeof(События))]
internal class СобытияDrawer : PropertyDrawer
{
    static string ИмяСписка(SerializedProperty property, GUIContent label)
    {
        string имя = string.IsNullOrEmpty(label.text) ? "События" : label.text;
        int число = property.FindPropertyRelative("события").arraySize;
        return число == 0 && EditorGUIUtility.currentViewWidth >= 360 ? имя + " · нет действий" : имя + " (" + число + ")";
    }

    static float ВысотаЗаголовка(SerializedProperty property, GUIContent label) => EditorGUIUtility.singleLineHeight + 4;

    static void Добавить(SerializedProperty items)
    {
        int индекс = items.arraySize++;
        SerializedProperty новый = items.GetArrayElementAtIndex(индекс);
        СобытиеDrawer.ОчиститьДействие(новый);
        новый.FindPropertyRelative("логика").managedReferenceValue = null;
        новый.FindPropertyRelative("объект").objectReferenceValue = null;
        новый.FindPropertyRelative("сДругим").boolValue = false;
        новый.FindPropertyRelative("поИмени").boolValue = false;
        новый.FindPropertyRelative("имяОбъекта").stringValue = "";
        ПодписиЛогикиСобытия.Раскрыть(новый, true);
    }

    static void Заголовок(Rect rect, SerializedProperty property, GUIContent label, bool раскрыто)
    {
        // Стрелка и подпись используют одну систему координат, в том числе
        // внутри вложенного инспектора. Узкая область стрелки не получает второй отступ.
        rect = EditorGUI.IndentedRect(rect);
        int отступ = EditorGUI.indentLevel;
        try { EditorGUI.indentLevel = 0; ЗаголовокБезОтступа(rect, property, label, раскрыто); }
        finally { EditorGUI.indentLevel = отступ; }
    }

    static void ЗаголовокБезОтступа(Rect rect, SerializedProperty property, GUIContent label, bool раскрыто)
    {
        SerializedProperty items = property.FindPropertyRelative("события");
        string имя = ИмяСписка(property, label);
        Rect кнопка = new(rect.xMax - 23, rect.y, 23, EditorGUIUtility.singleLineHeight);
        rect.width -= 26;
        if (items.arraySize == 0) EditorGUI.LabelField(rect, new GUIContent(имя, "Нет действий. Нажмите +, чтобы добавить действие."), EditorStyles.label);
        else
        {
            Rect стрелка = new(rect.x, rect.y, 18, EditorGUIUtility.singleLineHeight);
            bool новое = EditorGUI.Foldout(стрелка, раскрыто, GUIContent.none, true);
            Rect текст = new(rect.x + 18, rect.y, rect.width - 18, rect.height);
            EditorGUI.LabelField(текст, new GUIContent(имя, label.tooltip), EditorStyles.label);
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && текст.Contains(Event.current.mousePosition))
            { новое = !раскрыто; Event.current.Use(); }
            if (новое != раскрыто) ПодписиЛогикиСобытия.Раскрыть(property, новое);
        }
        if (GUI.Button(кнопка, new GUIContent("+", "Добавить действие"), EditorStyles.miniButton))
        {
            Добавить(items);
            ПодписиЛогикиСобытия.Раскрыть(property, true);
        }
    }

    static void Удалить(SerializedProperty items, int индекс)
    {
        var цель = items.serializedObject.targetObject;
        string путь = items.propertyPath;
        uint снимок = items.GetArrayElementAtIndex(индекс).contentHash;
        EditorApplication.delayCall += () =>
        {
            if (цель == null) return;
            using var данные = new SerializedObject(цель);
            var список = данные.FindProperty(путь);
            if (список == null || индекс >= список.arraySize
                || список.GetArrayElementAtIndex(индекс).contentHash != снимок) return;
            список.DeleteArrayElementAtIndex(индекс);
            данные.ApplyModifiedProperties();
        };
    }


    static readonly СобытиеDrawer действиеDrawer = new();
    static float ШиринаЭлемента(float width) => Mathf.Max(40, width - 48);
    static float ВысотаСтроки(float высотаПоля) => высотаПоля + 4;
    static Rect ОбластьПоля(Rect строка, float высотаПоля) =>
        new Rect(строка.x + 22, строка.y + 1, ШиринаЭлемента(строка.width), высотаПоля);
    static float ВысотаЭлемента(SerializedProperty элемент, float width)
    {
        using var размер = new ПодписиЛогикиСобытия.ШиринаПоля(ШиринаЭлемента(width));
        return действиеDrawer.GetPropertyHeight(элемент, GUIContent.none);
    }

    // Позиции вычисляются из текущих свойств при каждом проходе. ReorderableList
    // хранит высоты по индексам и не знает о раскрытии вложенных источников.
    static int перетаскиваемый = -1;
    static int назначение = -1;
    static int захват;
    static UnityEngine.Object владелецЗахвата;
    static string путьЗахвата;
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        if (property.serializedObject.isEditingMultipleObjects)
        {
            EditorGUI.HelpBox(position, "События редактируются по одному объекту. Выберите один объект.", MessageType.Info);
            return;
        }
        float actualWidth = EditorGUI.IndentedRect(position).width;
        ПодписиЛогикиСобытия.ЗапомнитьШирину(property, actualWidth);
        float ширинаРаскладки = ПодписиЛогикиСобытия.ДоступнаяШирина(property);
        if (Event.current.type != EventType.Layout && Event.current.type != EventType.Used && actualWidth > 40)
        {
            // Width changes can arrive between Layout and Repaint. Preserve the
            // parent measurement for this pass and request the next layout.
            float required = GetPropertyHeight(property, label);
            if (Mathf.Abs(required - position.height) > .5f)
            {
                if (EventGeometryAudit.Deferred != null && Event.current.type == EventType.Repaint)
                    EventGeometryAudit.Deferred.Invoke(property.propertyPath);
                ПодписиЛогикиСобытия.ОбновитьРаскладку();
            }
        }
        int indent = EditorGUI.indentLevel;
        position = EditorGUI.IndentedRect(position);
        try
        {
            EditorGUI.indentLevel = 0;
            var items = property.FindPropertyRelative("события");
            bool open = ПодписиЛогикиСобытия.Раскрыто(property, true);
            float y = position.y;
            ЗаголовокБезОтступа(new Rect(position.x, y, position.width, ВысотаЗаголовка(property, label)), property, label, open);
            y += ВысотаЗаголовка(property, label);
            if (!open || items.arraySize == 0) return;
            int id = GUIUtility.GetControlID(FocusType.Passive);
            var evt = Event.current;
            bool нашЗахват = захват == id && владелецЗахвата == property.serializedObject.targetObject && путьЗахвата == property.propertyPath;
            if (нашЗахват && (evt.type == EventType.KeyDown && evt.keyCode == KeyCode.Escape || GUIUtility.hotControl != id))
            {
                if (GUIUtility.hotControl == id) GUIUtility.hotControl = 0;
                захват = 0; перетаскиваемый = назначение = -1; нашЗахват = false;
                владелецЗахвата = null; путьЗахвата = null;
                if (evt.type == EventType.KeyDown) evt.Use();
            }
            int destination = -1;
            Rect previous = default;
            for (int i = 0; i < items.arraySize; i++)
            {
                var element = items.GetArrayElementAtIndex(i);
                float h = ВысотаЭлемента(element, ширинаРаскладки);
                // A stale allocation must not draw over the next property.
                if (y + ВысотаСтроки(h) > position.yMax + 0.5f)
                {
                    ПодписиЛогикиСобытия.ОбновитьРаскладку();
                    break;
                }
                Rect row = new(position.x, y, position.width, h + 2);
                Rect handle = new(row.x, row.y, 20, EditorGUIUtility.singleLineHeight);
                Rect field = ОбластьПоля(row, h);
                if (i > 0 && EventGeometryAudit.Neighbors != null)
                    EventGeometryAudit.Adjacent(property.propertyPath, previous, field);
                previous = field;
                Rect remove = new(row.xMax - 23, row.y + 1, 23, EditorGUIUtility.singleLineHeight);
                GUI.Label(handle, "≡", EditorStyles.miniLabel);
                if (evt.type == EventType.MouseDown && evt.button == 0 && handle.Contains(evt.mousePosition))
                {
                    GUIUtility.hotControl = id; захват = id; перетаскиваемый = i; назначение = i;
                    владелецЗахвата = property.serializedObject.targetObject; путьЗахвата = property.propertyPath;
                    нашЗахват = true; evt.Use();
                }
                if (нашЗахват && evt.type == EventType.MouseDrag && row.Contains(evt.mousePosition))
                { назначение = i; evt.Use(); }
                if (row.Contains(evt.mousePosition)) destination = i;
                if (GUI.Button(remove, new GUIContent("×", "Удалить действие"), EditorStyles.miniButton)) { Удалить(items, i); ПодписиЛогикиСобытия.ОбновитьРаскладку(); GUIUtility.ExitGUI(); }
                using (new ПодписиЛогикиСобытия.ШиринаПоля(ШиринаЭлемента(ширинаРаскладки)))
                    действиеDrawer.OnGUI(field, element, GUIContent.none);
                if (нашЗахват && назначение == i && evt.type == EventType.Repaint)
                    EditorGUI.DrawRect(new Rect(row.x, row.y, row.width, 1), EditorGUIUtility.isProSkin ? Color.cyan : Color.blue);
                y += ВысотаСтроки(h);
            }
            if (EventGeometryAudit.Sample != null) EventGeometryAudit.Record(property.propertyPath, position, y);
            if (нашЗахват && evt.type == EventType.MouseUp && evt.button == 0)
            {
                if (destination >= 0 && перетаскиваемый < items.arraySize && destination != перетаскиваемый)
                    items.MoveArrayElement(перетаскиваемый, destination);
                GUIUtility.hotControl = 0; захват = 0; перетаскиваемый = назначение = -1;
                владелецЗахвата = null; путьЗахвата = null; evt.Use();
            }
        }
        finally { EditorGUI.indentLevel = indent; }
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        if (property.serializedObject.isEditingMultipleObjects) return EditorGUIUtility.singleLineHeight * 2 + 6;
        float h = ВысотаЗаголовка(property, label);
        var items = property.FindPropertyRelative("события");
        if (!ПодписиЛогикиСобытия.Раскрыто(property, true)) return h;
        float width = ПодписиЛогикиСобытия.ДоступнаяШирина(property);
        for (int i = 0; i < items.arraySize; i++)
            h += ВысотаСтроки(ВысотаЭлемента(items.GetArrayElementAtIndex(i), width));
        return h;
    }
}


[CustomPropertyDrawer(typeof(Событие))]
internal class СобытиеDrawer : PropertyDrawer
{
    const int максимумПараметров = 5;

    static bool Раскрыто(SerializedProperty поле) => ПодписиЛогикиСобытия.Раскрыто(поле,
        string.IsNullOrEmpty(поле.FindPropertyRelative("компонент").stringValue)
        && string.IsNullOrEmpty(поле.FindPropertyRelative("сигнатура").stringValue));

    static float ВысотаСводки(SerializedProperty поле, string текст)
    {
        float ширина = Mathf.Max(40, ПодписиЛогикиСобытия.ДоступнаяШирина(поле) - 18);
        return Mathf.Max(EditorGUIUtility.singleLineHeight,
            EditorStyles.wordWrappedLabel.CalcHeight(new GUIContent(текст), ширина));
    }

    static string Заголовок(string сводка)
    {
        int перенос = сводка.IndexOf('\n');
        return перенос < 0 ? сводка : сводка.Substring(0, перенос);
    }

    static float ВысотаЗаголовка(SerializedProperty поле, string заголовок) => EditorGUIUtility.singleLineHeight;

    // Значения общих полей хранятся отдельно для каждой позиции аргумента.
    static void НарисоватьЗначение(Rect rect, SerializedProperty поле, Type тип, string подпись)
    {
        if (тип.IsEnum && Enum.GetUnderlyingType(тип) == typeof(int))
        {
            Enum значение = (Enum)Enum.ToObject(тип, поле.intValue);
            EditorGUI.BeginChangeCheck();
            Enum новое = тип.IsDefined(typeof(FlagsAttribute), false)
                ? EditorGUI.EnumFlagsField(rect, new GUIContent(подпись), значение)
                : EditorGUI.EnumPopup(rect, new GUIContent(подпись), значение);
            if (EditorGUI.EndChangeCheck()) поле.intValue = Convert.ToInt32(новое);
        }
        else if (тип == typeof(LayerMask))
        {
            int mask = UnityEditorInternal.InternalEditorUtility.LayerMaskToConcatenatedLayersMask(поле.intValue);
            EditorGUI.BeginChangeCheck();
            int выбранный = EditorGUI.MaskField(rect, new GUIContent(подпись), mask, UnityEditorInternal.InternalEditorUtility.layers);
            if (EditorGUI.EndChangeCheck())
                поле.intValue = UnityEditorInternal.InternalEditorUtility.ConcatenatedLayersMaskToLayerMask(выбранный);
        }
        else if (Событие.ПолеДляТипа(тип) == Событие.ТипПоля._Object)
            EditorGUI.ObjectField(rect, поле, тип, new GUIContent(подпись));
        else
            EditorGUI.PropertyField(rect, поле, new GUIContent(подпись));
    }

    // Что нужно заполнить у выбранного варианта: тип и подпись каждого значения
    static List<(Type тип, string подпись)> Значения(MemberInfo член)
    {
        List<(Type, string)> значения = new List<(Type, string)>();
        if (член is PropertyInfo свойство) значения.Add((свойство.PropertyType, "Значение"));
        else if (член is FieldInfo поле) значения.Add((поле.FieldType, "Значение"));
        else if (член is MethodInfo метод)
            foreach (ParameterInfo параметр in метод.GetParameters().Take(максимумПараметров))
                значения.Add((параметр.ParameterType, ПолитикаИнспектора.Параметр(параметр)));
        return значения;
    }

    // Кэш редактора живёт до изменения структуры сцены. Runtime-поиск не затрагивается.
    static readonly Dictionary<GameObject, List<Событие.Вариант>> запомненные = new();
    static readonly Dictionary<string, GameObject> имена = new();
    static readonly Dictionary<(UnityEngine.Object, string), (string имя, double время)> ожидаемыеИмена = new();
    static double ближайшийПоиск = double.PositiveInfinity;
    static readonly Dictionary<GameObject, List<Событие.Вариант>> объединённые = new();
    static readonly Dictionary<(Type, MemberInfo, string), GUIContent> подписиПунктов = new();
    static readonly Dictionary<MemberInfo, bool> видимостьЧленов = new();
    static readonly Dictionary<(List<Событие.Вариант>, string, string, string, Component, bool), (bool, Событие.Вариант)> выборы = new();
    const int пределКаталогов = 64;
    const double задержкаИмени = 0.25;
    // Счётчики холодных операций для целевых проверок редактора.
    internal static int ПоискиИмен, ПостроенияКаталогов, ПостроенияПунктов, СлиянияКаталогов;

    [InitializeOnLoadMethod]
    static void ПодключитьКэшРедактора()
    {
        EditorApplication.hierarchyChanged -= ОчиститьКэшРедактора;
        EditorApplication.hierarchyChanged += ОчиститьКэшРедактора;
        EditorApplication.projectChanged -= ОчиститьКэшРедактора;
        EditorApplication.projectChanged += ОчиститьКэшРедактора;
        Undo.undoRedoPerformed -= ОчиститьКэшРедактора;
        Undo.undoRedoPerformed += ОчиститьКэшРедактора;
        Undo.postprocessModifications -= ИзмененыИменаИАктивность;
        Undo.postprocessModifications += ИзмененыИменаИАктивность;
        EditorApplication.playModeStateChanged -= ИзменёнРежим;
        EditorApplication.playModeStateChanged += ИзменёнРежим;
        ObjectChangeEvents.changesPublished -= ИзмененаСтруктура;
        ObjectChangeEvents.changesPublished += ИзмененаСтруктура;
        UnityEditor.SceneManagement.EditorSceneManager.sceneOpened -= ОткрытаСцена;
        UnityEditor.SceneManagement.EditorSceneManager.sceneOpened += ОткрытаСцена;
        UnityEditor.SceneManagement.EditorSceneManager.sceneClosed -= ЗакрытаСцена;
        UnityEditor.SceneManagement.EditorSceneManager.sceneClosed += ЗакрытаСцена;
    }

    static void ОткрытаСцена(UnityEngine.SceneManagement.Scene _, UnityEditor.SceneManagement.OpenSceneMode __) => ОчиститьКэшРедактора();
    static void ЗакрытаСцена(UnityEngine.SceneManagement.Scene _) => ОчиститьКэшРедактора();
    static void ИзменёнРежим(PlayModeStateChange _) => ОчиститьКэшРедактора();
    static UndoPropertyModification[] ИзмененыИменаИАктивность(UndoPropertyModification[] изменения)
    {
        ПодписиЛогикиСобытия.ОчиститьКэш();
        УсловиеСобытияDrawer.ОчиститьКэш();
        foreach (var изменение in изменения)
        {
            var поле = изменение.currentValue;
            if (поле?.target is GameObject && (поле.propertyPath == "m_Name" || поле.propertyPath == "m_IsActive"))
            { ОчиститьКэшРедактора(); break; }
        }
        return изменения;
    }
    static void ИзмененаСтруктура(ref ObjectChangeEventStream поток)
    {
        for (int i = 0; i < поток.length; i++)
        {
            var вид = поток.GetEventType(i);
            if (вид == ObjectChangeKind.CreateGameObjectHierarchy || вид == ObjectChangeKind.DestroyGameObjectHierarchy
                || вид == ObjectChangeKind.ChangeGameObjectStructure || вид == ObjectChangeKind.ChangeGameObjectStructureHierarchy
                || вид == ObjectChangeKind.ChangeGameObjectParent || вид == ObjectChangeKind.UpdatePrefabInstances)
            { ОчиститьКэшРедактора(); break; }
        }
    }

    static void ОчиститьКэшРедактора()
    {
        ИсточникЗначенияDrawer.ОчиститьКэш();
        УсловиеСобытияDrawer.ОчиститьКэш();
        ПодписиЛогикиСобытия.ОчиститьКэш();
        запомненные.Clear();
        имена.Clear();
        ожидаемыеИмена.Clear();
        ближайшийПоиск = double.PositiveInfinity;
        объединённые.Clear();
        выборы.Clear();
    }

    static List<Событие.Вариант> Варианты(GameObject объект)
    {
        if (объект == null) return null;
        if (запомненные.TryGetValue(объект, out var варианты)) return варианты;
        if (запомненные.Count >= пределКаталогов) ОчиститьКэшРедактора();
        ПостроенияКаталогов++;
        варианты = Событие.Варианты(объект).ToList();
        запомненные[объект] = варианты;
        return варианты;
    }

    static void ПроверитьОжидаемыеИмена()
    {
        if (ожидаемыеИмена.Count == 0)
        { EditorApplication.update -= ПроверитьОжидаемыеИмена; return; }
        double сейчас = EditorApplication.timeSinceStartup;
        if (сейчас < ближайшийПоиск) return;
        foreach (var ключ in ожидаемыеИмена.Where(п => сейчас >= п.Value.время).Select(п => п.Key).ToArray())
        {
            string имя = ожидаемыеИмена[ключ].имя;
            ожидаемыеИмена.Remove(ключ);
            if (ключ.Item1 == null || имена.ContainsKey(имя)) continue;
            if (имена.Count >= пределКаталогов) { имена.Clear(); объединённые.Clear(); }
            ПоискиИмен++;
            имена[имя] = GameObject.Find(имя);
        }
        ближайшийПоиск = double.PositiveInfinity;
        foreach (var запись in ожидаемыеИмена.Values) ближайшийПоиск = Math.Min(ближайшийПоиск, запись.время);
        if (ожидаемыеИмена.Count == 0) EditorApplication.update -= ПроверитьОжидаемыеИмена;
        UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
    }

    static GameObject НайтиРедакторскийОбъект(string имя, SerializedProperty поле, bool сразу)
    {
        var ключ = (поле.serializedObject.targetObject, поле.propertyPath);
        if (string.IsNullOrEmpty(имя)) { ожидаемыеИмена.Remove(ключ); return null; }
        if (имена.TryGetValue(имя, out var объект)) { ожидаемыеИмена.Remove(ключ); return объект; }
        if (сразу)
        {
            ожидаемыеИмена.Remove(ключ);
            if (имена.Count >= пределКаталогов) { имена.Clear(); объединённые.Clear(); }
            ПоискиИмен++;
            объект = GameObject.Find(имя);
            имена[имя] = объект;
            return объект;
        }
        if (!ожидаемыеИмена.TryGetValue(ключ, out var ожидание) || ожидание.имя != имя)
        {
            if (ожидаемыеИмена.Count >= пределКаталогов) ожидаемыеИмена.Clear();
            double время = EditorApplication.timeSinceStartup + задержкаИмени;
            ожидаемыеИмена[ключ] = (имя, время);
            ближайшийПоиск = Math.Min(ближайшийПоиск, время);
            EditorApplication.update -= ПроверитьОжидаемыеИмена;
            EditorApplication.update += ПроверитьОжидаемыеИмена;
        }
        return null;
    }

    static bool Видно(Событие.Вариант вариант)
    {
        if (!видимостьЧленов.TryGetValue(вариант.член, out bool видно))
        {
            видно = Событие.ВидноВСписке(вариант);
            if (видимостьЧленов.Count < 32768) видимостьЧленов[вариант.член] = видно;
        }
        return видно;
    }

    // Подписи всего каталога готовятся при открытии меню, а не при каждой перерисовке.
    static void ПоказатьДействия(Rect rect, SerializedProperty поле, Событие событие, bool найдено, Событие.Вариант выбор)
    {

        var меню = new GenericMenu();
        UnityEngine.Object цель = поле.serializedObject.targetObject;
        string путь = поле.propertyPath;
        bool динамическое = событие.сДругим || событие.поИмени;
        // Компоненты существующего объекта доступны первыми. Каталог типов
        // остаётся доступным для действий, которые будут добавлены позднее.
        GameObject объект = событие.поИмени ? НайтиРедакторскийОбъект(событие.имяОбъекта, поле, true) : событие.объект;
        var типыОбъекта = new HashSet<Type>();
        if (объект != null)
            foreach (var компонент in объект.GetComponents<Component>())
                if (компонент != null) типыОбъекта.Add(компонент.GetType());
        var всеВарианты = ПолучитьВарианты(событие, поле, true);
        if (всеВарианты == null) return;
        foreach (var вариант in всеВарианты)
        {
            if (!Событие.МожноВыбратьРасширенно(вариант)) continue;
            var выбранный = вариант;
            string группа = типыОбъекта.Contains(вариант.типЦели) ? "На объекте" :
                typeof(RunityComponent).IsAssignableFrom(вариант.типЦели) ? "Runity" :
                !Событие.СистемнаяСборка(вариант.типЦели.Assembly) ? "Пользовательские" : "Unity и пакеты";
            GUIContent подпись = Пункт(вариант);
            string раздел = Видно(вариант)
                ? Событие.НазваниеРоли(Событие.РольЧленаКаталога(вариант.член)) + "/"
                : "Расширенные/" + Событие.НазваниеРоли(Событие.РольЧленаКаталога(вариант.член)) + "/";
            меню.AddItem(new GUIContent(группа + "/" + раздел + подпись.text, подпись.tooltip), найдено && ТотЖеВариант(вариант, выбор, динамическое), () =>
            {
                if (цель == null) return;
                using var данные = new SerializedObject(цель);
                var событиеПоле = данные.FindProperty(путь);
                if (событиеПоле == null) return;
                ВыбратьДействие(событиеПоле, выбранный, динамическое);
                данные.ApplyModifiedProperties();
            });
        }
        меню.DropDown(rect);
    }

    // В списке показываются русские названия типов вместо названий C#: «Дробное» вместо «Single». Хранится всё равно исходное название
    static readonly (string, string)[] русскиеТипы =
    {
        ("Single", "Дробное"), ("Boolean", "Флажок"), ("Int32", "Число"), ("String", "Строка"), ("Vector3", "Направление3D"),
        ("Vector2", "Направление2D"), ("Color", "Цвет"), ("GameObject", "Объект"), ("Transform", "Трансформация"), ("Sprite", "Спрайт"),
    };

    // Раздел «Unity» - только для действий самих компонентов Unity. Свои методы с английскими именами остаются в разделе своего компонента
    static string ПоРусскиДля(string название, MemberInfo член)
    {
        string готовое = ПоРусски(название);
        if (!название.StartsWith("_/") || член?.DeclaringType == null) return готовое;
        return Событие.СистемнаяСборка(член.DeclaringType.Assembly) ? готовое : готовое.Substring("Unity/".Length);
    }

    // Категория определяется каталогом, а отображаемое имя может содержать /.
    // Сигнатуру варианта для сохранённых событий оставляем без изменений.
    static GUIContent Пункт(Событие.Вариант вариант)
    {
        var ключ = (вариант.типЦели, вариант.член, вариант.название);
        if (подписиПунктов.TryGetValue(ключ, out var подпись)) return подпись;
        подпись = СоздатьПункт(вариант);
        if (подписиПунктов.Count < 32768) подписиПунктов[ключ] = подпись;
        return подпись;
    }

    static GUIContent СоздатьПункт(Событие.Вариант вариант)
    {
        ПостроенияПунктов++;
        string путь = ПоРусскиДля(вариант.название, вариант.член);
        int граница = путь.LastIndexOf('/');
        string раздел = граница < 0 ? "" : путь.Substring(0, граница + 1);
        string лист = путь.Substring(граница + 1).TrimStart();
        string имя = вариант.член.Name.TrimStart('_');
        GUIContent подпись = ПолитикаИнспектора.Подпись(вариант.типЦели, имя, ObjectNames.NicifyVariableName(имя), null);
        if (вариант.член is PropertyInfo || вариант.член is FieldInfo)
            лист = подпись.text;
        else if (вариант.член is MethodInfo метод)
            лист = ПолитикаИнспектора.СигнатураМетода(метод);
        else
            лист = подпись.text;
        return new GUIContent(раздел + ПолитикаИнспектора.ПунктМеню(лист), подпись.tooltip);
    }

    static string ПоРусски(string название)
    {
        foreach ((string было, string стало) in русскиеТипы)
            название = System.Text.RegularExpressions.Regex.Replace(название, $@"(?<=[ (,]){было}(?= )", стало);
        // Действия компонентов Unity лежат в разделе «Unity», а не «_»
        return название.StartsWith("_/") ? "Unity/" + название.Substring(2) : название;
    }

    static GameObject ВыбранныйОбъект(SerializedProperty property)
    {
        UnityEngine.Object ссылка = property.FindPropertyRelative("объект").objectReferenceValue;
        if (ссылка is GameObject g) return g;
        if (ссылка is Component c) return c.gameObject;
        return null;
    }

    // Подпись «другого» (того, кого коснулись), если это событие его знает. Иначе null
    static readonly Dictionary<(Type, string), string> подписиДругого = new Dictionary<(Type, string), string>();

    static string ПодписьДругого(SerializedProperty property)
    {
        UnityEngine.Object цель = property.serializedObject.targetObject;
        if (цель == null) return null;
        string поле = property.propertyPath.Split('.')[0];
        var ключ = (цель.GetType(), поле);
        if (подписиДругого.TryGetValue(ключ, out string подпись)) return подпись;
        подпись = null;
        for (Type тип = цель.GetType(); тип != null && подпись == null; тип = тип.BaseType)
        {
            FieldInfo найденное = тип.GetField(поле, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (найденное == null) continue;
            foreach (CustomAttributeData атрибут in CustomAttributeData.GetCustomAttributes(найденное))
            {
                if (!typeof(КтоКоснулсяAttribute).IsAssignableFrom(атрибут.AttributeType)) continue;
                // Пользовательский наследник может выполнять код в конструкторе.
                подпись = атрибут.AttributeType == typeof(КтоКоснулсяAttribute) && атрибут.ConstructorArguments.Count > 0
                    ? атрибут.ConstructorArguments[0].Value as string : "Участник события";
                подпись ??= "Участник события";
                break;
            }
        }
        подписиДругого[ключ] = подпись;
        return подпись;
    }

    internal static Событие Прочитать(SerializedProperty поле)
    {
        return new Событие
        {
            объект = поле.FindPropertyRelative("объект").objectReferenceValue as GameObject,
            компонент = поле.FindPropertyRelative("компонент").stringValue,
            компонентЦели = поле.FindPropertyRelative("компонентЦели").objectReferenceValue as Component,
            сигнатура = поле.FindPropertyRelative("сигнатура").stringValue,
            типЦели = поле.FindPropertyRelative("типЦели").stringValue,
            сДругим = поле.FindPropertyRelative("сДругим").boolValue,
            поИмени = поле.FindPropertyRelative("поИмени").boolValue,
            имяОбъекта = поле.FindPropertyRelative("имяОбъекта").stringValue
        };
    }

    internal static void ОчиститьДействие(SerializedProperty поле)
    {
        поле.FindPropertyRelative("числоваяОперация").enumValueIndex = 0;
        поле.FindPropertyRelative("числоваяКонстанта").stringValue = "";
        поле.FindPropertyRelative("аргументыИзИсточников").arraySize = 0;
        поле.FindPropertyRelative("компонент").stringValue = "";
        поле.FindPropertyRelative("компонентЦели").objectReferenceValue = null;
        поле.FindPropertyRelative("сигнатура").stringValue = "";
        поле.FindPropertyRelative("типЦели").stringValue = "";
        foreach (Событие.ТипПоля тип in Enum.GetValues(typeof(Событие.ТипПоля)))
        {
            if (тип == Событие.ТипПоля.Нет) continue;
            for (int i = 0; i < максимумПараметров; i++)
            {
                SerializedProperty значение = поле.FindPropertyRelative(тип + (i == 0 ? "" : i.ToString()));
                if (значение == null) continue;
                switch (значение.propertyType)
                {
                    case SerializedPropertyType.String: значение.stringValue = ""; break;
                    case SerializedPropertyType.Integer: значение.intValue = 0; break;
                    case SerializedPropertyType.Boolean: значение.boolValue = false; break;
                    case SerializedPropertyType.Float: значение.floatValue = 0; break;
                    case SerializedPropertyType.Color: значение.colorValue = default; break;
                    case SerializedPropertyType.Vector2: значение.vector2Value = default; break;
                    case SerializedPropertyType.Vector3: значение.vector3Value = default; break;
                    case SerializedPropertyType.ObjectReference: значение.objectReferenceValue = null; break;
                }
            }
        }
    }

    internal static void ВыбратьДействие(SerializedProperty поле, Событие.Вариант вариант, bool динамическое)
    {
        ОчиститьДействие(поле);
        ЗаписатьПривязку(поле, вариант, динамическое);
    }

    // При переносе старой записи аргументы должны остаться на месте.
    internal static void ЗаписатьПривязку(SerializedProperty поле, Событие.Вариант вариант, bool динамическое)
    {
        поле.FindPropertyRelative("компонент").stringValue = вариант.название;
        поле.FindPropertyRelative("сигнатура").stringValue = Событие.Подпись(вариант);
        поле.FindPropertyRelative("типЦели").stringValue = Событие.ИмяТипа(вариант.типЦели);
        if (!динамическое) поле.FindPropertyRelative("компонентЦели").objectReferenceValue = вариант.владелец;
    }

    static List<Событие.Вариант> ПолучитьВарианты(Событие событие, SerializedProperty поле, bool сразу = false)
    {
        if (событие.сДругим) return Событие.ВариантыПоТипам();
        if (событие.поИмени)
        {
            var каталог = Событие.ВариантыПоТипам();
            // Каталог будущего объекта доступен сразу. Поиск сцены выполняется
            // после паузы ввода и нужен только для дополнительных действий.
            GameObject найденный = НайтиРедакторскийОбъект(событие.имяОбъекта, поле, сразу);
            if (найденный == null) return каталог;
            if (объединённые.TryGetValue(найденный, out var список)) return список;
            if (объединённые.Count >= пределКаталогов) { объединённые.Clear(); выборы.Clear(); }
            СлиянияКаталогов++;
            список = new List<Событие.Вариант>(каталог);
            var ключи = new HashSet<(Type, string)>();
            foreach (var вариант in каталог) ключи.Add((вариант.типЦели, Событие.Подпись(вариант)));
            foreach (var вариант in Варианты(найденный))
                if (ключи.Add((вариант.типЦели, Событие.Подпись(вариант)))) список.Add(вариант);
            объединённые[найденный] = список;
            return список;
        }
        return событие.объект != null ? Варианты(событие.объект) : null;
    }

    static bool НайтиВыбор(Событие событие, List<Событие.Вариант> варианты, out Событие.Вариант выбор)
    {
        выбор = default;
        if (варианты == null || string.IsNullOrEmpty(событие.компонент) && string.IsNullOrEmpty(событие.сигнатура)) return false;
        bool динамическое = событие.сДругим || событие.поИмени;
        var ключ = (варианты, событие.сигнатура, событие.компонент, событие.типЦели, событие.компонентЦели, динамическое);
        if (выборы.TryGetValue(ключ, out var запись)) { выбор = запись.Item2; return запись.Item1; }
        bool найдено = динамическое ? событие.НайтиВыборКаталога(варианты, out выбор)
            : событие.ПопробоватьНайти(событие.объект, false, out выбор, out _, варианты);
        if (выборы.Count >= 512) выборы.Clear();
        выборы[ключ] = (найдено, выбор);
        return найдено;
    }

    // Используем только метаданные. Поиск объекта по имени откладывается до вызова события.
    internal static bool НайтиДляСводки(SerializedProperty поле, out Событие.Вариант выбор, out string сообщение)
    {
        выбор = default;
        сообщение = null;
        Событие событие = Прочитать(поле);
        if (string.IsNullOrEmpty(событие.компонент) && string.IsNullOrEmpty(событие.сигнатура)) return false;
        if (!событие.сДругим && !событие.поИмени && событие.объект == null)
        { сообщение = "Выберите объект"; return false; }
        if (событие.поИмени && !событие.сДругим && string.IsNullOrEmpty(событие.имяОбъекта))
        { сообщение = "Укажите имя объекта"; return false; }
        var варианты = событие.сДругим || событие.поИмени ? Событие.ВариантыПоТипам() : Варианты(событие.объект);
        bool найдено;
        найдено = НайтиВыбор(событие, варианты, out выбор);
        if (!найдено)
        {
            сообщение ??= событие.поИмени && !событие.сДругим ? "Проверьте действие объекта по имени" :
                "Действие недоступно или неоднозначно. Проверьте объект и выберите действие заново";
            return false;
        }
        var значения = Значения(выбор.член);
        for (int i = 0; i < значения.Count; i++)
        {
            сообщение = ОшибкаАргумента(поле, i, значения[i].тип);
            if (сообщение != null) return true;
        }
        return true;
    }

    static bool ТотЖеВариант(Событие.Вариант а, Событие.Вариант б, bool динамическое) =>
        а.типЦели == б.типЦели && а.член == б.член
        && (динамическое || а.владелец == б.владелец);

    static int РежимЛогики(SerializedProperty логика) =>
        логика.managedReferenceValue is ЛогикаСобытия данные ? (данные.ветвление ? 2 : 1) : 0;

    static float ВысотаПоля(SerializedProperty поле) => new СобытияDrawer().GetPropertyHeight(поле, GUIContent.none) + 2f;

    static SerializedProperty Привязка(SerializedProperty событие, int номер)
    {
        SerializedProperty список = событие.FindPropertyRelative("аргументыИзИсточников");
        return номер < список.arraySize ? список.GetArrayElementAtIndex(номер) : null;
    }

    static int РежимАргумента(SerializedProperty привязка) =>
        привязка == null ? 0 : привязка.FindPropertyRelative("режим").enumValueIndex;

    static bool МожноПередатьОбъект(Type тип) => тип == typeof(GameObject) || тип == typeof(Объект)
        || тип == typeof(Transform) || тип == typeof(Трансформация) || тип == typeof(UnityEngine.Object)
        || typeof(Component).IsAssignableFrom(тип);

    static void ВыбратьРежимАргумента(UnityEngine.Object цель, string путь, int номер, int режим)
    {
        if (цель == null) return;
        using var данные = new SerializedObject(цель);
        SerializedProperty событие = данные.FindProperty(путь);
        if (событие == null) return;
        SerializedProperty список = событие.FindPropertyRelative("аргументыИзИсточников");
        while (список.arraySize <= номер)
        {
            int индекс = список.arraySize;
            список.arraySize++;
            SerializedProperty новый = список.GetArrayElementAtIndex(индекс);
            новый.FindPropertyRelative("режим").enumValueIndex = 0;
            SerializedProperty источник = новый.FindPropertyRelative("источник");
            источник.FindPropertyRelative("_объект").objectReferenceValue = null;
            источник.FindPropertyRelative("_компонент").objectReferenceValue = null;
            источник.FindPropertyRelative("_сигнатура").stringValue = "";
            SerializedProperty другой = источник.FindPropertyRelative("_сДругим");
            if (другой != null) другой.boolValue = false;
            источник.FindPropertyRelative("_разрешёнДругой").boolValue = true;
            источник.FindPropertyRelative("_типДругого").stringValue = "";
        }
        список.GetArrayElementAtIndex(номер).FindPropertyRelative("режим").enumValueIndex = режим;
        данные.ApplyModifiedProperties();
    }

    static void НарисоватьАргумент(Rect rect, SerializedProperty событие, int номер, Type тип, string подпись, bool отдельнаяКонстанта = false)
    {
        SerializedProperty привязка = Привязка(событие, номер);
        int режим = РежимАргумента(привязка);
        Rect кнопка = new(rect.xMax - 23, rect.y, 23, EditorGUIUtility.singleLineHeight);
        rect.width -= 25;
        if (режим == 1)
        {
            using var контекст = new ИсточникЗначенияDrawer.КонтекстТипа(тип, true);
            EditorGUI.PropertyField(rect, привязка.FindPropertyRelative("источник"), new GUIContent(подпись), true);
        }
        else if (режим == 2)
            EditorGUI.LabelField(rect, подпись, "Объект события");
        else if (отдельнаяКонстанта)
        {
            var константа = событие.FindPropertyRelative("числоваяКонстанта");
            константа.stringValue = EditorGUI.TextField(rect, new GUIContent(подпись, "Число с точкой в качестве десятичного разделителя."),
                константа.stringValue);
        }
        else if (Событие.ТолькоИзИсточника(тип))
            EditorGUI.LabelField(rect, подпись, "Выберите источник");
        else
        {
            Событие.ТипПоля поле = Событие.ПолеДляТипа(тип);
            НарисоватьЗначение(rect, событие.FindPropertyRelative(поле + (номер == 0 ? "" : номер.ToString())), тип, подпись);
        }
        if (!GUI.Button(кнопка, new GUIContent("▾", "Выбрать, откуда взять значение аргумента"), EditorStyles.miniButton)) return;
        var меню = new GenericMenu();
        UnityEngine.Object цель = событие.serializedObject.targetObject;
        string путь = событие.propertyPath;
        void Пункт(string имя, int значение) => меню.AddItem(new GUIContent(имя), режим == значение,
            () => ВыбратьРежимАргумента(цель, путь, номер, значение));
        if (!Событие.ТолькоИзИсточника(тип)) Пункт("Задать вручную", 0);
        Пункт("Из поля или свойства", 1);
        if (ПодписьДругого(событие) != null && МожноПередатьОбъект(тип)) Пункт("Объект события", 2);
        меню.DropDown(кнопка);
    }

    static float ВысотаАргумента(SerializedProperty событие, int номер, string подпись)
    {
        SerializedProperty привязка = Привязка(событие, номер);
        return РежимАргумента(привязка) == 1
            ? EditorGUI.GetPropertyHeight(привязка.FindPropertyRelative("источник"), new GUIContent(подпись), true) - EditorGUIUtility.singleLineHeight : 0;
    }

    static string ОшибкаАргумента(SerializedProperty событие, int номер, Type тип)
    {
        SerializedProperty привязка = Привязка(событие, номер);
        int режим = РежимАргумента(привязка);
        if (режим == 0) return Событие.ТолькоИзИсточника(тип) ? "Выберите источник значения этого типа." : null;
        if (режим == 2)
            return !МожноПередатьОбъект(тип) ? "Тип аргумента не принимает объект события." :
                ПодписьДругого(событие) == null ? "Это событие не передаёт участника." : null;
        SerializedProperty источник = привязка.FindPropertyRelative("источник");
        string состояние = ИсточникЗначенияDrawer.ПроверитьПривязку(источник);
        if (состояние != null) return состояние;
        bool другой = источник.FindPropertyRelative("_сДругим").boolValue;
        if (другой && ПодписьДругого(событие) == null) return "Это событие не передаёт участника.";
        if (!другой && (источник.FindPropertyRelative("_объект").objectReferenceValue == null
            || источник.FindPropertyRelative("_компонент").objectReferenceValue == null)) return "Выберите объект и его поле или свойство.";
        Type типИсточника = ИсточникЗначения.ТипИзПодписи(источник.FindPropertyRelative("_сигнатура").stringValue);
        if (типИсточника == null) return "Выберите доступное поле или свойство.";
        return Событие.МожноПривязать(типИсточника, тип) ? null :
            "Значение источника не подходит для аргумента типа «" + ПодписиЛогикиСобытия.НазваниеТипа(тип) + "».";
    }

    static string ОшибкаЧисловойКонстанты(SerializedProperty событие, Type тип)
    {
        if (РежимАргумента(Привязка(событие, 0)) != 0) return null;
        try
        {
            object значение = ЧисловыеОперацииСобытия.ИзСтроки(
                событие.FindPropertyRelative("числоваяКонстанта").stringValue, тип);
            ЧисловыеОперацииСобытия.Рассчитать(тип, null, значение, 0);
            return null;
        }
        catch (Exception)
        {
            return "Введите конечное число в пределах выбранного типа. Для целого типа нужна целая константа.";
        }
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        if (property.serializedObject.isEditingMultipleObjects)
        {
            EditorGUI.HelpBox(position, "Выберите один объект для редактирования события.", MessageType.Info);
            return;
        }
        EditorGUI.BeginChangeCheck();
        using var ширинаПоля = new ПодписиЛогикиСобытия.ШиринаПоля(
            ПодписиЛогикиСобытия.ДоступнаяШирина(property));
        EditorGUI.BeginProperty(position, label, property);
        ПодписиЛогикиСобытия.ЗапомнитьШирину(property, EditorGUI.IndentedRect(position).width);
        bool открыто = Раскрыто(property);
        Rect строка = new(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
        string сводка = ПодписиЛогикиСобытия.СводкаСобытия(property);
        int перенос = сводка.IndexOf('\n');
        string заголовок = Заголовок(сводка);
        float высотаЗаголовка = ВысотаЗаголовка(property, заголовок);
        Rect шапка = EditorGUI.IndentedRect(строка);
        bool новое;
        int отступ = EditorGUI.indentLevel;
        try
        {
            EditorGUI.indentLevel = 0;
            новое = EditorGUI.Foldout(new Rect(шапка.x, шапка.y, 16, шапка.height), открыто, GUIContent.none, true);
            Rect текст = new(шапка.x + 18, шапка.y, шапка.width - 18, высотаЗаголовка);
            if (ПодписиЛогикиСобытия.ЕстьПредупреждение(property))
            {
                ПодписиЛогикиСобытия.ЗначокПредупреждения(текст);
                текст.x += 18;
                текст.width -= 18;
            }
            EditorGUI.LabelField(текст, new GUIContent(заголовок, сводка), EditorStyles.label);
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && текст.Contains(Event.current.mousePosition))
            { новое = !открыто; Event.current.Use(); }
        }
        finally { EditorGUI.indentLevel = отступ; }
        if (новое != открыто) ПодписиЛогикиСобытия.Раскрыть(property, новое);
        else if (открыто)
        {
            ПодписиЛогикиСобытия.Раскрыть(property, true);
            position.y += высотаЗаголовка + 2;
            position.height -= высотаЗаголовка + 2;
            float ширина = EditorGUIUtility.labelWidth;
            try
            {
                if (EditorGUIUtility.currentViewWidth < 360) EditorGUIUtility.labelWidth = 82;
                НарисоватьДетали(position, property, GUIContent.none);
            }
            finally { EditorGUIUtility.labelWidth = ширина; }
        }
        else
        {
            if (перенос >= 0)
            {
                string текст = сводка.Substring(перенос + 1);
                строка = new Rect(position.x + 18, position.y + высотаЗаголовка + 2, position.width - 18, ВысотаСводки(property, текст));
                EditorGUI.LabelField(строка, new GUIContent(текст, текст), EditorStyles.wordWrappedLabel);
            }
        }
        EditorGUI.EndProperty();
        if (EditorGUI.EndChangeCheck())
        {
            ПодписиЛогикиСобытия.ОчиститьКэш();
            УсловиеСобытияDrawer.ОчиститьКэш();
        }
    }

    void НарисоватьДетали(Rect position, SerializedProperty property, GUIContent label)
    {
        if (property.serializedObject.isEditingMultipleObjects)
        {
            EditorGUI.HelpBox(position, "Выберите один объект для редактирования события.", MessageType.Info);
            return;
        }
        EditorGUI.BeginProperty(position, label, property);
        SerializedProperty objProp = property.FindPropertyRelative("объект");
        SerializedProperty сДругимProp = property.FindPropertyRelative("сДругим");
        SerializedProperty поИмениProp = property.FindPropertyRelative("поИмени");
        SerializedProperty имяProp = property.FindPropertyRelative("имяОбъекта");
        float высота = EditorGUIUtility.singleLineHeight + 2f;
        int строка = 0;
        float добавочнаяВысота = 0;
        Rect Строка() => new Rect(position.x, position.y + строка++ * высота + добавочнаяВысота, position.width, EditorGUIUtility.singleLineHeight);

        SerializedProperty логика = property.FindPropertyRelative("логика");
        int режимЛогики = РежимЛогики(логика);
        int новыйРежим = режимЛогики;
        if (режимЛогики != 0)
            новыйРежим = EditorGUI.Popup(Строка(), new GUIContent("Условие"),
                режимЛогики, new[] { new GUIContent("Всегда"), new GUIContent("Если"), new GUIContent("Если с веткой «иначе»") });
        if (новыйРежим != режимЛогики)
        {
            if (новыйРежим == 0) логика.managedReferenceValue = null;
            else if (режимЛогики == 0) логика.managedReferenceValue = УсловиеСобытияDrawer.СоздатьЛогику(новыйРежим == 2);
            else логика.FindPropertyRelative("ветвление").boolValue = новыйРежим == 2;
            property.serializedObject.ApplyModifiedProperties();
            ПодписиЛогикиСобытия.ОчиститьКэш();
            УсловиеСобытияDrawer.ОчиститьКэш();
            ПодписиЛогикиСобытия.ОбновитьРаскладку();
            GUIUtility.ExitGUI();
        }
        void Поле(SerializedProperty поле, GUIContent имя)
        {
            float h = поле.propertyPath.EndsWith(".условие", StringComparison.Ordinal)
                ? УсловиеСобытияDrawer.ВысотаПриШирине(поле, position.width)
                : EditorGUI.GetPropertyHeight(поле, имя, true);
            Rect строкаПоля = new(position.x, position.y + строка * высота + добавочнаяВысота, position.width, h);
            using (new ПодписиЛогикиСобытия.ШиринаПоля(строкаПоля.width))
            {
                if (поле.propertyPath.EndsWith(".условие", StringComparison.Ordinal))
                    new УсловиеСобытияDrawer().OnGUI(строкаПоля, поле, имя);
                else new СобытияDrawer().OnGUI(строкаПоля, поле, имя);
            }
            добавочнаяВысота += строкаПоля.height + 2;
        }
        if (режимЛогики != 0)
            Поле(логика.FindPropertyRelative("условие"), new GUIContent("Условие"));

        string подписьДругого = ПодписьДругого(property);
        string[] кому = подписьДругого != null
            ? new[] { "Объект", "По имени", подписьДругого }
            : new[] { "Объект", "По имени" };
        int было = подписьДругого != null && сДругимProp.boolValue ? 2 : поИмениProp.boolValue ? 1 : 0;
        Rect цельСтрока = Строка();
        // Keep the native object field as the main interaction, including drag and drop.
        float ширинаСпособа = Mathf.Min(92f, цельСтрока.width * 0.42f);
        Rect выборЦели = new(цельСтрока.x, цельСтрока.y, ширинаСпособа, цельСтрока.height);
        цельСтрока.xMin = выборЦели.xMax + 3f;
        int стало = EditorGUI.Popup(выборЦели, GUIContent.none, было,
            кому.Select(имя => new GUIContent(имя, "Способ выбора получателя действия")).ToArray());
        if (стало != было)
        {
            сДругимProp.boolValue = стало == 2;
            поИмениProp.boolValue = стало == 1;
            ОчиститьДействие(property);
        }
        bool узко = position.width < 360;
        if (стало == 2)
            EditorGUI.LabelField(цельСтрока, new GUIContent("Появится в игре", подписьДругого));
        else if (стало == 1)
        {
            string имяПоля = "Runity.TargetName." + ПодписиЛогикиСобытия.Ключ(property);
            GUI.SetNextControlName(имяПоля);
            имяProp.stringValue = EditorGUI.TextField(цельСтрока, имяProp.stringValue);
            if (string.IsNullOrEmpty(имяProp.stringValue) && GUI.GetNameOfFocusedControl() != имяПоля)
                GUI.Label(цельСтрока, new GUIContent("Имя объекта", "Точное имя активного объекта во время игры"), EditorStyles.miniLabel);
        }
        else
        {
            EditorGUI.BeginChangeCheck();
            EditorGUI.PropertyField(цельСтрока, objProp, GUIContent.none);
            if (EditorGUI.EndChangeCheck()) ОчиститьДействие(property);
        }

        Событие событие = Прочитать(property);
        bool динамическое = событие.сДругим || событие.поИмени;
        bool естьДействие = !string.IsNullOrEmpty(событие.компонент) || !string.IsNullOrEmpty(событие.сигнатура);
        List<Событие.Вариант> все = естьДействие ? ПолучитьВарианты(событие, property) : null;
        Событие.Вариант выбор = default;
        bool найдено = все != null && НайтиВыбор(событие, все, out выбор);
        if (узко) EditorGUI.LabelField(Строка(), "Действие");
        Rect строкаДействия = Строка();
        Rect кнопка = new Rect(строкаДействия.xMax - 23, строкаДействия.y, 23, строкаДействия.height);
        if (естьДействие) строкаДействия.width -= 25;
        EditorGUI.BeginDisabledGroup(!динамическое && событие.объект == null);
        Rect полеДействия = узко ? строкаДействия : EditorGUI.PrefixLabel(строкаДействия,
            new GUIContent(режимЛогики != 0 ? "Действие, если верно" : "Действие"));
        GUIContent название = найдено && Событие.МожноВыбратьРасширенно(выбор) ? Пункт(выбор) :
            new GUIContent(естьДействие ? найдено ? "Служебное действие" : "Действие недоступно или неоднозначно" : "Выберите действие");
        if (GUI.Button(полеДействия, название, EditorStyles.popup))
            ПоказатьДействия(полеДействия, property, событие, найдено, выбор);
        EditorGUI.EndDisabledGroup();
        if (естьДействие && GUI.Button(кнопка, new GUIContent("×", "Очистить действие и его аргументы")))
        {
            ОчиститьДействие(property);
            найдено = false;
        }

        if (естьДействие && !найдено)
        {
            Rect ошибка = Строка();
            ошибка.height = высота * 2;
            EditorGUI.HelpBox(ошибка, "Действие недоступно. Проверьте объект и выберите действие заново.", MessageType.Warning);
            добавочнаяВысота += высота;
        }
        if (найдено)
        {
            Type числовойТип = ЧисловыеОперацииСобытия.ТипЧлена(выбор.член);
            bool отдельнаяКонстанта = ЧисловыеОперацииСобытия.Поддерживается(числовойТип)
                && числовойТип != typeof(int) && числовойТип != typeof(float)
                && числовойТип != typeof(Число) && числовойТип != typeof(Дробное);
            if (ЧисловыеОперацииСобытия.Поддерживается(числовойТип)
                && (выбор.член is FieldInfo || выбор.член is PropertyInfo п && п.GetGetMethod(false) != null))
            {
                var операция = property.FindPropertyRelative("числоваяОперация");
                EditorGUI.PropertyField(Строка(), операция, new GUIContent("Операция", "Как изменить числовое значение."));
            }
            List<(Type тип, string подпись)> значения = Значения(выбор.член);
            for (int i = 0; i < значения.Count; i++)
            {
                var значение = значения[i];
                Событие.ТипПоля тип = Событие.ПолеДляТипа(значение.тип);
                if (!отдельнаяКонстанта && тип == Событие.ТипПоля.Нет && !Событие.ТолькоИзИсточника(значение.тип) || i >= максимумПараметров) break;
                Rect rect = Строка();
                Type типРедактора = отдельнаяКонстанта ? typeof(float) : значение.тип;
                float добавка = ВысотаАргумента(property, i, значение.подпись);
                rect.height += добавка;
                НарисоватьАргумент(rect, property, i, типРедактора, значение.подпись, отдельнаяКонстанта);
                добавочнаяВысота += добавка;
                string ошибкаАргумента = отдельнаяКонстанта
                    ? ОшибкаЧисловойКонстанты(property, числовойТип) ?? ОшибкаАргумента(property, i, типРедактора)
                    : ОшибкаАргумента(property, i, типРедактора);
                if (ошибкаАргумента != null)
                {
                    Rect предупреждение = Строка();
                    предупреждение.height = высота * 2;
                    EditorGUI.HelpBox(предупреждение, ошибкаАргумента,
                        ошибкаАргумента.StartsWith("Выберите", StringComparison.Ordinal) ? MessageType.Info : MessageType.Warning);
                    добавочнаяВысота += высота;
                }
            }
        }
        if (режимЛогики == 2)
        {
            Поле(логика.FindPropertyRelative("далее"), new GUIContent("Далее, если верно"));
            Поле(логика.FindPropertyRelative("иначе"), new GUIContent("Иначе"));
        }
        if (режимЛогики == 0)
        {
            Rect команда = Строка();
            команда.width = Mathf.Min(100, команда.width);
            if (GUI.Button(команда, "+ Условие", EditorStyles.miniButton))
            {
                логика.managedReferenceValue = УсловиеСобытияDrawer.СоздатьЛогику();
                property.serializedObject.ApplyModifiedProperties();
                ПодписиЛогикиСобытия.ОчиститьКэш();
                УсловиеСобытияDrawer.ОчиститьКэш();
                ПодписиЛогикиСобытия.ОбновитьРаскладку();
                GUIUtility.ExitGUI();
            }
        }
        EditorGUI.EndProperty();
        if (EventGeometryAudit.Sample != null)
            EventGeometryAudit.Record(property.propertyPath, position,
                position.y + строка * высота + добавочнаяВысота);
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        if (property.serializedObject.isEditingMultipleObjects) return EditorGUIUtility.singleLineHeight * 2 + 6;
        string сводка = ПодписиЛогикиСобытия.СводкаСобытия(property);
        float шаг = ВысотаЗаголовка(property, Заголовок(сводка)) + 2;
        if (Раскрыто(property)) return шаг + ВысотаДеталей(property);
        int перенос = сводка.IndexOf('\n');
        return шаг + (перенос < 0 ? 0 : ВысотаСводки(property, сводка.Substring(перенос + 1)) + 2);
    }

    float ВысотаДеталей(SerializedProperty property)
    {
        if (property.serializedObject.isEditingMultipleObjects) return EditorGUIUtility.singleLineHeight * 2 + 6;
        Событие событие = Прочитать(property);
        bool естьДействие = !string.IsNullOrEmpty(событие.компонент) || !string.IsNullOrEmpty(событие.сигнатура);
        List<Событие.Вариант> варианты = естьДействие ? ПолучитьВарианты(событие, property) : null;
        Событие.Вариант выбор = default;
        bool найдено = варианты != null && НайтиВыбор(событие, варианты, out выбор);
        var значенияДляВысоты = найдено ? Значения(выбор.член) : null;
        Type числовойТип = найдено ? ЧисловыеОперацииСобытия.ТипЧлена(выбор.член) : null;
        bool числовой = ЧисловыеОперацииСобытия.Поддерживается(числовойТип);
        bool отдельнаяКонстанта = числовой && числовойТип != typeof(int) && числовойТип != typeof(float)
            && числовойТип != typeof(Число) && числовойТип != typeof(Дробное);
        int аргументы = 0;
        if (значенияДляВысоты != null)
            foreach (var значение in значенияДляВысоты)
            {
                if (!отдельнаяКонстанта && Событие.ПолеДляТипа(значение.тип) == Событие.ТипПоля.Нет && !Событие.ТолькоИзИсточника(значение.тип)
                    || аргументы >= максимумПараметров) break;
                аргументы++;
            }
        float высота = (EditorGUIUtility.singleLineHeight + 2f) * (3 + аргументы
            + (ПодписиЛогикиСобытия.ДоступнаяШирина(property) < 360 ? 1 : 0));
        if (!найдено && (!string.IsNullOrEmpty(событие.компонент) || !string.IsNullOrEmpty(событие.сигнатура)))
            высота += 2 * (EditorGUIUtility.singleLineHeight + 2f);
        if (найдено)
        {
            if (числовой && (выбор.член is FieldInfo || выбор.член is PropertyInfo п && п.GetGetMethod(false) != null))
                высота += EditorGUIUtility.singleLineHeight + 2f;
            var значения = Значения(выбор.член);
            for (int i = 0; i < аргументы; i++)
            {
                высота += ВысотаАргумента(property, i, значения[i].подпись);
                if (((отдельнаяКонстанта ? ОшибкаЧисловойКонстанты(property, числовойТип) : null)
                    ?? ОшибкаАргумента(property, i, отдельнаяКонстанта ? typeof(float) : значения[i].тип)) != null)
                    высота += 2 * (EditorGUIUtility.singleLineHeight + 2f);
            }
        }
        SerializedProperty логика = property.FindPropertyRelative("логика");
        int режим = РежимЛогики(логика);
        if (режим != 0)
        {
            var условие = логика.FindPropertyRelative("условие");
            высота += УсловиеСобытияDrawer.ВысотаПриШирине(условие,
                ПодписиЛогикиСобытия.ДоступнаяШирина(property)) + 2;
        }
        if (режим == 2) высота += ВысотаПоля(логика.FindPropertyRelative("далее")) + ВысотаПоля(логика.FindPropertyRelative("иначе"));
        return высота;
    }
}
#endif
