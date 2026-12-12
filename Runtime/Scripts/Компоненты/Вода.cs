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
    Collider объём;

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
    public Дробное ВысотаПоверхности(Направление3D где)
    {
        Vector3 точка = где;
        float гладь = объём != null ? объём.bounds.max.y : transform.position.y;
        if (_высотаВолн <= 0) return гладь;
        float t = Time.time * (float)_скоростьВолн;
        return гладь + (float)_высотаВолн * 0.5f * (Mathf.Sin(точка.x * 0.7f + t) + Mathf.Sin(точка.z * 0.9f + t * 1.3f)) * 0.5f;
    }

    void OnTriggerEnter(Collider другой)
    {
        Rigidbody тело = другой.attachedRigidbody;
        if (тело == null || тело.isKinematic) return;
        вВоде.TryGetValue(тело, out int было);
        вВоде[тело] = было + 1;
        if (было == 0) _приПогружении.Вызвать(тело.gameObject);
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
        удалить.Clear();
        foreach (Rigidbody тело in вВоде.Keys)
        {
            if (тело == null || !тело.gameObject.activeInHierarchy) { удалить.Add(тело); continue; }
            if (!тело.isKinematic) Толкать(тело);
        }
        foreach (Rigidbody тело in удалить) вВоде.Remove(тело);
    }

    // Вода толкает тело вверх в нескольких точках его днища: так оно не только всплывает, но и наклоняется на волнах
    void Толкать(Rigidbody тело)
    {
        Bounds границы = new Bounds(тело.worldCenterOfMass, Vector3.zero);
        bool естьКоллайдер = false;
        foreach (Collider часть in тело.GetComponentsInChildren<Collider>())
        {
            if (часть.isTrigger) continue;
            if (!естьКоллайдер) { границы = часть.bounds; естьКоллайдер = true; }
            else границы.Encapsulate(часть.bounds);
        }
        float высота = Mathf.Max(0.01f, границы.size.y);
        // Объём тела - по размеру его коллайдеров: сила зависит от объёма, а тонет ли тело - от его массы
        float объём = Mathf.Max(0.001f, границы.size.x * границы.size.y * границы.size.z);
        Vector3 низ = new Vector3(границы.center.x, границы.min.y, границы.center.z);
        Vector3 половина = new Vector3(границы.extents.x * 0.7f, 0, границы.extents.z * 0.7f);
        Vector3[] точки =
        {
            низ + new Vector3(половина.x, 0, половина.z), низ + new Vector3(-половина.x, 0, половина.z),
            низ + new Vector3(половина.x, 0, -половина.z), низ + new Vector3(-половина.x, 0, -половина.z),
        };

        float погружениеВсего = 0;
        foreach (Vector3 точка in точки)
        {
            float глубина = (float)ВысотаПоверхности(точка) - точка.y;
            if (глубина <= 0) continue;
            float доля = Mathf.Clamp01(глубина / высота);
            погружениеВсего += доля / точки.Length;
            Vector3 выталкивание = -Physics.gravity * (float)_плотность * объём / точки.Length * доля;
            Vector3 скоростьВоды = ДвижениеВолны(точка);
            Vector3 снос = скоростьВоды * (тело.mass * доля / точки.Length);
            тело.AddForceAtPosition(выталкивание + снос, точка, ForceMode.Force);
        }

        if (погружениеВсего <= 0) return;
        // Вода тормозит тем сильнее, чем глубже тело в неё ушло
        float торможение = Mathf.Clamp01((float)_сопротивление * погружениеВсего * Time.fixedDeltaTime);
        тело.linearVelocity *= 1 - торможение;
        тело.angularVelocity *= 1 - торможение;
    }
    internal Vector3 ДвижениеВолны(Vector3 точка)
    {
        float t = Time.time * (float)_скоростьВолн;
        float глубина = Mathf.Max(0, (float)ВысотаПоверхности(точка) - точка.y);
        float сила = (float)_высотаВолн * (float)_скоростьВолн * Mathf.Exp(-глубина * 0.7f);
        return сила * new Vector3(Mathf.Sin(точка.x * 0.7f + t), 0, Mathf.Sin(точка.z * 0.9f + t * 1.3f));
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

        for (int i = 0; i < основаВолн.Length; i++)
        {
            Vector3 вершина = основаВолн[i];
            if (Mathf.Approximately(вершина.y, верхСетки))
            {
                Vector3 мир = transform.TransformPoint(вершина);
                вершина += transform.InverseTransformVector(Vector3.up * ((float)ВысотаПоверхности(мир) - мир.y));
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
