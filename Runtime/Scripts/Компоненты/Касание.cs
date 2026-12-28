using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Срабатывает, когда кто-то заходит в объект или выходит из него. Подходит для порталов, ловушек, нажимных плит и зон, где что-то происходит
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Игровые механики/Касание", 1301)]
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
        _приВходе.ВызватьИз(this, "приВходе", объект);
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
        if (сработали.Remove(объект)) _приВыходе.ВызватьИз(this, "приВыходе", объект);
    }

    void Update()
    {
        if (ждётГотовности && Time.time >= готовоВ)
        {
            ждётГотовности = false;
            if (_прятатьНаПаузе) Видно(true);
            _приГотовности.ВызватьИз(this, "приГотовности");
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
                if (сработали.Remove(объект)) _приВыходе.ВызватьИз(this, "приВыходе", объект);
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

        ДиагностикаТриггераИнспектора.Отрисовать(components);

        // Триггеры Unity замечают только тех, у кого есть физическое тело (или Персонаж) - у входящего или у самой зоны
        if (ЕстьВыбранный(x => x.GetComponentInParent<Rigidbody>() == null && x.GetComponentInParent<Rigidbody2D>() == null))
            Текст("Для касания физическое тело нужно у зоны или у входящего объекта. Если тело уже есть у входящего, добавлять его зоне не нужно", MessageType.Info);

        Пробел();

        ОтобразитьТеги("Теги", "_теги");
        Поле("Только один раз", x => x.толькоОдинРаз, (title, value) => EditorGUILayout.Toggle(title, value));
        if (ЕстьВыбранный(x => !x.толькоОдинРаз))
        {
            ПолеДля(x => !x.толькоОдинРаз, "Пауза после срабатывания (с)", x => x.пауза, (title, value) => EditorGUILayout.FloatField(title, value));
            if (ЕстьВыбранный(x => !x.толькоОдинРаз && (float)x.пауза > 0))
                ПолеДля(x => !x.толькоОдинРаз && (float)x.пауза > 0, "Прятать на время паузы", x => x.прятатьНаПаузе, (title, value) => EditorGUILayout.Toggle(title, value));
        }

        Пробел();

        НачатьСобытия();
        ОтобразитьСобытие("При входе", "_приВходе");
        ОтобразитьСобытие("При выходе", "_приВыходе");
        Отметить("приГотовности");
        ОтобразитьСвойствоДля(x => !x.толькоОдинРаз && (float)x.пауза > 0, "Когда снова готово", "_приГотовности", true);
        ЗакончитьСобытия();

        if (Application.isPlaying)
        {
            Пробел();
            Текст(компонент.внутри ? $"Внутри: {компонент.сколькоВнутри}" : "Внутри никого нет");
        }
    }
}
#endif

#if UNITY_EDITOR
// Коллайдер может обслуживать другие механизмы. Изменяем только явно выбранный.
internal static class ДиагностикаТриггераИнспектора
{
    static string ПодписьКоллайдера(Component c, int index)
    {
        var serialized = new SerializedObject(c);
        var center = serialized.FindProperty("m_Center") ?? serialized.FindProperty("m_Offset");
        string location = "";
        if (center != null && center.propertyType == SerializedPropertyType.Vector3)
            location = " · центр " + center.vector3Value.ToString("F2");
        else if (center != null && center.propertyType == SerializedPropertyType.Vector2)
            location = " · центр " + center.vector2Value.ToString("F2");
        return c.GetType().Name + (c is Collider2D ? " · 2D · " : " · 3D · ") + (index + 1) + location;
    }
    internal static void ВключитьТриггер(Component c)
    {
        if (c == null) return;
        Undo.RecordObject(c, "Включить триггер");
        if (c is Collider c3) c3.isTrigger = true;
        else if (c is Collider2D c2) c2.isTrigger = true;
        PrefabUtility.RecordPrefabInstancePropertyModifications(c);
    }

    internal static void Отрисовать<T>(T[] объекты) where T : Component
    {
        foreach (T объект in объекты)
        {
            if (объект == null) continue;
            bool готово = System.Array.Exists(объект.GetComponents<Collider>(), c => c.enabled && c.isTrigger) ||
                          System.Array.Exists(объект.GetComponents<Collider2D>(), c => c.enabled && c.isTrigger);
            if (готово) continue;
            var кандидаты = new List<Component>();
            foreach (var c in объект.GetComponents<Collider>()) if (c.enabled && !c.isTrigger) кандидаты.Add(c);
            foreach (var c in объект.GetComponents<Collider2D>()) if (c.enabled && !c.isTrigger) кандидаты.Add(c);
            string имя = объекты.Length > 1 ? объект.name + ": " : "";
            EditorGUILayout.HelpBox(имя + (кандидаты.Count == 0
                ? "Нет включённого коллайдера-триггера. Добавьте подходящую форму."
                : "Включённый коллайдер не является триггером. Выберите форму, предназначенную для зоны."),
                MessageType.Warning);
            if (кандидаты.Count == 0) continue;
            if (GUILayout.Button(имя + "Выбрать коллайдер…"))
            {
                var меню = new GenericMenu();
                for (int i = 0; i < кандидаты.Count; i++)
                {
                    Component c = кандидаты[i];
                    меню.AddItem(new GUIContent(ПодписьКоллайдера(c, i)), false,
                        () => ВключитьТриггер(c));
                }
                меню.ShowAsContext();
            }
        }
    }
}
#endif
