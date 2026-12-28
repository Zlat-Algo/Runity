#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Область интерфейса, содержимое которой можно прокручивать: список уровней, чат, длинный текст
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ScrollRect))]
[AddComponentMenu("  Runity/Интерфейс/Прокрутка", 1104)]
public class Прокрутка : RunityComponent
{
    void Awake() => оригинальныйКомпонент = GetComponent<ScrollRect>();
    void OnValidate() => Awake();
    /// <summary>
    /// Оригинальный компонент Unity
    /// </summary>
    public ScrollRect оригинал => (ScrollRect)оригинальныйКомпонент;

    [SerializeField] События _приПрокрутке;
    /// <summary>
    /// Срабатывает при каждом движении содержимого
    /// </summary>
    public События приПрокрутке => _приПрокрутке;

    void Start()
    {
        оригинал.onValueChanged.AddListener(_ => _приПрокрутке.ВызватьИз(this, "приПрокрутке"));
    }

    /// <summary>
    /// Можно ли прокручивать вверх и вниз
    /// </summary>
    public Флажок вертикальная
    {
        get => оригинал.vertical;
        set => оригинал.vertical = value;
    }

    /// <summary>
    /// Можно ли прокручивать влево и вправо
    /// </summary>
    public Флажок горизонтальная
    {
        get => оригинал.horizontal;
        set => оригинал.horizontal = value;
    }

    /// <summary>
    /// Если "да", то содержимое продолжает ехать по инерции после того, как его отпустили
    /// </summary>
    public Флажок инерция
    {
        get => оригинал.inertia;
        set => оригинал.inertia = value;
    }

    /// <summary>
    /// Если "да", то на краях содержимое пружинит. Если "нет", то просто упирается
    /// </summary>
    public Флажок пружинитНаКраях
    {
        get => оригинал.movementType == ScrollRect.MovementType.Elastic;
        set => оригинал.movementType = value ? ScrollRect.MovementType.Elastic : ScrollRect.MovementType.Clamped;
    }

    /// <summary>
    /// Насколько прокручено вниз: 0 - в самом верху, 1 - в самом низу
    /// </summary>
    public Дробное прокрученоВниз
    {
        get => 1 - оригинал.verticalNormalizedPosition;
        // Без содержимого прокручивать нечего (Unity в этом случае падает с ошибкой)
        set { if (оригинал.content != null) оригинал.verticalNormalizedPosition = 1 - Mathf.Clamp01(value); }
    }

    /// <summary>
    /// Насколько прокручено вправо: 0 - у левого края, 1 - у правого
    /// </summary>
    public Дробное прокрученоВправо
    {
        get => оригинал.horizontalNormalizedPosition;
        set { if (оригинал.content != null) оригинал.horizontalNormalizedPosition = Mathf.Clamp01(value); }
    }

    /// <summary>
    /// Объект, внутри которого лежат прокручиваемые элементы. Новые элементы создавайте в нём
    /// </summary>
    public Transform содержимое => оригинал.content;

    /// <summary>
    /// Прокручивает в самый верх
    /// </summary>
    public void ВНачало() => прокрученоВниз = 0;

    /// <summary>
    /// Прокручивает в самый низ. Удобно для чатов
    /// </summary>
    public void ВКонец() => прокрученоВниз = 1;
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Прокрутка))]
internal class ПрокруткаEditor : RunityEditor<Прокрутка>
{
    protected override void Отрисовать()
    {

        Отметить(nameof(Прокрутка.содержимое));
        bool нетСодержимого = ЕстьВыбранный(x => x.оригинал != null && x.содержимое == null);
        EditorGUI.showMixedValue = IsChanged(x => x.содержимое);
        EditorGUI.BeginChangeCheck();
        var содержимое = (RectTransform)EditorGUILayout.ObjectField("Содержимое", компонент.содержимое, typeof(RectTransform), true);
        if (EditorGUI.EndChangeCheck())
            ChangeOriginals("Содержимое", x => x.оригинал, x =>
            {
                x.оригинал.content = содержимое;
                PrefabUtility.RecordPrefabInstancePropertyModifications(x.оригинал);
            });
        EditorGUI.showMixedValue = false;
        if (нетСодержимого && содержимое == null)
            Текст("Назначьте RectTransform с прокручиваемыми элементами.", MessageType.Warning);
        EditorGUILayout.LabelField("Оси прокрутки", EditorStyles.boldLabel);
        ОсновноеЕсли(true, nameof(Прокрутка.инерция), nameof(Прокрутка.пружинитНаКраях));
        Синхрополе("Вертикальная", x => x.вертикальная,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Синхрополе("Горизонтальная", x => x.горизонтальная,
            (title, value) => EditorGUILayout.Toggle(title, value));

        EditorGUILayout.LabelField("Поведение", EditorStyles.boldLabel);
        Синхрополе("Инерция", x => x.инерция,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Синхрополе("Пружинит на краях", x => x.пружинитНаКраях,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Пробел();

        НачатьСобытия();
        ОтобразитьСобытие("При прокрутке", "_приПрокрутке");
        ЗакончитьСобытия();
    }
}
#endif
