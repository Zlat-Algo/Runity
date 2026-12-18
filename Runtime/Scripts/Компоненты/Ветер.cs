using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

public enum КачествоВетра { Простой, СПрепятствиями, Подробный }

/// <summary>Воздушный поток для физических тел 3D. Синяя ось объекта показывает направление.</summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Окружение/Ветер")]
public class Ветер : RunityComponent
{
    [SerializeField] Vector3 _направление = Vector3.forward;
    /// <summary>Мировое направление, в котором дует ветер.</summary>
    public Направление3D направление
    {
        get => transform.TransformDirection(_направление.sqrMagnitude > 0.0001f ? _направление.normalized : Vector3.forward);
        set
        {
            Vector3 вектор = value;
            if (вектор.sqrMagnitude > 0.0001f) _направление = transform.InverseTransformDirection(вектор.normalized);
        }
    }

    [SerializeField, Min(0)] float _скорость = 5;
    /// <summary>Скорость воздуха в метрах в секунду.</summary>
    public Дробное скорость { get => _скорость; set => _скорость = Mathf.Max(0, value); }
    [SerializeField, Range(0, 1)] float _порывы = 0.2f;
    /// <summary>Изменение скорости потока от порывов.</summary>
    public Дробное порывы { get => _порывы; set => _порывы = Mathf.Clamp01(value); }
    [SerializeField] КачествоВетра _качество = КачествоВетра.СПрепятствиями;
    /// <summary>Сколько лучей использовать для проверки препятствий.</summary>
    public КачествоВетра качество { get => _качество; set => _качество = value; }
    [SerializeField] bool _ограничитьЗоной;
    /// <summary>Ограничить действие коробкой в локальных координатах объекта.</summary>
    public Флажок ограничитьЗоной { get => _ограничитьЗоной; set => _ограничитьЗоной = value; }
    [SerializeField] Vector3 _размерЗоны = new(20, 10, 20);
    /// <summary>Размер зоны в локальных координатах.</summary>
    public Направление3D размерЗоны { get => _размерЗоны; set => _размерЗоны = Vector3.Max((Vector3)value, Vector3.one * 0.01f); }
    [SerializeField] LayerMask _слоиТел = -1;
    [SerializeField] LayerMask _препятствия = -1;
    [SerializeField, Min(0)] float _силаСопротивления = 1;
    /// <summary>Коэффициент аэродинамического сопротивления.</summary>
    public Дробное силаСопротивления { get => _силаСопротивления; set => _силаСопротивления = Mathf.Max(0, value); }
    [SerializeField, Min(0)] float _дальностьПроверки = 30;
    [SerializeField, Min(0)] float _пределУскорения = 30;

    sealed class Тело
    {
        public Rigidbody тело;
        public List<Collider> части;
        public float поток;
    }
    sealed class ТелоСцены
    {
        public Rigidbody тело;
        public readonly List<Collider> части = new();
        public int обновление;
    }
    // Все ветры разделяют обнаружение тел. Поиск всей сцены выполняется раз в
    // секунду, а состав коллайдеров считывается один раз на тело, независимо от числа ветров.
    static readonly List<ТелоСцены> телаСцены = new();
    static readonly Dictionary<Rigidbody, ТелоСцены> реестр = new();
    static readonly List<Rigidbody> удалитьИзРеестра = new();
    static float обновитьРеестрПосле = -1;
    static int номерОбновления;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void СброситьРеестр()
    {
        телаСцены.Clear();
        реестр.Clear();
        удалитьИзРеестра.Clear();
        обновитьРеестрПосле = -1;
        номерОбновления = 0;
    }

    static void ОбновитьРеестр()
    {
        float сейчас = Time.fixedTime;
        if (сейчас >= обновитьРеестрПосле - 1 && сейчас < обновитьРеестрПосле) return;
        обновитьРеестрПосле = сейчас + 1;
        номерОбновления++;
        телаСцены.Clear();
        foreach (Rigidbody тело in Object.FindObjectsByType<Rigidbody>())
        {
            if (!реестр.TryGetValue(тело, out ТелоСцены запись))
            {
                запись = new ТелоСцены { тело = тело };
                реестр.Add(тело, запись);
            }
            тело.GetComponentsInChildren(false, запись.части);
            запись.обновление = номерОбновления;
            телаСцены.Add(запись);
        }
        удалитьИзРеестра.Clear();
        foreach (var пара in реестр)
            if (пара.Key == null || пара.Value.обновление != номерОбновления) удалитьИзРеестра.Add(пара.Key);
        foreach (Rigidbody тело in удалитьИзРеестра) реестр.Remove(тело);
        удалитьИзРеестра.Clear();
    }
    readonly List<Тело> тела = new();
    readonly RaycastHit[] попадания = new RaycastHit[16];
    float обновитьПосле;
    int следующее;

    protected override void OnEnable() { if (Application.isPlaying) обновитьПосле = 0; }
    protected override void OnDisable() { тела.Clear(); следующее = 0; }

    void ОбновитьСписок()
    {
        ОбновитьРеестр();
        PhysicsScene сцена = gameObject.scene.GetPhysicsScene();
        var прежние = new Dictionary<Rigidbody, Тело>();
        foreach (Тело запись in тела) if (запись.тело != null) прежние[запись.тело] = запись;
        тела.Clear();
        foreach (ТелоСцены часть in телаСцены)
        {
            Rigidbody тело = часть.тело;
            if (тело.isKinematic || !тело.gameObject.scene.GetPhysicsScene().Equals(сцена) ||
                (_слоиТел.value & (1 << тело.gameObject.layer)) == 0) continue;
            float поток = прежние.TryGetValue(тело, out Тело запись) ? запись.поток : 0;
            тела.Add(new Тело { тело = тело, части = часть.части, поток = поток });
        }
        if (тела.Count > 0) следующее %= тела.Count;
        обновитьПосле = Time.fixedTime + 1;
    }

    bool Открыт(PhysicsScene сцена, Vector3 начало, Vector3 противВетра, Rigidbody тело)
    {
        int число = сцена.Raycast(начало, противВетра, попадания, _дальностьПроверки,
            _препятствия, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < число; i++)
        {
            Collider преграда = попадания[i].collider;
            if (преграда != null && преграда.attachedRigidbody != тело && !преграда.transform.IsChildOf(transform)) return false;
        }
        return число < попадания.Length;
    }

    bool ВЗоне(Vector3 центр)
    {
        if (!_ограничитьЗоной) return true;
        Vector3 локально = transform.InverseTransformPoint(центр), половина = _размерЗоны * 0.5f;
        return Mathf.Abs(локально.x) <= половина.x && Mathf.Abs(локально.y) <= половина.y && Mathf.Abs(локально.z) <= половина.z;
    }

    void FixedUpdate()
    {
        if (Time.fixedTime >= обновитьПосле) ОбновитьСписок();
        if (тела.Count == 0 || _скорость <= 0) return;
        Vector3 направлениеПотока = направление;
        PhysicsScene сцена = gameObject.scene.GetPhysicsScene();
        // Проверки распределены между физическими кадрами, чтобы избежать пиков нагрузки.
        if (_качество != КачествоВетра.Простой)
        {
            int проверено = 0;
            Vector3 бок = Vector3.Cross(направлениеПотока, Vector3.up);
            if (бок.sqrMagnitude < 0.01f) бок = Vector3.right;
            бок.Normalize();
            Vector3 верх = Vector3.Cross(бок, направлениеПотока).normalized;
            for (int просмотрено = 0; просмотрено < тела.Count && проверено < 32; просмотрено++)
            {
                Тело запись = тела[следующее];
                следующее = (следующее + 1) % тела.Count;
                if (запись.тело == null || запись.тело.isKinematic || !запись.тело.gameObject.activeInHierarchy ||
                    !запись.тело.gameObject.scene.GetPhysicsScene().Equals(сцена) || !ВЗоне(запись.тело.worldCenterOfMass)) continue;
                проверено++;
                Vector3 точка = запись.тело.worldCenterOfMass - направлениеПотока * 0.05f;
                int открыто = Открыт(сцена, точка, -направлениеПотока, запись.тело) ? 1 : 0;
                int всего = 1;
                if (_качество == КачествоВетра.Подробный)
                {
                    float радиус = 0.25f;
                    foreach (Collider часть in запись.части)
                        if (часть != null && часть.attachedRigidbody == запись.тело && !часть.isTrigger)
                            радиус = Mathf.Max(радиус, Mathf.Min(2, часть.bounds.extents.magnitude * 0.5f));
                    if (Открыт(сцена, точка + бок * радиус, -направлениеПотока, запись.тело)) открыто++;
                    if (Открыт(сцена, точка - бок * радиус, -направлениеПотока, запись.тело)) открыто++;
                    if (Открыт(сцена, точка + верх * радиус, -направлениеПотока, запись.тело)) открыто++;
                    if (Открыт(сцена, точка - верх * радиус, -направлениеПотока, запись.тело)) открыто++;
                    всего = 5;
                }
                запись.поток = (float)открыто / всего;
            }
        }
        foreach (Тело запись in тела)
        {
            Rigidbody тело = запись.тело;
            if (тело == null || тело.isKinematic || !тело.gameObject.activeInHierarchy ||
                !тело.gameObject.scene.GetPhysicsScene().Equals(сцена)) continue;
            Vector3 центр = тело.worldCenterOfMass;
            if (!ВЗоне(центр)) continue;
            float доля = _качество == КачествоВетра.Простой ? 1 : запись.поток;
            if (доля <= 0) continue;
            Bounds границы = new();
            bool есть = false;
            foreach (Collider часть in запись.части)
            {
                if (часть == null || !часть.enabled || часть.isTrigger || часть.attachedRigidbody != тело) continue;
                if (!есть) { границы = часть.bounds; есть = true; } else границы.Encapsulate(часть.bounds);
            }
            if (!есть) continue;
            float порыв = (Mathf.PerlinNoise(центр.x * 0.07f + Time.fixedTime * 0.3f, центр.z * 0.07f) * 2 - 1) * _порывы;
            Vector3 относительная = направлениеПотока * (_скорость * (1 + порыв)) - тело.linearVelocity;
            float скорость = относительная.magnitude;
            if (скорость < 0.001f) continue;
            Vector3 ось = относительная / скорость;
            Vector3 размер = границы.size;
            float площадь = Mathf.Abs(ось.x) * размер.y * размер.z + Mathf.Abs(ось.y) * размер.x * размер.z
                + Mathf.Abs(ось.z) * размер.x * размер.y;
            float сила = 0.5f * 1.225f * _силаСопротивления * площадь * скорость * скорость * доля;
            сила = Mathf.Min(сила, тело.mass * _пределУскорения);
            тело.AddForce(ось * сила, ForceMode.Force);
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.35f, 0.85f, 1);
        if (_ограничитьЗоной)
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, _размерЗоны);
            Gizmos.matrix = Matrix4x4.identity;
        }
        Vector3 конец = transform.position + (Vector3)направление * 3;
        Gizmos.DrawLine(transform.position, конец);
        Gizmos.DrawSphere(конец, 0.12f);
    }

#if UNITY_EDITOR
    [MenuItem("GameObject/Runity/3D/Окружение/Ветер", false, 40)]
    static void Создать(MenuCommand команда)
    {
        var объект = new GameObject("Ветер");
        Undo.RegisterCreatedObjectUndo(объект, "Создать ветер");
        GameObjectUtility.SetParentAndAlign(объект, команда.context as GameObject);
        объект.AddComponent<Ветер>();
        Selection.activeGameObject = объект;
    }
#endif
}

#if UNITY_EDITOR
[CustomEditor(typeof(Ветер)), CanEditMultipleObjects]
internal class ВетерEditor : RunityEditor<Ветер>
{
    protected override void Отрисовать()
    {
        Текст("Ветер действует на физические тела 3D. В подробном режиме препятствия проверяются пятью лучами.");
        Поле("Направление", x => x.направление, (t, v) => EditorGUILayout.Vector3Field(t, v));
        Поле("Скорость (м/с)", x => x.скорость, (t, v) => EditorGUILayout.FloatField(t, v));
        Поле("Порывы", x => x.порывы, (t, v) => EditorGUILayout.Slider(t, v, 0, 1));
        Поле("Качество", x => x.качество, (t, v) => (КачествоВетра)EditorGUILayout.EnumPopup(t, v));
        Поле("Ограничить зоной", x => x.ограничитьЗоной, (t, v) => EditorGUILayout.Toggle(t, v));
        if (компонент.ограничитьЗоной)
            Поле("Размер зоны", x => x.размерЗоны, (t, v) => EditorGUILayout.Vector3Field(t, v));
        Поле("Сопротивление", x => x.силаСопротивления, (t, v) => EditorGUILayout.FloatField(t, v));
    }
}
#endif
