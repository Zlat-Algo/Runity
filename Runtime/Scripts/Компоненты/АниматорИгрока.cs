using System;
using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// Что сейчас делает персонаж
/// </summary>
public enum СостояниеИгрока { Стоит, Идёт, Бежит, Прыгает, Падает, Приземляется, ПолучаетУрон, Атакует, Умирает }

/// <summary>
/// Какая анимация используется в состоянии
/// </summary>
public enum ВидАнимации { Гиф, Клип }

/// <summary>
/// Анимация для одного состояния: кадровая анимация Runity или обычный анимационный клип
/// </summary>
[Serializable]
public class АнимацияСостояния
{
    /// <summary>
    /// Гиф - работает кадровая анимация Runity. Клип - работает обычный анимационный клип
    /// </summary>
    public ВидАнимации вид;
    /// <summary>
    /// Кадровая анимация Runity
    /// </summary>
    public КадроваяАнимация кадры;
    /// <summary>
    /// Обычный анимационный клип Unity. Используется, если кадровая анимация не указана
    /// </summary>
    public AnimationClip клип;

    /// <summary>
    /// Даёт "да", если анимация указана
    /// </summary>
    public bool есть => вид == ВидАнимации.Гиф ? кадры != null : клип != null;

    /// <summary>
    /// Сколько секунд длится анимация
    /// </summary>
    public float длительность => !есть ? 0 : вид == ВидАнимации.Гиф ? кадры.общаяДлительность : клип.length;
}

/// <summary>
/// Сам переключает анимации персонажа: стоит, идёт, прыгает, падает, получает урон и другие. Нужно только разложить анимации по состояниям
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Анимация/Аниматор игрока", 701)]
public class АниматорИгрока : RunityComponent
{
    protected override void OnEnable() { }
    protected override void OnDisable() { }

    [SerializeField] АнимацияСостояния _стоит = new АнимацияСостояния();
    /// <summary>
    /// Когда персонаж стоит на месте
    /// </summary>
    public АнимацияСостояния стоит => _стоит;

    [SerializeField] АнимацияСостояния _идёт = new АнимацияСостояния();
    /// <summary>
    /// Когда персонаж идёт. Если нет отдельной анимации для ходьбы влево, эта отзеркаливается
    /// </summary>
    public АнимацияСостояния идёт => _идёт;

    [SerializeField] АнимацияСостояния _идётВлево = new АнимацияСостояния();
    /// <summary>
    /// Когда персонаж идёт влево. Необязательно
    /// </summary>
    public АнимацияСостояния идётВлево => _идётВлево;

    [SerializeField] АнимацияСостояния _идётВверх = new АнимацияСостояния();
    /// <summary>
    /// Для вида сверху: когда персонаж идёт вверх. Необязательно
    /// </summary>
    public АнимацияСостояния идётВверх => _идётВверх;

    [SerializeField] АнимацияСостояния _идётВниз = new АнимацияСостояния();
    /// <summary>
    /// Для вида сверху: когда персонаж идёт вниз. Необязательно
    /// </summary>
    public АнимацияСостояния идётВниз => _идётВниз;

    [SerializeField] АнимацияСостояния _бежит = new АнимацияСостояния();
    /// <summary>
    /// Когда персонаж бежит с компонентом Бег. Если не указать, будет ходьба
    /// </summary>
    public АнимацияСостояния бежит => _бежит;

    [SerializeField] АнимацияСостояния _прыгает = new АнимацияСостояния();
    /// <summary>
    /// Когда персонаж летит вверх после прыжка
    /// </summary>
    public АнимацияСостояния прыгает => _прыгает;

    [SerializeField] АнимацияСостояния _падает = new АнимацияСостояния();
    /// <summary>
    /// Когда персонаж падает вниз
    /// </summary>
    public АнимацияСостояния падает => _падает;

    [SerializeField] АнимацияСостояния _приземляется = new АнимацияСостояния();
    /// <summary>
    /// Проигрывается один раз, когда персонаж встал на землю
    /// </summary>
    public АнимацияСостояния приземляется => _приземляется;

    [SerializeField] АнимацияСостояния _получаетУрон = new АнимацияСостояния();
    /// <summary>
    /// Проигрывается один раз, когда Здоровье на этом объекте уменьшилось
    /// </summary>
    public АнимацияСостояния получаетУрон => _получаетУрон;

    [SerializeField] АнимацияСостояния _атакует = new АнимацияСостояния();
    /// <summary>
    /// Проигрывается один раз, когда Атакер или Луч на этом объекте атакует
    /// </summary>
    public АнимацияСостояния атакует => _атакует;

    [SerializeField] АнимацияСостояния _умирает = new АнимацияСостояния();
    /// <summary>
    /// Проигрывается, когда Здоровье закончилось. После неё другие анимации больше не включаются
    /// </summary>
    public АнимацияСостояния умирает => _умирает;

    [SerializeField] Флажок _отзеркаливать = да;
    /// <summary>
    /// Если "да", то при движении влево Спрайтер отзеркаливается, если для этого нет отдельной анимации
    /// </summary>
    public Флажок отзеркаливать { get => _отзеркаливать; set => _отзеркаливать = value; }

    [SerializeField] Дробное _плавностьПерехода = 0.2;
    /// <summary>
    /// За сколько секунд одна анимация плавно перетекает в другую, как в схеме анимаций Unity. 0 - переключаться сразу
    /// </summary>
    public Дробное плавностьПерехода { get => _плавностьПерехода; set => _плавностьПерехода = Mathf.Max(0, value); }

    [SerializeField] Дробное _порогСкорости = 0.1;
    /// <summary>
    /// С какой скорости персонаж считается идущим, а не стоящим
    /// </summary>
    public Дробное порогСкорости { get => _порогСкорости; set => _порогСкорости = value; }

    [SerializeField] События _приСменеСостояния;
    /// <summary>
    /// Срабатывает, когда персонаж начал делать что-то другое
    /// </summary>
    public События приСменеСостояния => _приСменеСостояния;

    /// <summary>
    /// Что персонаж делает сейчас
    /// </summary>
    public СостояниеИгрока состояние { get; private set; }

    АнимацияСостояния играет;
    СостояниеИгрока? разовое;
    float разовоеОсталось;
    bool умер;
    float вВоздухеСекунд;
    int прошлоеЗдоровье = int.MinValue;
    bool атакерБылГотов = true;
    bool лучБылГотов = true;
    Vector3 прошлоеМесто;

    PlayableGraph граф;
    AnimationPlayableOutput выход;
    AnimationMixerPlayable смеситель;
    // Клипы, которые сейчас смешиваются: последний - новый, он набирает силу, остальные затухают
    readonly List<(AnimationClipPlayable клип, float вес)> слои = new List<(AnimationClipPlayable, float)>();

    // Персонаж, физическое тело и другие компоненты могут быть на самом объекте или на родителе, если модель вложена в Игрока
    T Найти<T>() where T : Component => GetComponentInParent<T>();

    void Start() => прошлоеМесто = transform.position;

    // В первой версии вида не было: если в состоянии лежал только клип, переключаем его на Клип
    void OnValidate()
    {
        foreach (АнимацияСостояния анимация in new[] { _стоит, _идёт, _идётВлево, _идётВверх, _идётВниз, _бежит, _прыгает, _падает, _приземляется, _получаетУрон, _атакует, _умирает })
        {
            if (анимация != null && анимация.вид == ВидАнимации.Гиф && анимация.кадры == null && анимация.клип != null) анимация.вид = ВидАнимации.Клип;
        }
    }

    void OnDestroy()
    {
        if (граф.IsValid()) граф.Destroy();
    }

    void Update()
    {
        Vector3 скорость = Скорость();
        bool наЗемле = НаЗемле(скорость);
        Rigidbody2D тело2D = Найти<Rigidbody2D>();
        bool видСверху = тело2D != null && тело2D.gravityScale == 0;

        // Земля под ногами может мигать на один кадр (на склоне, на краю, в начале прыжка). В воздухе персонаж считается
        // только через мгновение или если он явно летит вверх, а приземление - только после настоящего полёта
        float былоВВоздухе = вВоздухеСекунд;
        вВоздухеСекунд = наЗемле ? 0 : вВоздухеСекунд + Время.времяСПрошлогоКадра;
        bool вВоздухе = !наЗемле && (вВоздухеСекунд > 0.12f || скорость.y > 0.5f);

        ПроверитьРазовые(наЗемле && былоВВоздухе > 0.25f);

        if (разовое.HasValue)
        {
            разовоеОсталось -= Время.времяСПрошлогоКадра;
            if (разовоеОсталось <= 0 && разовое != СостояниеИгрока.Умирает) разовое = null;
        }

        Vector3 поЗемле = видСверху ? new Vector3(скорость.x, скорость.y, 0) : new Vector3(скорость.x, 0, скорость.z);
        bool движется = поЗемле.magnitude > порогСкорости;

        // Если после приземления сразу пошли, ходьба не ждёт конца анимации приземления
        if (разовое == СостояниеИгрока.Приземляется && движется) разовое = null;

        СостояниеИгрока новое;
        if (разовое.HasValue) новое = разовое.Value;
        else if (вВоздухе && !видСверху) новое = скорость.y > 0 ? СостояниеИгрока.Прыгает : СостояниеИгрока.Падает;
        else if (движется) новое = Найти<Бег>() != null && Управление.ускорениеУдерживается ? СостояниеИгрока.Бежит : СостояниеИгрока.Идёт;
        else новое = СостояниеИгрока.Стоит;

        bool смена = новое != состояние;
        состояние = новое;
        if (смена) _приСменеСостояния.ВызватьИз(this, "приСменеСостояния");

        АнимацияСостояния нужная = Анимация(новое, скорость, видСверху);
        bool свояАнимацияДляНаправления = нужная == _идётВлево || нужная == _идётВверх || нужная == _идётВниз;

        if (отзеркаливать && !свояАнимацияДляНаправления && Mathf.Abs(скорость.x) > порогСкорости && TryGetComponent(out SpriteRenderer спрайт))
        {
            спрайт.flipX = скорость.x < 0;
        }

        Включить(нужная, перезапустить: смена && разовое.HasValue);
        Смешать();
    }

    // приземлился - персонаж только что встал на землю после настоящего полёта, а не после мигания земли под ногами
    void ПроверитьРазовые(bool приземлился)
    {
        if (умер) return;

        if (Найти<Здоровье>() is Здоровье здоровье)
        {
            int сейчас = здоровье.текущее;
            if (прошлоеЗдоровье != int.MinValue)
            {
                if (сейчас <= 0 && прошлоеЗдоровье > 0)
                {
                    умер = true;
                    Начать(СостояниеИгрока.Умирает, _умирает);
                    return;
                }
                if (сейчас < прошлоеЗдоровье) Начать(СостояниеИгрока.ПолучаетУрон, _получаетУрон);
            }
            прошлоеЗдоровье = сейчас;
        }

        if (Найти<Атакер>() is Атакер атакер)
        {
            if (атакерБылГотов && !атакер.готов) Начать(СостояниеИгрока.Атакует, _атакует);
            атакерБылГотов = атакер.готов;
        }

        if (Найти<Луч>() is Луч луч)
        {
            if (лучБылГотов && !луч.готов) Начать(СостояниеИгрока.Атакует, _атакует);
            лучБылГотов = луч.готов;
        }

        if (приземлился) Начать(СостояниеИгрока.Приземляется, _приземляется);
    }

    // Если у состояния нет анимации, оно просто пропускается
    void Начать(СостояниеИгрока какое, АнимацияСостояния анимация)
    {
        if (!анимация.есть) return;
        if (разовое == СостояниеИгрока.Умирает) return;
        if (разовое.HasValue && Важность(разовое.Value) > Важность(какое)) return;

        разовое = какое;
        разовоеОсталось = анимация.длительность;
        играет = null;
    }

    static int Важность(СостояниеИгрока состояние) => состояние switch
    {
        СостояниеИгрока.Умирает => 4,
        СостояниеИгрока.ПолучаетУрон => 3,
        СостояниеИгрока.Атакует => 2,
        _ => 1
    };

    АнимацияСостояния Анимация(СостояниеИгрока какое, Vector3 скорость, bool видСверху)
    {
        switch (какое)
        {
            case СостояниеИгрока.Умирает: return _умирает;
            case СостояниеИгрока.ПолучаетУрон: return _получаетУрон;
            case СостояниеИгрока.Атакует: return _атакует;
            case СостояниеИгрока.Приземляется: return _приземляется;
            case СостояниеИгрока.Прыгает: return Первая(_прыгает, _падает, _стоит);
            case СостояниеИгрока.Падает: return Первая(_падает, _прыгает, _стоит);
            case СостояниеИгрока.Бежит:
                return _бежит.есть ? _бежит : Анимация(СостояниеИгрока.Идёт, скорость, видСверху);
            case СостояниеИгрока.Идёт:
                if (видСверху && Mathf.Abs(скорость.y) > Mathf.Abs(скорость.x))
                {
                    if (скорость.y > 0 && _идётВверх.есть) return _идётВверх;
                    if (скорость.y < 0 && _идётВниз.есть) return _идётВниз;
                }
                if (скорость.x < 0 && _идётВлево.есть) return _идётВлево;
                return Первая(_идёт, _стоит);
            default: return _стоит;
        }
    }

    static АнимацияСостояния Первая(params АнимацияСостояния[] варианты)
    {
        foreach (АнимацияСостояния вариант in варианты)
        {
            if (вариант.есть) return вариант;
        }
        return варианты[варианты.Length - 1];
    }

    void Включить(АнимацияСостояния анимация, bool перезапустить)
    {
        if (!анимация.есть) return;
        if (анимация == играет && !перезапустить) return;
        играет = анимация;

        if (анимация.вид == ВидАнимации.Гиф)
        {
            if (граф.IsValid()) ОчиститьСлои();

            if (!TryGetComponent(out ПроигрывательКадров проигрыватель))
            {
                проигрыватель = gameObject.AddComponent<ПроигрывательКадров>();
                проигрыватель.играетНаСтарте = нет;
            }
            проигрыватель.Запустить(анимация.кадры);
        }
        else
        {
            if (TryGetComponent(out ПроигрывательКадров проигрыватель)) проигрыватель.Приостановить();
            ИгратьКлип(анимация.клип);
        }
    }

    void ИгратьКлип(AnimationClip клип)
    {
        if (!граф.IsValid())
        {
            Animator аниматор = GetComponent<Animator>();
            if (аниматор == null) аниматор = gameObject.AddComponent<Animator>();

            граф = PlayableGraph.Create(name);
            выход = AnimationPlayableOutput.Create(граф, "Аниматор игрока", аниматор);
            смеситель = AnimationMixerPlayable.Create(граф, 0);
            выход.SetSourcePlayable(смеситель);
            граф.Play();
        }

        // Самые слабые старые слои убираются, чтобы одновременно смешивалось не больше трёх анимаций
        while (слои.Count >= 3)
        {
            int слабый = 0;
            for (int i = 1; i < слои.Count; i++) if (слои[i].вес < слои[слабый].вес) слабый = i;
            слои[слабый].клип.Destroy();
            слои.RemoveAt(слабый);
        }

        AnimationClipPlayable новый = AnimationClipPlayable.Create(граф, клип);
        слои.Add((новый, слои.Count == 0 || плавностьПерехода <= 0 ? 1 : 0));
        Подключить();
        Смешать(0);
    }

    void Подключить()
    {
        for (int i = 0; i < смеситель.GetInputCount(); i++) граф.Disconnect(смеситель, i);
        смеситель.SetInputCount(слои.Count);
        for (int i = 0; i < слои.Count; i++) граф.Connect(слои[i].клип, 0, смеситель, i);
    }

    void ОчиститьСлои()
    {
        foreach (var слой in слои) слой.клип.Destroy();
        слои.Clear();
        if (смеситель.IsValid()) смеситель.SetInputCount(0);
    }

    // Новая анимация набирает силу за время перехода, старые делят остаток и затухают. Сумма всегда 1, поэтому
    // человек не проваливается в позу буквой Т посреди перехода
    void Смешать(float прошло = -1)
    {
        if (!смеситель.IsValid() || слои.Count == 0) return;
        if (прошло < 0) прошло = Время.времяСПрошлогоКадра;
        int последний = слои.Count - 1;
        float сила = плавностьПерехода <= 0 ? 1 : Mathf.Min(1, слои[последний].вес + прошло / (float)плавностьПерехода);
        float старые = 0;
        for (int i = 0; i < последний; i++) старые += слои[i].вес;
        float остаток = 1 - сила;
        for (int i = 0; i < последний; i++)
            слои[i] = (слои[i].клип, старые > 0 ? слои[i].вес / старые * остаток : 0);
        слои[последний] = (слои[последний].клип, сила);

        bool убрать = false;
        for (int i = 0; i < последний; i++) if (слои[i].вес <= 0.001f) убрать = true;
        if (убрать)
        {
            for (int i = последний - 1; i >= 0; i--)
                if (слои[i].вес <= 0.001f) { слои[i].клип.Destroy(); слои.RemoveAt(i); }
            Подключить();
        }
        for (int i = 0; i < слои.Count; i++) смеситель.SetInputWeight(i, слои[i].вес);
    }

    Vector3 Скорость()
    {
        Vector3 результат;
        if (Найти<Rigidbody2D>() is Rigidbody2D тело2D) результат = тело2D.linearVelocity;
        else if (Найти<Rigidbody>() is Rigidbody тело && !тело.isKinematic) результат = тело.linearVelocity;
        else if (Найти<CharacterController>() is CharacterController контроллер) результат = контроллер.velocity;
        else результат = Время.времяСПрошлогоКадра > 0 ? (transform.position - прошлоеМесто) / Время.времяСПрошлогоКадра : Vector3.zero;

        прошлоеМесто = transform.position;
        return результат;
    }

    bool НаЗемле(Vector3 скорость)
    {
        if (Найти<Персонаж>() is Персонаж персонаж) return персонаж.наЗемле;
        if (Найти<Прыжок>() is Прыжок прыжок) return прыжок.чегоТоКасается;
        if (Найти<Rigidbody2D>() is Rigidbody2D тело2D && тело2D.gravityScale == 0) return true;
        return Mathf.Abs(скорость.y) < 0.1f;
    }
}

#if UNITY_EDITOR
[CustomPropertyDrawer(typeof(АнимацияСостояния))]
internal class АнимацияСостоянияDrawer : PropertyDrawer
{
    // Unity supplies the drawer's actual field width through the event width scope
    // when available. Use a single conservative plan for both height and drawing.
    static bool ВСтроку(SerializedProperty property) => ПодписиЛогикиСобытия.ДоступнаяШирина(property) >= 330;
    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        => ВСтроку(property) ? EditorGUIUtility.singleLineHeight :
            EditorGUIUtility.singleLineHeight * 2 + EditorGUIUtility.standardVerticalSpacing;

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);
        var вид = property.FindPropertyRelative("вид");
        Rect строка = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
        bool вСтроку = position.height < EditorGUIUtility.singleLineHeight * 1.5f;
        Rect область = вСтроку ? EditorGUI.PrefixLabel(строка, label) : строка;
        if (!вСтроку) EditorGUI.LabelField(строка, label);
        float y = вСтроку ? position.y : строка.yMax + EditorGUIUtility.standardVerticalSpacing;
        float ширина = Mathf.Min(66, (вСтроку ? область.width : position.width) * 0.4f);
        Rect выбор = new Rect(вСтроку ? область.x : position.x, y, ширина, EditorGUIUtility.singleLineHeight);
        Rect значение = new Rect(выбор.xMax + 3, y,
            Mathf.Max(0, (вСтроку ? область.xMax : position.xMax) - выбор.xMax - 3), EditorGUIUtility.singleLineHeight);
        EditorGUI.showMixedValue = вид.hasMultipleDifferentValues;
        EditorGUI.PropertyField(выбор, вид, GUIContent.none);
        EditorGUI.showMixedValue = false;
        if (!вид.hasMultipleDifferentValues)
            EditorGUI.PropertyField(значение, property.FindPropertyRelative(
                вид.enumValueIndex == (int)ВидАнимации.Гиф ? "кадры" : "клип"), GUIContent.none);
        else
            EditorGUI.LabelField(значение, "Разные типы анимации");
        EditorGUI.EndProperty();
    }
}

[CanEditMultipleObjects]
[CustomEditor(typeof(АниматорИгрока))]
internal class АниматорИгрокаEditor : RunityEditor<АниматорИгрока>
{
    bool дополнительные;
    string результатПодбора;

    bool Назначено(string имя)
    {
        SerializedProperty поле = serializedObject.FindProperty(имя);
        if (поле == null) return false;
        SerializedProperty вид = поле.FindPropertyRelative("вид");
        if (вид == null) return false;
        if (вид.hasMultipleDifferentValues) return true;
        SerializedProperty источник = поле.FindPropertyRelative(
            вид.enumValueIndex == (int)ВидАнимации.Гиф ? "кадры" : "клип");
        return источник != null && (источник.hasMultipleDifferentValues || источник.objectReferenceValue != null);
    }

    protected override void Отрисовать()
    {

        bool вСтроку = ШиринаИнспектора >= 340;
        if (вСтроку) EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(new GUIContent("Подобрать анимации из папки...", "Подбирает клипы по названиям для пустых состояний. Проверьте результат перед использованием.")))
        {
            string папка = EditorUtility.OpenFolderPanel("Папка с анимациями", Application.dataPath, "");
            if (!string.IsNullOrEmpty(папка))
            {
                string относительная = папка.Replace('\\', '/');
                string корень = Application.dataPath.Replace('\\', '/');
                if (относительная != корень && !относительная.StartsWith(корень + "/", System.StringComparison.OrdinalIgnoreCase)) EditorUtility.DisplayDialog("Аниматор игрока", "Выберите папку внутри проекта (Assets)", "Понятно");
                else
                {
                    int сколько = 0;
                    foreach (UnityEngine.Object цель in targets)
                        сколько += МанекенRunity.НайтиАнимации((АниматорИгрока)цель, "Assets" + относительная.Substring(корень.Length), false);
                    результатПодбора = сколько == 0
                        ? "Пустые состояния не заполнены. Проверьте названия клипов и тип их импорта."
                        : $"Заполнено состояний: {сколько}. Проверьте выбранные клипы.";
                }
            }
        }
        Animator основа = компонент.GetComponentInChildren<Animator>();
        using (new EditorGUI.DisabledScope(основа == null || основа.avatar == null || !основа.avatar.isHuman))
            if (GUILayout.Button(new GUIContent("Анимации манекена", "Заполняет пустые состояния клипами манекена Runity.")))
            {
                int сколько = 0;
                foreach (UnityEngine.Object цель in targets) сколько += МанекенRunity.АнимацииМанекена((АниматорИгрока)цель);
                результатПодбора = $"Заполнено состояний: {сколько}.";
            }
        if (вСтроку) EditorGUILayout.EndHorizontal();
        if (!string.IsNullOrEmpty(результатПодбора)) Текст(результатПодбора, MessageType.Info);

        Пробел();

        serializedObject.Update();
        ОтобразитьСвойство("Стоит", "_стоит");
        ОтобразитьСвойство("Идёт", "_идёт");
        ОтобразитьСвойство("Прыгает", "_прыгает");
        ОтобразитьСвойство("Падает", "_падает");
        if (!Назначено("_стоит"))
            Текст("Назначьте анимацию стояния. Она используется, когда для ходьбы или прыжка нет клипа.", MessageType.Warning);

        (string поле, string название)[] варианты = {
            ("_идётВлево", "Идёт влево"), ("_идётВверх", "Идёт вверх"), ("_идётВниз", "Идёт вниз"),
            ("_бежит", "Бежит"), ("_приземляется", "Приземляется"), ("_получаетУрон", "Получает урон"),
            ("_атакует", "Атакует"), ("_умирает", "Умирает")
        };
        Отметить("идётВлево", "идётВверх", "идётВниз", "бежит", "приземляется", "получаетУрон", "атакует", "умирает");
        if (System.Array.Exists(варианты, в => Назначено(в.поле)))
        {
            Пробел();
            EditorGUILayout.LabelField("Дополнительные состояния", EditorStyles.boldLabel);
            foreach (var в in варианты)
                if (Назначено(в.поле)) ОтобразитьСвойство(в.название, в.поле);
        }
        дополнительные = EditorGUILayout.Foldout(дополнительные, "Настроить другие состояния", true);
        if (дополнительные)
        {
            Текст("Назначьте клипы для отдельных действий. Направления вверх и вниз используются при виде сверху, когда у тела 2D выключена гравитация.", MessageType.Info);
            foreach (var в in варианты)
                if (!Назначено(в.поле)) ОтобразитьСвойство(в.название, в.поле);
        }
        serializedObject.ApplyModifiedProperties();

        Пробел();

        if (ЕстьВыбранный(x => x.GetComponent<SpriteRenderer>() != null))
            ПолеДля(x => x.GetComponent<SpriteRenderer>() != null, "Отзеркаливать спрайт", x => x.отзеркаливать,
                ФлажокПоле);
        Отметить(nameof(АниматорИгрока.отзеркаливать));

        Поле("Плавность перехода", x => x.плавностьПерехода,
            (title, value) => EditorGUILayout.Slider(title, value, 0, 1));

        Поле("Порог скорости", x => x.порогСкорости,
            (title, value) => EditorGUILayout.FloatField(title, value));

        if (Application.isPlaying)
        {
            Пробел();
            Текст($"Сейчас: {компонент.состояние}");
        }

        Пробел();

        НачатьСобытия();
        ОтобразитьСобытие("При смене состояния", "_приСменеСостояния");
        ЗакончитьСобытия();
    }

    public override bool RequiresConstantRepaint() => Application.isPlaying;
}
#endif
