#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public partial class РедакторКартинок
{
    enum ВыборШкалы { Ячейки, Слои, Кадры }
    ВыборШкалы видВыбораШкалы;
    readonly HashSet<int> выбранныеСлои = new(), выбранныеКадры = new();
    readonly HashSet<Vector2Int> выбранныеЯчейки = new();
    Vector2Int опораШкалы;
    bool свойстваСлоя;
    int перетаскиваниеШкалы = -1, цельШкалы = -1;
    ВыборШкалы видПеретаскивания;
    Vector2 началоПеретаскиванияШкалы;
    bool движетсяШкала;
    bool свернутьВыборПриОтпускании;
    readonly Dictionary<Vector2Int, Color32[]> буферЯчеек = new();
    Vector2Int размерБуфераЯчеек;
    readonly Dictionary<string, Texture2D> миниатюры = new();
    long ревизияМиниатюр = long.MinValue;
    object проектМиниатюр;
    readonly Dictionary<Vector2Int, bool> содержимоеЯчеек = new();
    long ревизияЯчеек = long.MinValue;
    object слоиЯчеек;
    int соседейДо = 1, соседейПосле = 1;
    float прозрачностьСоседей = .2f;
    const float высотаКадров = 34, высотаСлоя = 26, ширинаКадра = 51;

    void ОчиститьВыборШкалы()
    {
        выбранныеСлои.Clear(); выбранныеКадры.Clear(); выбранныеЯчейки.Clear();
        видВыбораШкалы = ВыборШкалы.Ячейки;
        перетаскиваниеШкалы = цельШкалы = -1; движетсяШкала = false;
    }

    void ОчиститьМиниатюры()
    {
        foreach (var texture in миниатюры.Values) if (texture != null) DestroyImmediate(texture);
        миниатюры.Clear(); ревизияМиниатюр = long.MinValue;
    }
    Texture2D МиниатюраКадра(int frame)
    {
        if (ревизияМиниатюр != ревизия || проектМиниатюр != слои)
        { ОчиститьМиниатюры(); ревизияМиниатюр = ревизия; проектМиниатюр = слои; }
        string id = кадрыПроекта[frame].идентификатор;
        if (миниатюры.TryGetValue(id, out var texture)) return texture;
        const int n = 24;
        var pixels = new Color32[n * n];
        float scale = Mathf.Min(n / (float)ш, n / (float)в);
        int w = Mathf.Max(1, Mathf.RoundToInt(ш * scale)), h = Mathf.Max(1, Mathf.RoundToInt(в * scale));
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            int source = Mathf.Min(в - 1, (int)(y / scale)) * ш + Mathf.Min(ш - 1, (int)(x / scale));
            Color32 color = default;
            foreach (var layer in слои) if (layer.виден && layer.прозрачность > 0)
                color = Наложить(color, layer.кадры[frame][source], layer.прозрачность);
            pixels[(y + (n - h) / 2) * n + x + (n - w) / 2] = color;
        }
        texture = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point };
        texture.SetPixels32(pixels); texture.Apply(false, true); миниатюры[id] = texture; return texture;
    }
    void МенюЯчейки(int s, int k)
    {
        var p = new Vector2Int(s, k);
        if (видВыбораШкалы != ВыборШкалы.Ячейки || !выбранныеЯчейки.Contains(p))
            ВыбратьНаШкале(s, k, ВыборШкалы.Ячейки, false, false);
        var selection = выбранныеЯчейки.ToArray();
        var m = new GenericMenu();
        m.AddItem(new GUIContent("Копировать ячейки"), false, () =>
        {
            буферЯчеек.Clear();
            размерБуфераЯчеек = new Vector2Int(ш, в);
            int minS = selection.Min(x => x.x), minK = selection.Min(x => x.y);
            СинхронизироватьБуфер();
            foreach (var cell in selection) буферЯчеек[new Vector2Int(cell.x - minS, cell.y - minK)] = (Color32[])слои[cell.x].кадры[cell.y].Clone();
        });
        if (буферЯчеек.Count > 0 && размерБуфераЯчеек == new Vector2Int(ш, в))
            m.AddItem(new GUIContent("Вставить ячейки"), false, () => ИзменитьСтруктуру(() =>
            {
                foreach (var pair in буферЯчеек)
                {
                    int a = s + pair.Key.x, b = k + pair.Key.y;
                    if (a < слои.Count && b < кадрыПроекта.Count)
                    {
                        слои[a].кадры[b] = (Color32[])pair.Value.Clone();
                        РаспространитьСлойКадра(a, b);
                    }
                }
                слой = s; кадр = k;
            }));
        m.AddItem(new GUIContent("Очистить выбранные ячейки"), false, () => ИзменитьСтруктуру(() =>
        {
            foreach (var cell in selection)
            {
                слои[cell.x].кадры[cell.y] = new Color32[ш * в];
                РаспространитьСлойКадра(cell.x, cell.y);
            }
        }));
        m.ShowAsContext();
    }

    bool ЕстьПиксели(int layer, int frame)
    {
        if (ревизияЯчеек != ревизия || слоиЯчеек != слои)
        { содержимоеЯчеек.Clear(); ревизияЯчеек = ревизия; слоиЯчеек = слои; }
        var key = new Vector2Int(layer, frame);
        if (!содержимоеЯчеек.TryGetValue(key, out bool filled))
        {
            filled = Array.Exists(слои[layer].кадры[frame], c => c.a != 0);
            содержимоеЯчеек[key] = filled;
        }
        return filled;
    }
    void ВыбратьНаШкале(int s, int k, ВыборШкалы kind, bool shift, bool toggle)
    {
        var p = new Vector2Int(s, k);
        if (видВыбораШкалы != kind || (!shift && !toggle))
        { выбранныеСлои.Clear(); выбранныеКадры.Clear(); выбранныеЯчейки.Clear(); опораШкалы = p; }
        видВыбораШкалы = kind;
        if (kind == ВыборШкалы.Слои)
        {
            if (shift) for (int i = Mathf.Min(опораШкалы.x, s); i <= Mathf.Max(опораШкалы.x, s); i++) выбранныеСлои.Add(i);
            else if (!toggle || !выбранныеСлои.Remove(s)) выбранныеСлои.Add(s);
            if (выбранныеСлои.Count == 0) выбранныеСлои.Add(s);
        }
        else if (kind == ВыборШкалы.Кадры)
        {
            if (shift) for (int i = Mathf.Min(опораШкалы.y, k); i <= Mathf.Max(опораШкалы.y, k); i++) выбранныеКадры.Add(i);
            else if (!toggle || !выбранныеКадры.Remove(k)) выбранныеКадры.Add(k);
            if (выбранныеКадры.Count == 0) выбранныеКадры.Add(k);
        }
        else
        {
            if (shift)
                for (int y = Mathf.Min(опораШкалы.y, k); y <= Mathf.Max(опораШкалы.y, k); y++)
                    for (int x = Mathf.Min(опораШкалы.x, s); x <= Mathf.Max(опораШкалы.x, s); x++) выбранныеЯчейки.Add(new Vector2Int(x, y));
            else if (!toggle || !выбранныеЯчейки.Remove(p)) выбранныеЯчейки.Add(p);
            if (выбранныеЯчейки.Count == 0) выбранныеЯчейки.Add(p);
        }
        ВыбратьКадрИСлой(k, s);
    }
    static List<int> ПорядокПеремещения(int count, IEnumerable<int> selection, int boundary)
    {
        var selected = new HashSet<int>(selection.Where(i => i >= 0 && i < count));
        boundary = Mathf.Clamp(boundary, 0, count);
        var moved = Enumerable.Range(0, count).Where(selected.Contains).ToList();
        var order = Enumerable.Range(0, count).Where(i => !selected.Contains(i)).ToList();
        int at = boundary - moved.Count(i => i < boundary);
        order.InsertRange(Mathf.Clamp(at, 0, order.Count), moved);
        return order;
    }
    void ПереставитьШкалу(ВыборШкалы kind, IEnumerable<int> selection, int boundary)
    {
        if (kind == ВыборШкалы.Кадры && !МожноРедактироватьКадры) return;
        var selected = selection.ToArray();
        int count = kind == ВыборШкалы.Слои ? слои.Count : кадрыПроекта.Count;
        var order = ПорядокПеремещения(count, selected, boundary);
        if (order.SequenceEqual(Enumerable.Range(0, count))) return;
        ИзменитьСтруктуру(() =>
        {
            if (kind == ВыборШкалы.Слои)
            {
                var old = слои; слои = order.Select(i => old[i]).ToList();
                слой = order.IndexOf(слой); видВыбораШкалы = kind; выбранныеСлои.Clear();
                foreach (int oldIndex in selected) выбранныеСлои.Add(order.IndexOf(oldIndex));
            }
            else
            {
                var old = кадрыПроекта; кадрыПроекта = order.Select(i => old[i]).ToList();
                foreach (var s in слои) { var frames = s.кадры; s.кадры = order.Select(i => frames[i]).ToList(); }
                кадр = order.IndexOf(кадр); видВыбораШкалы = kind; выбранныеКадры.Clear();
                foreach (int oldIndex in selected) выбранныеКадры.Add(order.IndexOf(oldIndex));
            }
        });
    }
    void ИзменитьВыборШкалы(ВыборШкалы kind, int[] selection, bool duplicate)
    {
        if (kind == ВыборШкалы.Кадры && !МожноРедактироватьКадры) return;
        var indices = selection.Distinct().OrderBy(i => i).ToArray();
        if (indices.Length == 0) return;
        bool layers = kind == ВыборШкалы.Слои;
        int count = layers ? слои.Count : кадрыПроекта.Count;
        int next = count + (duplicate ? indices.Length : -indices.Length);
        if (next < 1 || !МожноДобавить(layers ? next : слои.Count, layers ? кадрыПроекта.Count : next)) return;
        ИзменитьСтруктуру(() =>
        {
            if (layers)
            {
                if (duplicate)
                    for (int n = indices.Length - 1; n >= 0; n--)
                    {
                        var copy = слои[indices[n]].Копия(); copy.имя += " копия"; слои.Insert(indices[n] + 1, copy);
                        ЗапомнитьНовыйСлой(copy, кадр);
                    }
                else for (int n = indices.Length - 1; n >= 0; n--) слои.RemoveAt(indices[n]);
                слой = Mathf.Clamp(indices[0], 0, слои.Count - 1);
            }
            else
            {
                if (duplicate) ПодготовитьЦельЧерновика();
                var copied = new List<((Texture2D texture, RectInt area) source, КадрАнимации frame)>();
                for (int n = indices.Length - 1; n >= 0; n--)
                {
                    int i = indices[n];
                    if (duplicate)
                    {
                        var frame = кадрыПроекта[i];
                        var copy = new КадрАнимации(НовыйId(), frame.длительность);
                        copied.Add((ИсточникКадра(frame), copy));
                        СоздатьЧерновик(copy, frame);
                        кадрыПроекта.Insert(i + 1, copy);
                        foreach (var s in слои) s.кадры.Insert(i + 1, (Color32[])s.кадры[i].Clone());
                    }
                    else
                    {
                        черновикиКадров.Remove(кадрыПроекта[i].идентификатор);
                        кадрыПроекта.RemoveAt(i); foreach (var s in слои) s.кадры.RemoveAt(i);
                    }
                }
                foreach (var item in copied)
                    СохранитьГраницыИсходныхКадров(item.source, кадрыПроекта.IndexOf(item.frame));
                кадр = Mathf.Clamp(indices[0], 0, кадрыПроекта.Count - 1);
            }
            выбранныеСлои.Clear(); выбранныеКадры.Clear(); выбранныеЯчейки.Clear();
        });
    }
    void МенюШкалы(ВыборШкалы kind, int s, int k)
    {
        if (kind == ВыборШкалы.Кадры && !МожноРедактироватьКадры) return;
        if (kind == ВыборШкалы.Слои && (видВыбораШкалы != kind || !выбранныеСлои.Contains(s)) ||
            kind == ВыборШкалы.Кадры && (видВыбораШкалы != kind || !выбранныеКадры.Contains(k)))
            ВыбратьНаШкале(s, k, kind, false, false);
        int[] selected = (kind == ВыборШкалы.Слои ? выбранныеСлои : выбранныеКадры).ToArray();
        var menu = new GenericMenu();
        string noun = kind == ВыборШкалы.Слои ? "слои" : "кадры";
        menu.AddItem(new GUIContent("Дублировать " + noun), false, () => ИзменитьВыборШкалы(kind, selected, true));
        if (selected.Length < (kind == ВыборШкалы.Слои ? слои.Count : кадрыПроекта.Count))
            menu.AddItem(new GUIContent("Удалить " + noun), false, () => ИзменитьВыборШкалы(kind, selected, false));
        else menu.AddDisabledItem(new GUIContent("Удалить " + noun));
        if (kind == ВыборШкалы.Слои)
        {
            menu.AddSeparator("");
            menu.AddItem(new GUIContent("Свойства слоя"), свойстваСлоя, () => { свойстваСлоя = !свойстваСлоя; Repaint(); });
            menu.AddItem(new GUIContent("Показать выбранные"), false, () => ИзменитьСтруктуру(() => { foreach (int i in selected) слои[i].виден = true; }));
            menu.AddItem(new GUIContent("Скрыть выбранные"), false, () => ИзменитьСтруктуру(() => { foreach (int i in selected) слои[i].виден = false; }));
        }
        menu.ShowAsContext();
    }
    void МенюСоседнихКадров()
    {
        var m = new GenericMenu();
        m.AddItem(new GUIContent("Показывать"), соседниеКадры, () => { соседниеКадры = !соседниеКадры; нужноОбновитьХолст = true; СохранитьРабочееМесто(); Repaint(); });
        for (int i = 0; i <= 4; i++)
        {
            int n = i;
            m.AddItem(new GUIContent("До кадра/" + n), соседейДо == n, () => { соседейДо = n; нужноОбновитьХолст = true; СохранитьРабочееМесто(); Repaint(); });
            m.AddItem(new GUIContent("После кадра/" + n), соседейПосле == n, () => { соседейПосле = n; нужноОбновитьХолст = true; СохранитьРабочееМесто(); Repaint(); });
        }
        m.AddSeparator("");
        foreach (float value in new[] { .1f, .2f, .4f, .6f })
        {
            float a = value;
            m.AddItem(new GUIContent("Непрозрачность/" + (a * 100).ToString("0") + "%"), Mathf.Approximately(прозрачностьСоседей, a),
                () => { прозрачностьСоседей = a; нужноОбновитьХолст = true; СохранитьРабочееМесто(); Repaint(); });
        }
        m.ShowAsContext();
    }

    void МенюАнимаций()
    {
        var m = new GenericMenu();
        var current = целевойАссет as КадроваяАнимация;
        foreach (var animation in СвязанныеАнимации())
        {
            var item = animation;
            m.AddItem(new GUIContent(item.name.Replace("/", "∕")), item == current, () => ВыбратьАнимацию(item));
        }
        m.AddSeparator("");
        m.AddItem(new GUIContent("Создать анимацию…"), false, СоздатьСвязаннуюАнимацию);
        if (current != null)
        {
            m.AddItem(new GUIContent("Переименовать…"), false, () => ПереименоватьАнимацию(current));
            m.AddItem(new GUIContent("Дублировать…"), false, () => ДублироватьАнимацию(current));
            m.AddItem(new GUIContent("Удалить…"), false, () => УдалитьАнимацию(current));
        }
        m.ShowAsContext();
    }

    void МенюДобавленияКадра()
    {
        var m = new GenericMenu();
        m.AddItem(new GUIContent("Пустой кадр"), false, ДобавитьПустойЧерновик);
        m.AddItem(new GUIContent("Независимая копия кадра",
            "Копирует весь холст и слои. Исходные кадры сохраняют пиксели в границах спрайта."), false, ДобавитьНезависимуюКопиюКадра);
        m.AddItem(new GUIContent("Повторить текущий спрайт"), false, ДобавитьКадр);
        m.AddItem(new GUIContent("Добавить спрайт из проекта…"), false, ДобавитьСпрайтКадром);
        if (СпрайтыВыделены()) m.AddItem(new GUIContent("Добавить выделенные спрайты"), false, ДобавитьВыделенныеСпрайты);
        else m.AddDisabledItem(new GUIContent("Добавить выделенные спрайты"));
        m.AddSeparator("");
        m.AddItem(new GUIContent("Отделить текущий кадр",
            "Отделяет весь холст со слоями. Штрихи за границей исходного спрайта остаются в копии."), false, СоздатьНезависимуюКопиюКадра);
        m.AddItem(new GUIContent("Открыть источник кадра"), false, ОткрытьИсточникКадра);
        m.ShowAsContext();
    }

    void ПанельПроекта(Rect r)
    {
        if (слои.Count == 0 || кадрыПроекта.Count == 0) return;
        Фон(r, EditorGUIUtility.isProSkin ? new Color(.22f, .22f, .22f) : new Color(.75f, .75f, .75f));
        if (position.width >= 900)
        {
            bool open = ЗаголовокПанели(Строка(r, 0, 23), "Слои и кадры", !рабочие.свернутаШкала);
            if (open == рабочие.свернутаШкала) { рабочие.свернутаШкала = !open; СохранитьРабочееМесто(); }
            if (!open) return;
            r = new Rect(r.x, r.y + 23, r.width, Mathf.Max(0, r.height - 23));
        }
        Rect animations = new Rect(r.x + 4, r.y + 3, r.width - 8, 22);
        bool animation = целевойАссет is КадроваяАнимация || черноваяАнимация;
        string animationName = целевойАссет is КадроваяАнимация selectedAnimation ? selectedAnimation.name : черноваяАнимация ? "Новая анимация" : "Анимации";
        if (GUI.Button(СледующийЭлемент(ref animations, Mathf.Min(135, animations.width)), new GUIContent(animationName + " ▾", "Выбрать связанную анимацию или изменить её"), EditorStyles.toolbarDropDown)) МенюАнимаций();
        if (GUI.Button(СледующийЭлемент(ref animations, 75), new GUIContent("+ Новая", "Создать кадровую анимацию"), EditorStyles.miniButton)) СоздатьСвязаннуюАнимацию();
        if (animation)
        {
            bool loop = GUI.Toggle(СледующийЭлемент(ref animations, 76), повторятьКадры,
                new GUIContent("Повторять", "Зациклить выбранную анимацию"), EditorStyles.miniButton);
            if (animation && loop != повторятьКадры)
            { Запомнить(); повторятьКадры = loop; изменено = true; Repaint(); }
        }
        if (целевойАссет is КадроваяАнимация)
        {
            if (GUI.Button(СледующийЭлемент(ref animations, 69), new GUIContent("Источник", "Открыть спрайт текущего кадра"), EditorStyles.miniButton)) ОткрытьИсточникКадра();
        }
        else if (исходная != null &&
            GUI.Button(СледующийЭлемент(ref animations, 74), new GUIContent("Спрайты ▾", "Выбрать спрайт или весь атлас"), EditorStyles.toolbarDropDown)) ВыбратьСпрайтАтласа();
        Rect bar = new Rect(r.x + 4, r.y + 29, r.width - 8, 23);
        using (new EditorGUI.DisabledScope(!animation || кадрыПроекта.Count < 2))
            if (GUI.Button(СледующийЭлемент(ref bar, 29), new GUIContent(играет ? "Ⅱ" : "▶", "Воспроизвести или остановить анимацию"), EditorStyles.miniButton)) ПереключитьПросмотр();
        if (GUI.Button(СледующийЭлемент(ref bar, 53), new GUIContent("+ Слой", "Добавить пустой слой"), EditorStyles.miniButton)) ДобавитьСлой(false);
        using (new EditorGUI.DisabledScope(!МожноРедактироватьКадры))
            if (GUI.Button(СледующийЭлемент(ref bar, 68), new GUIContent("+ Кадр ▾", "Добавить или скопировать спрайт в анимации"), EditorStyles.miniButton)) МенюДобавленияКадра();
        if (GUI.Button(СледующийЭлемент(ref bar, 91), new GUIContent(соседниеКадры ? "Соседние ●" : "Соседние ▾", "Настроить соседние кадры"), EditorStyles.miniButton)) МенюСоседнихКадров();
        if (GUI.Button(СледующийЭлемент(ref bar, 28), new GUIContent("⚙", "Свойства слоя и кадра"), EditorStyles.miniButton)) свойстваСлоя = !свойстваСлоя;
        if (animation && bar.width >= 76)
        {
            GUI.Label(СледующийЭлемент(ref bar, 37), "К/с", EditorStyles.miniLabel);
            EditorGUI.BeginChangeCheck();
            float fps = EditorGUI.DelayedFloatField(СледующийЭлемент(ref bar, 38), частотаПроекта);
            if (EditorGUI.EndChangeCheck() && КадрАнимации.ВернаяДлительность(fps)) ИзменитьСтруктуру(() => частотаПроекта = fps);
        }
        if (свойстваСлоя)
        {
            Rect props = new Rect(r.x + 4, r.y + 55, r.width - 8, 22);
            var layer = слои[слой]; var frame = кадрыПроекта[кадр];
            EditorGUI.BeginChangeCheck();
            string name = EditorGUI.DelayedTextField(СледующийЭлемент(ref props, Mathf.Min(125, props.width * .30f)), new GUIContent("Имя"), layer.имя);
            float alpha = EditorGUI.Slider(СледующийЭлемент(ref props, Mathf.Min(155, props.width * .40f)), new GUIContent("Слой"), layer.прозрачность, 0, 1);
            bool auto = !frame.индивидуальнаяДлительность;
            float duration = ВремяКадраПроекта(кадр);
            if (animation)
            {
                auto = GUI.Toggle(СледующийЭлемент(ref props, 43), auto, new GUIContent("Авто", "Длительность по частоте кадров"), EditorStyles.miniButton);
                using (new EditorGUI.DisabledScope(auto))
                    duration = EditorGUI.DelayedFloatField(props, duration);
            }
            if (EditorGUI.EndChangeCheck() && !float.IsNaN(duration) && !float.IsInfinity(duration))
                ИзменитьСтруктуру(() => { layer.имя = name; layer.прозрачность = alpha; if (animation) frame.длительность = auto ? 0 : Mathf.Clamp(duration, .01f, 60); });
        }
        float y = r.y + (свойстваСлоя ? 79 : 55);
        Rect view = new Rect(r.x, y, r.width, Mathf.Max(1, r.yMax - y));
        float labelWidth = Mathf.Clamp(r.width * .25f, 105, 170);
        float cw = Mathf.Max(view.width - 17, labelWidth + кадрыПроекта.Count * ширинаКадра);
        float ch = Mathf.Max(view.height - 17, высотаКадров + слои.Count * высотаСлоя);
        прокруткаСлоёв = GUI.BeginScrollView(view, прокруткаСлоёв, new Rect(0, 0, cw, ch), false, false);
        Event e = Event.current;
        GUI.Label(new Rect(5, 0, labelWidth - 8, высотаКадров), "Слой / кадр", EditorStyles.miniBoldLabel);
        int control = GUIUtility.GetControlID(FocusType.Passive);
        void Handle(Rect cell, int s, int k, ВыборШкалы kind)
        {
            if (e.type == EventType.ContextClick && cell.Contains(e.mousePosition) && kind != ВыборШкалы.Ячейки)
            { МенюШкалы(kind, s, k); e.Use(); return; }
            if (e.type == EventType.MouseDown && e.button == 0 && cell.Contains(e.mousePosition))
            {
                bool selected = kind == ВыборШкалы.Слои ? видВыбораШкалы == kind && выбранныеСлои.Contains(s) :
                    kind == ВыборШкалы.Кадры && видВыбораШкалы == kind && выбранныеКадры.Contains(k);
                свернутьВыборПриОтпускании = selected && !e.shift && !e.control && !e.command;
                if (свернутьВыборПриОтпускании) ВыбратьКадрИСлой(k, s);
                else ВыбратьНаШкале(s, k, kind, e.shift, e.control || e.command);
                if (kind == ВыборШкалы.Слои || kind == ВыборШкалы.Кадры && animation)
                {
                    перетаскиваниеШкалы = kind == ВыборШкалы.Слои ? s : k; видПеретаскивания = kind;
                    началоПеретаскиванияШкалы = e.mousePosition; GUIUtility.hotControl = control;
                }
                e.Use();
            }
        }
        for (int k = 0; k < кадрыПроекта.Count; k++)
        {
            Rect cell = new Rect(labelWidth + k * ширинаКадра, 1, ширинаКадра - 2, высотаКадров - 2);
            if (cell.xMax < прокруткаСлоёв.x || cell.x > прокруткаСлоёв.x + view.width) continue;
            Фон(cell, кадр == k || видВыбораШкалы == ВыборШкалы.Кадры && выбранныеКадры.Contains(k) ? ЦветВыбора : ЦветРазделителя);
            if (Event.current.type == EventType.Repaint)
            {
                GUI.DrawTexture(new Rect(cell.x + 2, cell.y + 4, 24, 24), МиниатюраКадра(k), ScaleMode.ScaleToFit, true);
                GUI.Label(new Rect(cell.x + 27, cell.y, 22, cell.height), (k + 1).ToString(), EditorStyles.centeredGreyMiniLabel);
            }
            Handle(cell, слой, k, ВыборШкалы.Кадры);
        }
        for (int s = слои.Count - 1; s >= 0; s--)
        {
            float sy = высотаКадров + (слои.Count - 1 - s) * высотаСлоя;
            if (sy + высотаСлоя < прокруткаСлоёв.y || sy > прокруткаСлоёв.y + view.height) continue;
            Rect name = new Rect(25, sy, labelWidth - 27, высотаСлоя - 2);
            Фон(name, слой == s || видВыбораШкалы == ВыборШкалы.Слои && выбранныеСлои.Contains(s) ? ЦветВыбора : ЦветРазделителя);
            bool visible = GUI.Toggle(new Rect(2, sy + 2, 21, 21), слои[s].виден, new GUIContent("●", "Видимость слоя"), EditorStyles.miniButton);
            if (visible != слои[s].виден) { int i = s; ИзменитьСтруктуру(() => слои[i].виден = visible); }
            GUI.Label(new Rect(name.x + 3, name.y, name.width - 5, name.height), new GUIContent(слои[s].имя, слои[s].имя), EditorStyles.label);
            Handle(name, s, кадр, ВыборШкалы.Слои);
            for (int k = 0; k < кадрыПроекта.Count; k++)
            {
                Rect cell = new Rect(labelWidth + k * ширинаКадра, sy, ширинаКадра - 2, высотаСлоя - 2);
                if (cell.xMax < прокруткаСлоёв.x || cell.x > прокруткаСлоёв.x + view.width) continue;
                bool selected = видВыбораШкалы == ВыборШкалы.Ячейки && выбранныеЯчейки.Contains(new Vector2Int(s, k));
                Фон(cell, selected || s == слой && k == кадр ? ЦветВыбора : ЦветРазделителя);
                GUI.Label(cell, new GUIContent(ЕстьПиксели(s, k) ? "●" : "○", "Щелчок — выбрать, Shift — диапазон, Ctrl — добавить, ПКМ — действия"), EditorStyles.centeredGreyMiniLabel);
                Handle(cell, s, k, ВыборШкалы.Ячейки);
                if (e.type == EventType.ContextClick && cell.Contains(e.mousePosition))
                { ВыбратьНаШкале(s, k, ВыборШкалы.Ячейки, false, false); МенюЯчейки(s, k); e.Use(); }
            }
        }
        if (GUIUtility.hotControl == control && перетаскиваниеШкалы >= 0)
        {
            if (e.type == EventType.MouseDrag)
            {
                движетсяШкала |= (e.mousePosition - началоПеретаскиванияШкалы).sqrMagnitude > 25;
                if (видПеретаскивания == ВыборШкалы.Кадры)
                    цельШкалы = Mathf.Clamp(Mathf.RoundToInt((e.mousePosition.x - labelWidth) / ширинаКадра), 0, кадрыПроекта.Count);
                else
                    цельШкалы = Mathf.Clamp(слои.Count - Mathf.RoundToInt((e.mousePosition.y - высотаКадров) / высотаСлоя), 0, слои.Count);
                e.Use(); Repaint();
            }
            else if (e.type == EventType.MouseUp)
            {
                GUIUtility.hotControl = 0; int target = цельШкалы; bool move = движетсяШкала;
                var kind = видПеретаскивания; int[] selection = (kind == ВыборШкалы.Слои ? выбранныеСлои : выбранныеКадры).ToArray();
                if (!move && свернутьВыборПриОтпускании)
                    ВыбратьНаШкале(kind == ВыборШкалы.Слои ? перетаскиваниеШкалы : слой,
                        kind == ВыборШкалы.Кадры ? перетаскиваниеШкалы : кадр, kind, false, false);
                перетаскиваниеШкалы = цельШкалы = -1; движетсяШкала = false; e.Use();
                GUI.EndScrollView();
                if (move && target >= 0) ПереставитьШкалу(kind, selection, target);
                return;
            }
            if (движетсяШкала && цельШкалы >= 0)
            {
                if (видПеретаскивания == ВыборШкалы.Кадры) Фон(new Rect(labelWidth + цельШкалы * ширинаКадра, 0, 2, ch), Color.cyan);
                else Фон(new Rect(0, высотаКадров + (слои.Count - цельШкалы) * высотаСлоя, cw, 2), Color.cyan);
            }
        }
        GUI.EndScrollView();
    }
}
#endif
