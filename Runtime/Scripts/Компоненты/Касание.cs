using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Срабатывает, когда кто-то заходит в объект или выходит из него. Подходит для порталов, ловушек, нажимных плит и зон, где что-то происходит
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/ Механики/Касание")]
public class Касание : RunityComponent
{
    protected override void OnEnable() { }
    protected override void OnDisable()
    {
        // Выключенное касание больше никого не держит внутри
        foreach (GameObject объект in new List<GameObject>(внутриОбъекты)) Выход(объект);
    }

    [SerializeField] Теги _теги = new Теги();
    /// <summary>
    /// Чьё касание считается. Если теги не выбраны, то любого объекта
    /// </summary>
    public Теги теги { get => _теги; set => _теги = value ?? new Теги(); }

    [SerializeField] Флажок _толькоОдинРаз = нет;
    /// <summary>
    /// Если "да", то касание срабатывает только при первом входе
    /// </summary>
    public Флажок толькоОдинРаз { get => _толькоОдинРаз; set => _толькоОдинРаз = value; }

    [SerializeField] Дробное _пауза = 0;
    /// <summary>
    /// Сколько секунд после срабатывания «При входе» касание отдыхает (как аптечка, которая восстанавливается). 0 - без паузы
    /// </summary>
    public Дробное пауза { get => _пауза; set => _пауза = Mathf.Max(0, value); }

    [SerializeField] Флажок _прятатьНаПаузе = нет;
    /// <summary>
    /// Если "да", на время паузы объект становится невидимым (как подобранная аптечка), а потом появляется снова
    /// </summary>
    public Флажок прятатьНаПаузе { get => _прятатьНаПаузе; set => _прятатьНаПаузе = value; }

    [SerializeField] События _приГотовности;
    /// <summary>
    /// Срабатывает, когда пауза закончилась и касание снова готово
    /// </summary>
    public События приГотовности => _приГотовности;

    /// <summary>
    /// Даёт "да", пока идёт пауза после срабатывания
    /// </summary>
    public Флажок отдыхает => ждётГотовности;

    float готовоВ;
    bool ждётГотовности;

    void НачатьПаузу()
    {
        if ((float)_пауза <= 0) return;
        готовоВ = Time.time + (float)_пауза;
        ждётГотовности = true;
        if (_прятатьНаПаузе) Видно(false);
    }

    readonly List<Renderer> спрятанные = new List<Renderer>();

    // Прячутся только видимые части, и потом показываются только они: специально выключенное остаётся выключенным
    void Видно(bool видно)
    {
        if (!видно)
        {
            foreach (Renderer отрисовщик in GetComponentsInChildren<Renderer>())
                if (отрисовщик.enabled) { отрисовщик.enabled = false; спрятанные.Add(отрисовщик); }
        }
        else
        {
            foreach (Renderer отрисовщик in спрятанные) if (отрисовщик != null) отрисовщик.enabled = true;
            спрятанные.Clear();
        }
    }

    [SerializeField, КтоКоснулся("Тот, кто вошёл")] События _приВходе;
    /// <summary>
    /// Срабатывает, когда подходящий объект зашёл внутрь
    /// </summary>
    public События приВходе => _приВходе;

    [SerializeField, КтоКоснулся("Тот, кто вышел")] События _приВыходе;
    /// <summary>
    /// Срабатывает, когда подходящий объект вышел наружу
    /// </summary>
    public События приВыходе => _приВыходе;

    /// <summary>
    /// Даёт "да", пока внутри есть хотя бы один подходящий объект
    /// </summary>
    public Флажок внутри => внутриОбъекты.Count > 0;

    /// <summary>
    /// Сколько подходящих объектов сейчас внутри
    /// </summary>
    public Число сколькоВнутри => внутриОбъекты.Count;

    /// <summary>
    /// Кто последним зашёл внутрь
    /// </summary>
    public GameObject последний { get; private set; }

    /// <summary>
    /// Сколько раз срабатывал вход
    /// </summary>
    public Число входов { get; private set; }

    readonly List<GameObject> внутриОбъекты = new List<GameObject>();
    // У одного объекта может быть несколько коллайдеров: он вышел, только когда вышли все
    readonly Dictionary<GameObject, int> коллайдеровВнутри = new Dictionary<GameObject, int>();

    /// <summary>
    /// Все, кто сейчас внутри
    /// </summary>
    public IReadOnlyList<GameObject> объектыВнутри => внутриОбъекты;

    void Reset()
    {
        // Касание работает только с триггером: через обычный коллайдер нельзя пройти
        if (TryGetComponent(out Collider коллайдер)) коллайдер.isTrigger = true;
        if (TryGetComponent(out Collider2D коллайдер2D)) коллайдер2D.isTrigger = true;
    }

    void Вход(GameObject объект)
    {
        if (!enabled || !теги.Подходит(объект)) return;
        if (внутриОбъекты.Contains(объект))
        {
            коллайдеровВнутри[объект] = (коллайдеровВнутри.TryGetValue(объект, out int было) ? было : 1) + 1;
            return;
        }
        if (толькоОдинРаз && входов > 0) return;
        коллайдеровВнутри[объект] = 1;

        внутриОбъекты.Add(объект);
        последний = объект;
        // Во время паузы касание замечает вошедшего, но не срабатывает: сработает, когда отдохнёт, если он ещё внутри
        if (ждётГотовности) return;
        Сработать(объект);
    }

    // Для кого сработал «При входе»: «При выходе» срабатывает только для них, чтобы события шли парами
    readonly HashSet<GameObject> сработали = new HashSet<GameObject>();

    void Сработать(GameObject объект)
    {
        последний = объект;
        входов = (int)входов + 1;
        сработали.Add(объект);
        _приВходе.Вызвать(объект);
        НачатьПаузу();
    }

    void Выход(GameObject объект)
    {
        if (!внутриОбъекты.Contains(объект)) return;
        if (коллайдеровВнутри.TryGetValue(объект, out int осталось) && осталось > 1)
        {
            коллайдеровВнутри[объект] = осталось - 1;
            return;
        }
        коллайдеровВнутри.Remove(объект);
        внутриОбъекты.Remove(объект);
        if (сработали.Remove(объект)) _приВыходе.Вызвать(объект);
    }

    void Update()
    {
        if (ждётГотовности && Time.time >= готовоВ)
        {
            ждётГотовности = false;
            if (_прятатьНаПаузе) Видно(true);
            _приГотовности.Вызвать();
            // Кто вошёл во время паузы и так и стоит внутри - для него касание срабатывает сейчас
            GameObject ждущий = внутриОбъекты.Find(о => о != null && !сработали.Contains(о));
            if (ждущий != null && !(толькоОдинРаз && входов > 0)) Сработать(ждущий);
        }

        // Удалённые и выключенные объекты не сообщают о выходе, поэтому проверяем их сами
        for (int i = внутриОбъекты.Count - 1; i >= 0; i--)
        {
            GameObject объект = внутриОбъекты[i];
            if (объект == null || !объект.activeInHierarchy)
            {
                внутриОбъекты.RemoveAt(i);
                коллайдеровВнутри.Remove(объект);
                if (сработали.Remove(объект)) _приВыходе.Вызвать(объект);
            }
        }
    }

    void OnTriggerEnter(Collider другой) => Вход(Владелец(другой.transform, другой.attachedRigidbody));
    void OnTriggerExit(Collider другой) => Выход(Владелец(другой.transform, другой.attachedRigidbody));
    void OnTriggerEnter2D(Collider2D другой) => Вход(другой.attachedRigidbody != null ? другой.attachedRigidbody.gameObject : другой.gameObject);
    void OnTriggerExit2D(Collider2D другой) => Выход(другой.attachedRigidbody != null ? другой.attachedRigidbody.gameObject : другой.gameObject);

    // Если у объекта несколько коллайдеров на детях, считаем его одним целым
    static GameObject Владелец(Transform коллайдер, Rigidbody тело) => тело != null ? тело.gameObject : коллайдер.gameObject;
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Касание))]
internal class КасаниеEditor : RunityEditor<Касание>
{
    protected override void Отрисовать()
    {
        Текст("Этот объект замечает, когда в него заходят и когда из него выходят");

        Collider коллайдер = компонент.GetComponent<Collider>();
        Collider2D коллайдер2D = компонент.GetComponent<Collider2D>();
        if (коллайдер == null && коллайдер2D == null)
        {
            Текст("Добавьте объекту коллайдер, например Коллайдер куб", MessageType.Error);
        }
        else if ((коллайдер != null && !коллайдер.isTrigger) || (коллайдер2D != null && !коллайдер2D.isTrigger))
        {
            Текст("Коллайдер не пропускает внутрь. Включите у него «Триггер» - или нажмите кнопку", MessageType.Warning);
            if (GUILayout.Button("Сделать триггером"))
            {
                if (коллайдер != null) { Undo.RecordObject(коллайдер, "Триггер"); коллайдер.isTrigger = true; }
                if (коллайдер2D != null) { Undo.RecordObject(коллайдер2D, "Триггер"); коллайдер2D.isTrigger = true; }
            }
        }

        // Триггеры Unity замечают только тех, у кого есть физическое тело (или Персонаж) - у входящего или у самой зоны
        if (компонент.GetComponentInParent<Rigidbody>() == null && компонент.GetComponentInParent<Rigidbody2D>() == null)
            Текст("Касание заметит только тех, у кого есть физическое тело: Физическое тело, Персонаж или Передвижение. Объект без них пройдёт незамеченным", MessageType.Info);

        Пробел();

        ОтобразитьТеги("Теги", "_теги");
        Поле("Только один раз", x => x.толькоОдинРаз, (title, value) => EditorGUILayout.Toggle(title, value));
        if (!компонент.толькоОдинРаз)
        {
            Поле("Пауза после срабатывания (сек)", x => x.пауза, (title, value) => EditorGUILayout.FloatField(title, value));
            if (компонент.пауза > 0)
                Поле("Прятать на время паузы", x => x.прятатьНаПаузе, (title, value) => EditorGUILayout.Toggle(title, value));
        }

        Пробел();

        НачатьСобытия();
        ОтобразитьСобытие("При входе", "_приВходе");
        ОтобразитьСобытие("При выходе", "_приВыходе");
        if (компонент.пауза > 0) ОтобразитьСобытие("Когда снова готово", "_приГотовности");
        ЗакончитьСобытия();

        if (Application.isPlaying)
        {
            Пробел();
            Текст(компонент.внутри ? $"Внутри: {компонент.сколькоВнутри}" : "Внутри никого нет");
        }
    }
}
#endif
