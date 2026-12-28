#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Какой формы 2D-свет
/// </summary>
public enum ТипСвета2D
{
    /// <summary>Светит из точки кругом или конусом</summary>
    ИзТочки,
    /// <summary>Освещает всю сцену</summary>
    Глобальный,
    /// <summary>Светит по форме картинки</summary>
    ПоФормеСпрайта,
    /// <summary>Светит внутри нарисованного контура</summary>
    Произвольный,
    /// <summary>Старое название света «Из точки»</summary>
    [System.Obsolete("Теперь называется ИзТочки")] Точечный = ИзТочки,
}

/// <summary>
/// Источник света в 2D. Работает, если в проекте настроен 2D Renderer
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Light2D))]
[AddComponentMenu("  Runity/Графика/Свет 2D", 604)]
public class Свет2D : RunityComponent
{
    void Awake() => оригинальныйКомпонент = GetComponent<Light2D>();
    void OnValidate() => Awake();
    /// <summary>
    /// Оригинальный компонент Unity
    /// </summary>
    public Light2D оригинал => (Light2D)оригинальныйКомпонент;

    /// <summary>
    /// Из точки - светит кругом или конусом, Глобальный освещает всю сцену, По форме спрайта повторяет картинку
    /// </summary>
    public ТипСвета2D тип
    {
        get => оригинал.lightType switch
        {
            Light2D.LightType.Global => ТипСвета2D.Глобальный,
            Light2D.LightType.Sprite => ТипСвета2D.ПоФормеСпрайта,
            Light2D.LightType.Freeform => ТипСвета2D.Произвольный,
            _ => ТипСвета2D.ИзТочки
        };
        set => оригинал.lightType = value switch
        {
            ТипСвета2D.Глобальный => Light2D.LightType.Global,
            ТипСвета2D.ПоФормеСпрайта => Light2D.LightType.Sprite,
            ТипСвета2D.Произвольный => Light2D.LightType.Freeform,
            _ => Light2D.LightType.Point
        };
    }

    /// <summary>
    /// Цвет света
    /// </summary>
    public Цвет цвет
    {
        get => оригинал.color;
        set => оригинал.color = value;
    }

    /// <summary>
    /// Насколько ярко светит
    /// </summary>
    public Дробное яркость
    {
        get => оригинал.intensity;
        set => оригинал.intensity = value;
    }

    /// <summary>
    /// Как далеко достаёт свет «Из точки»
    /// </summary>
    public Дробное радиус
    {
        get => оригинал.pointLightOuterRadius;
        set => оригинал.pointLightOuterRadius = value;
    }

    /// <summary>
    /// Внутри этого радиуса свет «Из точки» светит в полную силу
    /// </summary>
    public Дробное внутреннийРадиус
    {
        get => оригинал.pointLightInnerRadius;
        set => оригинал.pointLightInnerRadius = value;
    }

    /// <summary>
    /// Ширина луча света «Из точки» в градусах. 360 означает круг
    /// </summary>
    public Дробное угол
    {
        get => оригинал.pointLightOuterAngle;
        set
        {
            оригинал.pointLightOuterAngle = value;
            оригинал.pointLightInnerAngle = Mathf.Min(оригинал.pointLightInnerAngle, value);
        }
    }

    /// <summary>
    /// Насколько плавно свет гаснет к краю: от 0 до 1
    /// </summary>
    public Дробное мягкость
    {
        get => оригинал.falloffIntensity;
        set => оригинал.falloffIntensity = value;
    }

    /// <summary>
    /// Отбрасывают ли тени объекты с компонентом Shadow Caster 2D
    /// </summary>
    public Флажок тени
    {
        get => оригинал.shadowsEnabled;
        set => оригинал.shadowsEnabled = value;
    }

    [SerializeField] Флажок _мерцание = нет;
    /// <summary>
    /// Если "да", то яркость случайно дрожит, как у костра
    /// </summary>
    public Флажок мерцание { get => _мерцание; set => _мерцание = value; }

    [SerializeField] Дробное _силаМерцания = 0.3;
    /// <summary>
    /// Насколько сильно меняется яркость при мерцании: от 0 до 1
    /// </summary>
    public Дробное силаМерцания { get => _силаМерцания; set => _силаМерцания = value; }

    [SerializeField] Дробное _скоростьМерцания = 8;
    /// <summary>
    /// Как быстро дрожит яркость
    /// </summary>
    public Дробное скоростьМерцания { get => _скоростьМерцания; set => _скоростьМерцания = value; }

    float исходнаяЯркость;
    float случайноеНачало;

    void Start()
    {
        исходнаяЯркость = яркость;
        случайноеНачало = Random.value * 100;
    }

    void Update()
    {
        if (!мерцание) return;

        float шум = Mathf.PerlinNoise(случайноеНачало, Время.времяИгры * скоростьМерцания);
        оригинал.intensity = исходнаяЯркость * (1 - силаМерцания * шум);
    }

    /// <summary>
    /// Включает свет
    /// </summary>
    public void Включить() => оригинал.enabled = да;

    /// <summary>
    /// Выключает свет
    /// </summary>
    public void Выключить() => оригинал.enabled = нет;

    /// <summary>
    /// Выключает свет, если он горит, и включает, если не горит
    /// </summary>
    public void Переключить() => оригинал.enabled = !оригинал.enabled;
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Свет2D))]
internal class Свет2DEditor : RunityEditor<Свет2D>
{
    static UniversalRenderPipelineAsset проверенный;
    static Camera камераПроверки;
    static string состояние;
    static double следующаяПроверка;

    static string СостояниеRenderer()
    {
        if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset urp)
            return "Для 2D-света нужен URP с 2D Renderer.";
        Camera камера = Camera.main;
        if (проверенный == urp && камераПроверки == камера && EditorApplication.timeSinceStartup < следующаяПроверка)
            return состояние;
        проверенный = urp;
        камераПроверки = камера;
        следующаяПроверка = EditorApplication.timeSinceStartup + 1;
        var список = urp.rendererDataList;
        bool есть = false;
        for (int i = 0; i < список.Length; i++) есть |= список[i] is Renderer2DData;
        if (!есть) return состояние = "В URP нет 2D Renderer. Добавьте его в список отрисовщиков проекта.";
        if (камера == null) return состояние = "2D Renderer есть в URP. Главная камера не назначена, её отрисовщик проверить нельзя.";
        int индекс = -1;
        var данныеКамеры = камера.GetComponent<UniversalAdditionalCameraData>();
        if (данныеКамеры != null)
        {
            using var данные = new SerializedObject(данныеКамеры);
            var свойство = данные.FindProperty("m_RendererIndex");
            if (свойство != null) индекс = свойство.intValue;
        }
        if (индекс < 0)
        {
            using var данные = new SerializedObject(urp);
            var свойство = данные.FindProperty("m_DefaultRendererIndex");
            if (свойство == null) return состояние = "2D Renderer есть в URP. Проверьте отрисовщик главной камеры.";
            индекс = свойство.intValue;
        }
        if (индекс >= список.Length || !(список[индекс] is Renderer2DData))
            return состояние = "2D Renderer есть в URP, но главная камера использует другой отрисовщик.";
        return состояние = null;
    }

    protected override void Отрисовать()
    {
        string состояние = СостояниеRenderer();
        if (состояние != null) Текст(состояние, MessageType.Info);
        EnumField("Тип", x => x.тип, (component, value) => component.тип = value);
        Синхрополе("Цвет", x => x.цвет, (t, v) => EditorGUILayout.ColorField(t, v));
        Синхрополе("Яркость", x => x.яркость, (t, v) => EditorGUILayout.FloatField(t, v));
        ОсновноеЕсли(true, nameof(Свет2D.радиус), nameof(Свет2D.внутреннийРадиус), nameof(Свет2D.угол), nameof(Свет2D.тени));
        if (ЕстьВыбранный(x => x.тип == ТипСвета2D.ИзТочки))
        {
            СинхрополеДля(x => x.тип == ТипСвета2D.ИзТочки, "Радиус (м)", x => x.радиус, (t, v) => EditorGUILayout.FloatField(t, v));
            СинхрополеДля(x => x.тип == ТипСвета2D.ИзТочки, "Внутренний радиус (м)", x => x.внутреннийРадиус, (t, v) => EditorGUILayout.FloatField(t, v));
            СинхрополеДля(x => x.тип == ТипСвета2D.ИзТочки, "Угол (°)", x => x.угол, (t, v) => EditorGUILayout.Slider(t, v, 1, 360));
        }
        if (ЕстьВыбранный(x => x.тип != ТипСвета2D.Глобальный))
        {
            СинхрополеДля(x => x.тип != ТипСвета2D.Глобальный, "Мягкость", x => x.мягкость, (t, v) => EditorGUILayout.Slider(t, v, 0, 1));
            СинхрополеДля(x => x.тип != ТипСвета2D.Глобальный, "Тени", x => x.тени, (t, v) => EditorGUILayout.Toggle(t, v));
        }
        Пробел();
        Поле("Мерцание", x => x.мерцание, (t, v) => EditorGUILayout.Toggle(t, v));
        if (ЕстьВыбранный(x => x.мерцание))
        {
            ПолеДля(x => x.мерцание, "Сила мерцания", x => x.силаМерцания, (t, v) => EditorGUILayout.Slider(t, v, 0, 1));
            ПолеДля(x => x.мерцание, "Скорость мерцания", x => x.скоростьМерцания, (t, v) => EditorGUILayout.FloatField(t, v));
        }
        Отметить(nameof(Свет2D.радиус), nameof(Свет2D.внутреннийРадиус), nameof(Свет2D.угол), nameof(Свет2D.мягкость), nameof(Свет2D.тени),
            nameof(Свет2D.силаМерцания), nameof(Свет2D.скоростьМерцания));
    }
}
#endif
