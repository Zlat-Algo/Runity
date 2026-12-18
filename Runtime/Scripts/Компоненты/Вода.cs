using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 3D-вода: физические тела в ней всплывают, качаются на волнах и тормозятся водой, а Персонаж в ней плавает (пробел - вверх).
/// Тело плавает, если его масса на кубометр (по размеру коллайдера) меньше плотности воды, иначе тонет. Верх коллайдера - поверхность воды.
/// Нужен коллайдер-триггер на весь объём воды
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Окружение/Вода 3D")]
public class Вода : RunityComponent
{
    static readonly HashSet<Вода> воды = new HashSet<Вода>();

    protected override void OnEnable()
    {
        if (!Application.isPlaying) return;
        воды.Add(this);
        RenderPipelineManager.beginCameraRendering += НастроитьПодводныйЭффект;
        RenderPipelineManager.endCameraRendering += ЗакончитьПодводныйЭффект;
    }

    protected override void OnDisable()
    {
        воды.Remove(this);
        RenderPipelineManager.beginCameraRendering -= НастроитьПодводныйЭффект;
        RenderPipelineManager.endCameraRendering -= ЗакончитьПодводныйЭффект;
        вВоде.Clear();
        мокрыеТела.Clear();
        foreach (Rigidbody тело in сглаживаемыеТела) ВернутьИнтерполяцию(тело);
        сглаживаемыеТела.Clear();
        if (фильтр != null && фильтр.sharedMesh == сетка) фильтр.sharedMesh = исходнаяСетка;
        if (сетка != null) Destroy(сетка);
        сетка = null;
        if (подводныйЭффект != null) Destroy(подводныйЭффект.gameObject);
        if (стандартныйПрофиль != null) Destroy(стандартныйПрофиль);
        подводныйЭффект = null;
        стандартныйПрофиль = null;
    }

    [SerializeField] bool _рисоватьВолны = true;
    /// <summary>Деформирует поверхность стандартной кубической модели воды во время игры</summary>
    public Флажок рисоватьВолны { get => _рисоватьВолны; set => _рисоватьВолны = value; }

    [SerializeField] bool _подводныйЦвет = true;
    /// <summary>Меняет цвет картинки камеры под водой в URP, если у камеры включена постобработка</summary>
    public Флажок подводныйЦвет { get => _подводныйЦвет; set => _подводныйЦвет = value; }

    [SerializeField] VolumeProfile _подводныйПрофиль;
    /// <summary>Свой профиль эффектов URP для камеры под водой. Пусто — стандартный голубой оттенок</summary>
    public VolumeProfile подводныйПрофиль { get => _подводныйПрофиль; set => _подводныйПрофиль = value; }

    [SerializeField] Дробное _плотность = 1000;
    /// <summary>
    /// Плотность воды. Тело плавает, если его масса на кубометр меньше: кубик 1×1×1 с массой 1 плавает, машина массой 1000 тонет
    /// </summary>
    public Дробное плотность { get => _плотность; set => _плотность = Mathf.Max(0, value); }

    [SerializeField] Дробное _сопротивление = 2;
    /// <summary>
    /// Насколько вода тормозит движение и вращение. Больше - тела быстрее успокаиваются
    /// </summary>
    public Дробное сопротивление { get => _сопротивление; set => _сопротивление = Mathf.Max(0, value); }

    [SerializeField] Дробное _высотаВолн = 0.2;
    /// <summary>
    /// Высота волн. 0 - вода гладкая
    /// </summary>
    public Дробное высотаВолн { get => _высотаВолн; set => _высотаВолн = Mathf.Max(0, value); }

    [SerializeField] Дробное _скоростьВолн = 1;
    /// <summary>
    /// Как быстро бегут волны
    /// </summary>
    public Дробное скоростьВолн { get => _скоростьВолн; set => _скоростьВолн = value; }

    [SerializeField] Vector2 _направлениеВолн = Vector2.right;
    internal Vector2 НаправлениеВолнXZ { get => _направлениеВолн; set => _направлениеВолн = value; }
    /// <summary>Направление распространения волн в мировой плоскости XZ.</summary>
    public Направление3D направлениеВолн
    {
        get => new Vector3(_направлениеВолн.x, 0, _направлениеВолн.y);
        set => _направлениеВолн = new Vector2(((Vector3)value).x, ((Vector3)value).z).normalized;
    }

    [SerializeField] Vector2 _течение;
    internal Vector2 ТечениеXZ { get => _течение; set => _течение = value; }
    /// <summary>Скорость течения в метрах в секунду по мировым осям X и Z.</summary>
    public Направление3D течение
    {
        get => new Vector3(_течение.x, 0, _течение.y);
        set => _течение = new Vector2(((Vector3)value).x, ((Vector3)value).z);
    }

    [SerializeField, КтоКоснулся("Тот, кто упал в воду")] События _приПогружении;
    /// <summary>
    /// Срабатывает, когда тело упало в воду (например, для брызг)
    /// </summary>
    public События приПогружении => _приПогружении;

    // У тела может быть несколько коллайдеров: оно в воде, пока в ней хоть один
    readonly Dictionary<Rigidbody, int> вВоде = new Dictionary<Rigidbody, int>();
    readonly List<Rigidbody> удалить = new List<Rigidbody>();
    readonly HashSet<Rigidbody> кандидаты = new HashSet<Rigidbody>();
    readonly HashSet<Rigidbody> сглаживаемыеТела = new HashSet<Rigidbody>();
    readonly HashSet<Rigidbody> мокрыеТела = new HashSet<Rigidbody>();
    readonly List<Rigidbody> вошли = new List<Rigidbody>();
    Collider[] найденныеКоллайдеры = new Collider[32];
    Collider объём;
    Renderer отрисовщикВоды;
    MaterialPropertyBlock свойстваВоды;
    Vector2 последнееТечение;
    bool течениеПередано;

    float Гладь => объём != null ? объём.bounds.max.y : transform.position.y;
    float Размах => Mathf.Max(0, _высотаВолн) * 0.5f;
    // Rigidbody с Interpolate рисуется на предыдущем физическом интервале.
    float ВремяПоверхности => Time.inFixedTimeStep ? Time.fixedTime : Mathf.Max(0, Time.time - Time.fixedDeltaTime);
    bool ИскатьКоробкой => объём is BoxCollider && Vector3.Dot(transform.up, Vector3.up) > 0.999f;

    void Awake() => объём = GetComponent<Collider>();
    void OnValidate() => объём = GetComponent<Collider>();

    internal static Вода Найти(Vector3 точка)
    {
        Вода результат = null;
        float высшая = float.NegativeInfinity;
        foreach (Вода вода in воды)
        {
            if (!вода.ПодПоверхностью(точка, out float поверхность) || поверхность <= высшая) continue;
            результат = вода;
            высшая = поверхность;
        }
        return результат;
    }

    internal static Вода НайтиРядом(Vector3 точка, float запас)
    {
        foreach (Вода вода in воды)
        {
            if (вода == null || вода.объём == null || !вода.объём.enabled) continue;
            Bounds границы = вода.объём.bounds;
            границы.Expand(2 * Mathf.Max(0, запас));
            if (границы.Contains(точка) && вода.ВнутриГраниц(точка) &&
                точка.y <= (float)вода.ВысотаПоверхности(точка) + запас) return вода;
        }
        return null;
    }

    bool ПодПоверхностью(Vector3 точка, out float поверхность)
    {
        поверхность = ВысотаПоверхности(точка);
        if (объём == null || !объём.enabled || точка.y >= поверхность || точка.y < объём.bounds.min.y) return false;
        // На гребне вода может быть немного выше плоской границы триггера.
        точка.y = Mathf.Min(точка.y, объём.bounds.max.y - 0.001f);
        return (объём.ClosestPoint(точка) - точка).sqrMagnitude < 0.000001f;
    }

    internal void ПриВходеПерсонажа(Персонаж персонаж) => _приПогружении.Вызвать(персонаж.gameObject);

    void Reset()
    {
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
    void Волна(int номер, Vector3 точка, float время, out Vector2 направление, out float амплитуда,
        out float частота, out float скорость, out float фаза)
    {
        Vector3 составляющая = составляющиеВолн[номер];
        float рад = составляющая.x * Mathf.Deg2Rad;
        Vector2 основа = _направлениеВолн.sqrMagnitude > 0.0001f ? _направлениеВолн.normalized : Vector2.right;
        направление = new Vector2(основа.x * Mathf.Cos(рад) - основа.y * Mathf.Sin(рад),
            основа.x * Mathf.Sin(рад) + основа.y * Mathf.Cos(рад));
        частота = составляющая.y;
        амплитуда = Размах * составляющая.z;
        скорость = (float)_скоростьВолн * Mathf.Sqrt(частота / 0.7f);
        фаза = Vector2.Dot(направление, new Vector2(точка.x, точка.z)) * частота - время * скорость + номер * 1.73f;
    }

    float СмещениеВолны(Vector3 точка, float время)
    {
        float высота = 0;
        for (int i = 0; i < составляющиеВолн.Length; i++)
        {
            Волна(i, точка, время, out _, out float амплитуда, out _, out _, out float фаза);
            высота += амплитуда * Mathf.Cos(фаза);
        }
        return высота;
    }

    void OnTriggerEnter(Collider другой)
    {
        Rigidbody тело = другой.attachedRigidbody;
        if (тело == null || тело.isKinematic) return;
        вВоде.TryGetValue(тело, out int было);
        вВоде[тело] = было + 1;

    }

    void OnTriggerExit(Collider другой)
    {
        Rigidbody тело = другой.attachedRigidbody;
        if (тело == null || !вВоде.TryGetValue(тело, out int было)) return;
        if (было <= 1) вВоде.Remove(тело);
        else вВоде[тело] = было - 1;
    }

    void FixedUpdate()
    {
        if (объём == null || !объём.enabled || !объём.isTrigger)
        {
            foreach (Rigidbody тело in сглаживаемыеТела) ВернутьИнтерполяцию(тело);
            сглаживаемыеТела.Clear();
            мокрыеТела.Clear();
            return;
        }
        кандидаты.Clear();
        удалить.Clear();
        foreach (Rigidbody тело in вВоде.Keys)
        {
            if (тело == null || !тело.gameObject.activeInHierarchy) удалить.Add(тело);
            else if (!тело.isKinematic) кандидаты.Add(тело);
        }
        foreach (Rigidbody тело in удалить) вВоде.Remove(тело);

        // Плоский триггер не достаёт до гребня. Проверяем также пространство над ним.
        if (ИскатьКоробкой && Размах > 0) НайтиНаГребнях((BoxCollider)объём);

        удалить.Clear();
        foreach (Rigidbody тело in сглаживаемыеТела)
            if (!кандидаты.Contains(тело)) удалить.Add(тело);
        foreach (Rigidbody тело in удалить)
        {
            ВернутьИнтерполяцию(тело);
            сглаживаемыеТела.Remove(тело);
        }

        вошли.Clear();
        удалить.Clear();
        foreach (Rigidbody тело in мокрыеТела)
            if (!кандидаты.Contains(тело)) удалить.Add(тело);
        foreach (Rigidbody тело in удалить) мокрыеТела.Remove(тело);

        float гладь = Гладь, время = ВремяПоверхности;
        foreach (Rigidbody тело in кандидаты)
        {
            if (Толкать(тело, гладь, время))
            {
                if (тело.interpolation == RigidbodyInterpolation.None && сглаживаемыеТела.Add(тело))
                    тело.interpolation = RigidbodyInterpolation.Interpolate;
                if (мокрыеТела.Add(тело)) вошли.Add(тело);
            }
            else мокрыеТела.Remove(тело);
        }

        foreach (Rigidbody тело in вошли)
        {
            if (!isActiveAndEnabled) break;
            if (тело != null) _приПогружении.Вызвать(тело.gameObject);
        }
    }

    static void ВернутьИнтерполяцию(Rigidbody тело)
    {
        if (тело != null && тело.interpolation == RigidbodyInterpolation.Interpolate)
            тело.interpolation = RigidbodyInterpolation.None;
    }

    void НайтиНаГребнях(BoxCollider коробка)
    {
        Vector3 размер = Vector3.Scale(коробка.size, transform.lossyScale);
        Vector3 центр = transform.TransformPoint(коробка.center) + transform.up * (Mathf.Abs(размер.y) / 2 + Размах / 2);
        Vector3 половина = new Vector3(Mathf.Abs(размер.x) / 2, Размах / 2, Mathf.Abs(размер.z) / 2);
        int количество;
        while ((количество = Physics.OverlapBoxNonAlloc(центр, половина, найденныеКоллайдеры, transform.rotation,
            Physics.AllLayers, QueryTriggerInteraction.Ignore)) == найденныеКоллайдеры.Length)
            System.Array.Resize(ref найденныеКоллайдеры, количество * 2);

        for (int i = 0; i < количество; i++)
        {
            Collider часть = найденныеКоллайдеры[i];
            Rigidbody тело = часть.attachedRigidbody;
            if (тело != null && !тело.isKinematic && !Physics.GetIgnoreLayerCollision(gameObject.layer, часть.gameObject.layer) &&
                !Physics.GetIgnoreCollision(коробка, часть))
                кандидаты.Add(тело);
        }
        System.Array.Clear(найденныеКоллайдеры, 0, количество);
    }

    readonly List<Collider> частиТела = new();

    // Объём коробки вычисляется в её системе координат. Для остальных форм
    // используются объём примитива или приближённая граница выпуклой сетки.
    static float Геометрия(Collider часть, Rigidbody тело, out Vector3 центр,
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

        Bounds границы = часть.bounds;
        центр = тело.position + поправка * (границы.center - тело.transform.position);
        x = Vector3.right * границы.extents.x * 0.5f;
        y = Vector3.up * границы.extents.y * 0.5f;
        z = Vector3.forward * границы.extents.z * 0.5f;
        if (часть is SphereCollider сфера)
        {
            Vector3 масштаб = сфера.transform.lossyScale;
            float r = сфера.radius * Mathf.Max(Mathf.Abs(масштаб.x), Mathf.Abs(масштаб.y), Mathf.Abs(масштаб.z));
            return 4f / 3f * Mathf.PI * r * r * r;
        }
        if (часть is CapsuleCollider капсула)
        {
            Vector3 масштаб = капсула.transform.lossyScale;
            float[] оси = { Mathf.Abs(масштаб.x), Mathf.Abs(масштаб.y), Mathf.Abs(масштаб.z) };
            int d = капсула.direction;
            float r = капсула.radius * Mathf.Max(оси[(d + 1) % 3], оси[(d + 2) % 3]);
            float h = Mathf.Max(0, капсула.height * оси[d] - 2 * r);
            return Mathf.PI * r * r * h + 4f / 3f * Mathf.PI * r * r * r;
        }
        if (часть is MeshCollider сетка && !сетка.convex) return 0;
        return границы.size.x * границы.size.y * границы.size.z * 0.65f;
    }

    bool Толкать(Rigidbody тело, float гладь, float время)
    {
        тело.GetComponentsInChildren(false, частиТела);
        float объёмТела = 0;
        foreach (Collider часть in частиТела)
            if (часть.enabled && !часть.isTrigger && часть.attachedRigidbody == тело)
                объёмТела += Геометрия(часть, тело, out _, out _, out _, out _);
        if (объёмТела <= 0.000001f) return false;

        bool мокрый = false;
        float сопротивление = Mathf.Min(Mathf.Max(0, (float)_сопротивление), 0.5f / Time.fixedDeltaTime);
        foreach (Collider часть in частиТела)
        {
            if (!часть.enabled || часть.isTrigger || часть.attachedRigidbody != тело) continue;
            float объём = Геометрия(часть, тело, out Vector3 центр, out Vector3 x, out Vector3 y, out Vector3 z);
            if (объём <= 0) continue;
            float высотаЯчейки = Mathf.Max(0.01f, 2 * (Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y)));
            for (int i = 0; i < 8; i++)
            {
                Vector3 точка = центр + ((i & 1) == 0 ? x : -x)
                    + ((i & 2) == 0 ? y : -y) + ((i & 4) == 0 ? z : -z);
                if (!ВнутриГраниц(точка)) continue;
                float глубина = гладь + СмещениеВолны(точка, время) - точка.y;
                float доля = Mathf.Clamp01(0.5f + глубина / высотаЯчейки);
                if (доля <= 0) continue;
                мокрый = true;
                Vector3 подъём = -Physics.gravity * ((float)_плотность * объём * доля / 8);
                Vector3 скоростьВоды = СкоростьВолны(точка, время, Mathf.Max(0, глубина));
                Vector3 сопротивлениеТочки = (скоростьВоды - тело.GetPointVelocity(точка))
                    * (тело.mass * объём / объёмТела * доля * сопротивление / 8);
                тело.AddForceAtPosition(подъём + сопротивлениеТочки, точка, ForceMode.Force);
            }
        }
        return мокрый;
    }

    bool ВнутриГраниц(Vector3 точка)
    {
        Bounds границы = объём.bounds;
        точка.y = Mathf.Clamp(точка.y, границы.min.y, границы.max.y);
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
        Vector3 скоростьВоды = new Vector3(_течение.x, 0, _течение.y);
        for (int i = 0; i < составляющиеВолн.Length; i++)
        {
            Волна(i, точка, время, out Vector2 направление, out float амплитуда,
                out float частота, out float скорость, out float фаза);
            float сила = амплитуда * скорость * Mathf.Exp(-Mathf.Max(0, глубина) * частота);
            float вдоль = сила * Mathf.Cos(фаза);
            скоростьВоды += new Vector3(направление.x * вдоль, сила * Mathf.Sin(фаза), направление.y * вдоль);
        }
        return скоростьВоды;
    }

    MeshFilter фильтр;
    Mesh исходнаяСетка, сетка;
    Vector3[] основаВолн, вершиныВолн;
    float верхСетки;

    void LateUpdate()
    {
        ПередатьТечение();
        if (!_рисоватьВолны || _высотаВолн <= 0)
        {
            if (фильтр != null && сетка != null && фильтр.sharedMesh == сетка) фильтр.sharedMesh = исходнаяСетка;
            return;
        }
        if (сетка == null)
        {
            if (!TryGetComponent(out фильтр) || фильтр.sharedMesh == null || фильтр.sharedMesh.name != "Cube" || !(объём is BoxCollider)) return;
            исходнаяСетка = фильтр.sharedMesh;
            СоздатьСеткуВолн(исходнаяСетка.bounds);
        }
        if (фильтр.sharedMesh == исходнаяСетка) фильтр.sharedMesh = сетка;
        if (фильтр.sharedMesh != сетка) return;

        float гладь = Гладь, время = ВремяПоверхности;
        for (int i = 0; i < основаВолн.Length; i++)
        {
            Vector3 вершина = основаВолн[i];
            if (Mathf.Approximately(вершина.y, верхСетки))
            {
                Vector3 мир = transform.TransformPoint(вершина);
                вершина += transform.InverseTransformVector(Vector3.up * (гладь + СмещениеВолны(мир, время) - мир.y));
            }
            вершиныВолн[i] = вершина;
        }
        сетка.vertices = вершиныВолн;
        сетка.RecalculateNormals();
        сетка.RecalculateBounds();
    }

    void ПередатьТечение()
    {
        if (течениеПередано && последнееТечение == _течение) return;
        if (отрисовщикВоды == null) TryGetComponent(out отрисовщикВоды);
        if (отрисовщикВоды == null || отрисовщикВоды.sharedMaterial == null ||
            отрисовщикВоды.sharedMaterial.shader.name != "Runity/Вода") return;
        свойстваВоды ??= new MaterialPropertyBlock();
        отрисовщикВоды.GetPropertyBlock(свойстваВоды);
        свойстваВоды.SetVector("_Flow", new Vector4(_течение.x, _течение.y, 0, 0));
        отрисовщикВоды.SetPropertyBlock(свойстваВоды);
        последнееТечение = _течение;
        течениеПередано = true;
    }

    void СоздатьСеткуВолн(Bounds границы)
    {
        var вершины = new List<Vector3>();
        var треугольники = new List<int>();
        var текстура = new List<Vector2>();
        Vector3 минимум = границы.min;
        Vector3 x = Vector3.right * границы.size.x;
        Vector3 y = Vector3.up * границы.size.y;
        Vector3 z = Vector3.forward * границы.size.z;
        int поX = Mathf.Clamp(Mathf.CeilToInt(объём.bounds.size.x * 2), 8, 64);
        int поZ = Mathf.Clamp(Mathf.CeilToInt(объём.bounds.size.z * 2), 8, 64);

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
        Грань(минимум, x, z, 1, 1);
        Грань(минимум, y, x, 1, поX);
        Грань(минимум + z, x, y, поX, 1);
        Грань(минимум, z, y, поZ, 1);
        Грань(минимум + x, y, z, 1, поZ);

        верхСетки = границы.max.y;
        основаВолн = вершины.ToArray();
        вершиныВолн = new Vector3[основаВолн.Length];
        сетка = new Mesh { name = "Поверхность воды", hideFlags = HideFlags.DontSave };
        сетка.MarkDynamic();
        сетка.SetVertices(вершины);
        сетка.SetUVs(0, текстура);
        сетка.SetTriangles(треугольники, 0);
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
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Вода))]
internal class ВодаEditor : RunityEditor<Вода>
{
    static Vector2 ПолеXZ(GUIContent подпись, Vector2 значение)
    {
        подпись.tooltip = "Второе поле соответствует мировой оси Z.";
        return EditorGUILayout.Vector2Field(подпись, значение);
    }

    protected override void Отрисовать()
    {
        Текст("Физические тела в этой воде всплывают и качаются на волнах. Верх коллайдера - поверхность воды");

        Collider коллайдер = компонент.GetComponent<Collider>();
        if (коллайдер == null) Текст("Добавьте коллайдер на весь объём воды (например, Коллайдер куб) и включите «Триггер»", MessageType.Warning);
        else if (!коллайдер.isTrigger) Текст("Включите у коллайдера «Триггер», иначе в воду нельзя будет погрузиться", MessageType.Warning);

        Пробел();

        Поле("Плотность воды", x => x.плотность, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Сопротивление", x => x.сопротивление, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Высота волн", x => x.высотаВолн, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Скорость волн", x => x.скоростьВолн, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Направление волн", x => x.НаправлениеВолнXZ, ПолеXZ);
        Поле("Течение (м/с)", x => x.ТечениеXZ, ПолеXZ);
        Поле("Рисовать волны", x => x.рисоватьВолны, (title, value) => EditorGUILayout.Toggle(title, value));
        Поле("Подводный цвет камеры", x => x.подводныйЦвет, (title, value) => EditorGUILayout.Toggle(title, value));
        if (компонент.подводныйЦвет)
        {
            Поле("Подводный профиль URP", x => x.подводныйПрофиль, (title, value) => ПолеОбъекта<VolumeProfile>(title, value));
            Текст("Для эффекта включите «Постобработка» у камеры. Слой воды должен входить в маску эффектов камеры.");
        }

        Пробел();

        НачатьСобытия();
        ОтобразитьСобытие("При погружении", "_приПогружении");
        ЗакончитьСобытия();
    }
}
#endif
