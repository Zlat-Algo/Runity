#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

/// <summary>
/// Показывает в интерфейсе картинку с другой игровой камеры: мини-карта, камера наблюдения, вид сзади
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(RawImage))]
[AddComponentMenu("  Runity/Интерфейс/Элементы/Видео с камеры", 1112)]
public class ВидеоСКамеры : RunityComponent
{
    void Awake() => оригинальныйКомпонент = GetComponent<RawImage>();

#if UNITY_EDITOR
    void OnValidate()
    {
        // OnValidate может прийти во время загрузки. Меняем текстуры в основном потоке.
        EditorApplication.delayCall += () =>
        {
            if (this != null && Application.isPlaying && isActiveAndEnabled) Включить();
        };
    }
#endif

    /// <summary>
    /// Оригинальный компонент Unity
    /// </summary>
    public RawImage оригинал => (RawImage)оригинальныйКомпонент;

    protected override void OnEnable()
    {
        if (оригинальныйКомпонент == null) Awake();
        Включить();
    }
    protected override void OnDisable()
    {
        Выключить();
    }

    void OnDestroy() => Выключить();

    [SerializeField] Camera _камера;
    /// <summary>
    /// Игровая камера, с которой идёт картинка. Это должна быть отдельная камера, а не та, через которую смотрит игрок
    /// </summary>
    public Camera камера { get => _камера; set { _камера = value; Обновить(); } }

    [SerializeField] Направление2D _разрешение = new Направление2D(512, 512);
    /// <summary>
    /// Размер картинки в пикселях. Чем он больше, тем чётче видео и выше нагрузка
    /// </summary>
    public Направление2D разрешение { get => _разрешение; set { _разрешение = value; Обновить(); } }

    // У камеры одна цель вывода. Все экраны этой камеры показывают одну текстуру.
    sealed class Поток
    {
        public Camera камера;
        public RenderTexture текстура;
        public RenderTexture прежняяЦель;
        public readonly List<ВидеоСКамеры> экраны = new List<ВидеоСКамеры>();
    }

    static readonly Dictionary<Camera, Поток> потоки = new Dictionary<Camera, Поток>();
    Поток подключение;
    Texture прежняяКартинка;
    int запрошеннаяШирина, запрошеннаяВысота;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void СброситьПотоки()
    {
        foreach (Поток поток in new List<Поток>(потоки.Values))
            foreach (ВидеоСКамеры экран in new List<ВидеоСКамеры>(поток.экраны))
                if (экран != null) экран.Выключить();
        потоки.Clear();
    }

    // Во время игры любое изменение настроек сразу видно, выключать и включать компонент не нужно
    void Обновить()
    {
        if (Application.isPlaying && isActiveAndEnabled) Включить();
    }

    /// <summary>
    /// Запускает видео
    /// </summary>
    public void Включить()
    {
        if (оригинальныйКомпонент == null) Awake();
        int ширина = Mathf.Max(1, (int)разрешение.x);
        int высота = Mathf.Max(1, (int)разрешение.y);
        if (подключение != null && подключение.камера == камера && камера != null &&
            подключение.текстура == камера.targetTexture && оригинал.texture == подключение.текстура &&
            запрошеннаяШирина == ширина && запрошеннаяВысота == высота) return;

        Выключить();
        if (камера == null) return;

        if (!потоки.TryGetValue(камера, out Поток поток))
        {
            поток = new Поток
            {
                камера = камера,
                прежняяЦель = камера.targetTexture,
                текстура = new RenderTexture(ширина, высота, 16) { name = "Runity: видео с камеры" }
            };
            потоки.Add(камера, поток);
            камера.targetTexture = поток.текстура;
        }
        else if (камера.targetTexture != поток.текстура)
        {
            Debug.LogWarning("Runity: цель камеры изменена другим компонентом. Видео не подключено.", this);
            return;
        }
        else if (поток.текстура.width != ширина || поток.текстура.height != высота)
            Debug.LogWarning("Runity: экраны одной камеры используют разрешение первого подключённого экрана.", this);

        подключение = поток;
        запрошеннаяШирина = ширина;
        запрошеннаяВысота = высота;
        прежняяКартинка = оригинал.texture;
        поток.экраны.Add(this);
        оригинал.texture = поток.текстура;
    }

    /// <summary>
    /// Останавливает видео
    /// </summary>
    public void Выключить()
    {
        Поток поток = подключение;
        if (поток == null) return;
        подключение = null;
        if (оригинал != null && оригинал.texture == поток.текстура) оригинал.texture = прежняяКартинка;
        прежняяКартинка = null;
        поток.экраны.Remove(this);
        if (поток.экраны.Count > 0) return;

        потоки.Remove(поток.камера);
        if (поток.камера != null && поток.камера.targetTexture == поток.текстура)
            поток.камера.targetTexture = поток.прежняяЦель;
        if (поток.текстура != null)
        {
            поток.текстура.Release();
            if (Application.isPlaying) Destroy(поток.текстура);
            else DestroyImmediate(поток.текстура);
        }
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(ВидеоСКамеры))]
internal class ВидеоСКамерыEditor : RunityEditor<ВидеоСКамеры>
{
    protected override void Отрисовать()
    {

        Поле("Камера", x => x.камера,
            (title, value) => ПолеОбъекта<Camera>(title, value, true));

        if (ЕстьВыбранный(x => x.камера == null))
            Текст("Назначьте отдельную камеру, с которой нужно показывать изображение.", MessageType.Warning);
        if (ЕстьВыбранный(x => x.камера != null && x.камера.CompareTag("MainCamera")))
        {
            Текст("Это главная камера игрока: если направить её сюда, игрок перестанет видеть игру. Создайте отдельную камеру", MessageType.Warning);
        }

        Поле("Разрешение (пикс.)", x => x.разрешение,
            (title, value) =>
            {
                Vector2 размер = EditorGUILayout.Vector2Field(title, value);
                return new Vector2(Mathf.Max(1, Mathf.RoundToInt(размер.x)), Mathf.Max(1, Mathf.RoundToInt(размер.y)));
            });
    }
}
#endif
