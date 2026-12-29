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
    [SerializeField, HideInInspector] bool _разрешёнДругой;
    [SerializeField, HideInInspector] bool _сДругим;
    [SerializeField, HideInInspector] string _типДругого;
    [NonSerialized] Component проверенный;
    [NonSerialized] string провереннаяСигнатура;
    [NonSerialized] MemberInfo член;
    [NonSerialized] bool читается;
    [NonSerialized] Type типДругого;
    [NonSerialized] MemberInfo членДругого;
    [NonSerialized] string ключДругого;

    public GameObject объект => _объект;
    public Component компонент => _компонент;
    public bool выбран => !string.IsNullOrEmpty(_сигнатура);
    internal bool ПустойИсточник => _объект == null && _компонент == null
        && string.IsNullOrEmpty(_сигнатура) && !_сДругим && string.IsNullOrEmpty(_типДругого);
    /// <summary>Источник читается у участника события.</summary>
    public bool сДругим => _сДругим;
#if UNITY_EDITOR
    internal string ПодписьДляДиагностики => _сигнатура;
    internal string ТипДругогоДляДиагностики => _типДругого;
#endif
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
    internal ИсточникЗначения(bool толькоЧисло, bool разрешёнДругой)
    { _толькоЧисло = толькоЧисло; _разрешёнДругой = разрешёнДругой; }

    /// <summary>Выбирает поле или свойство компонента участника события по его образцу.</summary>
    public void НазначитьДругой(Component образец, MemberInfo член)
    {
        if (образец == null) throw new ArgumentNullException(nameof(образец));
        if (член == null) throw new ArgumentNullException(nameof(член));
        var варианты = Событие.ВариантыЧтения(образец.gameObject)
            .Where(в => в.владелец == образец && Equals(в.член, член)).ToArray();
        if (варианты.Length != 1 || (_толькоЧисло && !ЧисловойТип(член)))
            throw new ArgumentException("Член недоступен для чтения или имеет неподходящий тип.", nameof(член));
        ВыбратьДругого(варианты[0]);
    }

    internal void ВыбратьДругого(Событие.Вариант вариант)
    {
        Очистить();
        _разрешёнДругой = true;
        _сДругим = true;
        _типДругого = Событие.ИмяТипа(вариант.типЦели);
        _сигнатура = Событие.Подпись(вариант);
    }

    internal static bool ЧисловойТип(MemberInfo член)
    {
        Type тип = член is PropertyInfo п ? п.PropertyType : (член as FieldInfo)?.FieldType;
        return тип == typeof(Число) || тип == typeof(Дробное) || тип == typeof(byte) || тип == typeof(sbyte)
            || тип == typeof(short) || тип == typeof(ushort) || тип == typeof(int) || тип == typeof(uint)
            || тип == typeof(long) || тип == typeof(ulong) || тип == typeof(float) || тип == typeof(double)
            || тип == typeof(decimal);
    }

    internal Type ТипЗначения
    {
        get
        {
            if (!_сДругим)
            {
                MemberInfo найденное = НайтиЧлен();
                return найденное is PropertyInfo п ? п.PropertyType : (найденное as FieldInfo)?.FieldType;
            }
            return ТипИзПодписи(_сигнатура);
        }
    }

    internal static Type ТипИзПодписи(string подпись)
    {
        string[] части = (подпись ?? "").Split('|');
        if (части.Length != 4 || (части[2] != "P" && части[2] != "F")) return null;
        int разделитель = части[3].IndexOf(':');
        if (разделитель < 0) return null;
        try { return Type.GetType(части[3].Substring(разделитель + 1) + ", " + части[3].Substring(0, разделитель)); }
        catch (Exception) { return null; }
    }

    internal static float ЧислоИз(object значение) => значение switch
    {
        Дробное д => (float)д,
        Число ч => (int)ч,
        _ => значение == null ? 0 : Convert.ToSingle(значение)
    };

    internal void Выбрать(Событие.Вариант вариант)
    {
        _сДругим = false;
        _типДругого = "";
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
        _типДругого = "";
        _сДругим = false;
        член = null;
        проверенный = null;
        типДругого = null;
        членДругого = null;
        ключДругого = null;
    }

    internal MemberInfo НайтиЧлен()
    {
        if (_сДругим) return null;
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
    public СостояниеИсточника Прочитать(out object результат) => Прочитать(null, out результат);

    /// <summary>Читает значение с учётом участника события. Для обычной привязки контекст не нужен.</summary>
    public СостояниеИсточника Прочитать(GameObject другой, out object результат)
    {
        результат = null;
        if (!выбран) return СостояниеИсточника.НеВыбран;
        if (читается) return СостояниеИсточника.ОшибкаЧтения;
        MemberInfo найденное = null;
        Component владелец = _компонент;
        if (_сДругим)
        {
            string ключ = _типДругого + "|" + _сигнатура;
            if (ключДругого != ключ)
            {
                типДругого = null;
                членДругого = null;
                int разделитель = (_типДругого ?? "").IndexOf(':');
                if (разделитель >= 0)
                {
                    try { типДругого = Type.GetType(_типДругого.Substring(разделитель + 1) + ", " + _типДругого.Substring(0, разделитель)); }
                    catch (Exception) { }
                }
                ключДругого = ключ;
            }
            if (типДругого == null || !typeof(Component).IsAssignableFrom(типДругого)) return СостояниеИсточника.Недоступен;
            // Ищем ближайший компонент выбранного типа, включая его наследников.
            for (Transform часть = другой != null ? другой.transform : null; часть != null; часть = часть.parent)
            {
                Component[] компоненты = часть.GetComponents(типДругого).Where(к => к != null).ToArray();
                if (компоненты.Length > 1) return СостояниеИсточника.Недоступен;
                if (компоненты.Length == 0) continue;
                владелец = компоненты[0];
                if (членДругого == null)
                    членДругого = Событие.ВариантыЧтения(часть.gameObject)
                        .Where(в => в.владелец == владелец && Событие.Подпись(в) == _сигнатура)
                        .Select(в => в.член).FirstOrDefault();
                найденное = членДругого;
                break;
            }
        }
        else найденное = НайтиЧлен();
        if (найденное == null) return СостояниеИсточника.Недоступен;
        читается = true;
        try
        {
            if (найденное is PropertyInfo свойство) результат = свойство.GetValue(владелец);
            else if (найденное is FieldInfo поле) результат = поле.GetValue(владелец);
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
    // Контекст действует только во время рисования поля правого операнда.
    internal static Type ОжидаемыйТип;
    static bool типАргумента;
    internal readonly struct КонтекстТипа : IDisposable
    {
        readonly Type прежний;
        readonly bool прежнийАргумент;
        internal КонтекстТипа(Type тип, bool аргумент)
        {
            прежний = ОжидаемыйТип;
            прежнийАргумент = типАргумента;
            ОжидаемыйТип = тип;
            типАргумента = аргумент;
        }
        public void Dispose() { ОжидаемыйТип = прежний; типАргумента = прежнийАргумент; }
    }
    static bool Подходит(Событие.Вариант вариант)
    {
        if (ОжидаемыйТип == null) return true;
        Type тип = вариант.член is PropertyInfo п ? п.PropertyType : (вариант.член as FieldInfo)?.FieldType;
        return типАргумента ? Событие.МожноПривязать(тип, ОжидаемыйТип)
            : УсловиеСобытияDrawer.ПодходитИсточник(вариант, ОжидаемыйТип);
    }
    const float Отступ = 2;
    static readonly System.Collections.Generic.Dictionary<GameObject, System.Collections.Generic.List<Событие.Вариант>> кэш = new();
    static readonly System.Collections.Generic.Dictionary<GameObject, System.Collections.Generic.HashSet<(Component, string)>> привязки = new();
    static readonly System.Collections.Generic.Dictionary<(Type, MemberInfo, string), GUIContent> подписи = new();
    internal static void ОчиститьКэш()
    {
        кэш.Clear();
        привязки.Clear();
    }

    static GUIContent Подпись(Событие.Вариант вариант)
    {
        var ключ = (вариант.типЦели, вариант.член, вариант.название);
        if (подписи.TryGetValue(ключ, out var готовая)) return готовая;
        string раздел = вариант.название.Substring(0, вариант.название.LastIndexOf('/'));
        string имя = вариант.член.Name.TrimStart('_');
        GUIContent название = ПолитикаИнспектора.Подпись(вариант.типЦели, имя, ObjectNames.NicifyVariableName(имя), имя);
        готовая = new GUIContent(ПолитикаИнспектора.ПунктМеню(раздел) + "/" + ПолитикаИнспектора.ПунктМеню(название.text), название.tooltip);
        if (подписи.Count < 32768) подписи[ключ] = готовая;
        return готовая;
    }

    static GUIContent ПунктКаталога(Событие.Вариант вариант)
    {
        GUIContent подпись = Подпись(вариант);
        string раздел = Событие.ВидноКакИсточник(вариант.член)
            ? Событие.НазваниеРоли(Событие.РольЧленаКаталога(вариант.член)) : "Расширенные";
        return new GUIContent(раздел + "/" + подпись.text, подпись.tooltip);
    }

    static System.Collections.Generic.List<Событие.Вариант> Варианты(GameObject объект)
    {
        if (кэш.TryGetValue(объект, out var запись)) return запись;
        if (кэш.Count >= 64) ОчиститьКэш();
        var список = Событие.ВариантыЧтения(объект).ToList();
        кэш[объект] = список;
        var ключи = new System.Collections.Generic.HashSet<(Component, string)>();
        foreach (var вариант in список) ключи.Add((вариант.владелец, Событие.Подпись(вариант)));
        привязки[объект] = ключи;
        return список;
    }

    // Проверка привязки не читает значение поля или свойства.
    internal static string ПроверитьПривязку(SerializedProperty поле)
    {
        if (поле == null) return "Выберите источник значения";
        string подпись = поле.FindPropertyRelative("_сигнатура").stringValue;
        if (string.IsNullOrEmpty(подпись)) return "Выберите поле или свойство";
        if (поле.FindPropertyRelative("_сДругим").boolValue)
        {
            string тип = поле.FindPropertyRelative("_типДругого").stringValue;
            string[] части = подпись.Split('|');
            Type цель = ПодписиЛогикиСобытия.Тип(тип);
            Type объявляющий = ПодписиЛогикиСобытия.Тип(части[0]);
            if (цель == null || объявляющий == null || !объявляющий.IsAssignableFrom(цель)
                || части.Length != 4 || ИсточникЗначения.ТипИзПодписи(подпись) == null
                || !объявляющий.GetMember(части[1], BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public
                    | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).Any(член =>
                        (член is PropertyInfo || член is FieldInfo) && Событие.Подпись(new Событие.Вариант { член = член }) == подпись))
                return "Привязка участника недоступна";
            return null;
        }
        var объект = поле.FindPropertyRelative("_объект").objectReferenceValue as GameObject;
        var компонент = поле.FindPropertyRelative("_компонент").objectReferenceValue as Component;
        if (объект == null || компонент == null || компонент.gameObject != объект)
            return "Объект или компонент источника недоступен";
        Варианты(объект);
        if (!привязки[объект].Contains((компонент, подпись)))
            return "Поле или свойство источника недоступно";
        return null;
    }
    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        bool другой = property.FindPropertyRelative("_сДругим")?.boolValue == true;
        bool разрешён = property.FindPropertyRelative("_разрешёнДругой")?.boolValue == true && (ЕстьУчастник(property) || другой);
        int строк = разрешён ? (другой ? 2 : 3) : 2;
        if (ОтдельныйЗаголовок(property, label)) строк++;
        return строк * (EditorGUIUtility.singleLineHeight + Отступ) - Отступ;
    }

    static bool Узко(SerializedProperty property) => ПодписиЛогикиСобытия.ДоступнаяШирина(property) < 260;

    static bool ОтдельныйЗаголовок(SerializedProperty property, GUIContent label) =>
        !string.IsNullOrEmpty(label.text) && Узко(property);

    // Метаданные строятся по тем же правилам, что ВариантыЧтения, когда экземпляра ещё нет.
    static System.Collections.Generic.List<Событие.Вариант> каталогДругого;
    static System.Collections.Generic.Dictionary<(string, string), Событие.Вариант> индексДругого;
    static System.Collections.Generic.Dictionary<(string, string), Событие.Вариант> ИндексДругого()
    {
        if (индексДругого != null) return индексДругого;
        индексДругого = new System.Collections.Generic.Dictionary<(string, string), Событие.Вариант>();
        foreach (var вариант in КаталогДругого())
            индексДругого[(Событие.ИмяТипа(вариант.типЦели), Событие.Подпись(вариант))] = вариант;
        return индексДругого;
    }
    static System.Collections.Generic.List<Событие.Вариант> КаталогДругого()
    {
        if (каталогДругого != null) return каталогДругого;
        каталогДругого = new System.Collections.Generic.List<Событие.Вариант>();
        foreach (Type тип in TypeCache.GetTypesDerivedFrom<Component>()
            .Where(т => !т.IsAbstract && !т.IsGenericType && !т.ContainsGenericParameters
                && (т.IsPublic || т.IsNestedPublic) && (typeof(MonoBehaviour).IsAssignableFrom(т)
                    || typeof(Transform).IsAssignableFrom(т) || typeof(Rigidbody).IsAssignableFrom(т)
                    || typeof(Rigidbody2D).IsAssignableFrom(т) || typeof(Collider).IsAssignableFrom(т)
                    || typeof(Collider2D).IsAssignableFrom(т) || typeof(Renderer).IsAssignableFrom(т)
                    || т == typeof(Camera) || т == typeof(AudioSource) || т == typeof(Light)
                    || т == typeof(Animator) || т == typeof(ParticleSystem)))
            .OrderBy(т => т.FullName))
        {
            foreach (MemberInfo член in Событие.ЧитаемыеЧлены(тип))
                Добавить(тип, член);
        }
        return каталогДругого;
        void Добавить(Type тип, MemberInfo член)
        {
            каталогДругого.Add(new Событие.Вариант { типЦели = тип, член = член,
                название = (тип.FullName ?? тип.Name) + "/" + член.Name });
        }
    }

    static bool МожноЧитать(Type тип) => тип != typeof(void) && !тип.IsByRef && !тип.IsPointer
        && !тип.ContainsGenericParameters && !typeof(Delegate).IsAssignableFrom(тип);

    internal static bool ЕстьУчастник(SerializedProperty property)
    {
        UnityEngine.Object цель = property.serializedObject.targetObject;
        if (цель == null) return false;
        string поле = property.propertyPath.Split('.')[0];
        for (Type тип = цель.GetType(); тип != null; тип = тип.BaseType)
        {
            FieldInfo найденное = тип.GetField(поле, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (найденное != null) return найденное.IsDefined(typeof(КтоКоснулсяAttribute), true);
        }
        return false;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        position.width = Mathf.Min(position.width, 640);
        float labelWidth = EditorGUIUtility.labelWidth;
        try
        {
            EditorGUIUtility.labelWidth = Mathf.Min(labelWidth, Mathf.Max(75, position.width * .38f));
            РисоватьИсточник(position, property, label);
        }
        finally { EditorGUIUtility.labelWidth = labelWidth; }
    }

    void РисоватьИсточник(Rect position, SerializedProperty property, GUIContent label)
    {
        SerializedProperty объект = property.FindPropertyRelative("_объект");
        SerializedProperty компонент = property.FindPropertyRelative("_компонент");
        SerializedProperty сигнатура = property.FindPropertyRelative("_сигнатура");
        if (объект == null || компонент == null || сигнатура == null) return;
        EditorGUI.BeginProperty(position, label, property);
        if (ОтдельныйЗаголовок(property, label))
        {
            Rect заголовок = new(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
            EditorGUI.LabelField(заголовок, label);
            position.y += заголовок.height + Отступ;
            label = GUIContent.none;
        }
        bool показанРежим = property.FindPropertyRelative("_разрешёнДругой")?.boolValue == true
            && (ЕстьУчастник(property) || property.FindPropertyRelative("_сДругим").boolValue);
        if (показанРежим)
        {
            SerializedProperty другой = property.FindPropertyRelative("_сДругим");
            SerializedProperty тип = property.FindPropertyRelative("_типДругого");
            Rect верх = new(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
            EditorGUI.BeginChangeCheck();
            int режим = EditorGUI.Popup(верх, label, другой.boolValue ? 1 : 0,
                new[] { new GUIContent("Указанный объект"), new GUIContent("Участник события") });
            if (EditorGUI.EndChangeCheck())
            {
                другой.boolValue = режим == 1;
                объект.objectReferenceValue = null;
                компонент.objectReferenceValue = null;
                сигнатура.stringValue = "";
                тип.stringValue = "";
            }
            position.y += верх.height + Отступ;
            if (другой.boolValue)
            {
                Rect строкаВыбора = new(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
                // На repaint достаточно найти текущую привязку. Полный список совместимых
                // значений строим только при открытии меню.
                bool выбранДругой = ИндексДругого().TryGetValue((тип.stringValue, сигнатура.stringValue), out var текущий);
                string текст = выбранДругой ? текущий.название :
                    string.IsNullOrEmpty(сигнатура.stringValue) ? "Выберите поле или свойство" : "Источник недоступен";
                if (EditorGUI.DropdownButton(строкаВыбора, new GUIContent("Читать · " + текст, текст), FocusType.Keyboard))
                {
                    var меню = new GenericMenu();
                    UnityEngine.Object[] цели = property.serializedObject.targetObjects;
                    string путь = property.propertyPath;
                    меню.AddItem(new GUIContent("Не выбрано"), !выбранДругой, () => ЗаписатьДругого(цели, путь, null));
                    bool числовыеДругого = property.FindPropertyRelative("_толькоЧисло").boolValue;
                    foreach (var в in КаталогДругого())
                    {
                        var выбор = в;
                        if ((числовыеДругого && !ИсточникЗначения.ЧисловойТип(выбор.член)) || !Подходит(выбор)) continue;
                        GUIContent подписьВыбора = ПунктКаталога(выбор);
                        меню.AddItem(подписьВыбора, выбранДругой && Событие.ИмяТипа(выбор.типЦели) == тип.stringValue
                            && Событие.Подпись(выбор) == сигнатура.stringValue, () => ЗаписатьДругого(цели, путь, выбор));
                    }
                    меню.DropDown(строкаВыбора);
                }
                EditorGUI.EndProperty();
                return;
            }
        }
        Rect строкаОбъекта = new(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
        EditorGUI.BeginChangeCheck();
        var выбранный = (GameObject)EditorGUI.ObjectField(строкаОбъекта,
            new GUIContent(показанРежим || string.IsNullOrEmpty(label.text) ? "Объект" : label.text,
                "Объект, на котором находится нужный компонент."), объект.objectReferenceValue, typeof(GameObject), true);
        if (EditorGUI.EndChangeCheck())
        {
            объект.objectReferenceValue = выбранный;
            компонент.objectReferenceValue = null;
            сигнатура.stringValue = "";
            ОчиститьСтарыйИсточник(property.serializedObject, property.propertyPath);
        }
        Rect строка = строкаОбъекта;
        строка.y += строка.height + Отступ;
        var цель = объект.objectReferenceValue as GameObject;
        bool смешано = объект.hasMultipleDifferentValues || компонент.hasMultipleDifferentValues || сигнатура.hasMultipleDifferentValues;
        bool толькоЧисло = property.FindPropertyRelative("_толькоЧисло").boolValue;
        // Условия и аргументы могут читать собственный компонент, например значение счётчика.
        // Для обычных источников сохраняем прежнюю защиту от выбора самого себя.
        bool разрешеноЧитатьСебя = property.FindPropertyRelative("_разрешёнДругой")?.boolValue == true;
        var варианты = цель != null && !смешано ? Варианты(цель)
            .Where(в => (разрешеноЧитатьСебя || в.владелец != property.serializedObject.targetObject)
                && (!толькоЧисло || ИсточникЗначения.ЧисловойТип(в.член))).ToList() : new System.Collections.Generic.List<Событие.Вариант>();
        int индекс = варианты.FindIndex(в => в.владелец == компонент.objectReferenceValue && Событие.Подпись(в) == сигнатура.stringValue);
        string подпись = смешано ? "Разные значения" : индекс >= 0 ? Подпись(варианты[индекс]).text :
            string.IsNullOrEmpty(сигнатура.stringValue) ? (толькоЧисло ? "Выберите числовое поле" : "Выберите поле или свойство") : "Источник недоступен";
        using (new EditorGUI.DisabledScope(цель == null || смешано))
        {
            if (EditorGUI.DropdownButton(строка, new GUIContent("Читать · " + подпись, индекс >= 0 ? варианты[индекс].член.Name :
                "Выберите значение на указанном объекте. Если список пуст, проверьте компоненты объекта."), FocusType.Keyboard))
            {
                UnityEngine.Object[] цели = property.serializedObject.targetObjects;
                string путь = property.propertyPath;
                var меню = new GenericMenu();
                меню.AddItem(new GUIContent("Не выбрано"), индекс < 0, () => Записать(цели, путь, null));
                foreach (var вариант in варианты)
                {
                    var выбор = вариант;
                    if (!Подходит(выбор)) continue;
                    GUIContent подписьВыбора = ПунктКаталога(выбор);
                    меню.AddItem(подписьВыбора, индекс >= 0 &&
                        варианты[индекс].владелец == выбор.владелец && Событие.Подпись(варианты[индекс]) == Событие.Подпись(выбор),
                        () => Записать(цели, путь, выбор));
                }
                меню.DropDown(строка);
            }
        }
        EditorGUI.EndProperty();
    }

    static void ЗаписатьДругого(UnityEngine.Object[] цели, string путь, Событие.Вариант? вариант)
    {
        цели = цели.Where(ц => ц != null).ToArray();
        if (цели.Length == 0) return;
        using var данные = new SerializedObject(цели);
        данные.Update();
        SerializedProperty источник = данные.FindProperty(путь);
        if (источник == null) return;
        источник.FindPropertyRelative("_компонент").objectReferenceValue = null;
        источник.FindPropertyRelative("_объект").objectReferenceValue = null;
        источник.FindPropertyRelative("_типДругого").stringValue = вариант.HasValue ? Событие.ИмяТипа(вариант.Value.типЦели) : "";
        источник.FindPropertyRelative("_сигнатура").stringValue = вариант.HasValue ? Событие.Подпись(вариант.Value) : "";
        данные.ApplyModifiedProperties();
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
