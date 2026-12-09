using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// 3D-вода: физические тела в ней всплывают, качаются на волнах и тормозятся водой, а Персонаж в ней плавает (пробел - вверх).
/// Тело плавает, если его масса на кубометр (по размеру коллайдера) меньше плотности воды, иначе тонет. Верх коллайдера - поверхность воды.
/// Нужен коллайдер-триггер на весь объём воды
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/ Физика 3D/Вода")]
public class Вода : RunityComponent
{
    protected override void OnEnable() { }
    protected override void OnDisable() => вВоде.Clear();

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
        // Персонаж (CharacterController) двигается не физикой: вода сообщает ему, что он плавает
        if (другой is CharacterController && другой.TryGetComponent(out Персонаж персонаж))
        {
            персонаж.вода = this;
            _приПогружении.Вызвать(персонаж.gameObject);
            return;
        }
        Rigidbody тело = другой.attachedRigidbody;
        if (тело == null || тело.isKinematic) return;
        вВоде.TryGetValue(тело, out int было);
        вВоде[тело] = было + 1;
        if (было == 0) _приПогружении.Вызвать(тело.gameObject);
    }

    void OnTriggerExit(Collider другой)
    {
        if (другой is CharacterController && другой.TryGetComponent(out Персонаж персонаж))
        {
            if (персонаж.вода == this) персонаж.вода = null;
            return;
        }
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
            Толкать(тело);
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
            тело.AddForceAtPosition(выталкивание, точка, ForceMode.Force);
        }

        if (погружениеВсего <= 0) return;
        // Вода тормозит тем сильнее, чем глубже тело в неё ушло
        float торможение = Mathf.Clamp01((float)_сопротивление * погружениеВсего * Time.fixedDeltaTime);
        тело.linearVelocity *= 1 - торможение;
        тело.angularVelocity *= 1 - торможение;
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

        Пробел();

        НачатьСобытия();
        ОтобразитьСобытие("При погружении", "_приПогружении");
        ЗакончитьСобытия();
    }
}
#endif
