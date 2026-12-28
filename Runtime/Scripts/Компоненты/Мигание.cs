using System.Collections;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Заставляет объект мигать: после урона, перед исчезновением или чтобы привлечь внимание
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Эффекты/Мигание", 903)]
public class Мигание : RunityComponent
{
    protected override void OnEnable() { }
    // Выключенный объект не доигрывает мигание: заканчиваем его сразу, иначе он остался бы бессмертным
    protected override void OnDisable()
    {
        if (мигает)
        {
            if (процесс != null) StopCoroutine(процесс);
            Закончить(false);
        }
    }

    [SerializeField] Дробное _частота = 10;
    /// <summary>
    /// Сколько раз в секунду объект пропадает и появляется
    /// </summary>
    public Дробное частота { get => _частота; set => _частота = value; }

    [SerializeField] Дробное _длительность = 1;
    /// <summary>
    /// Сколько секунд длится мигание, если запустить его без указания времени
    /// </summary>
    public Дробное длительность { get => _длительность; set => _длительность = value; }

    [SerializeField] Флажок _бессмертиеВоВремяМигания = нет;
    /// <summary>
    /// Если "да", то пока объект мигает, его Здоровье не уменьшается. Классика для игроков после удара
    /// </summary>
    public Флажок бессмертиеВоВремяМигания { get => _бессмертиеВоВремяМигания; set => _бессмертиеВоВремяМигания = value; }

    [SerializeField] Флажок _мигатьПостоянно = нет;
    /// <summary>
    /// Если "да", то объект мигает всё время, пока компонент включён
    /// </summary>
    public Флажок мигатьПостоянно { get => _мигатьПостоянно; set => _мигатьПостоянно = value; }

    [SerializeField] События _приМиге;
    /// <summary>
    /// Срабатывает каждый раз, когда объект пропадает во время мигания
    /// </summary>
    public События приМиге => _приМиге;

    [SerializeField] События _приОкончании;
    /// <summary>
    /// Срабатывает, когда мигание закончилось
    /// </summary>
    public События приОкончании => _приОкончании;

    /// <summary>
    /// Даёт "да", пока объект мигает
    /// </summary>
    public Флажок мигает { get; private set; }

    Coroutine процесс;
    // Что было видно и было ли бессмертие до мигания: после мигания возвращаем как было
    readonly System.Collections.Generic.List<Renderer> мигающие = new System.Collections.Generic.List<Renderer>();
    readonly System.Collections.Generic.Dictionary<CanvasGroup, float> мигающиеГруппы = new System.Collections.Generic.Dictionary<CanvasGroup, float>();
    bool былоБессмертие;
    Здоровье защищаемое;
    bool менялиБессмертие;

    void Update()
    {
        if (мигатьПостоянно && !мигает) Мигнуть(float.PositiveInfinity);
        if (!мигатьПостоянно && мигает && float.IsPositiveInfinity(осталось)) Перестать();
    }

    float осталось;

    /// <summary>
    /// Мигает в течение Длительности. Удобно подключать к событию "При уроне"
    /// </summary>
    public void Мигнуть() => Мигнуть(длительность);

    /// <summary>
    /// Мигает указанное количество секунд
    /// </summary>
    public void Мигнуть(Дробное время)
    {
        if (процесс != null) StopCoroutine(процесс);
        процесс = StartCoroutine(Мигать(время));
    }

    /// <summary>
    /// Сразу прекращает мигание и показывает объект
    /// </summary>
    public void Перестать()
    {
        if (процесс != null) StopCoroutine(процесс);
        Закончить();
    }

    IEnumerator Мигать(float время)
    {
        if (!мигает)
        {
            мигающие.Clear();
            foreach (Renderer отрисовщик in GetComponentsInChildren<Renderer>()) if (отрисовщик.enabled) мигающие.Add(отрисовщик);
            мигающиеГруппы.Clear();
            foreach (CanvasGroup группа in GetComponentsInChildren<CanvasGroup>()) мигающиеГруппы[группа] = группа.alpha;

        }
        мигает = да;
        осталось = время;
        if (бессмертиеВоВремяМигания && !менялиБессмертие && TryGetComponent(out Здоровье здоровье))
        {
            защищаемое = здоровье;
            былоБессмертие = здоровье.бессмертие;
            менялиБессмертие = true;
            здоровье.бессмертие = да;
        }

        bool видно = нет;
        float таймер = 0;

        while (осталось > 0)
        {
            float шаг = 0.5f / Mathf.Max(0.1f, частота);
            if (таймер <= 0)
            {
                ПоказатьВсё(видно);
                if (!видно) _приМиге.ВызватьИз(this, "приМиге");
                видно = !видно;
                таймер = шаг;
            }

            yield return null;
            таймер -= Время.времяСПрошлогоКадра;
            осталось -= Время.времяСПрошлогоКадра;
        }

        Закончить();
    }

    void Закончить(bool сообщить = true)
    {
        bool былоМигание = мигает;
        мигает = нет;
        процесс = null;
        if (былоМигание) ПоказатьВсё(да);
        if (менялиБессмертие && защищаемое != null) защищаемое.бессмертие = былоБессмертие;
        менялиБессмертие = false;
        защищаемое = null;
        if (былоМигание && сообщить) _приОкончании.ВызватьИз(this, "приОкончании");
    }

    // Мигают только те части, что были видны до начала: специально спрятанные остаются спрятанными
    void ПоказатьВсё(bool видно)
    {
        foreach (Renderer отрисовщик in мигающие)
        {
            if (отрисовщик != null) отрисовщик.enabled = видно;
        }
        foreach (var группа in мигающиеГруппы)
        {
            if (группа.Key != null) группа.Key.alpha = видно ? группа.Value : 0;
        }
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Мигание))]
internal class МиганиеEditor : RunityEditor<Мигание>
{
    protected override void Отрисовать()
    {

        Поле("Частота (Гц)", x => x.частота,
            (title, value) => EditorGUILayout.FloatField(title, value));

        Поле("Длительность серии (с)", x => x.длительность,
            (title, value) => EditorGUILayout.FloatField(title, value));

        ОсновноеЕсли(true, nameof(Мигание.бессмертиеВоВремяМигания));
        Поле("Бессмертие во время мигания", x => x.бессмертиеВоВремяМигания,
            (title, value) => EditorGUILayout.Toggle(title, value));

        if (ЕстьВыбранный(x => x.бессмертиеВоВремяМигания && x.GetComponent<Здоровье>() == null))
            Текст("Для защиты во время мигания добавьте Здоровье на этот объект.", MessageType.Warning);
        Поле("Мигать постоянно", x => x.мигатьПостоянно,
            (title, value) => EditorGUILayout.Toggle(title, value));
        if (ЕстьВыбранный(x => x.мигатьПостоянно))
            Текст("В постоянном режиме мигание продолжается до отключения режима или компонента.", MessageType.Info);

        Пробел();

        НачатьСобытия();
        ОтобразитьСобытие("При миге", "_приМиге");
        ОтобразитьСобытие("При окончании", "_приОкончании");
        ЗакончитьСобытия();
    }
}
#endif
