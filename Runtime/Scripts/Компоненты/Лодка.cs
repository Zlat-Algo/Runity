using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>Простая лодка с тягой и рулём. Плавучесть создаёт компонент Вода.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ФизическоеТело))]
[AddComponentMenu("  Runity/Транспорт/Лодка")]
public class Лодка : RunityComponent
{
    [SerializeField] bool _управляетИгрок = true;
    /// <summary>W/S задают тягу, A/D поворачивают руль.</summary>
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
        Вода вода = Вода.НайтиРядом(тело.worldCenterOfMass, _запасДоВоды);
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
        лодка.AddComponent<Лодка>();
        Rigidbody тело = лодка.GetComponent<Rigidbody>();
        тело.mass = 2500;
        тело.interpolation = RigidbodyInterpolation.Interpolate;
        тело.centerOfMass = new Vector3(0, -0.25f, 0);
        var корпус = new GameObject("Корпус");
        Undo.RegisterCreatedObjectUndo(корпус, "Создать корпус");
        корпус.transform.SetParent(лодка.transform, false);
        string путь = AssetDatabase.GUIDToAssetPath("6cc5bf0b56bb4ddaa6c2f5c50857f5fd");
        GameObject модель = AssetDatabase.LoadAssetAtPath<GameObject>(путь);
        MeshFilter источник = модель != null ? модель.GetComponentInChildren<MeshFilter>() : null;
        var фильтр = корпус.AddComponent<MeshFilter>();
        var отрисовщик = корпус.AddComponent<MeshRenderer>();
        if (источник != null) фильтр.sharedMesh = источник.sharedMesh;
        else
        {
            var образец = GameObject.CreatePrimitive(PrimitiveType.Cube);
            фильтр.sharedMesh = образец.GetComponent<MeshFilter>().sharedMesh;
            корпус.transform.localScale = new Vector3(2, 0.9f, 4.8f);
            Object.DestroyImmediate(образец);
        }
        отрисовщик.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Material.mat");
        Selection.activeGameObject = лодка;
    }
#endif
}
