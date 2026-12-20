#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public partial class РедакторКартинок
{
    bool показыватьПредпросмотр;
    bool свойстваСлоя;
    readonly Dictionary<string, Texture2D> значкиИнструментов = new Dictionary<string, Texture2D>();
    readonly Dictionary<string, Texture2D> миниатюры = new Dictionary<string, Texture2D>();
    long ревизияМиниатюр = long.MinValue;
    string папкаЗначков;

    Texture2D ЗначокИнструмента(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        string вариант = EditorGUIUtility.isProSkin ? "d_" + name : name;
        if (значкиИнструментов.TryGetValue(вариант, out var cached)) return cached;
        if (папкаЗначков == null)
        {
            var script = MonoScript.FromScriptableObject(this);
            string path = script == null ? "" : AssetDatabase.GetAssetPath(script);
            папкаЗначков = string.IsNullOrEmpty(path) ? "" : Path.GetDirectoryName(path).Replace('\\', '/') + "/ImageEditorIcons/";
        }
        var icon = string.IsNullOrEmpty(папкаЗначков) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(папкаЗначков + вариант + ".png");
        if (icon == null) icon = EditorGUIUtility.IconContent(name)?.image as Texture2D;
        значкиИнструментов[вариант] = icon;
        return icon;
    }
    static string ИконкаИнструмента(ИнструментКартинки инструмент) => инструмент switch
    {
        ИнструментКартинки.Кисть => "Grid.PaintTool",
        ИнструментКартинки.Карандаш => "Lucide.pencil",
        ИнструментКартинки.Ластик => "Grid.EraserTool",
        ИнструментКартинки.Заливка => "Grid.FillTool",
        ИнструментКартинки.Пипетка => "Lucide.pipette",
        ИнструментКартинки.Прямоугольник => "Grid.BoxTool",
        ИнструментКартинки.Линия => "Lucide.slash",
        ИнструментКартинки.Овал => "Lucide.circle",
        ИнструментКартинки.Выделение => "RectTool",
        ИнструментКартинки.Лассо => "Lucide.lasso",
        ИнструментКартинки.Перо => "Lucide.pentagon",
        ИнструментКартинки.Перемещение => "Grid.MoveTool",
        ИнструментКартинки.Рука => "ViewToolMove",
        _ => null
    };

    void ВерхняяПанель()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        GUILayout.Label("Ассет", EditorStyles.miniLabel, GUILayout.Width(35));
        Object выбран = EditorGUILayout.ObjectField(открытыйОбъект, typeof(Object), false, GUILayout.Width(118));
        if (выбран != открытыйОбъект && выбран != null)
        {
            ЗагрузитьАссет(выбран);
            GUIUtility.ExitGUI();
        }
        if (GUILayout.Button("Новая картинка", EditorStyles.toolbarButton)) ОткрытьНовую();
        using (new EditorGUI.DisabledScope(!холстВРазметке))
        {
            if (GUILayout.Button(new GUIContent("Сохранить", "Ctrl+S"), EditorStyles.toolbarButton)) Сохранить(false);
            if (GUILayout.Button("Сохранить как…", EditorStyles.toolbarButton)) Сохранить(true);
            using (new EditorGUI.DisabledScope(отмена.Count == 0))
                if (GUILayout.Button(new GUIContent("↶", "Отменить (Ctrl+Z)"), EditorStyles.toolbarButton, GUILayout.Width(25))) Отменить();
            using (new EditorGUI.DisabledScope(повтор.Count == 0))
                if (GUILayout.Button(new GUIContent("↷", "Повторить (Ctrl+Y)"), EditorStyles.toolbarButton, GUILayout.Width(25))) Повторить();
        }
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Файл ▾", EditorStyles.toolbarDropDown))
        {
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("Открыть старый формат…"), false, ОткрытьПроект);
            if (пиксели != null)
            {
                menu.AddItem(new GUIContent("Создать кадровую анимацию…"), false, СоздатьАнимациюИзКартинки);
                menu.AddItem(new GUIContent("Экспорт кадра в PNG…"), false, ЭкспортPNG);
            }
            menu.ShowAsContext();
        }
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        using (new EditorGUI.DisabledScope(!холстВРазметке))
        {
            if (GUILayout.Button("Картинка ▾", EditorStyles.toolbarDropDown)) МенюКартинки();
            if (GUILayout.Button("Выделение ▾", EditorStyles.toolbarDropDown)) МенюВыделения();
            GUILayout.Label("Режим", EditorStyles.miniLabel, GUILayout.Width(40));
            EditorGUI.BeginChangeCheck();
            var mode = (РежимРедактораИзображений)EditorGUILayout.EnumPopup(GUIContent.none, режимКартинки,
                EditorStyles.toolbarPopup, GUILayout.Width(75));
            if (EditorGUI.EndChangeCheck()) { ВыбратьРежим(mode); GUIUtility.ExitGUI(); }
            GUILayout.Label("Повтор", EditorStyles.miniLabel, GUILayout.Width(44));
            EditorGUI.BeginChangeCheck();
            повторКартинки = (ПовторКартинки)EditorGUILayout.EnumPopup(GUIContent.none, повторКартинки,
                EditorStyles.toolbarPopup, GUILayout.Width(65));
            if (EditorGUI.EndChangeCheck()) Repaint();
            if (position.width < 760)
            {
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            }
            GUILayout.FlexibleSpace();
            сеткаПикселей = GUILayout.Toggle(сеткаПикселей, new GUIContent("Сетка", "Сетка пикселей при приближении"), EditorStyles.toolbarButton);
            if (GUILayout.Button(new GUIContent("1:1", "Масштаб 100% (1)"), EditorStyles.toolbarButton)) { масштаб = 1; сдвиг = Vector2.zero; }
            if (GUILayout.Button(new GUIContent("Вписать", "Показать целиком (0)"), EditorStyles.toolbarButton)) ВписатьВОкно();
            bool preview = GUILayout.Toggle(показыватьПредпросмотр, new GUIContent("Просмотр", "Показать предпросмотр 1:1"), EditorStyles.toolbarButton);
            bool timeline = GUILayout.Toggle(панельОткрыта, new GUIContent("Слои и кадры", "Показать слои и кадры"), EditorStyles.toolbarButton);
            if (preview != показыватьПредпросмотр || timeline != панельОткрыта)
            {
                показыватьПредпросмотр = preview; панельОткрыта = timeline; Repaint(); GUIUtility.ExitGUI();
            }
        }
        EditorGUILayout.EndHorizontal();
        if (созданиеВРазметке) ПанельСоздания();
        if (размерВРазметке)
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            размерШирина = EditorGUILayout.IntField("Ширина", размерШирина);
            размерВысота = EditorGUILayout.IntField("Высота", размерВысота);
            if (GUILayout.Button("Растянуть")) { ИзменитьРазмер(размерШирина, размерВысота, true); показатьРазмер = false; }
            if (GUILayout.Button("Холст")) { ИзменитьРазмер(размерШирина, размерВысота, false); показатьРазмер = false; }
            if (GUILayout.Button("×", GUILayout.Width(22))) показатьРазмер = false;
            EditorGUILayout.EndHorizontal();
        }
    }

    void ПанельИнструментов()
    {
        using var scroll = new EditorGUILayout.ScrollViewScope(прокруткаИнструментов, false, false,
            GUILayout.Width(174), GUILayout.ExpandHeight(true));
        прокруткаИнструментов = scroll.scrollPosition;
        var label = new GUIStyle(EditorStyles.label) { alignment = TextAnchor.MiddleLeft, wordWrap = true };
        foreach (var b in кнопки)
        {
            Texture2D icon = ЗначокИнструмента(ИконкаИнструмента(b.инструмент));
            string name = b.инструмент switch
            {
                ИнструментКартинки.Прямоугольник => "Прямоугольник",
                ИнструментКартинки.Перо => "Многоугольное выделение",
                ИнструментКартинки.Перемещение => "Перемещение",
                _ => b.надпись
            };
            float height = b.инструмент == ИнструментКартинки.Перо ? 36 : 23;
            Rect row = GUILayoutUtility.GetRect(148, height, GUILayout.Width(148), GUILayout.Height(height));
            bool selected = инструмент == b.инструмент;
            Color background = GUI.backgroundColor;
            if (selected) GUI.backgroundColor = new Color(.5f, .75f, 1f);
            if (GUI.Toggle(row, selected, new GUIContent("", b.подсказка), EditorStyles.miniButton) && !selected)
                ВыбратьИнструмент(b.инструмент);
            GUI.backgroundColor = background;
            if (icon != null) GUI.DrawTexture(new Rect(row.x + 5, row.y + (height - 16) / 2, 16, 16), icon, ScaleMode.ScaleToFit, true);
            GUI.Label(new Rect(row.x + 25, row.y, row.width - 28, height), name, label);
        }
    }

    float ПолзунокНастройки(string имя, float значение, float минимум, float максимум, float ширина)
    {
        EditorGUILayout.BeginHorizontal(GUILayout.MinWidth(ширина + 65));
        GUILayout.Label(имя, EditorStyles.label, GUILayout.Width(ширина));
        float длина = Mathf.Clamp((position.width - 420) / 3, 38, 200);
        float result = GUILayout.HorizontalSlider(значение, минимум, максимум, GUILayout.Width(длина));
        float typed = EditorGUILayout.FloatField(result, GUILayout.Width(36));
        EditorGUILayout.EndHorizontal();
        return float.IsNaN(typed) || float.IsInfinity(typed) ? result : Mathf.Clamp(typed, минимум, максимум);
    }

    void ОчиститьМиниатюры()
    {
        foreach (var t in миниатюры.Values) if (t != null) DestroyImmediate(t);
        миниатюры.Clear(); ревизияМиниатюр = long.MinValue;
    }

    Texture2D МиниатюраКадра(int frame)
    {
        string id = кадрыПроекта[frame].идентификатор;
        if (рисуем && ревизияМиниатюр != ревизия)
            return миниатюры.TryGetValue(id, out var previous) ? previous : null;
        if (ревизияМиниатюр != ревизия) { ОчиститьМиниатюры(); ревизияМиниатюр = ревизия; }
        if (миниатюры.TryGetValue(id, out var cached)) return cached;
        СинхронизироватьБуфер();
        const int size = 36;
        var pixels = new Color32[size * size];
        float scale = Mathf.Min(size / (float)ш, size / (float)в);
        int w = Mathf.Max(1, Mathf.RoundToInt(ш * scale)), h = Mathf.Max(1, Mathf.RoundToInt(в * scale));
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            int source = Mathf.Min(в - 1, (int)(y / scale)) * ш + Mathf.Min(ш - 1, (int)(x / scale));
            Color32 color = default;
            foreach (var layer in слои) if (layer.виден && layer.прозрачность > 0)
                color = Наложить(color, layer.кадры[frame][source], layer.прозрачность);
            pixels[(y + (size - h) / 2) * size + x + (size - w) / 2] = color;
        }
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point };
        texture.SetPixels32(pixels); texture.Apply(false, true); миниатюры[id] = texture;
        return texture;
    }

    void ПанельНастроек()
    {
        float label = EditorGUIUtility.labelWidth;
        EditorGUIUtility.labelWidth = 45;
        EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
        bool brush = инструментВРазметке == ИнструментКартинки.Кисть || инструментВРазметке == ИнструментКартинки.Ластик ||
            инструментВРазметке == ИнструментКартинки.Карандаш || инструментВРазметке == ИнструментКартинки.Линия ||
            инструментВРазметке == ИнструментКартинки.Прямоугольник || инструментВРазметке == ИнструментКартинки.Овал;
        if (brush)
        {
            размер = ПолзунокНастройки("Размер", размер, 1, 300, 48);
            if (инструментВРазметке != ИнструментКартинки.Карандаш)
                жёсткость = ПолзунокНастройки("Жёсткость", жёсткость, 0, 1, 67);
            непрозрачность = ПолзунокНастройки("Непрозрачность", непрозрачность, .01f, 1, 96);
            if (инструментВРазметке == ИнструментКартинки.Прямоугольник || инструментВРазметке == ИнструментКартинки.Овал)
                залитыеФигуры = GUILayout.Toggle(залитыеФигуры, "Залить", EditorStyles.miniButton);
        }
        else if (инструментВРазметке == ИнструментКартинки.Заливка)
        {
            допуск = ПолзунокНастройки("Допуск", допуск, 0, 1, 48);
            непрозрачность = ПолзунокНастройки("Непрозрачность", непрозрачность, .01f, 1, 96);
            заливкаВезде = GUILayout.Toggle(заливкаВезде, new GUIContent("Везде", "Все похожие пиксели"), EditorStyles.miniButton);
        }
        else if (инструментВРазметке == ИнструментКартинки.Пипетка)
            братьСоВсехСлоёв = GUILayout.Toggle(братьСоВсехСлоёв, "Все слои", EditorStyles.miniButton);
        else GUILayout.Label("Shift — добавить к выделению · Alt — убрать", EditorStyles.miniLabel);
        EditorGUILayout.EndHorizontal();
        if (режимКартинки != РежимРедактораИзображений.Цвет)
        {
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            if (режимКартинки == РежимРедактораИзображений.Нормали)
            {
                освещение = GUILayout.Toggle(освещение, new GUIContent("Свет", "Перемещайте указатель над холстом"), EditorStyles.miniButton);
                просмотрНормалейИзВысот = GUILayout.Toggle(просмотрНормалейИзВысот, new GUIContent("Из высот", "Рисование и пипетка работают с исходной высотой"), EditorStyles.miniButton);
                инверсияY = GUILayout.Toggle(инверсияY, "Инверсия Y", EditorStyles.miniButton);
            }
            using (new EditorGUI.DisabledScope(режимКартинки == РежимРедактораИзображений.Нормали && !просмотрНормалейИзВысот))
                if (GUILayout.Button("Преобразовать", EditorStyles.miniButton)) ПрименитьРежим();
            using (new EditorGUI.DisabledScope(!МожноПерезаписать(путь)))
                if (GUILayout.Button(new GUIContent("Импорт…", "Настройки линейных данных Unity"), EditorStyles.miniButton)) НастроитьИмпортДанных();
            EditorGUILayout.EndHorizontal();
            if (режимКартинки == РежимРедактораИзображений.Нормали)
            {
                EditorGUILayout.BeginHorizontal();
                силаНормали = ПолзунокНастройки("Сила нормалей", силаНормали, 0, 10, 93);
                if (!просмотрНормалейИзВысот)
                {
                    GUILayout.Label("Наклон кисти", GUILayout.Width(86));
                    наклонНормали.x = EditorGUILayout.FloatField(наклонНормали.x, GUILayout.Width(45));
                    наклонНормали.y = EditorGUILayout.FloatField(наклонНормали.y, GUILayout.Width(45));
                }
                EditorGUILayout.EndHorizontal();
            }
            if (EditorGUI.EndChangeCheck()) { нужноОбновитьХолст = true; Repaint(); }
        }
        EditorGUIUtility.labelWidth = label;
    }

    void ПанельЦветов()
    {
        float label = EditorGUIUtility.labelWidth;
        EditorGUIUtility.labelWidth = 43;
        EditorGUILayout.BeginHorizontal();
        основной = EditorGUILayout.ColorField(new GUIContent("Цвет", "Основной цвет, левая кнопка"), основной, GUILayout.Width(100));
        второй = EditorGUILayout.ColorField(new GUIContent("Второй", "Второй цвет, правая кнопка"), второй, GUILayout.Width(100));
        if (GUILayout.Button(new GUIContent("⇄", "Поменять цвета (X)"), EditorStyles.miniButton, GUILayout.Width(22))) ПоменятьЦвета();
        for (int i = 0; i < палитра.Count; i++)
        {
            if (position.width < 850 && i >= 8) break;
            Color c = палитра[i];
            Rect r = GUILayoutUtility.GetRect(15, 17, GUILayout.Width(15), GUILayout.Height(17));
            if (Event.current.type == EventType.Repaint)
            { EditorGUI.DrawRect(r, Color.gray); EditorGUI.DrawRect(new Rect(r.x + 1, r.y + 1, 13, 15), c); }
            GUI.Label(r, new GUIContent("", "ЛКМ — основной цвет, ПКМ — второй"));
            if (Event.current.type == EventType.MouseDown && r.Contains(Event.current.mousePosition))
            {
                if (Event.current.button == 0) основной = c;
                else if (Event.current.button == 1) второй = c;
                Event.current.Use(); Repaint();
            }
        }
        if (GUILayout.Button(new GUIContent("+", "Добавить основной цвет в палитру"), EditorStyles.miniButton, GUILayout.Width(22)))
        {
            if (!палитра.Contains(основной))
            { if (палитра.Count >= 16) палитра.RemoveAt(8); палитра.Add(основной); }
        }
        if (position.width < 850 && палитра.Count > 8 && GUILayout.Button("…", EditorStyles.miniButton, GUILayout.Width(22)))
        {
            var menu = new GenericMenu();
            foreach (Color c in палитра)
                menu.AddItem(new GUIContent("#" + ColorUtility.ToHtmlStringRGBA(c)), false, () => { основной = c; Repaint(); });
            menu.ShowAsContext();
        }
        EditorGUILayout.EndHorizontal();
        EditorGUIUtility.labelWidth = label;
    }

    void ПанельПредпросмотра()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(138), GUILayout.ExpandHeight(true));
        GUILayout.Label("Просмотр 1:1", EditorStyles.miniBoldLabel);
        Rect r = GUILayoutUtility.GetRect(128, 128, GUILayout.Width(128), GUILayout.Height(128));
        if (Event.current.type == EventType.Repaint && холст != null)
        {
            УдалениеФона.Шахматка(r, 8);
            int w = Mathf.Min(ш, 128), h = Mathf.Min(в, 128);
            Rect dest = new Rect(r.center.x - w / 2f, r.center.y - h / 2f, w, h);
            Rect uv = new Rect((ш - w) / (2f * ш), (в - h) / (2f * в), w / (float)ш, h / (float)в);
            GUI.DrawTextureWithTexCoords(dest, холст, uv, true);
        }
        GUILayout.FlexibleSpace();
        EditorGUILayout.EndVertical();
    }

    void ПанельПроекта()
    {
        if (!панельОткрыта || слои.Count == 0) return;
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        if (GUILayout.Button(играет ? "Стоп" : "▶", EditorStyles.toolbarButton, GUILayout.Width(38)))
        {
            if (играет) ОстановитьПросмотр();
            else { играет = true; кадрПросмотра = кадр; следующийКадр = EditorApplication.timeSinceStartup + ВремяКадраПроекта(кадр); }
            нужноОбновитьХолст = true;
        }
        if (GUILayout.Button("+ слой", EditorStyles.toolbarButton)) ДобавитьСлой(false);
        if (GUILayout.Button("+ кадр", EditorStyles.toolbarButton)) ДобавитьКадр();
        if (GUILayout.Button("Слой ▾", EditorStyles.toolbarDropDown))
        {
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("Свойства…"), свойстваСлоя, () => { свойстваСлоя = !свойстваСлоя; Repaint(); });
            menu.AddItem(new GUIContent("Копировать"), false, () => ДобавитьСлой(true));
            if (слои.Count > 1) menu.AddItem(new GUIContent("Удалить"), false,
                () => ИзменитьСтруктуру(() => { слои.RemoveAt(слой); слой = Mathf.Min(слой, слои.Count - 1); }));
            if (слой + 1 < слои.Count) menu.AddItem(new GUIContent("Выше"), false,
                () => ИзменитьСтруктуру(() => { (слои[слой], слои[слой + 1]) = (слои[слой + 1], слои[слой]); слой++; }));
            if (слой > 0) menu.AddItem(new GUIContent("Ниже"), false,
                () => ИзменитьСтруктуру(() => { (слои[слой], слои[слой - 1]) = (слои[слой - 1], слои[слой]); слой--; }));
            menu.ShowAsContext();
        }
        if (GUILayout.Button("Кадр ▾", EditorStyles.toolbarDropDown))
        {
            var menu = new GenericMenu();
            if (кадрыПроекта.Count > 1) menu.AddItem(new GUIContent("Удалить"), false, УдалитьКадр);
            if (кадр > 0) menu.AddItem(new GUIContent("Раньше"), false, () => ПереместитьКадр(-1));
            if (кадр + 1 < кадрыПроекта.Count) menu.AddItem(new GUIContent("Позже"), false, () => ПереместитьКадр(1));
            menu.AddItem(new GUIContent("Создать кадровую анимацию…"), false, СоздатьАнимациюИзКартинки);
            menu.ShowAsContext();
        }
        соседниеКадры = GUILayout.Toggle(соседниеКадры, new GUIContent("Соседние", "Показать соседние кадры"), EditorStyles.toolbarButton);
        GUILayout.FlexibleSpace();
        GUILayout.Label("Кадр/с", EditorStyles.miniLabel);
        EditorGUI.BeginChangeCheck();
        float fps = EditorGUILayout.DelayedFloatField(частотаПроекта, GUILayout.Width(42));
        if (EditorGUI.EndChangeCheck() && КадрАнимации.ВернаяДлительность(fps))
            ИзменитьСтруктуру(() => частотаПроекта = Mathf.Max(.01f, fps));
        bool авто = !кадрыПроекта[кадр].индивидуальнаяДлительность;
        EditorGUI.BeginChangeCheck();
        авто = GUILayout.Toggle(авто, new GUIContent("Авто", "Длительность по частоте кадров"), EditorStyles.toolbarButton);
        if (EditorGUI.EndChangeCheck())
        {
            float время = ВремяКадраПроекта(кадр);
            ИзменитьСтруктуру(() => кадрыПроекта[кадр].длительность = авто ? 0f : время);
        }
        GUILayout.Label("с", EditorStyles.miniLabel);
        using (new EditorGUI.DisabledScope(авто))
        {
        EditorGUI.BeginChangeCheck();
        float d = EditorGUILayout.DelayedFloatField(ВремяКадраПроекта(кадр), GUILayout.Width(48));
        if (EditorGUI.EndChangeCheck() && !float.IsNaN(d) && !float.IsInfinity(d))
            ИзменитьСтруктуру(() => кадрыПроекта[кадр].длительность = Mathf.Clamp(d, .01f, 60));
        }
        EditorGUILayout.EndHorizontal();
        if (свойстваСлоя)
        {
            EditorGUILayout.BeginHorizontal();
            var layer = слои[слой];
            string name = EditorGUILayout.DelayedTextField("Имя слоя", layer.имя);
            float alpha = EditorGUILayout.DelayedFloatField("Прозрачность", layer.прозрачность, GUILayout.Width(150));
            EditorGUILayout.EndHorizontal();
            if (name != layer.имя || (!float.IsNaN(alpha) && !Mathf.Approximately(alpha, layer.прозрачность)))
                ИзменитьСтруктуру(() => { layer.имя = name; layer.прозрачность = Mathf.Clamp01(alpha); });
        }
        using var scroll = new EditorGUILayout.ScrollViewScope(прокруткаСлоёв, false, false,
            GUILayout.Height(Mathf.Min(220, 64 + 22 * слои.Count)));
        прокруткаСлоёв = scroll.scrollPosition;
        EditorGUILayout.BeginHorizontal();
        GUILayout.Label("Слои и кадры", EditorStyles.miniLabel, GUILayout.Width(115));
        for (int k = 0; k < кадрыПроекта.Count; k++)
        {
            Rect r = GUILayoutUtility.GetRect(48, 52, GUILayout.Width(48), GUILayout.Height(52));
            if (Event.current.type == EventType.Repaint)
            {
                GUI.skin.button.Draw(r, new GUIContent("", $"Кадр {k + 1}, {ВремяКадраПроекта(k):0.###} с"), false, false, кадр == k, false);
                if (r.xMax >= прокруткаСлоёв.x && r.x <= прокруткаСлоёв.x + position.width)
                {
                    var thumbnail = МиниатюраКадра(k);
                    if (thumbnail != null) GUI.DrawTexture(new Rect(r.x + 6, r.y + 2, 36, 36), thumbnail, ScaleMode.ScaleToFit, true);
                }
                GUI.Label(new Rect(r.x, r.y + 37, r.width, 15), (k + 1).ToString(), EditorStyles.centeredGreyMiniLabel);
            }
            if (Event.current.type == EventType.MouseDown && r.Contains(Event.current.mousePosition))
            { играет = false; ВыбратьКадрИСлой(k, слой); Event.current.Use(); }
        }
        EditorGUILayout.EndHorizontal();
        for (int s = слои.Count - 1; s >= 0; s--)
        {
            EditorGUILayout.BeginHorizontal();
            bool visible = GUILayout.Toggle(слои[s].виден, new GUIContent("●", "Видимость слоя"), EditorStyles.miniButton, GUILayout.Width(22));
            if (visible != слои[s].виден) { int index = s; ИзменитьСтруктуру(() => слои[index].виден = visible); }
            if (GUILayout.Toggle(слой == s, слои[s].имя, EditorStyles.miniButton, GUILayout.Width(90)) && слой != s)
            { играет = false; ВыбратьКадрИСлой(кадр, s); }
            for (int k = 0; k < кадрыПроекта.Count; k++)
                if (GUILayout.Toggle(слой == s && кадр == k, new GUIContent("•", $"Слой {слои[s].имя}, кадр {k + 1}"),
                    EditorStyles.miniButton, GUILayout.Width(48)) && (слой != s || кадр != k))
                { играет = false; ВыбратьКадрИСлой(k, s); }
            EditorGUILayout.EndHorizontal();
        }
    }
}
#endif
