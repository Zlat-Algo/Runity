#if UNITY_EDITOR
using UnityEditor;
using UnityEditorInternal;
#endif
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Где показывается видео
/// </summary>
public enum КудаВыводитьВидео { ПоверхЭкрана, ФономЭкрана, НаЭтомОбъекте, ВКартинкуИнтерфейса }

/// <summary>
/// Проигрывает видеоролик: заставку, фон или телевизор в игровом мире
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(VideoPlayer))]
[AddComponentMenu("  Runity/Графика/Видео", 606)]
public class Видео : RunityComponent
{
    void Awake() => оригинальныйКомпонент = GetComponent<VideoPlayer>();
    void OnValidate() => Awake();
    /// <summary>
    /// Оригинальный компонент Unity
    /// </summary>
    public VideoPlayer оригинал => (VideoPlayer)оригинальныйКомпонент;

    /// <summary>
    /// Видеофайл из проекта
    /// </summary>
    public VideoClip ролик
    {
        get => оригинал.clip;
        set
        {
            оригинал.source = VideoSource.VideoClip;
            оригинал.clip = value;
        }
    }

    /// <summary>
    /// Прямая ссылка на видеофайл в интернете или путь к файлу на компьютере. Если её указать, то видео возьмётся по ссылке, а не из проекта.
    /// Ссылка должна вести на сам файл, а не на страницу с плеером: ссылки на YouTube или ВКонтакте не подойдут.
    /// Подходят файлы .mp4 (H.264), .webm (VP8), .mov, .m4v и .ogv; в Windows ещё .avi, .wmv, .asf, .mpg, .mpeg и .dv.
    /// Надёжнее всего .mp4 с кодеком H.264 - он работает везде
    /// </summary>
    public Строка ссылка
    {
        get => оригинал.url;
        set
        {
            оригинал.url = value;
            оригинал.source = string.IsNullOrEmpty(value) ? VideoSource.VideoClip : VideoSource.Url;
        }
    }

    /// <summary>
    /// Если "да", то видео начинается заново, когда закончится
    /// </summary>
    public Флажок повторять
    {
        get => оригинал.isLooping;
        set => оригинал.isLooping = value;
    }

    /// <summary>
    /// Если "да", то видео начнётся при появлении объекта
    /// </summary>
    public Флажок играетНаСтарте
    {
        get => оригинал.playOnAwake;
        set => оригинал.playOnAwake = value;
    }

    /// <summary>
    /// Скорость проигрывания: 1 - обычная, 2 - в два раза быстрее
    /// </summary>
    public Дробное скорость
    {
        get => оригинал.playbackSpeed;
        set => оригинал.playbackSpeed = value;
    }

    /// <summary>
    /// Громкость звука видео: от 0 до 1
    /// </summary>
    public Дробное громкость
    {
        get => оригинал.GetDirectAudioVolume(0);
        set
        {
            оригинал.audioOutputMode = VideoAudioOutputMode.Direct;
            оригинал.SetDirectAudioVolume(0, value);
        }
    }

    [SerializeField] КудаВыводитьВидео _куда;
    /// <summary>
    /// Где показывается видео. "На этом объекте" рисует видео на его 3D-модели или спрайте
    /// </summary>
    public КудаВыводитьВидео куда { get => _куда; set { _куда = value; НастроитьВывод(); } }

    [SerializeField] RawImage _картинка;
    /// <summary>
    /// Картинка интерфейса, в которой показывается видео, если выбран вывод "В картинку интерфейса"
    /// </summary>
    public RawImage картинка { get => _картинка; set { _картинка = value; НастроитьВывод(); } }

    [SerializeField] События _приЗавершении;
    /// <summary>
    /// Срабатывает, когда видео доиграло до конца
    /// </summary>
    public События приЗавершении => _приЗавершении;

    [SerializeField] События _приВоспроизведении;
    /// <summary>
    /// Срабатывает, когда видео запустили или сняли с паузы
    /// </summary>
    public События приВоспроизведении => _приВоспроизведении;

    [SerializeField] События _приПаузе;
    /// <summary>
    /// Срабатывает, когда видео поставили на паузу
    /// </summary>
    public События приПаузе => _приПаузе;

    [SerializeField] События _приПеремотке;
    /// <summary>
    /// Срабатывает, когда видео перемотали
    /// </summary>
    public События приПеремотке => _приПеремотке;

    [SerializeField] События _приОшибке;
    /// <summary>
    /// Срабатывает, если видео не получилось открыть, например по неправильной ссылке
    /// </summary>
    public События приОшибке => _приОшибке;

    /// <summary>
    /// Текст последней ошибки видео
    /// </summary>
    public Строка последняяОшибка { get; private set; } = "";

    /// <summary>
    /// Даёт "да", пока видео играет
    /// </summary>
    public Флажок играет => оригинал.isPlaying;

    /// <summary>
    /// Сколько секунд видео уже проиграно
    /// </summary>
    public Дробное текущееВремя => (float)оригинал.time;

    /// <summary>
    /// Длина видео в секундах
    /// </summary>
    public Дробное длительность => (float)оригинал.length;

    RenderTexture текстура;
    RawImage владелецТекстуры;
    Texture прежняяТекстура;
    RenderTexture прежняяЦельПлеера;
    VideoPlayer подписанныйПлеер;

    void Start()
    {
        подписанныйПлеер = оригинал;
        подписанныйПлеер.loopPointReached += Завершилось;
        подписанныйПлеер.started += Началось;
        подписанныйПлеер.seekCompleted += Перемоталось;
        подписанныйПлеер.errorReceived += Ошибка;
        НастроитьВывод();
    }

    void Завершилось(VideoPlayer _) => _приЗавершении.ВызватьИз(this, "приЗавершении");
    void Началось(VideoPlayer _) => _приВоспроизведении.ВызватьИз(this, "приВоспроизведении");
    void Перемоталось(VideoPlayer _) => _приПеремотке.ВызватьИз(this, "приПеремотке");
    void Ошибка(VideoPlayer _, string ошибка)
    {
        последняяОшибка = ошибка;
        _приОшибке.ВызватьИз(this, "приОшибке");
    }

    void ОсвободитьТекстуру()
    {
        if (текстура == null) return;
        if (владелецТекстуры != null && владелецТекстуры.texture == текстура)
            владелецТекстуры.texture = прежняяТекстура;
        if (оригинал != null && оригинал.targetTexture == текстура)
            оригинал.targetTexture = прежняяЦельПлеера;
        текстура.Release();
        Destroy(текстура);
        текстура = null;
        владелецТекстуры = null;
        прежняяТекстура = null;
        прежняяЦельПлеера = null;
    }

    void OnDestroy()
    {
        if (подписанныйПлеер != null)
        {
            подписанныйПлеер.loopPointReached -= Завершилось;
            подписанныйПлеер.started -= Началось;
            подписанныйПлеер.seekCompleted -= Перемоталось;
            подписанныйПлеер.errorReceived -= Ошибка;
        }
        ОсвободитьТекстуру();
    }

    void НастроитьВывод()
    {
        if (оригинал == null) return;

        if (текстура != null && (_куда != КудаВыводитьВидео.ВКартинкуИнтерфейса || _картинка != владелецТекстуры))
            ОсвободитьТекстуру();

        switch (_куда)
        {
            case КудаВыводитьВидео.ПоверхЭкрана:
                оригинал.renderMode = VideoRenderMode.CameraNearPlane;
                оригинал.targetCamera = Camera.main;
                break;

            case КудаВыводитьВидео.ФономЭкрана:
                оригинал.renderMode = VideoRenderMode.CameraFarPlane;
                оригинал.targetCamera = Camera.main;
                break;

            case КудаВыводитьВидео.НаЭтомОбъекте:
                оригинал.renderMode = VideoRenderMode.MaterialOverride;
                оригинал.targetMaterialRenderer = GetComponent<Renderer>();
                break;

            case КудаВыводитьВидео.ВКартинкуИнтерфейса:
                оригинал.renderMode = VideoRenderMode.RenderTexture;
                if (Application.isPlaying && _картинка != null)
                {
                    if (текстура == null)
                    {
                        текстура = new RenderTexture(1280, 720, 0);
                        владелецТекстуры = _картинка;
                        прежняяТекстура = _картинка.texture;
                        прежняяЦельПлеера = оригинал.targetTexture;
                    }
                    оригинал.targetTexture = текстура;
                    _картинка.texture = текстура;
                }
                break;
        }
    }

    /// <summary>
    /// Запускает или продолжает видео
    /// </summary>
    public void Играть()
    {
        // Когда видео снимают с паузы, Unity не сообщает о старте, поэтому событие вызывается здесь
        bool былоНаПаузе = оригинал.isPaused;
        оригинал.Play();
        if (былоНаПаузе) _приВоспроизведении.ВызватьИз(this, "приВоспроизведении");
    }

    /// <summary>
    /// Ставит видео на паузу
    /// </summary>
    public void Приостановить()
    {
        if (!оригинал.isPlaying) return;
        оригинал.Pause();
        _приПаузе.ВызватьИз(this, "приПаузе");
    }

    /// <summary>
    /// Ставит на паузу играющее видео и запускает стоящее
    /// </summary>
    public void ПереключитьПаузу()
    {
        if (оригинал.isPlaying) Приостановить();
        else Играть();
    }

    /// <summary>
    /// Перематывает видео вперёд на указанное количество секунд
    /// </summary>
    public void ПеремотатьВперёд(Дробное секунд) => Перемотать((float)текущееВремя + секунд);

    /// <summary>
    /// Перематывает видео назад на указанное количество секунд
    /// </summary>
    public void ПеремотатьНазад(Дробное секунд) => Перемотать((float)текущееВремя - секунд);

    /// <summary>
    /// Останавливает видео и возвращает его в начало
    /// </summary>
    public void Остановить() => оригинал.Stop();

    /// <summary>
    /// Перематывает видео на указанную секунду
    /// </summary>
    public void Перемотать(Дробное секунда)
    {
        float конец = длительность > 0 ? (float)длительность : float.MaxValue;
        оригинал.time = Mathf.Clamp(секунда, 0, конец);
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Видео))]
internal class ВидеоEditor : RunityEditor<Видео>
{
    protected override void Отрисовать()
    {
        VideoSource источник = компонент.оригинал.source;
        EditorGUI.showMixedValue = IsChanged(x => x.оригинал.source);
        EditorGUI.BeginChangeCheck();
        var новыйИсточник = (VideoSource)EditorGUILayout.EnumPopup("Источник видео", источник);
        if (EditorGUI.EndChangeCheck())
            ChangeOriginals("Источник видео", x => x.оригинал, x =>
            {
                x.оригинал.source = новыйИсточник;
                PrefabUtility.RecordPrefabInstancePropertyModifications(x.оригинал);
            });
        EditorGUI.showMixedValue = false;
        if (ЕстьВыбранный(x => x.оригинал.source == VideoSource.VideoClip))
            СинхрополеДля(x => x.оригинал.source == VideoSource.VideoClip, "Ролик", x => x.ролик, (t, v) => ПолеОбъекта<VideoClip>(t, v));
        if (ЕстьВыбранный(x => x.оригинал.source == VideoSource.Url))
        {
            ДляВыбранных(x => x.оригинал.source == VideoSource.Url, () =>
            {
                EditorGUI.showMixedValue = IsChanged(x => x.оригинал.url);
                EditorGUI.BeginChangeCheck();
                string url = EditorGUILayout.TextField("Ссылка", компонент.оригинал.url);
                if (EditorGUI.EndChangeCheck())
                    ChangeOriginals("Ссылка видео", x => x.оригинал, x =>
                    {
                        x.оригинал.url = url;
                        x.оригинал.source = VideoSource.Url;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(x.оригинал);
                    });
                EditorGUI.showMixedValue = false;
            });
            ДляВыбранных(x => x.оригинал.source == VideoSource.Url, () =>
            {
                if (!string.IsNullOrEmpty(компонент.ссылка)) ПроверкаВидео.Отрисовать(компонент.ссылка);
                else Текст("Укажите прямую ссылку на видеофайл.", MessageType.Info);
            });
        }
        Отметить(nameof(Видео.ролик), nameof(Видео.ссылка));
        Пробел();
        Поле("Куда выводить", x => x.куда, (t, v) => (КудаВыводитьВидео)EditorGUILayout.EnumPopup(t, v));
        if (ЕстьВыбранный(x => x.куда == КудаВыводитьВидео.ВКартинкуИнтерфейса))
            ПолеДля(x => x.куда == КудаВыводитьВидео.ВКартинкуИнтерфейса, "Картинка", x => x.картинка, (t, v) => ПолеОбъекта<RawImage>(t, v, true));
        Отметить(nameof(Видео.картинка));
        if (ЕстьВыбранный(x => x.куда == КудаВыводитьВидео.НаЭтомОбъекте && x.GetComponent<Renderer>() == null))
            Текст("Для вывода на объект добавьте Моделлер или Спрайтер.", MessageType.Warning);
        Пробел();
        Синхрополе("Повторять", x => x.повторять, (t, v) => EditorGUILayout.Toggle(t, v));
        Синхрополе("Играет на старте", x => x.играетНаСтарте, (t, v) => EditorGUILayout.Toggle(t, v));
        Синхрополе("Скорость (×)", x => x.скорость, (t, v) => EditorGUILayout.FloatField(t, v));
        Синхрополе("Громкость", x => x.громкость, (t, v) => EditorGUILayout.Slider(t, v, 0, 1));
        Пробел();
        НачатьСобытия();
        ОтобразитьСобытие("При воспроизведении", "_приВоспроизведении");
        ОтобразитьСобытие("При паузе", "_приПаузе");
        ОтобразитьСобытие("При перемотке", "_приПеремотке");
        ОтобразитьСобытие("При завершении", "_приЗавершении");
        ОтобразитьСобытие("При ошибке", "_приОшибке");
        ЗакончитьСобытия();
    }
}

// Проверяет ссылку заранее: создаёт невидимый проигрыватель и пробует подготовить видео
[InitializeOnLoad]
internal static class ПроверкаВидео
{
    static ПроверкаВидео()
    {
        AssemblyReloadEvents.beforeAssemblyReload += Очистить;
        EditorApplication.quitting += Очистить;
        EditorApplication.playModeStateChanged += ПриСменеРежима;
    }

    static void ПриСменеРежима(PlayModeStateChange состояние)
    {
        if (состояние == PlayModeStateChange.ExitingEditMode || состояние == PlayModeStateChange.ExitingPlayMode)
            Очистить();
    }

    static void Очистить()
    {
        EditorApplication.update -= Ждать;
        if (проигрыватель != null) Object.DestroyImmediate(проигрыватель.gameObject);
        проигрыватель = null;
    }
    static string проверяемая;
    static string результат;
    static MessageType вид;
    static VideoPlayer проигрыватель;
    static double начало;

    internal static void Отрисовать(string ссылка)
    {
        if (проверяемая != ссылка && проигрыватель == null) результат = null;

        EditorGUI.BeginDisabledGroup(проигрыватель != null);
        if (GUILayout.Button(new GUIContent(проигрыватель != null ? "Проверяю видео..." : "Проверить видео", "Пробует открыть видео по ссылке и сообщает, получилось ли")))
        {
            Начать(ссылка);
        }
        EditorGUI.EndDisabledGroup();

        if (!string.IsNullOrEmpty(результат) && проверяемая == ссылка)
        {
            EditorGUILayout.HelpBox(результат, вид);
        }
    }

    static void Начать(string ссылка)
    {
        проверяемая = ссылка;
        результат = null;

        GameObject объект = new GameObject("Проверка видео") { hideFlags = HideFlags.HideAndDontSave };
        проигрыватель = объект.AddComponent<VideoPlayer>();
        проигрыватель.playOnAwake = false;
        проигрыватель.audioOutputMode = VideoAudioOutputMode.None;
        проигрыватель.renderMode = VideoRenderMode.APIOnly;
        проигрыватель.source = VideoSource.Url;
        проигрыватель.url = ссылка;
        проигрыватель.errorReceived += (п, ошибка) => { if (п == проигрыватель) Закончить($"Видео не открывается: {ошибка}", MessageType.Error); };
        проигрыватель.prepareCompleted += п => { if (п == проигрыватель) Закончить($"Видео открывается. Размер {п.width}×{п.height}, длина {п.length:0.#} с.", MessageType.Info); };
        начало = EditorApplication.timeSinceStartup;
        EditorApplication.update += Ждать;
        try { проигрыватель.Prepare(); }
        catch (System.Exception ошибка)
        {
            Закончить("Не удалось начать проверку видео: " + ошибка.Message, MessageType.Warning);
        }
    }

    static void Ждать()
    {
        if (проигрыватель == null) { EditorApplication.update -= Ждать; return; }
        if (EditorApplication.timeSinceStartup - начало > 20)
            Закончить("Видео не ответило за 20 секунд. Проверьте ссылку и интернет", MessageType.Warning);
    }

    static void Закончить(string текст, MessageType тип)
    {
        результат = текст;
        вид = тип;
        Очистить();
        InternalEditorUtility.RepaintAllViews();
    }
}
#endif