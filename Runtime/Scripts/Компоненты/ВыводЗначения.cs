using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.UI;

/// <summary>Как показывать число в тексте.</summary>
public enum ФорматВыводаЗначения { Значение, Проценты, ДваЗначения }

/// <summary>
/// Показывает в тексте значение любого поля любого компонента: здоровье, количество монет, скорость и так далее
/// </summary>
[AddComponentMenu("")]
public class ВыводЗначения : RunityComponent
{
    protected override void OnEnable() { }
    protected override void OnDisable() { }

    [SerializeField, HideInInspector] GameObject _объект;
    /// <summary>
    /// У какого объекта брать значение
    /// </summary>
    [Обязательное]
    public GameObject объект { get => _объект; set { _объект = value; найдено = false; _источникЗначения?.Очистить(); } }

    [SerializeField, HideInInspector] string _поле;
    /// <summary>
    /// Какое поле показывать. Записывается как «Компонент/поле»
    /// </summary>
    public Строка поле { get => _поле; set { _поле = value; найдено = false; _источникЗначения?.Очистить(); } }

    /// <summary>Объект и поле или свойство, которое показывается в тексте.</summary>
    [SerializeField] ИсточникЗначения _источникЗначения = new();
    public ИсточникЗначения источник => _источникЗначения ??= new ИсточникЗначения();

    /// <summary>Назначает источник и отключает старую строковую привязку.</summary>
    public void НазначитьИсточник(Component компонент, string имя)
    {
        источник.Назначить(компонент, имя);
        _объект = null; _поле = null; найдено = false;
    }

    [SerializeField] ФорматВыводаЗначения _формат;
    /// <summary>Показывать число как есть, долю в процентах или пару чисел.</summary>
    public ФорматВыводаЗначения формат { get => _формат; set => _формат = value; }

    [SerializeField] ИсточникЗначения _второйИсточник = new(true);
    /// <summary>Второе число в паре, например максимальное здоровье.</summary>
    public ИсточникЗначения второйИсточник => _второйИсточник ??= new ИсточникЗначения(true);

    [SerializeField] float _максимумПоУмолчанию = 1;
    /// <summary>Максимум для процентов и второе число, когда второй источник не выбран.</summary>
    public float максимумПоУмолчанию { get => _максимумПоУмолчанию; set => _максимумПоУмолчанию = value; }

    [SerializeField] Строка _еслиНедоступно = "н/д";
    /// <summary>Что показать, когда выбранный источник удалён, пуст или не удалось прочитать значение.</summary>
    public Строка еслиНедоступно { get => _еслиНедоступно; set => _еслиНедоступно = value; }

    [SerializeField] Строка _разделитель = " / ";
    /// <summary>Текст между двумя числами.</summary>
    public Строка разделитель { get => _разделитель; set => _разделитель = value; }

    [SerializeField] Graphic _текст;
    /// <summary>
    /// В какой текст выводить значение. Если не указать, возьмётся текст с этого объекта
    /// </summary>
    public Graphic текст { get => _текст; set => _текст = value; }

    [SerializeField] Строка _текстДо = "";
    /// <summary>
    /// Что написать перед значением, например «Монеты: »
    /// </summary>
    public Строка текстДо { get => _текстДо; set => _текстДо = value; }

    [SerializeField] Строка _текстПосле = "";
    /// <summary>
    /// Что написать после значения
    /// </summary>
    public Строка текстПосле { get => _текстПосле; set => _текстПосле = value; }

    [SerializeField] Число _знаковПослеЗапятой = 0;
    /// <summary>
    /// Сколько знаков после запятой показывать у дробных чисел
    /// </summary>
    public Число знаковПослеЗапятой { get => _знаковПослеЗапятой; set => _знаковПослеЗапятой = Mathf.Clamp(value, 0, 5); }

    [SerializeField] Строка _текстДа = "да";
    /// <summary>
    /// Что писать, если значение - флажок со значением "да"
    /// </summary>
    public Строка текстДа { get => _текстДа; set => _текстДа = value; }

    [SerializeField] Строка _текстНет = "нет";
    /// <summary>
    /// Что писать, если значение - флажок со значением "нет"
    /// </summary>
    public Строка текстНет { get => _текстНет; set => _текстНет = value; }

    /// <summary>
    /// Текст, который сейчас выводится
    /// </summary>
    public Строка выведено { get; private set; } = "";

    Graphic последнийТекст;
    bool найдено;
    object цель;
    MemberInfo член;

    // Что можно выбрать в поле: все свойства с чтением и открытые поля всех компонентов объекта
    // Для списка в инспекторе берутся только свойства самого компонента (как в событиях): унаследованные от Unity
    // enabled, hideFlags, tag и т.п. только мешали бы. Уже выбранное раньше унаследованное свойство продолжает работать
    internal static IEnumerable<(string название, object цель, MemberInfo член)> Варианты(GameObject объект, bool дляСписка = false)
    {
        foreach (Component компонент in объект.GetComponents<Component>())
        {
            if (компонент == null) continue;
            Type тип = компонент.GetType();

            IEnumerable<PropertyInfo> свойства = дляСписка
                ? Событие.ТипыКомпонента(тип).SelectMany(т => т.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                : тип.GetProperties(BindingFlags.Public | BindingFlags.Instance);
            foreach (PropertyInfo свойство in свойства)
            {
                if (свойство.GetGetMethod() == null || свойство.GetIndexParameters().Length > 0 || !МожноПоказать(свойство.PropertyType)) continue;
                if (свойство.IsDefined(typeof(ObsoleteAttribute), true)) continue;
                yield return ($"{тип.Name}/{свойство.Name}", компонент, свойство);
            }

            foreach (FieldInfo поле in тип.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!МожноПоказать(поле.FieldType)) continue;
                yield return ($"{тип.Name}/{поле.Name}", компонент, поле);
            }
        }
    }

    static bool МожноПоказать(Type тип) =>
        тип.IsPrimitive || тип.IsEnum || тип == typeof(string) || тип == typeof(Строка) || тип == typeof(Число) || тип == typeof(Дробное) ||
        тип == typeof(Флажок) || тип == typeof(Vector2) || тип == typeof(Vector3) || тип == typeof(Направление2D) || тип == typeof(Направление3D) ||
        тип == typeof(Color) || тип == typeof(Цвет) || typeof(UnityEngine.Object).IsAssignableFrom(тип);

    void Найти()
    {
        найдено = true;
        цель = null;
        член = null;
        if (объект == null || string.IsNullOrEmpty(_поле)) return;

        foreach (var вариант in Варианты(объект))
        {
            if (вариант.название != _поле) continue;
            цель = вариант.цель;
            член = вариант.член;
            return;
        }
        Debug.LogWarning($"У объекта {объект.name} нет поля {_поле}", this);
    }

    /// <summary>
    /// Значение выбранного поля прямо сейчас
    /// </summary>
    public object значение
    {
        get
        {
            if (_источникЗначения != null && _источникЗначения.выбран) return _источникЗначения.значение;
            if (!найдено) Найти();
            if (член == null || цель is UnityEngine.Object o && o == null) return null;

            try
            {
                return член is PropertyInfo свойство ? свойство.GetValue(цель) : ((FieldInfo)член).GetValue(цель);
            }
            catch (Exception)
            {
                return null;
            }
        }
    }

    void Start()
    {
        if (текст == null) _текст = ЗаписьТекста.НайтиРядом(this);
    }

    void LateUpdate()
    {
        object исходное = значение;
        bool недоступно = исходное == null;
        string содержимое = недоступно ? (string)еслиНедоступно : ВСтроку(исходное);
        if (формат != ФорматВыводаЗначения.Значение)
        {
            object второе = максимумПоУмолчанию;
            // Только полностью пустой источник означает выбор значения по умолчанию.
            // Частичная или потерянная привязка остаётся ошибкой.
            bool естьВторое = второйИсточник.ПустойИсточник ||
                второйИсточник.Прочитать(out второе) == СостояниеИсточника.Доступен;
            if (формат == ФорматВыводаЗначения.Проценты)
            {
                if (!недоступно && Числовое(исходное) && естьВторое && Числовое(второе) &&
                    Math.Abs(ИсточникЗначения.ЧислоИз(второе)) > 0.0000001)
                    содержимое = (ИсточникЗначения.ЧислоИз(исходное) / ИсточникЗначения.ЧислоИз(второе) * 100)
                        .ToString("F" + Mathf.Clamp(знаковПослеЗапятой, 0, 5)) + "%";
                else содержимое = (string)еслиНедоступно;
            }
            else содержимое += (string)разделитель + (естьВторое && второе != null ? ВСтроку(второе) : (string)еслиНедоступно);
        }
        string новое = (string)текстДо + содержимое + (string)текстПосле;
        if (выведено == новое && последнийТекст == текст) return;
        последнийТекст = текст;
        выведено = новое;
        if (текст != null) ЗаписьТекста.Записать(текст, выведено);
    }

    static bool Числовое(object значение) => значение is Число || значение is Дробное ||
        значение is byte || значение is sbyte || значение is short || значение is ushort ||
        значение is int || значение is uint || значение is long || значение is ulong ||
        значение is float || значение is double || значение is decimal;

    string ВСтроку(object значение)
    {
        string формат = "F" + Mathf.Clamp(знаковПослеЗапятой, 0, 5);
        switch (значение)
        {
            case null: return "";
            case Флажок флажок: return флажок ? текстДа : текстНет;
            case bool логическое: return логическое ? текстДа : текстНет;
            case Дробное дробное: return ((float)дробное).ToString(формат);
            case float дробное: return дробное.ToString(формат);
            case double дробное: return дробное.ToString(формат);
            case decimal дробное: return дробное.ToString(формат);
            case Vector2 v: return $"({v.x.ToString(формат)}; {v.y.ToString(формат)})";
            case Vector3 v: return $"({v.x.ToString(формат)}; {v.y.ToString(формат)}; {v.z.ToString(формат)})";
            case UnityEngine.Object объект: return объект != null ? объект.name : "";
            default:
                try { return значение.ToString(); }
                catch (Exception) { return ""; }
        }
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(ВыводЗначения), true)]
internal class ВыводЗначенияEditor : RunityEditor<ВыводЗначения>
{
    bool предпросмотр;

    // Используем только учебные числа и настройки оформления. Источник не читается.
    static string Пример(ВыводЗначения x)
    {
        int знаков = Mathf.Clamp((int)x.знаковПослеЗапятой, 0, 5);
        string формат = "F" + знаков;
        Type тип = x.источник?.ТипЗначения;
        string значение = тип == typeof(bool) || тип == typeof(Флажок) ? (string)x.текстДа :
            тип == typeof(float) || тип == typeof(double) || тип == typeof(decimal) || тип == typeof(Дробное)
                ? 37d.ToString(формат) :
            тип == typeof(Vector2) ? $"({37d.ToString(формат)}; {0d.ToString(формат)})" :
            тип == typeof(Vector3) ? $"({37d.ToString(формат)}; {0d.ToString(формат)}; {0d.ToString(формат)})" :
            тип == typeof(string) || тип == typeof(Строка) ? "Пример" : "37";
        if (x.формат == ФорматВыводаЗначения.Проценты)
            значение = (37d / 100 * 100).ToString(формат) + "%";
        else if (x.формат == ФорматВыводаЗначения.ДваЗначения)
        {
            Type второйТип = x.второйИсточник.ТипЗначения;
            bool целое = второйТип != null && второйТип != typeof(float) && второйТип != typeof(double)
                && второйТип != typeof(decimal) && второйТип != typeof(Дробное);
            значение += (string)x.разделитель + (целое ? "100" : 100f.ToString(формат));
        }
        return (string)x.текстДо + значение + (string)x.текстПосле;
    }

    public override bool RequiresConstantRepaint() => Application.isPlaying;

    protected override void Отрисовать()
    {

        НачатьСобытия();
        ОтобразитьСвойство("Источник", "_источникЗначения");
        ЗакончитьСобытия();
        if (компонент.источник != null && !компонент.источник.выбран && компонент.объект != null && !string.IsNullOrEmpty(компонент.поле))
        {
            Текст("Используется старая привязка. Выберите источник заново или перенесите её.", MessageType.Info);
            var варианты = Событие.ВариантыЧтения(компонент.объект).Where(в => в.название == (string)компонент.поле).ToList();
            if (варианты.Count == 1 && GUILayout.Button("Перенести старую привязку"))
            {
                foreach (var выбранный in components)
                {
                    if (выбранный.объект == null) continue;
                    var совпадения = Событие.ВариантыЧтения(выбранный.объект).Where(в => в.название == (string)выбранный.поле).ToList();
                    if (совпадения.Count != 1) continue;
                    Undo.RecordObject(выбранный, "Перенести источник");
                    выбранный.источник?.Выбрать(совпадения[0]);
                    EditorUtility.SetDirty(выбранный);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(выбранный);
                }
            }
        }

        Пробел();
        Type ТипИсточника(ВыводЗначения x)
        {
            MemberInfo член = x.источник?.НайтиЧлен();
            return член is PropertyInfo п ? п.PropertyType : (член as FieldInfo)?.FieldType;
        }
        bool Число(ВыводЗначения x) => ИсточникЗначения.ЧисловойТип(x.источник?.НайтиЧлен());
        bool Флаг(ВыводЗначения x) => ТипИсточника(x) == typeof(bool) || ТипИсточника(x) == typeof(Флажок);
        bool Дробь(ВыводЗначения x) => ТипИсточника(x) == typeof(float) || ТипИсточника(x) == typeof(double) ||
            ТипИсточника(x) == typeof(Дробное) || ТипИсточника(x) == typeof(Vector2) || ТипИсточника(x) == typeof(Vector3);
        if (ЕстьВыбранный(Число))
        {
            ПолеДля(Число, "Формат числа", x => x.формат, (title, value) => (ФорматВыводаЗначения)EditorGUILayout.EnumPopup(title, value));
            bool Проценты(ВыводЗначения x) => Число(x) && x.формат == ФорматВыводаЗначения.Проценты;
            bool Пара(ВыводЗначения x) => Число(x) && x.формат == ФорматВыводаЗначения.ДваЗначения;
            bool ДваИсточника(ВыводЗначения x) => Проценты(x) || Пара(x);
            string названиеИсточника = ЕстьВыбранный(Проценты) && !ЕстьВыбранный(Пара) ? "Источник максимума" :
                ЕстьВыбранный(Пара) && !ЕстьВыбранный(Проценты) ? "Источник второго числа" : "Второй источник";
            EditorGUILayout.LabelField(названиеИсточника, EditorStyles.wordWrappedLabel);
            ОтобразитьСвойствоДля(ДваИсточника, string.Empty, "_второйИсточник");
            // Прочие настройки обновляют SerializedObject. Применяем изменения до этого обновления.
            ЗакончитьСобытия();
            if (ЕстьВыбранный(x => Число(x) && x.формат == ФорматВыводаЗначения.ДваЗначения))
                ПолеДля(x => Число(x) && x.формат == ФорматВыводаЗначения.ДваЗначения, "Разделитель", x => x.разделитель,
                    (title, value) => EditorGUILayout.TextField(title, value));
            if (ЕстьВыбранный(ДваИсточника))
            {
                Текст("Выберите объект и его числовое поле или используйте постоянное число.", MessageType.Info);
                if (ЕстьВыбранный(x => ДваИсточника(x) && !x.второйИсточник.ПустойИсточник))
                    ДляВыбранных(ДваИсточника, () =>
                    {
                        if (!GUILayout.Button("Использовать постоянное число")) return;
                        using var данные = new SerializedObject(components.Cast<UnityEngine.Object>().ToArray());
                        данные.Update();
                        var источник = данные.FindProperty("_второйИсточник");
                        источник.FindPropertyRelative("_объект").objectReferenceValue = null;
                        источник.FindPropertyRelative("_компонент").objectReferenceValue = null;
                        источник.FindPropertyRelative("_сигнатура").stringValue = "";
                        источник.FindPropertyRelative("_сДругим").boolValue = false;
                        источник.FindPropertyRelative("_типДругого").stringValue = "";
                        данные.ApplyModifiedProperties();
                    });
                if (ЕстьВыбранный(x => ДваИсточника(x) && x.второйИсточник.ПустойИсточник))
                {
                    ОсновноеЕсли(true, nameof(ВыводЗначения.максимумПоУмолчанию));
                    string подпись = ЕстьВыбранный(Проценты) && !ЕстьВыбранный(Пара) ? "Или максимум" :
                        ЕстьВыбранный(Пара) && !ЕстьВыбранный(Проценты) ? "Или второе число" : "Или постоянное число";
                    ПолеДля(x => ДваИсточника(x) && x.второйИсточник.ПустойИсточник, подпись,
                        x => x.максимумПоУмолчанию, (title, value) => EditorGUILayout.FloatField(title, value));
                }
            }
        }
        Отметить(nameof(ВыводЗначения.формат), nameof(ВыводЗначения.второйИсточник),
            nameof(ВыводЗначения.разделитель), nameof(ВыводЗначения.максимумПоУмолчанию));
        Пробел();
        Поле("Текст", x => x.текст, (title, value) =>
        {
            Graphic новый = ПолеОбъекта<Graphic>(title, value, true);
            return новый == null || ЗаписьТекста.Подходит(новый) ? новый : value;
        });
        Поле("Перед значением", x => x.текстДо, (title, value) => EditorGUILayout.TextField(title, value));
        Поле("После значения", x => x.текстПосле, (title, value) => EditorGUILayout.TextField(title, value));
        Поле("Если значение недоступно", x => x.еслиНедоступно, (title, value) => EditorGUILayout.TextField(title, value));
        if (targets.Length == 1)
        {
            предпросмотр = EditorGUILayout.Foldout(предпросмотр, "Пример оформления", true);
            if (предпросмотр)
            {
                EditorGUILayout.LabelField("Пример с условными значениями", EditorStyles.miniLabel);
                EditorGUILayout.SelectableLabel(Пример(компонент), GUILayout.Height(EditorGUIUtility.singleLineHeight));
            }
        }

        if (компонент.формат != ФорматВыводаЗначения.Значение && !компонент.второйИсточник.ПустойИсточник &&
            (!компонент.второйИсточник.выбран || компонент.второйИсточник.НайтиЧлен() == null))
            Текст("Второй источник повреждён. Выберите его заново или очистите привязку.", MessageType.Warning);

        if (ЕстьВыбранный(x => x.источник.выбран && x.источник.НайтиЧлен() == null))
            Текст("Источник удалён или изменился. Выберите поле или свойство заново.", MessageType.Warning);
        else if (Application.isPlaying && компонент.источник.выбран &&
            компонент.источник.Прочитать(out _) != СостояниеИсточника.Доступен)
            Текст("Значение сейчас недоступно. В тексте показана запасная надпись.", MessageType.Info);

        if (ЕстьВыбранный(Флаг))
        {
            ПолеДля(Флаг, "Когда да", x => x.текстДа, (title, value) => EditorGUILayout.TextField(title, value));
            ПолеДля(Флаг, "Когда нет", x => x.текстНет, (title, value) => EditorGUILayout.TextField(title, value));
        }
        Отметить(nameof(ВыводЗначения.текстДа), nameof(ВыводЗначения.текстНет));
        if (ЕстьВыбранный(x => Дробь(x) || Число(x) && x.формат == ФорматВыводаЗначения.Проценты))
            ПолеДля(x => Дробь(x) || Число(x) && x.формат == ФорматВыводаЗначения.Проценты,
                "Знаков после запятой", x => x.знаковПослеЗапятой, (title, value) => Mathf.Clamp(EditorGUILayout.IntField(title, value), 0, 5));
        Отметить(nameof(ВыводЗначения.знаковПослеЗапятой));
        if (ЕстьВыбранный(x => x.текст != null && !ЗаписьТекста.Подходит(x.текст)))
            Текст("Выберите текст Unity или TextMeshPro.", MessageType.Warning);

        if (Application.isPlaying)
        {
            Пробел();
            Текст("Сейчас выводится: " + компонент.выведено);
        }
    }
}
#endif
