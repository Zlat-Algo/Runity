using UnityEngine;
using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>Лодка движется по воде с помощью двигателя и руля. Добавьте на сцену воду и настройте физическое тело корпуса.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ФизическоеТело))]
[AddComponentMenu("  Runity/Движение/Транспорт/Лодка", 0)]
public class Лодка : RunityComponent
{
    static readonly HashSet<Лодка> активные = new();
    internal static IReadOnlyCollection<Лодка> Активные => активные;

    [SerializeField] bool _вырезатьВоду = true;
    /// <summary>Убирает поверхность воды внутри стандартного корпуса. Для другой формы выключите этот вырез.</summary>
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
    /// <summary>Сила двигателя в ньютонах.</summary>
    public Дробное тяга { get => _тяга; set => _тяга = Mathf.Max(0, value); }
    [SerializeField, Min(0)] float _руль = 2;
    /// <summary>Чем больше значение, тем резче лодка поворачивает. На высокой скорости руль действует сильнее.</summary>
    public Дробное эффективностьРуля { get => _руль; set => _руль = Mathf.Max(0, value); }
    [SerializeField, Min(0.1f)] float _запасДоВоды = 1.5f;
    /// <summary>Расстояние от центра корпуса до воды, при котором работает двигатель.</summary>
    public Дробное запасДоВоды { get => _запасДоВоды; set => _запасДоВоды = Mathf.Max(0.1f, value); }
    /// <summary>Управление двигателем из скрипта: 1 — вперёд, 0 — двигатель не толкает, -1 — назад. Работает, когда выключено управление игроком.</summary>
    public float газ { get; set; }
    /// <summary>Управление поворотом из скрипта: -1 — влево, 0 — прямо, 1 — вправо. Работает, когда выключено управление игроком.</summary>
    public float руль { get; set; }
    Rigidbody тело;
    readonly List<Collider> части = new();
    void Awake() => тело = GetComponent<Rigidbody>();

    // Размеры корпуса в направлениях движения и руля. Для коробки проекция
    // считается по её осям, поэтому поворот лодки не меняет размеры руля.
    bool РазмерыКорпуса(Vector3 вперёд, Vector3 вправо, out float длина, out float ширина, out float высота)
    {
        тело.GetComponentsInChildren(false, части);
        Vector3 минимум = Vector3.one * float.PositiveInfinity;
        Vector3 максимум = Vector3.one * float.NegativeInfinity;
        foreach (Collider часть in части)
        {
            if (часть == null || !часть.enabled || часть.isTrigger || часть.attachedRigidbody != тело) continue;
            Vector3 центр, a, b, c;
            if (часть is BoxCollider коробка)
            {
                Transform t = коробка.transform;
                центр = t.TransformPoint(коробка.center);
                a = t.TransformVector(Vector3.right * коробка.size.x * 0.5f);
                b = t.TransformVector(Vector3.up * коробка.size.y * 0.5f);
                c = t.TransformVector(Vector3.forward * коробка.size.z * 0.5f);
            }
            else
            {
                Bounds bounds = часть.bounds;
                центр = bounds.center;
                a = Vector3.right * bounds.extents.x;
                b = Vector3.up * bounds.extents.y;
                c = Vector3.forward * bounds.extents.z;
            }
            Vector3 в = центр - тело.worldCenterOfMass;
            Vector3 координаты = new(Vector3.Dot(в, вперёд), Vector3.Dot(в, вправо), в.y);
            float Радиус(Vector3 ось) => Mathf.Abs(Vector3.Dot(a, ось)) + Mathf.Abs(Vector3.Dot(b, ось)) + Mathf.Abs(Vector3.Dot(c, ось));
            Vector3 размер = new(Радиус(вперёд), Радиус(вправо), Радиус(Vector3.up));
            минимум = Vector3.Min(минимум, координаты - размер);
            максимум = Vector3.Max(максимум, координаты + размер);
        }
        Vector3 итог = максимум - минимум;
        длина = итог.x; ширина = итог.y; высота = итог.z;
        return длина > 0 && ширина > 0 && высота > 0 && !float.IsInfinity(длина);
    }

    void FixedUpdate()
    {
        if (тело == null || тело.isKinematic) return;
        Вода вода = Вода.НайтиРядом(тело.worldCenterOfMass, _запасДоВоды, gameObject.scene.GetPhysicsScene());
        if (вода == null) return;
        float газСейчас = Mathf.Clamp(газ, -1, 1), рульСейчас = Mathf.Clamp(руль, -1, 1);
        if (_управляетИгрок)
        {
            bool можно = Управление.игрокУправляет;
            газСейчас = !можно ? 0 : (Управление.вперёдУдерживается ? 1 : 0) - (Управление.назадУдерживается ? 1 : 0);
            рульСейчас = !можно ? 0 : (Управление.вправоУдерживается ? 1 : 0) - (Управление.влевоУдерживается ? 1 : 0);
        }
        Vector3 вперёд = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (вперёд.sqrMagnitude < 0.01f) return;
        Vector3 вправо = Vector3.Cross(Vector3.up, вперёд).normalized;
        Vector3 поток = вода.ДвижениеВолны(тело.worldCenterOfMass);
        float ход = Vector3.Dot(тело.linearVelocity - поток, вперёд);
        тело.AddForce(вперёд * (_тяга * газСейчас * (газСейчас < 0 ? 0.4f : 1)), ForceMode.Force);
        if (рульСейчас == 0 || !РазмерыКорпуса(вперёд, вправо, out float длина, out float ширина, out float высота)) return;
        // Давление потока на руль растёт с квадратом хода. Сила на корме
        // создаёт поворот и боковое смещение, на заднем ходу знак меняется.
        float площадьРуля = ширина * Mathf.Min(высота, ширина) * 0.4f;
        float сила = 0.5f * (float)вода.плотность * ход * Mathf.Abs(ход) * площадьРуля * _руль * рульСейчас;
        Vector3 корма = тело.worldCenterOfMass - вперёд * (длина * 0.35f);
        тело.AddForceAtPosition(-вправо * сила, корма, ForceMode.Force);
    }

#if UNITY_EDITOR
    [MenuItem("GameObject/Runity/3D/Транспорт/Лодка", false, -396)]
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
        Поле("Управление игроком", x => x.управляетИгрок,
            (title, value) => EditorGUILayout.Toggle(title, value));
        Поле("Вырезать воду в корпусе", x => x.вырезатьВоду,
            (title, value) => EditorGUILayout.Toggle(title, value));
        Поле("Тяга (Н)", x => x.тяга,
            (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Сила поворота", x => x.эффективностьРуля,
            (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Запас до воды (м)", x => x.запасДоВоды,
            (title, value) => EditorGUILayout.FloatField(title, value));
    }
}
#endif
