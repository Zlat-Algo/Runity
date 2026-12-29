#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Как расставляются дочерние элементы
/// </summary>
public enum РежимГруппы { Горизонтально, Вертикально, Сеткой }

/// <summary>
/// Сама расставляет дочерние элементы интерфейса по горизонтали, вертикали или сеткой. Не нужно двигать каждую кнопку вручную
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Интерфейс/Группа элементов", 1102)]
public class ГруппаЭлементов : RunityComponent
{
    [System.Serializable]
    struct НастройкиЛинии
    {
        public bool сохранены, управлениеX, управлениеY, растяжениеX, растяжениеY, масштабX, масштабY, обратныйПорядок;
        public float расстояние;

        public НастройкиЛинии(HorizontalOrVerticalLayoutGroup линия)
        {
            сохранены = true;
            управлениеX = линия.childControlWidth;
            управлениеY = линия.childControlHeight;
            растяжениеX = линия.childForceExpandWidth;
            растяжениеY = линия.childForceExpandHeight;
            масштабX = линия.childScaleWidth;
            масштабY = линия.childScaleHeight;
            обратныйПорядок = линия.reverseArrangement;
            расстояние = линия.spacing;
        }

        public void Применить(HorizontalOrVerticalLayoutGroup линия)
        {
            линия.childControlWidth = управлениеX;
            линия.childControlHeight = управлениеY;
            линия.childForceExpandWidth = растяжениеX;
            линия.childForceExpandHeight = растяжениеY;
            линия.childScaleWidth = масштабX;
            линия.childScaleHeight = масштабY;
            линия.reverseArrangement = обратныйПорядок;
            линия.spacing = расстояние;
        }
    }

    [System.Serializable]
    struct НастройкиСетки
    {
        public bool сохранены;
        public Vector2 размер, расстояние;
        public GridLayoutGroup.Corner угол;
        public GridLayoutGroup.Axis ось;
        public GridLayoutGroup.Constraint ограничение;
        public int количество;

        public НастройкиСетки(GridLayoutGroup сетка)
        {
            сохранены = true;
            размер = сетка.cellSize;
            расстояние = сетка.spacing;
            угол = сетка.startCorner;
            ось = сетка.startAxis;
            ограничение = сетка.constraint;
            количество = сетка.constraintCount;
        }

        public void Применить(GridLayoutGroup сетка)
        {
            сетка.cellSize = размер;
            сетка.spacing = расстояние;
            сетка.startCorner = угол;
            сетка.startAxis = ось;
            сетка.constraint = ограничение;
            сетка.constraintCount = количество;
        }
    }

    [SerializeField, HideInInspector] НастройкиЛинии горизонтальные, вертикальные;
    [SerializeField, HideInInspector] НастройкиСетки настройкиСетки;

    void Awake()
    {
        оригинальныйКомпонент = GetComponent<LayoutGroup>();
        if (оригинальныйКомпонент == null && Application.isPlaying) режим = РежимГруппы.Вертикально;
    }
    void OnValidate() => оригинальныйКомпонент = GetComponent<LayoutGroup>();
    void Reset()
    {
#if UNITY_EDITOR
        // Во время добавления компонента Unity не разрешает добавлять другие, поэтому расстановка включается чуть позже
        EditorApplication.delayCall += () =>
        {
            if (this != null && GetComponent<LayoutGroup>() == null) режим = РежимГруппы.Вертикально;
        };
#endif
    }

    /// <summary>
    /// Оригинальный компонент Unity
    /// </summary>
    public LayoutGroup оригинал => (LayoutGroup)оригинальныйКомпонент;

    HorizontalOrVerticalLayoutGroup линия => оригинальныйКомпонент as HorizontalOrVerticalLayoutGroup;
    GridLayoutGroup сетка => оригинальныйКомпонент as GridLayoutGroup;

    /// <summary>
    /// Как раскладываются дочерние элементы
    /// </summary>
    public РежимГруппы режим
    {
        get => оригинальныйКомпонент switch
        {
            HorizontalLayoutGroup _ => РежимГруппы.Горизонтально,
            GridLayoutGroup _ => РежимГруппы.Сеткой,
            _ => РежимГруппы.Вертикально
        };
        set
        {
            LayoutGroup старая = GetComponent<LayoutGroup>();
            if (старая != null && режим == value && оригинальныйКомпонент == старая) return;

            bool былаРаскладка = старая != null;
            RectOffset отступы = старая == null ? null : new RectOffset(старая.padding.left, старая.padding.right, старая.padding.top, старая.padding.bottom);
            TextAnchor выравнивание = старая == null ? TextAnchor.UpperLeft : старая.childAlignment;
            Vector2 расстояние = старая is GridLayoutGroup сеткаДо ? сеткаДо.spacing :
                старая is HorizontalOrVerticalLayoutGroup линияДо ? Vector2.one * линияДо.spacing : Vector2.zero;
            if (старая is HorizontalLayoutGroup горизонтальная) горизонтальные = new НастройкиЛинии(горизонтальная);
            if (старая is VerticalLayoutGroup вертикальная) вертикальные = new НастройкиЛинии(вертикальная);
            if (старая is GridLayoutGroup стараяСетка) настройкиСетки = new НастройкиСетки(стараяСетка);

            // Unity не даёт держать на объекте две раскладки, поэтому старую нужно убрать сразу
            if (старая != null)
            {
#if UNITY_EDITOR
                if (!Application.isPlaying) Undo.DestroyObjectImmediate(старая);
                else
#endif
                DestroyImmediate(старая);
            }

            System.Type тип = value switch
            {
                РежимГруппы.Горизонтально => typeof(HorizontalLayoutGroup),
                РежимГруппы.Сеткой => typeof(GridLayoutGroup),
                _ => typeof(VerticalLayoutGroup)
            };

#if UNITY_EDITOR
            if (!Application.isPlaying) оригинальныйКомпонент = Undo.AddComponent(gameObject, тип);
            else
#endif
            оригинальныйКомпонент = gameObject.AddComponent(тип);

            // Элементы сохраняют свой размер: иначе кнопки и картинки без заданного размера сжимаются до точек
            if (линия != null)
            {
                линия.childControlWidth = false;
                линия.childControlHeight = false;
                линия.childForceExpandWidth = false;
                линия.childForceExpandHeight = false;
                НастройкиЛинии настройки = value == РежимГруппы.Горизонтально ? горизонтальные : вертикальные;
                if (настройки.сохранены) настройки.Применить(линия);
                else if (старая is HorizontalOrVerticalLayoutGroup)
                {
                    НастройкиЛинии прежние = старая is HorizontalLayoutGroup ? горизонтальные : вертикальные;
                    прежние.Применить(линия);
                }
                else if (былаРаскладка) линия.spacing = value == РежимГруппы.Горизонтально ? расстояние.x : расстояние.y;
            }
            if (сетка != null && настройкиСетки.сохранены) настройкиСетки.Применить(сетка);
            else if (сетка != null && былаРаскладка) сетка.spacing = расстояние;
            if (отступы != null)
            {
                оригинал.padding = отступы;
                оригинал.childAlignment = выравнивание;
            }
        }
    }

    /// <summary>
    /// Расстояние между элементами
    /// </summary>
    public Дробное отступМежду
    {
        get => линия != null ? линия.spacing : сетка.spacing.x;
        set
        {
            if (линия != null) линия.spacing = value;
            else сетка.spacing = new Vector2(value, value);
        }
    }

    /// <summary>
    /// Расстояние от краёв до элементов
    /// </summary>
    public Число поля
    {
        get => оригинал.padding.left;
        set => оригинал.padding = new RectOffset(value, value, value, value);
    }

    /// <summary>
    /// К какому краю прижимаются элементы
    /// </summary>
    public Выравнивание выравнивание
    {
        get => (Выравнивание)(int)оригинал.childAlignment;
        set => оригинал.childAlignment = (TextAnchor)(int)value;
    }

    /// <summary>
    /// По горизонтали и вертикали: если "да", то элементы растягиваются, чтобы заполнить всё место
    /// </summary>
    public Флажок растягиватьЭлементы
    {
        get => линия != null && (линия.childForceExpandWidth || линия.childForceExpandHeight);
        set
        {
            if (линия == null) return;
            линия.childForceExpandWidth = value;
            линия.childForceExpandHeight = value;
        }
    }

    /// <summary>
    /// По горизонтали и вертикали: если "да", группа сама задаёт размер элементов. Вместе с «Растягивать элементы» они делят место поровну.
    /// Если "нет", у элементов остаётся их собственный размер
    /// </summary>
    public Флажок подгонятьРазмерЭлементов
    {
        get => линия != null && (линия.childControlWidth || линия.childControlHeight);
        set
        {
            if (линия == null) return;
            линия.childControlWidth = value;
            линия.childControlHeight = value;
        }
    }

    /// <summary>
    /// В сетке: размер каждой клетки
    /// </summary>
    public Направление2D размерКлетки
    {
        get => сетка != null ? сетка.cellSize : Vector2.zero;
        set { if (сетка != null) сетка.cellSize = value; }
    }

    /// <summary>В каком направлении сетка заполняет ячейки перед переходом к следующему ряду.</summary>
    public GridLayoutGroup.Axis начальнаяОсь
    {
        get => сетка != null ? сетка.startAxis : GridLayoutGroup.Axis.Horizontal;
        set { if (сетка != null) сетка.startAxis = value; }
    }

    /// <summary>
    /// В сетке: сколько элементов в одной строке. 0 означает, сколько поместится
    /// </summary>
    public Число столбцов
    {
        get => сетка != null && сетка.constraint == GridLayoutGroup.Constraint.FixedColumnCount ? сетка.constraintCount : 0;
        set
        {
            if (сетка == null) return;
            сетка.constraint = value > 0 ? GridLayoutGroup.Constraint.FixedColumnCount : GridLayoutGroup.Constraint.Flexible;
            if (value > 0) сетка.constraintCount = value;
        }
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(ГруппаЭлементов))]
internal class ГруппаЭлементовEditor : RunityEditor<ГруппаЭлементов>
{
    static readonly GUIContent[] выравнивания = System.Array.ConvertAll(new[] {
        "Слева сверху", "По центру сверху", "Справа сверху", "Слева по центру", "По центру", "Справа по центру",
        "Слева снизу", "По центру снизу", "Справа снизу" }, имя => new GUIContent(имя));
    static readonly GUIContent[] оси = { new GUIContent("По горизонтали"), new GUIContent("По вертикали") };

    bool КнопкаРежима(РежимГруппы режим, string имя, int вид)
    {
        Rect r = GUILayoutUtility.GetRect(54, 43, GUILayout.ExpandWidth(true));
        bool выбран = !IsChanged(x => x.режим) && компонент.режим == режим;
        bool нажата = GUI.Toggle(r, выбран, GUIContent.none, GUI.skin.button);
        if (Event.current.type == EventType.Repaint)
        {
            Color цвет = EditorGUIUtility.isProSkin ? new Color(.75f, .75f, .75f) : new Color(.3f, .3f, .3f);
            float x = r.center.x, y = r.y + 5;
            for (int i = 0; i < 4; i++)
            {
                float dx = вид == 0 ? -3 : вид == 1 ? -12 + i * 6 : -8 + (i % 2) * 10;
                float dy = вид == 0 ? i * 4 : вид == 1 ? 6 : (i / 2) * 8 + 3;
                EditorGUI.DrawRect(new Rect(x + dx, y + dy, 4, 3), цвет);
            }
            var стиль = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter };
            стиль.normal.textColor = EditorGUIUtility.isProSkin
                ? new Color(.92f, .92f, .92f) : new Color(.16f, .16f, .16f);
            GUI.Label(new Rect(r.x, r.y + 23, r.width, 18), имя, стиль);
        }
        return нажата && !выбран;
    }

    void СменитьРежим(РежимГруппы режим, bool толькоБезРаскладки)
    {
        foreach (var группа in components)
        {
            var старая = группа.оригинал;
            if (толькоБезРаскладки && старая != null) continue;
            if (старая != null && старая.GetType() != typeof(HorizontalLayoutGroup) &&
                старая.GetType() != typeof(VerticalLayoutGroup) && старая.GetType() != typeof(GridLayoutGroup))
            {
                Текст("На одном из объектов используется нестандартная раскладка. Замените её вручную.", MessageType.Warning);
                return;
            }
        }
        Undo.IncrementCurrentGroup();
        int номер = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Изменить раскладку");
        foreach (var группа in components)
        {
            var старая = группа.оригинал;
            if (толькоБезРаскладки && старая != null || старая != null && группа.режим == режим) continue;
            Undo.RecordObject(группа, "Изменить раскладку");
            группа.режим = режим;
            var новая = группа.оригинал;
            if (новая != null)
            {
                Undo.RecordObject(новая, "Настроить раскладку");
                PrefabUtility.RecordPrefabInstancePropertyModifications(новая);
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(группа);
            EditorUtility.SetDirty(группа);
        }
        Undo.CollapseUndoOperations(номер);
        GUIUtility.ExitGUI();
    }
    protected override void Отрисовать()
    {
        Отметить(nameof(ГруппаЭлементов.размерКлетки), nameof(ГруппаЭлементов.столбцов),
            nameof(ГруппаЭлементов.начальнаяОсь), nameof(ГруппаЭлементов.подгонятьРазмерЭлементов),
            nameof(ГруппаЭлементов.растягиватьЭлементы));
        if (ЕстьВыбранный(x => x.оригинал == null))
        {
            Текст("Для настройки нужна раскладка Unity. Выберите режим на объекте без раскладки.", MessageType.Info);
            if (GUILayout.Button("Вертикально")) СменитьРежим(РежимГруппы.Вертикально, true);
            if (GUILayout.Button("Горизонтально")) СменитьРежим(РежимГруппы.Горизонтально, true);
            if (GUILayout.Button("Сеткой")) СменитьРежим(РежимГруппы.Сеткой, true);
            if (!ЕстьВыбранный(x => x.оригинал != null)) return;
        }
        EditorGUILayout.LabelField("Расположение", EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        bool вертикально = КнопкаРежима(РежимГруппы.Вертикально, "Столбец", 0);
        bool горизонтально = КнопкаРежима(РежимГруппы.Горизонтально, "Строка", 1);
        bool сеткой = КнопкаРежима(РежимГруппы.Сеткой, "Сетка", 2);
        EditorGUILayout.EndHorizontal();
        if (вертикально) СменитьРежим(РежимГруппы.Вертикально, false);
        if (горизонтально) СменитьРежим(РежимГруппы.Горизонтально, false);
        if (сеткой) СменитьРежим(РежимГруппы.Сеткой, false);
        СинхрополеДля(x => x.оригинал != null, "Отступ между", x => x.отступМежду,
            (title, value) => EditorGUILayout.FloatField(title, value));
        СинхрополеДля(x => x.оригинал != null, "Отступ от краёв", x => x.поля,
            (title, value) => EditorGUILayout.IntField(title, value));
        СинхрополеДля(x => x.оригинал != null, "Выравнивание", x => x.выравнивание,
            (title, value) => (Выравнивание)EditorGUILayout.Popup(title, (int)value, выравнивания));
        if (ЕстьВыбранный(x => x.оригинал != null && x.режим == РежимГруппы.Сеткой))
        {
            ОсновноеЕсли(true, nameof(ГруппаЭлементов.размерКлетки), nameof(ГруппаЭлементов.столбцов));
            СинхрополеДля(x => x.оригинал != null && x.режим == РежимГруппы.Сеткой, "Размер клетки", x => x.размерКлетки,
                (title, value) => EditorGUILayout.Vector2Field(title, value));
            СинхрополеДля(x => x.оригинал != null && x.режим == РежимГруппы.Сеткой, "Столбцов", x => x.столбцов,
                (title, value) => Mathf.Max(0, EditorGUILayout.IntField(title, value)));
            СинхрополеДля(x => x.оригинал != null && x.режим == РежимГруппы.Сеткой, "Начальная ось", x => x.начальнаяОсь,
                (title, value) => (GridLayoutGroup.Axis)EditorGUILayout.Popup(title, (int)value, оси));
            Текст("При горизонтальной оси сетка сначала заполняет строку, при вертикальной сначала заполняет столбец. 0 столбцов означает автоматический выбор.", MessageType.Info);
        }
        if (ЕстьВыбранный(x => x.оригинал != null && x.режим != РежимГруппы.Сеткой))
        {
            ОсновноеЕсли(true, nameof(ГруппаЭлементов.подгонятьРазмерЭлементов), nameof(ГруппаЭлементов.растягиватьЭлементы));
            СинхрополеДля(x => x.оригинал != null && x.режим != РежимГруппы.Сеткой, "Подгонять размер элементов", x => x.подгонятьРазмерЭлементов,
                ФлажокПоле);
            СинхрополеДля(x => x.оригинал != null && x.режим != РежимГруппы.Сеткой, "Растягивать элементы", x => x.растягиватьЭлементы,
                ФлажокПоле);
        }
    }
}
#endif
