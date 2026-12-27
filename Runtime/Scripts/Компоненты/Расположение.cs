#if UNITY_EDITOR
using UnityEditor;
using System.Linq;
#endif
using UnityEngine;

/// <summary>
/// К чему по горизонтали привязан элемент интерфейса
/// </summary>
public enum ПривязкаПоШирине { Слева, ПоЦентру, Справа, Растянуть }

/// <summary>
/// К чему по вертикали привязан элемент интерфейса
/// </summary>
public enum ПривязкаПоВысоте { Сверху, ПоЦентру, Снизу, Растянуть }

/// <summary>
/// Где находится элемент интерфейса: к какому краю родителя он прижат, его размер и отступы
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
[AddComponentMenu("  Runity/Интерфейс/Расположение", 1103)]
public class Расположение : RunityComponent
{
    void Awake() => оригинальныйКомпонент = GetComponent<RectTransform>();
    void OnValidate() => Awake();

    protected override void OnEnable() { }
    protected override void OnDisable() { }

    /// <summary>
    /// Оригинальный компонент Unity
    /// </summary>
    public RectTransform оригинал => (RectTransform)оригинальныйКомпонент;

    /// <summary>
    /// К какому краю родителя элемент прижат по горизонтали. Растянуть - элемент занимает всю ширину
    /// </summary>
    public ПривязкаПоШирине поШирине
    {
        get
        {
            float мин = оригинал.anchorMin.x, макс = оригинал.anchorMax.x;
            if (!Mathf.Approximately(мин, макс)) return ПривязкаПоШирине.Растянуть;
            return мин < 0.25f ? ПривязкаПоШирине.Слева : мин > 0.75f ? ПривязкаПоШирине.Справа : ПривязкаПоШирине.ПоЦентру;
        }
        set => Привязать(value, поВысоте);
    }

    /// <summary>
    /// К какому краю родителя элемент прижат по вертикали. Растянуть - элемент занимает всю высоту
    /// </summary>
    public ПривязкаПоВысоте поВысоте
    {
        get
        {
            float мин = оригинал.anchorMin.y, макс = оригинал.anchorMax.y;
            if (!Mathf.Approximately(мин, макс)) return ПривязкаПоВысоте.Растянуть;
            return мин < 0.25f ? ПривязкаПоВысоте.Снизу : мин > 0.75f ? ПривязкаПоВысоте.Сверху : ПривязкаПоВысоте.ПоЦентру;
        }
        set => Привязать(поШирине, value);
    }

    /// <summary>
    /// Смещение элемента от точки привязки
    /// </summary>
    public Направление2D позиция
    {
        get => оригинал.anchoredPosition;
        set => оригинал.anchoredPosition = value;
    }

    /// <summary>
    /// Ширина элемента. Если элемент растянут по ширине, это добавка к ширине родителя
    /// </summary>
    public Дробное ширина
    {
        get => оригинал.sizeDelta.x;
        set => оригинал.sizeDelta = new Vector2(value, оригинал.sizeDelta.y);
    }

    /// <summary>
    /// Высота элемента. Если элемент растянут по высоте, это добавка к высоте родителя
    /// </summary>
    public Дробное высота
    {
        get => оригинал.sizeDelta.y;
        set => оригинал.sizeDelta = new Vector2(оригинал.sizeDelta.x, value);
    }

    /// <summary>
    /// Поворот элемента в градусах
    /// </summary>
    public Дробное поворот
    {
        get => оригинал.localEulerAngles.z;
        set => оригинал.localEulerAngles = new Vector3(0, 0, value);
    }

    /// <summary>
    /// Отступ от краёв родителя для растянутого элемента
    /// </summary>
    public Дробное отступ
    {
        get => поШирине == ПривязкаПоШирине.Растянуть ? оригинал.offsetMin.x : оригинал.offsetMin.y;
        set
        {
            // Отступ меняет только растянутые оси, размер по остальным остаётся прежним
            if (поШирине == ПривязкаПоШирине.Растянуть)
            {
                оригинал.offsetMin = new Vector2(value, оригинал.offsetMin.y);
                оригинал.offsetMax = new Vector2(-value, оригинал.offsetMax.y);
            }
            if (поВысоте == ПривязкаПоВысоте.Растянуть)
            {
                оригинал.offsetMin = new Vector2(оригинал.offsetMin.x, value);
                оригинал.offsetMax = new Vector2(оригинал.offsetMax.x, -value);
            }
        }
    }

    /// <summary>
    /// Прижимает элемент к краю родителя. Элемент встаёт вплотную к этому краю
    /// </summary>
    public void Привязать(ПривязкаПоШирине ширина, ПривязкаПоВысоте высота)
    {
        Vector2 размер = оригинал.rect.size;

        float x = ширина switch { ПривязкаПоШирине.Слева => 0, ПривязкаПоШирине.Справа => 1, _ => 0.5f };
        float y = высота switch { ПривязкаПоВысоте.Снизу => 0, ПривязкаПоВысоте.Сверху => 1, _ => 0.5f };

        оригинал.anchorMin = new Vector2(ширина == ПривязкаПоШирине.Растянуть ? 0 : x, высота == ПривязкаПоВысоте.Растянуть ? 0 : y);
        оригинал.anchorMax = new Vector2(ширина == ПривязкаПоШирине.Растянуть ? 1 : x, высота == ПривязкаПоВысоте.Растянуть ? 1 : y);
        оригинал.pivot = new Vector2(x, y);

        оригинал.sizeDelta = new Vector2(ширина == ПривязкаПоШирине.Растянуть ? 0 : размер.x, высота == ПривязкаПоВысоте.Растянуть ? 0 : размер.y);
        оригинал.anchoredPosition = Vector2.zero;
    }

    /// <summary>
    /// Растягивает элемент на всего родителя
    /// </summary>
    public void Растянуть() => Привязать(ПривязкаПоШирине.Растянуть, ПривязкаПоВысоте.Растянуть);

    /// <summary>
    /// Сдвигает элемент на указанное расстояние
    /// </summary>
    public void Сдвинуть(Направление2D насколько) => позиция = (Vector2)позиция + (Vector2)насколько;
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Расположение))]
internal class РасположениеEditor : RunityEditor<Расположение>
{
    static readonly string[] надписиШирины = { "Слева", "Центр", "Справа", "↔" };
    static readonly string[] надписиВысоты = { "Сверху", "Центр", "Снизу", "↕" };

    protected override void Отрисовать()
    {

        Отметить(nameof(Расположение.поШирине), nameof(Расположение.поВысоте), nameof(Расположение.Привязать), nameof(Расположение.Растянуть));
        EditorGUILayout.LabelField(new GUIContent("Привязка", Справка.Описание(typeof(Расположение), nameof(Расположение.Привязать))), EditorStyles.boldLabel);

        ПривязкаПоШирине ширина = компонент.поШирине;
        ПривязкаПоВысоте высота = компонент.поВысоте;
        bool смешаннаяШирина = components.Any(x => x.поШирине != ширина);
        bool смешаннаяВысота = components.Any(x => x.поВысоте != высота);
        float доступно = Mathf.Max(0, EditorGUIUtility.currentViewWidth - 40 - EditorGUI.indentLevel * 15);
        if (доступно < 140)
        {
            EditorGUI.showMixedValue = смешаннаяШирина;
            EditorGUI.BeginChangeCheck();
            var новаяШирина = (ПривязкаПоШирине)EditorGUILayout.EnumPopup("По ширине", ширина);
            bool изменитьШирину = EditorGUI.EndChangeCheck();
            EditorGUI.showMixedValue = смешаннаяВысота;
            EditorGUI.BeginChangeCheck();
            var новаяВысота = (ПривязкаПоВысоте)EditorGUILayout.EnumPopup("По высоте", высота);
            bool изменитьВысоту = EditorGUI.EndChangeCheck();
            EditorGUI.showMixedValue = false;
            if (изменитьШирину || изменитьВысоту)
                ИзменитьПривязку(x => (изменитьШирину ? новаяШирина : x.поШирине,
                    изменитьВысоту ? новаяВысота : x.поВысоте));
        }
        else
        {
            if (смешаннаяШирина || смешаннаяВысота)
                EditorGUILayout.HelpBox("У выбранных элементов разные привязки.", MessageType.Info);
            Rect область = GUILayoutUtility.GetRect(0, 112, GUILayout.ExpandWidth(true));
            область = EditorGUI.IndentedRect(область);
            float ширинаОбласти = Event.current.type == EventType.Layout ? доступно : область.width;
            float клетка = Mathf.Min(48, Mathf.Max(24, ширинаОбласти / 4));
            for (int строка = 0; строка < 4; строка++)
            for (int столбец = 0; столбец < 4; столбец++)
            {
                Rect место = new Rect(область.x + столбец * клетка, область.y + строка * 28, клетка - 2, 26);
                string подсказка = "По ширине: " + надписиШирины[столбец] + ". По высоте: " + надписиВысоты[строка];
                bool выбрана = !смешаннаяШирина && !смешаннаяВысота && (int)ширина == столбец && (int)высота == строка;
                if (GUI.Button(место, new GUIContent("", подсказка), выбрана ? EditorStyles.miniButtonMid : EditorStyles.miniButton))
                {
                    var x = (ПривязкаПоШирине)столбец;
                    var y = (ПривязкаПоВысоте)строка;
                    ИзменитьПривязку(_ => (x, y));
                }
                Rect схема = new Rect(место.center.x - 11, место.center.y - 8, 22, 16);
                Рамка(схема, EditorGUIUtility.isProSkin ? Color.gray : Color.gray);
                float w = столбец == 3 ? 18 : 6, h = строка == 3 ? 12 : 4;
                float px = столбец == 0 ? 2 : столбец == 2 ? 22 - w - 2 : (22 - w) / 2;
                float py = строка == 0 ? 2 : строка == 2 ? 16 - h - 2 : (16 - h) / 2;
                Rect объект = new Rect(схема.x + px, схема.y + py, w, h);
                EditorGUI.DrawRect(объект, выбрана ? new Color(.25f, .65f, 1) : EditorGUIUtility.isProSkin ? Color.white : Color.black);
                if (выбрана) Рамка(new Rect(место.x + 1, место.y + 1, место.width - 2, место.height - 2), new Color(.25f, .65f, 1));
            }
        }
        Пробел();

        Синхрополе("Позиция", x => x.позиция,
            (title, value) => EditorGUILayout.Vector2Field(title, value));

        if (ЕстьВыбранный(x => x.поШирине != ПривязкаПоШирине.Растянуть))
        {
            СинхрополеДля(x => x.поШирине != ПривязкаПоШирине.Растянуть, "Ширина", x => x.ширина,
                (title, value) => EditorGUILayout.FloatField(title, value));
        }

        if (ЕстьВыбранный(x => x.поВысоте != ПривязкаПоВысоте.Растянуть))
        {
            СинхрополеДля(x => x.поВысоте != ПривязкаПоВысоте.Растянуть, "Высота", x => x.высота,
                (title, value) => EditorGUILayout.FloatField(title, value));
        }

        if (ЕстьВыбранный(x => x.поШирине == ПривязкаПоШирине.Растянуть || x.поВысоте == ПривязкаПоВысоте.Растянуть))
        {
            СинхрополеДля(x => x.поШирине == ПривязкаПоШирине.Растянуть || x.поВысоте == ПривязкаПоВысоте.Растянуть, "Отступ", x => x.отступ,
                (title, value) => EditorGUILayout.FloatField(title, value));
        }

        Синхрополе("Поворот", x => x.поворот,
            (title, value) => EditorGUILayout.FloatField(title, value));
    }

    void ИзменитьПривязку(System.Func<Расположение, (ПривязкаПоШирине, ПривязкаПоВысоте)> выбрать)
    {
        foreach (Расположение элемент in components)
        {
            if (элемент.оригинал == null) continue;
            var (x, y) = выбрать(элемент);
            Undo.RecordObject(элемент.оригинал, "Привязка");
            элемент.Привязать(x, y);
            PrefabUtility.RecordPrefabInstancePropertyModifications(элемент.оригинал);
            EditorUtility.SetDirty(элемент.оригинал);
        }
    }

    static void Рамка(Rect r, Color цвет)
    {
        EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, 1), цвет);
        EditorGUI.DrawRect(new Rect(r.x, r.yMax - 1, r.width, 1), цвет);
        EditorGUI.DrawRect(new Rect(r.x, r.y, 1, r.height), цвет);
        EditorGUI.DrawRect(new Rect(r.xMax - 1, r.y, 1, r.height), цвет);
    }
}
#endif
