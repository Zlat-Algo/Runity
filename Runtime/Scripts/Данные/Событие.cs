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
public struct Событие
{
    public GameObject объект;
    public string компонент;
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
        тип == typeof(string) || тип == typeof(Строка) || тип == typeof(int) || тип == typeof(Число) || тип == typeof(bool) || тип == typeof(Флажок)
        || тип == typeof(float) || тип == typeof(Дробное) || тип == typeof(Color) || тип == typeof(Цвет) || тип == typeof(Vector2) || тип == typeof(Направление2D)
        || тип == typeof(Vector3) || тип == typeof(Направление3D) || тип == typeof(Трансформация) || typeof(UnityEngine.Object).IsAssignableFrom(тип);

#if UNITY_EDITOR
    static List<Вариант> поТипам;

    // Для «другого» объекта, которого ещё нет: действия всех компонентов Runity и своих скриптов, которые могут на нём оказаться
    internal static List<Вариант> ВариантыПоТипам()
    {
        if (поТипам != null) return поТипам;
        поТипам = new List<Вариант>();
        поТипам.AddRange(ВариантыТипа("Объект", null, typeof(ДействияОбъекта)));
        foreach (Type тип in UnityEditor.TypeCache.GetTypesDerivedFrom<MonoBehaviour>()
            .Where(т => т.IsPublic && !т.IsAbstract && !т.IsGenericType && МожетБытьНаОбъекте(т)).OrderBy(т => т.Name))
        {
            поТипам.AddRange(ВариантыТипа(тип.Name, null, тип));
            поТипам.AddRange(ВариантыТипа(тип.Name, null, typeof(ДействияКомпонента)));
        }
        return поТипам;
    }

    // Компоненты Runity и свои скрипты пользователя, но не внутренности Unity и пакетов
    static bool МожетБытьНаОбъекте(Type тип)
    {
        string сборка = тип.Assembly.GetName().Name;
        if (сборка.StartsWith("com.zlatalgo.runity")) return true;
        return тип.Namespace == null && !сборка.StartsWith("Unity") && !сборка.StartsWith("Runity.");
    }
#endif

    static string Префикс(string имя) => ((Строка)имя).кириллица ? "" : "_/";

    static IEnumerable<Вариант> ВариантыТипа(string раздел, object цель, Type тип)
    {
        foreach (PropertyInfo свойство in СвойстваТипа(тип))
        {
            if (свойство.GetSetMethod(false) == null || свойство.GetIndexParameters().Length > 0) continue;
            yield return new Вариант { название = $"{Префикс(свойство.Name)}{раздел}/ {свойство.PropertyType.Name} {свойство.Name}", цель = цель, член = свойство };
        }

        foreach (MethodInfo метод in МетодыТипа(тип))
        {
            string аргументы = string.Join(", ", метод.GetParameters().Select(п => $"{п.ParameterType.Name} {п.Name}"));
            yield return new Вариант { название = $"{Префикс(метод.Name)}{раздел}/ {метод.Name} ({аргументы})", цель = цель, член = метод };
        }
    }

    internal static IEnumerable<Вариант> Варианты(GameObject объект)
    {
        foreach (Вариант вариант in ВариантыТипа("Объект", new ДействияОбъекта(объект), typeof(ДействияОбъекта)))
            yield return вариант;

        // Одинаковые компоненты различаются номером: «Спавнер», «Спавнер 2», «Спавнер 3»
        Dictionary<Type, int> сколькоТакихБыло = new Dictionary<Type, int>();
        foreach (Component компонент in объект.GetComponents<Component>())
        {
            if (компонент == null) continue;

            Type тип = компонент.GetType();
            сколькоТакихБыло.TryGetValue(тип, out int номер);
            сколькоТакихБыло[тип] = ++номер;
            string раздел = номер == 1 ? тип.Name : $"{тип.Name} {номер}";

            foreach (Вариант вариант in ВариантыТипа(раздел, компонент, тип))
                yield return вариант;

            if (компонент is Behaviour || компонент is Renderer || компонент is Collider)
            {
                foreach (Вариант вариант in ВариантыТипа(раздел, new ДействияКомпонента(компонент), typeof(ДействияКомпонента)))
                    yield return вариант;
            }
        }
    }

    // Найденное действие запоминается: перебирать все члены всех компонентов объекта при каждом вызове слишком долго,
    // а события вроде «Пока видит» срабатывают каждый кадр
    static readonly Dictionary<(GameObject, string), (object цель, MemberInfo член, UnityEngine.Object живой)> найденные =
        new Dictionary<(GameObject, string), (object, MemberInfo, UnityEngine.Object)>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ПодготовитьКэш()
    {
        найденные.Clear();
        безДействия.Clear();
        поИменам.Clear();
        UnityEngine.SceneManagement.SceneManager.sceneUnloaded -= ПриВыгрузкеСцены;
        UnityEngine.SceneManagement.SceneManager.sceneUnloaded += ПриВыгрузкеСцены;
    }

    // Объекты выгруженной сцены больше не понадобятся
    static void ПриВыгрузкеСцены(UnityEngine.SceneManagement.Scene сцена) { найденные.Clear(); безДействия.Clear(); поИменам.Clear(); }

    public void Вызвать() => Вызвать(null);

    /// <summary>
    /// Выполняет действие. Если оно выбрано для «другого» (того, кого коснулись), выполняется на нём или на его родителе,
    /// у которого есть нужный компонент. Если такого компонента нет (например, монеты коснулся не игрок), ничего не происходит
    /// </summary>
    public void Вызвать(GameObject другой)
    {
        if (поИмени && !сДругим)
        {
            GameObject найденный = НайтиПоИмени(имяОбъекта);
            if (найденный != null) ВызватьНа(найденный);
            else Debug.LogWarning($"Событие ищет объект «{имяОбъекта}», а его нет на сцене (или он выключен)");
            return;
        }
        if (!сДругим)
        {
            ВызватьНа(объект);
            return;
        }
        if (другой == null || string.IsNullOrEmpty(компонент)) return;
        for (Transform часть = другой.transform; часть != null; часть = часть.parent)
        {
            if (!ЕстьДействие(часть.gameObject)) continue;
            ВызватьНа(часть.gameObject);
            return;
        }
    }

    // Где нужного действия не нашлось, ищем снова не раньше чем через секунду: события вроде «Пока продолжается столкновение»
    // срабатывают каждый кадр, а перебор всех компонентов дорогой
    static readonly Dictionary<(GameObject, string), float> безДействия = new Dictionary<(GameObject, string), float>();

    static readonly Dictionary<string, GameObject> поИменам = new Dictionary<string, GameObject>();

    static GameObject НайтиПоИмени(string имя)
    {
        if (string.IsNullOrEmpty(имя)) return null;
        if (поИменам.TryGetValue(имя, out GameObject найденный) && найденный != null && найденный.name == имя) return найденный;
        найденный = GameObject.Find(имя);
        поИменам[имя] = найденный;
        return найденный;
    }

    bool ЕстьДействие(GameObject где)
    {
        var ключ = (где, компонент);
        if (найденные.TryGetValue(ключ, out var найденное) && найденное.живой != null) return true;
        if (безДействия.TryGetValue(ключ, out float когда) && Time.unscaledTime - когда < 1) return false;
        foreach (Вариант вариант in Варианты(где))
            if (вариант.название == компонент) { безДействия.Remove(ключ); return true; }
        if (безДействия.Count > 1000) безДействия.Clear();
        безДействия[ключ] = Time.unscaledTime;
        return false;
    }

    void ВызватьНа(GameObject объект)
    {
        if (объект == null || string.IsNullOrEmpty(компонент))
            return;

        var ключ = (объект, компонент);
        // Компонент могли удалить: тогда действие ищется заново
        if (!найденные.TryGetValue(ключ, out var найденное) || найденное.живой == null)
        {
            найденное = default;
            foreach (Вариант вариант in Варианты(объект))
            {
                if (вариант.название != компонент) continue;
                UnityEngine.Object живой = вариант.цель as UnityEngine.Object;
                if (живой == null)
                    живой = вариант.цель is ДействияКомпонента действия ? действия.цельДействий : объект;
                найденное = (вариант.цель, вариант.член, живой);
                break;
            }

            if (найденное.член == null)
            {
                найденные.Remove(ключ);
                Debug.LogWarning($"Не удалось найти выбранный метод или свойство: {компонент}", объект);
                return;
            }
            найденные[ключ] = найденное;
        }

        Выполнить(найденное.цель, найденное.член, объект);
    }

    void Выполнить(object цель, MemberInfo член, GameObject объект)
    {
        {
            try
            {
                if (член is PropertyInfo свойство)
                {
                    свойство.SetValue(цель, GetPropertyValue(свойство.PropertyType));
                }
                else if (член is MethodInfo method)
                {
                    ParameterInfo[] parameters = method.GetParameters();
                    object[] values = new object[parameters.Length];

                    for (int i = 0; i < parameters.Length; i++)
                    {
                        Type parameterType = parameters[i].ParameterType;
                        string suffix = i == 0 ? "" : i.ToString();

                        if (parameterType == typeof(string) || parameterType == typeof(Строка))
                            values[i] = GetFieldValue<string>("_string" + suffix);
                        else if (parameterType == typeof(int) || parameterType == typeof(Число))
                            values[i] = GetFieldValue<int>("_int" + suffix);
                        else if (parameterType == typeof(bool) || parameterType == typeof(Флажок))
                            values[i] = GetFieldValue<bool>("_bool" + suffix);
                        else if (parameterType == typeof(float) || parameterType == typeof(Дробное))
                            values[i] = GetFieldValue<float>("_float" + suffix);
                        else if (parameterType == typeof(Color) || parameterType == typeof(Цвет))
                            values[i] = GetFieldValue<Color>("_Color" + suffix);
                        else if (parameterType == typeof(Vector2) || parameterType == typeof(Направление2D))
                            values[i] = GetFieldValue<Vector2>("_Vector2" + suffix);
                        else if (parameterType == typeof(Vector3) || parameterType == typeof(Направление3D))
                            values[i] = GetFieldValue<Vector3>("_Vector3" + suffix);
                        else if (parameterType == typeof(Sprite) || parameterType == typeof(Спрайт))
                            values[i] = GetFieldValue<Sprite>("_Sprite" + suffix);
                        else if (parameterType == typeof(GameObject) || parameterType == typeof(Объект))
                            values[i] = GetFieldValue<GameObject>("_GameObject" + suffix);
                        else if (parameterType == typeof(Transform))
                            values[i] = GetFieldValue<Transform>("_Transform" + suffix);
                        else if (parameterType == typeof(Трансформация))
                            values[i] = (Трансформация)GetFieldValue<Transform>("_Transform" + suffix);
                        else if (typeof(UnityEngine.Object).IsAssignableFrom(parameterType))
                            values[i] = GetFieldValue<UnityEngine.Object>("_Object" + suffix);
                        else
                            throw new NotSupportedException($"Тип аргумента не поддерживается: {parameterType.Name}");

                        values[i] = ПреобразоватьВТипRunity(values[i], parameterType);
                    }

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
        return value;
    }

    private T GetFieldValue<T>(string fieldName)
    {
        FieldInfo field = typeof(Событие).GetField(
            fieldName,
            BindingFlags.Instance | BindingFlags.Public);

        if (field == null)
            throw new MissingFieldException(typeof(Событие).Name, fieldName);

        return (T)field.GetValue(this);
    }

    private object GetPropertyValue(Type type)
    {
        if (type == typeof(string))
            return _string;
        if (type == typeof(Строка))
            return (Строка)_string;
        if (type == typeof(int))
            return _int;
        if (type == typeof(Число))
            return (Число)_int;
        if (type == typeof(bool))
            return _bool;
        if (type == typeof(Флажок))
            return (Флажок)_bool;
        if (type == typeof(float))
            return _float;
        if (type == typeof(Дробное))
            return (Дробное)_float;
        if (type == typeof(Color))
            return _Color;
        if (type == typeof(Цвет))
            return (Цвет)_Color;
        if (type == typeof(Vector2))
            return _Vector2;
        if (type == typeof(Направление2D))
            return (Направление2D)_Vector2;
        if (type == typeof(Vector3))
            return _Vector3;
        if (type == typeof(Направление3D))
            return (Направление3D)_Vector3;
        if (type == typeof(Sprite))
            return _Sprite;
        if (type == typeof(Спрайт))
            return (Спрайт)_Sprite;
        if (type == typeof(GameObject))
            return _GameObject;
        if (type == typeof(Объект))
            return (Объект)_GameObject;
        if (type == typeof(Transform))
            return _Transform;
        if (type == typeof(Трансформация))
            return (Трансформация)_Transform;
        if (typeof(UnityEngine.Object).IsAssignableFrom(type))
            return _Object;

        throw new NotSupportedException($"Тип свойства не поддерживается: {type.Name}");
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
        Init(property, label).DoList(position);
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        return Init(property, label).GetHeight();
    }
}


[CustomPropertyDrawer(typeof(Событие))]
internal class СобытиеDrawer : PropertyDrawer
{
    const int максимумПараметров = 5;

    enum FieldType { unknow, _string, _int, _bool, _float, _Color, _Object, _Vector2, _Vector3, _Sprite, _GameObject, _Transform }

    FieldType GetFieldType(Type type)
    {
        if (type == typeof(string) || type == typeof(Строка)) return FieldType._string;
        if (type == typeof(int) || type == typeof(Число)) return FieldType._int;
        if (type == typeof(bool) || type == typeof(Флажок)) return FieldType._bool;
        if (type == typeof(float) || type == typeof(Дробное)) return FieldType._float;
        if (type == typeof(Color) || type == typeof(Цвет)) return FieldType._Color;
        if (type == typeof(Vector2) || type == typeof(Направление2D)) return FieldType._Vector2;
        if (type == typeof(Vector3) || type == typeof(Направление3D)) return FieldType._Vector3;
        if (type == typeof(Sprite) || type == typeof(Спрайт)) return FieldType._Sprite;
        if (type == typeof(GameObject) || type == typeof(Объект)) return FieldType._GameObject;
        if (type == typeof(Transform) || type == typeof(Трансформация)) return FieldType._Transform;
        if (typeof(UnityEngine.Object).IsAssignableFrom(type)) return FieldType._Object;
        return FieldType.unknow;
    }

    // Звук, плитка, материал и т.п. хранятся в общем поле _Object, но выбирать можно только подходящий тип
    void НарисоватьЗначение(Rect rect, SerializedProperty infoProp, FieldType fieldType, Type type, string title)
    {
        if (fieldType == FieldType._Object)
            EditorGUI.ObjectField(rect, infoProp, type, new GUIContent(title));
        else
            EditorGUI.PropertyField(rect, infoProp, new GUIContent(title));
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

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);

        SerializedProperty objProp = property.FindPropertyRelative("объект");
        SerializedProperty compProp = property.FindPropertyRelative("компонент");
        SerializedProperty сДругимProp = property.FindPropertyRelative("сДругим");
        SerializedProperty поИмениProp = property.FindPropertyRelative("поИмени");
        SerializedProperty имяProp = property.FindPropertyRelative("имяОбъекта");

        float singleLineHeight = EditorGUIUtility.singleLineHeight;
        float spacing = 2f;
        int строка = 0;

        Rect GetRect(int i) => new Rect(position.x, position.y + i * (singleLineHeight + spacing), position.width, singleLineHeight);

        // Событие, которое знает «другого» (кто вошёл, в кого попали), может делать что-то и с ним
        // «Объекту по имени» - для префабов: объект сцены нельзя указать в префабе, а найти по имени во время игры можно
        string подписьДругого = ПодписьДругого(property);
        string[] кому = подписьДругого != null
            ? new[] { "Указанному объекту", "Объекту по имени", подписьДругого }
            : new[] { "Указанному объекту", "Объекту по имени" };
        int было = подписьДругого != null && сДругимProp.boolValue ? 2 : поИмениProp.boolValue ? 1 : 0;
        int стало = EditorGUI.Popup(GetRect(строка++), "  Кому", было, кому);
        if (стало != было)
        {
            сДругимProp.boolValue = стало == 2;
            поИмениProp.boolValue = стало == 1;
            compProp.stringValue = "";
        }
        bool сДругим = подписьДругого != null && сДругимProp.boolValue;
        bool поИмени = !сДругим && поИмениProp.boolValue;

        List<Событие.Вариант> все = null;
        if (сДругим)
        {
            // Самого объекта ещё нет (он станет известен во время игры), поэтому в списке - действия всех компонентов, которые могут на нём оказаться
            EditorGUI.LabelField(GetRect(строка++), "  Объект", подписьДругого + " - станет известен в игре");
            все = Событие.ВариантыПоТипам();
        }
        else if (поИмени)
        {
            имяProp.stringValue = EditorGUI.TextField(GetRect(строка++), new GUIContent("  Имя объекта", "Объект с таким именем найдётся во время игры"), имяProp.stringValue);
            // Если такой объект уже есть на открытой сцене, в списке - его действия, иначе - действия всех компонентов
            GameObject найденный = string.IsNullOrEmpty(имяProp.stringValue) ? null : GameObject.Find(имяProp.stringValue);
            все = найденный != null ? Варианты(найденный) : Событие.ВариантыПоТипам();
        }
        else
        {
            EditorGUI.PropertyField(GetRect(строка++), objProp, new GUIContent("  Объект"));
            GameObject go = ВыбранныйОбъект(property);
            if (go != null) все = Варианты(go);
        }

        if (все != null)
        {
            List<Событие.Вариант> варианты = все.Where(Событие.ВидноВСписке).ToList();
            string выбрано = compProp.stringValue;
            int найдено = варианты.FindIndex(в => в.название == выбрано);
            // Выбранное раньше служебное действие остаётся в списке, а пропавшее (компонент удалили, метод переименовали) не подменяется первым попавшимся
            string первый = "— выберите действие —";
            Событие.Вариант? особый = null;
            if (найдено < 0 && !string.IsNullOrEmpty(выбрано))
            {
                int служебный = все.FindIndex(в => в.название == выбрано);
                if (служебный >= 0) { особый = все[служебный]; первый = "(служебное) " + выбрано.Replace("/", " \u2215"); }
                else первый = "⚠ Не найдено: " + выбрано.Replace("/", " \u2215");
            }
            string[] названия = new[] { первый }.Concat(варианты.Select(в => ПоРусскиДля(в.название, в.член))).ToArray();
            int selectedIndex = найдено >= 0 ? найдено + 1 : 0;

            Color былЦвет = GUI.color;
            if (найдено < 0 && особый == null && !string.IsNullOrEmpty(выбрано)) GUI.color = new Color(1, 0.6f, 0.5f);
            int newIndex = EditorGUI.Popup(GetRect(строка++), "  Действие", selectedIndex, названия);
            GUI.color = былЦвет;
            if (newIndex > 0) compProp.stringValue = варианты[newIndex - 1].название;

            MemberInfo член = newIndex > 0 ? варианты[newIndex - 1].член : особый?.член;
            List<(Type тип, string подпись)> значения = член != null ? Значения(член) : new List<(Type, string)>();
            for (int i = 0; i < значения.Count; i++)
            {
                FieldType fieldType = GetFieldType(значения[i].тип);
                if (fieldType == FieldType.unknow)
                {
                    EditorGUI.LabelField(GetRect(строка + i), new GUIContent($"  {значения[i].подпись} (неизвестный тип)"));
                    continue;
                }

                SerializedProperty infoProp = property.FindPropertyRelative(fieldType.ToString() + (i > 0 ? i.ToString() : ""));
                НарисоватьЗначение(GetRect(строка + i), infoProp, fieldType, значения[i].тип, "  " + значения[i].подпись);
            }
        }
        else
        {
            // Действие не стирается: объект могли случайно очистить, и выбранное действие вернётся вместе с ним
            string было2 = compProp.stringValue;
            EditorGUI.BeginDisabledGroup(true);
            EditorGUI.Popup(GetRect(строка), "  Действие", 0, new string[] { string.IsNullOrEmpty(было2) ? "Сначала выберите объект" : "⚠ Объект не указан: " + было2.Replace("/", " \u2215") });
            EditorGUI.EndDisabledGroup();
        }

        EditorGUI.EndProperty();
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        int argumentCount = 0;
        string подписьДругого = ПодписьДругого(property);
        bool сДругим = подписьДругого != null && property.FindPropertyRelative("сДругим").boolValue;
        string выбранный = property.FindPropertyRelative("компонент").stringValue;
        bool поИмени = !сДругим && property.FindPropertyRelative("поИмени").boolValue;
        List<Событие.Вариант> все = null;
        if (сДругим) все = Событие.ВариантыПоТипам();
        else if (поИмени)
        {
            string имя = property.FindPropertyRelative("имяОбъекта").stringValue;
            GameObject найденный = string.IsNullOrEmpty(имя) ? null : GameObject.Find(имя);
            все = найденный != null ? Варианты(найденный) : Событие.ВариантыПоТипам();
        }
        else
        {
            GameObject go = ВыбранныйОбъект(property);
            if (go != null) все = Варианты(go);
        }

        if (все != null && !string.IsNullOrEmpty(выбранный))
        {
            foreach (Событие.Вариант вариант in все)
            {
                if (вариант.название != выбранный) continue;
                argumentCount = Значения(вариант.член).Count;
                break;
            }
        }

        return (EditorGUIUtility.singleLineHeight + 2f) * (3 + argumentCount);
    }
}
#endif
