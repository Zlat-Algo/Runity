#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Какой формы свет
/// </summary>
public enum ТипСвета
{
    /// <summary>Светит во все стороны из одной точки, как лампочка</summary>
    ИзТочки,
    /// <summary>Светит на всю сцену в одну сторону, как солнце</summary>
    Направленный,
    /// <summary>Светит конусом в одну сторону, как фонарик</summary>
    Конус,
    /// <summary>Старое название света «Из точки»</summary>
    [System.Obsolete("Теперь называется ИзТочки")] Точечный = ИзТочки,
    /// <summary>Старое название света «Конус»</summary>
    [System.Obsolete("Теперь называется Конус")] Прожектор = Конус,
}

/// <summary>
/// Источник света в 3D: лампочка, солнце или фонарик. Может мерцать, как факел
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Light))]
[AddComponentMenu("  Runity/Графика/Свет", 603)]
public class Свет : RunityComponent
{
    void Awake() => оригинальныйКомпонент = GetComponent<Light>();
    void OnValidate() => Awake();
    /// <summary>
    /// Оригинальный компонент Unity
    /// </summary>
    public Light оригинал => (Light)оригинальныйКомпонент;

    /// <summary>
    /// Из точки - светит во все стороны, как лампочка. Направленный - светит как солнце на всю сцену. Конус - светит в одну сторону, как фонарик
    /// </summary>
    public ТипСвета тип
    {
        get => оригинал.type switch
        {
            LightType.Directional => ТипСвета.Направленный,
            LightType.Spot => ТипСвета.Конус,
            _ => ТипСвета.ИзТочки
        };
        set => оригинал.type = value switch
        {
            ТипСвета.Направленный => LightType.Directional,
            ТипСвета.Конус => LightType.Spot,
            _ => LightType.Point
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
    /// Как далеко достаёт свет. Не влияет на Направленный свет
    /// </summary>
    public Дробное дальность
    {
        get => оригинал.range;
        set => оригинал.range = value;
    }

    /// <summary>
    /// Ширина конуса в градусах (для света «Конус»)
    /// </summary>
    public Дробное уголКонуса
    {
        get => оригинал.spotAngle;
        set => оригинал.spotAngle = value;
    }

    /// <summary>
    /// Старое название «Угла конуса»
    /// </summary>
    [System.Obsolete("Теперь называется уголКонуса")]
    public Дробное уголПрожектора
    {
        get => оригинал.spotAngle;
        set => оригинал.spotAngle = value;
    }

    /// <summary>
    /// Отбрасывают ли объекты тени от этого света
    /// </summary>
    public Флажок тени
    {
        get => оригинал.shadows != LightShadows.None;
        set => оригинал.shadows = value ? LightShadows.Soft : LightShadows.None;
    }

    [SerializeField] Флажок _мерцание = нет;
    /// <summary>
    /// Если "да", то яркость случайно дрожит, как у костра или старой лампы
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

    /// <summary>
    /// Даёт "да", если свет включён
    /// </summary>
    public Флажок включён => оригинал.enabled;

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
[CustomEditor(typeof(Свет))]
internal class СветEditor : RunityEditor<Свет>
{
    protected override void Отрисовать()
    {
        EnumField("Тип", x => x.тип, (component, value) => component.тип = value);
        Синхрополе("Цвет", x => x.цвет, (t, v) => EditorGUILayout.ColorField(t, v));
        Синхрополе("Яркость", x => x.яркость, (t, v) => EditorGUILayout.FloatField(t, v));
        ОсновноеЕсли(true, nameof(Свет.дальность), nameof(Свет.уголКонуса), nameof(Свет.тени));
        if (ЕстьВыбранный(x => x.тип != ТипСвета.Направленный))
            СинхрополеДля(x => x.тип != ТипСвета.Направленный, "Дальность (м)", x => x.дальность, (t, v) => EditorGUILayout.FloatField(t, v));
        if (ЕстьВыбранный(x => x.тип == ТипСвета.Конус))
            СинхрополеДля(x => x.тип == ТипСвета.Конус, "Ширина конуса (°)", x => x.уголКонуса, (t, v) => EditorGUILayout.Slider(t, v, 1, 179));
        Синхрополе("Тени", x => x.тени, (t, v) => EditorGUILayout.Toggle(t, v));
        Пробел();
        Поле("Мерцание", x => x.мерцание, (t, v) => EditorGUILayout.Toggle(t, v));
        if (ЕстьВыбранный(x => x.мерцание))
        {
            ПолеДля(x => x.мерцание, "Сила мерцания", x => x.силаМерцания, (t, v) => EditorGUILayout.Slider(t, v, 0, 1));
            ПолеДля(x => x.мерцание, "Скорость мерцания", x => x.скоростьМерцания, (t, v) => EditorGUILayout.FloatField(t, v));
        }
        Отметить(nameof(Свет.уголКонуса), nameof(Свет.дальность), nameof(Свет.силаМерцания), nameof(Свет.скоростьМерцания));
    }
}
#endif
