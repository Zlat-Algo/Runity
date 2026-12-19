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
        ИнструментКартинки.Ластик => "Grid.EraserTool",
        ИнструментКартинки.Заливка => "Grid.FillTool",
        ИнструментКартинки.Пипетка => "eyeDropper.sml",
        ИнструментКартинки.Прямоугольник => "Grid.BoxTool",
        ИнструментКартинки.Выделение => "RectTool",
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
        if (GUILayout.Button("Новая", EditorStyles.toolbarButton)) ОткрытьНовую();
        using (new EditorGUI.DisabledScope(!холстВРазметке))
        {
            if (GUILayout.Button(new GUIContent("Сохранить", "Ctrl+S"), EditorStyles.toolbarButton)) Сохранить(false);
            if (GUILayout.Button("Как…", EditorStyles.toolbarButton)) Сохранить(true);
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
            GUILayout.FlexibleSpace();
            сеткаПикселей = GUILayout.Toggle(сеткаПикселей, new GUIContent("Сетка", "Сетка пикселей при приближении"), EditorStyles.toolbarButton);
            if (GUILayout.Button(new GUIContent("1:1", "Масштаб 100% (1)"), EditorStyles.toolbarButton)) { масштаб = 1; сдвиг = Vector2.zero; }
            if (GUILayout.Button(new GUIContent("Вписать", "Показать целиком (0)"), EditorStyles.toolbarButton)) ВписатьВОкно();
            bool preview = GUILayout.Toggle(показыватьПредпросмотр, new GUIContent("Вид", "Показать предпросмотр 1:1"), EditorStyles.toolbarButton);
            bool timeline = GUILayout.Toggle(панельОткрыта, new GUIContent("Слои", "Показать слои и кадры"), EditorStyles.toolbarButton);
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
            GUILayout.Width(96), GUILayout.ExpandHeight(true));
        прокруткаИнструментов = scroll.scrollPosition;
        for (int i = 0; i < кнопки.Length; i += 2)
        {
            EditorGUILayout.BeginHorizontal();
            for (int j = i; j < Mathf.Min(i + 2, кнопки.Length); j++)
            {
                var b = кнопки[j];
                string name = ИконкаИнструмента(b.инструмент);
                Texture2D icon = ЗначокИнструмента(name);
                string text = b.инструмент switch
                {
                    ИнструментКартинки.Карандаш => "Кар.",
                    ИнструментКартинки.Линия => "Лин.",
                    ИнструментКартинки.Лассо => "Лас.",
                    _ => b.надпись.Length > 4 ? b.надпись.Substring(0, 4) : b.надпись
                };
                GUIContent content = icon != null
                    ? new GUIContent(icon, b.подсказка) : new GUIContent(text, b.подсказка);
                bool selected = инструмент == b.инструмент;
                if (GUILayout.Toggle(selected, content, EditorStyles.miniButton, GUILayout.Width(40), GUILayout.Height(26)) && !selected)
                    ВыбратьИнструмент(b.инструмент);
            }
            EditorGUILayout.EndHorizontal();
        }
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
            размер = EditorGUILayout.Slider(new GUIContent("Размер", "Размер в пикселях ([ и ])"), размер, 1, 300, GUILayout.MinWidth(110));
            if (инструментВРазметке != ИнструментКартинки.Карандаш)
                жёсткость = EditorGUILayout.Slider(new GUIContent("Край", "Жёсткость кисти"), жёсткость, 0, 1, GUILayout.MinWidth(90));
            непрозрачность = EditorGUILayout.Slider(new GUIContent("Сила", "Непрозрачность мазка"), непрозрачность, .01f, 1, GUILayout.MinWidth(90));
            if (инструментВРазметке == ИнструментКартинки.Прямоугольник || инструментВРазметке == ИнструментКартинки.Овал)
                залитыеФигуры = GUILayout.Toggle(залитыеФигуры, "Залить", EditorStyles.miniButton);
        }
        else if (инструментВРазметке == ИнструментКартинки.Заливка)
        {
            допуск = EditorGUILayout.Slider(new GUIContent("Допуск", "Допустимое отличие цвета"), допуск, 0, 1);
            непрозрачность = EditorGUILayout.Slider("Сила", непрозрачность, .01f, 1);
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
                просмотрНормалейИзВысот = GUILayout.Toggle(просмотрНормалейИзВысот, new GUIContent("Из высот", "Предпросмотр нормалей из яркости"), EditorStyles.miniButton);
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
                силаНормали = EditorGUILayout.Slider("Сила", силаНормали, 0, 10);
                наклонНормали = EditorGUILayout.Vector2Field("Кисть XY", наклонНормали, GUILayout.MaxWidth(160));
                EditorGUILayout.EndHorizontal();
            }
            if (EditorGUI.EndChangeCheck()) { нужноОбновитьХолст = true; Repaint(); }
        }
        EditorGUIUtility.labelWidth = label;
    }

    void ПанельЦветов()
    {
        float label = EditorGUIUtility.labelWidth;
        EditorGUIUtility.labelWidth = 38;
        EditorGUILayout.BeginHorizontal();
        основной = EditorGUILayout.ColorField(new GUIContent("Цвет", "Основной цвет, левая кнопка"), основной, GUILayout.Width(100));
        второй = EditorGUILayout.ColorField(new GUIContent("2", "Второй цвет, правая кнопка"), второй, GUILayout.Width(68));
        if (GUILayout.Button(new GUIContent("⇄", "Поменять цвета (X)"), EditorStyles.miniButton, GUILayout.Width(22))) (основной, второй) = (второй, основной);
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
            else { играет = true; кадрПросмотра = кадр; следующийКадр = EditorApplication.timeSinceStartup + длительности[кадр]; }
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
            if (длительности.Count > 1) menu.AddItem(new GUIContent("Удалить"), false, УдалитьКадр);
            if (кадр > 0) menu.AddItem(new GUIContent("Раньше"), false, () => ПереместитьКадр(-1));
            if (кадр + 1 < длительности.Count) menu.AddItem(new GUIContent("Позже"), false, () => ПереместитьКадр(1));
            menu.AddItem(new GUIContent("Создать кадровую анимацию…"), false, СоздатьАнимациюИзКартинки);
            menu.ShowAsContext();
        }
        соседниеКадры = GUILayout.Toggle(соседниеКадры, new GUIContent("Соседние", "Показать соседние кадры"), EditorStyles.toolbarButton);
        GUILayout.FlexibleSpace();
        GUILayout.Label("Сек.", EditorStyles.miniLabel, GUILayout.Width(28));
        EditorGUI.BeginChangeCheck();
        float d = EditorGUILayout.DelayedFloatField(длительности[кадр], GUILayout.Width(48));
        if (EditorGUI.EndChangeCheck() && !float.IsNaN(d) && !float.IsInfinity(d))
            ИзменитьСтруктуру(() => длительности[кадр] = Mathf.Clamp(d, .01f, 60));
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
            GUILayout.Height(Mathf.Min(150, 30 + 22 * слои.Count)));
        прокруткаСлоёв = scroll.scrollPosition;
        EditorGUILayout.BeginHorizontal();
        GUILayout.Label("Слой / кадр", EditorStyles.miniLabel, GUILayout.Width(115));
        for (int k = 0; k < длительности.Count; k++)
            if (GUILayout.Toggle(кадр == k, (k + 1).ToString(), EditorStyles.miniButton, GUILayout.Width(28)) && кадр != k)
            { играет = false; ВыбратьКадрИСлой(k, слой); }
        EditorGUILayout.EndHorizontal();
        for (int s = слои.Count - 1; s >= 0; s--)
        {
            EditorGUILayout.BeginHorizontal();
            bool visible = GUILayout.Toggle(слои[s].виден, new GUIContent("●", "Видимость слоя"), EditorStyles.miniButton, GUILayout.Width(22));
            if (visible != слои[s].виден) { int index = s; ИзменитьСтруктуру(() => слои[index].виден = visible); }
            if (GUILayout.Toggle(слой == s, слои[s].имя, EditorStyles.miniButton, GUILayout.Width(90)) && слой != s)
            { играет = false; ВыбратьКадрИСлой(кадр, s); }
            for (int k = 0; k < длительности.Count; k++)
                if (GUILayout.Toggle(слой == s && кадр == k, new GUIContent("•", $"Слой {слои[s].имя}, кадр {k + 1}"),
                    EditorStyles.miniButton, GUILayout.Width(28)) && (слой != s || кадр != k))
                { играет = false; ВыбратьКадрИСлой(k, s); }
            EditorGUILayout.EndHorizontal();
        }
    }
}
#endif
