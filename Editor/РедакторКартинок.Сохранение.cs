#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public partial class РедакторКартинок
{
    bool СохранитьАссет(bool как)
    {
        if (пиксели == null || слои.Count == 0) return false;
        if (играет) ОстановитьПросмотр();
        try
        {
            if (!как && целевойАссет is КадроваяАнимация && !изменено) return true;
            if (!ПодготовитьРежимКСохранению()) return false;
            ПроверитьРазмер(ш, в, слои.Count, кадрыПроекта.Count);
            if (!как && целевойАссет is КадроваяАнимация animation)
            {
                ЗаписатьАнимацию(animation);
                изменено = false;
                return true;
            }
            if (!как && нативнаяТекстура && целевойАссет is Texture2D nativeTexture)
            {
                ЗаписатьНативную(nativeTexture);
                изменено = false;
                return true;
            }
            if (!как && целевойАссет is Texture2D && МожноПерезаписать(путь))
            {
                if (!File.Exists(путь) || Отпечаток(File.ReadAllBytes(путь)) != отпечатокФайла)
                    throw new IOException("Файл изменился извне. Используйте «Сохранить как», чтобы сохранить обе версии.");
                ЗаписатьИзображение(путь, false);
                изменено = false;
                return true;
            }
            string имя = string.IsNullOrEmpty(путь) ? "Новая картинка" : Path.GetFileNameWithoutExtension(путь);
            string куда = EditorUtility.SaveFilePanelInProject("Сохранить изображение", имя, "png", "Выберите новое имя PNG.");
            if (string.IsNullOrEmpty(куда)) return false;
            if (File.Exists(куда) || File.Exists(куда + ".meta"))
                throw new IOException("Выберите новое имя. Существующий ассет сохранён.");
            ЗаписатьИзображение(куда, true);
            целевойАссет = AssetDatabase.LoadAssetAtPath<Texture2D>(куда);
            открытыйОбъект = целевойАссет; исходная = целевойАссет as Texture2D; путь = куда;
            выбранСпрайт = нативнаяТекстура = false;
            отпечатокФайла = Отпечаток(File.ReadAllBytes(куда)); путьПроекта = null;
            изменено = false;
            return true;
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            if (!Application.isBatchMode) EditorUtility.DisplayDialog("Редактор картинок", e.Message, "Закрыть");
            return false;
        }
    }

    void ЗаписатьИзображение(string destination, bool новое)
    {
        ПроверитьРазмер(ш, в, слои.Count, кадрыПроекта.Count);
        ПроверитьЗаписи(new List<Запись> { ТекущаяЗапись(new RectInt(0, 0, ш, в), false) });
        byte[] old = новое ? null : File.ReadAllBytes(destination);
        int width, height;
        Color32[] canvas;
        List<Запись> records;
        RectInt area;
        bool strip;
        List<string> oldIds = null;
        НарезкаАтласа.ПланПолосы plan = null;
        byte[] oldMeta = null;
        if (новое)
        {
            strip = кадрыПроекта.Count > 1;
            width = checked(ш * (strip ? кадрыПроекта.Count : 1)); height = в;
            canvas = new Color32[checked(width * height)];
            area = new RectInt(0, 0, width, height);
            records = new List<Запись>();
        }
        else
        {
            records = Распаковать(ДанныеPNG.Прочитать(old));
            canvas = ПрочитатьPNG(old, out width, out height);
            area = областьАссета; strip = полосаАссета;
            if (strip)
            {
                var previous = records.FirstOrDefault(z => z.область == area);
                if (previous == null) throw new IOException("Не найдены данные полосы.");
                oldIds = previous.кадры.Select(f => f.идентификатор).ToList();
                var newIds = кадрыПроекта.Select(f => f.идентификатор).ToList();
                if (!oldIds.SequenceEqual(newIds))
                {
                    if (records.Count != 1 || area.x != 0 || area.y != 0 || area.height != height ||
                        area.width != oldIds.Count * ш || width % ш != 0)
                        throw new IOException("Изменение состава доступно для отдельной полосы кадров.");
                    plan = НарезкаАтласа.ПодготовитьПолосу(destination, ш, в, oldIds, newIds);
                    if (plan.прежниеПлитки.Count(i => i >= 0) != width / ш)
                        throw new IOException("Размер полосы не совпадает с нарезкой.");
                    var expanded = new Color32[checked(plan.спрайты.Length * ш * height)];
                    int expandedWidth = plan.спрайты.Length * ш;
                    for (int i = 0; i < plan.прежниеПлитки.Length; i++)
                        if (plan.прежниеПлитки[i] >= 0)
                            Вставить(expanded, expandedWidth, ВырезатьОбласть(canvas, width,
                                new RectInt(plan.прежниеПлитки[i] * ш, 0, ш, height)), ш, height, i * ш, 0);
                    canvas = expanded; width = expandedWidth;
                    area = new RectInt(0, 0, checked(ш * newIds.Count), height);
                    oldMeta = File.ReadAllBytes(destination + ".meta");
                }
            }
            var importer = AssetImporter.GetAtPath(destination) as TextureImporter;
            bool sliced = importer != null && importer.spriteImportMode == SpriteImportMode.Multiple;
            if (area.width != ш * (strip ? кадрыПроекта.Count : 1) || area.height != в)
            {
                if (выбранСпрайт || sliced || strip || records.Any(z => z.область != area) ||
                    area.x != 0 || area.y != 0 || area.width != width || area.height != height)
                    throw new IOException("Размер области или число кадров изменились. Сохраните как новый PNG или кадровую анимацию, чтобы сохранить ссылки на спрайты.");
                width = ш; height = в; canvas = new Color32[checked(width * height)];
                area = new RectInt(0, 0, width, height);
            }
            if (area.x < 0 || area.y < 0 || area.xMax > width || area.yMax > height)
                throw new InvalidDataException("Область спрайта вне PNG.");
        }
        var overlaps = records.Where(z => z.область != областьАссета && z.область.Overlaps(area)).ToList();
        if (overlaps.Count > 0)
        {
            if (Application.isBatchMode || !EditorUtility.DisplayDialog("Перекрывающиеся области",
                "Сохранение всей картинки заменит слои перекрывающихся областей. Сохранить как новый PNG, чтобы оставить их, или удалить их данные слоёв?",
                "Удалить данные областей", "Отмена")) throw new IOException("Выберите отдельный спрайт или сохраните как новый PNG.");
            foreach (var z in overlaps) records.Remove(z);
        }
        records.RemoveAll(z => z.область == областьАссета || z.область == area);
        int visibleFrames = strip ? кадрыПроекта.Count : 1;
        for (int k = 0; k < visibleFrames; k++)
            Вставить(canvas, width, СобратьКадр(k, false), ш, в, area.x + k * ш, area.y);
        var record = ТекущаяЗапись(area, strip);
        record.отпечаток = Отпечаток(БайтыПикселей(ВырезатьОбласть(canvas, width, area)));
        records.Add(record);
        byte[] png = ДанныеPNG.Записать(КодироватьPNG(width, height, canvas), Упаковать(records), old);
        // Проверяем тот же декодер, которым открывается сохранённый файл.
        Распаковать(ДанныеPNG.Прочитать(png));
        var check = ПрочитатьPNG(png, out int checkWidth, out int checkHeight);
        if (checkWidth != width || checkHeight != height || !check.SequenceEqual(canvas))
            throw new IOException("Не удалось проверить закодированный PNG.");
        try
        {
            File.WriteAllBytes(destination, png);
            AssetDatabase.ImportAsset(destination, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            if (plan != null) НарезкаАтласа.ПрименитьПолосу(destination, plan, width, height);
            if (новое && strip)
            {
                var frames = Enumerable.Range(0, кадрыПроекта.Count)
                    .Select(k => ($"Кадр_{k + 1:D3}", new Rect(k * ш, 0, ш, в))).ToList();
                НарезкаАтласа.Импортировать(destination, frames, width, height);
                if (режимКартинки != РежимРедактораИзображений.Цвет)
                {
                    var importer = (TextureImporter)AssetImporter.GetAtPath(destination);
                    importer.sRGBTexture = false;
                    importer.SaveAndReimport();
                }
            }
            else if (новое && режимКартинки == РежимРедактораИзображений.Нормали)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(destination);
                importer.textureType = TextureImporterType.NormalMap;
                importer.sRGBTexture = false;
                importer.SaveAndReimport();
            }
            else if (новое)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(destination);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.maxTextureSize = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.Max(width, height)), 32, 8192);
                if (режимКартинки != РежимРедактораИзображений.Цвет) importer.sRGBTexture = false;
                importer.SaveAndReimport();
            }
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(destination) == null)
                throw new IOException("Unity не импортировала PNG.");
        }
        catch
        {
            if (old != null)
            {
                File.WriteAllBytes(destination, old);
                if (oldMeta != null) File.WriteAllBytes(destination + ".meta", oldMeta);
                AssetDatabase.ImportAsset(destination, ImportAssetOptions.ForceSynchronousImport);
            }
            else if (AssetDatabase.LoadMainAssetAtPath(destination) != null) AssetDatabase.DeleteAsset(destination);
            throw;
        }
        областьАссета = area; полосаАссета = strip; выбранСпрайт = false;
        отпечатокФайла = Отпечаток(png);
    }

    void ЗаписатьАнимацию(КадроваяАнимация animation)
    {
        string destination = AssetDatabase.GetAssetPath(animation);
        if (!destination.StartsWith("Assets/", StringComparison.Ordinal) || !destination.EndsWith(".asset", StringComparison.OrdinalIgnoreCase)
            || !AssetDatabase.IsOpenForEdit(animation))
            throw new IOException("Анимация доступна только для чтения. Сохраните копию в Assets.");

        // Проверка и упаковка выполняются до изменения любых Unity-объектов.
        byte[] packed = Упаковать(new List<Запись> { ТекущаяЗапись(new RectInt(0, 0, ш, в), false) });
        var pixels = Enumerable.Range(0, кадрыПроекта.Count).Select(i => СобратьКадр(i, false)).ToArray();
        var originals = кадрыПроекта.Select(ПрочитатьКадр).ToArray();
        var output = new Color32[кадрыПроекта.Count][];
        var unchanged = new bool[кадрыПроекта.Count];
        for (int i = 0; i < кадрыПроекта.Count; i++)
        {
            var frame = кадрыПроекта[i]; var original = originals[i];
            bool hasSource = frame.спрайт != null || frame.картинка != null;
            if (!hasSource)
            {
                output[i] = pixels[i];
                unchanged[i] = pixels[i].All(c => c.r == 0 && c.g == 0 && c.b == 0 && c.a == 0);
                continue;
            }
            int x = (ш - original.w) / 2, y = (в - original.h) / 2;
            if (original.w > ш || original.h > в)
                throw new IOException("Холст меньше исходного кадра. Сохраните изображение как новый PNG.");
            var padded = new Color32[ш * в];
            Вставить(padded, ш, original.pixels, original.w, original.h, x, y);
            unchanged[i] = pixels[i].SequenceEqual(padded);
            for (int py = 0; py < в; py++)
                for (int px = 0; px < ш; px++)
                    if ((px < x || px >= x + original.w || py < y || py >= y + original.h) &&
                        !pixels[i][py * ш + px].Equals((Color32)new Color32(0, 0, 0, 0)))
                        throw new IOException("Изменения выходят за исходные границы спрайта. Сохраните изображение как новый PNG.");
            output[i] = ВырезатьОбласть(pixels[i], ш, new RectInt(x, y, original.w, original.h));
        }
        var result = new List<КадрАнимации>();
        for (int i = 0; i < кадрыПроекта.Count; i++)
        {
            var frame = кадрыПроекта[i]; var original = originals[i];
            Sprite sprite = frame.спрайт;
            Texture2D texture = frame.картинка;
            if (!unchanged[i])
            {
                int width = sprite != null || texture != null ? original.w : ш;
                int height = sprite != null || texture != null ? original.h : в;
                // Внешние и общие спрайты остаются доступными другим ссылкам.
                // Изменяем на месте только собственную текстуру этого кадра.
                Texture2D old = sprite == null ? null : sprite.texture;
                bool owned = sprite != null && old != null && AssetDatabase.GetAssetPath(sprite) == destination &&
                    AssetDatabase.GetAssetPath(old) == destination && sprite.name == "Runity_" + frame.идентификатор &&
                    old.isReadable && sprite.rect == new Rect(0, 0, width, height) && old.width == width && old.height == height &&
                    кадрыПроекта.Count(f => f.спрайт == sprite) == 1 &&
                    !кадрыПроекта.Any(f => f != frame && f.спрайт != null && f.спрайт.texture == old);
                if (owned)
                {
                    Undo.RegisterCompleteObjectUndo(old, "Изменить кадр");
                    old.SetPixels32(output[i]); old.Apply(); EditorUtility.SetDirty(old);
                }
                else
                {
                    float ppu = sprite != null ? sprite.pixelsPerUnit : animation.пикселейНаЕдиницу;
                    Vector2 pivot = sprite != null ? new Vector2(sprite.pivot.x / width, sprite.pivot.y / height) : new Vector2(.5f, .5f);
                    Vector4 border = sprite != null ? sprite.border : Vector4.zero;
                    string name = "Runity_" + frame.идентификатор;
                    texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = name,
                        filterMode = old != null ? old.filterMode : FilterMode.Point };
                    texture.SetPixels32(output[i]); texture.Apply();
                    AssetDatabase.AddObjectToAsset(texture, animation);
                    sprite = Sprite.Create(texture, new Rect(0, 0, width, height), pivot, ppu, 0, SpriteMeshType.FullRect, border);
                    sprite.name = name; AssetDatabase.AddObjectToAsset(sprite, animation);
                    texture = null;
                }
            }
            result.Add(new КадрАнимации(frame.идентификатор, frame.длительность, sprite, texture));
        }
        Undo.RecordObject(animation, "Изменить кадровую анимацию");
        animation.кадровВСекунду = частотаПроекта;
        animation.кадры.Clear(); animation.кадры.AddRange(result);
        animation.данныеРедактирования = packed;
        for (int i = 0; i < result.Count; i++)
        { кадрыПроекта[i].спрайт = result[i].спрайт; кадрыПроекта[i].картинка = result[i].картинка; }
        EditorUtility.SetDirty(animation);
        AssetDatabase.SaveAssetIfDirty(animation);
        foreach (var f in result) if (f.спрайт != null && AssetDatabase.GetAssetPath(f.спрайт) == destination)
            AssetDatabase.SaveAssetIfDirty(f.спрайт.texture);
        AssetDatabase.ImportAsset(destination, ImportAssetOptions.ForceSynchronousImport);
    }

    void СоздатьАнимациюИзКартинки()
    {
        string destination = EditorUtility.SaveFilePanelInProject("Сохранить кадровую анимацию", "Новая анимация", "asset", "Выберите новое имя ассета.");
        if (string.IsNullOrEmpty(destination)) return;
        if (File.Exists(destination) || File.Exists(destination + ".meta"))
        { EditorUtility.DisplayDialog("Анимация", "Выберите новое имя.", "Закрыть"); return; }
        if (!ПодготовитьРежимКСохранению()) return;
        var animation = ScriptableObject.CreateInstance<КадроваяАнимация>();
        try
        {
            AssetDatabase.CreateAsset(animation, destination);
            ЗаписатьАнимацию(animation);
            Selection.activeObject = animation;
        }
        catch (Exception e) { Debug.LogException(e); EditorUtility.DisplayDialog("Анимация", e.Message, "Закрыть"); }
    }

    void НастроитьИмпортДанных()
    {
        var importer = AssetImporter.GetAtPath(путь ?? "") as TextureImporter;
        if (importer == null || !МожноПерезаписать(путь)) return;
        if (режимКартинки == РежимРедактораИзображений.Нормали && importer.textureType == TextureImporterType.Sprite)
        {
            EditorUtility.DisplayDialog("Импорт нормалей", "У текстуры есть спрайты. Сохраните нормали как новый PNG, чтобы оставить ссылки на них.", "Понятно");
            return;
        }
        if (!EditorUtility.DisplayDialog("Импорт данных",
            "Отключить sRGB для этой текстуры? В режиме нормалей Unity также изменит тип импорта.", "Настроить", "Отмена")) return;
        Undo.RecordObject(importer, "Настроить импорт данных");
        if (режимКартинки == РежимРедактораИзображений.Нормали) importer.textureType = TextureImporterType.NormalMap;
        importer.sRGBTexture = false;
        importer.SaveAndReimport();
    }
}
#endif
