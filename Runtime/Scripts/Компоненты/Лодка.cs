using UnityEngine;
using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>Лодка движется по воде с помощью двигателя и руля. Добавьте на сцену воду и настройте физическое тело корпуса.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ФизическоеТело))]
[AddComponentMenu("  Runity/Транспорт/Лодка")]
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
    /// <summary>Управлять тягой и рулём с клавиатуры. При выключении используйте газ и руль из кода.</summary>
    public Флажок управляетИгрок { get => _управляетИгрок; set => _управляетИгрок = value; }
    [SerializeField, Min(0)] float _тяга = 4000;
    /// <summary>Сила двигателя в ньютонах.</summary>
    public Дробное тяга { get => _тяга; set => _тяга = Mathf.Max(0, value); }
    [SerializeField, Min(0)] float _руль = 2;
    /// <summary>Сила поворота руля при движении относительно воды.</summary>
    public Дробное эффективностьРуля { get => _руль; set => _руль = Mathf.Max(0, value); }
    [SerializeField, Min(0.1f)] float _запасДоВоды = 1.5f;
    /// <summary>Расстояние от центра корпуса до воды, при котором работает двигатель.</summary>
    public Дробное запасДоВоды { get => _запасДоВоды; set => _запасДоВоды = Mathf.Max(0.1f, value); }
    /// <summary>Газ из кода от -1 до 1.</summary>
    public float газ { get; set; }
    /// <summary>Руль из кода от -1 до 1.</summary>
    public float руль { get; set; }
    Rigidbody тело;
    void Awake() => тело = GetComponent<Rigidbody>();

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
        Vector3 течение = (Vector3)вода.течение;
        float ход = Vector3.Dot(тело.linearVelocity - течение, вперёд);
        тело.AddForce(вперёд * (_тяга * газСейчас * (газСейчас < 0 ? 0.4f : 1)), ForceMode.Force);
        // Руль работает сильнее при ходе и меняет направление на заднем ходу.
        float поворот = Mathf.Clamp(ход, -5, 5) * рульСейчас * _руль;
        тело.AddTorque(Vector3.up * (поворот * тело.mass), ForceMode.Force);
    }

#if UNITY_EDITOR
    [MenuItem("GameObject/Runity/3D/Транспорт/Лодка", false, -40)]
    static void Создать(MenuCommand команда)
    {
        var лодка = new GameObject("Лодка");
        Undo.RegisterCreatedObjectUndo(лодка, "Создать лодку");
        GameObjectUtility.SetParentAndAlign(лодка, команда.context as GameObject);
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
        Текст("Лодку удерживает на плаву вода. Для работы двигателя корпус должен находиться рядом с поверхностью.");
        Синхрополе("Управление игроком", x => x.управляетИгрок,
            (title, value) => EditorGUILayout.Toggle(title, value), записатьОбёртку: true);
        if (компонент.управляетИгрок) Текст("W/S — тяга вперёд и назад, A/D — поворот.");
        Синхрополе("Вырезать воду в корпусе", x => x.вырезатьВоду,
            (title, value) => EditorGUILayout.Toggle(title, value), записатьОбёртку: true);
        Текст("Вырез соответствует форме стандартной лодки. Для другой модели выключите его.");
        Пробел();
        Синхрополе("Тяга (Н)", x => x.тяга,
            (title, value) => EditorGUILayout.FloatField(title, value), записатьОбёртку: true);
        Синхрополе("Эффективность руля", x => x.эффективностьРуля,
            (title, value) => EditorGUILayout.FloatField(title, value), записатьОбёртку: true);
        Синхрополе("Запас до воды (м)", x => x.запасДоВоды,
            (title, value) => EditorGUILayout.FloatField(title, value), записатьОбёртку: true);
    }
}
#endif
