using System.Collections;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Плавно двигает, поворачивает и меняет размер объекта за указанное время: двери, лифты, всплывающие окна
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Движение/Плавное движение", 1)]
public class ПлавноеДвижение : RunityComponent
{
    protected override void OnEnable() { }
    protected override void OnDisable() { }

    [SerializeField] Дробное _длительность = 1;
    /// <summary>
    /// За сколько секунд выполняется каждое движение
    /// </summary>
    public Дробное длительность { get => _длительность; set => _длительность = value; }

    [SerializeField] ВидПлавности _плавность = ВидПлавности.ПлавноСОбеихСторон;
    /// <summary>
    /// Как меняется скорость во время движения
    /// </summary>
    public ВидПлавности плавность { get => _плавность; set => _плавность = value; }

    [SerializeField] AnimationCurve _своя = AnimationCurve.EaseInOut(0, 0, 1, 1);
    /// <summary>
    /// Своя кривая плавности: слева начало движения, справа конец. Работает при плавности «Своя кривая»
    /// </summary>
    public AnimationCurve своя { get => _своя; set => _своя = value; }

    [SerializeField] Флажок _вЛокальныхКоординатах = нет;
    /// <summary>
    /// Если "да", то движение считается относительно родителя. Удобно для элементов внутри других объектов
    /// </summary>
    public Флажок вЛокальныхКоординатах { get => _вЛокальныхКоординатах; set => _вЛокальныхКоординатах = value; }

    [SerializeField] События _приЗавершении;
    /// <summary>
    /// Срабатывает, когда любое движение закончилось
    /// </summary>
    public События приЗавершении => _приЗавершении;

    /// <summary>
    /// Даёт "да", пока объект плавно движется
    /// </summary>
    public Флажок идёт => движение != null || поворот != null || изменениеРазмера != null;

    /// <summary>Приостанавливает все текущие каналы движения.</summary>
    public Флажок пауза { get; set; }

    /// <summary>Ставит движение на паузу, сохраняя прогресс.</summary>
    public void Приостановить() => пауза = да;

    /// <summary>Продолжает движение после паузы.</summary>
    public void Продолжить() => пауза = нет;

    Coroutine движение;
    Coroutine поворот;
    Coroutine изменениеРазмера;

    Vector3 позиция
    {
        get => вЛокальныхКоординатах ? transform.localPosition : transform.position;
        set
        {
            if (вЛокальныхКоординатах) transform.localPosition = value;
            else transform.position = value;
        }
    }

    /// <summary>
    /// Плавно перемещает объект в указанную точку
    /// </summary>
    public void ПереместитьВ(Направление3D точка)
    {
        Vector3 начало = позиция;
        Vector3 конец = точка;
        Запустить(ref движение, к => позиция = Vector3.LerpUnclamped(начало, конец, к), () => движение = null);
    }

    /// <summary>
    /// Плавно сдвигает объект на указанное расстояние от текущего места
    /// </summary>
    public void СдвинутьНа(Направление3D смещение) => ПереместитьВ((Vector3)позиция + (Vector3)смещение);

    /// <summary>
    /// Плавно перемещает объект к другому объекту
    /// </summary>
    public void ПереместитьК(Transform цель)
    {
        if (цель == null) return;
        Vector3 начало = transform.position;
        Запустить(ref движение, к => transform.position = Vector3.LerpUnclamped(начало, цель != null ? цель.position : начало, к), () => движение = null);
    }

    /// <summary>
    /// Плавно поворачивает объект на указанные углы. Для 2D используйте Z
    /// </summary>
    public void ПовернутьНа(Направление3D углы)
    {
        Quaternion начало = transform.localRotation;
        Vector3 насколько = углы;
        Запустить(ref поворот, к => transform.localRotation = начало * Quaternion.Euler(насколько * к), () => поворот = null);
    }

    /// <summary>
    /// Плавно меняет размер объекта до указанного
    /// </summary>
    public void ИзменитьРазмерДо(Направление3D размер)
    {
        Vector3 начало = transform.localScale;
        Vector3 конец = размер;
        Запустить(ref изменениеРазмера, к => transform.localScale = Vector3.LerpUnclamped(начало, конец, к), () => изменениеРазмера = null);
    }

    /// <summary>
    /// Плавно увеличивает объект во столько раз. 0.5 уменьшит его вдвое
    /// </summary>
    public void Увеличить(Дробное воСколькоРаз) => ИзменитьРазмерДо(transform.localScale * воСколькоРаз);

    /// <summary>
    /// Останавливает все движения там, где объект сейчас находится
    /// </summary>
    public void Остановить()
    {
        StopAllCoroutines();
        движение = поворот = изменениеРазмера = null;
        пауза = нет;
    }

    void Запустить(ref Coroutine канал, System.Action<float> шаг, System.Action конец)
    {
        if (канал != null) StopCoroutine(канал);
        if ((float)длительность <= 0)
        {
            канал = null;
            шаг(1);
            конец();
            _приЗавершении.ВызватьИз(this, "приЗавершении");
            return;
        }
        канал = StartCoroutine(Процесс(шаг, конец));
    }

    IEnumerator Процесс(System.Action<float> шаг, System.Action конец)
    {
        float прошло = 0;
        while (прошло < (float)длительность)
        {
            if (!пауза)
            {
                шаг(Сгладить(прошло / (float)длительность));
                прошло += Время.времяСПрошлогоКадра;
            }
            yield return null;
        }

        while (пауза) yield return null;
        шаг(1);
        конец();
        _приЗавершении.ВызватьИз(this, "приЗавершении");
    }

    float Сгладить(float t) => Плавность.Применить(плавность, t, своя);
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(ПлавноеДвижение))]
internal class ПлавноеДвижениеEditor : RunityEditor<ПлавноеДвижение>
{
    protected override void Отрисовать()
    {

        Поле("Длительность", x => x.длительность,
            (title, value) => EditorGUILayout.FloatField(title, value));

        Поле("Плавность", x => x.плавность,
            (title, value) => (ВидПлавности)ПолитикаИнспектора.ВыборЗначения(title, value));

        if (ЕстьВыбранный(x => x.плавность == ВидПлавности.СвояКривая))
            ПолеДля(x => x.плавность == ВидПлавности.СвояКривая, "Своя кривая", x => x.своя, (title, value) => EditorGUILayout.CurveField(title, value));

        Отметить(nameof(ПлавноеДвижение.своя));
        Поле("В локальных координатах", x => x.вЛокальныхКоординатах,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Пробел();

        НачатьСобытия();
        ОтобразитьСобытие("При завершении", "_приЗавершении");
        ЗакончитьСобытия();
    }
}
#endif
