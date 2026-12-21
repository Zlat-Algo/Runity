#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public partial class РедакторКартинок
{
    Texture2D кругЦветов;
    bool второйАктивен, показыватьИсторию, режимПравкиПалитры;
    int редактируемыйОбразец = -1, числоЦветовИзКартинки = 16;
    Color цветОбразца;
    ПалитраRunity общаяПалитра;
    readonly List<Color> историяЦветов = new();

    void ИсторияЦветовИзНастроек()
    {
        историяЦветов.Clear();
        foreach (string hex in рабочие.история)
            if (ColorUtility.TryParseHtmlString("#" + hex, out var c)) историяЦветов.Add(c);
    }
    void ЗаписатьИсториюЦветов()
    {
        рабочие.история.Clear();
        foreach (Color c in историяЦветов) рабочие.история.Add(ColorUtility.ToHtmlStringRGBA(c));
    }
    void ЗапомнитьЦвет(Color c)
    {
        string hex = ColorUtility.ToHtmlStringRGBA(c);
        историяЦветов.RemoveAll(x => ColorUtility.ToHtmlStringRGBA(x) == hex);
        историяЦветов.Insert(0, c);
        if (историяЦветов.Count > 32) историяЦветов.RemoveAt(историяЦветов.Count - 1);
        СохранитьРабочееМесто();
    }
    Color АктивныйЦвет { get => второйАктивен ? второй : основной; set { if (второйАктивен) второй = value; else основной = value; } }
    static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGBA(c);

    void ОсвободитьЦвета()
    {
        if (кругЦветов != null) DestroyImmediate(кругЦветов);
        кругЦветов = null;
    }
    Texture2D КругЦветов()
    {
        if (кругЦветов != null) return кругЦветов;
        const int n = 128;
        var pixels = new Color32[n * n];
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            float dx = (x + .5f - n / 2f) / (n / 2f - 1), dy = (y + .5f - n / 2f) / (n / 2f - 1);
            float radius = Mathf.Sqrt(dx * dx + dy * dy);
            if (radius > 1) continue;
            float hue = Mathf.Repeat(Mathf.Atan2(dy, dx) / (2 * Mathf.PI), 1);
            pixels[y * n + x] = Color.HSVToRGB(hue, radius, 1);
        }
        кругЦветов = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear };
        кругЦветов.SetPixels32(pixels); кругЦветов.Apply(false, true);
        return кругЦветов;
    }
    void ВыбратьНаКруге(Rect r)
    {
        Event e = Event.current;
        int id = GUIUtility.GetControlID(FocusType.Passive, r);
        Vector2 d = (e.mousePosition - r.center) / (r.width / 2);
        if (e.type == EventType.Repaint)
        {
            GUI.DrawTexture(r, КругЦветов(), ScaleMode.StretchToFill, true);
            Color.RGBToHSV(АктивныйЦвет, out float h, out float s, out _);
            float a = h * 2 * Mathf.PI;
            Vector2 p = r.center + new Vector2(Mathf.Cos(a), -Mathf.Sin(a)) * (s * r.width / 2);
            EditorGUI.DrawRect(new Rect(p.x - 4, p.y - 4, 8, 8), Color.black);
            EditorGUI.DrawRect(new Rect(p.x - 2, p.y - 2, 4, 4), Color.white);
        }
        if (e.type == EventType.MouseDown && r.Contains(e.mousePosition) && d.sqrMagnitude <= 1 && (e.button == 0 || e.button == 1))
        { второйАктивен = e.button == 1; GUIUtility.hotControl = id; e.Use(); }
        else if (GUIUtility.hotControl == id && e.type == EventType.MouseUp)
        { GUIUtility.hotControl = 0; ЗапомнитьЦвет(АктивныйЦвет); e.Use(); }
        else if (GUIUtility.hotControl != id || (e.type != EventType.MouseDrag && e.type != EventType.Used)) return;
        if (GUIUtility.hotControl == id)
        {
            Color.RGBToHSV(АктивныйЦвет, out _, out _, out float v);
            float h = Mathf.Repeat(Mathf.Atan2(-d.y, d.x) / (2 * Mathf.PI), 1);
            Color c = Color.HSVToRGB(h, Mathf.Clamp01(d.magnitude), v); c.a = АктивныйЦвет.a;
            АктивныйЦвет = c;
            if (e.type != EventType.Used) e.Use();
            Repaint();
        }
    }

    List<Color> ТекущаяПалитра => общаяПалитра != null ? общаяПалитра.цвета ??= new() : палитра;
    void ИзменитьПалитру(Action action)
    {
        if (общаяПалитра != null) Undo.RecordObject(общаяПалитра, "Изменить палитру Runity");
        action();
        if (общаяПалитра != null) { EditorUtility.SetDirty(общаяПалитра); AssetDatabase.SaveAssetIfDirty(общаяПалитра); }
        else СохранитьРабочееМесто();
        Repaint();
    }
    void СоздатьОбщуюПалитру()
    {
        string path = EditorUtility.SaveFilePanelInProject("Сохранить палитру", "Палитра", "asset", "Выберите имя общей палитры.");
        if (string.IsNullOrEmpty(path)) return;
        if (AssetDatabase.LoadMainAssetAtPath(path) != null) { EditorUtility.DisplayDialog("Палитра", "Выберите новое имя.", "Закрыть"); return; }
        var asset = CreateInstance<ПалитраRunity>();
        asset.цвета = new List<Color>(ТекущаяПалитра);
        AssetDatabase.CreateAsset(asset, path); AssetDatabase.SaveAssets();
        общаяПалитра = asset; редактируемыйОбразец = -1; СохранитьРабочееМесто(); Repaint();
    }

    // Частые цвета выбираются из квантованной гистограммы. Средний цвет корзины сохраняет оттенки.
    static List<Color> ИзвлечьПалитру(Color32[] pixels, int count)
    {
        var bins = new Dictionary<int, (long r, long g, long b, long a, int n)>();
        foreach (Color32 c in pixels)
        {
            if (c.a == 0) continue;
            int key = (c.r >> 3) | ((c.g >> 3) << 5) | ((c.b >> 3) << 10) | ((c.a >> 4) << 15);
            bins.TryGetValue(key, out var b);
            bins[key] = (b.r + c.r, b.g + c.g, b.b + c.b, b.a + c.a, b.n + 1);
        }
        return bins.OrderByDescending(x => x.Value.n).ThenBy(x => x.Key).Take(Mathf.Max(1, count))
            .Select(x => { var b = x.Value; return (Color)new Color32((byte)(b.r / b.n), (byte)(b.g / b.n), (byte)(b.b / b.n), (byte)(b.a / b.n)); }).ToList();
    }
    void ПалитраИзИзображения()
    {
        if (пиксели == null) return;
        var colors = ИзвлечьПалитру(СобратьКадр(кадр, false), числоЦветовИзКартинки);
        if (colors.Count == 0) { ShowNotification(new GUIContent("В кадре нет непрозрачных пикселей")); return; }
        ИзменитьПалитру(() => { ТекущаяПалитра.Clear(); ТекущаяПалитра.AddRange(colors); редактируемыйОбразец = -1; });
    }
    void ВыборОбразца(Rect r, Color c, int index, bool history)
    {
        Фон(r, ЦветРазделителя);
        Фон(new Rect(r.x + 1, r.y + 1, r.width - 2, r.height - 2), c);
        Event e = Event.current;
        if (e.type != EventType.MouseDown || !r.Contains(e.mousePosition)) return;
        if (!history && e.button == 0 && (режимПравкиПалитры || e.clickCount == 2))
        { редактируемыйОбразец = index; цветОбразца = c; e.Use(); return; }
        if (e.button == 0 || e.button == 1)
        {
            if (e.button == 0) { основной = c; второйАктивен = false; }
            else { второй = c; второйАктивен = true; }
            ЗапомнитьЦвет(c); e.Use();
        }
        else if (!history && e.button == 2) { редактируемыйОбразец = index; цветОбразца = c; e.Use(); }
    }
    float СеткаЦветов(Rect r, IReadOnlyList<Color> colors, bool history)
    {
        const float size = 23, gap = 2;
        int cols = Mathf.Max(1, Mathf.FloorToInt((r.width + gap) / (size + gap)));
        int first = Mathf.Max(0, Mathf.FloorToInt((прокруткаЦветов.y - r.y) / 25) * cols);
        int last = Mathf.Min(colors.Count, (Mathf.CeilToInt((прокруткаЦветов.y + 1000 - r.y) / 25) + 1) * cols);
        for (int i = first; i < last; i++)
            ВыборОбразца(new Rect(r.x + (i % cols) * (size + gap), r.y + (i / cols) * (size + gap), size, size), colors[i], i, history);
        return Mathf.CeilToInt(colors.Count / (float)cols) * (size + gap);
    }
    static float ПолзунокЦвета(Rect r, string label, float value)
    {
        float labelWidth = Mathf.Min(44, r.width * .46f);
        GUI.Label(СледующийЭлемент(ref r, labelWidth), new GUIContent(label, value.ToString("0.00")), EditorStyles.miniLabel);
        return GUI.HorizontalSlider(new Rect(r.x, r.y + 3, r.width, r.height - 4), value, 0, 1);
    }

    void ПанельЦветов(Rect r)
    {
        float width = Mathf.Max(80, r.width - 19);
        bool horizontal = width >= 195;
        bool tight = horizontal && width < 300;
        float wheelSize = Mathf.Min(horizontal ? (width >= 390 ? 116 : 88) : 110, width - 12);
        int cols = Mathf.Max(1, Mathf.FloorToInt((width - 8) / 25));
        int paletteRows = Mathf.CeilToInt(ТекущаяПалитра.Count / (float)cols);
        int historyRows = показыватьИсторию ? Mathf.CeilToInt(историяЦветов.Count / (float)cols) : 0;
        float controlsHeight = horizontal ? Mathf.Max(wheelSize + 8, 137) : wheelSize + 142;
        float content = controlsHeight + 100 + (paletteRows + historyRows) * 25 + (редактируемыйОбразец >= 0 ? 26 : 0);
        прокруткаЦветов = GUI.BeginScrollView(r, прокруткаЦветов, new Rect(0, 0, width, content), false, false);
        Rect wheel = new Rect(horizontal ? 5 : (width - wheelSize) / 2, 5, wheelSize, wheelSize);
        ВыбратьНаКруге(wheel);
        float x = horizontal ? wheel.xMax + 8 : 5;
        float y = horizontal ? 5 : wheel.yMax + 4;
        float w = horizontal ? width - x - 5 : width - 10;
        Rect swatches = tight ? new Rect(5, wheel.yMax + 3, width - 10, 22) : new Rect(x, y, w, 22);
        float swatchWidth = swatches.width;
        Rect bars = new Rect(swatches.x, swatches.y + 23, swatchWidth, 15);
        if (GUI.Toggle(СледующийЭлемент(ref swatches, swatchWidth / 2 - 2), !второйАктивен, new GUIContent("Основной", "Левая кнопка мыши"), EditorStyles.miniButton)) второйАктивен = false;
        if (GUI.Toggle(swatches, второйАктивен, new GUIContent("Второй", "Правая кнопка мыши"), EditorStyles.miniButton)) второйАктивен = true;
        Фон(new Rect(bars.x, bars.y, swatchWidth / 2 - 2, 15), основной);
        Фон(new Rect(bars.x + swatchWidth / 2 + 2, bars.y, swatchWidth / 2 - 2, 15), второй);
        Color c = АктивныйЦвет;
        EditorGUI.BeginChangeCheck();
        float labelWidth = EditorGUIUtility.labelWidth;
        EditorGUIUtility.labelWidth = Mathf.Min(40, w * .40f);
        c = EditorGUI.ColorField(new Rect(x, y + (tight ? 0 : 42), w, 20), new GUIContent("Цвет", "Открыть стандартный выбор цвета Unity"), c);
        Color.RGBToHSV(c, out float h, out float s, out float v);
        EditorGUIUtility.labelWidth = Mathf.Min(48, w * .42f);
        float value = tight ? ПолзунокЦвета(new Rect(x, y + 23, w, 18), "Яркость", v) :
            EditorGUI.Slider(new Rect(x, y + 64, w, 18), new GUIContent("Яркость"), v, 0, 1);
        float alpha = tight ? ПолзунокЦвета(new Rect(x, y + 43, w, 18), "Альфа", c.a) :
            EditorGUI.Slider(new Rect(x, y + 84, w, 18), new GUIContent("Альфа"), c.a, 0, 1);
        EditorGUIUtility.labelWidth = labelWidth;
        string hex = EditorGUI.DelayedTextField(new Rect(x, y + (tight ? 64 : 104), w, 20), Hex(c));
        if (EditorGUI.EndChangeCheck())
        {
            if (hex != Hex(c) && ColorUtility.TryParseHtmlString(hex, out var parsed)) c = parsed;
            else { c = Color.HSVToRGB(h, s, value); c.a = alpha; }
            АктивныйЦвет = c; ЗапомнитьЦвет(c);
        }
        y = controlsHeight + 3;
        Разделитель(new Rect(4, y, width - 8, 1)); y += 4;
        Rect paletteRow = new Rect(5, y, width - 10, 21);
        GUI.Label(СледующийЭлемент(ref paletteRow, 58), "Палитра", EditorStyles.boldLabel);
        if (GUI.Button(СледующийЭлемент(ref paletteRow, 24), new GUIContent("+", "Добавить активный цвет"), EditorStyles.miniButton))
            ИзменитьПалитру(() => { if (!ТекущаяПалитра.Contains(АктивныйЦвет)) ТекущаяПалитра.Add(АктивныйЦвет); });
        if (GUI.Button(СледующийЭлемент(ref paletteRow, 28), new GUIContent("▾", "Редактировать палитру"), EditorStyles.miniButton))
        {
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("Сохранить как общую…"), false, СоздатьОбщуюПалитру);
            menu.AddItem(new GUIContent("Редактировать образцы"), режимПравкиПалитры, () => { режимПравкиПалитры = !режимПравкиПалитры; редактируемыйОбразец = -1; Repaint(); });
            menu.AddItem(new GUIContent("Локальная палитра"), общаяПалитра == null, () => { общаяПалитра = null; редактируемыйОбразец = -1; Repaint(); });
            menu.AddItem(new GUIContent("Из текущего кадра"), false, ПалитраИзИзображения);
            menu.AddItem(new GUIContent("Очистить"), false, () => ИзменитьПалитру(() => ТекущаяПалитра.Clear()));
            menu.ShowAsContext();
        }
        if (GUI.Button(СледующийЭлемент(ref paletteRow, 25), new GUIContent("⇄", "Поменять основной и второй цвета (X)"), EditorStyles.miniButton)) ПоменятьЦвета();
        y += 23;
        var shared = EditorGUI.ObjectField(new Rect(5, y, width - 10, 20), new GUIContent("Общая"), общаяПалитра, typeof(ПалитраRunity), false) as ПалитраRunity;
        if (shared != общаяПалитра) { общаяПалитра = shared; редактируемыйОбразец = -1; СохранитьРабочееМесто(); }
        y += 23;
        y += СеткаЦветов(new Rect(5, y, width - 10, 0), ТекущаяПалитра, false);
        if (редактируемыйОбразец >= 0 && редактируемыйОбразец < ТекущаяПалитра.Count)
        {
            Rect edit = new Rect(5, y, width - 10, 21);
            цветОбразца = EditorGUI.ColorField(СледующийЭлемент(ref edit, Mathf.Max(40, edit.width - 54)), цветОбразца);
            if (GUI.Button(СледующийЭлемент(ref edit, 24), new GUIContent("✓", "Применить цвет"), EditorStyles.miniButton))
                ИзменитьПалитру(() => { ТекущаяПалитра[редактируемыйОбразец] = цветОбразца; редактируемыйОбразец = -1; });
            if (GUI.Button(edit, new GUIContent("−", "Удалить образец"), EditorStyles.miniButton))
                ИзменитьПалитру(() => { ТекущаяПалитра.RemoveAt(редактируемыйОбразец); редактируемыйОбразец = -1; });
            y += 26;
        }
        Rect extract = new Rect(5, y + 2, width - 10, 20);
        числоЦветовИзКартинки = Mathf.Clamp(EditorGUI.IntField(СледующийЭлемент(ref extract, 42), числоЦветовИзКартинки), 1, 256);
        if (GUI.Button(extract, "Из кадра", EditorStyles.miniButton)) ПалитраИзИзображения();
        y += 25;
        показыватьИсторию = GUI.Toggle(new Rect(5, y, width - 10, 20), показыватьИсторию, "История цветов", EditorStyles.foldout);
        y += 22;
        if (показыватьИсторию) СеткаЦветов(new Rect(5, y, width - 10, 0), историяЦветов, true);
        GUI.EndScrollView();
    }
}
#endif
