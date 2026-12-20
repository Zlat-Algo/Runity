using System;
using System.Linq;
using System.Reflection;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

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

    internal void Очистить()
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

    /// <summary>Текущее значение или null, если источник удалён или недоступен.</summary>
    public object значение
    {
        get
        {
            if (читается) return null;
            MemberInfo найденное = НайтиЧлен();
            читается = true;
            try
            {
                if (найденное is PropertyInfo свойство) return свойство.GetValue(_компонент);
                if (найденное is FieldInfo поле) return поле.GetValue(_компонент);
            }
            catch (Exception) { }
            finally { читается = false; }
            return null;
        }
    }
}

#if UNITY_EDITOR
[CustomPropertyDrawer(typeof(ИсточникЗначения))]
internal sealed class ИсточникЗначенияDrawer : PropertyDrawer
{
    const float Отступ = 2;
    static readonly System.Collections.Generic.Dictionary<GameObject, (double время, System.Collections.Generic.List<Событие.Вариант> список)> кэш = new();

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
        var выбранный = (GameObject)EditorGUI.ObjectField(строка, label, объект.objectReferenceValue, typeof(GameObject), true);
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
        string подпись = смешано ? "Разные значения" : индекс >= 0 ? варианты[индекс].название :
            string.IsNullOrEmpty(сигнатура.stringValue) ? "Выберите поле или свойство" : "Источник недоступен";
        using (new EditorGUI.DisabledScope(цель == null || смешано))
        {
            if (EditorGUI.DropdownButton(строка, new GUIContent(подпись, "Поле или свойство выбранного компонента"), FocusType.Keyboard))
            {
                UnityEngine.Object[] цели = property.serializedObject.targetObjects;
                string путь = property.propertyPath;
                var меню = new GenericMenu();
                меню.AddItem(new GUIContent("Не выбрано"), индекс < 0, () => Записать(цели, путь, null));
                foreach (var вариант in варианты)
                {
                    var выбор = вариант;
                    меню.AddItem(new GUIContent(выбор.название.Replace("/", " / ")), индекс >= 0 &&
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
