#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public partial class РедакторКартинок
{
    [Serializable]
    sealed class НастройкиИнструмента
    {
        public float размер = 8, жёсткость = .8f, непрозрачность = 1, допуск = .1f;
        public bool залитые, везде, всеСлои = true;
    }

    [Serializable]
    sealed class РабочиеНастройки
    {
        public float ширинаПанели = 244, ширинаИнструментов = 146, высотаЦветов = 330, высотаШкалы = 186, высотаДокера = 220;
        public bool подписи = true, инструменты = true, цвета = true, просмотр = true, шкала = true;
        public bool свернутыЦвета, свернутПросмотр, свернутаШкала;
        public bool палитраЗагружена;
        public string основной, второй;
        public string общаяПалитра;
        public bool соседние, плиткиПросмотра, вписанныйПросмотр = true;
        public int до = 1, после = 1;
        public float прозрачность = .2f, масштабПросмотра = 1;
        public int вкладка = 2;
        public List<НастройкиИнструмента> инструментыПоОтдельности = new();
        public List<string> образцы = new(), история = new();
    }

    РабочиеНастройки рабочие = new();
    bool показыватьПредпросмотр = true;
    int перетаскиваемаяГраница;
    Vector2 началоГраницы, размерГраницы, прокруткаЦветов, прокруткаПросмотра;
    string КлючРабочегоМеста => "Runity.ImageEditor.Workspace." + Hash128.Compute(Application.dataPath);
    static float Ограничить(float value, float min, float max) =>
        float.IsNaN(value) || float.IsInfinity(value) ? min : Mathf.Clamp(value, min, Mathf.Max(min, max));

    void ЗагрузитьРабочееМесто()
    {
        string json = EditorPrefs.GetString(КлючРабочегоМеста, "");
        try { рабочие = string.IsNullOrEmpty(json) ? new РабочиеНастройки() : JsonUtility.FromJson<РабочиеНастройки>(json); }
        catch (ArgumentException) { рабочие = new РабочиеНастройки(); }
        рабочие ??= new РабочиеНастройки();
        рабочие.инструментыПоОтдельности ??= new();
        рабочие.образцы ??= new();
        рабочие.история ??= new();
        while (рабочие.инструментыПоОтдельности.Count < Enum.GetValues(typeof(ИнструментКартинки)).Length)
        {
            var settings = new НастройкиИнструмента();
            if (рабочие.инструментыПоОтдельности.Count == (int)ИнструментКартинки.Карандаш) settings.размер = 1;
            рабочие.инструментыПоОтдельности.Add(settings);
        }
        if (рабочие.палитраЗагружена || рабочие.образцы.Count > 0)
        {
            палитра.Clear();
            foreach (string hex in рабочие.образцы)
                if (ColorUtility.TryParseHtmlString("#" + hex, out var c)) палитра.Add(c);
        }
        ИсторияЦветовИзНастроек();
        if (ColorUtility.TryParseHtmlString("#" + рабочие.основной, out var primary)) основной = primary;
        if (ColorUtility.TryParseHtmlString("#" + рабочие.второй, out var secondary)) второй = secondary;
        if (!string.IsNullOrEmpty(рабочие.общаяПалитра))
            общаяПалитра = AssetDatabase.LoadAssetAtPath<ПалитраRunity>(AssetDatabase.GUIDToAssetPath(рабочие.общаяПалитра));
        соседниеКадры = рабочие.соседние;
        соседейДо = Mathf.Clamp(рабочие.до, 0, 4); соседейПосле = Mathf.Clamp(рабочие.после, 0, 4);
        прозрачностьСоседей = Ограничить(рабочие.прозрачность, 0, 1);
        повторПросмотра = рабочие.плиткиПросмотра; вписатьПросмотр = рабочие.вписанныйПросмотр;
        масштабПросмотра = Ограничить(рабочие.масштабПросмотра, .05f, 64);
        показыватьПредпросмотр = рабочие.просмотр;
        панельОткрыта = рабочие.шкала;
        ВосстановитьНастройкиИнструмента();
    }

    void СохранитьРабочееМесто()
    {
        рабочие.просмотр = показыватьПредпросмотр;
        рабочие.шкала = панельОткрыта;
        рабочие.палитраЗагружена = true;
        рабочие.основной = ColorUtility.ToHtmlStringRGBA(основной);
        рабочие.второй = ColorUtility.ToHtmlStringRGBA(второй);
        рабочие.общаяПалитра = общаяПалитра == null ? "" : AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(общаяПалитра));
        рабочие.соседние = соседниеКадры; рабочие.до = соседейДо; рабочие.после = соседейПосле;
        рабочие.прозрачность = прозрачностьСоседей;
        рабочие.плиткиПросмотра = повторПросмотра; рабочие.вписанныйПросмотр = вписатьПросмотр;
        рабочие.масштабПросмотра = масштабПросмотра;
        рабочие.образцы.Clear();
        foreach (Color c in палитра) рабочие.образцы.Add(ColorUtility.ToHtmlStringRGBA(c));
        ЗаписатьИсториюЦветов();
        EditorPrefs.SetString(КлючРабочегоМеста, JsonUtility.ToJson(рабочие));
    }

    void СохранитьНастройкиИнструмента()
    {
        if (рабочие.инструментыПоОтдельности.Count <= (int)инструмент) return;
        var s = рабочие.инструментыПоОтдельности[(int)инструмент] ??= new НастройкиИнструмента();
        s.размер = размер; s.жёсткость = жёсткость; s.непрозрачность = непрозрачность; s.допуск = допуск;
        s.залитые = залитыеФигуры; s.везде = заливкаВезде; s.всеСлои = братьСоВсехСлоёв;
        СохранитьРабочееМесто();
    }

    void ВосстановитьНастройкиИнструмента()
    {
        var s = рабочие.инструментыПоОтдельности[(int)инструмент] ??= new НастройкиИнструмента();
        размер = Ограничить(s.размер, 1, 300); жёсткость = Ограничить(s.жёсткость, 0, 1);
        непрозрачность = Ограничить(s.непрозрачность, .01f, 1); допуск = Ограничить(s.допуск, 0, 1);
        залитыеФигуры = s.залитые; заливкаВезде = s.везде; братьСоВсехСлоёв = s.всеСлои;
    }

    void ОсвободитьИнтерфейс()
    {
        СохранитьРабочееМесто();
        ОсвободитьЦвета();
        ОсвободитьПросмотр();
    }

    static Rect Полоса(Rect r, float width) => new Rect(r.x, r.y, width, r.height);
    static Rect СледующийЭлемент(ref Rect row, float width, float gap = 3)
    {
        Rect r = new Rect(row.x, row.y, Mathf.Min(width, Mathf.Max(0, row.width)), row.height);
        row.x += r.width + gap; row.width = Mathf.Max(0, row.width - r.width - gap);
        return r;
    }
    static Rect Строка(Rect r, float y, float h) => new Rect(r.x, r.y + y, r.width, h);
    static void Фон(Rect r, Color color) { if (Event.current.type == EventType.Repaint) EditorGUI.DrawRect(r, color); }
    static Color ЦветРазделителя => EditorGUIUtility.isProSkin ? new Color(.16f, .16f, .16f) : new Color(.55f, .55f, .55f);
    static Color ЦветВыбора => EditorGUIUtility.isProSkin ? new Color(.20f, .38f, .55f) : new Color(.52f, .73f, .92f);
    static void Разделитель(Rect r) => Фон(r, ЦветРазделителя);

    void Граница(Rect r, int id, bool vertical)
    {
        Разделитель(r);
        EditorGUIUtility.AddCursorRect(r, vertical ? MouseCursor.ResizeHorizontal : MouseCursor.ResizeVertical);
        Event e = Event.current;
        if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition))
        {
            перетаскиваемаяГраница = id; началоГраницы = e.mousePosition;
            размерГраницы = new Vector2(id == 5 ? рабочие.ширинаИнструментов : рабочие.ширинаПанели, id == 2 ? рабочие.высотаЦветов : id == 3 ? рабочие.высотаШкалы : рабочие.высотаДокера);
            if (id == 2) размерГраницы.y = рабочие.высотаЦветов;
            e.Use();
        }
        else if (перетаскиваемаяГраница == id && e.type == EventType.MouseDrag)
        {
            Vector2 d = e.mousePosition - началоГраницы;
            if (id == 1) рабочие.ширинаПанели = Mathf.Clamp(размерГраницы.x - d.x, 190, Mathf.Max(190, position.width - 300));
            if (id == 2) рабочие.высотаЦветов = Mathf.Clamp(размерГраницы.y + d.y, 115, Mathf.Max(115, r.yMax + 100));
            if (id == 3) рабочие.высотаШкалы = Mathf.Clamp(размерГраницы.y - d.y, 90, Mathf.Max(90, position.height - 210));
            if (id == 4) рабочие.высотаДокера = Mathf.Clamp(размерГраницы.y - d.y, 100, Mathf.Max(100, position.height - 210));
            if (id == 5) рабочие.ширинаИнструментов = Mathf.Clamp(размерГраницы.x + d.x, 90, Mathf.Min(210, position.width - 260));
            e.Use(); Repaint();
        }
        else if (перетаскиваемаяГраница == id && e.type == EventType.MouseUp)
        { перетаскиваемаяГраница = 0; СохранитьРабочееМесто(); e.Use(); }
    }

    bool ЗаголовокПанели(Rect r, string title, bool open)
    {
        Фон(r, EditorGUIUtility.isProSkin ? new Color(.24f, .24f, .24f) : new Color(.76f, .76f, .76f));
        return GUI.Button(r, new GUIContent((open ? "▾  " : "▸  ") + title, "Свернуть или развернуть панель"), EditorStyles.label) ? !open : open;
    }

    void РабочееМесто()
    {
        Rect window = new Rect(0, 0, position.width, position.height);
        ОбработатьПеретаскиваниеАссета(window);
        ВерхняяПанель(Строка(window, 0, 28));
        if (!холстВРазметке)
        {
            ЭкранСоздания(new Rect(0, 29, window.width, Mathf.Max(0, window.height - 29)), false);
            return;
        }
        if (показатьСоздание)
        {
            ЭкранСоздания(new Rect(0, 29, window.width, Mathf.Max(0, window.height - 29)), true);
            return;
        }
        bool shapeOptions = инструментВРазметке == ИнструментКартинки.Прямоугольник ||
            инструментВРазметке == ИнструментКартинки.Овал || инструментВРазметке == ИнструментКартинки.Заливка;
        float contextHeight = (window.width < 760 ? 56 : 30) + (shapeOptions ? 26 : 0);
        КонтекстИнструмента(Строка(window, 29, contextHeight));
        const float status = 21, split = 5, tab = 25;
        float top = 30 + contextHeight;
        if (режимКартинки != РежимРедактораИзображений.Цвет)
        {
            float h = режимКартинки == РежимРедактораИзображений.Нормали && window.width < 510 ? 50 : 26;
            КонтекстРежима(Строка(window, top, h)); top += h;
        }
        if (показатьРазмер)
        { ПанельРазмера(Строка(window, top, 28)); top += 28; }
        float bottom = window.height - status;
        bool wide = window.width >= 900;
        float dock = 0;
        if (wide && панельОткрыта) dock = рабочие.свернутаШкала ? 31 : Mathf.Min(рабочие.высотаШкалы, Mathf.Max(90, (bottom - top) * .45f));
        if (!wide)
        {
            рабочие.вкладка = Mathf.Clamp(рабочие.вкладка, 0, 2);
            bool open = рабочие.вкладка == 0 ? рабочие.цвета : рабочие.вкладка == 1 ? показыватьПредпросмотр : панельОткрыта;
            dock = tab + (open ? Mathf.Min(рабочие.высотаДокера, Mathf.Max(70, (bottom - top) * .48f)) + split : 0);
        }
        float centerBottom = Mathf.Max(top + 30, bottom - dock);
        Rect center = new Rect(0, top, window.width, centerBottom - top);
        bool toolLabels = рабочие.инструменты && рабочие.подписи;
        bool compactTools = center.height < ВысотаПанелиИнструментов(toolLabels);
        float railWidth = рабочие.инструменты ? (toolLabels
            ? Mathf.Clamp((compactTools ? Mathf.Max(190, рабочие.ширинаИнструментов) : рабочие.ширинаИнструментов), 90, Mathf.Min(210, Mathf.Max(90, window.width - 260)))
            : compactTools ? 78 : 42) : 0;
        Rect rail = Полоса(center, railWidth);
        if (рабочие.инструменты) ПанельИнструментов(rail, toolLabels);
        float railSplit = рабочие.инструменты ? (toolLabels ? 5 : 1) : 0;
        if (toolLabels) Граница(new Rect(rail.xMax, rail.y, railSplit, rail.height), 5, true);
        else if (railSplit > 0) Разделитель(new Rect(rail.xMax, rail.y, railSplit, rail.height));
        float side = wide && (рабочие.цвета || показыватьПредпросмотр) ? Mathf.Clamp(рабочие.ширинаПанели, 190, Mathf.Max(190, window.width - railWidth - 260)) : 0;
        Rect canvas = new Rect(rail.xMax + railSplit, center.y, Mathf.Max(10, window.width - railWidth - railSplit - side - (side > 0 ? split : 0)), center.height);
        Холст(canvas);
        if (side > 0)
        {
            Rect divider = new Rect(canvas.xMax, center.y, split, center.height);
            Граница(divider, 1, true);
            Rect sideRect = new Rect(divider.xMax, center.y, side, center.height);
            БоковыеПанели(sideRect);
        }
        if (wide && dock > 0)
        {
            Rect divider = new Rect(0, centerBottom, window.width, split);
            if (рабочие.свернутаШкала) Разделитель(divider); else Граница(divider, 3, false);
            ПанельПроекта(new Rect(0, divider.yMax, window.width, Mathf.Max(0, bottom - divider.yMax)));
        }
        else if (!wide)
        {
            Rect bar = new Rect(0, bottom - dock, window.width, tab);
            Rect row = bar;
            string[] names = { "Цвета", "Просмотр", "Слои и кадры" };
            for (int i = 0; i < names.Length; i++)
            {
                bool open = i == 0 ? рабочие.цвета : i == 1 ? показыватьПредпросмотр : панельОткрыта;
                if (GUI.Button(СледующийЭлемент(ref row, Mathf.Min(112, window.width / 3)),
                    names[i], рабочие.вкладка == i && open ? EditorStyles.toolbarButton : EditorStyles.toolbarDropDown))
                {
                    bool same = рабочие.вкладка == i;
                    рабочие.вкладка = i; УстановитьВкладку(i, !(same && open));
                }
            }
            if (dock > tab)
            {
                Rect divider = new Rect(0, bar.yMax, window.width, split);
                Граница(divider, 4, false);
                Rect body = new Rect(0, divider.yMax, window.width, Mathf.Max(0, bottom - divider.yMax));
                if (рабочие.вкладка == 0) ПанельЦветов(body);
                else if (рабочие.вкладка == 1) ПанельПредпросмотра(body);
                else ПанельПроекта(body);
            }
        }
        СтрокаСостояния(new Rect(0, bottom, window.width, status));
    }

    void ОбработатьПеретаскиваниеАссета(Rect r)
    {
        Event e = Event.current;
        if ((e.type != EventType.DragUpdated && e.type != EventType.DragPerform) || !r.Contains(e.mousePosition)) return;
        foreach (var asset in DragAndDrop.objectReferences)
        {
            if (!(asset is Texture2D || asset is Sprite || asset is КадроваяАнимация)) continue;
            DragAndDrop.visualMode = DragAndDropVisualMode.Link;
            if (e.type == EventType.DragPerform)
            { DragAndDrop.AcceptDrag(); e.Use(); ЗагрузитьАссет(asset); GUIUtility.ExitGUI(); }
            e.Use(); return;
        }
    }

    void УстановитьВкладку(int index, bool open)
    {
        if (index == 0) рабочие.цвета = open;
        if (index == 1) показыватьПредпросмотр = open;
        if (index == 2) панельОткрыта = open;
        СохранитьРабочееМесто(); Repaint();
    }

    void БоковыеПанели(Rect r)
    {
        float y = r.y;
        if (рабочие.цвета)
        {
            Rect header = new Rect(r.x, y, r.width, 24);
            bool open = ЗаголовокПанели(header, "Цвета", !рабочие.свернутыЦвета);
            if (open == рабочие.свернутыЦвета) { рабочие.свернутыЦвета = !open; СохранитьРабочееМесто(); }
            y += 24;
            float height = !open ? 0 : показыватьПредпросмотр && !рабочие.свернутПросмотр ? Mathf.Clamp(рабочие.высотаЦветов, 80, Mathf.Max(80, r.height - 165)) : Mathf.Max(0, r.yMax - y - (показыватьПредпросмотр ? 24 : 0));
            if (height > 0) ПанельЦветов(new Rect(r.x, y, r.width, Mathf.Min(height, r.yMax - y)));
            y += height;
            if (open && показыватьПредпросмотр && !рабочие.свернутПросмотр && y < r.yMax) { Граница(new Rect(r.x, y, r.width, 5), 2, false); y += 5; }
        }
        if (показыватьПредпросмотр && y < r.yMax)
        {
            Rect header = new Rect(r.x, y, r.width, 24);
            bool open = ЗаголовокПанели(header, "Просмотр", !рабочие.свернутПросмотр);
            if (open == рабочие.свернутПросмотр) { рабочие.свернутПросмотр = !open; СохранитьРабочееМесто(); }
            if (open) ПанельПредпросмотра(new Rect(r.x, y + 24, r.width, Mathf.Max(0, r.yMax - y - 24)));
        }
    }
}
#endif
