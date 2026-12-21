#if UNITY_EDITOR
using System;
using System.Linq;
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

    void ПоменятьЦвета()
    {
        (основной, второй) = (второй, основной);
        (наклонНормали, наклонВторойНормали) = (наклонВторойНормали, наклонНормали);
        СохранитьРабочееМесто();
    }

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

    Color ЦветДляРисования(Color color, bool второйЦвет = false)
    {
        if (режимКартинки == РежимРедактораИзображений.Цвет) return color;
        if (режимКартинки == РежимРедактораИзображений.Нормали && просмотрНормалейИзВысот)
        {
            float height = Яркость((Color32)color);
            return new Color(height, height, height, color.a);
        }
        if (режимКартинки == РежимРедактораИзображений.Нормали)
        {
            Vector2 tilt = второйЦвет ? наклонВторойНормали : наклонНормали;
            Vector3 n = new Vector3(tilt.x, инверсияY ? -tilt.y : tilt.y, 1).normalized;
            return new Color(n.x * .5f + .5f, n.y * .5f + .5f, n.z * .5f + .5f, color.a);
        }
        float g = Яркость((Color32)color);
        return new Color(g, g, g, color.a);
    }

    Color32[] СобратьСерыйКадр(int frame, bool allLayers)
    {
        СинхронизироватьБуфер();
        if (!allLayers) return слои[слой].кадры[frame].Select(Серый).ToArray();
        var result = new Color32[ш * в];
        foreach (var layer in слои)
        {
            if (!layer.виден || layer.прозрачность <= 0) continue;
            for (int i = 0; i < result.Length; i++)
                result[i] = Наложить(result[i], Серый(layer.кадры[frame][i]), layer.прозрачность);
        }
        return result;
    }

    Color ЦветПипетки(int frame, int index, bool allLayers)
    {
        if (режимКартинки == РежимРедактораИзображений.Нормали && просмотрНормалейИзВысот)
        {
            // Кисть редактирует исходную высоту, из которой строится просмотр.
            return Серый(allLayers ? ЦветКадраБезСоседей(frame, index) : слои[слой].кадры[frame][index]);
        }
        if (режимКартинки != РежимРедактораИзображений.Цвет && режимКартинки != РежимРедактораИзображений.Нормали)
            return СобратьСерыйКадр(frame, allLayers)[index];
        return allLayers ? ЦветКадраБезСоседей(frame, index) : слои[слой].кадры[frame][index];
    }

    Color32 ЦветКадраБезСоседей(int frame, int index)
    {
        СинхронизироватьБуфер();
        Color32 result = default;
        foreach (var layer in слои)
            if (layer.виден && layer.прозрачность > 0)
                result = Наложить(result, layer.кадры[frame][index], layer.прозрачность);
        return result;
    }

    void ВзятьЦветНормали(Color color, bool второйЦвет)
    {
        if (режимКартинки != РежимРедактораИзображений.Нормали || просмотрНормалейИзВысот) return;
        Vector3 n = new Vector3(color.r * 2 - 1, color.g * 2 - 1, color.b * 2 - 1);
        float z = Mathf.Max(.01f, n.z);
        Vector2 tilt = new Vector2(n.x / z, (инверсияY ? -n.y : n.y) / z);
        if (второйЦвет) наклонВторойНормали = tilt; else наклонНормали = tilt;
    }

    Color32[] ВидКадра(int frame)
    {
        bool scalar = режимКартинки != РежимРедактораИзображений.Цвет && режимКартинки != РежимРедактораИзображений.Нормали;
        Color32[] result = scalar ? СобратьСерыйКадр(frame, true) :
            СобратьКадр(frame, режимКартинки != РежимРедактораИзображений.Нормали);
        if (режимКартинки == РежимРедактораИзображений.Нормали && просмотрНормалейИзВысот)
            result = НормалиИзВысот(result);
        if (режимКартинки == РежимРедактораИзображений.Цвет) return result;
        if (scalar) return result;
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

    Color32[] ПикселиДляЭкспорта(int frame)
    {
        if (режимКартинки == РежимРедактораИзображений.Нормали && просмотрНормалейИзВысот)
            return НормалиИзВысот(СобратьКадр(frame, false));
        if (режимКартинки != РежимРедактораИзображений.Цвет && режимКартинки != РежимРедактораИзображений.Нормали)
            return СобратьСерыйКадр(frame, true);
        return СобратьКадр(frame, false);
    }

    void ВыбратьРежим(РежимРедактораИзображений новый)
    {
        if (новый == режимКартинки) return;
        Запомнить(); режимКартинки = новый; просмотрНормалейИзВысот = новый == РежимРедактораИзображений.Нормали;
        изменено = true; нужноОбновитьХолст = true;
    }

    void ПрименитьРежим()
    {
        if (режимКартинки == РежимРедактораИзображений.Цвет) return;
        if (!EditorUtility.DisplayDialog("Преобразовать изображение",
            режимКартинки == РежимРедактораИзображений.Нормали && слои.Count > 1
                ? "Создать нормали из объединённой высоты каждого кадра? Слои будут объединены. Действие можно отменить."
                : "Преобразовать все слои и кадры? Действие можно отменить.", "Преобразовать", "Отмена")) return;
        ПреобразоватьРежим();
    }

    bool ПодготовитьРежимКСохранению()
    {
        if (режимКартинки == РежимРедактораИзображений.Цвет) return true;
        if (режимКартинки == РежимРедактораИзображений.Нормали)
        {
            if (!просмотрНормалейИзВысот) return true;
            if (!Application.isBatchMode && !EditorUtility.DisplayDialog("Сохранить нормали",
                "Преобразовать просмотр высоты в нормали? Слои каждого кадра будут объединены.", "Преобразовать", "Отмена")) return false;
            ПреобразоватьРежим(); return true;
        }
        if (слои.Any(l => l.кадры.Any(p => p.Any(c => !c.r.Equals(c.g) || c.r != c.b)))) ПреобразоватьРежим();
        return true;
    }

    void ПреобразоватьРежим()
    {
        Запомнить(); СинхронизироватьБуфер();
        if (режимКартинки == РежимРедактораИзображений.Нормали)
        {
            var layer = new Слой { имя = "Нормали" };
            for (int k = 0; k < кадрыПроекта.Count; k++) layer.кадры.Add(НормалиИзВысот(СобратьКадр(k, false)));
            слои = new System.Collections.Generic.List<Слой> { layer }; слой = 0;
        }
        else foreach (var layer in слои)
            for (int k = 0; k < layer.кадры.Count; k++) layer.кадры[k] = layer.кадры[k].Select(Серый).ToArray();
        пиксели = слои[слой].кадры[кадр];
        просмотрНормалейИзВысот = false;
        изменено = true; нужноОбновитьХолст = true; Repaint();
    }
}
#endif
