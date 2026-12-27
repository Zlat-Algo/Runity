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
[AddComponentMenu("  Runity/Камера/Камера вокруг игрока", 301)]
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
    /// <summary>Камера повторяет поворот цели, если её поворот не вычисляется из направления движения относительно камеры.</summary>
    public Флажок держатьсяПозадиЦели { get => _держатьсяПозадиЦели; set => _держатьсяПозадиЦели = value; }

    [SerializeField] Флажок _следоватьЗаДвижением;
    /// <summary>Плавно доворачивать камеру за движением цели. При движении назад обзор сохраняется, ручной поворот имеет приоритет.</summary>
    public Флажок следоватьЗаДвижением { get => _следоватьЗаДвижением; set => _следоватьЗаДвижением = value; }

    float поворот, наклон = 15, уголЦели, доАвтоповорота;
    bool инициализирована;
    // Опора ввода — текущий азимут камеры. Поворот модели персонажа в неё не входит.
    public static Vector3 НаправлениеДвижения(Transform движущийся)
    {
        Camera камера = Camera.main;
        if (камера == null) return Vector3.forward;
        if (камера.TryGetComponent(out КамераВокругИгрока опора) && опора.isActiveAndEnabled &&
            опора.инициализирована && опора._цель == движущийся)
            return Quaternion.Euler(0, опора.поворот, 0) * Vector3.forward;
        Vector3 вперёд = камера.transform.forward;
        вперёд.y = 0;
        return вперёд.sqrMagnitude > 0.0001f ? вперёд.normalized : Vector3.forward;
    }
    Transform предыдущаяЦель;

    static bool НадИнтерфейсом() => UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();

    void Start()
    {
        if (_цель == null) _цель = ПоискОбъектов.ИгрокРядом(transform.position);
        // Начальный поворот - как камера стоит на сцене
        Vector3 углы = transform.eulerAngles;
        поворот = углы.y;
        инициализирована = true;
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
                float поворотМыши = смещение.x * чувствительность;
                if (Mathf.Abs(поворотМыши) > 0.001f || Mathf.Abs(смещение.y) > 0.001f)
                {
                    доАвтоповорота = 0.75f;
                }
                поворот += поворотМыши;
                наклон = Mathf.Clamp(наклон - смещение.y * чувствительность, -40, 75);
            }
            // Курсор мог освободиться (Escape в редакторе) - щелчок прячет его снова
            else if (_спрятатьКурсор && Управление.ЛКМНажата && !НадИнтерфейсом()) Мышка.режим = РежимМышки.Отключенная;

            if (Мышка.прокрутка != 0) расстояние = (float)_расстояние - Mathf.Sign(Мышка.прокрутка) * 0.5f;
        }

        float новыйУгол = _цель.eulerAngles.y;
        доАвтоповорота = Mathf.Max(0, доАвтоповорота - Time.deltaTime);
        if (_следоватьЗаДвижением && _цель.TryGetComponent(out Персонаж персонаж))
        {
            Vector3 движение = персонаж.горизонтальнаяСкорость;
            движение.y = 0;
            if (доАвтоповорота <= 0)
                поворот = ПовернутьЗаДвижением(поворот, движение, Time.deltaTime);
        }
        else if (_держатьсяПозадиЦели && предыдущаяЦель == _цель &&
            !(_цель.TryGetComponent(out Персонаж управляемый) &&
              управляемый.поворачиватьПоДвижению &&
              управляемый.относительноЧего == ОтносительноЧегоДвижение.ОтносительноКамеры))
            // Иначе поворот персонажа, вычисленный от камеры, снова повернёт саму камеру.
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

    // При движении боком камера непрерывно доворачивает к направлению движения.
    // При движении назад камера сохраняет обзор, чтобы не разворачивать игрока на 180°.
    internal static float ПовернутьЗаДвижением(float угол, Vector3 движение, float шаг)
    {
        движение.y = 0;
        Vector3 вперёд = Quaternion.Euler(0, угол, 0) * Vector3.forward;
        if (движение.sqrMagnitude <= 0.01f || Vector3.Dot(движение.normalized, вперёд) < -0.1f)
            return угол;
        float желаемый = Mathf.Atan2(движение.x, движение.z) * Mathf.Rad2Deg;
        return Mathf.LerpAngle(угол, желаемый, 1 - Mathf.Exp(-3 * Mathf.Max(0, шаг)));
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
        Поле("Расстояние (м)", x => x.расстояние, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Высота взгляда (м)", x => x.высотаВзгляда, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Следовать за направлением движения", x => x.следоватьЗаДвижением,
            (title, value) => EditorGUILayout.Toggle(title, value));
        Поле("Чувствительность", x => x.чувствительность, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Ближе всего (м)", x => x.ближе, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Дальше всего (м)", x => x.дальше, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Спрятать курсор", x => x.спрятатьКурсор, (title, value) => EditorGUILayout.Toggle(title, value));
        Поле("Повторять поворот цели", x => x.держатьсяПозадиЦели, (title, value) => EditorGUILayout.Toggle(title, value));
        if (ЕстьВыбранный(x => x.следоватьЗаДвижением && x.держатьсяПозадиЦели))
            Текст("При включённых двух режимах камера сначала следует за движением персонажа.");
        if (ЕстьВыбранный(x => x.ближе > x.дальше))
            Текст("Ближайшее расстояние больше дальнего. Исправьте границы зума.", MessageType.Warning);
        if (компонент.держатьсяПозадиЦели && компонент.цель != null &&
            компонент.цель.TryGetComponent(out Персонаж персонаж) && персонаж.поворачиватьПоДвижению &&
            персонаж.относительноЧего == ОтносительноЧегоДвижение.ОтносительноКамеры)
            Текст("Поворот персонажа зависит от камеры. Повторение поворота цели здесь отключено, чтобы камера не вращалась сама.");
    }
}
#endif
