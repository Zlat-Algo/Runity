#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Проигрывает звуки и музыку
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
[AddComponentMenu("  Runity/Звук/Источник звука", 1000)]
public class ИсточникЗвука : RunityComponent
{
    void Awake()
    {
        оригинальныйКомпонент = GetComponent<AudioSource>();
        исходнаяВысота = оригинал.pitch;
    }
    void OnValidate() => Awake();
    /// <summary>
    /// Оригинальный компонент Unity
    /// </summary>
    public AudioSource оригинал => (AudioSource)оригинальныйКомпонент;

    /// <summary>
    /// Основной звук этого источника
    /// </summary>
    public AudioClip звук
    {
        get => оригинал.clip;
        set => оригинал.clip = value;
    }

    /// <summary>
    /// Громкость от 0 до 1
    /// </summary>
    public Дробное громкость
    {
        get => оригинал.volume;
        set => оригинал.volume = value;
    }

    /// <summary>
    /// Высота звука: 1 - обычная, больше - выше и быстрее, меньше - ниже и медленнее
    /// </summary>
    public Дробное высота
    {
        get => оригинал.pitch;
        set => оригинал.pitch = value;
    }

    /// <summary>
    /// Если "да", то звук будет повторяться бесконечно. Подходит для музыки
    /// </summary>
    public Флажок повторять
    {
        get => оригинал.loop;
        set => оригинал.loop = value;
    }

    /// <summary>
    /// Если "да", то звук начнёт играть при появлении объекта
    /// </summary>
    public Флажок играетНаСтарте
    {
        get => оригинал.playOnAwake;
        set => оригинал.playOnAwake = value;
    }

    /// <summary>
    /// Если "да", то звук тише вдали от объекта и слышен с нужной стороны
    /// </summary>
    public Флажок объёмныйЗвук
    {
        get => оригинал.spatialBlend > 0;
        set => оригинал.spatialBlend = value ? 1 : 0;
    }

    /// <summary>
    /// Даёт "да", пока звук играет
    /// </summary>
    public Флажок играет => оригинал.isPlaying;

    /// <summary>
    /// Даёт "да", пока звук на паузе
    /// </summary>
    public Флажок наПаузе { get; private set; }

    [SerializeField] Флажок _случайнаяВысота = нет;
    /// <summary>
    /// Если "да", то каждый запуск немного меняет высоту. Так одинаковые звуки меньше надоедают
    /// </summary>
    public Флажок случайнаяВысота { get => _случайнаяВысота; set => _случайнаяВысота = value; }

    [SerializeField] События _приЗавершении;
    /// <summary>
    /// Срабатывает, когда звук доиграл до конца
    /// </summary>
    public События приЗавершении => _приЗавершении;

    bool игралВПрошломКадре;
    float исходнаяВысота;

    // Исходную высоту запоминаем в Awake: если звук включат раньше Start, случайная высота не станет нулём
    void Start()
    {
        if (исходнаяВысота <= 0) исходнаяВысота = высота;
    }

    void Update()
    {
        if (игралВПрошломКадре && !играет && !наПаузе)
        {
            _приЗавершении.ВызватьИз(this, "приЗавершении");
        }
        игралВПрошломКадре = играет;
    }

    void ВыбратьВысоту()
    {
        if (случайнаяВысота)
        {
            высота = исходнаяВысота * Случайности.СлучайноеИзДиапазона(0.9, 1.1);
        }
    }

    /// <summary>
    /// Запускает основной звук сначала
    /// </summary>
    public void Играть()
    {
        ВыбратьВысоту();
        наПаузе = нет;
        оригинал.Play();
    }

    /// <summary>
    /// Запускает указанный звук один раз поверх всего, что уже играет
    /// </summary>
    public void СыгратьОдинРаз(AudioClip какойЗвук)
    {
        if (какойЗвук == null) return;
        ВыбратьВысоту();
        оригинал.PlayOneShot(какойЗвук);
    }

    /// <summary>
    /// Ставит звук на паузу
    /// </summary>
    public void Приостановить()
    {
        наПаузе = да;
        оригинал.Pause();
    }

    /// <summary>
    /// Продолжает звук с того места, где была пауза
    /// </summary>
    public void Продолжить()
    {
        наПаузе = нет;
        оригинал.UnPause();
    }

    /// <summary>
    /// Полностью останавливает звук
    /// </summary>
    public void Остановить()
    {
        наПаузе = нет;
        игралВПрошломКадре = нет;
        оригинал.Stop();
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(ИсточникЗвука))]
internal class ИсточникЗвукаEditor : RunityEditor<ИсточникЗвука>
{
    protected override void Отрисовать()
    {

        ОсновноеЕсли(true, nameof(ИсточникЗвука.объёмныйЗвук), nameof(ИсточникЗвука.повторять), nameof(ИсточникЗвука.играетНаСтарте));
        Синхрополе("Звук", x => x.звук,
            (title, value) => ПолеОбъекта<AudioClip>(title, value));

        Синхрополе("Громкость", x => x.громкость,
            (title, value) => EditorGUILayout.Slider(title, value, 0, 1));

        Синхрополе("Высота тона", x => x.высота,
            (title, value) => EditorGUILayout.Slider(title, value, 0.1f, 3));

        Поле("Случайная высота", x => x.случайнаяВысота,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Пробел();

        Синхрополе("Повторять", x => x.повторять,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Синхрополе("Играет на старте", x => x.играетНаСтарте,
            (title, value) => EditorGUILayout.Toggle(title, value));

        // Spatial Blend допускает промежуточные значения между 2D и 3D.
        float смешивание = компонент.оригинал.spatialBlend;
        bool прежнийMixed = EditorGUI.showMixedValue;
        EditorGUI.showMixedValue = ЕстьВыбранный(x => !Mathf.Approximately(x.оригинал.spatialBlend, смешивание));
        EditorGUI.BeginChangeCheck();
        float новое = EditorGUILayout.Slider(new GUIContent("Пространственность", "0 — 2D, 1 — 3D"), смешивание, 0, 1);
        bool изменено = EditorGUI.EndChangeCheck();
        EditorGUI.showMixedValue = прежнийMixed;
        if (изменено)
        {
            var источники = new System.Collections.Generic.List<AudioSource>();
            foreach (var к in components) источники.Add(к.оригинал);
            Undo.RecordObjects(источники.ToArray(), "Изменить пространственность");
            foreach (var источник in источники)
            {
                источник.spatialBlend = новое;
                PrefabUtility.RecordPrefabInstancePropertyModifications(источник);
                EditorUtility.SetDirty(источник);
            }
        }
        EditorGUILayout.LabelField("2D — везде · 3D — от позиции источника", EditorStyles.miniLabel);
        Отметить(nameof(ИсточникЗвука.объёмныйЗвук));
        if (ЕстьВыбранный(x => x.звук == null && x.играетНаСтарте))
            Текст("Автозапуск включён, но основной звук не назначен.", MessageType.Info);

        Пробел();

        if (Application.isPlaying)
        {
            string состояние = IsChanged(x => (bool)x.наПаузе ? 2 : (bool)x.играет ? 1 : 0)
                ? "Разное" : компонент.наПаузе ? "На паузе" : компонент.играет ? "Воспроизводится" : "Остановлен";
            EditorGUILayout.LabelField("Состояние", состояние);
            bool узко = EditorGUIUtility.currentViewWidth < 400;
            if (узко) EditorGUILayout.BeginVertical(); else EditorGUILayout.BeginHorizontal();
            Кнопка("Играть", x => x.Играть());
            Кнопка("Пауза", x => x.Приостановить());
            Кнопка("Продолжить", x => x.Продолжить());
            Кнопка("Стоп", x => x.Остановить());
            if (узко) EditorGUILayout.EndVertical(); else EditorGUILayout.EndHorizontal();
            Пробел();
        }
        НачатьСобытия();
        ОтобразитьСобытие("При завершении", "_приЗавершении");
        ЗакончитьСобытия();
    }
}
#endif
