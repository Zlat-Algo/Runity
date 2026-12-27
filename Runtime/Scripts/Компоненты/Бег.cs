#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Объект ускоряется, пока игрок держит клавишу ускорения
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-100)]
[AddComponentMenu("  Runity/Персонажи/Бег", 103)]
public class Бег : RunityComponent
{
    IУправляемаяСкорость движение;
    bool бежит;

    void НайтиДвижение()
    {
        IУправляемаяСкорость прежнее = движение;
        движение = null;
        foreach (MonoBehaviour компонент in GetComponents<MonoBehaviour>())
        {
            if (компонент != this && компонент is IУправляемаяСкорость найденное)
            {
                движение = найденное;
                break;
            }
        }
        оригинальныйКомпонент = движение as Component;
        if (бежит && !ReferenceEquals(прежнее, движение) && прежнее != null &&
            !(прежнее is UnityEngine.Object объект && объект == null))
            прежнее.УдалитьДобавку(this);
    }

    void Awake() => НайтиДвижение();
    void OnValidate() => НайтиДвижение();

    /// <summary>Передвижение, если оно наследуется от Передвижение.</summary>
    public Передвижение оригинал => движение as Передвижение;

    /// <summary>
    /// На сколько увеличивается скорость при беге
    /// </summary>
    [SerializeField]
    Дробное _увеличениеСкорости = 2;

    public Дробное увеличениеСкорости { get => _увеличениеСкорости; set => _увеличениеСкорости = value; }

    [SerializeField]
    События _приНачалеБега;

    /// <summary>
    /// Срабатывает, когда игрок зажал клавишу ускорения
    /// </summary>
    public События приНачалеБега => _приНачалеБега;

    [SerializeField]
    События _приКонцеБега;

    /// <summary>
    /// Срабатывает, когда игрок отпустил клавишу ускорения
    /// </summary>
    public События приКонцеБега => _приКонцеБега;

    void Update()
    {
        if (движение is UnityEngine.Object объект && объект == null) движение = null;
        if (движение == null) НайтиДвижение();
        bool сейчас = движение != null && Time.timeScale > 0 && Управление.игрокУправляет && Управление.ускорениеУдерживается;
        if (сейчас)
        {
            движение.УстановитьДобавку(this, увеличениеСкорости);
            if (!бежит)
            {
                бежит = true;
                _приНачалеБега.ВызватьИз(this, "приНачалеБега");
            }
        }
        else Перестать();
    }

    void Перестать()
    {
        if (!бежит) return;
        бежит = false;
        if (движение != null && !(движение is UnityEngine.Object объект && объект == null))
            движение.УдалитьДобавку(this);
        _приКонцеБега.ВызватьИз(this, "приКонцеБега");
    }

    protected override void OnEnable() { }
    protected override void OnDisable() => Перестать();
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Бег))]
internal class БегEditor : RunityEditor<Бег>
{
    protected override void Отрисовать()
    {

        if (!System.Array.Exists(компонент.GetComponents<MonoBehaviour>(), c => c is IУправляемаяСкорость))
            Текст("Бегу нужен компонент управляемого движения. Добавьте Персонаж, Передвижение или Машину.", MessageType.Warning);

        ПредупреждениеПроУправление();

        Поле("Добавка к скорости (м/с)", x => x.увеличениеСкорости,
            (title, value) => EditorGUILayout.FloatField(title, value));

        Пробел();

        НачатьСобытия();
        ОтобразитьСобытие("При начале бега", "_приНачалеБега");
        ОтобразитьСобытие("При конце бега", "_приКонцеБега");
        ЗакончитьСобытия();
    }
}
#endif
