using UnityEngine;
using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>Лодка движется по воде с помощью двигателя и руля. Добавьте на сцену воду и настройте физическое тело корпуса.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ФизическоеТело))]
[AddComponentMenu("  Runity/Транспорт/Лодка", 401)]
public class Лодка : RunityComponent, ISerializationCallbackReceiver
{
    static readonly HashSet<Лодка> активные = new();
    internal static IReadOnlyCollection<Лодка> Активные => активные;

    [SerializeField] bool _вырезатьВоду = true;
    /// <summary>Скрывает воду внутри стандартного корпуса или коробок «Объём плавучести». Для другого корпуса добавьте такие коробки.</summary>
    public Флажок вырезатьВоду { get => _вырезатьВоду; set => _вырезатьВоду = value; }

    protected override void OnEnable()
    {
        base.OnEnable();
        if (Application.isPlaying) активные.Add(this);
    }

    protected override void OnDisable()
    {
        активные.Remove(this);
        base.OnDisable();
    }

#if UNITY_EDITOR
    void OnValidate() => Вода.ПометитьПредпросмотр();
#endif

    [SerializeField] bool _управляетИгрок = true;
    /// <summary>Если включено, игрок управляет двигателем и поворотом клавишами движения. Выключите для управления из своего скрипта.</summary>
    public Флажок управляетИгрок { get => _управляетИгрок; set => _управляетИгрок = value; }
    [SerializeField, Min(0)] float _тяга = 4000;
    /// <summary>Максимальная сила двигателя в ньютонах. Газ из кода задаёт долю этой силы от -1 до 1.</summary>
    public Дробное тяга { get => _тяга; set => _тяга = Mathf.Max(0, value); }
    [SerializeField, Min(0)] float _руль = 2;
    /// <summary>Действие руля при движении через воду. 0 отключает управляющий поворот, большие значения усиливают действие с постепенным насыщением.</summary>
    public Дробное эффективностьРуля { get => _руль; set => _руль = Mathf.Max(0, value); }
    [SerializeField, Min(0.1f)] float _запасДоВоды = 1.5f;
    /// <summary>Дальность поиска воды от центра тяжести в ручном режиме. При записи этого свойства включается ручной режим.</summary>
    public Дробное запасДоВоды { get => _запасДоВоды; set { _запасДоВоды = Mathf.Max(0.1f, value); _автоПоискВоды = false; } }
    [SerializeField] bool _автоПоискВоды = true;
    [SerializeField, HideInInspector] int _версияПоискаВоды;

    public void OnBeforeSerialize() { }
    public void OnAfterDeserialize()
    {
        // В старых сценах дальность от центра могла быть настроена вручную.
        if (_версияПоискаВоды == 0) { _автоПоискВоды = false; _версияПоискаВоды = 1; }
    }

    void Reset() { _автоПоискВоды = true; _версияПоискаВоды = 1; }
    /// <summary>Искать воду по нижней и верхней границам корпуса. При выключении используется ручная дальность от центра.</summary>
    public Флажок автоПоискВоды { get => _автоПоискВоды; set => _автоПоискВоды = value; }
    /// <summary>Управление двигателем из скрипта: 1 — вперёд, 0 — двигатель не толкает, -1 — назад. Работает, когда выключено управление игроком.</summary>
    public float газ { get; set; }
    /// <summary>Управление поворотом из скрипта: -1 — влево, 0 — прямо, 1 — вправо. Работает, когда выключено управление игроком.</summary>
    public float руль { get; set; }
    Rigidbody тело;
    readonly List<Collider> части = new();
    void Awake()
    {
        тело = GetComponent<Rigidbody>();
        if (_версияПоискаВоды == 0) { _автоПоискВоды = true; _версияПоискаВоды = 1; }
    }

    // Границы считаются в горизонтальных осях корпуса в физической позе Rigidbody.
    // Это сохраняет размеры при повороте и учитывает дочерние коллайдеры.
    bool ГраницыКорпуса(Vector3 вперёд, Vector3 вправо, out Vector3 мин, out Vector3 макс)
    {
        тело.GetComponentsInChildren(false, части);
        мин = Vector3.one * float.PositiveInfinity;
        макс = Vector3.one * float.NegativeInfinity;
        bool естьОбъёмы = false;
        foreach (Collider c in части)
            if (c != null && c.enabled && c.attachedRigidbody == тело && c.isTrigger &&
                c.TryGetComponent<ОбъёмПлавучести>(out var m) && m.isActiveAndEnabled) естьОбъёмы = true;
        Quaternion поправка = тело.rotation * Quaternion.Inverse(transform.rotation);
        foreach (Collider c in части)
        {
            if (c == null || !c.enabled || c.attachedRigidbody != тело) continue;
            bool объём = c.isTrigger && c.TryGetComponent<ОбъёмПлавучести>(out var m) && m.isActiveAndEnabled;
            if (естьОбъёмы ? !объём : c.isTrigger) continue;
            Transform t = c.transform;
            Bounds local;
            if (c is BoxCollider box) local = new Bounds(box.center, box.size);
            else if (c is SphereCollider sphere) local = new Bounds(sphere.center, Vector3.one * sphere.radius * 2);
            else if (c is CapsuleCollider cap)
            {
                Vector3 size = Vector3.one * cap.radius * 2;
                size[cap.direction] = Mathf.Max(cap.height, cap.radius * 2);
                local = new Bounds(cap.center, size);
            }
            else if (c is MeshCollider mesh && mesh.sharedMesh != null) local = mesh.sharedMesh.bounds;
            else continue;
            Vector3 center = тело.position + поправка * (t.TransformPoint(local.center) - transform.position);
            Vector3 a = поправка * t.TransformVector(Vector3.right * local.extents.x);
            Vector3 b = поправка * t.TransformVector(Vector3.up * local.extents.y);
            Vector3 d = поправка * t.TransformVector(Vector3.forward * local.extents.z);
            Vector3 rel = center - тело.worldCenterOfMass;
            Vector3 координаты = new(Vector3.Dot(rel, вправо), rel.y, Vector3.Dot(rel, вперёд));
            float Радиус(Vector3 ось) => Mathf.Abs(Vector3.Dot(a, ось)) + Mathf.Abs(Vector3.Dot(b, ось)) + Mathf.Abs(Vector3.Dot(d, ось));
            Vector3 размер = new(Радиус(вправо), Радиус(Vector3.up), Радиус(вперёд));
            мин = Vector3.Min(мин, координаты - размер);
            макс = Vector3.Max(макс, координаты + размер);
        }
        Vector3 размерКорпуса = макс - мин;
        return float.IsFinite(размерКорпуса.x) && размерКорпуса.x > 0 && размерКорпуса.y > 0 && размерКорпуса.z > 0;
    }

    // Импульс на руле ограничен массой и моментом инерции в точке его приложения.
    // Это сохраняет направление действия при большом ходе и крупных настройках.
    internal static Vector3 ИмпульсРуля(Rigidbody rb, Vector3 корма, Vector3 вперёд, Vector3 вправо,
        Vector3 скоростьВоды, float площадь, float плотность, float настройка, float команда, float dt)
    {
        if (площадь <= 0 || плотность <= 0 || настройка <= 0 || dt <= 0) return Vector3.zero;
        float угол = Mathf.Clamp(команда, -1, 1) * (35 * Mathf.Deg2Rad);
        Vector3 нормаль = вправо * Mathf.Cos(угол) + вперёд * Mathf.Sin(угол);
        Vector3 скорость = Vector3.ProjectOnPlane(rb.GetPointVelocity(корма) - скоростьВоды, Vector3.up);
        float вдольНормали = Vector3.Dot(скорость, нормаль);
        if (скорость.sqrMagnitude < 0.00000001f || Mathf.Abs(вдольНормали) < 0.000001f) return Vector3.zero;
        float коэффициент = 2 * (float)System.Math.Tanh(Mathf.Max(0, настройка) * 0.5f);
        float желаемый = 0.5f * плотность * площадь * коэффициент * скорость.magnitude * Mathf.Abs(вдольНормали) * dt;
        Vector3 плечо = корма - rb.worldCenterOfMass;
        Vector3 момент = Vector3.Cross(плечо, нормаль);
        Quaternion оси = rb.rotation * rb.inertiaTensorRotation;
        Vector3 локальный = Quaternion.Inverse(оси) * момент;
        Vector3 инерция = rb.inertiaTensor;
        float обратнаяМасса = 1 / Mathf.Max(0.000001f, rb.mass) +
            локальный.x * локальный.x / Mathf.Max(0.000001f, инерция.x) +
            локальный.y * локальный.y / Mathf.Max(0.000001f, инерция.y) +
            локальный.z * локальный.z / Mathf.Max(0.000001f, инерция.z);
        float предел = 0.8f * Mathf.Abs(вдольНормали) / обратнаяМасса;
        // При высокой скорости один импульс может повернуть корпус на большой угол
        // за шаг. Ограничиваем добавленный поворот с учётом тензора инерции.
        Vector3 изменениеУгловой = new(локальный.x / Mathf.Max(0.000001f, инерция.x),
            локальный.y / Mathf.Max(0.000001f, инерция.y), локальный.z / Mathf.Max(0.000001f, инерция.z));
        if (изменениеУгловой.magnitude > 0) предел = Mathf.Min(предел, 0.1f / (dt * изменениеУгловой.magnitude));
        return -нормаль * (Mathf.Sign(вдольНормали) * Mathf.Min(желаемый, предел));
    }

    void FixedUpdate()
    {
        if (тело == null || тело.isKinematic) return;
        Vector3 вперёд = Vector3.ProjectOnPlane(тело.rotation * Vector3.forward, Vector3.up).normalized;
        if (вперёд.sqrMagnitude < 0.01f) return;
        Vector3 вправо = Vector3.Cross(Vector3.up, вперёд).normalized;
        bool естьКорпус = ГраницыКорпуса(вперёд, вправо, out Vector3 мин, out Vector3 макс);
        var сцена = gameObject.scene.GetPhysicsScene();
        Вода вода;
        if (_автоПоискВоды && естьКорпус)
        {
            Vector3 центр = тело.worldCenterOfMass;
            float низ = центр.y + мин.y, верх = центр.y + макс.y;
            Vector3 середина = центр + вправо * ((мин.x + макс.x) * 0.5f) + вперёд * ((мин.z + макс.z) * 0.5f);
            вода = Вода.НайтиДляКорпуса(середина, низ, верх, сцена);
            for (int i = 0; i < 4 && вода == null; i++)
            {
                Vector3 точка = середина + вправо * ((i & 1) == 0 ? (макс.x - мин.x) * 0.4f : -(макс.x - мин.x) * 0.4f)
                    + вперёд * ((i & 2) == 0 ? (макс.z - мин.z) * 0.4f : -(макс.z - мин.z) * 0.4f);
                вода = Вода.НайтиДляКорпуса(точка, низ, верх, сцена);
            }
        }
        else вода = Вода.НайтиРядом(тело.worldCenterOfMass, _запасДоВоды, сцена);
        if (вода == null) return;
        float газСейчас = Mathf.Clamp(газ, -1, 1), рульСейчас = Mathf.Clamp(руль, -1, 1);
        if (_управляетИгрок)
        {
            bool можно = Управление.игрокУправляет;
            газСейчас = !можно ? 0 : (Управление.вперёдУдерживается ? 1 : 0) - (Управление.назадУдерживается ? 1 : 0);
            рульСейчас = !можно ? 0 : (Управление.вправоУдерживается ? 1 : 0) - (Управление.влевоУдерживается ? 1 : 0);
        }
        тело.AddForce(вперёд * (_тяга * газСейчас * (газСейчас < 0 ? 0.4f : 1)), ForceMode.Force);
        if (!естьКорпус) return;
        Vector3 размер = макс - мин;
        Vector3 корма = тело.worldCenterOfMass + вперёд * (макс.z - размер.z * 0.85f)
            + вправо * ((мин.x + макс.x) * 0.5f);
        float площадь = размер.x * Mathf.Min(размер.y, размер.x) * 0.4f;
        Vector3 импульс = ИмпульсРуля(тело, корма, вперёд, вправо, вода.ДвижениеВолны(корма),
            площадь, (float)вода.плотность, _руль, рульСейчас, Time.fixedDeltaTime);
        if (импульс.sqrMagnitude > 0) тело.AddForceAtPosition(импульс, корма, ForceMode.Impulse);
    }

#if UNITY_EDITOR
    [MenuItem("GameObject/Runity/3D/Транспорт/Лодка", false, -754)]
    static void Создать(MenuCommand команда)
    {
        var лодка = new GameObject("Лодка");
        Undo.RegisterCreatedObjectUndo(лодка, "Создать лодку");
        RunityCustomObjects.РазместитьВИерархии(лодка, команда.context as GameObject);
        var коллайдер = лодка.AddComponent<КоллайдерКуб>();
        коллайдер.размер = new Vector3(2, 0.95f, 4.8f);
        коллайдер.центр = new Vector3(0, -0.02f, 0);
        var управление = лодка.AddComponent<Лодка>();
        var физика = лодка.GetComponent<ФизическоеТело>();
        физика.масса = 2500;
        физика.гравитация = true;
        физика.автоЦентрТяжести = false;
        физика.центрТяжести = new Vector3(0, -0.25f, 0);
        Rigidbody тело = физика.оригинал;
        тело.interpolation = RigidbodyInterpolation.Interpolate;
        Undo.RecordObject(управление, "Настроить лодку");
        var корпус = new GameObject("Корпус");
        Undo.RegisterCreatedObjectUndo(корпус, "Создать корпус");
        корпус.transform.SetParent(лодка.transform, false);
        string путь = AssetDatabase.GUIDToAssetPath("6cc5bf0b56bb4ddaa6c2f5c50857f5fd");
        GameObject модель = AssetDatabase.LoadAssetAtPath<GameObject>(путь);
        MeshFilter источник = модель != null ? модель.GetComponentInChildren<MeshFilter>() : null;
        var модельКорпуса = корпус.AddComponent<Моделлер>();
        if (источник != null) модельКорпуса.модель = источник.sharedMesh;
        else
        {
            var образец = GameObject.CreatePrimitive(PrimitiveType.Cube);
            модельКорпуса.модель = образец.GetComponent<MeshFilter>().sharedMesh;
            корпус.transform.localScale = new Vector3(2, 0.9f, 4.8f);
            Object.DestroyImmediate(образец);
            управление.вырезатьВоду = false;
        }
        модельКорпуса.материал = Resources.Load<Material>("Runity/Корпус лодки");
        Selection.activeGameObject = лодка;
    }
#endif
}

#if UNITY_EDITOR
[CustomEditor(typeof(Лодка)), CanEditMultipleObjects]
internal class ЛодкаEditor : RunityEditor<Лодка>
{
    protected override void Отрисовать()
    {
        if (ЕстьВыбранный(x => x.GetComponent<Rigidbody>() == null))
            Текст("Для тяги лодке нужно физическое тело 3D.", MessageType.Warning);
        Поле("Управление игроком", x => x.управляетИгрок,
            (title, value) => EditorGUILayout.Toggle(title, value));
        Поле("Вырезать воду в корпусе", x => x.вырезатьВоду,
            (title, value) => EditorGUILayout.Toggle(title, value));
        Поле("Макс. тяга двигателя (Н)", x => x.тяга,
            (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Действие руля", x => x.эффективностьРуля,
            (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Автопоиск воды по корпусу", x => x.автоПоискВоды,
            (title, value) => EditorGUILayout.Toggle(title, value));
        if (ЕстьВыбранный(x => !x.автоПоискВоды))
            ПолеДля(x => !x.автоПоискВоды, "Поиск от центра (м)", x => x.запасДоВоды,
                (title, value) => EditorGUILayout.FloatField(title, value));
        Отметить(nameof(Лодка.запасДоВоды));
        EditorGUILayout.HelpBox("Газ из кода задайте от -1 до 1. Руль задайте от -1 влево до 1 вправо. " +
            "Руль действует при движении через воду. При малой скорости поворот слабее.", MessageType.Info);
    }
}
#endif
