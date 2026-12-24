#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public partial class РедакторКартинок
{
    const int ВыборТекстуры = 72901, ВыборСпрайта = 72902, ВыборАнимации = 72903;

    void ВерхняяПанель(Rect r)
    {
        Фон(r, EditorGUIUtility.isProSkin ? new Color(.22f, .22f, .22f) : new Color(.78f, .78f, .78f));
        Event e = Event.current;
        if (e.type == EventType.ExecuteCommand && e.commandName == "ObjectSelectorClosed")
        {
            int id = EditorGUIUtility.GetObjectPickerControlID();
            if (id == ВыборТекстуры || id == ВыборСпрайта || id == ВыборАнимации)
            {
                Object selected = EditorGUIUtility.GetObjectPickerObject();
                if (selected != null) ЗагрузитьАссет(selected);
                e.Use(); GUIUtility.ExitGUI();
            }
        }
        Rect row = new Rect(r.x + 5, r.y + 3, r.width - 10, 22);
        if (GUI.Button(СледующийЭлемент(ref row, 51), new GUIContent("Файл ▾", "Создание, открытие и экспорт"), EditorStyles.toolbarDropDown))
        {
            var m = new GenericMenu();
            m.AddItem(new GUIContent("Создать изображение…"), false, () => { показатьСоздание = true; Repaint(); });
            m.AddItem(new GUIContent("Открыть текстуру…"), false, () => EditorGUIUtility.ShowObjectPicker<Texture2D>(null, false, "", ВыборТекстуры));
            m.AddItem(new GUIContent("Открыть спрайт…"), false, () => EditorGUIUtility.ShowObjectPicker<Sprite>(null, false, "", ВыборСпрайта));
            m.AddItem(new GUIContent("Открыть кадровую анимацию…"), false, () => EditorGUIUtility.ShowObjectPicker<КадроваяАнимация>(null, false, "", ВыборАнимации));
            m.AddItem(new GUIContent("Открыть старый формат…"), false, ОткрытьПроект);
            m.AddSeparator("");
            m.AddItem(new GUIContent("Собрать атлас из изображений…"), false, АтласКартинок.Открыть);
            if (пиксели != null)
            {
                m.AddSeparator("");
                m.AddItem(new GUIContent("Сохранить как…"), false, () => Сохранить(true));
                m.AddItem(new GUIContent("Экспорт кадра в PNG…"), false, ЭкспортPNG);
                m.AddItem(new GUIContent("Создать кадровую анимацию…"), false, СоздатьСвязаннуюАнимацию);
            }
            m.ShowAsContext();
        }
        if (r.width >= 540)
        {
            if (GUI.Button(СледующийЭлемент(ref row, 48), new GUIContent("Новая", "Создать изображение"), EditorStyles.toolbarButton))
            { показатьСоздание = true; Repaint(); }
            if (GUI.Button(СледующийЭлемент(ref row, 64), new GUIContent("Открыть ▾", "Открыть ассет из проекта"), EditorStyles.toolbarDropDown))
            {
                var m = new GenericMenu();
                m.AddItem(new GUIContent("Текстуру…"), false, () => EditorGUIUtility.ShowObjectPicker<Texture2D>(null, false, "", ВыборТекстуры));
                m.AddItem(new GUIContent("Спрайт…"), false, () => EditorGUIUtility.ShowObjectPicker<Sprite>(null, false, "", ВыборСпрайта));
                m.AddItem(new GUIContent("Кадровую анимацию…"), false, () => EditorGUIUtility.ShowObjectPicker<КадроваяАнимация>(null, false, "", ВыборАнимации));
                m.ShowAsContext();
            }
        }
        using (new EditorGUI.DisabledScope(пиксели == null))
        {
            if (GUI.Button(СледующийЭлемент(ref row, 69), new GUIContent("Сохранить", "Сохранить (Ctrl+S)"), EditorStyles.toolbarButton)) Сохранить(false);
            using (new EditorGUI.DisabledScope(отмена.Count == 0))
                if (GUI.Button(СледующийЭлемент(ref row, 26), new GUIContent("↶", "Отменить (Ctrl+Z)"), EditorStyles.toolbarButton)) Отменить();
            using (new EditorGUI.DisabledScope(повтор.Count == 0))
                if (GUI.Button(СледующийЭлемент(ref row, 26), new GUIContent("↷", "Повторить (Ctrl+Y)"), EditorStyles.toolbarButton)) Повторить();
        }
        if (пиксели != null && r.width >= 760)
        {
            if (GUI.Button(СледующийЭлемент(ref row, 80), new GUIContent("Картинка ▾", "Операции с изображением"), EditorStyles.toolbarDropDown)) МенюКартинки();
            if (GUI.Button(СледующийЭлемент(ref row, 80), new GUIContent("Выделение ▾", "Операции с выделением"), EditorStyles.toolbarDropDown)) МенюВыделения();
        }
        Rect right = new Rect(r.xMax - 103, r.y + 3, 99, 22);
        if (GUI.Button(СледующийЭлемент(ref right, 65), new GUIContent("Вид ▾", "Панели и масштаб"), EditorStyles.toolbarDropDown))
        {
            var m = new GenericMenu();
            m.AddItem(new GUIContent("Инструменты"), рабочие.инструменты, () => { рабочие.инструменты = !рабочие.инструменты; СохранитьРабочееМесто(); Repaint(); });
            m.AddItem(new GUIContent("Подписи инструментов"), рабочие.подписи, () => { рабочие.подписи = !рабочие.подписи; рабочие.инструменты = true; СохранитьРабочееМесто(); Repaint(); });
            m.AddItem(new GUIContent("Цвета"), рабочие.цвета, () => { УстановитьВкладку(0, !рабочие.цвета); рабочие.вкладка = 0; СохранитьРабочееМесто(); });
            m.AddItem(new GUIContent("Просмотр"), показыватьПредпросмотр, () => { УстановитьВкладку(1, !показыватьПредпросмотр); рабочие.вкладка = 1; СохранитьРабочееМесто(); });
            m.AddItem(new GUIContent("Слои и кадры"), панельОткрыта, () => { УстановитьВкладку(2, !панельОткрыта); рабочие.вкладка = 2; СохранитьРабочееМесто(); });
            if (пиксели != null)
            {
                m.AddSeparator("");
                m.AddItem(new GUIContent("Масштаб/Вписать"), false, ВписатьВОкно);
                m.AddItem(new GUIContent("Масштаб/1:1"), false, () => { масштаб = 1; сдвиг = Vector2.zero; Repaint(); });
                m.AddItem(new GUIContent("Сетка пикселей"), сеткаПикселей, () => { сеткаПикселей = !сеткаПикселей; Repaint(); });
            }
            m.ShowAsContext();
        }
        if (GUI.Button(СледующийЭлемент(ref right, 28), new GUIContent(maximized ? "▣" : "□", "Развернуть окно Unity"), EditorStyles.toolbarButton))
            maximized = !maximized;
    }

    void ЭкранСоздания(Rect r, bool закрываемый)
    {
        Фон(r, EditorGUIUtility.isProSkin ? new Color(.18f, .18f, .18f) : new Color(.72f, .72f, .72f));
        float w = Mathf.Min(410, r.width - 24);
        Rect box = new Rect(r.center.x - w / 2, r.y + Mathf.Max(8, (r.height - 205) / 2), w, 205);
        GUI.Box(box, GUIContent.none, EditorStyles.helpBox);
        Rect inner = new Rect(box.x + 12, box.y + 8, box.width - 24, 22);
        GUI.Label(inner, "Новое изображение", EditorStyles.boldLabel);
        GUI.Label(Строка(inner, 23, 20), "Прозрачный холст", EditorStyles.miniLabel);
        Rect dims = Строка(inner, 48, 22);
        GUI.Label(СледующийЭлемент(ref dims, 55), "Ширина");
        новаяШирина = EditorGUI.IntField(СледующийЭлемент(ref dims, 55), новаяШирина);
        GUI.Label(СледующийЭлемент(ref dims, 55), "Высота");
        новаяВысота = EditorGUI.IntField(СледующийЭлемент(ref dims, 55), новаяВысота);
        Rect presets = Строка(inner, 76, 22);
        foreach (int n in new[] { 16, 32, 64, 128, 256, 512 })
            if (GUI.Button(СледующийЭлемент(ref presets, Mathf.Min(48, (inner.width - 18) / 6)), n.ToString(), EditorStyles.miniButton)) новаяШирина = новаяВысота = n;
        bool valid = РазмерПроектаДопустим(новаяШирина, новаяВысота, 1, 1);
        if (!valid) GUI.Label(Строка(inner, 100, 20), "Размер превышает предел проекта.", EditorStyles.miniLabel);
        using (new EditorGUI.DisabledScope(!valid))
            if (GUI.Button(Строка(inner, 124, 25), "Создать изображение") &&
                (!изменено || EditorUtility.DisplayDialog("Редактор картинок", "Закрыть несохранённые изменения?", "Создать", "Отмена")))
            { Новая(новаяШирина, новаяВысота); показатьСоздание = false; панельОткрыта = рабочие.шкала; GUIUtility.ExitGUI(); }
        Rect open = Строка(inner, 155, 24);
        if (закрываемый) open.width -= 75;
        if (GUI.Button(open, "Открыть текстуру из проекта…"))
            EditorGUIUtility.ShowObjectPicker<Texture2D>(null, false, "", ВыборТекстуры);
        if (закрываемый && GUI.Button(new Rect(inner.xMax - 70, open.y, 70, open.height), "Отмена"))
        { показатьСоздание = false; GUIUtility.ExitGUI(); }
    }

    readonly System.Collections.Generic.Dictionary<string, Texture2D> значкиИнструментов = new();
    string папкаЗначков;
    Texture2D ЗначокИнструмента(string name)
    {
        string variant = EditorGUIUtility.isProSkin ? "d_" + name : name;
        if (значкиИнструментов.TryGetValue(variant, out var icon)) return icon;
        if (папкаЗначков == null)
        {
            var script = MonoScript.FromScriptableObject(this);
            string path = script == null ? "" : AssetDatabase.GetAssetPath(script);
            папкаЗначков = string.IsNullOrEmpty(path) ? "" : Path.GetDirectoryName(path).Replace('\\', '/') + "/ImageEditorIcons/";
        }
        icon = string.IsNullOrEmpty(папкаЗначков) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(папкаЗначков + variant + ".png");
        значкиИнструментов[variant] = icon;
        return icon;
    }
    static string ИконкаИнструмента(ИнструментКартинки tool) => tool switch
    {
        ИнструментКартинки.Кисть => "Grid.PaintTool", ИнструментКартинки.Карандаш => "Lucide.pencil",
        ИнструментКартинки.Ластик => "Grid.EraserTool", ИнструментКартинки.Заливка => "Grid.FillTool",
        ИнструментКартинки.Пипетка => "Lucide.pipette", ИнструментКартинки.Прямоугольник => "Grid.BoxTool",
        ИнструментКартинки.Линия => "Lucide.slash", ИнструментКартинки.Овал => "Lucide.circle",
        ИнструментКартинки.Выделение => "RectTool", ИнструментКартинки.Лассо => "Lucide.lasso",
        ИнструментКартинки.Перо => "Lucide.pentagon", ИнструментКартинки.Перемещение => "Grid.MoveTool",
        _ => "ViewToolMove"
    };

    static void ЗначокРетуши(Rect r, bool палец)
    {
        if (Event.current.type != EventType.Repaint) return;
        Color c = EditorGUIUtility.isProSkin ? new Color(.83f, .83f, .83f) : new Color(.20f, .20f, .20f);
        if (палец)
        {
            Vector2[] outline = { new(5, 15), new(3, 10), new(4, 9), new(7, 11), new(7, 3), new(9, 2),
                new(10, 4), new(10, 8), new(13, 7), new(16, 9), new(15, 15), new(12, 17), new(7, 17), new(5, 15) };
            for (int i = 1; i < outline.Length; i++) ЛинияGUI(r.position + outline[i - 1], r.position + outline[i], c, 1.4f);
        }
        else
        {
            for (int y = -2; y <= 2; y++) for (int x = -2; x <= 2; x++)
            {
                float d = x * x + y * y;
                if (d > 5) continue;
                Color dot = c; dot.a = 1 - d * .13f;
                EditorGUI.DrawRect(new Rect(r.center.x + x * 3 - 1, r.center.y + y * 3 - 1, 2, 2), dot);
            }
        }
    }

    static int ГруппаИнструмента(int i) => i == 0 ? 1 :
        кнопки[i].инструмент == ИнструментКартинки.Линия ? 2 :
        кнопки[i].инструмент == ИнструментКартинки.Выделение ? 3 : 0;

    static float ВысотаПанелиИнструментов(bool labels)
        => 27 + кнопки.Length * 29 + 3 * (labels ? 20 : 8);

    void ПанельИнструментов(Rect r, bool labels)
    {
        Rect fold = new Rect(r.x + 2, r.y + 2, r.width - 4, 22);
        if (GUI.Button(fold, new GUIContent(labels ? "‹" : "›", "Показать или скрыть подписи инструментов"), EditorStyles.toolbarButton))
        { рабочие.подписи = !labels; СохранитьРабочееМесто(); }
        Rect view = new Rect(r.x, r.y + 27, r.width - 1, Mathf.Max(0, r.height - 27));
        int columns = r.height < ВысотаПанелиИнструментов(labels) ? 2 : 1;
        float innerWidth = Mathf.Max(1, r.width - 2);
        // Group boundaries start a new row so that tools retain their order.
        float contentHeight = 0;
        int cell = 0;
        for (int i = 0; i < кнопки.Length; i++)
        {
            if (ГруппаИнструмента(i) != 0)
            {
                if (cell != 0) { contentHeight += 29; cell = 0; }
                contentHeight += labels ? 20 : 8;
            }
            if (++cell == columns) { contentHeight += 29; cell = 0; }
        }
        if (cell != 0) contentHeight += 29;
        bool scrolling = contentHeight > view.height;
        if (scrolling) innerWidth = Mathf.Max(1, innerWidth - 16);
        Vector2 scroll = GUI.BeginScrollView(view, прокруткаИнструментов, new Rect(0, 0, innerWidth, contentHeight), false, scrolling);
        прокруткаИнструментов = scroll;
        float y = 0;
        cell = 0;
        for (int i = 0; i < кнопки.Length; i++)
        {
            int group = ГруппаИнструмента(i);
            if (group != 0)
            {
                if (cell != 0) { y += 29; cell = 0; }
                if (labels) GUI.Label(new Rect(5, y, innerWidth - 10, 19), group == 1 ? "Рисование" : group == 2 ? "Фигуры" : "Выделение и вид", EditorStyles.miniBoldLabel);
                else Разделитель(new Rect(6, y + 4, innerWidth - 12, 1));
                y += labels ? 20 : 8;
            }
            var b = кнопки[i];
            string name = b.инструмент == ИнструментКартинки.Перо ? "Многоугольник" :
                b.инструмент == ИнструментКартинки.Прямоугольник ? "Прямоугольник" : b.надпись;
            float cellWidth = innerWidth / columns;
            Rect button = new Rect(cell * cellWidth + 3, y + 1, Mathf.Max(1, cellWidth - 6), 26);
            if (инструмент == b.инструмент) Фон(button, ЦветВыбора);
            if (GUI.Button(button, new GUIContent("", name + " — " + b.подсказка), GUIStyle.none)) ВыбратьИнструмент(b.инструмент);
            Texture2D icon = b.инструмент == ИнструментКартинки.Палец || b.инструмент == ИнструментКартинки.Размытие ? null : ЗначокИнструмента(ИконкаИнструмента(b.инструмент));
            Rect glyph = new Rect(button.x + (labels ? 5 : Mathf.Max(1, (button.width - 18) / 2)), button.y + 4, 18, 18);
            if (b.инструмент == ИнструментКартинки.Палец || b.инструмент == ИнструментКартинки.Размытие)
                ЗначокРетуши(glyph, b.инструмент == ИнструментКартинки.Палец);
            else if (icon != null) GUI.DrawTexture(glyph, icon, ScaleMode.ScaleToFit, true);
            else GUI.Label(glyph, "◆", EditorStyles.centeredGreyMiniLabel);
            if (labels) GUI.Label(new Rect(button.x + 25, button.y, Mathf.Max(1, button.width - 26), 26), new GUIContent(name, b.подсказка), EditorStyles.miniLabel);
            if (++cell == columns) { y += 29; cell = 0; }
        }
        GUI.EndScrollView();
    }
    float НастройкаПолзунка(Rect r, string title, string tip, float value, float min, float max)
    {
        float label = Mathf.Min(90, r.width * .46f);
        GUI.Label(new Rect(r.x, r.y, label, r.height), new GUIContent(title, tip), EditorStyles.miniLabel);
        float field = Mathf.Min(38, r.width * .28f);
        Rect slider = new Rect(r.x + label, r.y + 3, Mathf.Max(1, r.width - label - field - 3), r.height - 5);
        value = GUI.HorizontalSlider(slider, value, min, max);
        float typed = EditorGUI.FloatField(new Rect(r.xMax - field, r.y, field, r.height), value);
        return float.IsNaN(typed) || float.IsInfinity(typed) ? value : Mathf.Clamp(typed, min, max);
    }

    void КонтекстИнструмента(Rect r)
    {
        Фон(r, EditorGUIUtility.isProSkin ? new Color(.20f, .20f, .20f) : new Color(.74f, .74f, .74f));
        Rect row = new Rect(r.x + 5, r.y + 4, r.width - 10, 22);
        float menuWidth = r.width < 500 ? 60 : 72;
        if (GUI.Button(СледующийЭлемент(ref row, menuWidth), new GUIContent("Режим ▾", "Режим данных изображения"), EditorStyles.toolbarDropDown))
        {
            var m = new GenericMenu();
            foreach (РежимРедактораИзображений mode in Enum.GetValues(typeof(РежимРедактораИзображений)))
                m.AddItem(new GUIContent(mode.ToString()), режимКартинки == mode, () => { ВыбратьРежим(mode); Repaint(); });
            m.ShowAsContext();
        }
        if (GUI.Button(СледующийЭлемент(ref row, menuWidth), new GUIContent("Повтор ▾", "Повторение для бесшовной текстуры"), EditorStyles.toolbarDropDown))
        {
            var m = new GenericMenu();
            foreach (ПовторКартинки mode in Enum.GetValues(typeof(ПовторКартинки)))
                m.AddItem(new GUIContent(mode switch { ПовторКартинки.Нет => "Нет", ПовторКартинки.ПоX => "По горизонтали", ПовторКартинки.ПоY => "По вертикали", _ => "По обеим осям" }),
                    повторКартинки == mode, () => { повторКартинки = mode; Repaint(); });
            m.ShowAsContext();
        }
        if (GUI.Button(СледующийЭлемент(ref row, 39), new GUIContent("1:1", "Масштаб 100%"), EditorStyles.toolbarButton)) { масштаб = 1; сдвиг = Vector2.zero; }
        if (GUI.Button(СледующийЭлемент(ref row, 50), new GUIContent("Вписать", "Показать всё изображение (0)"), EditorStyles.toolbarButton)) ВписатьВОкно();
        bool grid = GUI.Toggle(СледующийЭлемент(ref row, 42), сеткаПикселей, new GUIContent("Сетка", "Сетка при увеличении"), EditorStyles.toolbarButton);
        сеткаПикселей = grid;
        if (r.width < 760 && пиксели != null)
        {
            if (GUI.Button(СледующийЭлемент(ref row, 51), new GUIContent("Холст ▾", "Операции с изображением"), EditorStyles.toolbarDropDown)) МенюКартинки();
            if (GUI.Button(СледующийЭлемент(ref row, 59), new GUIContent("Выдел. ▾", "Операции с выделением"), EditorStyles.toolbarDropDown)) МенюВыделения();
            row = new Rect(r.x + 5, r.y + 29, r.width - 10, 22);
        }
        row.width = Mathf.Min(row.width, 630);
        if (пиксели == null) return;
        EditorGUI.BeginChangeCheck();
        bool brush = инструментВРазметке == ИнструментКартинки.Кисть || инструментВРазметке == ИнструментКартинки.Карандаш ||
            инструментВРазметке == ИнструментКартинки.Ластик || инструментВРазметке == ИнструментКартинки.Линия ||
            инструментВРазметке == ИнструментКартинки.Прямоугольник || инструментВРазметке == ИнструментКартинки.Овал ||
            инструментВРазметке == ИнструментКартинки.Палец || инструментВРазметке == ИнструментКартинки.Размытие;
        if (brush)
        {
            bool hard = инструментВРазметке != ИнструментКартинки.Карандаш;
            float width = Mathf.Max(1, row.width / (hard ? 3 : 2));
            размер = НастройкаПолзунка(СледующийЭлемент(ref row, width, 0), "Размер", "Диаметр в пикселях", размер, 1, 300);
            if (hard) жёсткость = НастройкаПолзунка(СледующийЭлемент(ref row, width, 0), "Жёсткость", "Жёсткость края", жёсткость, 0, 1);
            непрозрачность = НастройкаПолзунка(row, row.width >= 185 ? "Непрозрачность" : "Непрозр.", "Непрозрачность", непрозрачность, .01f, 1);
        }
        else if (инструментВРазметке == ИнструментКартинки.Заливка)
        {
            допуск = НастройкаПолзунка(СледующийЭлемент(ref row, row.width * .4f), "Допуск", "Допуск цвета", допуск, 0, 1);
            непрозрачность = НастройкаПолзунка(СледующийЭлемент(ref row, row.width * .6f), "Плотн.", "Непрозрачность", непрозрачность, .01f, 1);
        }
        else if (инструментВРазметке == ИнструментКартинки.Пипетка)
            братьСоВсехСлоёв = GUI.Toggle(Полоса(row, Mathf.Min(80, row.width)), братьСоВсехСлоёв, "Все слои", EditorStyles.miniButton);
        Rect options = new Rect(r.x + 5, r.yMax - 25, r.width - 10, 22);
        if (инструментВРазметке == ИнструментКартинки.Прямоугольник || инструментВРазметке == ИнструментКартинки.Овал)
            залитыеФигуры = GUI.Toggle(СледующийЭлемент(ref options, 100), залитыеФигуры,
                new GUIContent("Заливка", "Заполнять фигуру цветом"), EditorStyles.miniButton);
        else if (инструментВРазметке == ИнструментКартинки.Заливка)
            заливкаВезде = GUI.Toggle(СледующийЭлемент(ref options, 128), заливкаВезде,
                new GUIContent("Все похожие", "Заливать все похожие пиксели, включая несмежные"), EditorStyles.miniButton);
        if (EditorGUI.EndChangeCheck()) СохранитьНастройкиИнструмента();
    }

    void КонтекстРежима(Rect r)
    {
        Фон(r, ЦветРазделителя);
        Rect row = new Rect(r.x + 5, r.y + 2, r.width - 10, 22);
        if (режимКартинки == РежимРедактораИзображений.Нормали)
        {
            bool light = GUI.Toggle(СледующийЭлемент(ref row, 57), освещение, new GUIContent("Свет", "Показать освещение под указателем"), EditorStyles.miniButton);
            bool heights = GUI.Toggle(СледующийЭлемент(ref row, 79), просмотрНормалейИзВысот, new GUIContent("Из высот", "Рисовать высоту и просматривать результат как карту нормалей"), EditorStyles.miniButton);
            if (light != освещение) { освещение = light; нужноОбновитьХолст = true; Repaint(); }
            if (heights != просмотрНормалейИзВысот) ПереключитьВысотыНормалей(heights);
            if (просмотрНормалейИзВысот)
            {
                if (GUI.Button(СледующийЭлемент(ref row, 63), new GUIContent("Настр. ▾", "Сила и направление нормалей из высоты"), EditorStyles.miniButton))
                {
                    var m = new GenericMenu();
                    m.AddItem(new GUIContent("Инвертировать Y"), инверсияY, () => { инверсияY = !инверсияY; нужноОбновитьХолст = true; Repaint(); });
                    foreach (float value in new[] { .5f, 1f, 2f, 4f, 8f })
                    {
                        float v = value;
                        m.AddItem(new GUIContent("Сила/" + v), Mathf.Approximately(силаНормали, v), () => { силаНормали = v; нужноОбновитьХолст = true; Repaint(); });
                    }
                    m.ShowAsContext();
                }
            }
            else GUI.Label(СледующийЭлемент(ref row, Mathf.Min(170, row.width)), "Направление задаётся на круге", EditorStyles.miniLabel);
        }
        if (режимКартинки != РежимРедактораИзображений.Нормали || просмотрНормалейИзВысот)
            if (GUI.Button(СледующийЭлемент(ref row, 85), "Преобразовать", EditorStyles.miniButton)) ПрименитьРежим();
        using (new EditorGUI.DisabledScope(!МожноПерезаписать(путь)))
            if (GUI.Button(СледующийЭлемент(ref row, 60), new GUIContent("Импорт…", "Настройки импорта данных Unity"), EditorStyles.miniButton)) НастроитьИмпортДанных();
    }

    void ПанельРазмера(Rect r)
    {
        Фон(r, ЦветРазделителя);
        Rect row = new Rect(r.x + 5, r.y + 2, r.width - 10, 23);
        GUI.Label(СледующийЭлемент(ref row, 48), "Размер", EditorStyles.miniLabel);
        размерШирина = EditorGUI.IntField(СледующийЭлемент(ref row, 47), размерШирина);
        размерВысота = EditorGUI.IntField(СледующийЭлемент(ref row, 47), размерВысота);
        if (GUI.Button(СледующийЭлемент(ref row, 75), new GUIContent("Растянуть", "Изменить размер с масштабированием"), EditorStyles.miniButton))
        { ИзменитьРазмер(размерШирина, размерВысота, true); показатьРазмер = false; }
        if (GUI.Button(СледующийЭлемент(ref row, 50), new GUIContent("Холст", "Изменить границы без масштабирования"), EditorStyles.miniButton))
        { ИзменитьРазмер(размерШирина, размерВысота, false); показатьРазмер = false; }
        if (GUI.Button(СледующийЭлемент(ref row, 22), "×", EditorStyles.miniButton)) показатьРазмер = false;
    }

    void СтрокаСостояния(Rect r)
    {
        Фон(r, EditorGUIUtility.isProSkin ? new Color(.22f, .22f, .22f) : new Color(.78f, .78f, .78f));
        string xy = мышьНадХолстом ? $"   {Mathf.FloorToInt(мышьВКартинке.x)}, {Mathf.FloorToInt(мышьВКартинке.y)}" : "";
        GUI.Label(new Rect(r.x + 6, r.y, r.width - 12, r.height),
            $"{ш} × {в}   ·   {масштаб * 100:0}%{xy}" + (изменено ? "   ·   Не сохранено" : ""), EditorStyles.miniLabel);
    }
}
#endif
