using System;
using System.Globalization;
using UnityEngine;

/// <summary>Откуда взять аргумент действия. По умолчанию используется введённое значение.</summary>
public enum РежимАргументаСобытия { ВведённоеЗначение, ИзКомпонента, ОбъектСобытия }

/// <summary>Необязательная привязка аргумента к значению во время вызова.</summary>
[Serializable]
public sealed class ПривязкаАргументаСобытия
{
    public РежимАргументаСобытия режим;
    public ИсточникЗначения источник = new ИсточникЗначения(false, true);

    internal object Получить(Type тип, GameObject другой)
    {
        object значение;
        if (режим == РежимАргументаСобытия.ОбъектСобытия)
        {
            if (другой == null) throw new InvalidOperationException("Объект события не передан.");
            значение = другой;
        }
        else if (режим == РежимАргументаСобытия.ИзКомпонента)
        {
            if (источник == null) throw new InvalidOperationException("Источник аргумента не выбран.");
            var состояние = источник.Прочитать(другой, out значение);
            if (состояние != СостояниеИсточника.Доступен && состояние != СостояниеИсточника.ПустоеЗначение)
                throw new InvalidOperationException("Источник аргумента недоступен: " + состояние + ".");
        }
        else throw new InvalidOperationException("Неизвестный источник аргумента.");

        значение = значение switch
        {
            Число ч => (int)ч, Дробное д => (float)д, Флажок ф => (bool)ф,
            Строка с => (string)с, Объект о => (GameObject)о,
            Трансформация т => (Transform)т, Спрайт с => (Sprite)с,
            Направление2D в => (Vector2)в, Направление3D в => (Vector3)в, Цвет ц => (Color)ц,
            _ => значение
        };
        if (значение is UnityEngine.Object unity && unity == null) значение = null;
        if (значение == null)
        {
            if (!тип.IsValueType) return Событие.ПреобразоватьАргументRunity(null, тип);
            throw new InvalidOperationException("Пустое значение нельзя передать в " + тип.Name + ".");
        }
        if (значение is GameObject владелец && тип == typeof(Трансформация)) значение = владелец.transform;
        if (значение is GameObject объект && typeof(Component).IsAssignableFrom(тип))
        {
            Component[] компоненты = объект.GetComponents(тип);
            if (компоненты.Length != 1 || компоненты[0] == null)
                throw new InvalidOperationException("На объекте события должен быть ровно один компонент " + тип.Name + ".");
            значение = компоненты[0];
        }
        if (!тип.IsInstanceOfType(значение) && Событие.ПолеДляТипа(тип) is Событие.ТипПоля._int or Событие.ТипПоля._float
            && (значение is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal))
        {
            if (Событие.ПолеДляТипа(тип) == Событие.ТипПоля._int)
            {
                decimal число = Convert.ToDecimal(значение, CultureInfo.InvariantCulture);
                if (decimal.Truncate(число) != число) throw new InvalidOperationException("Для целого аргумента нужно целое число.");
                значение = checked((int)число);
            }
            else значение = Convert.ToSingle(значение, CultureInfo.InvariantCulture);
        }
        if (!тип.IsInstanceOfType(значение) && Событие.ПолеДляТипа(тип) == Событие.ТипПоля.Нет)
            throw new InvalidOperationException("Несовместимый тип аргумента: " + тип.Name + ".");
        try { return Событие.ПреобразоватьАргументRunity(значение, тип); }
        catch (Exception e) { throw new InvalidOperationException("Значение не подходит для аргумента типа " + тип.Name + ".", e); }
    }
}

public partial struct Событие
{
    static Type ОбычныйТипАргумента(Type тип)
    {
        if (тип == typeof(Число)) return typeof(int);
        if (тип == typeof(Дробное)) return typeof(float);
        if (тип == typeof(Флажок)) return typeof(bool);
        if (тип == typeof(Строка)) return typeof(string);
        if (тип == typeof(Цвет)) return typeof(Color);
        if (тип == typeof(Направление2D)) return typeof(Vector2);
        if (тип == typeof(Направление3D)) return typeof(Vector3);
        if (тип == typeof(Объект)) return typeof(GameObject);
        if (тип == typeof(Трансформация)) return typeof(Transform);
        if (тип == typeof(Спрайт)) return typeof(Sprite);
        return тип;
    }

    internal static bool МожноПривязать(Type источник, Type назначение)
    {
        источник = ОбычныйТипАргумента(источник);
        назначение = ОбычныйТипАргумента(назначение);
        if (источник == null || назначение == null) return false;
        if (назначение.IsAssignableFrom(источник)) return true;
        // Объявленный базовый ссылочный тип может содержать нужный экземпляр.
        // Фактическое значение проверяется при вызове события.
        if (!источник.IsValueType && !назначение.IsValueType && источник.IsAssignableFrom(назначение)) return true;
        if (источник == typeof(GameObject) && typeof(Component).IsAssignableFrom(назначение)) return true;
        bool Числовой(Type т) => т == typeof(byte) || т == typeof(sbyte) || т == typeof(short) || т == typeof(ushort)
            || т == typeof(int) || т == typeof(uint) || т == typeof(long) || т == typeof(ulong)
            || т == typeof(float) || т == typeof(double) || т == typeof(decimal);
        return Числовой(источник) && (назначение == typeof(int) || назначение == typeof(float));
    }

    internal static object ПреобразоватьАргументRunity(object значение, Type тип)
    {
        if (значение != null && тип.IsInstanceOfType(значение)) return значение;
        if (тип == typeof(Строка)) return (Строка)(string)значение;
        if (тип == typeof(Число)) return (Число)(int)значение;
        if (тип == typeof(Флажок)) return (Флажок)(bool)значение;
        if (тип == typeof(Дробное)) return (Дробное)(float)значение;
        if (тип == typeof(Цвет)) return (Цвет)(Color)значение;
        if (тип == typeof(Направление2D)) return (Направление2D)(Vector2)значение;
        if (тип == typeof(Направление3D)) return (Направление3D)(Vector3)значение;
        if (тип == typeof(Спрайт)) return (Спрайт)(Sprite)значение;
        if (тип == typeof(Объект)) return (Объект)(GameObject)значение;
        if (тип == typeof(Трансформация)) return (Трансформация)(Transform)значение;
        if (значение == null && !тип.IsValueType || значение != null && тип.IsInstanceOfType(значение)) return значение;
        throw new InvalidCastException("Несовместимый тип значения.");
    }

    object ЗначениеАргумента(Type тип, int номер, GameObject другой)
    {
        ПривязкаАргументаСобытия привязка = аргументыИзИсточников != null && номер < аргументыИзИсточников.Count
            ? аргументыИзИсточников[номер] : null;
        return привязка == null || привязка.режим == РежимАргументаСобытия.ВведённоеЗначение
            ? ЗначениеДляТипа(тип, номер) : привязка.Получить(тип, другой);
    }
}
