using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
#endif

public enum ВидТкани { Флаг, Занавеска, Парус, Одежда, Своя }

[Serializable]
public class КреплениеТкани
{
    [Tooltip("Центр участка в координатах UV от 0 до 1.")]
    public Vector2 центр = new Vector2(0.5f, 1);
    [Tooltip("Ширина и высота участка в координатах UV.")]
    public Vector2 размер = new Vector2(1, 0.05f);
    [Tooltip("Подвижная опора. Для созданного полотна пустое поле означает объект ткани.")]
    public Transform опора;

    public bool Содержит(Vector2 uv)
    {
        Vector2 d = uv - центр;
        return Mathf.Abs(d.x) <= Mathf.Max(0, размер.x) * 0.5f + 0.00001f &&
               Mathf.Abs(d.y) <= Mathf.Max(0, размер.y) * 0.5f + 0.00001f;
    }
}

/// <summary>Полотно с физикой Unity, креплениями и воздействием поля Runity «Ветер».</summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Окружение/Ткань", 803)]
public class Ткань : RunityComponent
{
    [SerializeField] ВидТкани _вид = ВидТкани.Флаг;
    [SerializeField] Vector2 _размер = new Vector2(3, 2);
    [SerializeField, Range(4, 64)] int _сегментовПоШирине = 24;
    [SerializeField] Material _материал;
    [SerializeField] SkinnedMeshRenderer _модель;
    [SerializeField] КреплениеТкани[] _крепления = Array.Empty<КреплениеТкани>();
    [SerializeField] Ветер _ветер;
    [SerializeField] Rigidbody _исключитьИзВетра;
    [SerializeField, Min(0)] float _силаВетра = 0.08f;
    [SerializeField] bool _учитыватьТеньПоШирине;
    [SerializeField, Range(0, 1)] float _гибкость = 0.65f;
    [SerializeField, Range(0, 1)] float _затухание = 0.15f;
    [SerializeField, Min(0.01f)] float _свобода = 1.5f;
    [SerializeField] bool _тяжесть = true;
    [SerializeField] bool _считатьВнеКадра;
    [SerializeField] CapsuleCollider[] _капсулы = Array.Empty<CapsuleCollider>();
    [SerializeField] SphereCollider[] _сферы = Array.Empty<SphereCollider>();

    /// <summary>Выбирает форму и способ закрепления. В игре перестраивает полотно.</summary>
    public ВидТкани вид { get => _вид; set { _вид = value; запросПерестроения = true; } }
    /// <summary>Размер созданного полотна в локальных единицах.</summary>
    public Vector2 размер
    {
        get => _размер;
        set { _размер = new Vector2(Mathf.Max(0.05f, value.x), Mathf.Max(0.05f, value.y)); запросПерестроения = true; }
    }
    /// <summary>Пустое поле использует все активные источники ветра в физической сцене.</summary>
    public Ветер ветер { get => _ветер; set => _ветер = value; }
    /// <summary>Множитель ускорения при данной скорости воздуха.</summary>
    public Дробное силаВетра { get => _силаВетра; set => _силаВетра = Mathf.Max(0, value); }
    /// <summary>Модель одежды с костями и SkinnedMeshRenderer.</summary>
    public SkinnedMeshRenderer модель { get => _модель; set { _модель = value; запросПерестроения = true; } }
    /// <summary>Дополнительные закреплённые участки в координатах UV.</summary>
    public КреплениеТкани[] крепления
    {
        get => _крепления;
        set { _крепления = value ?? Array.Empty<КреплениеТкани>(); запросПерестроения = true; }
    }
    /// <summary>Созданный или используемый решатель Unity. До запуска может быть пустым.</summary>
    public Cloth решатель => cloth;

    Cloth cloth;
    GameObject полотно;
    Mesh сетка;
    SkinnedMeshRenderer используемыйРендерер;
    bool исходноеОбновление;
    readonly List<(Transform опора, float радиус)> границыОпор = new();
    bool свойРешатель, запросПерестроения, естьСнимок;
    Состояние исходное;

    struct Состояние
    {
        public ClothSkinningCoefficient[] коэффициенты;
        public CapsuleCollider[] капсулы;
        public ClothSphereColliderPair[] сферы;
        public Vector3 ускорение, случайное;
        public float растяжение, изгиб, затухание;
        public bool тяжесть, включён;
    }

    protected override void OnEnable()
    {
        if (Application.isPlaying) { запросПерестроения = false; Построить(); }
    }

    protected override void OnDisable() => Освободить();

    void OnValidate() => запросПерестроения = true;

    /// <summary>Применяет изменённые крепления, размеры и настройки к решателю в следующем кадре.</summary>
    public void Перестроить() => запросПерестроения = true;

    void Update()
    {
        if (!Application.isPlaying || !запросПерестроения) return;
        запросПерестроения = false;
        Освободить();
        // Удаление добавленного Cloth на чужой модели завершается в конце кадра.
        StartCoroutine(ПостроитьПослеУдаления());
    }

    System.Collections.IEnumerator ПостроитьПослеУдаления()
    {
        yield return null;
        if (isActiveAndEnabled) Построить();
    }

    static void ОсвободитьОбъект(UnityEngine.Object объект)
    {
        if (объект == null) return;
        if (Application.isPlaying) Destroy(объект);
        else DestroyImmediate(объект);
    }

    void Освободить()
    {
        StopAllCoroutines();
        if (cloth != null && полотно == null)
        {
            if (естьСнимок)
            {
                cloth.coefficients = исходное.коэффициенты;
                cloth.capsuleColliders = исходное.капсулы;
                cloth.sphereColliders = исходное.сферы;
                cloth.externalAcceleration = исходное.ускорение;
                cloth.randomAcceleration = исходное.случайное;
                cloth.stretchingStiffness = исходное.растяжение;
                cloth.bendingStiffness = исходное.изгиб;
                cloth.damping = исходное.затухание;
                cloth.useGravity = исходное.тяжесть;
                cloth.enabled = исходное.включён;
            }
            else if (свойРешатель) { cloth.enabled = false; ОсвободитьОбъект(cloth); }
        }
        if (используемыйРендерер != null && полотно == null)
            используемыйРендерер.updateWhenOffscreen = исходноеОбновление;
        if (полотно != null) { полотно.SetActive(false); ОсвободитьОбъект(полотно); }
        ОсвободитьОбъект(сетка);
        cloth = null; полотно = null; сетка = null; используемыйРендерер = null;
        границыОпор.Clear();
        свойРешатель = false; естьСнимок = false;
    }

    void Построить()
    {
        SkinnedMeshRenderer renderer;
        if (_вид == ВидТкани.Одежда)
        {
            renderer = _модель != null ? _модель : GetComponent<SkinnedMeshRenderer>();
            if (renderer == null || renderer.sharedMesh == null)
            {
                Debug.LogWarning("Ткань: для одежды назначьте модель со SkinnedMeshRenderer.", this);
                return;
            }
            _модель = renderer;
        }
        else
        {
            полотно = new GameObject("Полотно (Runity)") { hideFlags = HideFlags.DontSave };
            if (полотно.scene != gameObject.scene) SceneManager.MoveGameObjectToScene(полотно, gameObject.scene);
            полотно.transform.SetParent(transform, false);
            renderer = полотно.AddComponent<SkinnedMeshRenderer>();
            СоздатьСетку(renderer);
            renderer.sharedMaterial = _материал != null ? _материал : Resources.Load<Material>("Runity/Ткань");
        }
        используемыйРендерер = renderer;
        исходноеОбновление = renderer.updateWhenOffscreen;
        renderer.updateWhenOffscreen = _считатьВнеКадра;

        cloth = renderer.GetComponent<Cloth>();
        if (cloth == null) { cloth = renderer.gameObject.AddComponent<Cloth>(); свойРешатель = true; }
        else if (полотно == null)
        {
            естьСнимок = true;
            исходное = new Состояние
            {
                коэффициенты = cloth.coefficients, капсулы = cloth.capsuleColliders, сферы = cloth.sphereColliders,
                ускорение = cloth.externalAcceleration, случайное = cloth.randomAcceleration,
                растяжение = cloth.stretchingStiffness, изгиб = cloth.bendingStiffness, затухание = cloth.damping,
                тяжесть = cloth.useGravity, включён = cloth.enabled
            };
        }
        cloth.enabled = true;
        cloth.useGravity = _тяжесть;
        cloth.stretchingStiffness = Mathf.Lerp(1, 0.8f, _гибкость);
        cloth.bendingStiffness = Mathf.Lerp(1, 0.08f, _гибкость);
        cloth.damping = _затухание;
        if (_капсулы != null && _капсулы.Length > 0)
        {
            var valid = new List<CapsuleCollider>();
            foreach (var c in _капсулы) if (c != null && valid.Count < 32) valid.Add(c);
            cloth.capsuleColliders = valid.ToArray();
        }
        if (_сферы != null && _сферы.Length > 0)
        {
            var valid = new List<ClothSphereColliderPair>();
            foreach (var c in _сферы) if (c != null && valid.Count < 32) valid.Add(new ClothSphereColliderPair(c));
            cloth.sphereColliders = valid.ToArray();
        }
        НастроитьКрепления(renderer, свойРешатель || полотно != null);
    }

    bool НаОпоре(Vector2 uv, out Transform опора)
    {
        опора = null;
        const float e = 0.0001f;
        bool закреплено = _вид == ВидТкани.Флаг && uv.x <= e ||
            _вид == ВидТкани.Занавеска && uv.y >= 1 - e ||
            _вид == ВидТкани.Парус && (uv.x <= e && (uv.y <= e || uv.y >= 1 - e) ||
                                      uv.x >= 1 - e && uv.y <= e);
        if (_крепления != null)
            foreach (var участок in _крепления)
                if (участок != null && участок.Содержит(uv))
                { опора = участок.опора; return true; }
        return закреплено;
    }

    void СоздатьГеометрию(out Vector3[] vertices, out Vector2[] uv, out int[] triangles)
    {
        float w = Mathf.Max(0.05f, _размер.x), h = Mathf.Max(0.05f, _размер.y);
        int nx = Mathf.Clamp(_сегментовПоШирине, 4, 64);
        int ny = Mathf.Clamp(Mathf.RoundToInt(nx * h / w), 4, 64);
        int count = (nx + 1) * (ny + 1);
        vertices = new Vector3[count]; uv = new Vector2[count]; triangles = new int[nx * ny * 6];
        for (int y = 0, k = 0; y <= ny; y++)
        for (int x = 0; x <= nx; x++, k++)
        {
            Vector2 p = new Vector2((float)x / nx, (float)y / ny);
            uv[k] = p;
            vertices[k] = ПоложениеПолотна(p, w, h);
            if (x == nx || y == ny) continue;
            int t = (y * nx + x) * 6, next = k + nx + 1;
            triangles[t] = k; triangles[t + 1] = next; triangles[t + 2] = k + 1;
            triangles[t + 3] = k + 1; triangles[t + 4] = next; triangles[t + 5] = next + 1;
        }
    }

    void СоздатьСетку(SkinnedMeshRenderer renderer)
    {
        СоздатьГеометрию(out Vector3[] vertices, out Vector2[] uv, out int[] triangles);
        var weights = new BoneWeight[vertices.Length];
        var bones = new List<Transform> { renderer.transform };
        for (int k = 0; k < vertices.Length; k++)
        {
            int bone = 0;
            if (НаОпоре(uv[k], out Transform опора) && опора != null && опора != renderer.transform)
            {
                bone = bones.IndexOf(опора);
                if (bone < 0) { bone = bones.Count; bones.Add(опора); }
            }
            weights[k] = new BoneWeight { boneIndex0 = bone, weight0 = 1 };
        }
        var poses = new Matrix4x4[bones.Count];
        for (int i = 0; i < poses.Length; i++)
            poses[i] = bones[i].worldToLocalMatrix * renderer.transform.localToWorldMatrix;
        var радиусы = new float[bones.Count];
        for (int i = 0; i < vertices.Length; i++)
        {
            int bone = weights[i].boneIndex0;
            if (bone != 0) радиусы[bone] = Mathf.Max(радиусы[bone], poses[bone].MultiplyPoint3x4(vertices[i]).magnitude);
        }
        for (int i = 1; i < bones.Count; i++) границыОпор.Add((bones[i], радиусы[i]));
        сетка = new Mesh { name = "Полотно Runity", hideFlags = HideFlags.DontSave };
        сетка.vertices = vertices; сетка.uv = uv; сетка.triangles = triangles;
        сетка.boneWeights = weights; сетка.bindposes = poses;
        сетка.RecalculateNormals(); сетка.RecalculateBounds();
        renderer.bones = bones.ToArray(); renderer.rootBone = renderer.transform;
        renderer.sharedMesh = сетка;
        Bounds bounds = сетка.bounds; bounds.Expand(Mathf.Max(Mathf.Max(_размер.x, _размер.y), _свобода) * 2);
        renderer.localBounds = bounds;
    }

#if UNITY_EDITOR
    internal Mesh СоздатьПредпросмотр()
    {
        СоздатьГеометрию(out Vector3[] vertices, out Vector2[] uv, out int[] triangles);
        var mesh = new Mesh { name = "Предпросмотр ткани", hideFlags = HideFlags.HideAndDontSave };
        mesh.vertices = vertices; mesh.uv = uv; mesh.triangles = triangles;
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        return mesh;
    }
    internal bool НуженПредпросмотр => _вид != ВидТкани.Одежда;
    internal int ОтпечатокПолотна => HashCode.Combine(_вид, _размер, _сегментовПоШирине);
    internal Material МатериалПолотна => _материал != null ? _материал : Resources.Load<Material>("Runity/Ткань");
#endif

    Vector3 ПоложениеПолотна(Vector2 p, float w, float h)
    {
        float изгиб = _вид == ВидТкани.Парус ? Mathf.Sin(p.x * Mathf.PI) * Mathf.Sin(p.y * Mathf.PI) * w * 0.08f : 0;
        return new Vector3((p.x - 0.5f) * w, (p.y - 0.5f) * h, изгиб);
    }

    void ОбновитьГраницыОпор()
    {
        if (границыОпор.Count == 0 || сетка == null || используемыйРендерер == null ||
            используемыйРендерер.updateWhenOffscreen) return;
        Bounds bounds = сетка.bounds;
        float свобода = Mathf.Max(0.01f, _свобода);
        bounds.Expand(свобода * 2);
        Matrix4x4 вЛокальные = используемыйРендерер.transform.worldToLocalMatrix;
        foreach (var (опора, радиус) in границыОпор)
        {
            if (опора == null) continue;
            Matrix4x4 m = вЛокальные * опора.localToWorldMatrix;
            Vector3 центр = m.MultiplyPoint3x4(Vector3.zero);
            Vector3 ext = new Vector3(
                new Vector3(m.m00, m.m01, m.m02).magnitude,
                new Vector3(m.m10, m.m11, m.m12).magnitude,
                new Vector3(m.m20, m.m21, m.m22).magnitude) * радиус + Vector3.one * свобода;
            bounds.Encapsulate(центр - ext); bounds.Encapsulate(центр + ext);
        }
        используемыйРендерер.localBounds = bounds;
    }

    void НастроитьКрепления(SkinnedMeshRenderer renderer, bool новый)
    {
        Mesh mesh = renderer.sharedMesh;
        if (mesh == null) return;
        // Существующая одежда без дополнительных участков сохраняет раскраску Unity.
        if (!новый && (_крепления == null || _крепления.Length == 0)) return;
        var coefficients = cloth.coefficients;
        Vector3[] particles = cloth.vertices;
        if (coefficients.Length == 0 || particles.Length != coefficients.Length)
        {
            Debug.LogWarning("Ткань: Unity не подготовила вершины Cloth. Проверьте сетку модели.", this);
            return;
        }
        bool[] pins = null;
        if (mesh.isReadable)
        {
            Vector2[] uv = mesh.uv;
            if (uv.Length == mesh.vertexCount)
            {
                var mask = new bool[uv.Length];
                for (int i = 0; i < mask.Length; i++) mask[i] = НаОпоре(uv[i], out _);
                pins = НайтиКрепления(mesh.vertices, mask, particles, mesh.bounds);
                if (pins == null && _вид == ВидТкани.Одежда)
                {
                    // Кости могли изменить положение вершин относительно исходной сетки.
                    var baked = new Mesh { hideFlags = HideFlags.DontSave };
                    renderer.BakeMesh(baked);
                    pins = НайтиКрепления(baked.vertices, mask, particles, baked.bounds);
                    ОсвободитьОбъект(baked);
                }
            }
        }
        if (pins == null && !новый)
        {
            Debug.LogWarning("Ткань: не удалось сопоставить UV с вершинами Cloth. Крепления модели сохранены.", this);
            return;
        }
        if (pins == null || _вид == ВидТкани.Одежда && новый && (_крепления == null || _крепления.Length == 0))
        {
            if (_вид != ВидТкани.Одежда)
            {
                Debug.LogWarning("Ткань: не удалось сопоставить вершины созданного полотна.", this);
                return;
            }
            // Для новой одежды без разметки закрепляем верхнюю часть к костям модели.
            if (_крепления != null && _крепления.Length > 0)
                Debug.LogWarning("Ткань: UV не удалось сопоставить. Закреплена верхняя часть одежды.", this);
            float top = float.NegativeInfinity, bottom = float.PositiveInfinity;
            foreach (Vector3 p in particles) { top = Mathf.Max(top, p.y); bottom = Mathf.Min(bottom, p.y); }
            pins = new bool[particles.Length];
            for (int i = 0; i < pins.Length; i++) pins[i] = particles[i].y >= top - (top - bottom) * 0.1f;
        }
        for (int i = 0; i < coefficients.Length; i++)
        {
            if (новый) coefficients[i].maxDistance = Mathf.Max(0.01f, _свобода);
            if (pins[i]) coefficients[i].maxDistance = 0;
        }
        cloth.coefficients = coefficients;
    }

    // Cloth объединяет совпадающие вершины на UV-швах. Сопоставляем по позиции
    // и закрепляем общую частицу, если участок охватывает любую её UV-копию.
    static bool[] НайтиКрепления(Vector3[] vertices, bool[] mask, Vector3[] particles, Bounds bounds)
    {
        if (vertices.Length != mask.Length || vertices.Length == 0) return null;
        float tolerance = Mathf.Max(0.00001f, bounds.size.magnitude * 0.00001f);
        float squared = tolerance * tolerance;
        Vector3 origin = bounds.center;
        Vector3Int Cell(Vector3 p)
        {
            Vector3 q = (p - origin) / tolerance;
            return new Vector3Int(Mathf.FloorToInt(q.x), Mathf.FloorToInt(q.y), Mathf.FloorToInt(q.z));
        }
        var cells = new Dictionary<Vector3Int, List<int>>();
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3Int key = Cell(vertices[i]);
            if (!cells.TryGetValue(key, out List<int> list)) cells.Add(key, list = new List<int>());
            list.Add(i);
        }
        var pins = new bool[particles.Length];
        for (int i = 0; i < particles.Length; i++)
        {
            Vector3Int key = Cell(particles[i]);
            bool found = false;
            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            for (int z = -1; z <= 1; z++)
            {
                if (!cells.TryGetValue(key + new Vector3Int(x, y, z), out List<int> list)) continue;
                foreach (int j in list)
                    if ((vertices[j] - particles[i]).sqrMagnitude <= squared)
                    { found = true; pins[i] |= mask[j]; }
            }
            if (!found) return null;
        }
        return pins;
    }

    /// <summary>Приближённое ускорение полотна от скорости воздуха, в м/с².</summary>
    public static Vector3 УскорениеОтВетра(Vector3 воздух, Vector3 нормаль, float сила)
    {
        float speed = воздух.magnitude;
        if (speed < 0.0001f || сила <= 0) return Vector3.zero;
        if (нормаль.sqrMagnitude < 0.0001f)
            return Vector3.ClampMagnitude(воздух * (speed * сила), 40);
        нормаль.Normalize();
        float normalSpeed = Vector3.Dot(воздух, нормаль);
        Vector3 tangential = воздух - нормаль * normalSpeed;
        Vector3 acceleration = нормаль * (normalSpeed * Mathf.Abs(normalSpeed)) +
            tangential * (tangential.magnitude * 0.08f);
        return Vector3.ClampMagnitude(acceleration * сила, 40);
    }

    Vector3 Воздух(Vector3 point, PhysicsScene scene)
    {
        if (ReferenceEquals(_ветер, null)) return Ветер.СуммарнаяСкоростьВоздуха(point, scene, _исключитьИзВетра);
        if (_ветер == null) return Vector3.zero;
        if (_ветер.isActiveAndEnabled && _ветер.gameObject.scene.GetPhysicsScene().Equals(scene))
            return _ветер.СкоростьВоздуха(point, _исключитьИзВетра);
        return Vector3.zero;
    }

    void FixedUpdate()
    {
        if (cloth == null || !cloth.enabled || полотно == null && _модель == null) return;
        ОбновитьГраницыОпор();
        Transform frame = полотно != null ? полотно.transform : _модель != null ? _модель.transform : transform;
        Vector3 point = полотно != null ? frame.position : _модель.bounds.center;
        PhysicsScene scene = frame.gameObject.scene.GetPhysicsScene();
        Vector3 normal = _вид == ВидТкани.Одежда ? Vector3.zero : frame.forward;
        Vector3 acceleration = _силаВетра > 0 ? УскорениеОтВетра(Воздух(point, scene), normal, _силаВетра) : Vector3.zero;
        if (_учитыватьТеньПоШирине && _силаВетра > 0)
        {
            Vector3 side = полотно != null ? frame.TransformVector(Vector3.right * (_размер.x / 3)) :
                frame.right * (_модель.bounds.extents.magnitude * 0.45f);
            acceleration = (acceleration +
                УскорениеОтВетра(Воздух(point - side, scene), normal, _силаВетра) +
                УскорениеОтВетра(Воздух(point + side, scene), normal, _силаВетра)) / 3;
        }
        cloth.externalAcceleration = acceleration;
        // Небольшое случайное ускорение помогает показать порывы на краях.
        float flutter = cloth.externalAcceleration.magnitude * 0.12f;
        cloth.randomAcceleration = Vector3.one * flutter;
    }

    void OnDrawGizmosSelected()
    {
        if (Application.isPlaying || _вид == ВидТкани.Одежда) return;
        float w = Mathf.Max(0.05f, _размер.x), h = Mathf.Max(0.05f, _размер.y);
        Matrix4x4 old = Gizmos.matrix; Color color = Gizmos.color;
        Gizmos.matrix = transform.localToWorldMatrix;
        const int preview = 12;
        for (int i = 0; i <= preview; i++)
        {
            float f = i / (float)preview;
            Gizmos.color = new Color(0.25f, 0.75f, 0.95f, 0.7f);
            for (int j = 0; j < preview; j++)
            {
                float a = j / (float)preview, b = (j + 1) / (float)preview;
                Gizmos.DrawLine(ПоложениеПолотна(new Vector2(f, a), w, h), ПоложениеПолотна(new Vector2(f, b), w, h));
                Gizmos.DrawLine(ПоложениеПолотна(new Vector2(a, f), w, h), ПоложениеПолотна(new Vector2(b, f), w, h));
            }
        }
        int nx = Mathf.Clamp(_сегментовПоШирине, 4, 64), ny = Mathf.Clamp(Mathf.RoundToInt(nx * h / w), 4, 64);
        for (int y = 0; y <= ny; y++)
        for (int x = 0; x <= nx; x++)
        {
            Vector2 uv = new Vector2(x / (float)nx, y / (float)ny);
            if (НаОпоре(uv, out _))
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawSphere(ПоложениеПолотна(uv, w, h), Mathf.Min(w, h) * .012f);
            }
        }
        Gizmos.matrix = old; Gizmos.color = color;
    }

#if UNITY_EDITOR
    [MenuItem("GameObject/Runity/3D/Окружение/Ткань", false, -765)]
    static void Создать(MenuCommand команда)
    {
        var объект = new GameObject("Ткань");
        RunityCustomObjects.РазместитьВИерархии(объект, команда.context as GameObject);
        Undo.RegisterCreatedObjectUndo(объект, "Создать ткань");
        объект.AddComponent<Ткань>();
        Selection.activeGameObject = объект;
    }
#endif
}

#if UNITY_EDITOR
[CustomEditor(typeof(Ткань)), CanEditMultipleObjects]
internal class ТканьEditor : RunityEditor<Ткань>
{
    protected override void Отрисовать()
    {
        НачатьСобытия();
        ОтобразитьСвойство("Назначение", "_вид");
        ЗакончитьСобытия();
        Отметить("модель", "размер", "сегментовПоШирине", "материал");
        НачатьСобытия();
        ОтобразитьСвойствоДля(x => x.вид == ВидТкани.Одежда, "Модель одежды", "_модель");
        ОтобразитьСвойствоДля(x => x.вид != ВидТкани.Одежда, "Размер (м)", "_размер");
        ОтобразитьСвойствоДля(x => x.вид != ВидТкани.Одежда, "Сегментов по ширине", "_сегментовПоШирине");
        ОтобразитьСвойствоДля(x => x.вид != ВидТкани.Одежда, "Материал", "_материал");
        ЗакончитьСобытия();
        if (ЕстьВыбранный(x => x.вид == ВидТкани.Одежда && x.модель == null))
        {
            Текст("Для одежды назначьте модель с костями.", MessageType.Info);
            if (GUILayout.Button("Взять модели с выбранных объектов"))
            {
                foreach (Ткань ткань in components)
                {
                    if (ткань.вид != ВидТкани.Одежда || ткань.модель != null || !ткань.TryGetComponent(out SkinnedMeshRenderer модель)) continue;
                    Undo.RecordObject(ткань, "Назначить модель ткани");
                    ткань.модель = модель;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(ткань);
                }
            }
        }
        if (ЕстьВыбранный(x => x.вид != ВидТкани.Одежда))
            Текст("Жёлтые точки в Scene показывают крепления полотна.");
        НачатьСобытия();
        Отметить("крепления");
        if (targets.Length == 1) ОтобразитьСвойство("Дополнительные крепления", "_крепления");
        else Текст("Крепления редактируются по одному объекту.", MessageType.Info);
        ОтобразитьСвойство("Источник ветра", "_ветер");
        ОтобразитьСвойство("Сила ветра", "_силаВетра");
        ОтобразитьСвойство("Учитывать тень по ширине", "_учитыватьТеньПоШирине");
        ЗакончитьСобытия();
    }
    protected override bool ЕстьДополнительныеНастройки => true;
    protected override void ОтрисоватьДополнительно()
    {
        НачатьСобытия();
        ОтобразитьСвойство("Гибкость", "_гибкость");
        ОтобразитьСвойство("Затухание", "_затухание");
        ОтобразитьСвойство("Свобода вершин (м)", "_свобода");
        ОтобразитьСвойство("Учитывать тяжесть", "_тяжесть");
        ОтобразитьСвойство("Считать вне кадра", "_считатьВнеКадра");
        ОтобразитьСвойство("Игнорировать тело", "_исключитьИзВетра");
        ОтобразитьСвойство("Капсулы столкновений", "_капсулы");
        ОтобразитьСвойство("Сферы столкновений", "_сферы");
        ЗакончитьСобытия();
    }
}
#endif
