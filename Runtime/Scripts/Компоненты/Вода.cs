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
[AddComponentMenu("  Runity/ Физика 3D/Вода")]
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

    [SerializeField] Дробное _плотность = 1.5;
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

    const float частотаX = 0.7f, частотаZ = 0.9f, скоростьZ = 1.3f;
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

    Vector2 ФазыВолн(Vector3 точка, float время)
    {
        float t = время * (float)_скоростьВолн;
        return new Vector2(точка.x * частотаX + t, точка.z * частотаZ + t * скоростьZ);
    }

    float СмещениеВолны(Vector3 точка, float время)
    {
        Vector2 фазы = ФазыВолн(точка, время);
        return Размах * 0.5f * (Mathf.Sin(фазы.x) + Mathf.Sin(фазы.y));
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

    // Четыре точки на днище сравниваются с поверхностью прямо над ними.
    bool Толкать(Rigidbody тело, float гладь, float время)
    {
        Bounds границы = new Bounds(тело.worldCenterOfMass, Vector3.zero);
        Collider первый = null;
        int количество = 0;
        foreach (Collider часть in тело.GetComponentsInChildren<Collider>())
        {
            if (часть.isTrigger || !часть.enabled || часть.attachedRigidbody != тело) continue;
            if (количество++ == 0) { границы = часть.bounds; первый = часть; }
            else границы.Encapsulate(часть.bounds);
        }
        if (количество == 0) return false;

        Vector3 низ = new Vector3(границы.center.x, границы.min.y, границы.center.z);
        Vector3 вправо = Vector3.right * (границы.extents.x * 0.7f);
        Vector3 вперёд = Vector3.forward * (границы.extents.z * 0.7f);
        float высота = границы.size.y;
        float размерТела = границы.size.x * границы.size.y * границы.size.z;
        if (количество == 1 && первый is BoxCollider коробка)
        {
            Transform место = коробка.transform;
            // Позу физического тела берём из Rigidbody, даже если его Transform интерполируется для кадра.
            Quaternion поправка = тело.rotation * Quaternion.Inverse(тело.transform.rotation);
            Vector3 вМире = место.TransformPoint(коробка.center);
            низ = тело.position + поправка * (вМире - тело.transform.position);
            вправо = поправка * место.TransformVector(Vector3.right * (коробка.size.x * 0.35f));
            вперёд = поправка * место.TransformVector(Vector3.forward * (коробка.size.z * 0.35f));
            Vector3 вверх = поправка * место.TransformVector(Vector3.up * коробка.size.y);
            низ -= Vector3.up * (Mathf.Abs(вверх.y) / 2);
            высота = Mathf.Abs(вверх.y) + (Mathf.Abs(вправо.y) + Mathf.Abs(вперёд.y)) / 0.35f;
            размерТела = Mathf.Abs(Vector3.Dot(Vector3.Cross(вправо, вперёд), вверх)) / (0.35f * 0.35f);
        }

        float погружениеВсего = 0;
        float сопротивлениеТочек = Mathf.Min(Mathf.Max(0, _сопротивление) * 2, 0.5f / Time.fixedDeltaTime);
        for (int i = 0; i < 4; i++)
        {
            Vector3 точка = низ + ((i & 1) == 0 ? вправо : -вправо) + ((i & 2) == 0 ? вперёд : -вперёд);
            float глубина = гладь + СмещениеВолны(точка, время) - точка.y;
            if (глубина <= 0 || !ВнутриГраниц(точка)) continue;
            float доля = Mathf.Clamp01(глубина / Mathf.Max(0.01f, высота));
            погружениеВсего += доля / 4;
            Vector3 выталкивание = -Physics.gravity * ((float)_плотность * размерТела * доля / 4);
            Vector3 скоростьВоды = СкоростьВолны(точка, время, глубина);
            // Вода плавно подводит скорость каждой погружённой точки к скорости потока.
            // Это гасит раскачку, включая вращение, когда днище наклонено.
            Vector3 снос = (скоростьВоды - тело.GetPointVelocity(точка)) * (тело.mass * доля * сопротивлениеТочек / 4);
            тело.AddForceAtPosition(выталкивание + снос, точка, ForceMode.Force);
        }

        if (погружениеВсего <= 0) return false;
        float торможение = Mathf.Clamp01((float)_сопротивление * погружениеВсего * Time.fixedDeltaTime);
        тело.angularVelocity *= 1 - торможение;
        return true;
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
        Vector2 фазы = ФазыВолн(точка, время);
        float сила = Размах * (float)_скоростьВолн * Mathf.Exp(-глубина * 0.7f);
        // Гребни бегут в отрицательном направлении осей. Вертикальная составляющая
        // следует производной высоты: вверх на поднимающемся склоне, вниз на спадающем.
        return сила * new Vector3(-Mathf.Sin(фазы.x),
            0.5f * (Mathf.Cos(фазы.x) + скоростьZ * Mathf.Cos(фазы.y)), -скоростьZ * Mathf.Sin(фазы.y));
    }

    MeshFilter фильтр;
    Mesh исходнаяСетка, сетка;
    Vector3[] основаВолн, вершиныВолн;
    float верхСетки;

    void LateUpdate()
    {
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
