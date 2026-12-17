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

    static readonly Dictionary<Scene, Dictionary<string, Сохраняемый>> исходныеОбъекты =
        new Dictionary<Scene, Dictionary<string, Сохраняемый>>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Сбросить()
    {
        исходныеОбъекты.Clear();
        SceneManager.sceneLoaded -= ЗапомнитьОбъектыСцены;
        SceneManager.sceneLoaded += ЗапомнитьОбъектыСцены;
        SceneManager.sceneUnloaded -= ЗабытьОбъектыСцены;
        SceneManager.sceneUnloaded += ЗабытьОбъектыСцены;
    }

    // При входе в Play Mode без перезагрузки сцены sceneLoaded может не прийти.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void ЗапомнитьНачальныеСцены()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene сцена = SceneManager.GetSceneAt(i);
            if (сцена.isLoaded && !исходныеОбъекты.ContainsKey(сцена))
                ЗапомнитьОбъектыСцены(сцена, LoadSceneMode.Single);
        }
    }

    static void ЗапомнитьОбъектыСцены(Scene сцена, LoadSceneMode режим)
    {
        var объекты = new Dictionary<string, Сохраняемый>();
        foreach (GameObject корень in сцена.GetRootGameObjects())
            foreach (Сохраняемый объект in корень.GetComponentsInChildren<Сохраняемый>(true))
                if (!string.IsNullOrEmpty(объект._номер))
                    объекты.TryAdd(объект._номер, объект);

        исходныеОбъекты[сцена] = объекты;
    }

    static void ЗабытьОбъектыСцены(Scene сцена) => исходныеОбъекты.Remove(сцена);

    static Dictionary<string, Сохраняемый> ОбъектыСцены(Scene сцена)
    {
        if (!исходныеОбъекты.TryGetValue(сцена, out var объекты))
        {
            ЗапомнитьОбъектыСцены(сцена, LoadSceneMode.Single);
            объекты = исходныеОбъекты[сцена];
        }

        return объекты;
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        // У префаба в окне Project номера нет: каждая его копия на сцене получит свой
        if (!gameObject.scene.IsValid() || EditorUtility.IsPersistent(this)) { _номер = ""; return; }
        if (Application.isPlaying) return;
        bool занят = !string.IsNullOrEmpty(_номер) && FindObjectsByType<Сохраняемый>(FindObjectsInactive.Include)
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
        public List<string> номераВещей = new List<string>();
        public List<int> количества = new List<int>();
    }

    [Serializable]
    class СнимокИгры
    {
        public string сцена;
        public string путьСцены;
        public List<string> удалённыеОбъекты = new List<string>();
        public List<Снимок> объекты = new List<Снимок>();
        public List<string> флажки = new List<string>();
        public string чекпоинт = "";
    }

    static string Ключ(Строка слот) => Сохранения.ПрефиксСлота + (string)слот;

    /// <summary>
    /// Запоминает все Сохраняемые объекты текущей сцены в ячейку сохранения с таким названием
    /// </summary>
    public static void СохранитьИгру(Строка слот)
    {
        Scene сцена = SceneManager.GetActiveScene();
        СнимокИгры игра = new СнимокИгры { сцена = сцена.name, путьСцены = сцена.path };
        foreach (var записьОбъекта in ОбъектыСцены(сцена))
        {
            Сохраняемый объект = записьОбъекта.Value;
            if (объект == null || объект.gameObject.scene != сцена)
            {
                игра.удалённыеОбъекты.Add(записьОбъекта.Key);
                continue;
            }

            Снимок снимок = new Снимок { номер = объект._номер, включён = объект.gameObject.activeSelf, сМестом = объект._сохранятьМесто };
            объект.transform.GetPositionAndRotation(out снимок.позиция, out снимок.поворот);
            if (объект.TryGetComponent(out Здоровье здоровье)) снимок.здоровье = здоровье.текущее;
            foreach (Счётчик счётчик in объект.GetComponents<Счётчик>()) снимок.счётчики.Add(счётчик.значение);
            if (объект.TryGetComponent(out Инвентарь инвентарь))
            {
                снимок.сИнвентарём = true;
                foreach (ЗаписьИнвентаря запись in инвентарь.предметы)
                {
                    снимок.вещи.Add(запись.пуста ? "" : запись.имя);
                    снимок.номераВещей.Add(запись.пуста ? "" : КаталогВещей.Номер(запись.вещь));
                    снимок.количества.Add(запись.пуста ? 0 : запись.количество);
                }
            }
            игра.объекты.Add(снимок);
        }
        игра.флажки = Диалог.ВключённыеФлажки();
        if (Чекпоинт.последний != null && Чекпоинт.последний.gameObject.scene == сцена)
            игра.чекпоинт = Путь(Чекпоинт.последний.transform);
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
        СнимокИгры игра;
        try
        {
            игра = JsonUtility.FromJson<СнимокИгры>(PlayerPrefs.GetString(Ключ(слот)));
        }
        catch (ArgumentException)
        {
            игра = null;
        }

        if (игра == null || string.IsNullOrWhiteSpace(игра.сцена) || игра.объекты == null)
        {
            Консоль.НапечататьПредупреждение($"Сохранение игры «{(string)слот}» повреждено");
            return;
        }

        string цель = !string.IsNullOrEmpty(игра.путьСцены) && Сцены.ПроверитьНаличиеСцены(игра.путьСцены)
            ? игра.путьСцены
            : игра.сцена;
        Сцены.ПопробоватьЗапустить(цель, сцена =>
        {
            if (сцена.path != цель && сцена.name != цель) return;
            // Счётчики и Здоровье выставляют начальные значения в Start.
            GameObject помощник = new GameObject("Runity: загрузка игры");
            SceneManager.MoveGameObjectToScene(помощник, сцена);
            помощник.AddComponent<ЗагрузкаИгры>().игра = игра;
        });
    }

    [AddComponentMenu("")]
    class ЗагрузкаИгры : MonoBehaviour
    {
        internal СнимокИгры игра;

        System.Collections.IEnumerator Start()
        {
            yield return null;
            if (игра != null) Применить(игра, gameObject.scene);
            Destroy(gameObject);
        }
    }

    static string Путь(Transform часть) => часть.parent == null ? часть.name : Путь(часть.parent) + "/" + часть.name;

    static void Применить(СнимокИгры игра, Scene сцена)
    {
        var объекты = ОбъектыСцены(сцена);
        if (игра.удалённыеОбъекты != null)
            foreach (string номер in игра.удалённыеОбъекты)
                if (!string.IsNullOrEmpty(номер) && объекты.TryGetValue(номер, out Сохраняемый удалённый) && удалённый != null)
                    Destroy(удалённый.gameObject);

        foreach (Снимок снимок in игра.объекты)
        {
            if (снимок == null || string.IsNullOrEmpty(снимок.номер) ||
                !объекты.TryGetValue(снимок.номер, out Сохраняемый объект) || объект == null)
                continue;

            if (снимок.сМестом) ПоискОбъектов.Телепортировать(объект.gameObject, снимок.позиция, снимок.поворот);
            if (снимок.здоровье >= 0 && объект.TryGetComponent(out Здоровье здоровье)) здоровье.УстановитьТихо(снимок.здоровье);
            Счётчик[] счётчики = объект.GetComponents<Счётчик>();
            for (int i = 0; i < счётчики.Length && i < (снимок.счётчики?.Count ?? 0); i++)
                счётчики[i].УстановитьТихо(снимок.счётчики[i]);

            if (снимок.сИнвентарём && объект.TryGetComponent(out Инвентарь инвентарь))
                инвентарь.ВосстановитьЯчейки(снимок.вещи, снимок.количества, снимок.номераВещей);

            объект.gameObject.SetActive(снимок.включён);
        }

        // Флажки диалогов - как в момент сохранения
        Диалог.СброситьФлажки();
        if (игра.флажки != null)
            foreach (string флажок in игра.флажки) Диалог.Запомнить(флажок);

        // Последний чекпоинт
        if (!string.IsNullOrEmpty(игра.чекпоинт))
            foreach (Чекпоинт чекпоинт in FindObjectsByType<Чекпоинт>(FindObjectsInactive.Include))
                if (чекпоинт.gameObject.scene == сцена && Путь(чекпоинт.transform) == игра.чекпоинт) { чекпоинт.СделатьПоследним(); break; }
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
