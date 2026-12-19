#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

public partial class РедакторКартинок
{
    static int Модуль(int x, int n) => ((x % n) + n) % n;
    bool ПовторX => повторКартинки == ПовторКартинки.ПоX || повторКартинки == ПовторКартинки.ПоXY;
    bool ПовторY => повторКартинки == ПовторКартинки.ПоY || повторКартинки == ПовторКартинки.ПоXY;

    bool КоординатыПикселя(int x, int y, out int index)
    {
        if (ПовторX) x = Модуль(x, ш);
        if (ПовторY) y = Модуль(y, в);
        index = y * ш + x;
        return x >= 0 && y >= 0 && x < ш && y < в;
    }

    static float Яркость(Color32 c) => (c.r * .2126f + c.g * .7152f + c.b * .0722f) / 255f;
    static Color32 Серый(Color32 c)
    {
        byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(Яркость(c) * 255), 0, 255);
        return new Color32(g, g, g, c.a);
    }

    bool просмотрНормалейИзВысот;

    Color32[] НормалиИзВысот(Color32[] src)
    {
        var dst = new Color32[src.Length];
        float H(int x, int y)
        {
            x = ПовторX ? Модуль(x, ш) : Mathf.Clamp(x, 0, ш - 1);
            y = ПовторY ? Модуль(y, в) : Mathf.Clamp(y, 0, в - 1);
            return Яркость(src[y * ш + x]);
        }
        byte C(float f) => (byte)Mathf.Clamp(Mathf.RoundToInt((f * .5f + .5f) * 255), 0, 255);
        for (int y = 0; y < в; y++)
            for (int x = 0; x < ш; x++)
            {
                float dx = (H(x + 1, y) - H(x - 1, y)) * силаНормали;
                float dy = (H(x, y + 1) - H(x, y - 1)) * силаНормали;
                Vector3 n = new Vector3(-dx, инверсияY ? dy : -dy, 1).normalized;
                int i = y * ш + x;
                dst[i] = new Color32(C(n.x), C(n.y), C(n.z), src[i].a);
            }
        return dst;
    }

    Color ЦветДляРисования(Color color)
    {
        if (режимКартинки == РежимРедактораИзображений.Цвет) return color;
        if (режимКартинки == РежимРедактораИзображений.Нормали)
        {
            Vector3 n = new Vector3(наклонНормали.x, наклонНормали.y, 1).normalized;
            return new Color(n.x * .5f + .5f, n.y * .5f + .5f, n.z * .5f + .5f, color.a);
        }
        float g = Яркость((Color32)color);
        return new Color(g, g, g, color.a);
    }

    Color32[] ВидКадра(int frame)
    {
        Color32[] result = СобратьКадр(frame);
        if (режимКартинки == РежимРедактораИзображений.Нормали && просмотрНормалейИзВысот)
            result = НормалиИзВысот(result);
        if (режимКартинки == РежимРедактораИзображений.Цвет) return result;
        if (режимКартинки != РежимРедактораИзображений.Нормали)
        {
            for (int i = 0; i < result.Length; i++) result[i] = Серый(result[i]);
            return result;
        }
        if (!освещение) return result;
        Vector3 light = new Vector3(
            Mathf.Clamp((мышьВКартинке.x / Mathf.Max(1, ш) - .5f) * 2, -1, 1),
            Mathf.Clamp((мышьВКартинке.y / Mathf.Max(1, в) - .5f) * 2, -1, 1), 1).normalized;
        if (!мышьНадХолстом) light = new Vector3(.4f, .5f, 1).normalized;
        for (int i = 0; i < result.Length; i++)
        {
            Color32 c = result[i];
            Vector3 n = new Vector3(c.r / 127.5f - 1, c.g / 127.5f - 1, c.b / 127.5f - 1).normalized;
            byte l = (byte)Mathf.Clamp(Mathf.RoundToInt((.15f + .85f * Mathf.Max(0, Vector3.Dot(n, light))) * 255), 0, 255);
            result[i] = new Color32(l, l, l, c.a);
        }
        return result;
    }

    void ВыбратьРежим(РежимРедактораИзображений новый)
    {
        if (новый == режимКартинки) return;
        Запомнить(); режимКартинки = новый; просмотрНормалейИзВысот = false; изменено = true; нужноОбновитьХолст = true;
    }

    void ПрименитьРежим()
    {
        if (режимКартинки == РежимРедактораИзображений.Цвет) return;
        if (!EditorUtility.DisplayDialog("Преобразовать изображение",
            "Преобразовать все слои и кадры? Действие можно отменить.", "Преобразовать", "Отмена")) return;
        ПреобразоватьРежим();
    }

    void ПреобразоватьРежим()
    {
        Запомнить(); СинхронизироватьБуфер();
        foreach (var layer in слои)
            for (int k = 0; k < layer.кадры.Count; k++)
            {
                Color32[] src = layer.кадры[k], dst = new Color32[src.Length];
                if (режимКартинки != РежимРедактораИзображений.Нормали)
                    for (int i = 0; i < src.Length; i++) dst[i] = Серый(src[i]);
                else dst = НормалиИзВысот(src);
                layer.кадры[k] = dst;
            }
        пиксели = слои[слой].кадры[кадр];
        просмотрНормалейИзВысот = false;
        изменено = true; нужноОбновитьХолст = true; Repaint();
    }
}
#endif
