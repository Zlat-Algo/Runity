using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Аптечка: лечит того, кто в неё вошёл, если его здоровье неполное, потом прячется и через паузу появляется снова.
/// Если игрок с полным здоровьем пробежал мимо, аптечка не тратится. Нужен коллайдер-триггер
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/ Механики/ Бой/Аптечка")]
public class Аптечка : RunityComponent
{
    protected override void OnEnable() { }
    protected override void OnDisable() { }

    [SerializeField] Число _лечение = 3;
    /// <summary>
    /// Сколько здоровья прибавляет
    /// </summary>
    public Число лечение { get => _лечение; set => _лечение = value; }

    [SerializeField] Дробное _пауза = 5;
    /// <summary>
    /// Через сколько секунд аптечка появляется снова. 0 - аптечка одноразовая и после лечения удаляется
    /// </summary>
    public Дробное пауза { get => _пауза; set => _пауза = Mathf.Max(0, value); }

    [SerializeField] Теги _теги = new Теги("Player");
    /// <summary>
    /// Кого лечит. По умолчанию - игрока
    /// </summary>
    public Теги теги => _теги;

    [SerializeField, КтоКоснулся("Кого вылечили")] События _приЛечении;
    /// <summary>
    /// Срабатывает, когда аптечка кого-то вылечила (например, для звука)
    /// </summary>
    public События приЛечении => _приЛечении;

    [SerializeField] События _приПоявлении;
    /// <summary>
    /// Срабатывает, когда аптечка появилась снова после паузы
    /// </summary>
    public События приПоявлении => _приПоявлении;

    /// <summary>
    /// Даёт "да", пока аптечка спрятана и ждёт
    /// </summary>
    public Флажок ждёт => готоваВ > Time.time;

    float готоваВ;
    readonly List<Renderer> спрятанные = new List<Renderer>();
    readonly List<Здоровье> внутри = new List<Здоровье>();

    void Reset()
    {
        if (TryGetComponent(out Collider коллайдер)) коллайдер.isTrigger = true;
        if (TryGetComponent(out Collider2D коллайдер2D)) коллайдер2D.isTrigger = true;
    }

    void OnTriggerEnter(Collider другой) => Вошёл(ПоискОбъектов.Владелец(другой));
    void OnTriggerExit(Collider другой) => Вышел(ПоискОбъектов.Владелец(другой));
    void OnTriggerEnter2D(Collider2D другой) => Вошёл(ПоискОбъектов.Владелец(другой));
    void OnTriggerExit2D(Collider2D другой) => Вышел(ПоискОбъектов.Владелец(другой));

    void Вошёл(GameObject кто)
    {
        if (кто == null || !_теги.Подходит(кто)) return;
        Здоровье здоровье = кто.GetComponentInParent<Здоровье>();
        if (здоровье != null && !внутри.Contains(здоровье)) внутри.Add(здоровье);
    }

    void Вышел(GameObject кто)
    {
        if (кто == null) return;
        Здоровье здоровье = кто.GetComponentInParent<Здоровье>();
        if (здоровье != null) внутри.Remove(здоровье);
    }

    void Update()
    {
        if (спрятанные.Count > 0 && !ждёт)
        {
            foreach (Renderer отрисовщик in спрятанные) if (отрисовщик != null) отрисовщик.enabled = true;
            спрятанные.Clear();
            _приПоявлении.Вызвать();
        }
        if (ждёт || !enabled) return;
        внутри.RemoveAll(з => з == null || !з.isActiveAndEnabled);
        // Лечит первого, кому лечение нужно. Кто стоит внутри с полным здоровьем, аптечку не тратит
        Здоровье кому = внутри.Find(з => з.текущее < з.максимальное);
        if (кому == null) return;
        кому.Вылечить(_лечение);
        _приЛечении.Вызвать(кому.gameObject);
        if ((float)_пауза <= 0)
        {
            Удалить(gameObject);
            return;
        }
        готоваВ = Time.time + (float)_пауза;
        foreach (Renderer отрисовщик in GetComponentsInChildren<Renderer>())
            if (отрисовщик.enabled) { отрисовщик.enabled = false; спрятанные.Add(отрисовщик); }
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Аптечка))]
internal class АптечкаEditor : RunityEditor<Аптечка>
{
    protected override void Отрисовать()
    {
        Текст("Лечит вошедшего, если его здоровье неполное, прячется и через паузу появляется снова");

        if (компонент.GetComponent<Collider>() == null && компонент.GetComponent<Collider2D>() == null)
            Текст("Добавьте коллайдер и включите у него «Триггер»", MessageType.Warning);

        Пробел();

        Поле("Лечение", x => x.лечение, (title, value) => EditorGUILayout.IntField(title, value));
        Поле("Пауза (0 - одноразовая)", x => x.пауза, (title, value) => EditorGUILayout.FloatField(title, value));
        ОтобразитьТеги("Кого лечит", "_теги");

        Пробел();

        НачатьСобытия();
        ОтобразитьСобытие("При лечении", "_приЛечении");
        ОтобразитьСобытие("При появлении", "_приПоявлении");
        ЗакончитьСобытия();
    }
}
#endif
