#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Заготовка для 2D-соединений: шарнира, пружины и верёвки
/// </summary>
[RequireComponent(typeof(ФизическоеТело2D))]
public abstract class Соединение2D : RunityComponent
{
    protected virtual void Awake() => оригинальныйКомпонент = GetComponent<Joint2D>();
    void OnValidate() => Awake();
    /// <summary>
    /// Оригинальный компонент Unity
    /// </summary>
    public Joint2D оригинал => (Joint2D)оригинальныйКомпонент;

    /// <summary>
    /// С каким объектом соединён этот. Если пусто, то объект прикреплён к точке в мире
    /// </summary>
    public GameObject связанС
    {
        get => оригинал.connectedBody != null ? оригинал.connectedBody.gameObject : null;
        set => оригинал.connectedBody = value != null ? value.GetComponent<Rigidbody2D>() : null;
    }

    /// <summary>
    /// Где на этом объекте находится крепление, относительно его центра
    /// </summary>
    public Направление2D точкаКрепления { get => оригинал is AnchoredJoint2D якорь ? якорь.anchor : Vector2.zero; set { if (оригинал is AnchoredJoint2D якорь) якорь.anchor = value; } }

    /// <summary>Автоматически совмещать вторую точку с точкой крепления на этом объекте.</summary>
    public Флажок вычислятьВторуюТочку
    {
        get => оригинал is AnchoredJoint2D якорь && якорь.autoConfigureConnectedAnchor;
        set { if (оригинал is AnchoredJoint2D якорь) якорь.autoConfigureConnectedAnchor = value; }
    }

    /// <summary>Вторая точка в координатах связанного тела или мира, если тело не указано.</summary>
    public Направление2D втораяТочкаКрепления
    {
        get => оригинал is AnchoredJoint2D якорь ? якорь.connectedAnchor : Vector2.zero;
        set { if (оригинал is AnchoredJoint2D якорь) якорь.connectedAnchor = value; }
    }

    /// <summary>
    /// Если "да", то соединённые объекты могут сталкиваться друг с другом
    /// </summary>
    public Флажок сталкиватьсяДругСДругом { get => оригинал.enableCollision; set => оригинал.enableCollision = value; }

    /// <summary>
    /// С какой силой нужно потянуть, чтобы соединение порвалось. 0 означает, что оно не рвётся
    /// </summary>
    public Дробное прочность
    {
        get => float.IsInfinity(оригинал.breakForce) ? 0 : оригинал.breakForce;
        set => оригинал.breakForce = value <= 0 ? float.PositiveInfinity : (float)value;
    }

    [SerializeField] internal События _приРазрыве;
    /// <summary>
    /// Срабатывает, когда соединение порвалось от слишком сильного рывка
    /// </summary>
    public События приРазрыве => _приРазрыве;

    void OnJointBreak2D(Joint2D соединение)
    {
        if (соединение == оригинал) _приРазрыве.ВызватьИз(this, "приРазрыве");
    }

    /// <summary>
    /// Сразу разрывает соединение
    /// </summary>
    public void Разорвать()
    {
        _приРазрыве.ВызватьИз(this, "приРазрыве");
        // Сначала убираем себя: пока этот компонент есть, Unity не даёт удалить соединение
        Destroy(this);
        Destroy(оригинал);
    }
}

#if UNITY_EDITOR
internal abstract class Соединение2DEditor<T> : RunityEditor<T> where T : Соединение2D
{
    string ошибкаСвязи;

    protected void ОбщиеНастройки()
    {
        Синхрополе("Связан с", x => x.связанС, (title, value) =>
        {
            GameObject выбранный = ПолеОбъекта<GameObject>(title, value, true);
            if (выбранный == value) return value;
            if (выбранный != null && (выбранный.GetComponent<Rigidbody2D>() == null ||
                ЕстьВыбранный(x => x.gameObject == выбранный)))
            {
                ошибкаСвязи = "Выберите другое физическое тело 2D. Пустая ссылка крепит соединение к миру.";
                return value;
            }
            ошибкаСвязи = null;
            return выбранный;
        });
        if (ошибкаСвязи != null) Текст(ошибкаСвязи, MessageType.Warning);

        if (ЕстьВыбранный(x => x.связанС == x.gameObject))
            Текст("Соединение с собственным телом не работает. Выберите другое тело или очистите ссылку.", MessageType.Warning);

        ОсновноеЕсли(true, nameof(Соединение2D.точкаКрепления));
        Синхрополе("Точка крепления", x => x.точкаКрепления,
            (title, value) => EditorGUILayout.Vector2Field(title, value));

        if (ЕстьВыбранный(x => x.оригинал is AnchoredJoint2D))
        {
            СинхрополеДля(x => x.оригинал is AnchoredJoint2D, "Вычислять вторую точку автоматически",
                x => x.вычислятьВторуюТочку, ФлажокПоле);
            if (ЕстьВыбранный(x => x.оригинал is AnchoredJoint2D && !x.вычислятьВторуюТочку))
                СинхрополеДля(x => x.оригинал is AnchoredJoint2D && !x.вычислятьВторуюТочку,
                    "Вторая точка крепления", x => x.втораяТочкаКрепления,
                    (title, value) => EditorGUILayout.Vector2Field(title, value));
            Текст("Вторая точка задаётся относительно связанного тела, а без него в координатах мира.", MessageType.Info);
            Отметить(nameof(Соединение2D.вычислятьВторуюТочку), nameof(Соединение2D.втораяТочкаКрепления));
        }

        ОсновноеЕсли(ЕстьВыбранный(x => x.связанС != null), nameof(Соединение2D.сталкиватьсяДругСДругом));
        if (ЕстьВыбранный(x => x.связанС != null))
            СинхрополеДля(x => x.связанС != null, "Сталкиваться друг с другом", x => x.сталкиватьсяДругСДругом,
                ФлажокПоле);
        Отметить(nameof(Соединение2D.сталкиватьсяДругСДругом));

        ОсновноеЕсли(ЕстьВыбранный(x => (float)x.прочность > 0), nameof(Соединение2D.прочность));
        Синхрополе("Прочность (0: не рвётся)", x => x.прочность,
            (title, value) => EditorGUILayout.FloatField(title, value));
    }

    protected void ОбщиеСобытия()
    {
        НачатьСобытия();
        ОтобразитьСобытие("При разрыве", "_приРазрыве");
        ЗакончитьСобытия();
    }
}
#endif
