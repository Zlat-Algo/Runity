using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Что происходит с выбранным объектом
/// </summary>
public enum РежимВыбора { ТолькоСобытия, ВключатьТолькоВыбранный, ПодсвечиватьВыбранный }

/// <summary>
/// Хранит список объектов, из которых выбран один: оружие в руках, ячейка панели быстрого доступа, пункт меню
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Объекты/Выбор", 1602)]
public class Выбор : RunityComponent
{
    protected override void OnEnable() { }
    protected override void OnDisable() { }

    [SerializeField] List<GameObject> _варианты = new List<GameObject>();
    /// <summary>
    /// Объекты, из которых делается выбор
    /// </summary>
    public List<GameObject> варианты => _варианты;

    [SerializeField] Число _номер;
    /// <summary>
    /// Номер выбранного объекта, считая с нуля
    /// </summary>
    [ТекущееСостояние]
    public Число номер
    {
        get => _номер;
        set => Выбрать(value);
    }

    [SerializeField] РежимВыбора _режим = РежимВыбора.ПодсвечиватьВыбранный;
    /// <summary>
    /// Что происходит с выбранным объектом: его можно включать, подсвечивать или только сообщать о выборе событием
    /// </summary>
    public РежимВыбора режим { get => _режим; set { _режим = value; Применить(); } }

    [SerializeField] Цвет _цветВыделения = new Цвет(1, 0.85, 0.3);
    /// <summary>
    /// Каким цветом подсвечивается выбранный объект
    /// </summary>
    public Цвет цветВыделения { get => _цветВыделения; set { _цветВыделения = value; Применить(); } }

    [SerializeField] Флажок _зацикливать = да;
    /// <summary>
    /// Если "да", то после последнего объекта снова выбирается первый
    /// </summary>
    public Флажок зацикливать { get => _зацикливать; set => _зацикливать = value; }

    [SerializeField] Флажок _выбиратьКолесом = нет;
    /// <summary>
    /// Если "да", то выбор меняется прокруткой колёсика мыши
    /// </summary>
    public Флажок выбиратьКолесом { get => _выбиратьКолесом; set => _выбиратьКолесом = value; }

    [SerializeField] Флажок _выбиратьЦифрами = нет;
    /// <summary>
    /// Если "да", то клавиши 1-9 выбирают объект с таким номером
    /// </summary>
    public Флажок выбиратьЦифрами { get => _выбиратьЦифрами; set => _выбиратьЦифрами = value; }

    [SerializeField] События _приСмене;
    /// <summary>
    /// Срабатывает, когда выбран другой объект
    /// </summary>
    public События приСмене => _приСмене;

    /// <summary>
    /// Выбранный объект. Если список пуст, то пусто
    /// </summary>
    public GameObject выбранный => _номер >= 0 && _номер < _варианты.Count ? _варианты[_номер] : null;

    /// <summary>
    /// Сколько объектов в списке
    /// </summary>
    public Число количество => _варианты.Count;

    readonly Dictionary<Object, Color> исходныеЦвета = new Dictionary<Object, Color>();

    [SerializeField] Флажок _случайныйНаСтарте = нет;
    /// <summary>
    /// Если "да", в начале игры выбирается случайный вариант: случайный скин, оружие, погода или точка появления
    /// </summary>
    public Флажок случайныйНаСтарте { get => _случайныйНаСтарте; set => _случайныйНаСтарте = value; }

    /// <summary>
    /// Выбирает случайный вариант
    /// </summary>
    public void ВыбратьСлучайный()
    {
        if (_варианты.Count > 0) Выбрать((Число)UnityEngine.Random.Range(0, _варианты.Count));
    }

    void Start()
    {
        if (случайныйНаСтарте && _варианты.Count > 0) _номер = UnityEngine.Random.Range(0, _варианты.Count);
        Применить();
    }

    void Update()
    {
        if (выбиратьКолесом)
        {
            if (Мышка.прокрутка > 0) ВыбратьПредыдущий();
            else if (Мышка.прокрутка < 0) ВыбратьСледующий();
        }

        if (выбиратьЦифрами)
        {
            for (int i = 0; i < 9; i++)
            {
                if (Управление.КлавишаНажата(Клавиша.Цифра1 + i)) Выбрать(i);
            }
        }
    }

    /// <summary>
    /// Выбирает объект с указанным номером, считая с нуля
    /// </summary>
    public void Выбрать(Число номерОбъекта)
    {
        if (_варианты.Count == 0) return;

        int новый = зацикливать
            ? ((номерОбъекта % _варианты.Count) + _варианты.Count) % _варианты.Count
            : Mathf.Clamp(номерОбъекта, 0, _варианты.Count - 1);

        bool изменился = новый != _номер;
        _номер = новый;
        Применить();
        if (изменился && Application.isPlaying) _приСмене.ВызватьИз(this, "приСмене");
    }

    /// <summary>
    /// Выбирает этот объект, если он есть в списке
    /// </summary>
    public void ВыбратьОбъект(GameObject объект)
    {
        int номерОбъекта = _варианты.IndexOf(объект);
        if (номерОбъекта >= 0) Выбрать(номерОбъекта);
    }

    /// <summary>
    /// Выбирает следующий объект
    /// </summary>
    public void ВыбратьСледующий() => Выбрать(_номер + 1);

    /// <summary>
    /// Выбирает предыдущий объект
    /// </summary>
    public void ВыбратьПредыдущий() => Выбрать(_номер - 1);

    void Применить()
    {
        for (int i = 0; i < _варианты.Count; i++)
        {
            GameObject объект = _варианты[i];
            if (объект == null) continue;

            bool выбран = i == _номер;

            if (режим == РежимВыбора.ВключатьТолькоВыбранный)
            {
                объект.SetActive(выбран);
            }
            else if (режим == РежимВыбора.ПодсвечиватьВыбранный)
            {
                Подсветить(объект, выбран);
            }
        }
    }

    void Подсветить(GameObject объект, bool выбран)
    {
        if (объект.TryGetComponent(out ЯчейкаИнвентаря ячейка))
        {
            ячейка.выделена = выбран;
            return;
        }

        if (объект.TryGetComponent(out Graphic графика)) графика.color = ЦветДля(графика, графика.color, выбран);
        else if (объект.TryGetComponent(out SpriteRenderer спрайт)) спрайт.color = ЦветДля(спрайт, спрайт.color, выбран);
    }

    Color ЦветДля(Object что, Color сейчас, bool выбран)
    {
        if (!исходныеЦвета.TryGetValue(что, out Color исходный))
        {
            исходный = сейчас;
            исходныеЦвета[что] = исходный;
        }
        return выбран ? (Color)цветВыделения : исходный;
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Выбор))]
internal class ВыборEditor : RunityEditor<Выбор>
{
    protected override void Отрисовать()
    {

        serializedObject.Update();
        Отметить("варианты");
        if (targets.Length == 1) ОтобразитьСвойство("Варианты", "_варианты");
        else Текст("Список вариантов редактируется по одному объекту.", MessageType.Info);
        serializedObject.ApplyModifiedProperties();

        int максимум = System.Linq.Enumerable.Min(components, x => (int)x.количество) - 1;
        if (максимум >= 0)
            Поле("Номер", x => x.номер, (title, value) => EditorGUILayout.IntSlider(title, value, 0, максимум));
        else
            Текст("Добавьте варианты, чтобы выбрать номер.", MessageType.Info);

        Поле("Случайный на старте", x => x.случайныйНаСтарте,
            (title, value) => EditorGUILayout.Toggle(title, value));

        ОсновноеЕсли(true, nameof(Выбор.зацикливать), nameof(Выбор.выбиратьКолесом), nameof(Выбор.выбиратьЦифрами), nameof(Выбор.цветВыделения));
        Поле("Режим", x => x.режим,
            (title, value) => (РежимВыбора)EditorGUILayout.EnumPopup(title, value));

        if (ЕстьВыбранный(x => x.режим == РежимВыбора.ПодсвечиватьВыбранный))
        {
            ПолеДля(x => x.режим == РежимВыбора.ПодсвечиватьВыбранный, "Цвет выделения", x => x.цветВыделения,
                (title, value) => EditorGUILayout.ColorField(title, value));
        }

        Пробел();

        Поле("Зацикливать", x => x.зацикливать,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Поле("Выбирать колесом", x => x.выбиратьКолесом,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Поле("Выбирать цифрами", x => x.выбиратьЦифрами,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Пробел();

        НачатьГоризонтальнуюГруппу();
        Кнопка("Предыдущий", x => x.ВыбратьПредыдущий());
        Кнопка("Следующий", x => x.ВыбратьСледующий());
        ЗакончитьГоризонтальнуюГруппу();

        Пробел();

        НачатьСобытия();
        ОтобразитьСобытие("При смене", "_приСмене");
        ЗакончитьСобытия();
    }
}
#endif
