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
            ПроверитьРазмер(ш, в, слои.Count, длительности.Count);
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
        byte[] old = новое ? null : File.ReadAllBytes(destination);
        int width, height;
        Color32[] canvas;
        List<Запись> records;
        RectInt area;
        bool strip;
        List<string> oldIds = null;
        if (новое)
        {
            strip = длительности.Count > 1;
            width = checked(ш * (strip ? длительности.Count : 1)); height = в;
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
                if (previous == null || previous.id.Count != idКадров.Count ||
                    !new HashSet<string>(previous.id).SetEquals(idКадров))
                    throw new IOException("Состав кадров атласа изменился. Сохраните как новый PNG или кадровую анимацию.");
                oldIds = previous.id;
            }
            var importer = AssetImporter.GetAtPath(destination) as TextureImporter;
            bool sliced = importer != null && importer.spriteImportMode == SpriteImportMode.Multiple;
            if (area.width != ш * (strip ? длительности.Count : 1) || area.height != в)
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
        int visibleFrames = strip ? длительности.Count : 1;
        for (int k = 0; k < visibleFrames; k++)
            Вставить(canvas, width, СобратьКадр(k, false), ш, в, area.x + k * ш, area.y);
        var record = ТекущаяЗапись(area, strip);
        record.отпечаток = Отпечаток(БайтыПикселей(ВырезатьОбласть(canvas, width, area)));
        records.Add(record);
        byte[] png = ДанныеPNG.Записать(КодироватьPNG(width, height, canvas), Упаковать(records), old);
        try
        {
            File.WriteAllBytes(destination, png);
            AssetDatabase.ImportAsset(destination, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            if (!новое && strip && oldIds != null && !oldIds.SequenceEqual(idКадров))
                НарезкаАтласа.ПереставитьКадры(destination, area, ш, oldIds, idКадров);
            if (новое && strip)
            {
                var frames = Enumerable.Range(0, длительности.Count)
                    .Select(k => ($"Кадр_{k + 1:D3}", new Rect(k * ш, 0, ш, в))).ToList();
                НарезкаАтласа.Импортировать(destination, frames, width, height);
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
                AssetDatabase.ImportAsset(destination, ImportAssetOptions.ForceSynchronousImport);
            }
            throw;
        }
        областьАссета = area; полосаАссета = strip; выбранСпрайт = false;
        отпечатокФайла = Отпечаток(png);
    }

    void ЗаписатьАнимацию(КадроваяАнимация animation)
    {
        string destination = AssetDatabase.GetAssetPath(animation);
        if (!destination.StartsWith("Assets/", StringComparison.Ordinal) || !destination.EndsWith(".asset", StringComparison.OrdinalIgnoreCase))
            throw new IOException("Анимация доступна только для чтения. Сохраните копию в Assets.");
        var existing = AssetDatabase.LoadAllAssetsAtPath(destination);
        var textures = existing.OfType<Texture2D>().ToDictionary(t => t.name, t => t);
        var sprites = existing.OfType<Sprite>().ToDictionary(s => s.name, s => s);
        // Размер существующего спрайта неизменяем. Сохраняем его локальный ID и ссылки.
        foreach (string id in idКадров)
            if (textures.TryGetValue("Runity_" + id, out var t) && (t.width != ш || t.height != в))
                throw new IOException("Размер сохранённых кадров изменился. Сохраните как новое изображение, чтобы сохранить ссылки на спрайты.");
        var frames = new List<Sprite>();
        for (int i = 0; i < длительности.Count; i++)
        {
            string name = "Runity_" + idКадров[i];
            Color32[] pixels = СобратьКадр(i, false);
            if (!textures.TryGetValue(name, out Texture2D texture))
            {
                texture = new Texture2D(ш, в, TextureFormat.RGBA32, false) { name = name, filterMode = FilterMode.Point };
                texture.SetPixels32(pixels); texture.Apply();
                AssetDatabase.AddObjectToAsset(texture, animation);
            }
            else { Undo.RegisterCompleteObjectUndo(texture, "Изменить кадр"); texture.SetPixels32(pixels); texture.Apply(); EditorUtility.SetDirty(texture); }
            if (!sprites.TryGetValue(name, out Sprite sprite))
            {
                sprite = Sprite.Create(texture, new Rect(0, 0, ш, в), new Vector2(.5f, .5f), animation.пикселейНаЕдиницу);
                sprite.name = name;
                AssetDatabase.AddObjectToAsset(sprite, animation);
            }
            frames.Add(sprite);
        }
        Undo.RecordObject(animation, "Изменить кадровую анимацию");
        animation.спрайты.Clear(); animation.спрайты.AddRange(frames);
        animation.картинки.Clear(); animation.длительности.Clear(); animation.длительности.AddRange(длительности);
        animation.данныеРедактирования = Упаковать(new List<Запись> { ТекущаяЗапись(new RectInt(0, 0, ш, в), false) });
        EditorUtility.SetDirty(animation);
        AssetDatabase.SaveAssetIfDirty(animation);
        AssetDatabase.ImportAsset(destination, ImportAssetOptions.ForceSynchronousImport);
    }

    void СоздатьАнимациюИзКартинки()
    {
        string destination = EditorUtility.SaveFilePanelInProject("Сохранить кадровую анимацию", "Новая анимация", "asset", "Выберите новое имя ассета.");
        if (string.IsNullOrEmpty(destination)) return;
        if (File.Exists(destination) || File.Exists(destination + ".meta"))
        { EditorUtility.DisplayDialog("Анимация", "Выберите новое имя.", "Закрыть"); return; }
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
