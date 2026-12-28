#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

/// <summary>
/// Проигрывает Кадровую анимацию на Спрайтере или картинке интерфейса на этом объекте
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Анимация/Проигрыватель кадров", 702)]
public class ПроигрывательКадров : RunityComponent
{
    SpriteRenderer отрисовщик;
    Image картинка;
    Sprite исходныйСпрайт, исходнаяКартинка;
    bool запомненыСпрайты;

    protected override void OnEnable()
    {
        отрисовщик = GetComponent<SpriteRenderer>();
        картинка = GetComponent<Image>();
        исходныйСпрайт = отрисовщик != null ? отрисовщик.sprite : null;
        исходнаяКартинка = картинка != null ? картинка.sprite : null;
        запомненыСпрайты = true;
        if (играетНаСтарте) Запустить();
        else ПоказатьКадр(0);
    }

    protected override void OnDisable()
    {
        if (!запомненыСпрайты) return;
        if (отрисовщик != null) отрисовщик.sprite = исходныйСпрайт;
        if (картинка != null) картинка.sprite = исходнаяКартинка;
        запомненыСпрайты = false;
    }

    [SerializeField, FormerlySerializedAs("clip")] КадроваяАнимация _анимация;
    /// <summary>
    /// Какая анимация проигрывается. При смене новая анимация запускается сначала
    /// </summary>
    public КадроваяАнимация анимация
    {
        get => _анимация;
        set
        {
            if (_анимация == value) return;

            _анимация = value;
            if (Application.isPlaying) Запустить();
        }
    }

    [SerializeField, FormerlySerializedAs("playOnEnable")] Флажок _играетНаСтарте = да;
    /// <summary>
    /// Если "да", то анимация запускается при появлении объекта
    /// </summary>
    public Флажок играетНаСтарте { get => _играетНаСтарте; set => _играетНаСтарте = value; }

    [SerializeField] Дробное _скорость = 1;
    /// <summary>
    /// Скорость проигрывания: 1 - обычная, 2 - в два раза быстрее
    /// </summary>
    public Дробное скорость { get => _скорость; set => _скорость = value; }

    [SerializeField] События _приЗавершении;
    /// <summary>
    /// Срабатывает, когда анимация без повтора дошла до конца
    /// </summary>
    public События приЗавершении => _приЗавершении;

    [SerializeField] События _приПовторе;
    /// <summary>
    /// Срабатывает каждый раз, когда анимация с повтором начинается заново
    /// </summary>
    public События приПовторе => _приПовторе;

    /// <summary>
    /// Даёт "да", пока анимация проигрывается
    /// </summary>
    public Флажок играет { get; private set; }

    /// <summary>
    /// Номер текущего кадра, считая с нуля
    /// </summary>
    public Число текущийКадр { get; private set; }

    float таймер;

    void Update()
    {
        if (!играет || анимация == null || анимация.количествоКадров == 0) return;

        таймер += Время.времяСПрошлогоКадра * скорость;

        int шаг = 0;
        while (играет && анимация != null && шаг++ < 10000 &&
               таймер >= анимация.ДлительностьКадра(текущийКадр))
        {
            таймер -= анимация.ДлительностьКадра(текущийКадр);
            СледующийКадр();
        }
    }

    /// <summary>
    /// Запускает анимацию сначала
    /// </summary>
    public void Запустить()
    {
        if (анимация == null || анимация.количествоКадров == 0)
        {
            играет = нет;
            return;
        }

        текущийКадр = 0;
        таймер = 0;
        играет = да;
        ПоказатьКадр(0);
    }

    /// <summary>
    /// Запускает другую анимацию сначала
    /// </summary>
    public void Запустить(КадроваяАнимация новаяАнимация)
    {
        _анимация = новаяАнимация;
        Запустить();
    }

    /// <summary>
    /// Запускает другую анимацию, только если сейчас играет не она. Удобно вызывать каждый кадр
    /// </summary>
    public void Переключить(КадроваяАнимация новаяАнимация)
    {
        if (_анимация != новаяАнимация) Запустить(новаяАнимация);
    }

    /// <summary>
    /// Ставит анимацию на паузу
    /// </summary>
    public void Приостановить() => играет = нет;

    /// <summary>
    /// Продолжает анимацию с того места, где была пауза
    /// </summary>
    public void Продолжить() => играет = анимация != null && анимация.количествоКадров > 0;

    /// <summary>
    /// Останавливает анимацию и возвращает первый кадр
    /// </summary>
    public void Остановить()
    {
        играет = нет;
        таймер = 0;
        текущийКадр = 0;
        ПоказатьКадр(0);
    }

    /// <summary>
    /// Показывает указанный кадр
    /// </summary>
    public void ПоказатьКадр(Число номер)
    {
        if (анимация == null || анимация.количествоКадров == 0) return;

        текущийКадр = Математика.Ограничить(номер, 0, анимация.количествоКадров - 1);

        Sprite спрайт = анимация.ПолучитьСпрайт(текущийКадр);

        if (TryGetComponent(out SpriteRenderer отрисовщик)) отрисовщик.sprite = спрайт;
        if (TryGetComponent(out Image картинка)) картинка.sprite = спрайт;
    }

    void СледующийКадр()
    {
        int следующий = текущийКадр + 1;

        if (следующий >= анимация.количествоКадров)
        {
            if (анимация.повторять)
            {
                следующий = 0;
                _приПовторе.ВызватьИз(this, "приПовторе");
            }
            else
            {
                играет = нет;
                _приЗавершении.ВызватьИз(this, "приЗавершении");
                return;
            }
        }

        ПоказатьКадр(следующий);
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(ПроигрывательКадров))]
internal class ПроигрывательКадровEditor : RunityEditor<ПроигрывательКадров>
{
    protected override void Отрисовать()
    {

        Поле("Анимация", x => x.анимация,
            (title, value) => ПолеОбъекта<КадроваяАнимация>(title, value));

        Поле("Играет на старте", x => x.играетНаСтарте,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Поле("Скорость (×)", x => x.скорость,
            (title, value) => EditorGUILayout.FloatField(title, value));
        if (ЕстьВыбранный(x => x.GetComponent<SpriteRenderer>() == null && x.GetComponent<Image>() == null))
            Текст("Добавьте SpriteRenderer или Image на этот объект, чтобы показывать кадры.", MessageType.Warning);
        if (ЕстьВыбранный(x => x.анимация != null && x.анимация.количествоКадров == 0))
            Текст("В выбранной анимации нет кадров.", MessageType.Warning);
        if (ЕстьВыбранный(x => x.анимация == null))
            Текст("Назначьте кадровую анимацию для воспроизведения.", MessageType.Info);
        if (компонент.анимация != null && !IsChanged(x => x.анимация))
        {
            EditorGUILayout.LabelField("Кадров", компонент.анимация.количествоКадров.ToString());
            EditorGUILayout.LabelField("Частота кадров", компонент.анимация.кадровВСекунду.ToString("0.##") + " кадр/с");
            EditorGUILayout.LabelField("Повтор из анимации", компонент.анимация.повторять ? "Да" : "Нет");
            EditorGUILayout.LabelField("Длительность", компонент.анимация.общаяДлительность.ToString("0.##") + " с");
        }
        if (Application.isPlaying && targets.Length == 1)
        {
            EditorGUILayout.LabelField("Текущий кадр", ((int)компонент.текущийКадр + 1).ToString());
            bool узко = EditorGUIUtility.currentViewWidth < 400;
            if (узко) EditorGUILayout.BeginVertical(); else EditorGUILayout.BeginHorizontal();
            Кнопка("Играть сначала", x => x.Запустить());
            Кнопка("Пауза", x => x.Приостановить());
            Кнопка("Продолжить", x => x.Продолжить());
            Кнопка("Стоп", x => x.Остановить());
            if (узко) EditorGUILayout.EndVertical(); else EditorGUILayout.EndHorizontal();
        }

        Пробел();

        НачатьСобытия();
        ОтобразитьСобытие("При завершении", "_приЗавершении");
        ОтобразитьСобытие("При повторе", "_приПовторе");
        ЗакончитьСобытия();
    }
}
#endif
