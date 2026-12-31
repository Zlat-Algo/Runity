using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Сообщает о первом касании и прекращении последнего контакта с объектом. Подходит для нажимных плит, порталов и датчиков входа в зону.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Игровые механики/Касание", 1301)]
public class Касание : RunityComponent, ISerializationCallbackReceiver
{
    // Ноль сохраняет прежний режим для данных без нового поля.
    public enum РежимКонтакта
    {
        [InspectorName("Пересечение зоны")] ПересечениеЗоны = 0,
        [InspectorName("Любой контакт")] ЛюбойКонтакт = 1,
        [InspectorName("Физическое столкновение")] ФизическоеСтолкновение = 2
    }

    [SerializeField] РежимКонтакта _режимКонтакта = РежимКонтакта.ЛюбойКонтакт;
    [SerializeField, HideInInspector] int _версияРежима;
    public void OnBeforeSerialize() { }
    public void OnAfterDeserialize()
    {
        if (_версияРежима != 0) return;
        _режимКонтакта = РежимКонтакта.ПересечениеЗоны;
        _версияРежима = 1;
    }
    /// <summary>Какие контакты запускают события: столкновения, пересечения зоны или оба вида.</summary>
    public РежимКонтакта режимКонтакта
    {
        get => _режимКонтакта;
        set
        {
            if (_режимКонтакта == value) return;
            _режимКонтакта = value;
            ОбновитьРежим();
        }
    }

    void Reset()
    {
        _режимКонтакта = РежимКонтакта.ЛюбойКонтакт;
        _версияРежима = 1;
    }

    РежимКонтакта текущийРежим;
    bool обновляетсяРежим;
    int глубинаСобытий;
    protected override void OnEnable()
    {
        _версияРежима = 1;
        текущийРежим = _режимКонтакта;
    }
    protected override void OnDisable()
    {
        ОчиститьКонтакты();
        if (спрятанные.Count > 0) Видно(true);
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
    readonly Dictionary<(Component форма, bool зона, Component местная), (GameObject объект, int число, int учтено)> контакты =
        new Dictionary<(Component форма, bool зона, Component местная), (GameObject объект, int число, int учтено)>();
    readonly List<(Component форма, bool зона, Component местная)> проверить =
        new List<(Component форма, bool зона, Component местная)>();
    readonly List<Collider> местные3D = new List<Collider>();
    readonly List<Collider2D> местные2D = new List<Collider2D>();

    /// <summary>
    /// Все, кто сейчас внутри
    /// </summary>
    public IReadOnlyList<GameObject> объектыВнутри => внутриОбъекты;

    bool Вход(GameObject объект)
    {
        if (!enabled || !теги.Подходит(объект)) return false;
        if (внутриОбъекты.Contains(объект))
        {
            коллайдеровВнутри[объект] = (коллайдеровВнутри.TryGetValue(объект, out int было) ? было : 1) + 1;
            return true;
        }
        if (толькоОдинРаз && входов > 0) return false;
        коллайдеровВнутри[объект] = 1;

        внутриОбъекты.Add(объект);
        последний = объект;
        // Во время паузы касание замечает вошедшего, но не срабатывает: сработает, когда отдохнёт, если он ещё внутри
        if (ждётГотовности) return true;
        Сработать(объект);
        return true;
    }

    // Для кого сработал «При входе»: «При выходе» срабатывает только для них, чтобы события шли парами
    readonly HashSet<GameObject> сработали = new HashSet<GameObject>();

    void Сработать(GameObject объект)
    {
        последний = объект;
        входов = (int)входов + 1;
        сработали.Add(объект);
        глубинаСобытий++;
        try { _приВходе.ВызватьИз(this, "приВходе", объект); }
        finally { глубинаСобытий--; }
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

    void ОчиститьКонтакты()
    {
        контакты.Clear();
        коллайдеровВнутри.Clear();
        foreach (GameObject объект in new List<GameObject>(внутриОбъекты))
        {
            внутриОбъекты.Remove(объект);
            if (сработали.Remove(объект)) _приВыходе.ВызватьИз(this, "приВыходе", объект);
        }
    }

    void Update()
    {
        if (текущийРежим != _режимКонтакта) ОбновитьРежим();
        if (ждётГотовности && Time.time >= готовоВ)
        {
            ждётГотовности = false;
            if (_прятатьНаПаузе) Видно(true);
            _приГотовности.ВызватьИз(this, "приГотовности");
            // Кто вошёл во время паузы и так и стоит внутри - для него касание срабатывает сейчас
            GameObject ждущий = внутриОбъекты.Find(о => о != null && !сработали.Contains(о));
            if (ждущий != null && !(толькоОдинРаз && входов > 0)) Сработать(ждущий);
        }

        // Unity не гарантирует Exit при отключении или уничтожении коллайдера.
        if (контакты.Count == 0) return;
        GetComponentsInChildren(true, местные3D);
        GetComponentsInChildren(true, местные2D);
        проверить.Clear();
        foreach (var пара in контакты)
        {
            Component форма = пара.Key.форма;
            bool активна = форма is Collider c3 ? c3 != null && c3.enabled && c3.gameObject.activeInHierarchy
                : форма is Collider2D c2 && c2 != null && c2.enabled && c2.gameObject.activeInHierarchy;
            if (!активна || !ЕстьМестнаяФорма(форма, пара.Key.зона, пара.Key.местная)) проверить.Add(пара.Key);
        }
        foreach (var ключ in проверить)
        {
            if (!контакты.TryGetValue(ключ, out var контакт)) continue;
            контакты.Remove(ключ);
            for (int i = 0; i < контакт.учтено; i++) Выход(контакт.объект);
        }
    }

    // Unity не передаёт местную форму в trigger callback. Сохраняем число
    // callbacks до выхода последней формы, чтобы запоздавший Exit не списал
    // ещё активный контакт повторно.
    bool ЕстьМестнаяФорма(Component другая, bool зона, Component известная)
    {
        if (!ReferenceEquals(известная, null))
        {
            if (известная == null) return false;
            if (известная is Collider a3 && другая is Collider b3 && b3 != null)
                return a3.enabled && a3.gameObject.activeInHierarchy && (a3.isTrigger || b3.isTrigger) == зона;
            if (известная is Collider2D a2 && другая is Collider2D b2 && b2 != null)
                return a2.enabled && a2.gameObject.activeInHierarchy && (a2.isTrigger || b2.isTrigger) == зона;
            return false;
        }
        if (другая is Collider c3 && c3 != null)
        {
            if (c3.attachedRigidbody != null && !c3.attachedRigidbody.detectCollisions) return false;
            foreach (Collider форма in местные3D)
            {
                if (форма == null || !форма.enabled || !форма.gameObject.activeInHierarchy || форма == c3) continue;
                if (форма.gameObject != gameObject &&
                    (форма.attachedRigidbody == null || форма.attachedRigidbody.gameObject != gameObject)) continue;
                if (форма.attachedRigidbody != null && !форма.attachedRigidbody.detectCollisions) continue;
                if (форма.attachedRigidbody != null && форма.attachedRigidbody == c3.attachedRigidbody) continue;
                if ((форма.isTrigger || c3.isTrigger) != зона || !форма.bounds.Intersects(c3.bounds)) continue;
                if (Physics.GetIgnoreCollision(форма, c3)) continue;
                if (ПоддерживаетПроникновение(форма) || ПоддерживаетПроникновение(c3))
                {
                    if (Physics.ComputePenetration(форма, форма.transform.position, форма.transform.rotation,
                        c3, c3.transform.position, c3.transform.rotation, out _, out _)) return true;
                }
                else return true; // Для неподдерживаемых форм остаётся проверка границ.
            }
        }
        else if (другая is Collider2D c2 && c2 != null)
        {
            if (c2.attachedRigidbody != null && !c2.attachedRigidbody.simulated) return false;
            foreach (Collider2D форма in местные2D)
            {
                if (форма == null || !форма.enabled || !форма.gameObject.activeInHierarchy || форма == c2) continue;
                if (форма.gameObject != gameObject &&
                    (форма.attachedRigidbody == null || форма.attachedRigidbody.gameObject != gameObject)) continue;
                if (форма.attachedRigidbody != null && !форма.attachedRigidbody.simulated) continue;
                if (форма.attachedRigidbody != null && форма.attachedRigidbody == c2.attachedRigidbody) continue;
                if ((форма.isTrigger || c2.isTrigger) != зона) continue;
                ColliderDistance2D расстояние = форма.Distance(c2);
                if (расстояние.isValid && расстояние.isOverlapped) return true;
            }
        }
        return false;
    }

    static bool ПоддерживаетПроникновение(Collider форма) =>
        форма is BoxCollider || форма is SphereCollider || форма is CapsuleCollider ||
        форма is MeshCollider сетка && сетка.convex;

    bool ПодходитРежим(bool зона) =>
        текущийРежим == РежимКонтакта.ЛюбойКонтакт ||
        текущийРежим == РежимКонтакта.ПересечениеЗоны && зона ||
        текущийРежим == РежимКонтакта.ФизическоеСтолкновение && !зона;

    void ОбновитьРежим()
    {
        if (обновляетсяРежим || глубинаСобытий != 0) return;
        обновляетсяРежим = true;
        try { ПрименитьРежим(); }
        finally { обновляетсяРежим = false; }
    }

    void ПрименитьРежим()
    {
        текущийРежим = _режимКонтакта;
        var количество = new Dictionary<GameObject, int>();
        var ключи = new List<(Component форма, bool зона, Component местная)>(контакты.Keys);
        foreach (var ключ in ключи)
        {
            var контакт = контакты[ключ];
            контакты[ключ] = (контакт.объект, контакт.число, 0);
            if (ключ.форма == null || контакт.объект == null || !ПодходитРежим(ключ.зона)) continue;
            количество.TryGetValue(контакт.объект, out int было);
            количество[контакт.объект] = было + контакт.число;
        }

        foreach (GameObject объект in new List<GameObject>(внутриОбъекты))
        {
            if (количество.TryGetValue(объект, out int осталось))
                коллайдеровВнутри[объект] = осталось;
            else
            {
                коллайдеровВнутри[объект] = 1;
                Выход(объект);
            }
        }

        foreach (var пара in количество)
        {
            if (внутриОбъекты.Contains(пара.Key)) continue;
            if (Вход(пара.Key) && внутриОбъекты.Contains(пара.Key))
                коллайдеровВнутри[пара.Key] = пара.Value;
        }
        foreach (var ключ in ключи)
        {
            if (!контакты.TryGetValue(ключ, out var контакт)) continue;
            if (ПодходитРежим(ключ.зона) && внутриОбъекты.Contains(контакт.объект))
                контакты[ключ] = (контакт.объект, контакт.число, контакт.число);
        }
    }

    void НачалоКонтакта(Component форма, bool зона, Component местная = null)
    {
        if (!isActiveAndEnabled || форма == null) return;
        GameObject объект = Владелец(форма);
        var ключ = (форма, зона, местная);
        контакты.TryGetValue(ключ, out var было);
        контакты[ключ] = (объект, было.число + 1, было.учтено);
        if (ПодходитРежим(зона) && Вход(объект) && контакты.TryGetValue(ключ, out var сейчас))
            контакты[ключ] = (объект, сейчас.число, сейчас.учтено + 1);
    }

    void КонецКонтакта(Component форма, bool зона, Component местная = null)
    {
        var ключ = (форма, зона, местная);
        if (форма == null || !контакты.TryGetValue(ключ, out var контакт)) return;
        if (контакт.число > 1) контакты[ключ] = (контакт.объект, контакт.число - 1, Mathf.Max(0, контакт.учтено - 1));
        else контакты.Remove(ключ);
        if (контакт.учтено > 0) Выход(контакт.объект);
    }

    void OnTriggerEnter(Collider другой) => НачалоКонтакта(другой, true);
    void OnTriggerExit(Collider другой) => КонецКонтакта(другой, true);
    void OnTriggerEnter2D(Collider2D другой) => НачалоКонтакта(другой, true);
    void OnTriggerExit2D(Collider2D другой) => КонецКонтакта(другой, true);
    void OnCollisionEnter(Collision столкновение) => НачалоКонтакта(столкновение.collider, false, столкновение.thisCollider);
    void OnCollisionExit(Collision столкновение) => КонецКонтакта(столкновение.collider, false, столкновение.thisCollider);
    void OnCollisionEnter2D(Collision2D столкновение) => НачалоКонтакта(столкновение.collider, false, столкновение.otherCollider);
    void OnCollisionExit2D(Collision2D столкновение) => КонецКонтакта(столкновение.collider, false, столкновение.otherCollider);

    // Коллайдеры одного физического тела считаются одним объектом.
    static GameObject Владелец(Component форма)
    {
        if (форма is Collider c3 && c3.attachedRigidbody != null) return c3.attachedRigidbody.gameObject;
        if (форма is Collider2D c2 && c2.attachedRigidbody != null) return c2.attachedRigidbody.gameObject;
        return форма != null ? форма.gameObject : null;
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Касание))]
internal class КасаниеEditor : RunityEditor<Касание>
{
    protected override void Отрисовать()
    {

        ОтобразитьСвойство("Что считать касанием", "_режимКонтакта");

        if (ЕстьВыбранный(x => x.GetComponentInParent<Rigidbody>() == null && x.GetComponentInParent<Rigidbody2D>() == null))
            Текст("Для физических событий Unity требуется тело у одного из взаимодействующих объектов. Тип контакта определяется настройками их коллайдеров.", MessageType.Info);

        Пробел();

        ОтобразитьТеги("Теги", "_теги");
        Поле("Только один раз", x => x.толькоОдинРаз, ФлажокПоле);
        if (ЕстьВыбранный(x => !x.толькоОдинРаз))
        {
            ПолеДля(x => !x.толькоОдинРаз, "Пауза после срабатывания (с)", x => x.пауза, (title, value) => EditorGUILayout.FloatField(title, value));
            if (ЕстьВыбранный(x => !x.толькоОдинРаз && (float)x.пауза > 0))
                ПолеДля(x => !x.толькоОдинРаз && (float)x.пауза > 0, "Прятать на время паузы", x => x.прятатьНаПаузе, ФлажокПоле);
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
