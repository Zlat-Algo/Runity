#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using Object = UnityEngine.Object;

public partial class РедакторКартинок
{
    // Связи вычисляются по ссылкам кадров. Данные этого сеанса не сериализуются.
    static List<КадроваяАнимация> найденныеАнимации;
    readonly Dictionary<(Texture2D, RectInt), HashSet<string>> слоиИсточников = new();
    readonly Dictionary<(Texture2D, RectInt), Запись> исходныеЗаписи = new();
    readonly Dictionary<Texture2D, string> отпечаткиИсточников = new();
    readonly HashSet<string> известныеСлоиИсточников = new();
    const int выборИсточникаКадра = 72914;

    [InitializeOnLoadMethod]
    static void ПодключитьПоискАнимаций()
    {
        EditorApplication.projectChanged -= СброситьПоискАнимаций;
        EditorApplication.projectChanged += СброситьПоискАнимаций;
    }

    static void СброситьПоискАнимаций() => найденныеАнимации = null;

    void СброситьИсточники()
    {
        слоиИсточников.Clear(); исходныеЗаписи.Clear(); отпечаткиИсточников.Clear(); известныеСлоиИсточников.Clear();
    }

    static (Texture2D texture, RectInt area) ИсточникКадра(КадрАнимации frame)
    {
        if (frame == null) return default;
        Sprite sprite = frame.спрайт;
        Texture2D texture = sprite == null ? frame.картинка :
            UnityEditor.Sprites.SpriteUtility.GetSpriteTexture(sprite, false) ?? sprite.texture;
        if (texture == null) return default;
        Rect r = sprite == null ? new Rect(0, 0, texture.width, texture.height) : sprite.rect;
        return (texture, new RectInt(Mathf.RoundToInt(r.x), Mathf.RoundToInt(r.y),
            Mathf.RoundToInt(r.width), Mathf.RoundToInt(r.height)));
    }

    static string ПутьИсточника(КадрАнимации frame) =>
        AssetDatabase.GetAssetPath(frame?.спрайт != null ? (Object)frame.спрайт : frame?.картинка);

    List<КадроваяАнимация> СвязанныеАнимации()
    {
        var textures = new HashSet<Texture2D>();
        if (целевойАссет is КадроваяАнимация current)
        {
            foreach (var frame in current.кадры)
            {
                var texture = ИсточникКадра(frame).texture;
                if (texture != null) textures.Add(texture);
            }
        }
        else if (исходная != null) textures.Add(исходная);
        if (найденныеАнимации == null)
            найденныеАнимации = AssetDatabase.FindAssets("t:КадроваяАнимация")
                .Select(AssetDatabase.GUIDToAssetPath)
                .SelectMany(p => AssetDatabase.LoadAllAssetsAtPath(p).OfType<КадроваяАнимация>())
                .Distinct().ToList();
        Sprite selected = целевойАссет is Texture2D ? открытыйОбъект as Sprite : null;
        return найденныеАнимации.Where(a => a != null && (a == целевойАссет ||
            a.кадры.Any(f => selected != null ? f?.спрайт == selected : textures.Contains(ИсточникКадра(f).texture))))
            .OrderBy(a => a.name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    void ВыбратьАнимацию(КадроваяАнимация animation)
    {
        if (animation != null && animation != целевойАссет) ЗагрузитьАссет(animation);
    }

    void СоздатьСвязаннуюАнимацию()
    {
        if (пиксели == null) return;
        if ((изменено || целевойАссет == null) && !СохранитьАссет(false)) return;
        List<КадрАнимации> frames;
        if (целевойАссет is КадроваяАнимация animation)
            frames = animation.кадры.Select(f => new КадрАнимации(НовыйId(), f.длительность, f.спрайт, f.картинка)).ToList();
        else if (открытыйОбъект is Sprite sprite)
            frames = new List<КадрАнимации> { new КадрАнимации(НовыйId(), 0, sprite) };
        else
        {
            var sprites = AssetDatabase.LoadAllAssetsAtPath(путь ?? "").OfType<Sprite>()
                .Where(s => (UnityEditor.Sprites.SpriteUtility.GetSpriteTexture(s, false) ?? s.texture) == исходная)
                .OrderBy(s => s.name, StringComparer.Ordinal).ToList();
            if (sprites.Count > 1)
            {
                var menu = new GenericMenu();
                menu.AddDisabledItem(new GUIContent("Выберите начальный спрайт"));
                foreach (var item in sprites)
                {
                    var selected = item;
                    menu.AddItem(new GUIContent(item.name.Replace("/", "∕")), false, () =>
                        СоздатьАссетАнимации(new List<КадрАнимации> { new КадрАнимации(НовыйId(), 0, selected) },
                            "Новая анимация", частотаПроекта, true));
                }
                menu.ShowAsContext(); return;
            }
            frames = sprites.Count > 0
                ? new List<КадрАнимации> { new КадрАнимации(НовыйId(), 0, sprites[0]) }
                : new List<КадрАнимации> { new КадрАнимации(НовыйId(), 0, null, исходная) };
        }
        СоздатьАссетАнимации(frames, "Новая анимация", частотаПроекта, true);
    }

    void СоздатьАссетАнимации(List<КадрАнимации> frames, string name, float rate, bool loop, float ppu = 100f)
    {
        string destination = EditorUtility.SaveFilePanelInProject("Сохранить кадровую анимацию", name, "asset",
            "Выберите новое имя ассета.");
        if (string.IsNullOrEmpty(destination)) return;
        if (File.Exists(destination) || File.Exists(destination + ".meta"))
        { EditorUtility.DisplayDialog("Анимация", "Выберите новое имя.", "Закрыть"); return; }
        var animation = ScriptableObject.CreateInstance<КадроваяАнимация>();
        animation.кадры.Clear(); animation.кадры.AddRange(frames);
        animation.кадровВСекунду = rate; animation.повторять = loop;
        var serialized = new SerializedObject(animation);
        serialized.FindProperty("_пикселейНаЕдиницу").floatValue = ppu; serialized.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.CreateAsset(animation, destination);
        AssetDatabase.SaveAssetIfDirty(animation); СброситьПоискАнимаций();
        ЗагрузитьАссет(animation);
        Selection.activeObject = animation;
    }

    void ПереименоватьАнимацию(КадроваяАнимация animation)
    {
        if (animation == null) return;
        string old = AssetDatabase.GetAssetPath(animation);
        string destination = EditorUtility.SaveFilePanelInProject("Переименовать анимацию", animation.name, "asset",
            "Введите новое имя в той же папке.", Path.GetDirectoryName(old)?.Replace('\\', '/'));
        if (string.IsNullOrEmpty(destination)) return;
        if (Path.GetDirectoryName(old) != Path.GetDirectoryName(destination))
        { EditorUtility.DisplayDialog("Анимация", "Для перемещения используйте окно Project.", "Закрыть"); return; }
        string error = AssetDatabase.RenameAsset(old, Path.GetFileNameWithoutExtension(destination));
        if (!string.IsNullOrEmpty(error)) EditorUtility.DisplayDialog("Анимация", error, "Закрыть");
        СброситьПоискАнимаций(); Repaint();
    }

    void ДублироватьАнимацию(КадроваяАнимация animation)
    {
        if (animation == null) return;
        if (целевойАссет != animation)
        {
            ЗагрузитьАссет(animation);
            if (целевойАссет != animation) return;
        }
        bool legacy = animation.данныеРедактирования != null && animation.данныеРедактирования.Length > 0;
        if (изменено || legacy)
        {
            if (!EditorUtility.DisplayDialog("Дублировать анимацию",
                "Сохранить текущие изменения и перенести старые слои перед созданием копии?", "Сохранить", "Отмена")) return;
            if (!СохранитьАссет(false)) return;
        }
        СоздатьАссетАнимации(animation.кадры.Select(f => new КадрАнимации(НовыйId(), f.длительность, f.спрайт, f.картинка)).ToList(),
            animation.name + " копия", animation.кадровВСекунду, animation.повторять, animation.пикселейНаЕдиницу);
    }

    void УдалитьАнимацию(КадроваяАнимация animation)
    {
        if (animation == null) return;
        string path = AssetDatabase.GetAssetPath(animation);
        bool embedded = AssetDatabase.LoadAllAssetsAtPath(path).Any(a => a != null && a != animation);
        string message = embedded
            ? "В ассете есть встроенные объекты. Удаление также уничтожит ссылки на них. Удалить весь ассет?"
            : "Удалить выбранную анимацию? Спрайты и изображения останутся на месте.";
        if (!EditorUtility.DisplayDialog("Удалить анимацию", message, "Удалить", "Отмена")) return;
        if (целевойАссет == animation && изменено && !EditorUtility.DisplayDialog("Редактор картинок",
            "Закрыть несохранённые изменения?", "Закрыть", "Отмена")) return;
        if (!AssetDatabase.DeleteAsset(path)) return;
        СброситьПоискАнимаций();
        if (целевойАссет == animation) Новая(32, 32);
    }

    void ДобавитьСпрайтКадром()
    {
        EditorGUIUtility.ShowObjectPicker<Sprite>(null, false, "", выборИсточникаКадра);
    }

    void ОбработатьВыборИсточника()
    {
        var e = Event.current;
        if (e == null || e.type != EventType.ExecuteCommand || e.commandName != "ObjectSelectorClosed" ||
            EditorGUIUtility.GetObjectPickerControlID() != выборИсточникаКадра) return;
        var sprite = EditorGUIUtility.GetObjectPickerObject() as Sprite;
        if (sprite != null) ДобавитьИсточникКадром(new КадрАнимации(НовыйId(), 0, sprite));
        e.Use(); GUIUtility.ExitGUI();
    }

    void ОткрытьИсточникКадра()
    {
        if (кадрыПроекта.Count == 0) return;
        var f = кадрыПроекта[кадр];
        Object source = f.спрайт != null ? (Object)f.спрайт : f.картинка;
        if (source != null) ЗагрузитьАссет(source);
    }

    void ВыбратьСпрайтАтласа()
    {
        Texture2D texture = исходная;
        if (texture == null && кадрыПроекта.Count > 0) texture = ИсточникКадра(кадрыПроекта[кадр]).texture;
        if (texture == null) return;
        string path = AssetDatabase.GetAssetPath(texture);
        var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
            .Where(s => (UnityEditor.Sprites.SpriteUtility.GetSpriteTexture(s, false) ?? s.texture) == texture)
            .OrderBy(s => s.name, StringComparer.Ordinal).ToList();
        var menu = new GenericMenu();
        var whole = texture;
        menu.AddItem(new GUIContent("Весь атлас"), false, () => ЗагрузитьАссет(whole));
        menu.AddSeparator("");
        foreach (var sprite in sprites)
        {
            var selected = sprite;
            menu.AddItem(new GUIContent(sprite.name.Replace("/", "∕")), открытыйОбъект == sprite,
                () => ЗагрузитьАссет(selected));
        }
        menu.ShowAsContext();
    }

    static RectInt Пересечение(RectInt a, RectInt b)
    {
        int x = Math.Max(a.x, b.x), y = Math.Max(a.y, b.y);
        return new RectInt(x, y, Math.Max(0, Math.Min(a.xMax, b.xMax) - x),
            Math.Max(0, Math.Min(a.yMax, b.yMax) - y));
    }

    // Собирает слои области из ранее сохранённых срезов и незанятых пикселей атласа.
    static Запись СобратьЗаписьОбласти(List<Запись> records, RectInt area, Color32[] canvas, int width,
        Dictionary<Запись, bool> validity = null)
    {
        var hits = records.Where(r => r.область.Overlaps(area)).ToList();
        if (hits.Count == 0) return null;
        if (hits.Count == 1 && hits[0].область == area) return hits[0];
        var result = new Запись { область = area, ширина = area.width, высота = area.height,
            режим = hits[0].режим, частота = hits[0].частота, кадры = new List<КадрАнимации> { new КадрАнимации() } };
        var uncovered = ВырезатьОбласть(canvas, width, area);
        bool valid = true;
        foreach (var hit in hits)
        {
            var intersection = Пересечение(hit.область, area);
            var local = new RectInt(intersection.x - area.x, intersection.y - area.y, intersection.width, intersection.height);
            Вставить(uncovered, area.width, new Color32[local.width * local.height], local.width, local.height, local.x, local.y);
            valid &= validity != null ? validity[hit] :
                hit.отпечаток == Отпечаток(БайтыПикселей(ВырезатьОбласть(canvas, width, hit.область)));
        }
        if (uncovered.Any(c => c.r != 0 || c.g != 0 || c.b != 0 || c.a != 0))
            result.слои.Add(new Слой { имя = "Слой 1", кадры = new List<Color32[]> { uncovered } });
        foreach (var hit in hits)
        {
            var intersection = Пересечение(hit.область, area);
            var localSource = new RectInt(intersection.x - hit.область.x, intersection.y - hit.область.y,
                intersection.width, intersection.height);
            int previous = -1;
            foreach (var layer in hit.слои)
            {
                int index = result.слои.FindIndex(previous + 1, l => ОдинаковыйСлой(l, layer));
                if (index < 0)
                {
                    index = result.слои.Count;
                    result.слои.Add(new Слой { имя = layer.имя, виден = layer.виден, прозрачность = layer.прозрачность,
                        кадры = new List<Color32[]> { new Color32[area.width * area.height] } });
                }
                var part = ВырезатьОбласть(layer.кадры[0], hit.область.width, localSource);
                Вставить(result.слои[index].кадры[0], area.width, part, intersection.width, intersection.height,
                    intersection.x - area.x, intersection.y - area.y);
                previous = index;
            }
        }
        result.отпечаток = valid ? Отпечаток(БайтыПикселей(ВырезатьОбласть(canvas, width, area))) : "";
        return result;
    }

    static List<Запись> ЗаписиОбластей(List<Запись> records, Color32[] pixels, int width)
    {
        var result = new List<Запись>();
        foreach (var record in records)
        {
            if (!record.полосой) { result.Add(record); continue; }
            bool valid = record.отпечаток == Отпечаток(БайтыПикселей(ВырезатьОбласть(pixels, width, record.область)));
            for (int k = 0; k < record.кадры.Count; k++)
            {
                var area = new RectInt(record.область.x + k * record.ширина, record.область.y, record.ширина, record.высота);
                result.Add(new Запись { область = area, ширина = area.width, высота = area.height, режим = record.режим,
                    частота = record.частота, кадры = new List<КадрАнимации> { record.кадры[k].Копия() },
                    слои = record.слои.Select(l => new Слой { имя = l.имя, виден = l.виден, прозрачность = l.прозрачность,
                        кадры = new List<Color32[]> { l.кадры[k] } }).ToList(),
                    отпечаток = valid ? Отпечаток(БайтыПикселей(ВырезатьОбласть(pixels, width, area))) : "" });
            }
        }
        return result;
    }

    sealed class ЧтениеТекстуры
    {
        public Color32[] pixels;
        public int width;
        public List<Запись> records;
        public Dictionary<Запись, bool> validity;
        public string hash;
    }

    Dictionary<Texture2D, ЧтениеТекстуры> кэшПодбора;
    void НачатьКэшПодбора() => кэшПодбора = new();
    void ЗавершитьКэшПодбора() => кэшПодбора = null;

    (Запись record, string hash) ПрочитатьДляПодбора((Texture2D texture, RectInt area) key)
    {
        if (кэшПодбора == null) return ПрочитатьОбласть(key.texture, key.area);
        if (!кэшПодбора.TryGetValue(key.texture, out var source))
            кэшПодбора[key.texture] = source = ПрочитатьТекстуру(key.texture);
        return ПрочитатьОбласть(key.texture, key.area, source);
    }

    static ЧтениеТекстуры ПрочитатьТекстуру(Texture2D texture)
    {
        string path = AssetDatabase.GetAssetPath(texture);
        bool png = path.StartsWith("Assets/", StringComparison.Ordinal) && path.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
        byte[] raw = png ? File.ReadAllBytes(path) : null;
        int width = texture.width, height = texture.height;
        Color32[] pixels = png ? ПрочитатьPNG(raw, out width, out height) : ПрочитатьНативную(texture);
        var data = png ? ДанныеPNG.Прочитать(raw) : ДанныеНативной(texture, path)?.данные;
        var records = ЗаписиОбластей(Распаковать(data), pixels, width);
        var validity = records.ToDictionary(r => r, r => r.отпечаток ==
            Отпечаток(БайтыПикселей(ВырезатьОбласть(pixels, width, r.область))));
        return new ЧтениеТекстуры { pixels = pixels, width = width, records = records, validity = validity,
            hash = Отпечаток(raw ?? БайтыПикселей(pixels)) };
    }

    static (Запись record, string hash) ПрочитатьОбласть(Texture2D texture, RectInt area, ЧтениеТекстуры source = null)
    {
        source ??= ПрочитатьТекстуру(texture);
        var pixels = source.pixels; int width = source.width;
        var records = source.records;
        var part = ВырезатьОбласть(pixels, width, area);
        var record = СобратьЗаписьОбласти(records, area, pixels, width, source.validity);
        string fingerprint = Отпечаток(БайтыПикселей(part));
        if (record != null && record.отпечаток != fingerprint)
        {
            bool restore = !Application.isBatchMode && EditorUtility.DisplayDialog("Изображение изменено извне",
                "Восстановить сохранённые слои? Можно открыть текущие пиксели одним слоем.",
                "Восстановить слои", "Открыть пиксели");
            if (!restore) record = null;
        }
        if (record == null)
            record = new Запись { область = area, ширина = area.width, высота = area.height, отпечаток = fingerprint,
                кадры = new List<КадрАнимации> { new КадрАнимации() },
                слои = new List<Слой> { new Слой { имя = "Слой 1", кадры = new List<Color32[]> { part } } } };
        else
            record = new Запись { область = area, ширина = area.width, высота = area.height, режим = record.режим,
                частота = record.частота, отпечаток = record.отпечаток,
                кадры = new List<КадрАнимации> { new КадрАнимации() },
                слои = record.слои.Select(l => new Слой { имя = l.имя, виден = l.виден, прозрачность = l.прозрачность,
                    кадры = new List<Color32[]> { (Color32[])l.кадры[0].Clone() } }).ToList() };
        return (record, source.hash);
    }

    static bool ОдинаковыйСлой(Слой a, Слой b) =>
        a.имя == b.имя && a.виден == b.виден && a.прозрачность == b.прозрачность;

    // Сохраняет порядок слоёв каждого источника, даже если у разных спрайтов разные наборы слоёв.
    List<int> ДобавитьСлоиИсточника(Запись record)
    {
        var indices = new List<int>();
        int previous = -1;
        foreach (var layer in record.слои)
        {
            int index = слои.FindIndex(previous + 1, l => ОдинаковыйСлой(l, layer));
            if (index < 0)
            {
                index = слои.Count;
                var added = new Слой { имя = layer.имя, виден = layer.виден, прозрачность = layer.прозрачность };
                for (int k = 0; k < кадрыПроекта.Count; k++) added.кадры.Add(new Color32[ш * в]);
                слои.Add(added);
            }
            indices.Add(index); previous = index;
        }
        return indices;
    }

    void ЗапомнитьИсточник((Texture2D texture, RectInt area) key, Запись record, string hash, List<int> indices)
    {
        слоиИсточников[key] = new HashSet<string>(indices.Select(i => слои[i].ключРедактора));
        исходныеЗаписи[key] = record; отпечаткиИсточников[key.texture] = hash;
    }

    void ЗапомнитьНовыйСлой(Слой layer, int index)
    {
        if (index < 0 || index >= кадрыПроекта.Count) return;
        var key = ИсточникКадра(кадрыПроекта[index]);
        if (key.texture != null && слоиИсточников.TryGetValue(key, out var included))
            included.Add(layer.ключРедактора);
    }

    void ЗагрузитьАнимацию(КадроваяАнимация animation)
    {
        if (animation.данныеРедактирования != null && animation.данныеРедактирования.Length > 0)
        { ЗагрузитьСтаруюАнимацию(animation); return; }
        if (animation.кадры.Count > 128 || animation.кадры.Any(f => f == null || !КадрАнимации.ВерныйId(f.идентификатор)) ||
            animation.кадры.Select(f => f.идентификатор).Distinct().Count() != animation.кадры.Count)
            throw new InvalidDataException("Некорректные кадры анимации.");
        var frames = animation.кадры.Select(f => f.Копия()).ToList();
        if (frames.Count == 0) frames.Add(new КадрАнимации());
        var keys = frames.Select(ИсточникКадра).ToList();
        var textures = keys.Where(k => k.texture != null).Select(k => k.texture).Distinct()
            .ToDictionary(t => t, ПрочитатьТекстуру);
        var sourceRecords = keys.Where(k => k.texture != null).Distinct()
            .ToDictionary(k => k, k => ПрочитатьОбласть(k.texture, k.area, textures[k.texture]));
        int width = Math.Max(1, keys.Max(k => k.area.width)), height = Math.Max(1, keys.Max(k => k.area.height));
        ПроверитьРазмер(width, height, 1, frames.Count);
        СброситьЦель(); СброситьИсточники();
        // Слои строятся до заполнения кадров, чтобы одинаковые ссылки разделяли буферы.
        слои = new List<Слой>(); кадрыПроекта = new List<КадрАнимации>();
        var indices = new Dictionary<(Texture2D, RectInt), List<int>>();
        foreach (var pair in sourceRecords)
        {
            var list = ДобавитьСлоиИсточника(pair.Value.record);
            indices[pair.Key] = list;
            ЗапомнитьИсточник(pair.Key, pair.Value.record, pair.Value.hash, list);
        }
        if (слои.Count == 0) слои.Add(new Слой { имя = "Слой 1" });
        ПроверитьРазмер(width, height, слои.Count, frames.Count);
        foreach (var l in слои) l.кадры.Clear();
        for (int k = 0; k < frames.Count; k++)
        {
            var key = keys[k];
            int duplicate = key.texture == null ? -1 : keys.FindIndex(0, k, v => v == key);
            if (duplicate >= 0)
            { foreach (var l in слои) l.кадры.Add(l.кадры[duplicate]); continue; }
            for (int l = 0; l < слои.Count; l++) слои[l].кадры.Add(new Color32[width * height]);
            if (key.texture == null) continue;
            var record = sourceRecords[key].record; var list = indices[key];
            for (int n = 0; n < list.Count; n++)
                Вставить(слои[list[n]].кадры[k], width, record.слои[n].кадры[0], key.area.width, key.area.height,
                    (width - key.area.width) / 2, (height - key.area.height) / 2);
        }
        foreach (var layer in слои) известныеСлоиИсточников.Add(layer.ключРедактора);
        кадрыПроекта = frames; слой = кадр = 0; играет = false; частотаПроекта = animation.кадровВСекунду;
        повторятьКадры = animation.повторять;
        Установить(width, height, слои[0].кадры[0]); панельОткрыта = true;
        целевойАссет = открытыйОбъект = animation; путь = AssetDatabase.GetAssetPath(animation);
        исходная = null; путьПроекта = null; ОчиститьИсторию(); изменено = false; ВписатьВОкно();
    }

    void ДобавитьИсточникКадром(КадрАнимации frame, bool remember = true)
    {
        if (!(целевойАссет is КадроваяАнимация) || frame == null)
        { ShowNotification(new GUIContent("Сначала создайте кадровую анимацию")); return; }
        var key = ИсточникКадра(frame);
        if (key.texture == null || кадрыПроекта.Count >= 128) return;
        var existing = кадрыПроекта.FindIndex(f => ОдинаковыйИсточник(f, frame));
        var read = existing < 0 && !исходныеЗаписи.ContainsKey(key) ? ПрочитатьДляПодбора(key) : default;
        int width = ш + Math.Max(0, (key.area.width - ш + 1) / 2) * 2;
        int height = в + Math.Max(0, (key.area.height - в + 1) / 2) * 2;
        if (!РазмерПроектаДопустим(width, height, слои.Count + (read.record?.слои.Count ?? 0), кадрыПроекта.Count + 1))
        { ShowNotification(new GUIContent("Слишком большой холст")); return; }
        if (remember) Запомнить();
        СинхронизироватьБуфер();
        if (width != ш || height != в)
        {
            int dx = (width - ш) / 2, dy = (height - в) / 2;
            foreach (var l in слои)
                for (int k = 0; k < l.кадры.Count; k++)
                {
                    var expanded = new Color32[width * height];
                    Вставить(expanded, width, l.кадры[k], ш, в, dx, dy); l.кадры[k] = expanded;
                }
            Установить(width, height, слои[слой].кадры[кадр]);
        }
        List<int> indices = null;
        if (existing < 0 && !слоиИсточников.ContainsKey(key))
        {
            indices = ДобавитьСлоиИсточника(read.record);
            ЗапомнитьИсточник(key, read.record, read.hash, indices);
            foreach (var l in слои) известныеСлоиИсточников.Add(l.ключРедактора);
        }
        else if (existing < 0)
        {
            // Источник был удалён из последовательности. Восстанавливаем его слои из снимка.
            indices = слои.Select((l, i) => (l, i)).Where(p => слоиИсточников[key].Contains(p.l.ключРедактора))
                .Select(p => p.i).ToList();
        }
        foreach (var l in слои)
            l.кадры.Add(existing >= 0 ? l.кадры[existing] : new Color32[ш * в]);
        int target = кадрыПроекта.Count;
        if (existing < 0)
        {
            var record = исходныеЗаписи[key];
            // При новом чтении индексы соответствуют исходному порядку слоёв.
            if (indices == null) indices = new List<int>();
            for (int n = 0; n < indices.Count && n < record.слои.Count; n++)
                Вставить(слои[indices[n]].кадры[target], ш, record.слои[n].кадры[0], key.area.width, key.area.height,
                    (ш - key.area.width) / 2, (в - key.area.height) / 2);
        }
        кадрыПроекта.Add(frame); кадр = target; пиксели = слои[слой].кадры[кадр];
        выделение = null; нужноОбновитьВыделение = нужноОбновитьХолст = true;
        изменено = true; панельОткрыта = true; Repaint();
    }

    void СоздатьНезависимуюКопиюКадра()
    {
        if (!(целевойАссет is КадроваяАнимация) || кадрыПроекта.Count == 0) return;
        string destination = EditorUtility.SaveFilePanelInProject("Копия спрайта", "Копия спрайта", "png",
            "Выберите новое имя PNG для независимой копии.");
        if (string.IsNullOrEmpty(destination)) return;
        СоздатьНезависимуюКопиюКадраВ(destination);
    }

    void СоздатьНезависимуюКопиюКадраВ(string destination)
    {
        if (!(целевойАссет is КадроваяАнимация) || кадрыПроекта.Count == 0) return;
        if (File.Exists(destination) || File.Exists(destination + ".meta"))
        { EditorUtility.DisplayDialog("Копия спрайта", "Выберите новое имя.", "Закрыть"); return; }
        СинхронизироватьБуфер();
        var source = ИсточникКадра(кадрыПроекта[кадр]);
        var record = source.texture != null ? ЗаписьКадра(source, кадр) : new Запись {
            ширина = ш, высота = в, режим = режимКартинки,
            кадры = new List<КадрАнимации> { кадрыПроекта[кадр].Копия() },
            слои = слои.Select(l => new Слой { имя = l.имя, виден = l.виден, прозрачность = l.прозрачность,
                кадры = new List<Color32[]> { (Color32[])l.кадры[кадр].Clone() } }).ToList() };
        int width = record.ширина, height = record.высота;
        record.область = new RectInt(0, 0, width, height);
        var pixels = СобратьСлои(record.слои, 0, width * height);
        record.отпечаток = Отпечаток(БайтыПикселей(pixels));
        byte[] png = ДанныеPNG.Записать(КодироватьPNG(width, height, pixels), Упаковать(new List<Запись> { record }));
        File.WriteAllBytes(destination, png);
        AssetDatabase.ImportAsset(destination, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(destination);
        importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
        importer.maxTextureSize = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.Max(width, height)), 32, 8192);
        var originalSprite = кадрыПроекта[кадр].спрайт;
        if (originalSprite != null)
        {
            importer.spritePivot = new Vector2(originalSprite.pivot.x / width, originalSprite.pivot.y / height);
            importer.spriteBorder = originalSprite.border; importer.spritePixelsPerUnit = originalSprite.pixelsPerUnit;
        }
        if (source.texture != null) importer.filterMode = source.texture.filterMode;
        if (режимКартинки != РежимРедактораИзображений.Цвет) importer.sRGBTexture = false;
        importer.SaveAndReimport();
        if (originalSprite != null)
        {
            var factory = new SpriteDataProviderFactories(); factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            var rects = provider.GetSpriteRects();
            if (rects.Length == 1)
            {
                rects[0].alignment = SpriteAlignment.Custom;
                rects[0].pivot = new Vector2(originalSprite.pivot.x / width, originalSprite.pivot.y / height);
                rects[0].border = originalSprite.border;
                provider.SetSpriteRects(rects); provider.Apply(); importer.SaveAndReimport();
            }
        }
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(destination);
        if (sprite == null) throw new IOException("Unity не создала спрайт.");
        Запомнить();
        foreach (var layer in слои) layer.кадры[кадр] = (Color32[])layer.кадры[кадр].Clone();
        пиксели = слои[слой].кадры[кадр];
        кадрыПроекта[кадр].спрайт = sprite; кадрыПроекта[кадр].картинка = null;
        var key = ИсточникКадра(кадрыПроекта[кадр]);
        слоиИсточников[key] = new HashSet<string>(слои.Select(l => l.ключРедактора));
        исходныеЗаписи[key] = record; отпечаткиИсточников[key.texture] = Отпечаток(png);
        изменено = true; Repaint();
    }

    static Запись ВырезатьЗапись(Запись source, RectInt area, Color32[] canvas, int width)
    {
        var old = source.область;
        if (area.x < old.x || area.y < old.y || area.xMax > old.xMax || area.yMax > old.yMax || source.полосой)
            throw new InvalidDataException("Нельзя вырезать область слоёв.");
        var local = new RectInt(area.x - old.x, area.y - old.y, area.width, area.height);
        return new Запись { область = area, ширина = area.width, высота = area.height, режим = source.режим,
            частота = source.частота, кадры = new List<КадрАнимации> { source.кадры[0].Копия() },
            слои = source.слои.Select(l => new Слой { имя = l.имя, виден = l.виден, прозрачность = l.прозрачность,
                кадры = new List<Color32[]> { ВырезатьОбласть(l.кадры[0], old.width, local) } }).ToList(),
            отпечаток = Отпечаток(БайтыПикселей(ВырезатьОбласть(canvas, width, area))) };
    }

    static IEnumerable<RectInt> ОстатокОбласти(RectInt original, RectInt removed)
    {
        int x0 = Math.Max(original.x, removed.x), x1 = Math.Min(original.xMax, removed.xMax);
        int y0 = Math.Max(original.y, removed.y), y1 = Math.Min(original.yMax, removed.yMax);
        if (x0 >= x1 || y0 >= y1) { yield return original; yield break; }
        if (original.x < x0) yield return new RectInt(original.x, original.y, x0 - original.x, original.height);
        if (x1 < original.xMax) yield return new RectInt(x1, original.y, original.xMax - x1, original.height);
        if (original.y < y0) yield return new RectInt(x0, original.y, x1 - x0, y0 - original.y);
        if (y1 < original.yMax) yield return new RectInt(x0, y1, x1 - x0, original.yMax - y1);
    }

    // Обновляет только выбранные области. Разрезы и идентификаторы спрайтов остаются у импортёра Unity.
    static string ЗаписатьОбласти(Texture2D texture, List<Запись> updates, string expectedHash)
    {
        string path = AssetDatabase.GetAssetPath(texture);
        if (!path.StartsWith("Assets/", StringComparison.Ordinal) || !AssetDatabase.IsOpenForEdit(texture))
            throw new IOException("Источник доступен только для чтения. Создайте независимую копию.");
        bool png = path.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
        if (!png && !(path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase) && AssetDatabase.IsNativeAsset(texture)))
            throw new IOException("Этот формат нельзя перезаписать. Создайте независимую копию PNG.");
        byte[] raw = png ? File.ReadAllBytes(path) : null;
        int width = texture.width, height = texture.height;
        Color32[] pixels = png ? ПрочитатьPNG(raw, out width, out height) : ПрочитатьНативную(texture);
        string hash = Отпечаток(raw ?? БайтыПикселей(pixels));
        if (expectedHash != null && expectedHash != hash)
            throw new IOException("Источник изменился извне. Откройте его заново или сохраните независимую копию.");
        var data = png ? null : ДанныеНативной(texture, path);
        var records = ЗаписиОбластей(Распаковать(png ? ДанныеPNG.Прочитать(raw) : data?.данные), pixels, width);
        foreach (var update in updates)
        {
            var area = update.область;
            if (area.x < 0 || area.y < 0 || area.xMax > width || area.yMax > height)
                throw new IOException("Размер области изменился. Создайте независимую копию.");
            var next = new List<Запись>();
            foreach (var old in records)
            {
                if (!old.область.Overlaps(area)) { next.Add(old); continue; }
                foreach (var remainder in ОстатокОбласти(old.область, area))
                    next.Add(ВырезатьЗапись(old, remainder, pixels, width));
            }
            records = next;
            var composite = СобратьСлои(update.слои, 0, area.width * area.height);
            Вставить(pixels, width, composite, area.width, area.height, area.x, area.y);
            update.отпечаток = Отпечаток(БайтыПикселей(composite));
            records.Add(update);
        }
        byte[] packed = Упаковать(records);
        if (png)
        {
            byte[] result = ДанныеPNG.Записать(КодироватьPNG(width, height, pixels), packed, raw);
            var check = ПрочитатьPNG(result, out int cw, out int ch);
            if (cw != width || ch != height || !check.SequenceEqual(pixels))
                throw new IOException("Не удалось проверить сохранённый PNG.");
            try
            {
                File.WriteAllBytes(path, result);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            }
            catch
            {
                File.WriteAllBytes(path, raw);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport); throw;
            }
            return Отпечаток(result);
        }
        var replacement = new Texture2D(width, height, TextureFormat.RGBA32, texture.mipmapCount > 1, !texture.isDataSRGB)
        { name = texture.name, filterMode = texture.filterMode, wrapModeU = texture.wrapModeU, wrapModeV = texture.wrapModeV,
            anisoLevel = texture.anisoLevel, mipMapBias = texture.mipMapBias, hideFlags = texture.hideFlags };
        try
        {
            replacement.SetPixels32(pixels); replacement.Apply(true, false);
            Undo.RegisterCompleteObjectUndo(texture, "Изменить текстуру");
            EditorUtility.CopySerialized(replacement, texture);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<ДанныеИзображенияRunity>();
                data.name = "Слои Runity"; data.hideFlags = HideFlags.HideInHierarchy;
                data.текстура = texture; data.данные = packed;
                AssetDatabase.AddObjectToAsset(data, texture);
            }
            else { Undo.RegisterCompleteObjectUndo(data, "Изменить слои"); data.данные = packed; }
            EditorUtility.SetDirty(texture); EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(texture); AssetDatabase.SaveAssetIfDirty(data);
            return Отпечаток(БайтыПикселей(ПрочитатьНативную(texture)));
        }
        finally { DestroyImmediate(replacement); }
    }

    string ЗаписатьИзменённыйРазмер(Texture2D texture, Запись record, string expectedHash)
    {
        string path = AssetDatabase.GetAssetPath(texture);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (!МожноПерезаписать(path) || importer == null || importer.spriteImportMode == SpriteImportMode.Multiple ||
            областьАссета.x != 0 || областьАссета.y != 0)
            throw new IOException("Размер среза нельзя менять на месте. Сохраните как новый PNG.");
        byte[] raw = File.ReadAllBytes(path);
        if (Отпечаток(raw) != expectedHash) throw new IOException("PNG изменился извне. Откройте его заново.");
        ПрочитатьPNG(raw, out int oldWidth, out int oldHeight);
        if (областьАссета.width != oldWidth || областьАссета.height != oldHeight)
            throw new IOException("Можно менять размер только целого изображения.");
        record.область = new RectInt(0, 0, ш, в);
        var pixels = СобратьСлои(record.слои, 0, ш * в);
        record.отпечаток = Отпечаток(БайтыПикселей(pixels));
        byte[] png = ДанныеPNG.Записать(КодироватьPNG(ш, в, pixels), Упаковать(new List<Запись> { record }), raw);
        var check = ПрочитатьPNG(png, out int cw, out int ch);
        if (cw != ш || ch != в || !check.SequenceEqual(pixels)) throw new IOException("Не удалось проверить PNG.");
        ТранзакцияАссетов(new[] { path }, () =>
        {
            File.WriteAllBytes(path, png);
            if (importer.maxTextureSize < Mathf.Max(ш, в))
            {
                importer.maxTextureSize = Mathf.NextPowerOfTwo(Mathf.Max(ш, в));
                importer.SaveAndReimport();
            }
            else AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
        });
        областьАссета = record.область;
        return Отпечаток(png);
    }

    Запись ЗаписьКадра((Texture2D texture, RectInt area) key, int index)
    {
        if (key.area.width > ш || key.area.height > в) throw new IOException("Холст меньше исходного спрайта.");
        var local = new RectInt((ш - key.area.width) / 2, (в - key.area.height) / 2, key.area.width, key.area.height);
        слоиИсточников.TryGetValue(key, out var included);
        var result = new Запись { область = key.area, ширина = key.area.width, высота = key.area.height,
            режим = режимКартинки, частота = частотаПроекта,
            кадры = new List<КадрАнимации> { кадрыПроекта[index].Копия() } };
        foreach (var layer in слои)
        {
            var pixels = layer.кадры[index];
            if (included != null && !included.Contains(layer.ключРедактора) &&
                !pixels.Any(c => c.r != 0 || c.g != 0 || c.b != 0 || c.a != 0)) continue;
            for (int y = 0; y < в; y++) for (int x = 0; x < ш; x++)
            {
                if (x >= local.x && x < local.xMax && y >= local.y && y < local.yMax) continue;
                var c = pixels[y * ш + x];
                if (c.r != 0 || c.g != 0 || c.b != 0 || c.a != 0)
                    throw new IOException("Изменения выходят за границы спрайта. Создайте независимую копию.");
            }
            result.слои.Add(new Слой { ключРедактора = layer.ключРедактора, имя = layer.имя, виден = layer.виден, прозрачность = layer.прозрачность,
                кадры = new List<Color32[]> { ВырезатьОбласть(pixels, ш, local) } });
        }
        if (result.слои.Count == 0) result.слои.Add(new Слой { имя = "Слой 1",
            кадры = new List<Color32[]> { new Color32[key.area.width * key.area.height] } });
        return result;
    }

    static bool ТеЖеСлои(Запись a, Запись b) =>
        a.слои.Count == b.слои.Count && a.слои.Select((l, i) => ОдинаковыйСлой(l, b.слои[i]) &&
            l.кадры[0].SequenceEqual(b.слои[i].кадры[0])).All(same => same);

    void ЗаписатьСвязанныеКадры(КадроваяАнимация animation)
    {
        СинхронизироватьБуфер();
        var groups = new Dictionary<Texture2D, List<( (Texture2D texture, RectInt area) key, Запись record )>>();
        var visited = new HashSet<(Texture2D, RectInt)>();
        for (int i = 0; i < кадрыПроекта.Count; i++)
        {
            var key = ИсточникКадра(кадрыПроекта[i]);
            if (key.texture == null)
            {
                if (слои.Any(l => l.кадры[i].Any(c => c.r != 0 || c.g != 0 || c.b != 0 || c.a != 0)))
                    throw new IOException("У кадра нет изображения. Создайте независимую копию кадра.");
                continue;
            }
            if (!visited.Add(key)) continue;
            var record = ЗаписьКадра(key, i);
            if (исходныеЗаписи.TryGetValue(key, out var previous) && ТеЖеСлои(record, previous)) continue;
            if (!groups.TryGetValue(key.texture, out var list)) groups[key.texture] = list = new();
            list.Add((key, record));
        }
        // Проверяем доступность всех источников до первой записи.
        foreach (var texture in groups.Keys)
        {
            string path = AssetDatabase.GetAssetPath(texture);
            if (!path.StartsWith("Assets/", StringComparison.Ordinal) || !AssetDatabase.IsOpenForEdit(texture) ||
                !(path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                  path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase) && AssetDatabase.IsNativeAsset(texture)))
                throw new IOException("Источник доступен только для чтения. Создайте независимую копию.");
            string hash = path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ?
                Отпечаток(File.ReadAllBytes(path)) : Отпечаток(БайтыПикселей(ПрочитатьНативную(texture)));
            if (отпечаткиИсточников.TryGetValue(texture, out string expected) && expected != hash)
                throw new IOException("Источник изменился извне. Откройте его заново.");
        }
        var hashes = new Dictionary<Texture2D, string>();
        var paths = groups.Keys.Select(t => AssetDatabase.GetAssetPath(t)).Append(AssetDatabase.GetAssetPath(animation));
        ТранзакцияАссетов(paths, () =>
        {
            foreach (var pair in groups)
            {
                отпечаткиИсточников.TryGetValue(pair.Key, out string expected);
                hashes[pair.Key] = ЗаписатьОбласти(pair.Key, pair.Value.Select(p => p.record).ToList(), expected);
            }
            Undo.RecordObject(animation, "Изменить кадровую анимацию");
            animation.кадровВСекунду = частотаПроекта; animation.повторять = повторятьКадры;
            animation.кадры.Clear(); animation.кадры.AddRange(кадрыПроекта.Select(f => f.Копия()));
            EditorUtility.SetDirty(animation); AssetDatabase.SaveAssetIfDirty(animation);
        });
        foreach (var pair in groups)
        {
            отпечаткиИсточников[pair.Key] = hashes[pair.Key];
            foreach (var item in pair.Value)
            {
                исходныеЗаписи[item.key] = item.record;
                слоиИсточников[item.key] = new HashSet<string>(item.record.слои.Select(l => l.ключРедактора));
            }
        }
        СброситьПоискАнимаций();
    }
    Запись ПолнаяЗаписьКадра(int index)
    {
        return new Запись { область = new RectInt(0, 0, ш, в), ширина = ш, высота = в, режим = режимКартинки,
            кадры = new List<КадрАнимации> { кадрыПроекта[index].Копия() },
            слои = слои.Select(l => new Слой { имя = l.имя, виден = l.виден, прозрачность = l.прозрачность,
                кадры = new List<Color32[]> { (Color32[])l.кадры[index].Clone() } }).ToList() };
    }

    // При сбое возвращаем файлы и импортёры в состояние до начала записи.
    static void ТранзакцияАссетов(IEnumerable<string> paths, Action action)
    {
        var affected = paths.Distinct().ToList();
        foreach (string path in affected)
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
                if (obj != null && EditorUtility.IsDirty(obj)) AssetDatabase.SaveAssetIfDirty(obj);
        var snapshots = affected.ToDictionary(p => p, p =>
            (asset: File.ReadAllBytes(p), meta: File.Exists(p + ".meta") ? File.ReadAllBytes(p + ".meta") : null));
        try { action(); }
        catch (Exception original)
        {
            var errors = new List<string>();
            foreach (var pair in snapshots)
            {
                try
                {
                    foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(pair.Key))
                        if (obj != null) EditorUtility.ClearDirty(obj);
                    File.WriteAllBytes(pair.Key, pair.Value.asset);
                    if (pair.Value.meta != null) File.WriteAllBytes(pair.Key + ".meta", pair.Value.meta);
                }
                catch (Exception e) { errors.Add(pair.Key + ": " + e.Message); }
            }
            foreach (string path in snapshots.Keys)
            {
                try { AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate); }
                catch (Exception e) { errors.Add(path + ": " + e.Message); }
            }
            if (errors.Count > 0) throw new IOException("Не удалось полностью восстановить ассеты: " +
                string.Join("; ", errors), original);
            throw;
        }
    }

    void ПеренестиСтаруюАнимацию(КадроваяАнимация animation) => ПеренестиСтаруюАнимациюВ(animation, null);

    // Сохраняет существующие спрайты и их локальные ID. При конфликте слой можно вынести в независимую копию.
    void ПеренестиСтаруюАнимациюВ(КадроваяАнимация animation, string destination)
    {
        var old = Распаковать(animation.данныеРедактирования).Single();
        СинхронизироватьБуфер();
        var groups = new Dictionary<Texture2D, List<Запись>>();
        var seen = new Dictionary<(Texture2D, RectInt), Запись>();
        var currentIds = new HashSet<string>();
        for (int i = 0; i < кадрыПроекта.Count; i++)
        {
            var frame = кадрыПроекта[i]; currentIds.Add(frame.идентификатор);
            var key = ИсточникКадра(frame);
            if (key.texture == null)
                throw new IOException("У старого кадра нет источника. Создайте независимую копию перед переносом.");
            var record = ЗаписьКадра(key, i);
            if (seen.TryGetValue(key, out var previous))
            {
                if (!ТеЖеСлои(record, previous))
                    throw new IOException("Один спрайт содержит разные старые слои в нескольких кадрах. Создайте независимую копию конфликтующего кадра.");
                continue;
            }
            seen[key] = record;
            if (!groups.TryGetValue(key.texture, out var list)) groups[key.texture] = list = new();
            list.Add(record);
        }
        // Кадры, удалённые вне редактора, нельзя терять при очистке старых данных.
        foreach (var frame in old.кадры)
            if (!currentIds.Contains(frame.идентификатор))
                throw new IOException("В старых данных есть удалённые кадры. Перенос остановлен для сохранения их слоёв.");
        foreach (var texture in groups.Keys)
        {
            string path = AssetDatabase.GetAssetPath(texture);
            if (!path.StartsWith("Assets/", StringComparison.Ordinal) || !AssetDatabase.IsOpenForEdit(texture) ||
                !(path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                  path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase) && AssetDatabase.IsNativeAsset(texture)))
                throw new IOException("Старый источник доступен только для чтения. Создайте независимую копию.");
        }
        var paths = groups.Keys.Select(AssetDatabase.GetAssetPath).Append(AssetDatabase.GetAssetPath(animation));
        ТранзакцияАссетов(paths, () =>
        {
            foreach (var pair in groups)
            {
                отпечаткиИсточников.TryGetValue(pair.Key, out string expected);
                ЗаписатьОбласти(pair.Key, pair.Value, expected);
                var read = ПрочитатьТекстуру(pair.Key);
                foreach (var record in pair.Value)
                {
                    var restored = СобратьЗаписьОбласти(read.records, record.область, read.pixels, read.width, read.validity);
                    if (restored == null || !ТеЖеСлои(restored, record))
                        throw new IOException("Не удалось проверить перенесённые слои.");
                }
            }
            Undo.RecordObject(animation, "Перенести кадровую анимацию");
            animation.кадровВСекунду = частотаПроекта; animation.повторять = повторятьКадры;
            animation.кадры.Clear(); animation.кадры.AddRange(кадрыПроекта.Select(f => f.Копия()));
            animation.данныеРедактирования = null;
            EditorUtility.SetDirty(animation); AssetDatabase.SaveAssetIfDirty(animation);
        });
        СброситьПоискАнимаций();
    }

}
#endif
