#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.Scripting;
using UnityEngine.UI;

/// <summary>
/// Считает что угодно: очки, монеты, жизни, патроны, убитых врагов. Пишет число в текст, умеет пределы, цель и сохранение между запусками
/// </summary>
[AddComponentMenu("  Runity/Логика/Счётчик", 1503)]
public class Счётчик : RunityComponent, IОбновлениеДанных
{
    protected override void OnEnable() { }
    protected override void OnDisable() { }

    [SerializeField, HideInInspector] string _идентификатор;
    internal string идентификатор => _идентификатор;

#if UNITY_EDITOR
    void ПроверитьНомер()
    {
        if (Application.isPlaying) return;
        bool занят = string.IsNullOrEmpty(_идентификатор);
        if (!занят)
            foreach (Счётчик другой in GetComponents<Счётчик>())
            {
                if (другой == this) break;
                if (другой._идентификатор == _идентификатор) { занят = true; break; }
            }
        if (!занят) return;
        _идентификатор = System.Guid.NewGuid().ToString("N");
        EditorUtility.SetDirty(this);
        if (gameObject.scene.IsValid() && !EditorUtility.IsPersistent(this))
        {
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
            if (PrefabUtility.IsPartOfPrefabInstance(this)) PrefabUtility.RecordPrefabInstancePropertyModifications(this);
        }
    }
#endif

    [SerializeField] int _значение;
    /// <summary>
    /// Сколько сейчас насчитано
    /// </summary>
    [Preserve]
    [ТекущееСостояние]
    public Число значение
    {
        get { ПодготовитьЗначение(); return _значение; }
        set => Установить(value);
    }

    [SerializeField] int _начальное;
    /// <summary>
    /// С какого числа начинается счёт и куда он возвращается при сбросе
    /// </summary>
    public Число начальное
    {
        get => _начальное;
        set
        {
            _начальное = value;
            // До запуска игры показывается то число, с которого она начнётся
            if (!Application.isPlaying) { _значение = value; ОбновитьТекст(); }
        }
    }

    [SerializeField] Флажок _ограничить = нет;
    /// <summary>
    /// Если "да", число не выходит за минимум и максимум
    /// </summary>
    public Флажок ограничить { get => _ограничить; set => _ограничить = value; }

    [SerializeField] int _минимум;
    /// <summary>
    /// Меньше этого число не бывает, если включено «Ограничить»
    /// </summary>
    public Число минимум { get => _минимум; set => _минимум = value; }

    [SerializeField] int _максимум = 100;
    /// <summary>
    /// Больше этого число не бывает, если включено «Ограничить»
    /// </summary>
    public Число максимум { get => _максимум; set => _максимум = value; }

    [SerializeField] int _цель;
    /// <summary>
    /// Число, при достижении которого срабатывает «При достижении цели», если включено «Есть цель». Может быть и 0: «врагов осталось 0»
    /// </summary>
    public Число цель { get => _цель; set => _цель = value; }

    // -1 - счётчик из версии до 1.9, где цель 0 означала «цели нет»
    [SerializeField, HideInInspector] int _естьЦель = -1;
    /// <summary>
    /// Если "да", при достижении Цели срабатывает «При достижении цели»
    /// </summary>
    public Флажок естьЦель { get => _естьЦель < 0 ? _цель != 0 : _естьЦель == 1; set => _естьЦель = value ? 1 : 0; }

    bool IОбновлениеДанных.ОбновитьДанные()
    {
        if (_естьЦель >= 0) return false;
        _естьЦель = _цель != 0 ? 1 : 0;
        return true;
    }

    void OnValidate()
    {
        ((IОбновлениеДанных)this).ОбновитьДанные();
#if UNITY_EDITOR
        ПроверитьНомер();
#endif
    }

    [SerializeField] Graphic _текст;
    /// <summary>
    /// Текст, в котором показывается число. Если пусто, берётся текст с этого же объекта
    /// </summary>
    public Graphic текст { get => _текст; set { _текст = value; ОбновитьТекст(); } }

    [SerializeField] Строка _текстДо = "";
    /// <summary>
    /// Что писать перед числом, например «Монеты: »
    /// </summary>
    public Строка текстДо { get => _текстДо; set { _текстДо = value; ОбновитьТекст(); } }

    [SerializeField] Строка _текстПосле = "";
    /// <summary>
    /// Что писать после числа, например « из 10»
    /// </summary>
    public Строка текстПосле { get => _текстПосле; set { _текстПосле = value; ОбновитьТекст(); } }

    [SerializeField] Строка _сохранятьПодИменем = "";
    /// <summary>
    /// Если указать имя, число запоминается между запусками игры. Пусто - не запоминать
    /// </summary>
    public Строка сохранятьПодИменем { get => _сохранятьПодИменем; set => _сохранятьПодИменем = value; }

    [SerializeField] События _приИзменении;
    /// <summary>
    /// Срабатывает при любом изменении числа
    /// </summary>
    public События приИзменении => _приИзменении;

    [SerializeField] События _приДостиженииЦели;
    /// <summary>
    /// Срабатывает, когда число дошло до цели
    /// </summary>
    public События приДостиженииЦели => _приДостиженииЦели;

    [SerializeField] События _приМаксимуме;
    /// <summary>
    /// Срабатывает, когда число упёрлось в максимум
    /// </summary>
    public События приМаксимуме => _приМаксимуме;

    [SerializeField] События _приМинимуме;
    /// <summary>
    /// Срабатывает, когда число упёрлось в минимум, например закончились жизни
    /// </summary>
    public События приМинимуме => _приМинимуме;

    // Состояние экземпляра должно сбрасываться и при отключённой перезагрузке домена.
    static int сеанс;
    [System.NonSerialized] int сеансИнициализации;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void НачатьСеанс() => сеанс++;

    // Другой объект может изменить счётчик ещё в Awake или до его включения.
    // Первый доступ загружает начальное значение, а Start сохраняет уже сделанные изменения.
    void ПодготовитьЗначение()
    {
        if (!Application.isPlaying || сеансИнициализации == сеанс) return;
        сеансИнициализации = сеанс;
        _значение = _начальное;
        if (!string.IsNullOrEmpty(сохранятьПодИменем))
        {
            string ключ = Сохранения.КлючПрогресса("Счётчик." + (string)сохранятьПодИменем);
            if (PlayerPrefs.HasKey(ключ)) _значение = PlayerPrefs.GetInt(ключ, _начальное);
            else if (Сохранения.МожноЧитатьСтарыйПрогресс && PlayerPrefs.HasKey(сохранятьПодИменем))
            {
                _значение = PlayerPrefs.GetInt(сохранятьПодИменем, _начальное);
                PlayerPrefs.SetInt(ключ, _значение);
                Сохранения.ЗаписатьПозже();
            }
        }
    }

    void Start()
    {
        if (текст == null) _текст = ЗаписьТекста.НайтиРядом(this);
        ПодготовитьЗначение();
        ОбновитьТекст();
    }

    /// <summary>
    /// Прибавляет к числу. Чтобы отнять, передайте отрицательное
    /// </summary>
    [Preserve] public void Прибавить(Число сколько) => Установить((int)значение + (int)сколько);

    /// <summary>
    /// Прибавляет единицу
    /// </summary>
    [Preserve] public void Прибавить() => Прибавить(1);

    /// <summary>
    /// Отнимает от числа
    /// </summary>
    [Preserve] public void Убавить(Число сколько) => Установить((int)значение - (int)сколько);

    /// <summary>
    /// Отнимает единицу
    /// </summary>
    [Preserve] public void Убавить() => Убавить(1);

    /// <summary>
    /// Возвращает число к начальному
    /// </summary>
    [Preserve] public void Сбросить() => Установить(_начальное);

    // Для загрузки сохранения: число ставится без событий, чтобы не сработала, например, победа
    internal void УстановитьТихо(int число)
    {
        сеансИнициализации = сеанс;
        _значение = число;
        if (Application.isPlaying && !string.IsNullOrEmpty(сохранятьПодИменем))
        {
            PlayerPrefs.SetInt(Сохранения.КлючПрогресса("Счётчик." + (string)сохранятьПодИменем), число);
            Сохранения.ЗаписатьПозже();
        }
        ОбновитьТекст();
    }

    /// <summary>
    /// Ставит числу новое значение
    /// </summary>
    [Preserve] public void Установить(Число новое)
    {
        ПодготовитьЗначение();
        int число = новое;
        if (ограничить) число = Mathf.Clamp(число, _минимум, Mathf.Max(_минимум, _максимум));
        if (число == _значение) return;

        int было = _значение;
        _значение = число;
        ОбновитьТекст();
        if (!string.IsNullOrEmpty(сохранятьПодИменем) && Application.isPlaying)
        {
            PlayerPrefs.SetInt(Сохранения.КлючПрогресса("Счётчик." + (string)сохранятьПодИменем), число);
            Сохранения.ЗаписатьПозже();
        }
        // До запуска кнопки +1 и -1 меняют число, с которого начнётся игра
        if (!Application.isPlaying) { _начальное = число; return; }

        _приИзменении.ВызватьИз(this, "приИзменении");
        if (естьЦель && ((было < _цель && число >= _цель) || (было > _цель && число <= _цель))) _приДостиженииЦели.ВызватьИз(this, "приДостиженииЦели");
        if (ограничить && число == _максимум) _приМаксимуме.ВызватьИз(this, "приМаксимуме");
        if (ограничить && число == _минимум) _приМинимуме.ВызватьИз(this, "приМинимуме");
    }

    void ОбновитьТекст()
    {
        if (текст != null) ЗаписьТекста.Записать(текст, (string)текстДо + _значение + (string)текстПосле);
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Счётчик))]
internal class СчётчикEditor : RunityEditor<Счётчик>
{
    public override bool RequiresConstantRepaint() => Application.isPlaying;

    protected override void Отрисовать()
    {

        // До запуска значение всегда равно начальному, поэтому отдельное поле только путало бы
        if (Application.isPlaying) Поле("Значение", x => x.значение, (title, value) => EditorGUILayout.IntField(title, value));
        Поле("Начальное", x => x.начальное, (title, value) => EditorGUILayout.IntField(title, value));
        Поле("Есть цель", x => x.естьЦель, (title, value) => EditorGUILayout.Toggle(title, value));
        if (ЕстьВыбранный(x => x.естьЦель)) ПолеДля(x => x.естьЦель, "Цель", x => x.цель, (title, value) => EditorGUILayout.IntField(title, value));
        ОсновноеЕсли(true, nameof(Счётчик.ограничить));
        ОсновноеЕсли(ЕстьВыбранный(x => x.ограничить), nameof(Счётчик.минимум), nameof(Счётчик.максимум));
        Поле("Ограничить", x => x.ограничить, (title, value) => EditorGUILayout.Toggle(title, value));
        if (ЕстьВыбранный(x => x.ограничить))
        {
            ПолеДля(x => x.ограничить, "Минимум", x => x.минимум, (title, value) => EditorGUILayout.IntField(title, value));
            ПолеДля(x => x.ограничить, "Максимум", x => x.максимум, (title, value) => EditorGUILayout.IntField(title, value));
        }

        Пробел();

        Отметить(nameof(Счётчик.цель), nameof(Счётчик.минимум), nameof(Счётчик.максимум));
        Поле("Текст", x => x.текст, (title, value) => ПолеОбъекта<Graphic>(title, value, true));
        Поле("Текст до", x => x.текстДо, (title, value) => EditorGUILayout.TextField(title, value));
        Поле("Текст после", x => x.текстПосле, (title, value) => EditorGUILayout.TextField(title, value));
        Поле("Сохранять под именем", x => x.сохранятьПодИменем, (title, value) => EditorGUILayout.TextField(title, value));

        Пробел();

        using (new EditorGUI.DisabledScope(!Application.isPlaying))
        {
        НачатьГоризонтальнуюГруппу();
        Кнопка("+1", "Прибавить единицу", () => { foreach (Счётчик счётчик in components) счётчик.Прибавить(); });
        Кнопка("-1", "Отнять единицу", () => { foreach (Счётчик счётчик in components) счётчик.Убавить(); });
        Кнопка("Сбросить", x => x.Сбросить());
        ЗакончитьГоризонтальнуюГруппу();
        }

        Пробел();

        Отметить("приМаксимуме", "приМинимуме");
        НачатьСобытия();
        ОтобразитьСобытие("При изменении", "_приИзменении");
        ОтобразитьСобытие("При достижении цели", "_приДостиженииЦели");
        if (ЕстьВыбранный(x => x.ограничить))
        {
            ОтобразитьСвойствоДля(x => x.ограничить, "При максимуме", "_приМаксимуме", true);
            ОтобразитьСвойствоДля(x => x.ограничить, "При минимуме", "_приМинимуме", true);
        }
        ЗакончитьСобытия();
    }
}
#endif
