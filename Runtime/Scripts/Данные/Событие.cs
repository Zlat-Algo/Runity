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
    public void Вызвать(GameObject другой)
    {
        if (события == null) return;
        foreach (Событие событие in события) событие.Вызвать(другой);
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
            if (typeof(Компонент).IsAssignableFrom(родитель))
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
            .Where(т => т.IsPublic && !т.IsAbstract && !т.IsGenericType && МожетБытьНаОбъекте(т)).OrderBy(т => т.Name))
        {
            string раздел = тип.Namespace == null ? тип.Name : тип.FullName;
            поТипам.AddRange(ВариантыТипа(раздел, null, тип, null, тип));
            поТипам.AddRange(ВариантыТипа(раздел, null, typeof(ДействияКомпонента), null, тип));
        }
        return поТипам;
    }

    // Компоненты Runity и свои скрипты пользователя, но не внутренности Unity и пакетов
    static bool МожетБытьНаОбъекте(Type тип)
    {
        string сборка = тип.Assembly.GetName().Name;
        return !сборка.StartsWith("Unity") && !сборка.StartsWith("System")
            && !сборка.StartsWith("Microsoft") && сборка != "mscorlib";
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
                        && (поле.IsPublic || !текущий.Assembly.GetName().Name.StartsWith("Unity", StringComparison.Ordinal)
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
    public void Вызвать(GameObject другой)
    {
        if (string.IsNullOrEmpty(компонент) && string.IsNullOrEmpty(сигнатура)) return;
        if (поИмени && !сДругим)
        {
            GameObject найденный = НайтиПоИмени(имяОбъекта);
            if (найденный != null) ВызватьНа(найденный, true);
            else Предупредить(null, $"Событие ищет объект «{имяОбъекта}», а его нет на сцене (или он выключен)");
            return;
        }
        if (!сДругим)
        {
            ВызватьНа(объект, false);
            return;
        }
        if (другой == null) return;
        for (Transform часть = другой.transform; часть != null; часть = часть.parent)
        {
            if (НайтиНа(часть.gameObject, true, out Вариант действие, out string ошибка))
            {
                Выполнить(действие.цель, действие.член, часть.gameObject);
                return;
            }
            if (ошибка != null)
            {
                Предупредить(часть.gameObject, ошибка);
                return;
            }
        }
    }

    static readonly Dictionary<string, GameObject> поИменам = new Dictionary<string, GameObject>();

    static GameObject НайтиПоИмени(string имя)
    {
        if (string.IsNullOrEmpty(имя)) return null;
        if (поИменам.TryGetValue(имя, out GameObject найденный) && найденный != null && найденный.name == имя && найденный.activeInHierarchy) return найденный;
        найденный = GameObject.Find(имя);
        if (поИменам.Count >= ПределКэша) поИменам.Clear();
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
                if ((динамическая || string.IsNullOrEmpty(сигнатура)) && сохранённое.владелец != null
                    && где.GetComponents(сохранённое.типЦели).Count(к => к != null && к.GetType() == сохранённое.типЦели) != 1)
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
        if (сДругим && промахи.TryGetValue(ключ, out var промах) && Time.unscaledTime - промах.время < 1)
        {
            ошибка = промах.ошибка;
            return false;
        }
        if (!ПопробоватьНайти(где, динамическая, out действие, out ошибка))
        {
            if (сДругим)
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

    void ВызватьНа(GameObject объект, bool динамическая)
    {
        if (объект == null) return;
        if (НайтиНа(объект, динамическая, out Вариант действие, out string ошибка))
            Выполнить(действие.цель, действие.член, объект);
        else if (ошибка != null) Предупредить(объект, ошибка);
        else Предупредить(объект, $"Не удалось найти выбранное действие: {компонент}");
    }

    void Выполнить(object цель, MemberInfo член, GameObject объект)
    {
        {
            try
            {
                if (член is PropertyInfo свойство)
                {
                    свойство.SetValue(свойство.SetMethod.IsStatic ? null : цель, ЗначениеДляТипа(свойство.PropertyType, 0));
                }
                else if (член is MethodInfo method)
                {
                    ParameterInfo[] parameters = method.GetParameters();
                    object[] values = new object[parameters.Length];
                    for (int i = 0; i < parameters.Length; i++)
                        values[i] = ЗначениеДляТипа(parameters[i].ParameterType, i);

                    method.Invoke(method.IsStatic ? null : цель, values);
                }
            }
            catch (TargetInvocationException e)
            {
                Debug.LogException(e.InnerException ?? e, объект);
            }
            catch (Exception e)
            {
                Debug.LogException(e, объект);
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
    // Один drawer рисует все События из списка (например, в Читере), поэтому у каждого свой ReorderableList
    private readonly Dictionary<string, ReorderableList> lists = new Dictionary<string, ReorderableList>();

    private ReorderableList Init(SerializedProperty property, GUIContent label)
    {
        if (lists.TryGetValue(property.propertyPath, out ReorderableList существующий) &&
            существующий.serializedProperty.serializedObject == property.serializedObject)
            return существующий;

        var items = property.FindPropertyRelative("события");

        ReorderableList list = new ReorderableList(
            property.serializedObject,
            items,
            true, true, true, true
        );

        GUIContent заголовок = new GUIContent(label.text, label.tooltip);
        list.drawHeaderCallback = rect => EditorGUI.LabelField(rect, заголовок);
        list.onAddCallback = список =>
        {
            int индекс = items.arraySize;
            items.arraySize++;
            SerializedProperty новый = items.GetArrayElementAtIndex(индекс);
            СобытиеDrawer.ОчиститьДействие(новый);
            новый.FindPropertyRelative("объект").objectReferenceValue = null;
            новый.FindPropertyRelative("сДругим").boolValue = false;
            новый.FindPropertyRelative("поИмени").boolValue = false;
            новый.FindPropertyRelative("имяОбъекта").stringValue = "";
            список.index = индекс;
        };

        list.elementHeightCallback = index =>
        {
            SerializedProperty element =
                items.GetArrayElementAtIndex(index);

            return EditorGUI.GetPropertyHeight(element, true) + 4f;
        };

        list.drawElementCallback = (rect, index, active, focused) =>
        {
            SerializedProperty element =
                items.GetArrayElementAtIndex(index);

            rect.y += 2f;
            rect.height = EditorGUI.GetPropertyHeight(element, true);

            EditorGUI.PropertyField(
                rect,
                element,
                GUIContent.none,
                true
            );
        };

        lists[property.propertyPath] = list;
        return list;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        if (property.serializedObject.isEditingMultipleObjects)
        {
            EditorGUI.HelpBox(position, "События редактируются по одному объекту. Выберите один объект.", MessageType.Info);
            return;
        }
        Init(property, label).DoList(position);
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        if (property.serializedObject.isEditingMultipleObjects) return EditorGUIUtility.singleLineHeight * 2 + 6;
        return Init(property, label).GetHeight();
    }
}


[CustomPropertyDrawer(typeof(Событие))]
internal class СобытиеDrawer : PropertyDrawer
{
    const int максимумПараметров = 5;

    // Значения общих полей хранятся отдельно для каждой позиции аргумента.
    static void НарисоватьЗначение(Rect rect, SerializedProperty поле, Type тип, string подпись)
    {
        if (Событие.ПолеДляТипа(тип) == Событие.ТипПоля._Object)
            EditorGUI.ObjectField(rect, поле, тип, new GUIContent(подпись));
        else
            EditorGUI.PropertyField(rect, поле, new GUIContent(подпись));
    }

    // Что нужно заполнить у выбранного варианта: тип и подпись каждого значения
    static List<(Type тип, string подпись)> Значения(MemberInfo член)
    {
        List<(Type, string)> значения = new List<(Type, string)>();
        if (член is PropertyInfo свойство) значения.Add((свойство.PropertyType, "Значение"));
        else if (член is MethodInfo метод)
            foreach (ParameterInfo параметр in метод.GetParameters().Take(максимумПараметров))
                значения.Add((параметр.ParameterType, параметр.Name));
        return значения;
    }

    // Варианты запоминаются ненадолго: инспектор перерисовывается много раз в секунду, а перебор всех членов всех компонентов дорогой
    static readonly Dictionary<GameObject, (double время, List<Событие.Вариант> варианты)> запомненные = new Dictionary<GameObject, (double, List<Событие.Вариант>)>();

    static List<Событие.Вариант> Варианты(GameObject объект)
    {
        double сейчас = EditorApplication.timeSinceStartup;
        if (запомненные.TryGetValue(объект, out var запись) && сейчас - запись.время < 1) return запись.варианты;
        if (запомненные.Count > 200) запомненные.Clear();
        List<Событие.Вариант> варианты = Событие.Варианты(объект).ToList();
        запомненные[объект] = (сейчас, варианты);
        return варианты;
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
        string сборка = член.DeclaringType.Assembly.GetName().Name;
        return сборка.StartsWith("Unity") ? готовое : готовое.Substring("Unity/".Length);
    }

    // Категория определяется каталогом, а отображаемое имя может содержать /.
    // Сигнатуру варианта для сохранённых событий оставляем без изменений.
    static GUIContent Пункт(Событие.Вариант вариант)
    {
        string путь = ПоРусскиДля(вариант.название, вариант.член);
        int граница = путь.LastIndexOf('/');
        string раздел = граница < 0 ? "" : путь.Substring(0, граница + 1);
        string лист = путь.Substring(граница + 1).TrimStart();
        string имя = вариант.член.Name.TrimStart('_');
        GUIContent подпись = ПолитикаИнспектора.Подпись(вариант.типЦели, имя, ObjectNames.NicifyVariableName(имя), null);
        if (вариант.член is PropertyInfo)
        {
            int пробел = лист.IndexOf(' ');
            if (пробел >= 0) лист = лист.Substring(0, пробел) + " " + подпись.text;
            else лист = подпись.text;
        }
        else
        {
            int аргументы = лист.IndexOf(" (", StringComparison.Ordinal);
            лист = подпись.text + (аргументы < 0 ? "" : лист.Substring(аргументы));
        }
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
            if (найденное != null) подпись = найденное.GetCustomAttribute<КтоКоснулсяAttribute>()?.подпись;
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

    static List<Событие.Вариант> ПолучитьВарианты(Событие событие)
    {
        if (событие.сДругим) return Событие.ВариантыПоТипам();
        if (событие.поИмени)
        {
            // Каталог доступен и для ещё не созданного объекта. Для старых привязок
            // добавляем действия найденного объекта, включая компоненты Unity.
            List<Событие.Вариант> список = new List<Событие.Вариант>(Событие.ВариантыПоТипам());
            GameObject найденный = string.IsNullOrEmpty(событие.имяОбъекта) ? null : GameObject.Find(событие.имяОбъекта);
            if (найденный != null)
                foreach (Событие.Вариант вариант in Варианты(найденный))
                    if (!список.Any(в => в.типЦели == вариант.типЦели && Событие.Подпись(в) == Событие.Подпись(вариант)))
                        список.Add(вариант);
            return список;
        }
        return событие.объект != null ? Варианты(событие.объект) : null;
    }

    static bool НайтиВыбор(Событие событие, List<Событие.Вариант> варианты, out Событие.Вариант выбор)
    {
        выбор = default;
        if (string.IsNullOrEmpty(событие.компонент) && string.IsNullOrEmpty(событие.сигнатура)) return false;
        bool динамическое = событие.сДругим || событие.поИмени;
        if (!динамическое)
            return событие.ПопробоватьНайти(событие.объект, false, out выбор, out _, варианты);
        int найдено = 0;
        foreach (Событие.Вариант вариант in варианты)
            if (событие.Подходит(вариант, true)) { выбор = вариант; найдено++; }
        return найдено == 1;
    }

    static bool ТотЖеВариант(Событие.Вариант а, Событие.Вариант б, bool динамическое) =>
        а.типЦели == б.типЦели && Событие.Подпись(а) == Событие.Подпись(б)
        && (динамическое || а.владелец == б.владелец);

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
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
        Rect Строка() => new Rect(position.x, position.y + строка++ * высота, position.width, EditorGUIUtility.singleLineHeight);

        string подписьДругого = ПодписьДругого(property);
        string[] кому = подписьДругого != null
            ? new[] { "Указанному объекту", "Объекту по имени", подписьДругого }
            : new[] { "Указанному объекту", "Объекту по имени" };
        int было = подписьДругого != null && сДругимProp.boolValue ? 2 : поИмениProp.boolValue ? 1 : 0;
        int стало = EditorGUI.Popup(Строка(), new GUIContent("Кому", "Как найти объект для действия"), было, кому.Select(имя => new GUIContent(имя)).ToArray());
        if (стало != было)
        {
            сДругимProp.boolValue = стало == 2;
            поИмениProp.boolValue = стало == 1;
            ОчиститьДействие(property);
        }
        if (стало == 2)
            EditorGUI.LabelField(Строка(), "Объект", подписьДругого + " появится в игре");
        else if (стало == 1)
            имяProp.stringValue = EditorGUI.TextField(Строка(), new GUIContent("Имя объекта", "Точное имя активного объекта во время игры"), имяProp.stringValue);
        else
        {
            EditorGUI.BeginChangeCheck();
            EditorGUI.PropertyField(Строка(), objProp, new GUIContent("Объект"));
            if (EditorGUI.EndChangeCheck()) ОчиститьДействие(property);
        }

        Событие событие = Прочитать(property);
        bool динамическое = событие.сДругим || событие.поИмени;
        List<Событие.Вариант> все = ПолучитьВарианты(событие);
        List<Событие.Вариант> варианты = все?.Where(Событие.ВидноВСписке).ToList() ?? new List<Событие.Вариант>();
        Событие.Вариант выбор = default;
        bool найдено = все != null && НайтиВыбор(событие, все, out выбор);
        int индекс = найдено ? варианты.FindIndex(в => ТотЖеВариант(в, выбор, динамическое)) : -1;
        bool естьДействие = !string.IsNullOrEmpty(событие.компонент) || !string.IsNullOrEmpty(событие.сигнатура);
        string первый = естьДействие && индекс < 0
            ? найдено ? "Служебное действие" : "Действие недоступно или неоднозначно"
            : "— Нет действия —";
        GUIContent[] названия = new[] { new GUIContent(первый) }.Concat(варианты.Select(Пункт)).ToArray();
        Rect строкаДействия = Строка();
        Rect кнопка = new Rect(строкаДействия.xMax - 23, строкаДействия.y, 23, строкаДействия.height);
        if (естьДействие) строкаДействия.width -= 25;
        EditorGUI.BeginDisabledGroup(все == null);
        EditorGUI.BeginChangeCheck();
        int новый = EditorGUI.Popup(строкаДействия, new GUIContent("Действие"), индекс + 1, названия);
        if (EditorGUI.EndChangeCheck())
        {
            if (новый == 0) ОчиститьДействие(property);
            else ВыбратьДействие(property, варианты[новый - 1], динамическое);
            найдено = false;
        }
        EditorGUI.EndDisabledGroup();
        if (естьДействие && GUI.Button(кнопка, new GUIContent("×", "Очистить действие и его аргументы")))
        {
            ОчиститьДействие(property);
            найдено = false;
        }

        if (найдено)
        {
            foreach (var значение in Значения(выбор.член))
            {
                int i = строка - 3;
                Событие.ТипПоля тип = Событие.ПолеДляТипа(значение.тип);
                if (тип == Событие.ТипПоля.Нет || i >= максимумПараметров) break;
                SerializedProperty поле = property.FindPropertyRelative(тип + (i == 0 ? "" : i.ToString()));
                НарисоватьЗначение(Строка(), поле, значение.тип, значение.подпись);
            }
        }
        EditorGUI.EndProperty();
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        if (property.serializedObject.isEditingMultipleObjects) return EditorGUIUtility.singleLineHeight * 2 + 6;
        Событие событие = Прочитать(property);
        List<Событие.Вариант> варианты = ПолучитьВарианты(событие);
        int аргументы = варианты != null && НайтиВыбор(событие, варианты, out Событие.Вариант выбор)
            ? Значения(выбор.член).Count : 0;
        return (EditorGUIUtility.singleLineHeight + 2f) * (3 + аргументы);
    }
}
#endif
