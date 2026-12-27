#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Заготовка для всех компонентов, которые передвигают объект
/// </summary>
[DisallowMultipleComponent]
public abstract class Передвижение : RunityComponent, IУправляемаяСкорость
{
    readonly МодификаторыСкорости модификаторы = new();
    public void УстановитьДобавку(UnityEngine.Object источник, float значение) => модификаторы.Установить(источник, значение);
    public void УдалитьДобавку(UnityEngine.Object источник) => модификаторы.Удалить(источник);
    /// <summary>Целевая скорость с учётом временных добавок.</summary>
    public float целеваяСкорость => _скорость + модификаторы.сумма;

    [SerializeField] float _скорость = 5;
    /// <summary>
    /// С какой скоростью передвигается объект
    /// </summary>
    public float скорость { get => _скорость; set => _скорость = value; }

    /// <summary>
    /// Даёт "да", пока объект движется
    /// </summary>
    public Флажок движется { get; private set; }

    [SerializeField] internal События _приНачалеДвижения;
    /// <summary>
    /// Срабатывает, когда объект стоял и начал двигаться
    /// </summary>
    public События приНачалеДвижения => _приНачалеДвижения;

    [SerializeField] internal События _приОстановке;
    /// <summary>
    /// Срабатывает, когда объект двигался и остановился
    /// </summary>
    public События приОстановке => _приОстановке;

    protected void ОбновитьДвижение(Флажок сейчасДвижется)
    {
        if (движется == сейчасДвижется) return;

        движется = сейчасДвижется;
        if (движется)
        {
            _приНачалеДвижения.ВызватьИз(this, "приНачалеДвижения");
        }
        else
        {
            _приОстановке.ВызватьИз(this, "приОстановке");
        }
    }
}

/// <summary>Контракт движения с изменяемой целевой скоростью. Добавки не меняют базовую настройку.</summary>
public interface IУправляемаяСкорость
{
    void УстановитьДобавку(UnityEngine.Object источник, float значение);
    void УдалитьДобавку(UnityEngine.Object источник);
}

/// <summary>Независимые временные добавки, привязанные к их владельцам.</summary>
public sealed class МодификаторыСкорости
{
    readonly System.Collections.Generic.Dictionary<UnityEngine.Object, float> значения = new();
    public void Установить(UnityEngine.Object источник, float значение)
    {
        if (источник != null) значения[источник] = значение;
    }
    public void Удалить(UnityEngine.Object источник)
    {
        if (!ReferenceEquals(источник, null)) значения.Remove(источник);
    }
    public float сумма
    {
        get
        {
            float результат = 0;
            foreach (var пара in значения)
                if (пара.Key != null) результат += пара.Value;
            return результат;
        }
    }
}

#if UNITY_EDITOR
internal abstract class ПередвижениеEditor<T> : RunityEditor<T> where T : Передвижение
{
    protected void ОтобразитьСобытияДвижения()
    {
        if (Application.isPlaying && targets.Length == 1)
            Текст(компонент.движется ? "Состояние: движется" : "Состояние: стоит");
        НачатьСобытия();
        ОтобразитьСобытие("При начале движения", "_приНачалеДвижения");
        ОтобразитьСобытие("При остановке", "_приОстановке");
        ЗакончитьСобытия();
    }
}
#endif
