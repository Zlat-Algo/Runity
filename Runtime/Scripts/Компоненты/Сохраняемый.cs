using System;
using System.Collections.Generic;
using System.Linq;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Объект, который попадает в сохранение игры (Сохраняемый - СохранитьИгру): его место, включённость, здоровье,
/// числа Счётчиков и вещи Инвентаря. Если объект к моменту сохранения удалён (например, монету подобрали),
/// после загрузки его тоже не будет. Сохраняются только объекты, которые лежат на сцене заранее
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/ Механики/Сохраняемый")]
public class Сохраняемый : RunityComponent
{
    protected override void OnEnable() { }
    protected override void OnDisable() { }

    // Постоянный номер объекта на сцене: по нему сохранение находит его после перезапуска игры
    [SerializeField, HideInInspector] string _номер = "";

    [SerializeField] Флажок _сохранятьМесто = да;
    /// <summary>
    /// Если "да", сохраняются положение и поворот объекта
    /// </summary>
    public Флажок сохранятьМесто { get => _сохранятьМесто; set => _сохранятьМесто = value; }

    static readonly List<Сохраняемый> все = new List<Сохраняемый>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Сбросить() => все.Clear();

    void Awake()
    {
        // Копия, созданная во время игры (Спавнер, Instantiate), получает тот же номер. Сохраняется только оригинал
        // Сравнение только на своей сцене: при перезагрузке сцены старые объекты ещё живы, пока просыпаются новые
        if (string.IsNullOrEmpty(_номер) || все.Exists(с => с != null && с._номер == _номер && с.gameObject.scene == gameObject.scene)) _номер = "";
        else все.Add(this);
    }

    void OnDestroy() => все.Remove(this);

#if UNITY_EDITOR
    void OnValidate()
    {
        // У префаба в окне Project номера нет: каждая его копия на сцене получит свой
        if (!gameObject.scene.IsValid() || EditorUtility.IsPersistent(this)) { _номер = ""; return; }
        if (Application.isPlaying) return;
        bool занят = !string.IsNullOrEmpty(_номер) && FindObjectsByType<Сохраняемый>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Any(с => с != this && с._номер == _номер && с.gameObject.scene == gameObject.scene);
        if (string.IsNullOrEmpty(_номер) || занят)
        {
            _номер = Guid.NewGuid().ToString("N");
            EditorUtility.SetDirty(this);
        }
    }
#endif

    [Serializable]
    class Снимок
    {
        public string номер;
        public bool включён;
        public bool сМестом;
        public Vector3 позиция;
        public Quaternion поворот;
        public int здоровье = -1;
        public List<int> счётчики = new List<int>();
        public bool сИнвентарём;
        public List<string> вещи = new List<string>();
        public List<int> количества = new List<int>();
    }

    [Serializable]
    class СнимокИгры
    {
        public string сцена;
        public List<Снимок> объекты = new List<Снимок>();
        public List<string> флажки = new List<string>();
        public string чекпоинт = "";
    }

    static string Ключ(Строка слот) => "Runity.Игра." + (string)слот;

    // Выключенные объекты тоже сохраняются, поэтому ищутся все, а не только проснувшиеся
    static IEnumerable<Сохраняемый> НаСцене() => FindObjectsByType<Сохраняемый>(FindObjectsInactive.Include, FindObjectsSortMode.None)
        .Where(с => !string.IsNullOrEmpty(с._номер));

    /// <summary>
    /// Запоминает все Сохраняемые объекты текущей сцены в ячейку сохранения с таким названием
    /// </summary>
    public static void СохранитьИгру(Строка слот)
    {
        СнимокИгры игра = new СнимокИгры { сцена = SceneManager.GetActiveScene().name };
        foreach (Сохраняемый объект in НаСцене())
        {
            Снимок снимок = new Снимок { номер = объект._номер, включён = объект.gameObject.activeSelf, сМестом = объект._сохранятьМесто };
            объект.transform.GetPositionAndRotation(out снимок.позиция, out снимок.поворот);
            if (объект.TryGetComponent(out Здоровье здоровье)) снимок.здоровье = здоровье.текущее;
            foreach (Счётчик счётчик in объект.GetComponents<Счётчик>()) снимок.счётчики.Add(счётчик.значение);
            if (объект.TryGetComponent(out Инвентарь инвентарь))
            {
                снимок.сИнвентарём = true;
                for (int i = 0; инвентарь.Ячейка(i) != null; i++)
                {
                    ЗаписьИнвентаря запись = инвентарь.Ячейка(i);
                    снимок.вещи.Add(запись.пуста ? "" : запись.имя);
                    снимок.количества.Add(запись.пуста ? 0 : запись.количество);
                }
            }
            игра.объекты.Add(снимок);
        }
        игра.флажки = Диалог.ВключённыеФлажки();
        if (Чекпоинт.последний != null) игра.чекпоинт = Путь(Чекпоинт.последний.transform);
        PlayerPrefs.SetString(Ключ(слот), JsonUtility.ToJson(игра));
        Сохранения.ЗаписатьНаДиск();
    }

    /// <summary>
    /// Даёт "да", если в ячейке с таким названием есть сохранённая игра
    /// </summary>
    public static Флажок ЕстьСохранение(Строка слот) => PlayerPrefs.HasKey(Ключ(слот));

    /// <summary>
    /// Стирает сохранённую игру из ячейки
    /// </summary>
    public static void УдалитьСохранение(Строка слот)
    {
        PlayerPrefs.DeleteKey(Ключ(слот));
        Сохранения.ЗаписатьНаДиск();
    }

    static СнимокИгры ждётСцены;

    /// <summary>
    /// Возвращает игру из ячейки сохранения. Сцена загружается заново (так возвращаются и объекты, удалённые после сохранения),
    /// а сохранённое ставится, когда все объекты сцены уже проснулись, и без событий: загрузка не засчитывается как победа или урон
    /// </summary>
    public static void ЗагрузитьИгру(Строка слот)
    {
        if (!PlayerPrefs.HasKey(Ключ(слот)))
        {
            Консоль.НапечататьПредупреждение($"Сохранения игры «{(string)слот}» нет");
            return;
        }
        СнимокИгры игра = JsonUtility.FromJson<СнимокИгры>(PlayerPrefs.GetString(Ключ(слот)));
        if (игра == null) return;
        ждётСцены = игра;
        SceneManager.sceneLoaded -= ПослеЗагрузкиСцены;
        SceneManager.sceneLoaded += ПослеЗагрузкиСцены;
        Сцены.Запустить(игра.сцена);
    }

    static void ПослеЗагрузкиСцены(Scene сцена, LoadSceneMode режим)
    {
        if (ждётСцены == null || сцена.name != ждётСцены.сцена) return;
        SceneManager.sceneLoaded -= ПослеЗагрузкиСцены;
        СнимокИгры игра = ждётСцены;
        ждётСцены = null;
        // Счётчики и Здоровье в Start ставят начальные значения, поэтому сохранённое ставится кадром позже
        new GameObject("Runity: загрузка игры").AddComponent<ЗагрузкаИгры>().игра = игра;
    }

    [AddComponentMenu("")]
    class ЗагрузкаИгры : MonoBehaviour
    {
        internal СнимокИгры игра;

        System.Collections.IEnumerator Start()
        {
            yield return null;
            if (игра != null) Применить(игра);
            Destroy(gameObject);
        }
    }

    static string Путь(Transform часть) => часть.parent == null ? часть.name : Путь(часть.parent) + "/" + часть.name;

    static void Применить(СнимокИгры игра)
    {
        Dictionary<string, Снимок> поНомеру = new Dictionary<string, Снимок>();
        foreach (Снимок снимокОбъекта in игра.объекты) поНомеру[снимокОбъекта.номер] = снимокОбъекта;
        foreach (Сохраняемый объект in НаСцене().ToList())
        {
            // Объекта не было в сохранении - значит, к тому моменту его уже удалили
            if (!поНомеру.TryGetValue(объект._номер, out Снимок снимок))
            {
                Destroy(объект.gameObject);
                continue;
            }
            if (снимок.сМестом) ПоискОбъектов.Телепортировать(объект.gameObject, снимок.позиция, снимок.поворот);
            if (снимок.здоровье >= 0 && объект.TryGetComponent(out Здоровье здоровье)) здоровье.УстановитьТихо(снимок.здоровье);
            Счётчик[] счётчики = объект.GetComponents<Счётчик>();
            for (int i = 0; i < счётчики.Length && i < снимок.счётчики.Count; i++) счётчики[i].УстановитьТихо(снимок.счётчики[i]);
            if (снимок.сИнвентарём && объект.TryGetComponent(out Инвентарь инвентарь))
            {
                инвентарь.Очистить();
                for (int i = 0; i < снимок.вещи.Count; i++)
                    if (!string.IsNullOrEmpty(снимок.вещи[i])) инвентарь.Добавить(снимок.вещи[i], снимок.количества[i]);
            }
            объект.gameObject.SetActive(снимок.включён);
        }

        // Флажки диалогов - как в момент сохранения
        Диалог.СброситьФлажки();
        foreach (string флажок in игра.флажки) Диалог.Запомнить(флажок);

        // Последний чекпоинт
        if (!string.IsNullOrEmpty(игра.чекпоинт))
            foreach (Чекпоинт чекпоинт in FindObjectsByType<Чекпоинт>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (Путь(чекпоинт.transform) == игра.чекпоинт) { чекпоинт.СделатьПоследним(); break; }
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

        Поле("Сохранять место", x => x.сохранятьМесто, (title, value) => EditorGUILayout.Toggle(title, value));
    }
}
#endif
