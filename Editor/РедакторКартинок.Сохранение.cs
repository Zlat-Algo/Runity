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
            if (!как && целевойАссет is КадроваяАнимация existing && !изменено &&
                (existing.данныеРедактирования == null || existing.данныеРедактирования.Length == 0)) return true;
            if (!ПодготовитьРежимКСохранению()) return false;
            ПроверитьРазмер(ш, в, слои.Count, кадрыПроекта.Count);
            if (как && целевойАссет is КадроваяАнимация original)
            {
                if (original.данныеРедактирования != null && original.данныеРедактирования.Length > 0)
                    throw new IOException("Сначала сохраните исходную анимацию для переноса старых слоёв.");
                string destination = EditorUtility.SaveFilePanelInProject("Сохранить копию анимации", original.name + " копия",
                    "asset", "Копия использует те же спрайты.");
                if (string.IsNullOrEmpty(destination)) return false;
                if (File.Exists(destination) || File.Exists(destination + ".meta"))
                    throw new IOException("Выберите новое имя ассета.");
                var copy = ScriptableObject.CreateInstance<КадроваяАнимация>();
                copy.кадры.Clear(); copy.кадры.AddRange(кадрыПроекта.Select(f => f.Копия()));
                copy.кадровВСекунду = частотаПроекта; copy.повторять = повторятьКадры;
                AssetDatabase.CreateAsset(copy, destination);
                try { ЗаписатьСвязанныеКадры(copy); }
                catch { AssetDatabase.DeleteAsset(destination); throw; }
                изменено = false; ЗагрузитьАссет(copy); return true;
            }
            if (!(целевойАссет is КадроваяАнимация) && кадрыПроекта.Count > 1)
                return СохранитьИмпортКадров();
            if (!как && целевойАссет is КадроваяАнимация animation)
            {
                ЗаписатьАнимацию(animation);
                изменено = false;
                return true;
            }
            if (!как && целевойАссет is Texture2D texture &&
                (МожноПерезаписать(путь) || нативнаяТекстура))
            {
                СинхронизироватьБуфер();
                var record = new Запись { область = областьАссета, ширина = ш, высота = в, режим = режимКартинки,
                    частота = частотаПроекта, кадры = new List<КадрАнимации> { кадрыПроекта[кадр].Копия() },
                    слои = слои.Select(l => new Слой { имя = l.имя, виден = l.виден, прозрачность = l.прозрачность,
                        кадры = new List<Color32[]> { (Color32[])l.кадры[кадр].Clone() } }).ToList() };
                if (областьАссета.width != ш || областьАссета.height != в)
                    отпечатокФайла = ЗаписатьИзменённыйРазмер(texture, record, отпечатокФайла);
                else отпечатокФайла = ЗаписатьОбласти(texture, new List<Запись> { record }, отпечатокФайла);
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
        catch (OperationCanceledException) { return false; }
        catch (Exception e)
        {
            Debug.LogException(e);
            if (!Application.isBatchMode) EditorUtility.DisplayDialog("Редактор картинок", e.Message, "Закрыть");
            return false;
        }
    }

    bool СохранитьИмпортКадров()
    {
        string png = EditorUtility.SaveFilePanelInProject("Сохранить кадры в атлас", "Кадры", "png", "Выберите новое имя PNG.");
        if (string.IsNullOrEmpty(png)) return false;
        string asset = EditorUtility.SaveFilePanelInProject("Сохранить кадровую анимацию", "Новая анимация", "asset",
            "Порядок и длительность кадров будут сохранены в этом ассете.");
        if (string.IsNullOrEmpty(asset)) return false;
        if (File.Exists(png) || File.Exists(png + ".meta") || File.Exists(asset) || File.Exists(asset + ".meta"))
            throw new IOException("Выберите новые имена файлов.");
        ЗаписатьИзображение(png, true);
        var sprites = AssetDatabase.LoadAllAssetsAtPath(png).OfType<Sprite>().ToDictionary(s => s.name);
        var animation = ScriptableObject.CreateInstance<КадроваяАнимация>();
        animation.кадры.Clear();
        for (int i = 0; i < кадрыПроекта.Count; i++)
            animation.кадры.Add(new КадрАнимации(кадрыПроекта[i].идентификатор, кадрыПроекта[i].длительность,
                sprites[$"Кадр_{i + 1:D3}"]));
        animation.кадровВСекунду = частотаПроекта; animation.повторять = повторятьКадры;
        AssetDatabase.CreateAsset(animation, asset); AssetDatabase.SaveAssetIfDirty(animation);
        изменено = false; ЗагрузитьАссет(animation); return true;
    }

    // Новый PNG содержит пиксели и слои. Последовательность хранится в кадровой анимации.
    void ЗаписатьИзображение(string destination, bool новое)
    {
        if (!новое || File.Exists(destination) || File.Exists(destination + ".meta"))
            throw new IOException("Выберите новое имя PNG.");
        ПроверитьРазмер(ш, в, слои.Count, кадрыПроекта.Count);
        int count = кадрыПроекта.Count;
        long totalWidth = (long)ш * count;
        if (totalWidth > 8192) throw new IOException("Полоса кадров шире 8192 пикселей.");
        int width = (int)totalWidth, height = в;
        var canvas = new Color32[checked(width * height)];
        var records = new List<Запись>();
        СинхронизироватьБуфер();
        for (int k = 0; k < count; k++)
        {
            var record = ПолнаяЗаписьКадра(k);
            record.область = new RectInt(k * ш, 0, ш, в);
            var pixels = СобратьСлои(record.слои, 0, ш * в);
            Вставить(canvas, width, pixels, ш, в, k * ш, 0);
            record.отпечаток = Отпечаток(БайтыПикселей(pixels));
            records.Add(record);
        }
        byte[] png = ДанныеPNG.Записать(КодироватьPNG(width, height, canvas), Упаковать(records));
        var check = ПрочитатьPNG(png, out int cw, out int ch);
        if (cw != width || ch != height || !check.SequenceEqual(canvas)) throw new IOException("Не удалось проверить PNG.");
        try
        {
            File.WriteAllBytes(destination, png);
            AssetDatabase.ImportAsset(destination, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(destination);
            if (count > 1)
            {
                var cuts = Enumerable.Range(0, count).Select(k => ($"Кадр_{k + 1:D3}", new Rect(k * ш, 0, ш, в))).ToList();
                НарезкаАтласа.Импортировать(destination, cuts, width, height);
                if (режимКартинки != РежимРедактораИзображений.Цвет)
                { importer = (TextureImporter)AssetImporter.GetAtPath(destination); importer.sRGBTexture = false; importer.SaveAndReimport(); }
            }
            else
            {
                importer.textureType = режимКартинки == РежимРедактораИзображений.Нормали
                    ? TextureImporterType.NormalMap : TextureImporterType.Sprite;
                if (importer.textureType == TextureImporterType.Sprite) importer.spriteImportMode = SpriteImportMode.Single;
                importer.maxTextureSize = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.Max(width, height)), 32, 8192);
                if (режимКартинки != РежимРедактораИзображений.Цвет) importer.sRGBTexture = false;
                importer.SaveAndReimport();
            }
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(destination) == null) throw new IOException("Unity не импортировала PNG.");
        }
        catch
        {
            if (AssetDatabase.LoadMainAssetAtPath(destination) != null) AssetDatabase.DeleteAsset(destination);
            else if (File.Exists(destination)) File.Delete(destination);
            throw;
        }
        областьАссета = new RectInt(0, 0, width, height);
        полосаАссета = false; выбранСпрайт = false; отпечатокФайла = Отпечаток(png);
    }

    void ЗаписатьАнимацию(КадроваяАнимация animation)
    {
        string destination = AssetDatabase.GetAssetPath(animation);
        if (!destination.StartsWith("Assets/", StringComparison.Ordinal) || !destination.EndsWith(".asset", StringComparison.OrdinalIgnoreCase)
            || !AssetDatabase.IsOpenForEdit(animation))
            throw new IOException("Анимация доступна только для чтения. Сохраните копию в Assets.");
        if (animation.данныеРедактирования != null && animation.данныеРедактирования.Length > 0)
        {
            ПеренестиСтаруюАнимацию(animation);
            изменено = false;
            ЗагрузитьАссет(animation);
        }
        else ЗаписатьСвязанныеКадры(animation);
    }

    void СоздатьАнимациюИзКартинки() => СоздатьСвязаннуюАнимацию();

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
