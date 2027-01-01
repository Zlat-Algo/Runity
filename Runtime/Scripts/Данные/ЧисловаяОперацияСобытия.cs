using System;
using System.Globalization;
using System.Reflection;

/// <summary>Операция над числовым полем или свойством. Нулевое значение сохраняет старое присваивание.</summary>
public enum ЧисловаяОперацияСобытия { Присвоить, Прибавить, Вычесть, Умножить, Разделить }

internal static class ЧисловыеОперацииСобытия
{
    internal static Type ТипЧлена(MemberInfo член) => член is PropertyInfo п ? п.PropertyType : (член as FieldInfo)?.FieldType;
    internal static Type ОбычныйТип(Type тип) => тип == typeof(Число) ? typeof(int) : тип == typeof(Дробное) ? typeof(float) : тип;
    internal static bool Поддерживается(Type тип)
    {
        тип = ОбычныйТип(тип);
        return тип == typeof(byte) || тип == typeof(sbyte) || тип == typeof(short) || тип == typeof(ushort)
            || тип == typeof(int) || тип == typeof(uint) || тип == typeof(long) || тип == typeof(ulong)
            || тип == typeof(float) || тип == typeof(double) || тип == typeof(decimal);
    }

    static object Развернуть(object значение) => значение switch
    {
        Число ч => (int)ч, Дробное д => (float)д, _ => значение
    };

    // Convert.ToDecimal округляет double до 15 значащих цифр. Для целого
    // назначения восстанавливаем точное целое из двоичного представления.
    static decimal ЦелоеИзДвоичного(double значение)
    {
        if (double.IsNaN(значение) || double.IsInfinity(значение) || Math.Truncate(значение) != значение)
            throw new InvalidOperationException("Для целого назначения нужно конечное целое число.");
        if (значение == 0) return 0;
        long биты = BitConverter.DoubleToInt64Bits(Math.Abs(значение));
        int степень = (int)((биты >> 52) & 0x7ff) - 1023 - 52;
        ulong мантисса = ((ulong)биты & 0x000fffffffffffffUL) | (1UL << 52);
        decimal результат;
        if (степень < 0) результат = мантисса >> -степень;
        else
        {
            результат = мантисса;
            for (int i = 0; i < степень; i++) результат *= 2;
        }
        return значение < 0 ? -результат : результат;
    }

    internal static object ИзСтроки(string текст, Type тип)
    {
        if (string.IsNullOrWhiteSpace(текст)) текст = "0";
        тип = ОбычныйТип(тип);
        if (тип == typeof(float)) return float.Parse(текст, NumberStyles.Float, CultureInfo.InvariantCulture);
        if (тип == typeof(double)) return double.Parse(текст, NumberStyles.Float, CultureInfo.InvariantCulture);
        return decimal.Parse(текст, NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    internal static object Рассчитать(Type тип, object текущее, object аргумент, ЧисловаяОперацияСобытия операция)
    {
        Type обычный = ОбычныйТип(тип);
        if (!Поддерживается(тип)) throw new InvalidOperationException("Тип назначения не является числовым.");
        аргумент = Развернуть(аргумент);
        текущее = Развернуть(текущее);
        if (аргумент == null || !Поддерживается(аргумент.GetType()))
            throw new InvalidOperationException("Источник должен содержать число.");
        object результат;
        if (обычный == typeof(float) || обычный == typeof(double))
        {
            double a = операция == 0 ? 0 : Convert.ToDouble(текущее, CultureInfo.InvariantCulture);
            double b = Convert.ToDouble(аргумент, CultureInfo.InvariantCulture);
            double c = операция switch
            {
                ЧисловаяОперацияСобытия.Присвоить => b,
                ЧисловаяОперацияСобытия.Прибавить => a + b,
                ЧисловаяОперацияСобытия.Вычесть => a - b,
                ЧисловаяОперацияСобытия.Умножить => a * b,
                ЧисловаяОперацияСобытия.Разделить when b == 0 => throw new DivideByZeroException("Деление на ноль."),
                ЧисловаяОперацияСобытия.Разделить => a / b,
                _ => throw new ArgumentOutOfRangeException(nameof(операция))
            };
            if (double.IsNaN(c) || double.IsInfinity(c) || обычный == typeof(float) && Math.Abs(c) > float.MaxValue)
                throw new OverflowException("Результат выходит за пределы числового типа.");
            результат = обычный == typeof(float) ? (object)(float)c : c;
        }
        else
        {
            decimal a = операция == 0 ? 0 : Convert.ToDecimal(текущее, CultureInfo.InvariantCulture);
            bool целый = обычный != typeof(decimal);
            decimal b = целый && (аргумент is float || аргумент is double)
                ? ЦелоеИзДвоичного(Convert.ToDouble(аргумент, CultureInfo.InvariantCulture))
                : Convert.ToDecimal(аргумент, CultureInfo.InvariantCulture);
            if (целый && decimal.Truncate(b) != b) throw new InvalidOperationException("Для целого назначения нужно целое число.");
            decimal c = операция switch
            {
                ЧисловаяОперацияСобытия.Присвоить => b,
                ЧисловаяОперацияСобытия.Прибавить => a + b,
                ЧисловаяОперацияСобытия.Вычесть => a - b,
                ЧисловаяОперацияСобытия.Умножить => a * b,
                ЧисловаяОперацияСобытия.Разделить when b == 0 => throw new DivideByZeroException("Деление на ноль."),
                ЧисловаяОперацияСобытия.Разделить => целый ? decimal.Truncate(a / b) : a / b,
                _ => throw new ArgumentOutOfRangeException(nameof(операция))
            };
            результат = Convert.ChangeType(c, обычный, CultureInfo.InvariantCulture);
        }
        if (тип == typeof(Число)) return new Число((int)результат);
        if (тип == typeof(Дробное)) return new Дробное((float)результат);
        return результат;
    }
}
