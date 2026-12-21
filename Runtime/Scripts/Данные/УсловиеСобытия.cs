using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Способ проверки условия события.</summary>
public enum ВидУсловияСобытия { Сравнение, И, Или, Не }

/// <summary>Действие сравнения. Порядок значений сохраняется в сценах.</summary>
public enum СравнениеСобытия
{
    Равно, НеРавно, Больше, Меньше, БольшеИлиРавно, МеньшеИлиРавно,
    Содержит, НачинаетсяС, ЗаканчиваетсяНа
}

/// <summary>Откуда берётся значение для сравнения.</summary>
public enum ВидОперандаУсловия { Источник, Число, Текст, Флажок, Объект, Цвет, Направление2D, Направление3D, УчастникСобытия, Перечисление }

/// <summary>Значение компонента или заданное в инспекторе значение.</summary>
[Serializable]
public sealed class ОперандУсловияСобытия
{
    public ВидОперандаУсловия вид;
    public ИсточникЗначения источник = new ИсточникЗначения(false, true);
    public double число;
    public string текст = "";
    public string имяВарианта = "";
    public bool флажок;
    public UnityEngine.Object объект;
    public Color цвет = Color.white;
    public Vector2 направление2D;
    public Vector3 направление3D;

    internal bool Прочитать(GameObject другой, out object значение, out string ошибка)
    {
        ошибка = null;
        значение = null;
        switch (вид)
        {
            case ВидОперандаУсловия.Источник:
                if (источник == null) { ошибка = "Выберите источник значения."; return false; }
                СостояниеИсточника состояние = источник.Прочитать(другой, out значение);
                if (состояние == СостояниеИсточника.Доступен || состояние == СостояниеИсточника.ПустоеЗначение)
                    return true;
                ошибка = состояние switch
                {
                    СостояниеИсточника.НеВыбран => "Выберите поле или свойство.",
                    СостояниеИсточника.ОшибкаЧтения => "Не удалось прочитать значение компонента.",
                    _ => источник.сДругим ? "У участника события нет выбранного компонента или привязка неоднозначна."
                        : "Объект или выбранный компонент недоступен."
                };
                return false;
            case ВидОперандаУсловия.Число: значение = число; return true;
            case ВидОперандаУсловия.Текст: значение = текст ?? ""; return true;
            case ВидОперандаУсловия.Флажок: значение = флажок; return true;
            case ВидОперандаУсловия.Объект: значение = объект != null ? объект : null; return true;
            case ВидОперандаУсловия.Цвет: значение = цвет; return true;
            case ВидОперандаУсловия.Направление2D: значение = направление2D; return true;
            case ВидОперандаУсловия.Направление3D: значение = направление3D; return true;
            case ВидОперандаУсловия.УчастникСобытия:
                if (другой == null) { ошибка = "У события нет участника."; return false; }
                значение = другой; return true;
            case ВидОперандаУсловия.Перечисление: значение = имяВарианта ?? ""; return true;
            default: ошибка = "Неизвестный вид значения."; return false;
        }
    }

    internal Type ТипЗначения()
    {
        switch (вид)
        {
            case ВидОперандаУсловия.Источник: return источник?.ТипЗначения;
            case ВидОперандаУсловия.Число: return typeof(double);
            case ВидОперандаУсловия.Текст: return typeof(string);
            case ВидОперандаУсловия.Флажок: return typeof(bool);
            case ВидОперандаУсловия.Объект: return typeof(UnityEngine.Object);
            case ВидОперандаУсловия.Цвет: return typeof(Color);
            case ВидОперандаУсловия.Направление2D: return typeof(Vector2);
            case ВидОперандаУсловия.Направление3D: return typeof(Vector3);
            case ВидОперандаУсловия.УчастникСобытия: return typeof(GameObject);
            default: return null;
        }
    }
}

/// <summary>Проверка события. Группы вычисляются по порядку с коротким замыканием.</summary>
[Serializable]
public sealed class УсловиеСобытия
{
    const int ПределГлубины = 16;
    public ВидУсловияСобытия вид;
    public СравнениеСобытия сравнение;
    public ОперандУсловияСобытия левый = new ОперандУсловияСобытия();
    public ОперандУсловияСобытия правый = new ОперандУсловияСобытия { вид = ВидОперандаУсловия.Число };
    [SerializeReference] public List<УсловиеСобытия> условия = new List<УсловиеСобытия>();

    /// <summary>Возвращает false при ошибке настройки или чтения. При этом результат использовать нельзя.</summary>
    public bool Проверить(GameObject другой, out bool результат, out string ошибка)
        => Проверить(другой, new HashSet<УсловиеСобытия>(), 0, out результат, out ошибка);

    bool Проверить(GameObject другой, HashSet<УсловиеСобытия> путь, int глубина, out bool результат, out string ошибка)
    {
        результат = false;
        ошибка = null;
        if (глубина >= ПределГлубины) { ошибка = "Слишком глубокая вложенность условий."; return false; }
        if (!путь.Add(this)) { ошибка = "Условие ссылается само на себя."; return false; }
        try
        {
            if (вид == ВидУсловияСобытия.Сравнение)
            {
                if (левый == null || правый == null) { ошибка = "Заполните обе стороны сравнения."; return false; }
                if (!левый.Прочитать(другой, out object а, out ошибка)) { ошибка = "Слева. " + ошибка; return false; }
                if (!правый.Прочитать(другой, out object б, out ошибка)) { ошибка = "Справа. " + ошибка; return false; }
                if (левый.вид == ВидОперандаУсловия.Перечисление)
                {
                    if (!(б is Enum значение) || !Enum.TryParse(значение.GetType(), (string)а, false, out а))
                    { ошибка = "Выберите существующий вариант перечисления справа."; return false; }
                }
                if (правый.вид == ВидОперандаУсловия.Перечисление)
                {
                    if (!(а is Enum значение) || !Enum.TryParse(значение.GetType(), (string)б, false, out б))
                    { ошибка = "Выберите существующий вариант перечисления слева."; return false; }
                }
                return Сравнить(а, б, сравнение, out результат, out ошибка);
            }
            if (вид != ВидУсловияСобытия.И && вид != ВидУсловияСобытия.Или && вид != ВидУсловияСобытия.Не)
            { ошибка = "Неизвестный вид условия."; return false; }
            if (условия == null || условия.Count == 0) { ошибка = "Добавьте хотя бы одно условие."; return false; }
            if (вид == ВидУсловияСобытия.Не && условия.Count != 1)
            { ошибка = "Для «Не» требуется одно условие."; return false; }
            foreach (УсловиеСобытия условие in условия)
            {
                if (условие == null) { ошибка = "Пустое вложенное условие."; return false; }
                if (!условие.Проверить(другой, путь, глубина + 1, out bool значение, out ошибка)) return false;
                if (вид == ВидУсловияСобытия.Не) { результат = !значение; return true; }
                if (вид == ВидУсловияСобытия.И && !значение) { результат = false; return true; }
                if (вид == ВидУсловияСобытия.Или && значение) { результат = true; return true; }
            }
            результат = вид == ВидУсловияСобытия.И;
            return true;
        }
        finally { путь.Remove(this); }
    }

    // Приводим обёртки Runity к тем же значениям, что возвращает Unity.
    static object Нормализовать(object значение)
    {
        if (значение is Число ч) return (int)ч;
        if (значение is Дробное д) return (float)д;
        if (значение is Флажок ф) return (bool)ф;
        if (значение is Строка с) return (string)с;
        if (значение is Цвет ц) return (Color)ц;
        if (значение is Направление2D в2) return (Vector2)в2;
        if (значение is Направление3D в3) return (Vector3)в3;
        if (значение is Объект о) значение = (GameObject)о;
        else if (значение is Трансформация т) значение = (Transform)т;
        else if (значение is Спрайт сn) значение = ReferenceEquals(сn, null) ? null : (Sprite)сn;
        return значение is UnityEngine.Object unity && unity == null ? null : значение;
    }

    static bool Числовое(object значение) => значение is byte || значение is sbyte || значение is short
        || значение is ushort || значение is int || значение is uint || значение is long || значение is ulong
        || значение is float || значение is double || значение is decimal;

    static bool Порядок(int сравнение, СравнениеСобытия операция, out bool результат)
    {
        результат = операция switch
        {
            СравнениеСобытия.Равно => сравнение == 0,
            СравнениеСобытия.НеРавно => сравнение != 0,
            СравнениеСобытия.Больше => сравнение > 0,
            СравнениеСобытия.Меньше => сравнение < 0,
            СравнениеСобытия.БольшеИлиРавно => сравнение >= 0,
            СравнениеСобытия.МеньшеИлиРавно => сравнение <= 0,
            _ => false
        };
        return (int)операция >= (int)СравнениеСобытия.Равно && (int)операция <= (int)СравнениеСобытия.МеньшеИлиРавно;
    }

    /// <summary>Сравнивает значения Runity и Unity. Несовместимые типы дают ошибку.</summary>
    public static bool Сравнить(object а, object б, СравнениеСобытия операция, out bool результат, out string ошибка)
    {
        результат = false;
        ошибка = null;
        try
        {
            а = Нормализовать(а);
            б = Нормализовать(б);
            if (Числовое(а) && Числовое(б))
            {
                if (а is float || а is double || б is float || б is double)
                {
                    double x = Convert.ToDouble(а), y = Convert.ToDouble(б);
                    if (double.IsNaN(x) || double.IsNaN(y))
                    {
                        if ((int)операция > (int)СравнениеСобытия.МеньшеИлиРавно) { ошибка = "Этот способ сравнения не подходит числам."; return false; }
                        результат = операция == СравнениеСобытия.НеРавно;
                        return true;
                    }
                    if (Порядок(x.CompareTo(y), операция, out результат)) return true;
                }
                else if (Порядок(Convert.ToDecimal(а).CompareTo(Convert.ToDecimal(б)), операция, out результат)) return true;
                ошибка = "Этот способ сравнения не подходит числам."; return false;
            }
            if (а is string xт && б is string yт)
            {
                switch (операция)
                {
                    case СравнениеСобытия.Содержит: результат = xт.IndexOf(yт, StringComparison.Ordinal) >= 0; return true;
                    case СравнениеСобытия.НачинаетсяС: результат = xт.StartsWith(yт, StringComparison.Ordinal); return true;
                    case СравнениеСобытия.ЗаканчиваетсяНа: результат = xт.EndsWith(yт, StringComparison.Ordinal); return true;
                }
                if (Порядок(string.CompareOrdinal(xт, yт), операция, out результат)) return true;
            }
            else if (операция == СравнениеСобытия.Равно || операция == СравнениеСобытия.НеРавно)
            {
                bool равно;
                if ((а == null || а is UnityEngine.Object) && (б == null || б is UnityEngine.Object))
                    равно = (а as UnityEngine.Object) == (б as UnityEngine.Object);
                else if (а == null || б == null)
                {
                    object значение = а ?? б;
                    if (значение != null && значение.GetType().IsValueType)
                    { ошибка = "Типы значений несовместимы."; return false; }
                    равно = а == null && б == null;
                }
                else if (а.GetType() == б.GetType()) равно = а.Equals(б);
                else { ошибка = "Типы значений несовместимы."; return false; }
                результат = операция == СравнениеСобытия.Равно ? равно : !равно;
                return true;
            }
            ошибка = "Выберите подходящий способ сравнения для этих значений.";
            return false;
        }
        catch (Exception) { ошибка = "Не удалось сравнить значения."; return false; }
    }
}
