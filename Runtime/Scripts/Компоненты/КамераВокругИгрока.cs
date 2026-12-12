#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Камера от третьего лица: держится позади цели, вращается вокруг неё мышью, колесом приближается и отдаляется
/// и не заглядывает сквозь стены. Кладётся на камеру
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(900)]
[AddComponentMenu("  Runity/ Передвижение/ Управление игроком/Камера Вокруг Игрока")]
public class КамераВокругИгрока : RunityComponent
{
    protected override void OnEnable() { }
    protected override void OnDisable() { }

    [SerializeField] Transform _цель;
    /// <summary>
    /// Вокруг кого летает камера. Если пусто - вокруг объекта с тегом Player
    /// </summary>
    public Transform цель { get => _цель; set => _цель = value; }

    [SerializeField] Дробное _расстояние = 5;
    /// <summary>
    /// Как далеко камера от цели
    /// </summary>
    public Дробное расстояние { get => _расстояние; set => _расстояние = Mathf.Clamp(value, _ближе, _дальше); }

    [SerializeField] Дробное _высотаВзгляда = 1.5;
    /// <summary>
    /// На какой высоте над ногами цели находится точка, на которую смотрит камера (обычно - голова)
    /// </summary>
    public Дробное высотаВзгляда { get => _высотаВзгляда; set => _высотаВзгляда = value; }

    [SerializeField] Дробное _чувствительность = 0.15;
    /// <summary>
    /// Как быстро камера поворачивается за мышью
    /// </summary>
    public Дробное чувствительность { get => _чувствительность; set => _чувствительность = value; }

    [SerializeField] Дробное _ближе = 1.5;
    /// <summary>
    /// Ближе этого колесо мыши камеру не придвинет
    /// </summary>
    public Дробное ближе { get => _ближе; set => _ближе = value; }

    [SerializeField] Дробное _дальше = 12;
    /// <summary>
    /// Дальше этого колесо мыши камеру не отодвинет
    /// </summary>
    public Дробное дальше { get => _дальше; set => _дальше = value; }

    [SerializeField] Флажок _спрятатьКурсор = да;
    /// <summary>
    /// Если "да", курсор прячется, и мышь сразу крутит камеру. Если "нет", камера крутится, пока зажата правая кнопка мыши
    /// </summary>
    public Флажок спрятатьКурсор { get => _спрятатьКурсор; set => _спрятатьКурсор = value; }

    [SerializeField] Флажок _держатьсяПозадиЦели;
    /// <summary>Камера поворачивается вместе с целью, сохраняя угол обзора относительно неё</summary>
    public Флажок держатьсяПозадиЦели { get => _держатьсяПозадиЦели; set => _держатьсяПозадиЦели = value; }

    float поворот, наклон = 15, уголЦели;
    Transform предыдущаяЦель;

    static bool НадИнтерфейсом() => UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();

    void Start()
    {
        if (_цель == null) _цель = ПоискОбъектов.ИгрокРядом(transform.position);
        // Начальный поворот - как камера стоит на сцене
        Vector3 углы = transform.eulerAngles;
        поворот = углы.y;
        наклон = Mathf.Clamp(Mathf.DeltaAngle(0, углы.x), -40, 75);
        предыдущаяЦель = _цель;
        if (_цель != null) уголЦели = _цель.eulerAngles.y;
        if (_спрятатьКурсор) Мышка.режим = РежимМышки.Отключенная;
    }

    void LateUpdate()
    {
        if (_цель == null) return;

        if (Управление.игрокУправляет)
        {
            bool крутить = _спрятатьКурсор ? Мышка.режим == РежимМышки.Отключенная : Управление.ПКМУдерживается;
            if (крутить)
            {
                Vector2 смещение = Мышка.смещение;
                поворот += смещение.x * чувствительность;
                наклон = Mathf.Clamp(наклон - смещение.y * чувствительность, -40, 75);
            }
            // Курсор мог освободиться (Escape в редакторе) - щелчок прячет его снова
            else if (_спрятатьКурсор && Управление.ЛКМНажата && !НадИнтерфейсом()) Мышка.режим = РежимМышки.Отключенная;

            if (Мышка.прокрутка != 0) расстояние = (float)_расстояние - Mathf.Sign(Мышка.прокрутка) * 0.5f;
        }

        float новыйУгол = _цель.eulerAngles.y;
        if (_держатьсяПозадиЦели && предыдущаяЦель == _цель)
            поворот = Mathf.Repeat(поворот + Mathf.DeltaAngle(уголЦели, новыйУгол), 360);
        уголЦели = новыйУгол;
        предыдущаяЦель = _цель;
        Quaternion вращение = Quaternion.Euler(наклон, поворот, 0);
        Vector3 центр = _цель.position + Vector3.up * высотаВзгляда;
        float можно = _расстояние;
        // Стена между игроком и камерой: камера придвигается, чтобы не смотреть сквозь неё
        if (Physics.SphereCast(центр, 0.2f, вращение * Vector3.back, out RaycastHit попадание, _расстояние, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && !попадание.transform.IsChildOf(_цель))
        {
            можно = Mathf.Max(0.3f, попадание.distance);
        }
        transform.SetPositionAndRotation(центр - вращение * Vector3.forward * можно, вращение);
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(КамераВокругИгрока))]
internal class КамераВокругИгрокаEditor : RunityEditor<КамераВокругИгрока>
{
    protected override void Отрисовать()
    {
        Текст("Камера от третьего лица: мышь вращает её вокруг игрока, колесо приближает. Чтобы игрок шёл туда, куда смотрит камера, " +
            "у его Персонажа выберите движение «Относительно камеры»");

        Пробел();

        Поле("Цель", x => x.цель, (title, value) => ПолеОбъекта<Transform>(title, value, true));
        Поле("Расстояние", x => x.расстояние, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Высота взгляда", x => x.высотаВзгляда, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Чувствительность", x => x.чувствительность, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Ближе всего", x => x.ближе, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Дальше всего", x => x.дальше, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Спрятать курсор", x => x.спрятатьКурсор, (title, value) => EditorGUILayout.Toggle(title, value));
    }
}
#endif
