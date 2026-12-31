using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public enum РежимПереносаВоды { Отключён = 0, ПоНаправлениюВолн = 1, НезависимоеНаправление = 2, СВолнами = 3 }

/// <summary>
/// Создаёт объём воды, в котором тела всплывают или тонут, а персонаж может плавать.
/// Волны качают тела, а течение сносит их. Для объёма воды нужен коллайдер в режиме триггера.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Окружение/Вода 3D", 801)]
public class Вода : RunityComponent, ISerializationCallbackReceiver
{
    static readonly HashSet<Вода> воды = new HashSet<Вода>();

    protected override void OnEnable()
    {
#if UNITY_EDITOR
        if (!Application.isPlaying) ПредпросмотрВоды.ПометитьСписок();
#endif
        if (!Application.isPlaying) return;
        воды.Add(this);
        RenderPipelineManager.beginCameraRendering += НастроитьПодводныйЭффект;
        RenderPipelineManager.endCameraRendering += ЗакончитьПодводныйЭффект;
    }

    protected override void OnDisable()
    {
#if UNITY_EDITOR
        ПредпросмотрВоды.Убрать(this);
#endif
        воды.Remove(this);
        RenderPipelineManager.beginCameraRendering -= НастроитьПодводныйЭффект;
        RenderPipelineManager.endCameraRendering -= ЗакончитьПодводныйЭффект;
        кандидаты.Clear();
        телаИзТриггера.Clear();
        мокрыеТела.Clear();
        if (фильтр != null && фильтр.sharedMesh == сетка) фильтр.sharedMesh = исходнаяСетка;
        if (сетка != null) Destroy(сетка);
        сетка = null;
        if (подводныйЭффект != null) Destroy(подводныйЭффект.gameObject);
        if (стандартныйПрофиль != null) Destroy(стандартныйПрофиль);
        подводныйЭффект = null;
        стандартныйПрофиль = null;
        if (былаМаскаЛодки && отрисовщикВоды != null)
        {
            свойстваВоды ??= new MaterialPropertyBlock();
            отрисовщикВоды.GetPropertyBlock(свойстваВоды);
            свойстваВоды.SetFloat("_BoatCount", 0);
            отрисовщикВоды.SetPropertyBlock(свойстваВоды);
            былаМаскаЛодки = false;
        }
    }

    [SerializeField] bool _рисоватьВолны = true;
    /// <summary>Включает волны на поверхности и их влияние на плавающие тела. При выключенных волнах работает только независимое течение.</summary>
    public Флажок рисоватьВолны { get => _рисоватьВолны; set => _рисоватьВолны = value; }

    [SerializeField] bool _подводныйЦвет = true;
    /// <summary>Меняет цвет картинки камеры под водой в URP, если у камеры включена постобработка</summary>
    public Флажок подводныйЦвет { get => _подводныйЦвет; set => _подводныйЦвет = value; }

    [SerializeField] VolumeProfile _подводныйПрофиль;
    /// <summary>Профиль URP для камеры под водой. Пусто: голубой оттенок. Камере нужны постобработка и доступ к слою воды.</summary>
    public VolumeProfile подводныйПрофиль { get => _подводныйПрофиль; set => _подводныйПрофиль = value; }

    [SerializeField] Дробное _плотность = 1000;
    /// <summary>
    /// Плотность воды. Тело плавает, если его масса на кубометр меньше: кубик 1×1×1 с массой 1 плавает, машина массой 1000 тонет
    /// </summary>
    public Дробное плотность { get => _плотность; set => _плотность = Mathf.Max(0, value); }

    [SerializeField] Дробное _сопротивление = 20;
    /// <summary>Сопротивление горизонтальному движению. Значение 20 соответствует коэффициенту сопротивления 1; удвоение удваивает силу при той же скорости.</summary>
    public Дробное сопротивление { get => _сопротивление; set => _сопротивление = Mathf.Max(0, value); }

    [SerializeField, Min(0)] float _затуханиеВертикали = 20;
    /// <summary>Как быстро вода гасит движение вверх и вниз. 0: не гасит; чем больше число, тем быстрее тело успокаивается. При частичном погружении действие слабее.</summary>
    public Дробное затуханиеВертикали { get => _затуханиеВертикали; set => _затуханиеВертикали = Mathf.Max(0, value); }

    [SerializeField, Min(0)] float _затуханиеВращения = 10;
    /// <summary>Как быстро вода останавливает вращение. 0: не тормозит; чем больше число, тем быстрее тело перестаёт вращаться.</summary>
    public Дробное затуханиеВращения { get => _затуханиеВращения; set => _затуханиеВращения = Mathf.Max(0, value); }

    [SerializeField] Дробное _высотаВолн = 0.2;
    /// <summary>
    /// Высота волн. 0 - вода гладкая
    /// </summary>
    public Дробное высотаВолн { get => _высотаВолн; set => _высотаВолн = Mathf.Max(0, value); }

    [SerializeField] Дробное _скоростьВолн = 1;
    /// <summary>
    /// Множитель скорости движения гребней относительно воды: 1: обычная скорость, 0: гребни не бегут сами. Это не скорость течения.
    /// </summary>
    public Дробное скоростьВолн { get => _скоростьВолн; set => _скоростьВолн = value; }

    [SerializeField] Vector2 _направлениеВолн = Vector2.right;
    /// <summary>Куда распространяются гребни в мировых координатах X и Z.</summary>
    public Направление3D направлениеВолн
    {
        get => new Vector3(_направлениеВолн.x, 0, _направлениеВолн.y);
        set => _направлениеВолн = new Vector2(((Vector3)value).x, ((Vector3)value).z).normalized;
    }

    /// <summary>Поворачивает направление волн вправо на указанное число градусов. Отрицательный угол поворачивает влево.</summary>
    public void ПовернутьВолны(Дробное градусы) =>
        направлениеВолн = направлениеВолн.ЕслиПовернутьПоY(градусы);

    /// <summary>Поворачивает перенос объектов вправо. В режимах, связанных с волнами, поворачивает и волны. Скорости не меняются.</summary>
    public void ПовернутьПеренос(Дробное градусы)
    {
        if (ПереносЗависитОтВолн(режимПереноса))
            ПовернутьВолны(градусы);
        else if (режимПереноса == РежимПереносаВоды.НезависимоеНаправление)
            направлениеПереноса = направлениеПереноса.ЕслиПовернутьПоY(градусы);
    }

    // Поле сохраняется для чтения сцен и префабов до версии 1.13.2.
    [SerializeField, HideInInspector] Vector2 _течение;
    [SerializeField] РежимПереносаВоды _режимПереноса = РежимПереносаВоды.ПоНаправлениюВолн;
    [SerializeField, Min(0)] float _скоростьПереноса;
    [SerializeField] Vector2 _направлениеПереноса = Vector2.right;
    [SerializeField, HideInInspector] int _версияПереноса;
    [SerializeField, HideInInspector] bool _смещатьВолныПереносом;

    /// <summary>С волнами: перенос со скоростью и направлением основного гребня. По направлению волн: скорость задаётся отдельно. Независимое течение работает и на гладкой воде.</summary>
    public РежимПереносаВоды режимПереноса
    {
        get => СтароеТечениеИзменилось ? РежимСтарогоТечения : _режимПереноса;
        set { УчестьСтароеТечение(); _режимПереноса = value; _смещатьВолныПереносом = false; }
    }
    /// <summary>Настраиваемая скорость переноса в м/с. В режиме «С волнами» используется скорость основного гребня вместо этой настройки.</summary>
    public Дробное скоростьПереноса
    {
        get => СтароеТечениеИзменилось ? _течение.magnitude : _скоростьПереноса;
        set { УчестьСтароеТечение(); _скоростьПереноса = Mathf.Max(0, value); _смещатьВолныПереносом = false; }
    }
    /// <summary>Мировое горизонтальное направление независимого переноса.</summary>
    public Направление3D направлениеПереноса
    {
        get
        {
            Vector2 v = СтароеТечениеИзменилось ? (_течение.sqrMagnitude > 0 ? _течение.normalized : Vector2.right) : _направлениеПереноса;
            return new Vector3(v.x, 0, v.y);
        }
        set
        {
            УчестьСтароеТечение();
            Vector3 v = value;
            if (v.x * v.x + v.z * v.z > 0.000001f) _направлениеПереноса = new Vector2(v.x, v.z).normalized;
            _смещатьВолныПереносом = false;
        }
    }
    РежимПереносаВоды РежимСтарогоТечения => _течение.sqrMagnitude > 0
        ? РежимПереносаВоды.НезависимоеНаправление : РежимПереносаВоды.Отключён;

    // У старого экземпляра префаба могло остаться только переопределение _течение.
    // Его поля переноса наследуются от уже обновлённого исходника.
    bool СтароеТечениеИзменилось => _смещатьВолныПереносом && _режимПереноса != РежимПереносаВоды.СВолнами &&
        (_течение - НовыйПеренос).sqrMagnitude > 0.00000001f * Mathf.Max(1, _течение.sqrMagnitude);

    Vector2 НовыйПеренос
    {
        get
        {
            if (_режимПереноса == РежимПереносаВоды.Отключён) return Vector2.zero;
            if (_режимПереноса == РежимПереносаВоды.СВолнами)
            {
                if (Размах <= 0) return Vector2.zero;
                // Для нескольких волн за ориентир берём самую высокую составляющую.
                // Фазовая скорость гребня = угловая частота / волновое число.
                float k = составляющиеВолн[0].y;
                float omega = УгловаяЧастота(k, ГлубинаВодоёма, Mathf.Max(0.01f, Mathf.Abs(Physics.gravity.y)));
                Vector2 направление = _направлениеВолн.sqrMagnitude > 0.0001f ? _направлениеВолн.normalized : Vector2.right;
                return направление * (omega / k);
            }
            Vector2 v = _режимПереноса == РежимПереносаВоды.ПоНаправлениюВолн ? _направлениеВолн : _направлениеПереноса;
            return (v.sqrMagnitude > 0.000001f ? v.normalized : Vector2.right) * Mathf.Max(0, _скоростьПереноса);
        }
    }
    internal static bool ПереносЗависитОтВолн(РежимПереносаВоды режим) =>
        режим == РежимПереносаВоды.ПоНаправлениюВолн || режим == РежимПереносаВоды.СВолнами;

    internal bool ВолныЕсть => Размах > 0;

    // Сравнение старых prefab overrides использует исходные параметры.
    // Приостановка действует только на фактическую скорость воды.
    Vector2 Перенос => СтароеТечениеИзменилось ? _течение :
        ПереносЗависитОтВолн(_режимПереноса) && !ВолныЕсть ? Vector2.zero : НовыйПеренос;

    void УчестьСтароеТечение()
    {
        if (СтароеТечениеИзменилось) ПеренестиСтароеТечение();
    }

    void ПеренестиСтароеТечение()
    {
        _скоростьПереноса = _течение.magnitude;
        _направлениеПереноса = _скоростьПереноса > 0 ? _течение / _скоростьПереноса : Vector2.right;
        _режимПереноса = РежимСтарогоТечения;
        _смещатьВолныПереносом = true;
        _версияПереноса = 1;
    }
    /// <summary>Совместимый API переноса в м/с в мировых координатах X и Z.</summary>
    public Направление3D течение
    {
        get { Vector2 v = Перенос; return new Vector3(v.x, 0, v.y); }
        set
        {
            Vector3 v = value;
            _течение = new Vector2(v.x, v.z);
            _скоростьПереноса = _течение.magnitude;
            if (_скоростьПереноса > 0) _направлениеПереноса = _течение / _скоростьПереноса;
            _режимПереноса = _скоростьПереноса > 0 ? РежимПереносаВоды.НезависимоеНаправление : РежимПереносаВоды.Отключён;
            _смещатьВолныПереносом = true;
        }
    }

    public void OnBeforeSerialize()
    {
        УчестьСтароеТечение();
        _версияПереноса = 1;
    }
    public void OnAfterDeserialize()
    {
        if (_версияПереноса == 0) ПеренестиСтароеТечение();
        else УчестьСтароеТечение();
    }

    [SerializeField, КтоКоснулся("Тот, кто упал в воду")] События _приПогружении;
    /// <summary>
    /// Срабатывает, когда тело упало в воду (например, для брызг)
    /// </summary>
    public События приПогружении => _приПогружении;

    readonly List<Rigidbody> удалить = new List<Rigidbody>();
    // Для больших водоёмов запрос PhysX по всему объёму возвращает также
    // тысячи статических коллайдеров. Общий список содержит только Rigidbody.
    static Rigidbody[] большиеТела = System.Array.Empty<Rigidbody>();
    static float обновитьБольшиеТела = float.NegativeInfinity;
    readonly HashSet<Rigidbody> телаИзТриггера = new();
    readonly HashSet<Rigidbody> кандидаты = new HashSet<Rigidbody>();
    readonly HashSet<Rigidbody> мокрыеТела = new HashSet<Rigidbody>();
    readonly List<Rigidbody> вошли = new List<Rigidbody>();
    Collider[] найденныеКоллайдеры = new Collider[32];
    Collider объём;
    Collider Объём
    {
        get
        {
            if (объём == null) TryGetComponent(out объём);
            return объём;
        }
    }
    Renderer отрисовщикВоды;
    MaterialPropertyBlock свойстваВоды;
    bool былаМаскаЛодки;
    const int пределМасокЛодок = 8;
    readonly Matrix4x4[] матрицыЛодок = new Matrix4x4[пределМасокЛодок];
    readonly Vector4[] границыЛодок = new Vector4[пределМасокЛодок];
    readonly Vector4[] типыМасок = new Vector4[пределМасокЛодок];
    readonly List<ОбъёмПлавучести> объёмыЛодки = new();

    // Bounds физики может отставать от Transform при редактировании сцены.
    Bounds ГраницыВоды
    {
        get
        {
            if (Объём is BoxCollider коробка)
            {
                Transform место = коробка.transform;
                Vector3 a = место.TransformVector(Vector3.right * (коробка.size.x * 0.5f));
                Vector3 b = место.TransformVector(Vector3.up * (коробка.size.y * 0.5f));
                Vector3 c = место.TransformVector(Vector3.forward * (коробка.size.z * 0.5f));
                Vector3 размер = new Vector3(Mathf.Abs(a.x) + Mathf.Abs(b.x) + Mathf.Abs(c.x),
                    Mathf.Abs(a.y) + Mathf.Abs(b.y) + Mathf.Abs(c.y), Mathf.Abs(a.z) + Mathf.Abs(b.z) + Mathf.Abs(c.z));
                return new Bounds(место.TransformPoint(коробка.center), размер * 2);
            }
            return Объём != null ? объём.bounds : new Bounds(transform.position, Vector3.zero);
        }
    }

    float Гладь => Объём != null ? ГраницыВоды.max.y : transform.position.y;
    float Размах => _рисоватьВолны ? Mathf.Max(0, _высотаВолн) * 0.5f : 0;
    // Rigidbody с Interpolate рисуется на предыдущем физическом интервале.
    float ВремяПоверхности
    {
        get
        {
#if UNITY_EDITOR
            if (!Application.IsPlaying(gameObject)) return ПредпросмотрВоды.Время;
#endif
            return Time.inFixedTimeStep ? Time.fixedTime : Mathf.Max(0, Time.time - Time.fixedDeltaTime);
        }
    }
    bool ИскатьКоробкой => Объём is BoxCollider && Vector3.Dot(transform.up, Vector3.up) > 0.999f;

    void Awake() => объём = GetComponent<Collider>();
    void OnValidate()
    {
        объём = GetComponent<Collider>();
#if UNITY_EDITOR
        ПредпросмотрВоды.ПометитьСписок();
#endif
    }

    internal static Вода Найти(Vector3 точка, PhysicsScene сцена)
    {
        Вода результат = null;
        float высшая = float.NegativeInfinity;
        foreach (Вода вода in воды)
        {
            if (вода == null || !вода.gameObject.scene.GetPhysicsScene().Equals(сцена)) continue;
            if (!вода.ПодПоверхностью(точка, out float поверхность) || поверхность <= высшая) continue;
            результат = вода;
            высшая = поверхность;
        }
        return результат;
    }

    internal static Вода НайтиРядом(Vector3 точка, float запас, PhysicsScene сцена)
    {
        Вода результат = null;
        float высшая = float.NegativeInfinity;
        запас = Mathf.Max(0, запас);
        foreach (Вода вода in воды)
        {
            if (вода == null || !вода.gameObject.scene.GetPhysicsScene().Equals(сцена) ||
                вода.Объём == null || !вода.объём.enabled) continue;
            Bounds границы = вода.ГраницыВоды;
            if (точка.y < границы.min.y) continue;
            границы.Expand(2 * запас);
            if (!границы.Contains(точка) || !вода.ВнутриГраниц(точка)) continue;
            float поверхность = вода.ВысотаПоверхности(точка);
            if (точка.y > поверхность + запас || поверхность <= высшая) continue;
            результат = вода;
            высшая = поверхность;
        }
        return результат;
    }

    // Проверяем положение поверхности относительно корпуса, включая большие суда
    // с центром тяжести высоко над ватерлинией.
    internal static Вода НайтиДляКорпуса(Vector3 точка, float низ, float верх, PhysicsScene сцена)
    {
        Вода результат = null;
        float высшая = float.NegativeInfinity;
        foreach (Вода вода in воды)
        {
            if (вода == null || !вода.gameObject.scene.GetPhysicsScene().Equals(сцена) ||
                вода.Объём == null || !вода.объём.enabled || !вода.объём.isTrigger) continue;
            Bounds границы = вода.ГраницыВоды;
            if (границы.min.y > верх || границы.max.y + вода.Размах < низ ||
                точка.x < границы.min.x || точка.x > границы.max.x ||
                точка.z < границы.min.z || точка.z > границы.max.z || !вода.ВнутриГраниц(точка)) continue;
            float поверхность = вода.ВысотаПоверхности(точка);
            if (поверхность >= низ && поверхность > высшая)
            { результат = вода; высшая = поверхность; }
        }
        return результат;
    }

    bool ПодПоверхностью(Vector3 точка, out float поверхность)
    {
        поверхность = ВысотаПоверхности(точка);
        if (Объём == null || !объём.enabled || точка.y >= поверхность || точка.y < ГраницыВоды.min.y) return false;
        // На гребне вода может быть немного выше плоской границы триггера.
        точка.y = Mathf.Min(точка.y, ГраницыВоды.max.y - 0.001f);
        return ВнутриГраниц(точка);
    }

    internal void ПриВходеПерсонажа(Персонаж персонаж) => _приПогружении.ВызватьИз(this, "приПогружении", персонаж.gameObject);

    void Reset()
    {
        _версияПереноса = 1;
        _режимПереноса = РежимПереносаВоды.ПоНаправлениюВолн;
        _скоростьПереноса = 0;
        _направлениеПереноса = Vector2.right;
        _смещатьВолныПереносом = false;
        if (TryGetComponent(out Collider коллайдер)) коллайдер.isTrigger = true;
    }

    /// <summary>
    /// Высота поверхности воды в этой точке с учётом волн
    /// </summary>
    public Дробное ВысотаПоверхности(Направление3D где) => Гладь + СмещениеВолны(где, ВремяПоверхности);

    static readonly Vector3[] составляющиеВолн =
    {
        new(0, 0.70f, 0.33f), new(53, 0.91f, 0.22f), new(-38, 1.31f, 0.16f),
        new(112, 1.87f, 0.11f), new(-73, 2.63f, 0.08f), new(24, 3.71f, 0.06f),
        new(147, 5.17f, 0.04f)
    };

    // Одинаковые составляющие используются для высоты и движения плавающих тел.
    float ГлубинаВодоёма => Объём != null ? Mathf.Max(0.05f, ГраницыВоды.size.y) : 10f;

    struct Составляющая
    {
        public Vector2 направление;
        public float частота, амплитуда, скорость, отражение, нормировка;
    }

    readonly Составляющая[] подготовленныеВолны = new Составляющая[составляющиеВолн.Length];
    float глубинаДляВолн = -1, гравитацияДляВолн, высотаДляВолн, скоростьДляВолн;
    Vector2 направлениеДляВолн;

    float УгловаяЧастота(float частота, float глубина, float g) =>
        (float)_скоростьВолн * Mathf.Sqrt(g * частота * (float)System.Math.Tanh(частота * глубина));

    void ПодготовитьВолны()
    {
        float глубина = ГлубинаВодоёма, g = Mathf.Max(0.01f, Mathf.Abs(Physics.gravity.y));
        if (глубина == глубинаДляВолн && g == гравитацияДляВолн && Размах == высотаДляВолн &&
            (float)_скоростьВолн == скоростьДляВолн && _направлениеВолн == направлениеДляВолн) return;
        глубинаДляВолн = глубина; гравитацияДляВолн = g; высотаДляВолн = Размах;
        скоростьДляВолн = _скоростьВолн; направлениеДляВолн = _направлениеВолн;
        Vector2 основа = _направлениеВолн.sqrMagnitude > 0.0001f ? _направлениеВолн.normalized : Vector2.right;
        for (int i = 0; i < составляющиеВолн.Length; i++)
        {
            Vector3 значения = составляющиеВолн[i];
            float рад = значения.x * Mathf.Deg2Rad;
            float частота = значения.y;
            float отражение = Mathf.Exp(-2 * частота * глубина);
            подготовленныеВолны[i] = new Составляющая
            {
                направление = new Vector2(основа.x * Mathf.Cos(рад) - основа.y * Mathf.Sin(рад),
                    основа.x * Mathf.Sin(рад) + основа.y * Mathf.Cos(рад)),
                частота = частота,
                амплитуда = Размах * значения.z,
                скорость = УгловаяЧастота(частота, глубина, g),
                отражение = отражение,
                нормировка = 1 / Mathf.Max(0.000001f, 1 - отражение)
            };
        }
    }

    float Фаза(Составляющая волна, int номер, Vector2 положение, float время) =>
        Vector2.Dot(волна.направление, положение) * волна.частота - время * волна.скорость + номер * 1.73f;

    float СмещениеВолны(Vector3 точка, float время)
    {
        ПодготовитьВолны();
        return СмещениеПодготовленныхВолн(точка, время);
    }

    float СмещениеПодготовленныхВолн(Vector3 точка, float время)
    {
        if (Размах <= 0) return 0;
        float высота = 0;
        Vector2 положение = new Vector2(точка.x, точка.z) - (_смещатьВолныПереносом ? Перенос : Vector2.zero) * время;
        for (int i = 0; i < подготовленныеВолны.Length; i++)
        {
            Составляющая волна = подготовленныеВолны[i];
            высота += волна.амплитуда * Mathf.Cos(Фаза(волна, i, положение, время));
        }
        return высота;
    }

    void FixedUpdate()
    {
        if (Объём == null || !объём.enabled || !объём.isTrigger)
        {
            мокрыеТела.Clear();
            return;
        }
        СобратьКандидатов();

        вошли.Clear();
        удалить.Clear();
        foreach (Rigidbody тело in мокрыеТела)
            if (!кандидаты.Contains(тело)) удалить.Add(тело);
        foreach (Rigidbody тело in удалить) мокрыеТела.Remove(тело);

        float гладь = Гладь, время = ВремяПоверхности;
        ПодготовитьВолны();
        foreach (Rigidbody тело in кандидаты)
        {
            if (Толкать(тело, гладь, время))
            {
                if (мокрыеТела.Add(тело)) вошли.Add(тело);
            }
            else мокрыеТела.Remove(тело);
        }

        foreach (Rigidbody тело in вошли)
        {
            if (!isActiveAndEnabled) break;
            if (тело != null) _приПогружении.ВызватьИз(this, "приПогружении", тело.gameObject);
        }
    }

    void OnTriggerEnter(Collider часть)
    {
        if (часть != null && часть.attachedRigidbody != null) телаИзТриггера.Add(часть.attachedRigidbody);
    }

    void OnTriggerExit(Collider часть)
    {
        if (часть != null && часть.attachedRigidbody != null) телаИзТриггера.Remove(часть.attachedRigidbody);
    }

    bool ПодходитТело(Rigidbody тело) => тело != null && !тело.isKinematic &&
        тело.gameObject.scene.GetPhysicsScene().Equals(gameObject.scene.GetPhysicsScene()) &&
        тело != объём.attachedRigidbody;

    void СобратьБольшиеТела(Bounds границы)
    {
        float сейчас = Time.fixedTime;
        if (сейчас < обновитьБольшиеТела - 0.5f || сейчас >= обновитьБольшиеТела)
        {
            большиеТела = Object.FindObjectsByType<Rigidbody>();
            обновитьБольшиеТела = сейчас + 0.5f;
        }
        границы.Expand(2 * Размах);
        foreach (Rigidbody тело in большиеТела)
        {
            if (!ПодходитТело(тело)) continue;
            тело.GetComponentsInChildren(false, частиТела);
            foreach (Collider часть in частиТела)
            {
                if (часть == null || !часть.enabled || часть.attachedRigidbody != тело ||
                    (часть.isTrigger && !часть.TryGetComponent<ОбъёмПлавучести>(out _)) ||
                    !границы.Intersects(часть.bounds)) continue;
                кандидаты.Add(тело);
                break;
            }
        }
        foreach (Rigidbody тело in телаИзТриггера)
            if (ПодходитТело(тело)) кандидаты.Add(тело);
        телаИзТриггера.RemoveWhere(тело => !ПодходитТело(тело));
    }

    // Триггерные события могут потеряться при включении воды или коллайдера,
    // смене формы и удалении частей составного тела. Запрос восстанавливает
    // фактический состав каждый физический шаг и включает гребни волн.
    void СобратьКандидатов()
    {
        кандидаты.Clear();
        Bounds общиеГраницы = ГраницыВоды;
        if (Mathf.Max(общиеГраницы.size.x, общиеГраницы.size.z) > 512)
        {
            СобратьБольшиеТела(общиеГраницы);
            return;
        }
        Vector3 центр, половина;
        Quaternion поворот;
        if (объём is BoxCollider коробка)
        {
            Transform место = коробка.transform;
            Vector3 масштаб = место.lossyScale;
            центр = место.TransformPoint(коробка.center);
            половина = Vector3.Scale(коробка.size,
                new Vector3(Mathf.Abs(масштаб.x), Mathf.Abs(масштаб.y), Mathf.Abs(масштаб.z))) * 0.5f;
            поворот = место.rotation;
            if (ИскатьКоробкой && Размах > 0)
            {
                центр += Vector3.up * (Размах * 0.5f);
                половина.y += Размах * 0.5f;
            }
        }
        else
        {
            Bounds границы = ГраницыВоды;
            центр = границы.center;
            половина = границы.extents;
            поворот = Quaternion.identity;
        }
        int количество;
        PhysicsScene сцена = gameObject.scene.GetPhysicsScene();
        if (!сцена.IsValid()) return;
        while ((количество = сцена.OverlapBox(центр, половина, найденныеКоллайдеры, поворот,
            Physics.AllLayers, QueryTriggerInteraction.Collide)) == найденныеКоллайдеры.Length)
            System.Array.Resize(ref найденныеКоллайдеры, количество * 2);

        for (int i = 0; i < количество; i++)
        {
            Collider часть = найденныеКоллайдеры[i];
            if (часть == null || (часть.isTrigger && !часть.TryGetComponent<ОбъёмПлавучести>(out _))) continue;
            Rigidbody тело = часть.attachedRigidbody;
            if (тело != null && тело != объём.attachedRigidbody && !тело.isKinematic &&
                !Physics.GetIgnoreLayerCollision(объём.gameObject.layer, часть.gameObject.layer) &&
                !Physics.GetIgnoreCollision(объём, часть))
                кандидаты.Add(тело);
        }
        System.Array.Clear(найденныеКоллайдеры, 0, количество);
    }

    readonly List<Collider> частиТела = new();
    readonly List<ГеометрияЧасти> геометрияТела = new();

    struct ГеометрияЧасти
    {
        public float объём;
        public Vector3 центр, x, y, z;
        public bool водаДействует;
        public Collider форма;
        public MeshCollider сетка;
        public ОбъёмыКоллайдеров.ОбразецСетки образец;
    }

    // Размеры и центр сетки берутся в её локальных осях. Мировой AABB меняется
    // при повороте и не подходит для вычисления объёма или точек плавучести.
    float Геометрия(Collider часть, Rigidbody тело, out Vector3 центр,
        out Vector3 x, out Vector3 y, out Vector3 z)
    {
        Quaternion поправка = тело.rotation * Quaternion.Inverse(тело.transform.rotation);
        if (часть is BoxCollider коробка)
        {
            Transform место = коробка.transform;
            центр = тело.position + поправка * (место.TransformPoint(коробка.center) - тело.transform.position);
            Vector3 a = поправка * место.TransformVector(Vector3.right * коробка.size.x);
            Vector3 b = поправка * место.TransformVector(Vector3.up * коробка.size.y);
            Vector3 c = поправка * место.TransformVector(Vector3.forward * коробка.size.z);
            x = a * 0.25f; y = b * 0.25f; z = c * 0.25f;
            return Mathf.Abs(Vector3.Dot(Vector3.Cross(a, b), c));
        }
        if (часть is MeshCollider сетка)
        {
            if (!сетка.convex || сетка.sharedMesh == null)
            { центр = x = y = z = Vector3.zero; return 0; }
            Transform место = сетка.transform;
            Bounds границы = сетка.sharedMesh.bounds;
            центр = тело.position + поправка * (место.TransformPoint(границы.center) - тело.transform.position);
            x = поправка * место.TransformVector(Vector3.right * (границы.extents.x * 0.5f));
            y = поправка * место.TransformVector(Vector3.up * (границы.extents.y * 0.5f));
            z = поправка * место.TransformVector(Vector3.forward * (границы.extents.z * 0.5f));
            return ОбъёмыКоллайдеров.Объём(сетка);
        }
        if (часть is SphereCollider сфера)
        {
            Vector3 масштаб = сфера.transform.lossyScale;
            float r = сфера.radius * Mathf.Max(Mathf.Abs(масштаб.x), Mathf.Abs(масштаб.y), Mathf.Abs(масштаб.z));
            центр = тело.position + поправка * (сфера.transform.TransformPoint(сфера.center) - тело.transform.position);
            x = Vector3.right * (r * 0.5f); y = Vector3.up * (r * 0.5f); z = Vector3.forward * (r * 0.5f);
            return 4f / 3f * Mathf.PI * r * r * r;
        }
        if (часть is CapsuleCollider капсула)
        {
            Vector3 масштаб = капсула.transform.lossyScale;
            масштаб = new Vector3(Mathf.Abs(масштаб.x), Mathf.Abs(масштаб.y), Mathf.Abs(масштаб.z));
            int d = капсула.direction;
            float r = капсула.radius * Mathf.Max(масштаб[(d + 1) % 3], масштаб[(d + 2) % 3]);
            float h = Mathf.Max(0, капсула.height * масштаб[d] - 2 * r);
            центр = тело.position + поправка * (капсула.transform.TransformPoint(капсула.center) - тело.transform.position);
            Quaternion поворот = поправка * капсула.transform.rotation;
            Vector3 размеры = Vector3.one * r;
            размеры[d] += h * 0.5f;
            x = поворот * Vector3.right * (размеры.x * 0.5f);
            y = поворот * Vector3.up * (размеры.y * 0.5f);
            z = поворот * Vector3.forward * (размеры.z * 0.5f);
            return Mathf.PI * r * r * h + 4f / 3f * Mathf.PI * r * r * r;
        }
        центр = x = y = z = Vector3.zero;
        return 0;
    }

    bool Толкать(Rigidbody тело, float гладь, float время)
    {
        тело.GetComponentsInChildren(false, частиТела);
        геометрияТела.Clear();
        float объёмТела = 0;
        bool заданОбъём = false;
        foreach (Collider часть in частиТела)
            if (часть != null && часть.enabled && часть.isTrigger && часть.attachedRigidbody == тело &&
                часть.TryGetComponent<ОбъёмПлавучести>(out var метка) && метка.isActiveAndEnabled)
                заданОбъём = true;
        foreach (Collider часть in частиТела)
            if (часть != null && часть.enabled && часть.attachedRigidbody == тело &&
                (заданОбъём ? часть.isTrigger && часть.TryGetComponent<ОбъёмПлавучести>(out var метка) && метка.isActiveAndEnabled : !часть.isTrigger))
            {
                float объём = Геометрия(часть, тело, out Vector3 центр, out Vector3 x, out Vector3 y, out Vector3 z);
                if (объём <= 0) continue;
                объёмТела += объём;
                bool действует = !Physics.GetIgnoreLayerCollision(this.объём.gameObject.layer, часть.gameObject.layer) &&
                    !Physics.GetIgnoreCollision(this.объём, часть);
                MeshCollider сетка = часть as MeshCollider;
                геометрияТела.Add(new ГеометрияЧасти { объём = объём, центр = центр, x = x, y = y, z = z,
                    водаДействует = действует, форма = часть, сетка = сетка, образец = сетка != null ? ОбъёмыКоллайдеров.ПолучитьОбразец(сетка) : null });
            }
        if (объёмТела <= 0.000000001f) return false;

        float погружённыйОбъём = 0;
        Vector3 скоростьВоды = Vector3.zero;
        float дно = ГраницыВоды.min.y;
        площадиПогружения.Clear();
        foreach (ГеометрияЧасти часть in геометрияТела)
        {
            if (!часть.водаДействует) continue;
            float объём = часть.объём, мокрыйОбъёмЧасти = 0;
            Vector3 центр = часть.центр, x = часть.x, y = часть.y, z = часть.z;
            float высотаЯчейки = Mathf.Max(0.000001f, 2 * (Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y)));
            for (int i = 0; i < 8; i++)
            {
                float вес = часть.образец != null ? часть.образец.доли[i] : 0.125f;
                if (вес <= 0) continue;
                Vector3 точка;
                if (часть.образец != null)
                {
                    Vector3 мир = часть.сетка.transform.TransformPoint(часть.образец.точки[i]);
                    Quaternion поправка = тело.rotation * Quaternion.Inverse(тело.transform.rotation);
                    точка = тело.position + поправка * (мир - тело.transform.position);
                }
                else точка = центр + ((i & 1) == 0 ? x : -x)
                    + ((i & 2) == 0 ? y : -y) + ((i & 4) == 0 ? z : -z);
                if (!ВнутриГраниц(точка)) continue;
                float глубина = гладь + СмещениеПодготовленныхВолн(точка, время) - точка.y;
                float доля = Mathf.Max(0, Mathf.Clamp01(0.5f + глубина / высотаЯчейки)
                    - Mathf.Clamp01(0.5f + (дно - точка.y) / высотаЯчейки));
                float вытеснение = объём * доля * вес;
                if (вытеснение <= 0) continue;
                мокрыйОбъёмЧасти += вытеснение;
                // Сила Архимеда распределена по объёму. Её момент создаёт крен и дифферент.
                тело.AddForceAtPosition(-Physics.gravity * ((float)_плотность * вытеснение), точка, ForceMode.Force);
                скоростьВоды += СкоростьПодготовленныхВолн(точка, время, Mathf.Max(0, глубина)) * вытеснение;
                погружённыйОбъём += вытеснение;
            }
            if (мокрыйОбъёмЧасти > 0) площадиПогружения.Add((часть, Mathf.Clamp01(мокрыйОбъёмЧасти / объём)));
        }
        if (погружённыйОбъём <= 0) return false;

        // Сопротивление рассчитывается один раз для всего тела. Отдельные точки
        // больше не умножают демпфирование и не создают неустойчивый момент.
        скоростьВоды /= погружённыйОбъём;
        float погружение = Mathf.Clamp01(погружённыйОбъём / объёмТела);
        float dt = Mathf.Max(0.000001f, Time.fixedDeltaTime);
        float плотностьВоды = Mathf.Max(0, (float)_плотность);
        Vector3 относительная = тело.linearVelocity - скоростьВоды;
        Vector3 горизонталь = Vector3.ProjectOnPlane(относительная, Vector3.up);
        float скорость = горизонталь.magnitude;
        if (скорость > 0.000001f && _сопротивление > 0 && плотностьВоды > 0)
        {
            Vector3 направление = горизонталь / скорость;
            float площадь = 0;
            foreach (var запись in площадиПогружения)
                площадь += ПроекцияЧасти(запись.часть, направление) * запись.доля;
            // Точное затухание квадратичного сопротивления при постоянном потоке.
            float k = 0.5f * плотностьВоды * ((float)_сопротивление / 20) * площадь / тело.mass;
            float изменение = (k * скорость * dt) / (1 + k * скорость * dt);
            тело.AddForce(-горизонталь * (тело.mass * изменение), ForceMode.Impulse);
        }
        if (плотностьВоды > 0)
        {
            float масштабПлотности = плотностьВоды / 1000;
            float вертикаль = 1 - Mathf.Exp(-_затуханиеВертикали * погружение * масштабПлотности * dt);
            тело.AddForce(-Vector3.up * (Vector3.Dot(относительная, Vector3.up) * тело.mass * вертикаль), ForceMode.Impulse);

            float вращение = 1 - Mathf.Exp(-_затуханиеВращения * погружение * масштабПлотности * dt);
            Quaternion оси = тело.rotation * тело.inertiaTensorRotation;
            Vector3 угловая = Quaternion.Inverse(оси) * тело.angularVelocity;
            Vector3 момент = оси * Vector3.Scale(тело.inertiaTensor, угловая);
            тело.AddTorque(-момент * вращение, ForceMode.Impulse);
        }
        return true;
    }

    readonly List<(ГеометрияЧасти часть, float доля)> площадиПогружения = new();

    // Площадь проекции учитывает поворот коллайдера. Для сетки используется
    // приближение по её границам с поправкой на отношение объёмов.
    static float ПроекцияЧасти(ГеометрияЧасти часть, Vector3 направление)
    {
        Vector3 a = часть.x * 4, b = часть.y * 4, c = часть.z * 4;
        if (часть.форма is SphereCollider)
        {
            float r = часть.x.magnitude * 2;
            return Mathf.PI * r * r;
        }
        if (часть.форма is CapsuleCollider капсула)
        {
            Vector3 ось = капсула.direction == 0 ? a : капсула.direction == 1 ? b : c;
            float длина = ось.magnitude;
            float r = Mathf.Min(a.magnitude, Mathf.Min(b.magnitude, c.magnitude)) * 0.5f;
            float вдоль = длина > 0 ? Mathf.Clamp01(Mathf.Abs(Vector3.Dot(ось / длина, направление))) : 1;
            return Mathf.PI * r * r + 2 * r * Mathf.Max(0, длина - 2 * r) * Mathf.Sqrt(1 - вдоль * вдоль);
        }
        Vector3 ab = Vector3.Cross(a, b), bc = Vector3.Cross(b, c), ca = Vector3.Cross(c, a);
        float площадь = Mathf.Abs(Vector3.Dot(направление, ab)) + Mathf.Abs(Vector3.Dot(направление, bc))
            + Mathf.Abs(Vector3.Dot(направление, ca));
        if (часть.форма is MeshCollider)
        {
            float границы = Mathf.Abs(Vector3.Dot(ab, c));
            if (границы > 0) площадь *= Mathf.Pow(Mathf.Clamp01(часть.объём / границы), 0.4f);
        }
        return площадь;
    }

    bool ВнутриГраниц(Vector3 точка)
    {
        Bounds границы = ГраницыВоды;
        точка.y = Mathf.Clamp(точка.y, границы.min.y, границы.max.y);
        if (объём is BoxCollider коробка)
        {
            Vector3 local = коробка.transform.InverseTransformPoint(точка) - коробка.center;
            Vector3 half = коробка.size * 0.5f, scale = коробка.transform.lossyScale;
            // Допуск задаётся в мировых метрах, чтобы большой объект не расширял берег на метры.
            float eps = Mathf.Max(0.0001f, 0.00000012f * Mathf.Max(Mathf.Abs(точка.x), Mathf.Abs(точка.z)));
            return Mathf.Abs(local.x) <= half.x + eps / Mathf.Max(0.000001f, Mathf.Abs(scale.x)) &&
                   Mathf.Abs(local.y) <= half.y + eps / Mathf.Max(0.000001f, Mathf.Abs(scale.y)) &&
                   Mathf.Abs(local.z) <= half.z + eps / Mathf.Max(0.000001f, Mathf.Abs(scale.z));
        }
        return (объём.ClosestPoint(точка) - точка).sqrMagnitude < 0.000001f;
    }

    internal Vector3 ДвижениеВолны(Vector3 точка)
    {
        float время = ВремяПоверхности;
        float глубина = Mathf.Max(0, Гладь + СмещениеВолны(точка, время) - точка.y);
        return Vector3.ProjectOnPlane(СкоростьВолны(точка, время, глубина), Vector3.up);
    }

    Vector3 СкоростьВолны(Vector3 точка, float время, float глубина)
    {
        ПодготовитьВолны();
        return СкоростьПодготовленныхВолн(точка, время, глубина);
    }

    Vector3 СкоростьПодготовленныхВолн(Vector3 точка, float время, float глубина)
    {
        Vector2 перенос = Перенос;
        Vector3 скоростьВоды = new Vector3(перенос.x, 0, перенос.y);
        if (Размах <= 0) return скоростьВоды;
        float глубинаВодоёма = глубинаДляВолн;
        Vector2 положение = new Vector2(точка.x, точка.z) - (_смещатьВолныПереносом ? перенос : Vector2.zero) * время;
        for (int i = 0; i < подготовленныеВолны.Length; i++)
        {
            Составляющая волна = подготовленныеВолны[i];
            Vector2 направление = волна.направление;
            float амплитуда = волна.амплитуда, частота = волна.частота, скорость = волна.скорость;
            float фаза = Фаза(волна, i, положение, время);
            float d = Mathf.Clamp(глубина, 0, глубинаВодоёма);
            // Эквивалент гиперболических функций с устойчивым расчётом на большой глубине.
            float затухание = Mathf.Exp(-частота * d);
            float отражение = Mathf.Exp(-частота * (2 * глубинаВодоёма - d));
            float горизонталь = (затухание + отражение) * волна.нормировка;
            float вертикаль = (затухание - отражение) * волна.нормировка;
            float вдоль = амплитуда * скорость * горизонталь * Mathf.Cos(фаза);
            float вверх = амплитуда * скорость * вертикаль * Mathf.Sin(фаза);
            скоростьВоды += new Vector3(направление.x * вдоль, вверх, направление.y * вдоль);
        }
        return скоростьВоды;
    }

    MeshFilter фильтр;
    Mesh исходнаяСетка, сетка;
    Vector3[] основаВолн, вершиныВолн;
    float верхСетки;
    Matrix4x4 последняяМатрицаСетки;
    float последняяГладь;
    bool сеткаОбновлена, сеткаСтатична;
    Matrix4x4 матрицаГраницСетки;
    float размахГраницСетки = -1, гладьГраницСетки;
    Bounds исходныеГраницыСетки;

    void LateUpdate()
    {
        if (сетка == null)
        {
            if (!TryGetComponent(out фильтр) || фильтр.sharedMesh == null || фильтр.sharedMesh.name != "Cube" || !(Объём is BoxCollider))
            { ПередатьНастройкиПоверхности(); return; }
            исходнаяСетка = фильтр.sharedMesh;
            СоздатьСеткуВолн(исходнаяСетка.bounds);
        }
        if (фильтр.sharedMesh == исходнаяСетка) фильтр.sharedMesh = сетка;
        if (фильтр.sharedMesh != сетка) { ПередатьНастройкиПоверхности(); return; }
        ПередатьНастройкиПоверхности();

        ОбновитьГраницыСетки();
        // Физика воды продолжает работать вне камеры. Деформация вершин нужна
        // только когда рендерер виден хотя бы одной камере, включая тени.
        if (отрисовщикВоды != null && !отрисовщикВоды.isVisible) return;
        ОбновитьСетку(ВремяПоверхности);
    }

    void ОбновитьГраницыСетки()
    {
        Matrix4x4 матрица = transform.localToWorldMatrix;
        float гладь = Гладь, размах = Размах;
        if (размахГраницСетки == размах && гладьГраницСетки == гладь && матрицаГраницСетки == матрица) return;
        Bounds границы = исходныеГраницыСетки;
        // Запас учитывает перемещение поверхности к уровню коллайдера и её наклон.
        Vector3 верх = transform.TransformPoint(new Vector3(границы.center.x, верхСетки, границы.center.z));
        float запас = Mathf.Abs(гладь - верх.y) + размах +
            Mathf.Abs(transform.TransformVector(Vector3.right * границы.extents.x).y) +
            Mathf.Abs(transform.TransformVector(Vector3.forward * границы.extents.z).y);
        Vector3 отступ = transform.InverseTransformVector(Vector3.up * запас);
        границы.Expand(new Vector3(Mathf.Abs(отступ.x), Mathf.Abs(отступ.y), Mathf.Abs(отступ.z)) * 2);
        сетка.bounds = границы;
        матрицаГраницСетки = матрица;
        гладьГраницСетки = гладь;
        размахГраницСетки = размах;
    }

    bool ИспользоватьШейдерВоды()
    {
        if (отрисовщикВоды == null) TryGetComponent(out отрисовщикВоды);
        return отрисовщикВоды != null && отрисовщикВоды.sharedMaterial != null &&
            отрисовщикВоды.sharedMaterial.shader.name == "Runity/Вода";
    }

    Vector2 фокусСетки = new(float.NaN, float.NaN);
    Vector2 масштабСетки;
    bool сеткаГП;
    int размерСеткиX, размерСеткиZ;
    int[] исходныеТреугольники;
    Vector2[] исходныеУФ;
    readonly List<Vector3> вершиныДляКамеры = new();
    readonly List<Vector3> нормалиДляКамеры = new();
    readonly List<int> треугольникиДляКамеры = new();

    // Плотная сетка возле камеры и геометрически растущий шаг вдали.
    // Число вершин ограничено независимо от площади водоёма.
    static float[] ОсьСетки(float min, float max, float focus, float scale)
    {
        if (max <= min) return new[] { min };
        double s = System.Math.Max(0.000001, System.Math.Abs((double)scale));
        double span = ((double)max - min) * s;
        float[] Равномерно(int n)
        {
            // Проверка представимости нужна при очень больших координатах Unity.
            while (true)
            {
                float[] a = new float[n + 1];
                a[0] = min; a[n] = max;
                bool порядок = true;
                for (int i = 1; i < n; i++) a[i] = (float)(min + ((double)max - min) * i / n);
                for (int i = 1; i <= n; i++) if (a[i] <= a[i - 1]) { порядок = false; break; }
                if (порядок || n == 1) return a;
                n = System.Math.Max(1, n / 2);
            }
        }
        if (span <= 64) return Равномерно(Mathf.Clamp(Mathf.CeilToInt((float)(span / 0.5)), 8, 128));

        double f = float.IsNaN(focus) || float.IsInfinity(focus) ? ((double)min + max) * 0.5 : focus;
        f = System.Math.Max(min + 16 / s, System.Math.Min(max - 16 / s, f));
        float[] result = new float[129];
        result[64] = (float)f;
        void Сторона(int sign, float edge)
        {
            double length = System.Math.Abs(((double)edge - f) * s);
            // Если до края меньше 32 м, все 64 сегмента должны поместиться в эту длину.
            if (length <= 32)
            {
                for (int i = 1; i <= 64; i++)
                    result[64 + sign * i] = (float)(f + sign * length * i / (64 * s));
            }
            else
            {
                for (int i = 1; i <= 32; i++)
                    result[64 + sign * i] = (float)(f + sign * i * 0.5 / s);
                double remaining = length - 16;
                double Sum(double q)
                {
                    double sum = 0, step = 0.5;
                    for (int k = 0; k < 32; k++) { sum += step; step *= q; }
                    return sum;
                }
                double lo = 1, hi = 2;
                while (Sum(hi) < remaining) hi *= 2;
                for (int j = 0; j < 48; j++)
                {
                    double q = (lo + hi) * 0.5;
                    if (Sum(q) < remaining) lo = q; else hi = q;
                }
                double ratio = (lo + hi) * 0.5, offset = 16, step = 0.5;
                for (int i = 1; i <= 32; i++)
                {
                    offset += step; step *= ratio;
                    result[64 + sign * (32 + i)] = (float)(f + sign * offset / s);
                }
            }
            result[64 + sign * 64] = edge;
        }
        Сторона(-1, min); Сторона(1, max);
        for (int i = 1; i < result.Length; i++)
            if (result[i] <= result[i - 1] || result[i] < min || result[i] > max)
                return Равномерно(128);
        return result;
    }

    void ОбновитьСеткуДляКамеры()
    {
        if (сетка == null) return;
        Camera камера = Camera.main;
#if UNITY_EDITOR
        if (!Application.isPlaying && SceneView.lastActiveSceneView != null)
            камера = SceneView.lastActiveSceneView.camera;
#endif
        Bounds b = исходныеГраницыСетки;
        Vector3 local = камера != null ? transform.InverseTransformPoint(камера.transform.position) : b.center;
        float sx = Mathf.Max(0.000001f, transform.TransformVector(Vector3.right).magnitude);
        float sz = Mathf.Max(0.000001f, transform.TransformVector(Vector3.forward).magnitude);
        float x = Mathf.Clamp(Mathf.Round(local.x * sx / 16) * 16 / sx, b.min.x, b.max.x);
        float z = Mathf.Clamp(Mathf.Round(local.z * sz / 16) * 16 / sz, b.min.z, b.max.z);
        Vector2 focus = new(x, z), scale = new(sx, sz);
        if (сеткаГП && фокусСетки.Equals(focus) && масштабСетки.Equals(scale)) return;
        фокусСетки = focus; масштабСетки = scale;
        float[] xs = ОсьСетки(b.min.x, b.max.x, x, sx), zs = ОсьСетки(b.min.z, b.max.z, z, sz);
        bool новаяТопология = !сеткаГП || размерСеткиX != xs.Length || размерСеткиZ != zs.Length;
        вершиныДляКамеры.Clear();
        if (новаяТопология) { нормалиДляКамеры.Clear(); треугольникиДляКамеры.Clear(); }
        for (int j = 0; j < zs.Length; j++)
        for (int i = 0; i < xs.Length; i++)
        {
            вершиныДляКамеры.Add(new Vector3(xs[i], верхСетки, zs[j]));
            if (!новаяТопология) continue;
            нормалиДляКамеры.Add(Vector3.up);
            if (i == xs.Length - 1 || j == zs.Length - 1) continue;
            int k = j * xs.Length + i;
            треугольникиДляКамеры.Add(k); треугольникиДляКамеры.Add(k + xs.Length); треугольникиДляКамеры.Add(k + 1);
            треугольникиДляКамеры.Add(k + 1); треугольникиДляКамеры.Add(k + xs.Length); треугольникиДляКамеры.Add(k + xs.Length + 1);
        }
        if (новаяТопология)
        {
            сетка.Clear();
            сетка.SetVertices(вершиныДляКамеры);
            сетка.SetNormals(нормалиДляКамеры);
            сетка.SetTriangles(треугольникиДляКамеры, 0);
            размерСеткиX = xs.Length; размерСеткиZ = zs.Length;
        }
        else сетка.SetVertices(вершиныДляКамеры, 0, вершиныДляКамеры.Count, MeshUpdateFlags.DontRecalculateBounds);
        сеткаГП = true;
        размахГраницСетки = -1;
    }

    void ОбновитьСетку(float время)
    {
        if (ИспользоватьШейдерВоды())
        {
            ОбновитьСеткуДляКамеры();
            ОбновитьГраницыСетки();
            return;
        }
        if (сеткаГП)
        {
            // При смене материала восстанавливаем исходную сетку для расчёта на CPU.
            сетка.Clear();
            сетка.SetVertices(основаВолн);
            сетка.SetUVs(0, исходныеУФ);
            сетка.SetTriangles(исходныеТреугольники, 0);
            сеткаГП = false; сеткаОбновлена = false; размахГраницСетки = -1;
        }
        ОбновитьГраницыСетки();
        float гладь = Гладь;
        bool статична = !_рисоватьВолны || Размах <= 0;
        Matrix4x4 матрица = transform.localToWorldMatrix;
        if (статична && сеткаОбновлена && сеткаСтатична && последняяМатрицаСетки == матрица && последняяГладь == гладь) return;
        if (!статична) ПодготовитьВолны();
        for (int i = 0; i < основаВолн.Length; i++)
        {
            Vector3 вершина = основаВолн[i];
            if (Mathf.Approximately(вершина.y, верхСетки))
            {
                Vector3 мир = transform.TransformPoint(вершина);
                float смещение = статична ? 0 : СмещениеПодготовленныхВолн(мир, время);
                вершина += transform.InverseTransformVector(Vector3.up * (гладь + смещение - мир.y));
            }
            вершиныВолн[i] = вершина;
        }
        сетка.SetVertices(вершиныВолн, 0, вершиныВолн.Length, MeshUpdateFlags.DontRecalculateBounds);
        сетка.RecalculateNormals();
        последняяМатрицаСетки = матрица;
        последняяГладь = гладь;
        сеткаСтатична = статична;
        сеткаОбновлена = true;
    }

    readonly Vector4[] данныеВолн = new Vector4[7];
    readonly Vector4[] движениеВолн = new Vector4[7];

    void НастроитьСвойстваПоверхности(MaterialPropertyBlock свойства)
    {
        Vector2 направление = _направлениеВолн.sqrMagnitude > 0.0001f ? _направлениеВолн.normalized : Vector2.right;
        Vector2 перенос = _смещатьВолныПереносом ? Перенос : Vector2.zero;
        свойства.SetVector("_Flow", new Vector4(перенос.x, перенос.y, 0, 0));
        свойства.SetVector("_WaveDirection", new Vector4(направление.x, направление.y, 0, 0));
        свойства.SetFloat("_WaveStrength", _рисоватьВолны ? Mathf.Clamp01((float)_высотаВолн / 0.2f) : 0);
        свойства.SetFloat("_WaveSpeed", _скоростьВолн);
        ПодготовитьВолны();
        for (int i = 0; i < подготовленныеВолны.Length; i++)
        {
            Составляющая w = подготовленныеВолны[i];
            данныеВолн[i] = new Vector4(w.направление.x, w.направление.y, w.частота, w.амплитуда);
            движениеВолн[i] = new Vector4(w.скорость, i * 1.73f, 0, 0);
        }
        свойства.SetVectorArray("_WaveData", данныеВолн);
        свойства.SetVectorArray("_WaveMotion", движениеВолн);
        свойства.SetFloat("_WaveCount", подготовленныеВолны.Length);
        свойства.SetFloat("_SurfaceTime", ВремяПоверхности);
        свойства.SetFloat("_SurfaceY", Гладь);
        свойства.SetFloat("_GpuWaves", сетка != null ? 1 : 0);
    }

    void ПередатьНастройкиПоверхности()
    {
        if (отрисовщикВоды == null) TryGetComponent(out отрисовщикВоды);
        Material материал = отрисовщикВоды != null ? отрисовщикВоды.sharedMaterial : null;
        if (материал == null || материал.shader.name != "Runity/Вода") return;
        свойстваВоды ??= new MaterialPropertyBlock();
        отрисовщикВоды.GetPropertyBlock(свойстваВоды);
        НастроитьСвойстваПоверхности(свойстваВоды);
        былаМаскаЛодки = НастроитьМаскиЛодок(свойстваВоды, Лодка.Активные) > 0;
        отрисовщикВоды.SetPropertyBlock(свойстваВоды);
    }

    // Вода вырезается в пространстве корпуса, поэтому маска движется вместе с лодкой.
    int НастроитьМаскиЛодок(MaterialPropertyBlock свойства, IEnumerable<Лодка> лодки)
    {
        int число = 0;
        Bounds границы = ГраницыВоды;
        foreach (Лодка лодка in лодки)
        {
            if (лодка == null || !лодка.isActiveAndEnabled || !лодка.вырезатьВоду ||
                !лодка.gameObject.scene.GetPhysicsScene().Equals(gameObject.scene.GetPhysicsScene())) continue;
            лодка.GetComponentsInChildren(false, объёмыЛодки);
            Rigidbody корпус = лодка.GetComponent<Rigidbody>();
            bool естьОбъёмы = false;
            foreach (ОбъёмПлавучести метка in объёмыЛодки)
            {
                if (метка == null || !метка.isActiveAndEnabled || метка.коробка == null || !метка.коробка.enabled ||
                    метка.коробка.attachedRigidbody != корпус) continue;
                естьОбъёмы = true;
                BoxCollider box = метка.коробка;
                Transform t = box.transform;
                Vector3 center = t.TransformPoint(box.center);
                Vector3 scale = t.lossyScale;
                float radius = Vector3.Scale(box.size * 0.5f, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z))).magnitude;
                if (границы.SqrDistance(center) > radius * radius || число == пределМасокЛодок) continue;
                границыЛодок[число] = new Vector4(center.x, center.y, center.z, radius * radius);
                матрицыЛодок[число] = Matrix4x4.TRS(box.center, Quaternion.identity, box.size).inverse * t.worldToLocalMatrix;
                типыМасок[число++] = new Vector4(1, 0, 0, 0);
            }
            if (естьОбъёмы || число == пределМасокЛодок) continue;
            Vector3 масштаб = лодка.transform.lossyScale;
            float радиус = 3 * Mathf.Max(Mathf.Abs(масштаб.x), Mathf.Abs(масштаб.y), Mathf.Abs(масштаб.z));
            if (границы.SqrDistance(лодка.transform.position) > радиус * радиус) continue;
            Vector3 центр = лодка.transform.position;
            границыЛодок[число] = new Vector4(центр.x, центр.y, центр.z, радиус * радиус);
            матрицыЛодок[число] = лодка.transform.worldToLocalMatrix;
            типыМасок[число++] = Vector4.zero;
        }
        свойства.SetFloat("_BoatCount", число);
        if (число > 0)
        {
            свойства.SetMatrixArray("_BoatMatrices", матрицыЛодок);
            свойства.SetVectorArray("_BoatBounds", границыЛодок);
            свойства.SetVectorArray("_BoatMaskTypes", типыМасок);
        }
        return число;
    }

#if UNITY_EDITOR
    internal static void ПометитьПредпросмотр() => ПредпросмотрВоды.ПометитьСписок();
#endif

    void СоздатьСеткуВолн(Bounds границы)
    {
        исходныеГраницыСетки = границы;
        фокусСетки = new Vector2(float.NaN, float.NaN);
        сеткаГП = false;
        var вершины = new List<Vector3>();
        var треугольники = new List<int>();
        var текстура = new List<Vector2>();
        Vector3 минимум = границы.min;
        Vector3 x = Vector3.right * границы.size.x;
        Vector3 y = Vector3.up * границы.size.y;
        Vector3 z = Vector3.forward * границы.size.z;
        int поX = Mathf.Clamp(Mathf.CeilToInt(ГраницыВоды.size.x * 2), 8, 64);
        int поZ = Mathf.Clamp(Mathf.CeilToInt(ГраницыВоды.size.z * 2), 8, 64);

        void Грань(Vector3 начало, Vector3 u, Vector3 v, int ширина, int высота)
        {
            int старт = вершины.Count;
            for (int j = 0; j <= высота; j++)
            for (int i = 0; i <= ширина; i++)
            {
                float a = (float)i / ширина, b = (float)j / высота;
                вершины.Add(начало + u * a + v * b);
                текстура.Add(new Vector2(a, b));
                if (i == ширина || j == высота) continue;
                int k = старт + j * (ширина + 1) + i;
                int следующий = k + ширина + 1;
                треугольники.Add(k); треугольники.Add(k + 1); треугольники.Add(следующий);
                треугольники.Add(k + 1); треугольники.Add(следующий + 1); треугольники.Add(следующий);
            }
        }

        Грань(минимум + y, z, x, поZ, поX);

        верхСетки = границы.max.y;
        основаВолн = вершины.ToArray();
        вершиныВолн = new Vector3[основаВолн.Length];
        сетка = new Mesh { name = "Поверхность воды", hideFlags = HideFlags.DontSave };
        сеткаОбновлена = false;
        размахГраницСетки = -1;
        сетка.MarkDynamic();
        сетка.SetVertices(вершины);
        исходныеУФ = текстура.ToArray();
        исходныеТреугольники = треугольники.ToArray();
        сетка.SetUVs(0, исходныеУФ);
        сетка.SetTriangles(исходныеТреугольники, 0);
    }

    Volume подводныйЭффект;
    VolumeProfile стандартныйПрофиль;

    void НастроитьПодводныйЭффект(ScriptableRenderContext контекст, Camera камера)
    {
        if (!_подводныйЦвет || камера.cameraType != CameraType.Game ||
            !ПодПоверхностью(камера.transform.position, out float поверхность)) return;

        if (подводныйЭффект == null)
        {
            var объект = new GameObject("Подводный эффект") { hideFlags = HideFlags.HideAndDontSave, layer = gameObject.layer };
            объект.transform.SetParent(transform, false);
            подводныйЭффект = объект.AddComponent<Volume>();
            подводныйЭффект.isGlobal = true;
            подводныйЭффект.priority = 100;
        }
        if (_подводныйПрофиль == null && стандартныйПрофиль == null)
        {
            стандартныйПрофиль = ScriptableObject.CreateInstance<VolumeProfile>();
            ColorAdjustments цвет = стандартныйПрофиль.Add<ColorAdjustments>();
            цвет.colorFilter.Override(new Color(0.52f, 0.81f, 0.95f));
            цвет.saturation.Override(-15);
        }

        подводныйЭффект.sharedProfile = _подводныйПрофиль != null ? _подводныйПрофиль : стандартныйПрофиль;
        подводныйЭффект.weight = Mathf.Clamp01((поверхность - камера.transform.position.y) / 0.35f);
    }

    void ЗакончитьПодводныйЭффект(ScriptableRenderContext контекст, Camera камера)
    {
        if (подводныйЭффект != null) подводныйЭффект.weight = 0;
    }

#if UNITY_EDITOR
    // Предпросмотр использует временный объект и восстанавливает исходный рендерер перед сохранением.
    [InitializeOnLoad]
    static class ПредпросмотрВоды
    {
        sealed class Запись
        {
            public GameObject объект;
            public Mesh сетка;
            public Mesh исходнаяСетка;
            public MeshRenderer оригинал;
            public bool скрыт;
            public MeshRenderer рендерер;
            public readonly MaterialPropertyBlock свойства = new();
        }

        static readonly Dictionary<Вода, Запись> записи = new();
        static readonly List<Вода> удалить = new();
        static Вода[] водыНаСцене = System.Array.Empty<Вода>();
        static Лодка[] лодкиНаСцене = System.Array.Empty<Лодка>();
        static readonly List<Plane[]> плоскостиКамер = new();
        static volatile bool обновитьСписок = true;
        static double следующийКадр;
        static double начало = EditorApplication.timeSinceStartup;
        internal static float Время => (float)(EditorApplication.timeSinceStartup - начало);

        static ПредпросмотрВоды()
        {
            EditorApplication.update += Обновить;
            EditorApplication.hierarchyChanged += ПометитьСписок;
            AssemblyReloadEvents.beforeAssemblyReload += Очистить;
            EditorApplication.playModeStateChanged += СменаРежима;
            UnityEditor.SceneManagement.EditorSceneManager.sceneSaving += ПриСохранении;
            EditorApplication.quitting += Очистить;
        }

        internal static void ПометитьСписок() => обновитьСписок = true;

        static bool Видна(Bounds границы)
        {
            foreach (Plane[] плоскости in плоскостиКамер)
                if (GeometryUtility.TestPlanesAABB(плоскости, границы)) return true;
            return false;
        }

        static void СменаРежима(PlayModeStateChange режим)
        {
            if (режим == PlayModeStateChange.ExitingEditMode || режим == PlayModeStateChange.ExitingPlayMode)
                Очистить();
        }

        static void ПриСохранении(UnityEngine.SceneManagement.Scene сцена, string путь) => Очистить();

        internal static void Убрать(Вода вода)
        {
            if (!записи.TryGetValue(вода, out Запись запись)) return;
            записи.Remove(вода);
            if (запись.оригинал != null) запись.оригинал.forceRenderingOff = запись.скрыт;
            if (запись.объект != null) DestroyImmediate(запись.объект);
            if (запись.сетка != null) DestroyImmediate(запись.сетка);
            if (вода != null)
            {
                вода.сетка = null;
            }
        }

        static void Очистить()
        {
            удалить.Clear();
            удалить.AddRange(записи.Keys);
            foreach (Вода вода in удалить) Убрать(вода);
        }

        static void Обновить()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneView.sceneViews.Count == 0)
            {
                if (записи.Count > 0) Очистить();
                return;
            }
            double сейчас = EditorApplication.timeSinceStartup;
            if (сейчас < следующийКадр) return;
            следующийКадр = сейчас + 1.0 / 15;
            if (обновитьСписок)
            {
                обновитьСписок = false;
                водыНаСцене = Object.FindObjectsByType<Вода>();
                лодкиНаСцене = Object.FindObjectsByType<Лодка>();
            }
            плоскостиКамер.Clear();
            foreach (SceneView окно in SceneView.sceneViews)
                if (окно != null && окно.camera != null) плоскостиКамер.Add(GeometryUtility.CalculateFrustumPlanes(окно.camera));

            удалить.Clear();
            foreach (var пара in записи)
            {
                Вода вода = пара.Key;
                if (вода == null || !вода.isActiveAndEnabled || пара.Value.оригинал == null ||
                    !пара.Value.оригинал.enabled || пара.Value.объект == null ||
                    вода.GetComponent<MeshFilter>() == null || вода.GetComponent<MeshFilter>().sharedMesh != пара.Value.исходнаяСетка ||
                    (пара.Value.сетка != null) != (пара.Value.исходнаяСетка != null && пара.Value.исходнаяСетка.name == "Cube"))
                    удалить.Add(вода);
            }
            foreach (Вода вода in удалить) Убрать(вода);

            foreach (Вода вода in водыНаСцене)
            {
                if (вода == null || !вода.isActiveAndEnabled || !вода.gameObject.scene.IsValid()) continue;
                if (!записи.TryGetValue(вода, out Запись запись))
                {
                    Collider объём = вода.GetComponent<Collider>();
                    MeshFilter фильтр = вода.GetComponent<MeshFilter>();
                    MeshRenderer рендерер = вода.GetComponent<MeshRenderer>();
                    if (!(объём is BoxCollider) || фильтр == null || фильтр.sharedMesh == null ||
                        рендерер == null || !рендерер.enabled) continue;

                    вода.объём = объём;
                    Mesh исходная = фильтр.sharedMesh;
                    if (исходная.name == "Cube")
                        вода.СоздатьСеткуВолн(исходная.bounds);
                    var объект = new GameObject("Предпросмотр воды") { hideFlags = HideFlags.HideAndDontSave };
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(объект, вода.gameObject.scene);
                    объект.AddComponent<MeshFilter>().sharedMesh = вода.сетка != null ? вода.сетка : исходная;
                    MeshRenderer копия = объект.AddComponent<MeshRenderer>();
                    копия.sharedMaterials = рендерер.sharedMaterials;
                    объект.layer = вода.gameObject.layer;
                    запись = new Запись { объект = объект, сетка = вода.сетка, исходнаяСетка = исходная,
                        оригинал = рендерер, рендерер = копия, скрыт = рендерер.forceRenderingOff };
                    записи.Add(вода, запись);
                    рендерер.forceRenderingOff = true;
                }
                Transform место = запись.объект.transform;
                место.SetPositionAndRotation(вода.transform.position, вода.transform.rotation);
                место.localScale = вода.transform.lossyScale;
                запись.рендерер.sharedMaterials = запись.оригинал.sharedMaterials;
                запись.оригинал.GetPropertyBlock(запись.свойства);
                вода.НастроитьСвойстваПоверхности(запись.свойства);
                вода.НастроитьМаскиЛодок(запись.свойства, лодкиНаСцене);
                запись.свойства.SetFloat("_PreviewTime", Время);
                запись.рендерер.SetPropertyBlock(запись.свойства);
                Bounds границы = запись.оригинал.bounds;
                границы.Expand(2 * вода.Размах);
                if (запись.сетка != null && Видна(границы)) вода.ОбновитьСетку(Время);
            }
            if (записи.Count > 0) SceneView.RepaintAll();
        }
    }
#endif
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Вода))]
internal class ВодаEditor : RunityEditor<Вода>
{
    static readonly GUIContent[] режимыПереноса =
    {
        new GUIContent("Отключён"),
        new GUIContent("По направлению волн"),
        new GUIContent("Независимое течение"),
        new GUIContent("Со скоростью волн")
    };

    static bool ПоказыватьСкоростьПереноса(Вода вода) =>
        вода.режимПереноса == РежимПереносаВоды.НезависимоеНаправление ||
        вода.режимПереноса == РежимПереносаВоды.ПоНаправлениюВолн && вода.ВолныЕсть;

    protected override void Отрисовать()
    {
        ДиагностикаТриггераИнспектора.Отрисовать(components);

        Пробел();

        ОсновноеЕсли(true, nameof(Вода.плотность), nameof(Вода.сопротивление), nameof(Вода.затуханиеВертикали), nameof(Вода.затуханиеВращения));
        Поле("Плотность воды (кг/м³)", x => x.плотность, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Сопротивление потоку", x => x.сопротивление, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Торможение вверх/вниз", x => x.затуханиеВертикали, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Торможение вращения", x => x.затуханиеВращения, (title, value) => EditorGUILayout.FloatField(title, value));
        Пробел();
        Поле("Волны на поверхности", x => x.рисоватьВолны, ФлажокПоле);
        ОсновноеЕсли(true, nameof(Вода.скоростьВолн), nameof(Вода.направлениеВолн), nameof(Вода.направлениеПереноса), nameof(Вода.скоростьПереноса));
        if (ЕстьВыбранный(x => x.рисоватьВолны))
        {
            ПолеДля(x => x.рисоватьВолны, "Высота волн (м)", x => x.высотаВолн, (t, v) => EditorGUILayout.FloatField(t, v));
            ПолеДля(x => x.рисоватьВолны, "Темп волн (×)", x => x.скоростьВолн, (t, v) => EditorGUILayout.FloatField(t, v));
        }
        if (ЕстьВыбранный(x => x.рисоватьВолны))
            ДляВыбранных(x => x.рисоватьВолны, () => НаправлениеПоле("Направление волн", x => x.направлениеВолн));
        Поле("Перенос объектов", x => x.режимПереноса,
            (t, v) => (РежимПереносаВоды)EditorGUILayout.Popup(t, (int)v, режимыПереноса));
        if (ЕстьВыбранный(x => Вода.ПереносЗависитОтВолн(x.режимПереноса) && !x.ВолныЕсть))
            EditorGUILayout.HelpBox("Перенос от волн приостановлен. Включите волны и задайте высоту больше нуля. Настройки переноса сохраняются.", MessageType.Info);
        if (ЕстьВыбранный(x => x.режимПереноса == РежимПереносаВоды.НезависимоеНаправление))
            ДляВыбранных(x => x.режимПереноса == РежимПереносаВоды.НезависимоеНаправление,
                () => НаправлениеПоле("Направление течения", x => x.направлениеПереноса));
        if (ЕстьВыбранный(ПоказыватьСкоростьПереноса))
            ПолеДля(ПоказыватьСкоростьПереноса, "Скорость переноса (м/с)", x => x.скоростьПереноса, (t, v) => EditorGUILayout.FloatField(t, v));
        Поле("Подводный цвет камеры", x => x.подводныйЦвет, ФлажокПоле);
        if (ЕстьВыбранный(x => x.подводныйЦвет))
            ПолеДля(x => x.подводныйЦвет, "Подводный профиль URP", x => x.подводныйПрофиль, (t, v) => ПолеОбъекта<VolumeProfile>(t, v));
        Отметить(nameof(Вода.высотаВолн), nameof(Вода.скоростьВолн), nameof(Вода.направлениеВолн), nameof(Вода.направлениеПереноса),
            nameof(Вода.скоростьПереноса), nameof(Вода.подводныйПрофиль));

        Пробел();

        НачатьСобытия();
        ОтобразитьСобытие("При погружении", "_приПогружении");
        ЗакончитьСобытия();
    }
}
#endif
