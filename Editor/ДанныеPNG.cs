#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

/// <summary>Чтение и запись приватного вспомогательного блока PNG.</summary>
public static class ДанныеPNG
{
    static readonly byte[] Подпись = { 137, 80, 78, 71, 13, 10, 26, 10 };
    const string ТипДанных = "ruNi";
    const int Предел = 256 * 1024 * 1024;
    static readonly uint[] Таблица = СоздатьТаблицу();

    static uint[] СоздатьТаблицу()
    {
        var таблица = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint c = i;
            for (int j = 0; j < 8; j++) c = (c & 1) != 0 ? 0xedb88320u ^ (c >> 1) : c >> 1;
            таблица[i] = c;
        }
        return таблица;
    }

    static uint CRC(byte[] данные, int начало, int длина)
    {
        uint c = 0xffffffffu;
        for (int i = начало; i < начало + длина; i++) c = Таблица[(c ^ данные[i]) & 255] ^ (c >> 8);
        return c ^ 0xffffffffu;
    }

    static uint Число(byte[] b, int i) => ((uint)b[i] << 24) | ((uint)b[i + 1] << 16) | ((uint)b[i + 2] << 8) | b[i + 3];
    static void ЗаписатьЧисло(Stream s, uint n)
    {
        s.WriteByte((byte)(n >> 24)); s.WriteByte((byte)(n >> 16)); s.WriteByte((byte)(n >> 8)); s.WriteByte((byte)n);
    }

    static IEnumerable<(string тип, int начало, int длина)> Блоки(byte[] png)
    {
        if (png == null || png.Length < 20 || png.Length > Предел ||
            !Подпись.AsSpan().SequenceEqual(png.AsSpan(0, 8))) throw new InvalidDataException("Некорректный PNG.");
        int i = 8;
        bool конец = false;
        while (i <= png.Length - 12)
        {
            uint n = Число(png, i);
            if (n > int.MaxValue || (long)i + 12 + n > png.Length) throw new InvalidDataException("Повреждён блок PNG.");
            int длина = (int)n;
            string тип = Encoding.ASCII.GetString(png, i + 4, 4);
            if (CRC(png, i + 4, длина + 4) != Число(png, i + 8 + длина))
                throw new InvalidDataException("Неверная контрольная сумма PNG.");
            yield return (тип, i, длина);
            i += длина + 12;
            if (тип == "IEND") { конец = true; break; }
        }
        if (!конец || i != png.Length) throw new InvalidDataException("Некорректный конец PNG.");
    }

    public static byte[] Прочитать(byte[] png)
    {
        byte[] результат = null;
        foreach (var б in Блоки(png))
        {
            if (б.тип != ТипДанных) continue;
            if (результат != null) throw new InvalidDataException("Повторный блок Runity.");
            результат = new byte[б.длина];
            Array.Copy(png, б.начало + 8, результат, 0, б.длина);
        }
        return результат;
    }

    static void Блок(Stream s, string тип, byte[] данные)
    {
        byte[] тело = new byte[4 + данные.Length];
        Encoding.ASCII.GetBytes(тип).CopyTo(тело, 0);
        данные.CopyTo(тело, 4);
        ЗаписатьЧисло(s, (uint)данные.Length);
        s.Write(тело, 0, тело.Length);
        ЗаписатьЧисло(s, CRC(тело, 0, тело.Length));
    }

    // Сохраняем переносимые сведения исходного PNG, включая цветовой профиль.
    public static byte[] Записать(byte[] новыйPNG, byte[] данные, byte[] исходныйPNG = null)
    {
        if (данные == null || данные.Length > Предел) throw new InvalidDataException("Слишком большие данные изображения.");
        var исходные = new List<(string тип, int начало, int длина)>();
        if (исходныйPNG != null) исходные.AddRange(Блоки(исходныйPNG));
        using var выход = new MemoryStream();
        выход.Write(Подпись, 0, Подпись.Length);
        bool вставлен = false;
        foreach (var б in Блоки(новыйPNG))
        {
            if (б.тип == ТипДанных) continue;
            if (!вставлен && б.тип == "IDAT")
            {
                foreach (var и in исходные)
                {
                    if (и.тип != "sRGB" && и.тип != "gAMA" && и.тип != "cHRM" && и.тип != "iCCP" &&
                        и.тип != "pHYs" && и.тип != "tEXt" && и.тип != "zTXt" && и.тип != "iTXt") continue;
                    выход.Write(исходныйPNG, и.начало, и.длина + 12);
                }
                Блок(выход, ТипДанных, данные);
                вставлен = true;
            }
            выход.Write(новыйPNG, б.начало, б.длина + 12);
        }
        if (!вставлен) throw new InvalidDataException("В PNG отсутствуют пиксели.");
        return выход.ToArray();
    }
}
#endif
