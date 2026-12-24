#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public partial class РедакторКартинок
{
    Texture2D кругЦветов, кругНормалей;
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
    bool ЦветовойРежим => режимКартинки == РежимРедактораИзображений.Цвет;
    bool НаправлениеНормали => режимКартинки == РежимРедактораИзображений.Нормали && !просмотрНормалейИзВысот;
    Color ПривестиЦвет(Color c)
    {
        if (ЦветовойРежим) return c;
        if (НаправлениеНормали)
        {
            Vector3 n = new Vector3(c.r * 2 - 1, c.g * 2 - 1, Mathf.Max(0, c.b * 2 - 1));
            if (n.sqrMagnitude < .0001f) n = Vector3.forward;
            n.Normalize();
            return new Color(n.x * .5f + .5f, n.y * .5f + .5f, n.z * .5f + .5f, c.a);
        }
        float g = Яркость((Color32)c);
        return new Color(g, g, g, c.a);
    }
    Color ОсновнойЦвет { get => ПривестиЦвет(основной); set => основной = ПривестиЦвет(value); }
    Color ВторойЦвет { get => ПривестиЦвет(второй); set => второй = ПривестиЦвет(value); }
    Color АктивныйЦвет { get => второйАктивен ? ВторойЦвет : ОсновнойЦвет; set { if (второйАктивен) ВторойЦвет = value; else ОсновнойЦвет = value; } }
    static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGBA(c);
    static bool ПопробоватьHex(string text, out Color color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        text = text.Trim();
        return ColorUtility.TryParseHtmlString(text.StartsWith("#", StringComparison.Ordinal) ? text : "#" + text, out color);
    }

    void ОсвободитьЦвета()
    {
        if (кругЦветов != null) DestroyImmediate(кругЦветов);
        if (кругНормалей != null) DestroyImmediate(кругНормалей);
        кругЦветов = кругНормалей = null;
    }
    Texture2D КругНормалей()
    {
        if (кругНормалей != null) return кругНормалей;
        const int n = 128;
        var pixels = new Color32[n * n];
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            float dx = (x + .5f - n / 2f) / (n / 2f), dy = (y + .5f - n / 2f) / (n / 2f);
            float z2 = 1 - dx * dx - dy * dy;
            if (z2 < 0) continue;
            pixels[y * n + x] = new Color(dx * .5f + .5f, dy * .5f + .5f, Mathf.Sqrt(z2) * .5f + .5f);
        }
        кругНормалей = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear };
        кругНормалей.SetPixels32(pixels); кругНормалей.Apply(false, true);
        return кругНормалей;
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
            GUI.DrawTexture(r, НаправлениеНормали ? КругНормалей() : КругЦветов(), ScaleMode.StretchToFill, true);
            Color c = АктивныйЦвет;
            Color.RGBToHSV(c, out float h, out float s, out _);
            float a = h * 2 * Mathf.PI;
            Vector2 pos = НаправлениеНормали ? new Vector2(c.r * 2 - 1, 1 - c.g * 2) : new Vector2(Mathf.Cos(a), -Mathf.Sin(a)) * s;
            Vector2 p = r.center + pos * (r.width / 2);
            EditorGUI.DrawRect(new Rect(p.x - 4, p.y - 4, 8, 8), Color.black);
            EditorGUI.DrawRect(new Rect(p.x - 2, p.y - 2, 4, 4), Color.white);
        }
        if (e.type == EventType.MouseDown && r.Contains(e.mousePosition) && d.sqrMagnitude <= 1 && (e.button == 0 || e.button == 1))
        { второйАктивен = e.button == 1; GUIUtility.hotControl = id; e.Use(); }
        else if (GUIUtility.hotControl == id && e.type == EventType.MouseUp)
        { GUIUtility.hotControl = 0; e.Use(); СохранитьРабочееМесто(); }
        else if (GUIUtility.hotControl != id || (e.type != EventType.MouseDrag && e.type != EventType.Used)) return;
        if (GUIUtility.hotControl == id)
        {
            Color old = АктивныйЦвет, c;
            if (НаправлениеНормали)
            {
                Vector2 xy = Vector2.ClampMagnitude(new Vector2(d.x, -d.y), 1);
                c = new Color(xy.x * .5f + .5f, xy.y * .5f + .5f, Mathf.Sqrt(Mathf.Max(0, 1 - xy.sqrMagnitude)) * .5f + .5f);
            }
            else
            {
                Color.RGBToHSV(old, out _, out _, out float v);
                float h = Mathf.Repeat(Mathf.Atan2(-d.y, d.x) / (2 * Mathf.PI), 1);
                c = Color.HSVToRGB(h, Mathf.Clamp01(d.magnitude), v <= .0001f ? 1 : v);
            }
            c.a = old.a;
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
            второйАктивен = e.button == 1;
            АктивныйЦвет = c;
            СохранитьРабочееМесто(); e.Use(); Repaint();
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
        bool wheelVisible = ЦветовойРежим || НаправлениеНормали;
        float wheelSize = Mathf.Clamp(width * .43f, 65, 110);
        int cols = Mathf.Max(1, Mathf.FloorToInt((width - 8) / 25));
        int paletteRows = Mathf.CeilToInt(ТекущаяПалитра.Count / (float)cols);
        int historyRows = показыватьИсторию ? Mathf.CeilToInt(историяЦветов.Count / (float)cols) : 0;
        float controlsHeight = wheelVisible ? wheelSize + 73 : 115;
        float content = ЦветовойРежим ? controlsHeight + 105 + (paletteRows + historyRows) * 25 + (редактируемыйОбразец >= 0 ? 26 : 0) : controlsHeight + 5;
        прокруткаЦветов = GUI.BeginScrollView(r, прокруткаЦветов, new Rect(0, 0, width, content), false, false);
        Rect swatches = new Rect(5, 4, width - 10, 24);
        for (int i = 0; i < 2; i++)
        {
            bool second = i == 1;
            Rect button = СледующийЭлемент(ref swatches, (width - 13) / 2);
            bool active = второйАктивен == second;
            if (GUI.Button(button, new GUIContent("", "Выбрать цвет этой кнопки для яркости, альфы и HEX."), EditorStyles.miniButton))
            { второйАктивен = second; Repaint(); }
            Color border = EditorGUIUtility.isProSkin ? Color.white : Color.black;
            if (active) Фон(new Rect(button.x + 2, button.y + button.height - 3, button.width - 4, 2), border);
            Фон(new Rect(button.x + 4, button.y + 4, 17, 16), border);
            Фон(new Rect(button.x + 5, button.y + 5, 15, 14), second ? ВторойЦвет : ОсновнойЦвет);
            GUI.Label(new Rect(button.x + 25, button.y, Mathf.Max(1, button.width - 26), button.height),
                (active ? "✓ " : "") + (second ? "ПКМ" : "ЛКМ"), active ? EditorStyles.boldLabel : EditorStyles.miniLabel);
        }
        GUI.Label(new Rect(5, 29, width - 10, 17), new GUIContent("Круг и палитра: ЛКМ / ПКМ",
            "Нажмите нужной кнопкой на круг или палитру. Образцы выше выбирают цвет для ползунков и HEX."), EditorStyles.centeredGreyMiniLabel);
        float y = 47;
        Color c = АктивныйЦвет;
        if (wheelVisible)
        {
            Rect wheel = new Rect(5, y, wheelSize, wheelSize);
            ВыбратьНаКруге(wheel);
            c = АктивныйЦвет;
            float x = wheel.xMax + 6, w = Mathf.Max(1, width - x - 5);
            if (ЦветовойРежим)
            {
                Color.RGBToHSV(c, out float h, out float s, out float v);
                float value = ПолзунокЦвета(new Rect(x, y + 3, w, 20), "Яркость", v);
                if (!Mathf.Approximately(value, v))
                { Color next = Color.HSVToRGB(h, s, value); next.a = c.a; АктивныйЦвет = next; c = АктивныйЦвет; СохранитьРабочееМесто(); }
            }
            else GUI.Label(new Rect(x, y + 3, w, 38), new GUIContent("Направление", "Центр — прямо, край — наклон"), EditorStyles.wordWrappedMiniLabel);
            float alpha = ПолзунокЦвета(new Rect(x, y + 25, w, 20), "Альфа", c.a);
            if (!Mathf.Approximately(alpha, c.a)) { c.a = alpha; АктивныйЦвет = c; СохранитьРабочееМесто(); }
            y = wheel.yMax + 4;
        }
        else
        {
            float value = ПолзунокЦвета(new Rect(5, y, width - 10, 20), "Яркость", c.r);
            if (!Mathf.Approximately(value, c.r)) { c = new Color(value, value, value, c.a); АктивныйЦвет = c; СохранитьРабочееМесто(); }
            float alpha = ПолзунокЦвета(new Rect(5, y + 22, width - 10, 20), "Альфа", c.a);
            if (!Mathf.Approximately(alpha, c.a)) { c.a = alpha; АктивныйЦвет = c; СохранитьРабочееМесто(); }
            y += 44;
        }
        Rect hexRow = new Rect(5, y, width - 10, 20);
        GUI.Label(СледующийЭлемент(ref hexRow, 38), "HEX", EditorStyles.miniLabel);
        string hex = EditorGUI.DelayedTextField(hexRow, Hex(АктивныйЦвет));
        if (hex != Hex(АктивныйЦвет) && ПопробоватьHex(hex, out var parsed))
        { АктивныйЦвет = parsed; СохранитьРабочееМесто(); }
        if (!ЦветовойРежим) { GUI.EndScrollView(); return; }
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
        if (GUI.Button(СледующийЭлемент(ref paletteRow, 25), new GUIContent("⇄", "Поменять цвета ЛКМ и ПКМ (X)"), EditorStyles.miniButton)) ПоменятьЦвета();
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
