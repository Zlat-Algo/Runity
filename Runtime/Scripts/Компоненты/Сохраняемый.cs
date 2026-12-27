using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Сохраняет место, включённость, здоровье, счётчики и инвентарь объекта.</summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Сохранения и сцены/Сохраняемый", 1900)]
public class Сохраняемый : RunityComponent
{
    protected override void OnEnable() { }
    protected override void OnDisable() { }

    [SerializeField, HideInInspector] string _номер = "";
    [SerializeField, HideInInspector] string _ключПрефаба = "";
    [SerializeField] Сохраняемый _образец;
    [SerializeField] Флажок _сохранятьМесто = да;

    /// <summary>Сохранять положение и поворот объекта.</summary>
    public Флажок сохранятьМесто { get => _сохранятьМесто; set => _сохранятьМесто = value; }

    /// <summary>Префаб для объекта, созданного кодом без исходного префаба.</summary>
    public Сохраняемый образец { get => _образец; set => _образец = value; }

    internal string ключПрефаба => _образец != null ? _образец._ключПрефаба : _ключПрефаба;
    [NonSerialized] string номерВИгре;
    [NonSerialized] bool удаляется;
    [NonSerialized] List<ЗаписьСчётчика> неизвестныеСчётчики;
    [NonSerialized] List<int> старыеСчётчики;

    string НомерВИгре => номерВИгре ?? (номерВИгре = "runtime:" + Guid.NewGuid().ToString("N"));

#if UNITY_EDITOR
    internal bool ПодготовитьПрефаб(string guid)
    {
        if (_номер == "" && _ключПрефаба == guid) return false;
        _номер = "";
        _ключПрефаба = guid;
        EditorUtility.SetDirty(this);
        return true;
    }

    [NonSerialized] internal bool конфликтНомера;

    internal bool УстранитьКонфликтНомера()
    {
        if (string.IsNullOrEmpty(_номер) || !gameObject.scene.IsValid()) return false;
        bool занят = FindObjectsByType<Сохраняемый>(FindObjectsInactive.Include)
            .Any(с => с != this && с._номер == _номер && с.gameObject.scene == gameObject.scene);
        if (!занят) { конфликтНомера = false; return false; }
        Undo.RecordObject(this, "Назначить новый ID сохранения");
        _номер = Guid.NewGuid().ToString("N");
        конфликтНомера = false;
        EditorUtility.SetDirty(this);
        if (PrefabUtility.IsPartOfPrefabInstance(this)) PrefabUtility.RecordPrefabInstancePropertyModifications(this);
        return true;
    }

    void OnValidate()
    {
        if (Application.isPlaying) return;
        if (EditorUtility.IsPersistent(this))
        {
            string путь = AssetDatabase.GetAssetPath(this);
            if (!string.IsNullOrEmpty(путь))
            {
                string guid = AssetDatabase.AssetPathToGUID(путь);
                if (!string.IsNullOrEmpty(guid)) ПодготовитьПрефаб(guid);
            }
            return;
        }
        // Во время импорта и перезагрузки домена сцена или редакторский этап ещё недоступны.
        if (!gameObject.scene.IsValid()) return;
        UnityEditor.SceneManagement.PrefabStage этап;
        try { этап = PrefabStageUtility.GetPrefabStage(gameObject); }
        catch (NullReferenceException)
        {
            EditorApplication.delayCall += () => { if (this != null) OnValidate(); };
            return;
        }
        if (этап != null)
        {
            string guid = AssetDatabase.AssetPathToGUID(этап.assetPath);
            if (!string.IsNullOrEmpty(guid)) ПодготовитьПрефаб(guid);
            return;
        }

        string путьПрефаба = PrefabUtility.IsPartOfPrefabInstance(this)
            ? PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(this) : "";
        string ключ = string.IsNullOrEmpty(путьПрефаба) ? "" : AssetDatabase.AssetPathToGUID(путьПрефаба);
        bool изменено = _ключПрефаба != ключ;
        _ключПрефаба = ключ;
        bool занят = !string.IsNullOrEmpty(_номер) && FindObjectsByType<Сохраняемый>(FindObjectsInactive.Include)
            .Any(с => с != this && с._номер == _номер && с.gameObject.scene == gameObject.scene);
        конфликтНомера = занят;
        if (string.IsNullOrEmpty(_номер))
        {
            _номер = Guid.NewGuid().ToString("N");
            изменено = true;
        }
        if (изменено)
        {
            EditorUtility.SetDirty(this);
            if (gameObject.scene.IsValid()) EditorSceneManager.MarkSceneDirty(gameObject.scene);
            if (PrefabUtility.IsPartOfPrefabInstance(this)) PrefabUtility.RecordPrefabInstancePropertyModifications(this);
        }
    }
#endif

    static readonly Dictionary<Scene, Dictionary<string, Сохраняемый>> исходные = new Dictionary<Scene, Dictionary<string, Сохраняемый>>();
    static readonly HashSet<Scene> неоднозначныеСцены = new HashSet<Scene>();
    static readonly Dictionary<Scene, List<Снимок>> неизвестные = new Dictionary<Scene, List<Снимок>>();
    static readonly Dictionary<Scene, List<string>> неизвестныеУдалённые = new Dictionary<Scene, List<string>>();
    static readonly Dictionary<Scene, ЖурналЗаданий.СнимокЖурнала> неизвестныеЖурналы = new Dictionary<Scene, ЖурналЗаданий.СнимокЖурнала>();
    static СнимокИгры ожидающаяИгра;
    static СнимокИгры активнаяЗагрузка;
    static ЗагрузкаИгры ожидающийПомощник;

    /// <summary>Загрузка началась, состояние ещё может меняться.</summary>
    public static bool идётЗагрузка { get; private set; }

    /// <summary>Вызывается после восстановления и первого кадра инициализации сцены.</summary>
    public static event Action играЗагружена;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Сбросить()
    {
        исходные.Clear();
        неоднозначныеСцены.Clear();
        неизвестные.Clear();
        неизвестныеУдалённые.Clear();
        неизвестныеЖурналы.Clear();
        ожидающаяИгра = null;
        активнаяЗагрузка = null;
        ожидающийПомощник = null;
        идётЗагрузка = false;
        играЗагружена = null;
        SceneManager.sceneLoaded -= ЗапомнитьОбъектыСцены;
        SceneManager.sceneLoaded += ЗапомнитьОбъектыСцены;
        SceneManager.sceneUnloaded -= ЗабытьСцену;
        SceneManager.sceneUnloaded += ЗабытьСцену;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void ЗапомнитьНачальныеСцены()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene сцена = SceneManager.GetSceneAt(i);
            if (сцена.isLoaded && !исходные.ContainsKey(сцена)) ЗапомнитьОбъектыСцены(сцена, LoadSceneMode.Single);
        }
    }

    static IEnumerable<Сохраняемый> ОбъектыСцены(Scene сцена)
    {
        foreach (GameObject корень in сцена.GetRootGameObjects())
            foreach (Сохраняемый объект in корень.GetComponentsInChildren<Сохраняемый>(true))
                if (объект != null && !объект.удаляется) yield return объект;
    }

    static void ЗапомнитьОбъектыСцены(Scene сцена, LoadSceneMode режим)
    {
        var объекты = new Dictionary<string, Сохраняемый>();
        var неоднозначные = new HashSet<string>();
        foreach (Сохраняемый объект in ОбъектыСцены(сцена))
        {
            string номер = объект._номер;
            if (string.IsNullOrEmpty(номер) || неоднозначные.Contains(номер)) continue;
            if (объекты.ContainsKey(номер))
            {
                объекты.Remove(номер);
                неоднозначные.Add(номер);
                Debug.LogWarning("Runity: повторяется номер объекта сцены. Проверьте Сохраняемые и сохраните сцену.", объект);
            }
            else объекты.Add(номер, объект);
        }
        исходные[сцена] = объекты;
        if (неоднозначные.Count > 0) неоднозначныеСцены.Add(сцена);
        else неоднозначныеСцены.Remove(сцена);
        // Переход Runity загружает сцену в режиме Single. Параллельная additive-копия
        // той же сцены не должна забирать ожидающее сохранение.
        if (ожидающаяИгра == null || режим != LoadSceneMode.Single) return;
        if (!string.IsNullOrEmpty(ожидающаяИгра.путьСцены)
            ? сцена.path != ожидающаяИгра.путьСцены
            : сцена.name != ожидающаяИгра.сцена) return;
        СнимокИгры игра = ожидающаяИгра;
        ожидающаяИгра = null;
        if (неоднозначныеСцены.Contains(сцена))
        {
            ЗавершитьЗагрузку(игра, false);
            Debug.LogWarning("Runity: восстановление отменено из-за повторяющихся номеров объектов. Откройте и сохраните сцену в редакторе.");
            return;
        }
        try
        {
            Применить(игра, сцена);
            GameObject помощник = new GameObject("Runity: завершение загрузки");
            SceneManager.MoveGameObjectToScene(помощник, сцена);
            ожидающийПомощник = помощник.AddComponent<ЗагрузкаИгры>();
            ожидающийПомощник.запрос = игра;
        }
        catch (Exception ошибка)
        {
            ЗавершитьЗагрузку(игра, false);
            Debug.LogException(ошибка);
        }
    }

    static void ЗавершитьЗагрузку(object запрос, bool успешно)
    {
        if (активнаяЗагрузка == null || !ReferenceEquals(активнаяЗагрузка, запрос)) return;
        активнаяЗагрузка = null;
        ожидающаяИгра = null;
        if (ожидающийПомощник != null && ReferenceEquals(ожидающийПомощник.запрос, запрос)) ожидающийПомощник = null;
        идётЗагрузка = false;
        if (!успешно || играЗагружена == null) return;
        foreach (Action обработчик in играЗагружена.GetInvocationList())
            try { обработчик(); }
            catch (Exception ошибка) { Debug.LogException(ошибка); }
    }

    static void ЗабытьСцену(Scene сцена)
    {
        исходные.Remove(сцена);
        неоднозначныеСцены.Remove(сцена);
        неизвестные.Remove(сцена);
        неизвестныеУдалённые.Remove(сцена);
        неизвестныеЖурналы.Remove(сцена);
    }

    [Serializable]
    class ЗаписьСчётчика
    {
        public string номер;
        public int значение;
    }

    [Serializable]
    class Снимок
    {
        public string номер;
        public bool динамический;
        public string префаб;
        public bool включён;
        public bool сМестом;
        public Vector3 позиция;
        public Quaternion поворот;
        public int здоровье = -1;
        public List<int> счётчики = new List<int>(); // Формат до 1.11.5
        public List<ЗаписьСчётчика> значенияСчётчиков = new List<ЗаписьСчётчика>();
        public bool сИнвентарём;
        public List<string> вещи = new List<string>();
        public List<string> номераВещей = new List<string>();
        public List<int> количества = new List<int>();
    }

    [Serializable]
    class СнимокИгры
    {
        public int версия;
        public string сцена;
        public string путьСцены;
        public List<string> удалённыеОбъекты = new List<string>();
        public List<Снимок> объекты = new List<Снимок>();
        public List<string> флажки = new List<string>();
        public string чекпоинт = "";
        public ЖурналЗаданий.СнимокЖурнала журнал;
    }

    const int ТекущаяВерсияСнимка = 1;

    static СнимокИгры ПрочитатьСнимок(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonUtility.FromJson<СнимокИгры>(json); }
        catch (ArgumentException) { return null; }
    }

    static string Ключ(Строка слот) => Сохранения.ПрефиксСлота + (string)слот;
    static string Путь(Transform часть) => часть.parent == null ? часть.name : Путь(часть.parent) + "/" + часть.name;

    static ЖурналЗаданий НайтиЖурнал(Scene сцена)
    {
        if (ЖурналЗаданий.главный != null && ЖурналЗаданий.главный.gameObject.scene == сцена)
            return ЖурналЗаданий.главный;
        // У выключенного объекта ещё не было Awake, но его состояние тоже нужно восстановить.
        ЖурналЗаданий найденный = null;
        foreach (GameObject корень in сцена.GetRootGameObjects())
            foreach (ЖурналЗаданий журнал in корень.GetComponentsInChildren<ЖурналЗаданий>(true))
            {
                if (найденный != null) return null;
                найденный = журнал;
            }
        return найденный;
    }

    internal static void ПрименитьОтложенныйЖурнал(ЖурналЗаданий журнал)
    {
        Scene сцена = журнал.gameObject.scene;
        if (!неизвестныеЖурналы.TryGetValue(сцена, out var снимок)) return;
        неизвестныеЖурналы.Remove(сцена);
        журнал.ВосстановитьСнимок(снимок);
    }

    /// <summary>Записывает состояние текущей сцены в выбранный слот.</summary>
    public static void СохранитьИгру(Строка слот)
    {
        if (идётЗагрузка)
        {
            Debug.LogWarning("Runity: дождитесь окончания загрузки перед сохранением.");
            return;
        }
        // Более новая версия может содержать поля, которые эта версия Runity потеряет при записи.
        string ключ = Ключ(слот);
        if (PlayerPrefs.HasKey(ключ) && ПрочитатьСнимок(PlayerPrefs.GetString(ключ)) is СнимокИгры старый &&
            старый.версия > ТекущаяВерсияСнимка)
        {
            Debug.LogWarning($"Runity: слот «{(string)слот}» создан более новой версией Runity. Выберите другой слот или удалите его явно.");
            return;
        }
        Scene сцена = SceneManager.GetActiveScene();
        if (!исходные.TryGetValue(сцена, out var начальные)) return;
        if (неоднозначныеСцены.Contains(сцена))
        {
            Debug.LogWarning("Runity: сохранение отменено из-за повторяющихся номеров объектов. Откройте и сохраните сцену в редакторе.");
            return;
        }
        var исходныеОбъекты = new HashSet<Сохраняемый>(начальные.Values);
        var префабы = ПрефабыСохранений.Найти(сцена);
        foreach (Сохраняемый объект in ОбъектыСцены(сцена))
            if (!исходныеОбъекты.Contains(объект) && !string.IsNullOrEmpty(объект.ключПрефаба)
                && префабы.TryGetValue(объект.ключПрефаба, out var префаб) && ПрефабыСохранений.ЕстьВложенные(префаб))
            {
                Debug.LogWarning("Runity: сохранение отменено. В динамическом префабе несколько Сохраняемых. Оставьте один на корне.", объект);
                return;
            }
        var игра = new СнимокИгры { версия = ТекущаяВерсияСнимка, сцена = сцена.name, путьСцены = сцена.path };
        // Неоднозначные или отсутствующие объекты нельзя заменять догадкой при повторной записи.
        неизвестные.TryGetValue(сцена, out var остаток);
        var защищённыеНомера = new HashSet<string>();
        if (остаток != null)
            foreach (var снимок in остаток)
                if (снимок != null && !string.IsNullOrEmpty(снимок.номер)) защищённыеНомера.Add(снимок.номер);
        var поОбъекту = new Dictionary<Сохраняемый, string>();
        foreach (var запись in начальные)
        {
            if (защищённыеНомера.Contains(запись.Key))
            {
                if (запись.Value != null) поОбъекту[запись.Value] = запись.Key;
                continue;
            }
            if (запись.Value == null || запись.Value.удаляется || запись.Value.gameObject.scene != сцена)
                игра.удалённыеОбъекты.Add(запись.Key);
            else поОбъекту[запись.Value] = запись.Key;
        }
        foreach (Сохраняемый объект in ОбъектыСцены(сцена))
        {
            bool исходный = поОбъекту.TryGetValue(объект, out string номер);
            if (!исходный) номер = объект.НомерВИгре;
            if (защищённыеНомера.Contains(номер)) continue;
            var снимок = new Снимок { номер = номер, динамический = !исходный, префаб = исходный ? "" : объект.ключПрефаба,
                включён = объект.gameObject.activeSelf, сМестом = объект._сохранятьМесто };
            if (!исходный && string.IsNullOrEmpty(снимок.префаб))
                Debug.LogWarning($"Runity: у объекта «{объект.name}» нет префаба для восстановления. Укажите образец и добавьте его в Префабы сохранений.", объект);
            объект.transform.GetPositionAndRotation(out снимок.позиция, out снимок.поворот);
            if (объект.TryGetComponent(out Здоровье здоровье)) снимок.здоровье = здоровье.текущее;
            foreach (Счётчик счётчик in объект.GetComponents<Счётчик>())
            {
                if (string.IsNullOrEmpty(счётчик.идентификатор))
                {
                    Debug.LogWarning("Runity: у счётчика нет номера. Откройте и сохраните сцену или префаб в редакторе.", счётчик);
                }
                else if (объект.неизвестныеСчётчики != null && объект.неизвестныеСчётчики.Any(с => с.номер == счётчик.идентификатор))
                    continue;
                снимок.значенияСчётчиков.Add(new ЗаписьСчётчика { номер = счётчик.идентификатор, значение = счётчик.значение });
            }
            if (объект.неизвестныеСчётчики != null)
                foreach (var запись in объект.неизвестныеСчётчики)
                    снимок.значенияСчётчиков.Add(запись);
            if (объект.старыеСчётчики != null) снимок.счётчики = объект.старыеСчётчики;
            if (объект.TryGetComponent(out Инвентарь инвентарь))
            {
                снимок.сИнвентарём = true;
                foreach (ЗаписьИнвентаря запись in инвентарь.предметы)
                {
                    снимок.вещи.Add(запись.пуста ? "" : запись.имя);
                    снимок.номераВещей.Add(запись.пуста ? "" : запись.вещь != null ? КаталогВещей.Номер(запись.вещь) : запись.номерОтсутствующейВещи ?? "");
                    снимок.количества.Add(запись.пуста ? 0 : запись.количество);
                }
            }
            игра.объекты.Add(снимок);
        }
        if (остаток != null) игра.объекты.AddRange(остаток);
        if (неизвестныеУдалённые.TryGetValue(сцена, out var удалённые))
            foreach (string номер in удалённые) if (!игра.удалённыеОбъекты.Contains(номер)) игра.удалённыеОбъекты.Add(номер);
        игра.флажки = Диалог.ВключённыеФлажки();
        if (Чекпоинт.последний != null && Чекпоинт.последний.gameObject.scene == сцена)
            игра.чекпоинт = Путь(Чекпоинт.последний.transform);
        ЖурналЗаданий журналСцены = НайтиЖурнал(сцена);
        if (журналСцены != null)
        {
            ПрименитьОтложенныйЖурнал(журналСцены);
            игра.журнал = журналСцены.СнятьСнимок();
        }
        else if (неизвестныеЖурналы.TryGetValue(сцена, out var журнал)) игра.журнал = журнал;
        PlayerPrefs.SetString(ключ, JsonUtility.ToJson(игра));
        Сохранения.ЗаписатьНаДиск();
    }

    /// <summary>Есть ли сохранение в выбранном слоте.</summary>
    public static Флажок ЕстьСохранение(Строка слот) => PlayerPrefs.HasKey(Ключ(слот));

    /// <summary>Удаляет только выбранный слот.</summary>
    public static void УдалитьСохранение(Строка слот)
    {
        PlayerPrefs.DeleteKey(Ключ(слот));
        Сохранения.ЗаписатьНаДиск();
    }

    /// <summary>Перезапускает сцену и восстанавливает состояние выбранного слота.</summary>
    public static void ЗагрузитьИгру(Строка слот)
    {
        if (идётЗагрузка)
        {
            Debug.LogWarning("Runity: дождитесь окончания текущей загрузки.");
            return;
        }
        if (!PlayerPrefs.HasKey(Ключ(слот)))
        {
            Консоль.НапечататьПредупреждение($"Сохранения игры «{(string)слот}» нет");
            return;
        }
        СнимокИгры игра = ПрочитатьСнимок(PlayerPrefs.GetString(Ключ(слот)));
        if (игра != null && игра.версия > ТекущаяВерсияСнимка)
        {
            Консоль.НапечататьПредупреждение($"Сохранение игры «{(string)слот}» создано более новой версией Runity");
            return;
        }
        if (игра == null || игра.версия < 0 || string.IsNullOrWhiteSpace(игра.сцена) || игра.объекты == null)
        {
            Консоль.НапечататьПредупреждение($"Сохранение игры «{(string)слот}» повреждено");
            return;
        }
        // Если сохранён путь, не подменяем исчезнувшую сцену другой с таким же именем.
        string цель = !string.IsNullOrEmpty(игра.путьСцены) ? игра.путьСцены : игра.сцена;
        void Отменить()
        {
            ЗавершитьЗагрузку(игра, false);
        }
        // Резервируем слот до появления экрана загрузки, который может показываться несколько кадров.
        ожидающаяИгра = игра;
        активнаяЗагрузка = игра;
        идётЗагрузка = true;
        bool принято = false;
        try { принято = Сцены.ПопробоватьЗапустить(цель, приОтказе: Отменить); }
        finally { if (!принято) Отменить(); }
    }

    // Экран ждёт первого кадра восстановленной сцены перед своими событиями.
    internal static bool ГотовоЗавершитьЗагрузку => ожидающийПомощник == null || ожидающийПомощник.готов;

    internal static void ЗавершитьГотовуюЗагрузку()
    {
        if (ожидающийПомощник != null && ожидающийПомощник.готов) ожидающийПомощник.Завершить();
    }

    [AddComponentMenu("")]
    class ЗагрузкаИгры : MonoBehaviour
    {
        [NonSerialized] public object запрос;
        [NonSerialized] public bool готов;

        IEnumerator Start()
        {
            yield return null;
            готов = true;
            // Обработчик загрузки может сразу запустить следующую сцену.
            while (ЭкранЗагрузки.текущий != null) yield return null;
            Завершить();
        }

        public void Завершить()
        {
            Destroy(gameObject);
            ЗавершитьЗагрузку(запрос, true);
        }

        void OnDestroy() => ЗавершитьЗагрузку(запрос, false);
    }

    static void Применить(СнимокИгры игра, Scene сцена)
    {
        if (!исходные.TryGetValue(сцена, out var начальные)) return;
        var живые = new Dictionary<string, Сохраняемый>();
        var исходныеОбъекты = new HashSet<Сохраняемый>(начальные.Values.Where(с => с != null));
        foreach (Сохраняемый объект in ОбъектыСцены(сцена))
            if (!исходныеОбъекты.Contains(объект)) живые[объект.НомерВИгре] = объект;

        var снимки = (игра.объекты ?? new List<Снимок>()).Where(с => с != null && !string.IsNullOrEmpty(с.номер))
            .GroupBy(с => с.номер).ToDictionary(г => г.Key, г => г.ToList());
        // Сохранившийся дочерний объект мог быть извлечён из родителя во время игры.
        // Отделяем его до удаления родителя из исходной сцены.
        var удаляемые = new HashSet<Сохраняемый>();
        if (игра.удалённыеОбъекты != null)
            foreach (string номер in игра.удалённыеОбъекты)
                if (!string.IsNullOrEmpty(номер) && начальные.TryGetValue(номер, out var удаляемый) && удаляемый != null)
                    удаляемые.Add(удаляемый);
        foreach (var запись in начальные)
        {
            Сохраняемый объект = запись.Value;
            if (объект == null || удаляемые.Contains(объект) || !снимки.ContainsKey(запись.Key)) continue;
            for (Transform родитель = объект.transform.parent; родитель != null; родитель = родитель.parent)
                if (родитель.TryGetComponent(out Сохраняемый сохраняемый) && удаляемые.Contains(сохраняемый))
                {
                    объект.transform.SetParent(null, true);
                    break;
                }
        }
        foreach (var запись in живые)
            if (!снимки.ContainsKey(запись.Key)) УдалитьОбъект(запись.Value);

        неизвестные[сцена] = new List<Снимок>();
        неизвестныеУдалённые[сцена] = new List<string>();
        if (игра.удалённыеОбъекты != null)
            foreach (string номер in игра.удалённыеОбъекты)
            {
                if (string.IsNullOrEmpty(номер)) continue;
                if (начальные.TryGetValue(номер, out var объект) && объект != null) УдалитьОбъект(объект);
                else неизвестныеУдалённые[сцена].Add(номер);
            }

        var префабы = ПрефабыСохранений.Найти(сцена);
        foreach (var запись in снимки)
        {
            if (запись.Value.Count != 1)
            {
                неизвестные[сцена].AddRange(запись.Value);
                Debug.LogWarning("Runity: повторяется номер объекта в сохранении, запись пропущена.");
                continue;
            }
            Снимок снимок = запись.Value[0];
            Сохраняемый объект = null;
            if (снимок.динамический)
            {
                живые.TryGetValue(снимок.номер, out объект);
                if (объект == null && !string.IsNullOrEmpty(снимок.префаб) && префабы.TryGetValue(снимок.префаб, out var префаб) && префаб != null)
                {
                    if (ПрефабыСохранений.ЕстьВложенные(префаб))
                    {
                        неизвестные[сцена].Add(снимок);
                        Debug.LogWarning("Runity: префаб содержит несколько Сохраняемых. Запись сохранена без восстановления, чтобы не создать копии.", префаб);
                        continue;
                    }
                    GameObject временныйРодитель = new GameObject("Runity: создание объекта");
                    временныйРодитель.SetActive(false);
                    SceneManager.MoveGameObjectToScene(временныйРодитель, сцена);
                    объект = Instantiate(префаб, временныйРодитель.transform).GetComponent<Сохраняемый>();
                    объект.gameObject.SetActive(false);
                    объект.transform.SetParent(null, true);
                    объект.номерВИгре = снимок.номер;
                    Destroy(временныйРодитель);
                }
            }
            else начальные.TryGetValue(снимок.номер, out объект);

            if (объект == null || объект.удаляется)
            {
                неизвестные[сцена].Add(снимок);
                Debug.LogWarning($"Runity: объект «{снимок.номер}» не найден. Его данные сохранены для повторной записи.");
                continue;
            }
            if (снимок.сМестом) ПоискОбъектов.Телепортировать(объект.gameObject, снимок.позиция, снимок.поворот);
            if (снимок.здоровье >= 0 && объект.TryGetComponent(out Здоровье здоровье)) здоровье.УстановитьТихо(снимок.здоровье);
            Счётчик[] счётчики = объект.GetComponents<Счётчик>();
            объект.неизвестныеСчётчики = new List<ЗаписьСчётчика>();
            объект.старыеСчётчики = null;
            if (снимок.значенияСчётчиков != null && снимок.значенияСчётчиков.Count > 0)
            {
                foreach (var значение in снимок.значенияСчётчиков)
                {
                    if (значение == null) continue;
                    var совпадения = счётчики.Where(с => !string.IsNullOrEmpty(значение.номер) && с.идентификатор == значение.номер).ToList();
                    bool единственное = !string.IsNullOrEmpty(значение.номер) &&
                        снимок.значенияСчётчиков.Count(с => с != null && с.номер == значение.номер) == 1;
                    if (единственное && совпадения.Count == 1) совпадения[0].УстановитьТихо(значение.значение);
                    else объект.неизвестныеСчётчики.Add(значение);
                }
            }
            if (снимок.счётчики != null && снимок.счётчики.Count > 0)
            {
                if ((снимок.значенияСчётчиков == null || снимок.значенияСчётчиков.Count == 0) && снимок.счётчики.Count == 1 && счётчики.Length == 1) счётчики[0].УстановитьТихо(снимок.счётчики[0]);
                else
                {
                    объект.старыеСчётчики = снимок.счётчики;
                    Debug.LogWarning("Runity: старые счётчики без номеров нельзя однозначно сопоставить. Значения сохранены без применения.", объект);
                }
            }
            if (снимок.сИнвентарём && объект.TryGetComponent(out Инвентарь инвентарь))
                инвентарь.ВосстановитьЯчейки(снимок.вещи, снимок.количества, снимок.номераВещей);
            объект.gameObject.SetActive(снимок.включён);
        }
        Диалог.СброситьФлажки();
        if (игра.флажки != null) foreach (string флажок in игра.флажки) Диалог.Запомнить(флажок);
        if (!string.IsNullOrEmpty(игра.чекпоинт))
            foreach (Чекпоинт чекпоинт in FindObjectsByType<Чекпоинт>(FindObjectsInactive.Include))
                if (чекпоинт.gameObject.scene == сцена && Путь(чекпоинт.transform) == игра.чекпоинт) { чекпоинт.СделатьПоследним(); break; }
        if (игра.версия >= 1 && игра.журнал != null)
        {
            ЖурналЗаданий журнал = НайтиЖурнал(сцена);
            if (журнал != null)
            {
                неизвестныеЖурналы.Remove(сцена);
                журнал.ВосстановитьСнимок(игра.журнал);
            }
            else неизвестныеЖурналы[сцена] = игра.журнал;
        }
        else неизвестныеЖурналы.Remove(сцена);
    }

    static void УдалитьОбъект(Сохраняемый объект)
    {
        объект.удаляется = true;
        объект.gameObject.SetActive(false);
        Destroy(объект.gameObject);
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Сохраняемый))]
internal class СохраняемыйEditor : RunityEditor<Сохраняемый>
{
    protected override void Отрисовать()
    {
        Текст("Этот объект попадает в сохранение игры: место, включённость, здоровье, Счётчики и Инвентарь. " +
            "Сохраняйте и загружайте из событий: Сохраняемый - СохранитьИгру и ЗагрузитьИгру с названием ячейки, например «Слот1»");

        Пробел();

        if (ЕстьВыбранный(x => x.конфликтНомера))
        {
            Текст("У выбранных объектов обнаружен повтор ID в сцене. Новый ID изменит связь с существующими сохранениями.", MessageType.Warning);
            if (!Application.isPlaying && GUILayout.Button("Назначить новые ID объектам с конфликтом…") &&
                EditorUtility.DisplayDialog("Изменить ID сохранения?", "ID выбранных объектов с подтверждённым конфликтом будут заменены. Старые сохранения могут потерять связь с ними.", "Изменить", "Отмена"))
            {
                Undo.IncrementCurrentGroup();
                int группа = Undo.GetCurrentGroup();
                foreach (Сохраняемый объект in components)
                    if (объект.конфликтНомера) объект.УстранитьКонфликтНомера();
                Undo.CollapseUndoOperations(группа);
            }
        }

        Текст("Для созданных в игре объектов добавьте их префабы в компонент «Префабы сохранений» на сцене. На префабе Сохраняемый должен быть на корне.");
        Отметить("образец");
        EditorGUILayout.PropertyField(serializedObject.FindProperty("_образец"), new GUIContent("Образец для объекта из кода"));

        Поле("Сохранять место", x => x.сохранятьМесто, (title, value) => EditorGUILayout.Toggle(title, value));
    }
}
#endif
