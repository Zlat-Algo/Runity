#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Предмет на сцене: кладёт себя в Инвентарь того, кто его коснулся
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Инвентарь/Подбираемое", 1701)]
public class Подбираемое : RunityComponent
{
    protected override void OnEnable() { }
    protected override void OnDisable() { }

    [SerializeField] Теги _теги = new Теги();
    /// <summary>
    /// Кто может подобрать. Если теги не выбраны - любой, у кого есть Инвентарь
    /// </summary>
    public Теги теги { get => _теги; set => _теги = value ?? new Теги(); }

    // Новое подбираемое подбирает только игрок
    void Reset() => _теги = new Теги("Player");

    [SerializeField] Вещь _вещь;
    /// <summary>
    /// Какая вещь попадёт в Инвентарь
    /// </summary>
    public Вещь вещь { get => _вещь; set => _вещь = value; }

    [SerializeField] Строка _название = "Монета";
    /// <summary>
    /// Под каким названием предмет попадёт в Инвентарь, если Вещь не указана
    /// </summary>
    public Строка название { get => _название; set => _название = value; }

    [SerializeField] Число _количество = 1;
    /// <summary>
    /// Сколько предметов получит игрок
    /// </summary>
    public Число количество { get => _количество; set => _количество = value; }

    [SerializeField] Флажок _удалитьПослеПодбора = да;
    /// <summary>
    /// Если "да", то предмет исчезнет со сцены, когда его подберут целиком
    /// </summary>
    public Флажок удалитьПослеПодбора { get => _удалитьПослеПодбора; set => _удалитьПослеПодбора = value; }

    [SerializeField, КтоКоснулся("Тот, кто подобрал")] События _приПодборе;
    /// <summary>
    /// Срабатывает, когда предмет подобрали
    /// </summary>
    public События приПодборе => _приПодборе;

    [SerializeField] События _приНехваткеМеста;
    /// <summary>
    /// Срабатывает, когда в инвентаре не нашлось места для предмета
    /// </summary>
    public События приНехваткеМеста => _приНехваткеМеста;

    bool подобран;

    void Подобрать(GameObject кто)
    {
        if (подобран || !_теги.Подходит(кто)) return;

        Инвентарь инвентарь = кто.GetComponentInParent<Инвентарь>();
        if (инвентарь == null) return;

        int осталось = вещь != null ? инвентарь.Добавить(вещь, количество) : инвентарь.Добавить(название, количество);

        if (осталось == (int)количество)
        {
            _приНехваткеМеста.ВызватьИз(this, "приНехваткеМеста");
            return;
        }

        _приПодборе.ВызватьИз(this, "приПодборе", кто);

        if (осталось > 0)
        {
            // Поместилась только часть: остаток ждёт на сцене
            количество = осталось;
            _приНехваткеМеста.ВызватьИз(this, "приНехваткеМеста");
            return;
        }

        if (удалитьПослеПодбора)
        {
            подобран = да;
            Удалить(gameObject);
        }
    }

    // Unity присылает касания и выключенным компонентам: выключенный предмет не подбирается
    void OnTriggerEnter2D(Collider2D collider) { if (enabled) Подобрать(ПоискОбъектов.Владелец(collider)); }
    void OnCollisionEnter2D(Collision2D collision) { if (enabled) Подобрать(ПоискОбъектов.Владелец(collision.collider)); }
    void OnTriggerEnter(Collider other) { if (enabled) Подобрать(ПоискОбъектов.Владелец(other)); }
    void OnCollisionEnter(Collision collision) { if (enabled) Подобрать(ПоискОбъектов.Владелец(collision.collider)); }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Подбираемое))]
internal class ПодбираемоеEditor : RunityEditor<Подбираемое>
{
    protected override void Отрисовать()
    {

        Поле("Вещь", x => x.вещь,
            (title, value) => ВещьDrawer.Выбрать(title, value));

        if (ЕстьВыбранный(x => x.вещь == null))
        {
            ПолеДля(x => x.вещь == null, "Название", x => x.название,
                (title, value) => EditorGUILayout.TextField(title, value));
        }

        Отметить(nameof(Подбираемое.название));
        Поле("Количество", x => x.количество,
            (title, value) => EditorGUILayout.IntField(title, value));

        Поле("Удалить после подбора", x => x.удалитьПослеПодбора,
            (title, value) => EditorGUILayout.Toggle(title, value));

        ОтобразитьТеги("Кто подбирает", "_теги");
        if (ЕстьВыбранный(x => x.вещь == null && string.IsNullOrWhiteSpace((string)x.название)))
            Текст("Выберите файл вещи или укажите её название.", MessageType.Warning);

        Пробел();

        НачатьСобытия();
        ОтобразитьСобытие("При подборе", "_приПодборе");
        ОтобразитьСобытие("При нехватке места", "_приНехваткеМеста");
        ЗакончитьСобытия();
    }
}
#endif
