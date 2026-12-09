using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Место, куда кладут перетаскиваемые объекты (Перетаскивание): отпущенный рядом объект встаёт ровно в слот.
/// В слоте помещается один объект. Можно указать правильный объект - для головоломок «расставь по местам».
/// Чтобы узнать, что все слоты заполнены, подключите «При заполнении» к Счётчику с целью
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/ Механики/Слот")]
public class Слот : RunityComponent
{
    protected override void OnEnable() => все.Add(this);
    protected override void OnDisable() => все.Remove(this);

    [SerializeField] Дробное _радиусЗахвата = 0.75;
    /// <summary>
    /// Насколько близко к слоту нужно отпустить объект, чтобы он встал в слот
    /// </summary>
    public Дробное радиусЗахвата { get => _радиусЗахвата; set => _радиусЗахвата = value; }

    [SerializeField] GameObject _правильный;
    /// <summary>
    /// Какой объект должен оказаться в этом слоте. Если пусто - подходит любой
    /// </summary>
    public GameObject правильный { get => _правильный; set => _правильный = value; }

    [SerializeField] Флажок _толькоПравильный = нет;
    /// <summary>
    /// Если "да", неправильный объект в слот не встанет и вернётся туда, откуда его взяли
    /// </summary>
    public Флажок толькоПравильный { get => _толькоПравильный; set => _толькоПравильный = value; }

    [SerializeField] События _приЗаполнении;
    /// <summary>
    /// Срабатывает, когда в слот положили объект
    /// </summary>
    public События приЗаполнении => _приЗаполнении;

    [SerializeField] События _приПравильном;
    /// <summary>
    /// Срабатывает, когда в слот положили правильный объект
    /// </summary>
    public События приПравильном => _приПравильном;

    [SerializeField] События _приОсвобождении;
    /// <summary>
    /// Срабатывает, когда объект забрали из слота
    /// </summary>
    public События приОсвобождении => _приОсвобождении;

    /// <summary>
    /// Что сейчас лежит в слоте
    /// </summary>
    public GameObject содержимое { get; private set; }

    /// <summary>
    /// Даёт "да", если в слоте что-то лежит
    /// </summary>
    public Флажок занят => содержимое != null;

    /// <summary>
    /// Даёт "да", если в слоте лежит правильный объект (или подходит любой, и слот занят)
    /// </summary>
    public Флажок правильно => содержимое != null && (_правильный == null || содержимое == _правильный);

    static readonly List<Слот> все = new List<Слот>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Сбросить() => все.Clear();

    // Ближайший слот, куда можно положить этот объект
    internal static Слот Подходящий(GameObject объект, Vector3 где)
    {
        Слот лучший = null;
        float ближе = float.MaxValue;
        foreach (Слот слот in все)
        {
            if (слот == null || (слот.занят && слот.содержимое != объект)) continue;
            if (слот._толькоПравильный && слот._правильный != null && слот._правильный != объект) continue;
            float расстояние = Vector3.Distance(слот.transform.position, где);
            if (расстояние > слот._радиусЗахвата || расстояние >= ближе) continue;
            ближе = расстояние;
            лучший = слот;
        }
        return лучший;
    }

    // Объект отпустили у слота, который принимает только другой объект
    internal static bool Отказал(GameObject объект, Vector3 где) => все.Exists(слот => слот != null && слот._толькоПравильный
        && слот._правильный != null && слот._правильный != объект && Vector3.Distance(слот.transform.position, где) <= слот._радиусЗахвата);

    internal static void Освободить(GameObject объект)
    {
        foreach (Слот слот in все)
        {
            if (слот == null || слот.содержимое != объект) continue;
            слот.содержимое = null;
            слот._приОсвобождении.Вызвать();
        }
    }

    internal void Положить(GameObject объект)
    {
        if (содержимое == объект) return;
        содержимое = объект;
        _приЗаполнении.Вызвать();
        if (правильно) _приПравильном.Вызвать();
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.4f, 0.8f, 1, 0.6f);
        Gizmos.DrawWireSphere(transform.position, _радиусЗахвата);
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Слот))]
internal class СлотEditor : RunityEditor<Слот>
{
    protected override void Отрисовать()
    {
        Текст("Сюда кладут объекты с Перетаскиванием: отпущенный рядом объект встаёт ровно в слот");

        Пробел();

        Поле("Радиус захвата", x => x.радиусЗахвата, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Правильный объект", x => x.правильный, (title, value) => ПолеОбъекта<GameObject>(title, value, true));
        if (компонент.правильный != null)
            Поле("Только правильный", x => x.толькоПравильный, (title, value) => EditorGUILayout.Toggle(title, value));

        Пробел();

        НачатьСобытия();
        ОтобразитьСобытие("При заполнении", "_приЗаполнении");
        if (компонент.правильный != null) ОтобразитьСобытие("При правильном", "_приПравильном");
        ОтобразитьСобытие("При освобождении", "_приОсвобождении");
        ЗакончитьСобытия();
    }
}
#endif
