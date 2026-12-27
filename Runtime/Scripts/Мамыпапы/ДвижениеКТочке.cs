#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Заготовка для объектов, которые сами ходят по точкам: Брождение и Патрулирование.
/// Двигает объект через Навигационного агента, физическое тело или, если их нет, напрямую
/// </summary>
[DisallowMultipleComponent]
public abstract class ДвижениеКТочке : RunityComponent
{
    protected override void OnEnable() { }
    protected override void OnDisable() => Остановиться();

    [SerializeField] float _скорость = 2;
    /// <summary>
    /// С какой скоростью объект идёт к точке
    /// </summary>
    public float скорость { get => _скорость; set => _скорость = value; }

    [SerializeField] Флажок _режим2D = да;
    /// <summary>
    /// "Да" для 2D-игр. Объект будет двигаться по осям X и Y, а не X и Z
    /// </summary>
    public Флажок режим2D { get => _режим2D; set => _режим2D = value; }

    // Новый компонент сам выбирает 2D или 3D по объекту, на который его положили
    void Reset() => _режим2D = ПоискОбъектов.ПохожеНа2D(gameObject);

    [SerializeField] Флажок _толькоПоГоризонтали = нет;
    /// <summary>
    /// В 2D объект двигается только влево и вправо. Включите для платформеров, чтобы не мешать гравитации
    /// </summary>
    public Флажок толькоПоГоризонтали { get => _толькоПоГоризонтали; set => _толькоПоГоризонтали = value; }

    [SerializeField] Флажок _неПадатьСКрая = да;
    /// <summary>
    /// Если "да", объект, который ходит по земле (2D, только по горизонтали), разворачивается у обрыва и у стены, а не падает и не упирается
    /// </summary>
    public Флажок неПадатьСКрая { get => _неПадатьСКрая; set => _неПадатьСКрая = value; }

    // Впереди обрыв или стена? Проверяется, только если объект стоит на земле: в полёте разворачиваться бессмысленно
    bool ВпередиПреграда(float куда)
    {
        Collider2D своё = GetComponent<Collider2D>();
        if (своё == null || куда == 0) return false;
        Bounds границы = своё.bounds;
        bool ЕстьОпора(Vector2 откуда, Vector2 направление, float дальность)
        {
            foreach (RaycastHit2D попадание in Physics2D.RaycastAll(откуда, направление, дальность))
                if (!попадание.collider.isTrigger && !попадание.transform.IsChildOf(transform)) return true;
            return false;
        }
        if (!ЕстьОпора(new Vector2(границы.center.x, границы.min.y + 0.05f), Vector2.down, 0.3f)) return false;
        float край = куда > 0 ? границы.max.x + 0.1f : границы.min.x - 0.1f;
        bool обрыв = !ЕстьОпора(new Vector2(край, границы.min.y + 0.05f), Vector2.down, 1);
        bool стена = ЕстьОпора(new Vector2(границы.center.x, границы.center.y), new Vector2(Mathf.Sign(куда), 0), границы.extents.x + 0.1f);
        return обрыв || стена;
    }

    [SerializeField] Флажок _отзеркаливатьСпрайт = да;
    /// <summary>
    /// Если "да", то Спрайтер будет отзеркаливаться при движении влево
    /// </summary>
    public Флажок отзеркаливатьСпрайт { get => _отзеркаливатьСпрайт; set => _отзеркаливатьСпрайт = value; }

    [SerializeField] float _зонаДостиженияТочки = .1f;
    /// <summary>
    /// На каком расстоянии от точки считается, что объект до неё дошёл
    /// </summary>
    public float зонаДостиженияТочки { get => _зонаДостиженияТочки; set => _зонаДостиженияТочки = value; }

    [SerializeField] internal События _приНачалеПути;
    /// <summary>
    /// Срабатывает, когда объект пошёл к новой точке
    /// </summary>
    public События приНачалеПути => _приНачалеПути;

    [SerializeField] internal События _приДостиженииТочки;
    /// <summary>
    /// Срабатывает, когда объект дошёл до точки
    /// </summary>
    public События приДостиженииТочки => _приДостиженииТочки;

    /// <summary>
    /// Даёт "да", пока объект идёт к точке
    /// </summary>
    public Флажок идёт { get; private set; }

    /// <summary>
    /// Пока "да", объект стоит на месте. Удобно включать, когда он кого-то заметил
    /// </summary>
    public Флажок пауза
    {
        get => _пауза;
        set
        {
            _пауза = value;
            if (value) ОстановитьТело();
            else if (!остановлен && идёт && агент != null && агент.оригинал.isOnNavMesh)
                агент.оригинал.SetDestination(точка);
        }
    }
    Флажок _пауза;

    /// <summary>
    /// Ставит объект на паузу
    /// </summary>
    public void Приостановить() => пауза = да;

    /// <summary>
    /// Снимает паузу или продолжает остановленный путь с сохранённой целью.
    /// </summary>
    public void Продолжить()
    {
        if (остановлен)
        {
            остановлен = false;
            идёт = шёлДоОстановки;
            if (идёт && агент != null && агент.оригинал.isOnNavMesh)
                агент.оригинал.SetDestination(точка);
        }
        пауза = нет;
    }

    /// <summary>Останавливает движение, сохраняя цель и состояние маршрута.</summary>
    public void Остановить()
    {
        if (остановлен) return;
        шёлДоОстановки = идёт;
        остановлен = true;
        идёт = нет;
        ОстановитьТело();
    }

    /// <summary>Маршрут остановлен командой Остановить.</summary>
    public Флажок остановлен { get; private set; }
    bool шёлДоОстановки;

    protected float времяВПути { get; private set; }

    Vector3 точка;
    ФизическоеТело2D тело2D;
    ФизическоеТело тело3D;
    НавигационныйАгент агент;
    Спрайтер спрайтер;

    protected virtual void Awake()
    {
        TryGetComponent(out тело2D);
        TryGetComponent(out тело3D);
        TryGetComponent(out агент);
        TryGetComponent(out спрайтер);
    }

    protected void ИдтиК(Vector3 новаяТочка)
    {
        остановлен = false;
        точка = новаяТочка;
        идёт = да;
        времяВПути = 0;

        if (агент != null)
        {
            агент.скорость = скорость;
            агент.оригинал.SetDestination(точка);
        }
        _приНачалеПути.ВызватьИз(this, "приНачалеПути");
    }

    protected void Остановиться()
    {
        идёт = нет;
        ОстановитьТело();
    }

    void ОстановитьТело()
    {
        if (агент != null && агент.оригинал.isOnNavMesh)
        {
            агент.оригинал.ResetPath();
        }
        else if (тело2D != null)
        {
            if (толькоПоГоризонтали) тело2D.движениеX = 0;
            else тело2D.движение = Vector2.zero;
        }
        else if (тело3D != null)
        {
            тело3D.движениеX = 0;
            тело3D.движениеZ = 0;
        }
    }

    protected virtual void FixedUpdate()
    {
        if (пауза || !идёт) return;

        времяВПути += Время.времяМеждуFixedUpdate;

        if (агент != null)
        {
            if (агент.оригинал.isOnNavMesh && !агент.оригинал.pathPending && агент.оригинал.remainingDistance <= зонаДостиженияТочки)
            {
                Дошёл();
            }
            return;
        }

        Vector3 доТочки = точка - transform.position;
        if (режим2D)
        {
            доТочки.z = 0;
            if (толькоПоГоризонтали) доТочки.y = 0;
        }
        else if (тело3D != null)
        {
            доТочки.y = 0;
        }

        if (доТочки.magnitude <= зонаДостиженияТочки)
        {
            Дошёл();
            return;
        }

        // Дальше идти нельзя (обрыв или стена) - считаем, что дошли: Брождение выберет другую точку, Патрулирование пойдёт к следующей
        if (режим2D && толькоПоГоризонтали && _неПадатьСКрая && тело2D != null && ВпередиПреграда(доТочки.x))
        {
            Дошёл();
            return;
        }

        Vector3 движение = доТочки.normalized * скорость;

        if (тело2D != null)
        {
            if (толькоПоГоризонтали) тело2D.движениеX = движение.x;
            else тело2D.движение = (Vector2)движение;
        }
        else if (тело3D != null)
        {
            тело3D.движениеX = движение.x;
            тело3D.движениеZ = движение.z;
        }
        else
        {
            transform.position += Vector3.ClampMagnitude(движение * Время.времяМеждуFixedUpdate, доТочки.magnitude);
        }

        if (отзеркаливатьСпрайт && спрайтер != null && Mathf.Abs(движение.x) > 0.01f)
        {
            спрайтер.отзеркалитьГоризонтально = движение.x < 0;
        }
    }

    void Дошёл()
    {
        Остановиться();
        _приДостиженииТочки.ВызватьИз(this, "приДостиженииТочки");
        ПриДостиженииТочки();
    }

    /// <summary>
    /// Здесь наследник решает, что делать дальше
    /// </summary>
    protected abstract void ПриДостиженииТочки();
}

#if UNITY_EDITOR
internal abstract class ДвижениеКТочкеEditor<T> : RunityEditor<T> where T : ДвижениеКТочке
{
    protected void ОбщиеНастройки()
    {
        Поле("Скорость", x => x.скорость,
            (title, value) => EditorGUILayout.FloatField(title, value));

        Поле("Зона достижения точки", x => x.зонаДостиженияТочки,
            (title, value) => EditorGUILayout.FloatField(title, value));

        Пробел();

        Поле("Режим 2D", x => x.режим2D,
            (title, value) => EditorGUILayout.Toggle(title, value));

        ОсновноеЕсли(ЕстьВыбранный(x => x.режим2D), nameof(ДвижениеКТочке.толькоПоГоризонтали));
        if (ЕстьВыбранный(x => x.режим2D))
        {
            ПолеДля(x => x.режим2D, "Только по горизонтали", x => x.толькоПоГоризонтали,
                (title, value) => EditorGUILayout.Toggle(title, value));
            ОсновноеЕсли(ЕстьВыбранный(x => x.режим2D && x.толькоПоГоризонтали), nameof(ДвижениеКТочке.неПадатьСКрая));
            if (ЕстьВыбранный(x => x.режим2D && x.толькоПоГоризонтали))
                ПолеДля(x => x.режим2D && x.толькоПоГоризонтали, "Не падать с края", x => x.неПадатьСКрая,
                    (title, value) => EditorGUILayout.Toggle(title, value));
            if (ЕстьВыбранный(x => x.режим2D && !x.толькоПоГоризонтали &&
                x.TryGetComponent(out Rigidbody2D тело) && тело.bodyType == RigidbodyType2D.Dynamic && тело.gravityScale != 0))
                Текст("У объекта есть гравитация. Для ходьбы по земле включите «Только по горизонтали», иначе он будет взлетать к точкам в воздухе.", MessageType.Warning);

            ПолеДля(x => x.режим2D, "Отзеркаливать спрайт", x => x.отзеркаливатьСпрайт,
                (title, value) => EditorGUILayout.Toggle(title, value));
        }
        Отметить(nameof(ДвижениеКТочке.толькоПоГоризонтали), nameof(ДвижениеКТочке.неПадатьСКрая),
            nameof(ДвижениеКТочке.отзеркаливатьСпрайт));
    }

    protected void ОбщиеСобытия()
    {
        НачатьСобытия();
        ОтобразитьСобытие("При начале пути", "_приНачалеПути");
        ОтобразитьСобытие("При достижении точки", "_приДостиженииТочки");
        ЗакончитьСобытия();
    }
}
#endif
