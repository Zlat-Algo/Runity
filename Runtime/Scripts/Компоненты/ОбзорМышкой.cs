#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Вид от первого лица: мышка поворачивает объект влево-вправо, а камеру вверх-вниз
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Камера/Обзор мышкой", 302)]
public class ОбзорМышкой : RunityComponent
{
    protected override void OnEnable()
    {
        if (спрятатьКурсор) Мышка.режим = РежимМышки.Отключенная;
    }
    protected override void OnDisable()
    {
        if (спрятатьКурсор) Мышка.режим = РежимМышки.Свободная;
    }

    [SerializeField] Transform _камера;
    /// <summary>
    /// Что наклоняется вверх-вниз. Обычно это камера внутри игрока
    /// </summary>
    [Обязательное]
    public Transform камера { get => _камера; set => _камера = value; }

    [SerializeField] Дробное _чувствительность = 0.1;
    /// <summary>
    /// Насколько быстро поворачивается взгляд
    /// </summary>
    public Дробное чувствительность { get => _чувствительность; set => _чувствительность = value; }

    [SerializeField] Дробное _предельныйНаклон = 85;
    /// <summary>
    /// На сколько градусов можно посмотреть вверх или вниз
    /// </summary>
    public Дробное предельныйНаклон { get => _предельныйНаклон; set => _предельныйНаклон = value; }

    [SerializeField] Флажок _спрятатьКурсор = да;
    /// <summary>
    /// Если "да", то курсор исчезнет и не будет выходить за окно игры
    /// </summary>
    public Флажок спрятатьКурсор { get => _спрятатьКурсор; set => _спрятатьКурсор = value; }

    float наклон;

    // Начинаем с того наклона, который у камеры уже есть, иначе при первом движении мыши она рывком выпрямится
    void Start()
    {
        if (камера != null) наклон = Mathf.DeltaAngle(0, камера.localEulerAngles.x);
    }

    static bool НадИнтерфейсом() => UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();

    void Update()
    {
        // На паузе и во время разговора камера не крутится, а мышка нужна для кнопок
        if (!Управление.игрокУправляет) return;
        if (спрятатьКурсор && Мышка.режим != РежимМышки.Отключенная)
        {
            // Курсор мог освободиться, например, клавишей Escape в редакторе. Щелчок прячет его снова
            if (Управление.ЛКМНажата && !НадИнтерфейсом()) Мышка.режим = РежимМышки.Отключенная;
            return;
        }

        Направление2D смещение = Мышка.смещение;

        transform.Rotate(Vector3.up, смещение.x * чувствительность);

        if (камера != null)
        {
            наклон = Математика.Ограничить(наклон - смещение.y * чувствительность, -предельныйНаклон, предельныйНаклон);
            камера.localEulerAngles = new Vector3(наклон, 0, 0);
        }
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(ОбзорМышкой))]
internal class ОбзорМышкойEditor : RunityEditor<ОбзорМышкой>
{
    protected override void Отрисовать()
    {

        if (ЕстьВыбранный(x => x.камера == null))
            Текст("Назначьте дочернюю камеру для вертикального поворота.", MessageType.Info);
        if (ЕстьВыбранный(x => x.GetComponent<КамераВокругИгрока>() != null ||
            (x.камера != null && x.камера.GetComponent<КамераВокругИгрока>() != null)))
            Текст("Обзор мышью и Камера вокруг игрока могут одновременно менять поворот. Оставьте один способ управления камерой.", MessageType.Warning);
        Поле("Камера", x => x.камера,
            (title, value) => ПолеОбъекта<Transform>(title, value, true));

        Поле("Чувствительность мыши", x => x.чувствительность,
            (title, value) => EditorGUILayout.FloatField(title, value));

        Поле("Предельный наклон (°)", x => x.предельныйНаклон,
            (title, value) => EditorGUILayout.FloatField(title, value));

        Поле("Спрятать курсор", x => x.спрятатьКурсор,
            (title, value) => EditorGUILayout.Toggle(title, value));
    }
}
#endif
