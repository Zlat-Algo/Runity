#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Объект ускоряется, пока игрок держит клавишу ускорения
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-100)]
[AddComponentMenu("  Runity/Персонажи/Бег", 103)]
public class Бег : RunityComponent
{
    [SerializeField] MonoBehaviour _движение;
    IУправляемаяСкорость движение;
    bool бежит;
    readonly List<MonoBehaviour> компоненты = new();

    void НайтиДвижение()
    {
        IУправляемаяСкорость прежнее = движение;
        IУправляемаяСкорость найденное = null;
        if (_движение != null)
        {
            if (_движение != this && _движение.gameObject == gameObject)
                найденное = _движение as IУправляемаяСкорость;
        }
        else
        {
            GetComponents(компоненты);
            foreach (MonoBehaviour компонент in компоненты)
            {
                if (компонент == this || !(компонент is IУправляемаяСкорость кандидат)) continue;
                if (найденное != null) { найденное = null; break; }
                найденное = кандидат;
            }
        }
        движение = найденное;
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
        // Автовыбор пересчитывается и при появлении второго механизма.
        if (_движение == null || движение == null) НайтиДвижение();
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

        var варианты = new List<MonoBehaviour> { null };
        foreach (var c in компонент.GetComponents<MonoBehaviour>())
            if (c != компонент && c is IУправляемаяСкорость) варианты.Add(c);
        if (варианты.Count == 1)
            Текст("Бегу нужен компонент управляемого движения. Добавьте Персонаж, Передвижение или Машину.", MessageType.Warning);
        else if (!serializedObject.isEditingMultipleObjects)
        {
            var поле = serializedObject.FindProperty("_движение");
            var подписи = new List<string> { "Автоматически" };
            for (int i = 1; i < варианты.Count; i++)
                подписи.Add(варианты[i].GetType().Name + " (" + i + ")");
            int индекс = варианты.IndexOf(поле.objectReferenceValue as MonoBehaviour);
            EditorGUI.BeginChangeCheck();
            int выбор = EditorGUILayout.Popup("Механизм движения", Mathf.Max(0, индекс), подписи.ToArray());
            if (EditorGUI.EndChangeCheck())
            {
                поле.objectReferenceValue = варианты[выбор];
                serializedObject.ApplyModifiedProperties();
            }
            if (варианты.Count > 2 && индекс <= 0)
                Текст("Выберите механизм движения. При нескольких механизмах автоматический выбор отключён.", MessageType.Warning);
        }
        else Текст("Выберите механизм движения отдельно для каждого объекта при наличии нескольких механизмов.");

        Текст("Бег добавляет временную скорость выбранному механизму. Исходная скорость сохраняется.");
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
