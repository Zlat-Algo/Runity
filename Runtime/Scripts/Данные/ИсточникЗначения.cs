using System;
using System.Linq;
using System.Reflection;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>Результат чтения источника значения.</summary>
public enum СостояниеИсточника { НеВыбран, Недоступен, ОшибкаЧтения, ПустоеЗначение, Доступен }

/// <summary>Поле или свойство конкретного компонента, значение которого можно читать.</summary>
[Serializable]
public sealed class ИсточникЗначения
{
    [SerializeField] GameObject _объект;
    [SerializeField] Component _компонент;
    [SerializeField] string _сигнатура;
    [SerializeField, HideInInspector] bool _толькоЧисло;
    [NonSerialized] Component проверенный;
    [NonSerialized] string провереннаяСигнатура;
    [NonSerialized] MemberInfo член;
    [NonSerialized] bool читается;

    public GameObject объект => _объект;
    public Component компонент => _компонент;
    public bool выбран => !string.IsNullOrEmpty(_сигнатура);
    /// <summary>Разрешено ли выбирать только числовые значения.</summary>
    public bool толькоЧисло => _толькоЧисло;

    /// <summary>Выбирает читаемое поле или свойство конкретного компонента. При ошибке прежний выбор сохраняется.</summary>
    public void Назначить(Component компонент, MemberInfo член)
    {
        if (компонент == null) throw new ArgumentNullException(nameof(компонент));
        if (член == null) throw new ArgumentNullException(nameof(член));
        var варианты = Событие.ВариантыЧтения(компонент.gameObject)
            .Where(в => в.владелец == компонент && Equals(в.член, член)).ToArray();
        if (варианты.Length != 1 || (_толькоЧисло && !ЧисловойТип(член)))
            throw new ArgumentException("Член недоступен для чтения или имеет неподходящий тип.", nameof(член));
        Выбрать(варианты[0]);
    }

    /// <summary>Выбирает поле или свойство по точному имени в коде. При неоднозначности передайте MemberInfo.</summary>
    public void Назначить(Component компонент, string имя)
    {
        if (компонент == null) throw new ArgumentNullException(nameof(компонент));
        var варианты = Событие.ВариантыЧтения(компонент.gameObject)
            .Where(в => в.владелец == компонент && в.член.Name == имя).ToArray();
        if (варианты.Length != 1)
            throw new ArgumentException("Поле или свойство не найдено либо имя неоднозначно.", nameof(имя));
        Назначить(компонент, варианты[0].член);
    }

    public ИсточникЗначения() { }
    internal ИсточникЗначения(bool толькоЧисло) => _толькоЧисло = толькоЧисло;

    internal static bool ЧисловойТип(MemberInfo член)
    {
        Type тип = член is PropertyInfo п ? п.PropertyType : (член as FieldInfo)?.FieldType;
        return тип == typeof(Число) || тип == typeof(Дробное) || тип == typeof(byte) || тип == typeof(sbyte)
            || тип == typeof(short) || тип == typeof(ushort) || тип == typeof(int) || тип == typeof(uint)
            || тип == typeof(long) || тип == typeof(ulong) || тип == typeof(float) || тип == typeof(double)
            || тип == typeof(decimal);
    }

    internal static float ЧислоИз(object значение) => значение switch
    {
        Дробное д => (float)д,
        Число ч => (int)ч,
        _ => значение == null ? 0 : Convert.ToSingle(значение)
    };

    internal void Выбрать(Событие.Вариант вариант)
    {
        _объект = вариант.владелец != null ? вариант.владелец.gameObject : null;
        _компонент = вариант.владелец;
        _сигнатура = _компонент != null ? Событие.Подпись(вариант) : "";
        член = null;
        проверенный = null;
    }

    /// <summary>Удаляет выбранную привязку.</summary>
    public void Очистить()
    {
        _объект = null;
        _компонент = null;
        _сигнатура = "";
        член = null;
        проверенный = null;
    }

    internal MemberInfo НайтиЧлен()
    {
        if (_компонент == null || _объект == null || _компонент.gameObject != _объект || !выбран) return null;
        if (проверенный == _компонент && провереннаяСигнатура == _сигнатура) return член;
        проверенный = _компонент;
        провереннаяСигнатура = _сигнатура;
        член = Событие.ВариантыЧтения(_объект)
            .Where(в => в.владелец == _компонент && Событие.Подпись(в) == _сигнатура)
            .Select(в => в.член).FirstOrDefault();
        return член;
    }

    /// <summary>Читает значение и сообщает, почему оно недоступно. Null из существующего свойства считается пустым значением.</summary>
    public СостояниеИсточника Прочитать(out object результат)
    {
        результат = null;
        if (!выбран) return СостояниеИсточника.НеВыбран;
        if (читается) return СостояниеИсточника.ОшибкаЧтения;
        MemberInfo найденное = НайтиЧлен();
        if (найденное == null) return СостояниеИсточника.Недоступен;
        читается = true;
        try
        {
            if (найденное is PropertyInfo свойство) результат = свойство.GetValue(_компонент);
            else if (найденное is FieldInfo поле) результат = поле.GetValue(_компонент);
            if (результат == null || результат is UnityEngine.Object объект && объект == null)
            { результат = null; return СостояниеИсточника.ПустоеЗначение; }
            return СостояниеИсточника.Доступен;
        }
        catch (Exception) { return СостояниеИсточника.ОшибкаЧтения; }
        finally { читается = false; }
    }

    /// <summary>Текущее значение или null при отсутствии значения. Для уточнения причины используйте Прочитать.</summary>
    public object значение { get { Прочитать(out object результат); return результат; } }
}

#if UNITY_EDITOR
[CustomPropertyDrawer(typeof(ИсточникЗначения))]
internal sealed class ИсточникЗначенияDrawer : PropertyDrawer
{
    const float Отступ = 2;
    static readonly System.Collections.Generic.Dictionary<GameObject, (double время, System.Collections.Generic.List<Событие.Вариант> список)> кэш = new();

    static GUIContent Подпись(Событие.Вариант вариант)
    {
        string раздел = вариант.название.Substring(0, вариант.название.LastIndexOf('/'));
        string имя = вариант.член.Name.TrimStart('_');
        GUIContent название = ПолитикаИнспектора.Подпись(вариант.типЦели, имя, ObjectNames.NicifyVariableName(имя), имя);
        return new GUIContent(ПолитикаИнспектора.ПунктМеню(раздел) + "/" + ПолитикаИнспектора.ПунктМеню(название.text), название.tooltip);
    }

    static System.Collections.Generic.List<Событие.Вариант> Варианты(GameObject объект)
    {
        double сейчас = EditorApplication.timeSinceStartup;
        if (кэш.TryGetValue(объект, out var запись) && сейчас - запись.время < 1) return запись.список;
        if (кэш.Count > 200) кэш.Clear();
        var список = Событие.ВариантыЧтения(объект).ToList();
        кэш[объект] = (сейчас, список);
        return список;
    }
    public override float GetPropertyHeight(SerializedProperty property, GUIContent label) =>
        2 * EditorGUIUtility.singleLineHeight + Отступ;

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        SerializedProperty объект = property.FindPropertyRelative("_объект");
        SerializedProperty компонент = property.FindPropertyRelative("_компонент");
        SerializedProperty сигнатура = property.FindPropertyRelative("_сигнатура");
        if (объект == null || компонент == null || сигнатура == null) return;
        EditorGUI.BeginProperty(position, label, property);
        Rect строка = new(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
        EditorGUI.BeginChangeCheck();
        var выбранный = (GameObject)EditorGUI.ObjectField(строка,
            new GUIContent(label.text, "Объект, на котором находится нужный компонент."), объект.objectReferenceValue, typeof(GameObject), true);
        if (EditorGUI.EndChangeCheck())
        {
            объект.objectReferenceValue = выбранный;
            компонент.objectReferenceValue = null;
            сигнатура.stringValue = "";
            ОчиститьСтарыйИсточник(property.serializedObject, property.propertyPath);
        }
        строка.y += строка.height + Отступ;
        var цель = объект.objectReferenceValue as GameObject;
        bool смешано = объект.hasMultipleDifferentValues || компонент.hasMultipleDifferentValues || сигнатура.hasMultipleDifferentValues;
        bool толькоЧисло = property.FindPropertyRelative("_толькоЧисло").boolValue;
        var варианты = цель != null && !смешано ? Варианты(цель)
            .Where(в => в.владелец != property.serializedObject.targetObject
                && (!толькоЧисло || ИсточникЗначения.ЧисловойТип(в.член))).ToList() : new System.Collections.Generic.List<Событие.Вариант>();
        int индекс = варианты.FindIndex(в => в.владелец == компонент.objectReferenceValue && Событие.Подпись(в) == сигнатура.stringValue);
        string подпись = смешано ? "Разные значения" : индекс >= 0 ? Подпись(варианты[индекс]).text :
            string.IsNullOrEmpty(сигнатура.stringValue) ? (толькоЧисло ? "Выберите числовое поле" : "Выберите поле или свойство") : "Источник недоступен";
        using (new EditorGUI.DisabledScope(цель == null || смешано))
        {
            if (EditorGUI.DropdownButton(строка, new GUIContent(подпись, индекс >= 0 ? варианты[индекс].член.Name :
                "Выберите значение на указанном объекте. Если список пуст, проверьте компоненты объекта."), FocusType.Keyboard))
            {
                UnityEngine.Object[] цели = property.serializedObject.targetObjects;
                string путь = property.propertyPath;
                var меню = new GenericMenu();
                меню.AddItem(new GUIContent("Не выбрано"), индекс < 0, () => Записать(цели, путь, null));
                foreach (var вариант in варианты)
                {
                    var выбор = вариант;
                    меню.AddItem(Подпись(выбор), индекс >= 0 &&
                        варианты[индекс].владелец == выбор.владелец && Событие.Подпись(варианты[индекс]) == Событие.Подпись(выбор),
                        () => Записать(цели, путь, выбор));
                }
                меню.DropDown(строка);
            }
        }
        EditorGUI.EndProperty();
    }

    static void Записать(UnityEngine.Object[] цели, string путь, Событие.Вариант? вариант)
    {
        // Меню вызывает действие позже, поэтому заново получаем SerializedProperty.
        цели = цели.Where(ц => ц != null).ToArray();
        if (цели.Length == 0) return;
        using var данные = new SerializedObject(цели);
        данные.Update();
        SerializedProperty источник = данные.FindProperty(путь);
        if (источник == null) return;
        источник.FindPropertyRelative("_компонент").objectReferenceValue = вариант?.владелец;
        источник.FindPropertyRelative("_сигнатура").stringValue = вариант.HasValue ? Событие.Подпись(вариант.Value) : "";
        ОчиститьСтарыйИсточник(данные, путь);
        данные.ApplyModifiedProperties();
    }

    static void ОчиститьСтарыйИсточник(SerializedObject данные, string путь)
    {
        if (путь != "_значениеИз" || !(данные.targetObject is Картинка)) return;
        SerializedProperty старый = данные.FindProperty("_источник");
        if (старый != null) старый.objectReferenceValue = null;
    }
}
#endif
