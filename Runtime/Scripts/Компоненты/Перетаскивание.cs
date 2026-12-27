#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Объект можно таскать мышью (или пальцем). Если задан размер клетки, он встаёт ровно по клеткам - удобно для головоломок,
/// пятнашек и расстановки фигур. В 2D объект двигается по экрану, в 3D - по полу на своей высоте. Нужен коллайдер
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Движение/Перетаскивание", 7)]
public class Перетаскивание : RunityComponent
{
    protected override void OnEnable() { }
    protected override void OnDisable()
    {
        if (перетаскивается) Отпустить();
    }

    [SerializeField] Дробное _размерКлетки = 0;
    /// <summary>
    /// Размер клетки сетки. 0 - без сетки, объект ставится куда угодно
    /// </summary>
    public Дробное размерКлетки { get => _размерКлетки; set => _размерКлетки = Mathf.Max(0, value); }

    [SerializeField] Transform _доска;
    /// <summary>
    /// От какого объекта отсчитываются клетки (например, доска головоломки). Если пусто - от центра мира
    /// </summary>
    public Transform доска { get => _доска; set => _доска = value; }

    [SerializeField] Флажок _поКлеткамНаХоду = нет;
    /// <summary>
    /// Если "да", объект прыгает по клеткам прямо во время перетаскивания. Если "нет", встаёт в клетку, когда его отпустили
    /// </summary>
    public Флажок поКлеткамНаХоду { get => _поКлеткамНаХоду; set => _поКлеткамНаХоду = value; }

    [SerializeField] События _приНачалеПеретаскивания;
    /// <summary>
    /// Срабатывает, когда объект взяли мышью
    /// </summary>
    public События приНачалеПеретаскивания => _приНачалеПеретаскивания;

    [SerializeField] События _приОтпускании;
    /// <summary>
    /// Срабатывает, когда объект отпустили
    /// </summary>
    public События приОтпускании => _приОтпускании;

    /// <summary>
    /// Даёт "да", пока объект тащат
    /// </summary>
    public Флажок перетаскивается { get; private set; }

    Vector3 смещение;
    float высота;
    bool режим2D;

    void Update()
    {
        Camera камера = Camera.main;
        if (камера == null) return;

        if (!перетаскивается)
        {
            if (Управление.игрокУправляет && Управление.ЛКМНажата && !НадИнтерфейсом() && Верхний(камера) == this && ПодМышью(камера, out Vector3 точка))
            {
                перетаскивается = да;
                позицияДо = transform.position;
                смещение = transform.position - точка;
                _приНачалеПеретаскивания.ВызватьИз(this, "приНачалеПеретаскивания");
            }
            return;
        }

        if (ТочкаМыши(камера, out Vector3 куда))
        {
            Vector3 новое = куда + смещение;
            Поставить(поКлеткамНаХоду ? ПоКлеткам(новое) : новое);
        }
        if (!Управление.ЛКМУдерживается) Отпустить();
    }

    Vector3 позицияДо;
    static readonly System.Collections.Generic.List<Перетаскивание> все = new System.Collections.Generic.List<Перетаскивание>();

    void Awake() => все.Add(this);
    void OnDestroy() => все.Remove(this);

    void Отпустить()
    {
        перетаскивается = нет;
        Слот слот = Слот.Подходящий(gameObject, transform.position);
        if (слот != null)
        {
            // Рядом слот - объект встаёт ровно в него
            Поставить(слот.transform.position);
            Слот.Переложить(gameObject, слот);
        }
        else
        {
            Vector3 куда = ПоКлеткам(transform.position);
            // В занятую клетку не кладут: объект возвращается туда, откуда его взяли
            if (Слот.Отказал(gameObject, transform.position)) куда = позицияДо;
            else if (_размерКлетки > 0 && все.Exists(д => д != null && д != this && (д.transform.position - куда).sqrMagnitude < 0.0001f)) куда = позицияДо;
            Поставить(куда);
            // Вернулся на прежнее место - остаётся в прежнем слоте; унесли в другое место - слот освободился
            if (куда != позицияДо) Слот.Переложить(gameObject, null);
        }
        _приОтпускании.ВызватьИз(this, "приОтпускании");
    }

    static bool НадИнтерфейсом() => UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();

    // Если под мышью несколько таких объектов (стопка карт, пятнашки), берётся только верхний. Выбор делается один раз за кадр на всех
    static int кадрВыбора = -1;
    static Перетаскивание верхний;

    static Перетаскивание Верхний(Camera камера)
    {
        if (кадрВыбора == Time.frameCount) return верхний;
        кадрВыбора = Time.frameCount;
        верхний = null;
        Ray луч = камера.ScreenPointToRay((Vector2)Мышка.позицияНаЭкране);
        if (Physics.Raycast(луч, out RaycastHit попадание, 1000, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            верхний = попадание.collider.GetComponentInParent<Перетаскивание>();
        // В 2D верхний - тот, что рисуется поверх: с большим порядком отрисовки, а при равном - ближе к камере
        float лучший = float.MinValue;
        foreach (RaycastHit2D найденный in Physics2D.GetRayIntersectionAll(луч))
        {
            Перетаскивание кандидат = найденный.collider.GetComponentInParent<Перетаскивание>();
            if (кандидат == null) continue;
            SpriteRenderer рисунок = кандидат.GetComponentInChildren<SpriteRenderer>();
            float порядок = (рисунок != null ? SortingLayer.GetLayerValueFromID(рисунок.sortingLayerID) * 100000f + рисунок.sortingOrder * 10f : 0) - кандидат.transform.position.z * 0.001f;
            if (порядок > лучший) { лучший = порядок; верхний = кандидат; }
        }
        return верхний;
    }

    // Курсор над этим объектом? Заодно запоминаем, 2D он или 3D
    bool ПодМышью(Camera камера, out Vector3 точка)
    {
        Ray луч = камера.ScreenPointToRay((Vector2)Мышка.позицияНаЭкране);
        if (TryGetComponent(out Collider2D _) || GetComponentInChildren<Collider2D>() != null)
        {
            режим2D = true;
            Vector3 вМире = луч.GetPoint(Mathf.Abs(transform.position.z - камера.transform.position.z));
            foreach (Collider2D найденный in Physics2D.OverlapPointAll(вМире))
            {
                if (!найденный.transform.IsChildOf(transform)) continue;
                точка = new Vector3(вМире.x, вМире.y, transform.position.z);
                return true;
            }
        }
        else if (Physics.Raycast(луч, out RaycastHit попадание, 1000, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide) && попадание.transform.IsChildOf(transform))
        {
            режим2D = false;
            высота = transform.position.y;
            return ТочкаМыши(камера, out точка);
        }
        точка = default;
        return false;
    }

    // Куда указывает мышь: в 2D - на плоскости объекта, в 3D - на полу на высоте объекта
    bool ТочкаМыши(Camera камера, out Vector3 точка)
    {
        Ray луч = камера.ScreenPointToRay((Vector2)Мышка.позицияНаЭкране);
        Plane плоскость = режим2D ? new Plane(Vector3.forward, transform.position) : new Plane(Vector3.up, new Vector3(0, высота, 0));
        if (плоскость.Raycast(луч, out float расстояние))
        {
            точка = луч.GetPoint(расстояние);
            return true;
        }
        точка = transform.position;
        return false;
    }

    Vector3 ПоКлеткам(Vector3 точка)
    {
        float клетка = _размерКлетки;
        if (клетка <= 0) return точка;
        // Клетки отсчитываются от доски (если указана): центр доски - центр клетки
        Vector3 начало = _доска != null ? _доска.position : Vector3.zero;
        точка -= начало;
        точка.x = Mathf.Round(точка.x / клетка) * клетка;
        if (режим2D) точка.y = Mathf.Round(точка.y / клетка) * клетка;
        else точка.z = Mathf.Round(точка.z / клетка) * клетка;
        return точка + new Vector3(начало.x, режим2D ? начало.y : 0, режим2D ? 0 : начало.z);
    }

    void Поставить(Vector3 куда)
    {
        if (TryGetComponent(out Rigidbody2D тело2D)) { тело2D.position = куда; тело2D.linearVelocity = Vector2.zero; }
        if (TryGetComponent(out Rigidbody тело) && !тело.isKinematic) { тело.position = куда; тело.linearVelocity = Vector3.zero; }
        transform.position = куда;
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Перетаскивание))]
internal class ПеретаскиваниеEditor : RunityEditor<Перетаскивание>
{
    protected override void Отрисовать()
    {

        if (компонент.GetComponentInChildren<Collider>() == null && компонент.GetComponentInChildren<Collider2D>() == null)
            Текст("Добавьте коллайдер: по нему мышь находит объект", MessageType.Warning);

        Пробел();

        Поле("Размер клетки", x => x.размерКлетки, (title, value) => EditorGUILayout.FloatField(title, value));
        if (ЕстьВыбранный(x => x.размерКлетки > 0))
        {
            ПолеДля(x => x.размерКлетки > 0, "По клеткам на ходу", x => x.поКлеткамНаХоду, (title, value) => EditorGUILayout.Toggle(title, value));
            ПолеДля(x => x.размерКлетки > 0, "Доска", x => x.доска, (title, value) => ПолеОбъекта<Transform>(title, value, true));
        }

        Отметить(nameof(Перетаскивание.поКлеткамНаХоду), nameof(Перетаскивание.доска));
        Пробел();

        НачатьСобытия();
        ОтобразитьСобытие("При начале перетаскивания", "_приНачалеПеретаскивания");
        ОтобразитьСобытие("При отпускании", "_приОтпускании");
        ЗакончитьСобытия();
    }
}
#endif
