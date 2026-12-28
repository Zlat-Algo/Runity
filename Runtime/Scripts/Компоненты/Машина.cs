#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Простая аркадная машина: W и S - газ и задний ход, A и D - руль, пробел - тормоз. Едет физическим телом,
/// поэтому врезается в стены и катится с горок. Ставится на машину с коллайдером
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ФизическоеТело))]
[AddComponentMenu("  Runity/Транспорт/Машина", 400)]
public class Машина : RunityComponent, IУправляемаяСкорость
{
    protected override void OnEnable() { }
    protected override void OnDisable() { }

    readonly МодификаторыСкорости модификаторы = new();
    public void УстановитьДобавку(UnityEngine.Object источник, float значение) => модификаторы.Установить(источник, значение);
    public void УдалитьДобавку(UnityEngine.Object источник) => модификаторы.Удалить(источник);
    /// <summary>Предел с учётом временных добавок. Разгон остаётся под управлением физики машины.</summary>
    public float целеваяСкорость => Mathf.Max(0, (float)максимальнаяСкорость + модификаторы.сумма);

    [SerializeField] Дробное _максимальнаяСкорость = 20;
    /// <summary>
    /// Быстрее этого машина не разгоняется (единиц в секунду)
    /// </summary>
    public Дробное максимальнаяСкорость { get => _максимальнаяСкорость; set => _максимальнаяСкорость = value; }

    [SerializeField] Дробное _разгон = 10;
    /// <summary>
    /// Насколько быстро машина набирает скорость
    /// </summary>
    public Дробное разгон { get => _разгон; set => _разгон = value; }

    [SerializeField] Дробное _поворот = 100;
    /// <summary>
    /// Насколько быстро машина поворачивает (градусов в секунду на полной скорости)
    /// </summary>
    public Дробное поворот { get => _поворот; set => _поворот = value; }

    [SerializeField] Дробное _сцепление = 5;
    /// <summary>
    /// Как сильно колёса держат дорогу. Меньше - машину сильнее заносит
    /// </summary>
    public Дробное сцепление { get => _сцепление; set => _сцепление = value; }

    [SerializeField, Range(0, 2)] float _управлениеВВоздухе;
    /// <summary>
    /// Сила газа, тормоза и руля в воздухе. 0 — управление выключено, 1 — как на земле, 2 — вдвое сильнее
    /// </summary>
    public Дробное управлениеВВоздухе { get => _управлениеВВоздухе; set => _управлениеВВоздухе = Mathf.Clamp(value, 0, 2); }

    [SerializeField] Флажок _управляетИгрок = да;
    /// <summary>
    /// Если "да", машиной управляют клавиши. Если "нет", её ведут из событий и кода (Газ, Руль)
    /// </summary>
    public Флажок управляетИгрок { get => _управляетИгрок; set => _управляетИгрок = value; }

    /// <summary>
    /// Скорость машины вперёд (отрицательная - назад), единиц в секунду. Удобно для спидометра через Вывод значения
    /// </summary>
    public Дробное скорость => тело != null ? Vector3.Dot(тело.linearVelocity, transform.forward) : 0;

    /// <summary>
    /// Газ из кода: 1 - вперёд, -1 - назад, 0 - отпущен
    /// </summary>
    public Дробное газ { get; set; }

    /// <summary>
    /// Руль из кода: 1 - вправо, -1 - влево
    /// </summary>
    public Дробное руль { get; set; }

    Rigidbody тело;

    static PhysicsMaterial безТрения;

    /// <summary>
    /// Даёт "да", если колёса стоят на дороге
    /// </summary>
    public Флажок наЗемле => НаЗемле();

    bool НаЗемле()
    {
        Collider кузов = GetComponentInChildren<Collider>();
        if (кузов == null) return true;
        Bounds границы = кузов.bounds;
        // Луч вниз от середины машины чуть дальше её днища
        foreach (RaycastHit попадание in Physics.RaycastAll(границы.center, -transform.up, границы.extents.y + 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (!попадание.transform.IsChildOf(transform)) return true;
        return false;
    }

    /// <summary>
    /// Ставит перевернувшуюся машину обратно на колёса чуть выше того места, где она лежит
    /// </summary>
    public void ПоставитьНаКолёса()
    {
        ПоискОбъектов.Телепортировать(gameObject, transform.position + Vector3.up * 1.5f, Quaternion.Euler(0, transform.eulerAngles.y, 0));
    }

    void Awake()
    {
        оригинальныйКомпонент = GetComponent<ФизическоеТело>();
        тело = GetComponent<Rigidbody>();
        // Колёса здесь - это сама логика машины (разгон и сцепление). Трение кузова о дорогу тормозило бы её, поэтому его нет
        if (!Application.isPlaying) return;
        if (безТрения == null) безТрения = new PhysicsMaterial("Машина без трения") { dynamicFriction = 0, staticFriction = 0, frictionCombine = PhysicsMaterialCombine.Minimum };
        foreach (Collider коллайдер in GetComponentsInChildren<Collider>())
            if (!коллайдер.isTrigger && коллайдер.sharedMaterial == null) коллайдер.sharedMaterial = безТрения;
    }

    void FixedUpdate()
    {
        if (тело == null || тело.isKinematic) return;
        float газСейчас = газ, рульСейчас = руль;
        bool тормоз = false;
        if (управляетИгрок)
        {
            bool можно = Управление.игрокУправляет;
            газСейчас = !можно ? 0 : (Управление.вперёдУдерживается ? 1 : 0) - (Управление.назадУдерживается ? 1 : 0);
            рульСейчас = !можно ? 0 : (Управление.вправоУдерживается ? 1 : 0) - (Управление.влевоУдерживается ? 1 : 0);
            тормоз = можно && Управление.пробелУдерживается;
        }

        bool земля = НаЗемле();
        float множитель = земля ? 1 : Mathf.Clamp(_управлениеВВоздухе, 0, 2);
        if (множитель <= 0) return;

        float время = Time.fixedDeltaTime * множитель;
        Vector3 вверхОсь = земля ? transform.up : Vector3.up;
        Vector3 вперёд = Vector3.ProjectOnPlane(transform.forward, вверхОсь).normalized;
        if (вперёд.sqrMagnitude < 0.001f)
            вперёд = Vector3.Cross(transform.right, вверхОсь).normalized;
        Vector3 праваяОсь = Vector3.Cross(вверхОсь, вперёд);
        float вдоль = Vector3.Dot(тело.linearVelocity, вперёд);
        float предел = газСейчас < 0 ? целеваяСкорость * 0.4f : целеваяСкорость;

        // Газ разгоняет до предела, тормоз и отпущенный газ - замедляют
        if (тормоз) вдоль = Mathf.MoveTowards(вдоль, 0, (float)разгон * 2 * время);
        else if (газСейчас != 0) вдоль = Mathf.MoveTowards(вдоль, газСейчас * предел, (float)разгон * время);
        else вдоль = Mathf.MoveTowards(вдоль, 0, (float)разгон * 0.3f * время);

        // Колёса гасят скольжение вбок: чем больше сцепление, тем меньше заносит
        Vector3 вбок = Vector3.Project(тело.linearVelocity, праваяОсь);
        вбок = Vector3.Lerp(вбок, Vector3.zero, 1 - Mathf.Exp(-(float)сцепление * время));
        Vector3 вверх = Vector3.Project(тело.linearVelocity, вверхОсь);
        тело.linearVelocity = вперёд * вдоль + вбок + вверх;

        // Поворачивает только едущая машина, а задним ходом руль работает наоборот, как у настоящей
        float доля = Mathf.Clamp(вдоль / Mathf.Max(1, целеваяСкорость * 0.3f), -1, 1);
        тело.MoveRotation(Quaternion.AngleAxis(рульСейчас * (float)поворот * доля * время, вверхОсь) * тело.rotation);
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Машина))]
internal class МашинаEditor : RunityEditor<Машина>
{
    protected override void Отрисовать()
    {

        foreach (Машина машина in components)
        {
            Rigidbody тело = машина.GetComponent<Rigidbody>();
            bool форма = тело != null && System.Array.Exists(машина.GetComponentsInChildren<Collider>(),
                c => c.enabled && !c.isTrigger && c.attachedRigidbody == тело);
            if (!форма) Текст(машина.name + ": нужен включённый твёрдый коллайдер, связанный с телом машины.", MessageType.Warning);
        }
        Текст("Настройка кузова задаёт массу 1000, интерполяцию и центр масс (0, −0,3, 0).");
        if (GUILayout.Button("Настроить кузов…") && EditorUtility.DisplayDialog("Настроить кузов?",
            "Масса, интерполяция и центр масс выбранных тел будут заменены.", "Настроить", "Отмена"))
        {
            foreach (Машина машина in components)
            {
                Rigidbody тело = машина.GetComponent<Rigidbody>();
                if (тело == null) continue;
                Undo.RecordObject(тело, "Настроить кузов машины");
                тело.mass = 1000;
                тело.interpolation = RigidbodyInterpolation.Interpolate;
                тело.centerOfMass = new Vector3(0, -0.3f, 0);
                PrefabUtility.RecordPrefabInstancePropertyModifications(тело);
            }
        }

        Пробел();

        ПредупреждениеПроУправление();

        ОсновноеЕсли(true, nameof(Машина.сцепление));
        Поле("Максимальная скорость (м/с)", x => x.максимальнаяСкорость, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Управление в воздухе (0 — нет, 1 — как на земле)", x => x.управлениеВВоздухе, (title, value) => EditorGUILayout.Slider(title, value, 0, 2));
        Поле("Разгон (м/с²)", x => x.разгон, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Поворот (°/с)", x => x.поворот, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Сцепление с дорогой", x => x.сцепление, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Управляет игрок", x => x.управляетИгрок, (title, value) => EditorGUILayout.Toggle(title, value));
    }
}
#endif
