using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Зона, которая ранит или лечит того, кто в ней стоит: лава, ядовитое болото, костёр, целебный родник.
/// Кто зашёл в зону, сообщает компонент Касание. Урон идёт, пока стоишь в зоне, а лечение - пока здоровье не станет полным
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Касание))]
[AddComponentMenu("  Runity/Бой и здоровье/Зона здоровья", 1402)]
public class ЗонаЗдоровья : RunityComponent
{
    protected override void OnEnable() { }
    protected override void OnDisable() => таймеры.Clear();

    [SerializeField] Число _изменение = -1;
    /// <summary>
    /// Сколько здоровья добавлять за раз. Если меньше нуля, зона ранит
    /// </summary>
    public Число изменение { get => _изменение; set => _изменение = value; }

    [SerializeField] Дробное _интервал = 0.5f;
    /// <summary>
    /// Через сколько секунд повторять урон или лечение
    /// </summary>
    public Дробное интервал { get => _интервал; set => _интервал = value; }

    [SerializeField] Дробное _задержка = 0;
    /// <summary>
    /// Через сколько секунд после входа в зону срабатывает первый раз. 0 - сразу
    /// </summary>
    public Дробное задержка { get => _задержка; set => _задержка = value; }

    /// <summary>
    /// Здоровье того, на кого зона подействовала последней. Пусто, если ни на кого
    /// </summary>
    public Здоровье цель { get; private set; }

    /// <summary>
    /// На скольких зона действует прямо сейчас
    /// </summary>
    public Число сколькоЦелей => таймеры.Count;

    Касание касание;
    // У каждого, кто стоит в зоне, свой отсчёт до следующего урона или лечения
    readonly Dictionary<Здоровье, float> таймеры = new Dictionary<Здоровье, float>();
    readonly HashSet<Здоровье> внутри = new HashSet<Здоровье>();
    readonly List<Здоровье> ушедшие = new List<Здоровье>();

    void Awake() => касание = GetComponent<Касание>();

    void Update()
    {
        // Касание на паузе (например, спрятанная ловушка) не действует
        if (касание.отдыхает) return;
        внутри.Clear();
        foreach (GameObject объект in касание.объектыВнутри)
        {
            if (объект == null) continue;
            Здоровье здоровье = объект.GetComponentInParent<Здоровье>();
            if (здоровье != null) внутри.Add(здоровье);
        }

        // Кто вышел из зоны или умер (лечение - кого вылечили полностью), больше не получает урон или лечение
        ушедшие.Clear();
        foreach (Здоровье здоровье in таймеры.Keys)
            if (здоровье == null || !внутри.Contains(здоровье)) ушедшие.Add(здоровье);
        foreach (Здоровье здоровье in ушедшие) таймеры.Remove(здоровье);

        // Пока игрок разговаривает, его не ранят
        if (изменение < 0 && ОкноДиалога.разговорМешаетУправлению) return;

        foreach (Здоровье здоровье in внутри)
        {
            if (изменение > 0 && здоровье.текущее >= здоровье.максимальное) { таймеры.Remove(здоровье); continue; }
            if (!таймеры.TryGetValue(здоровье, out float осталось)) осталось = задержка;
            осталось -= Время.времяСПрошлогоКадра;
            if (осталось <= 0)
            {
                Изменить(здоровье);
                осталось = Mathf.Max(0.01f, интервал);
            }
            if (здоровье != null) таймеры[здоровье] = осталось;
        }
    }

    void Изменить(Здоровье здоровье)
    {
        цель = здоровье;
        if (изменение < 0) здоровье.ПолучитьУрон(-(int)изменение);
        else здоровье.Вылечить(изменение);
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(ЗонаЗдоровья))]
internal class ЗонаЗдоровьяEditor : RunityEditor<ЗонаЗдоровья>
{
    protected override void Отрисовать()
    {
        Текст(компонент.изменение < 0 ? "Эта зона ранит того, кто в ней стоит" : "Эта зона лечит того, кто в ней стоит, пока здоровье не станет полным");

        Пробел();

        Поле("Изменение здоровья (− урон, + лечение)", x => x.изменение, (title, value) => EditorGUILayout.IntField(title, value));
        Поле("Интервал", x => x.интервал, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Задержка (с)", x => x.задержка, (title, value) => EditorGUILayout.FloatField(title, value));
        if (ЕстьВыбранный(x => (float)x.интервал <= 0))
            Текст("Нулевой интервал ограничен 0,01 с при выполнении. Укажите интервал между изменениями здоровья.", MessageType.Warning);
    }
}
#endif
