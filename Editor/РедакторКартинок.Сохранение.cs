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
            if (!ПодготовитьРежимКСохранению()) return false;
            ПроверитьРазмер(ш, в, слои.Count, кадрыПроекта.Count);
            if (целевойАссет is КадроваяАнимация || черноваяАнимация)
            {
                var original = целевойАссет as КадроваяАнимация;
                string atlas = null, animation = null;
                if (как || original == null)
                {
                    animation = EditorUtility.SaveFilePanelInProject("Сохранить кадровую анимацию",
                        original == null ? "Новая анимация" : original.name + " копия", "asset", "Выберите новое имя ассета.");
                    if (string.IsNullOrEmpty(animation)) return false;
                }
                if (кадрыПроекта.Any(ЭтоЧерновик))
                {
                    if (целевойЧерновойАтлас != null) atlas = AssetDatabase.GetAssetPath(целевойЧерновойАтлас);
                    else
                    {
                        string anchor = animation ?? AssetDatabase.GetAssetPath(original);
                        atlas = AssetDatabase.GenerateUniqueAssetPath((Path.ChangeExtension(anchor, null) + "_Кадры.png").Replace('\\', '/'));
                    }
                }
                return СохранитьПодготовленные(atlas, animation, как && original != null);
            }
            if (кадрыПроекта.Count > 1) return СохранитьИмпортКадров();
            ПроверитьВерсииСохранения();
            if (!как && целевойАссет is Texture2D texture && (МожноПерезаписать(путь) || нативнаяТекстура))
            {
                СинхронизироватьБуфер();
                var record = ПолнаяЗаписьКадра(кадр);
                record.область = областьАссета;
                string hash = null;
                var oldArea = областьАссета;
                try
                {
                    ТранзакцияАссетов(new[] { AssetDatabase.GetAssetPath(texture) }, Array.Empty<string>(), () =>
                    {
                        ПроверитьВерсииСохранения();
                        if (областьАссета.width != ш || областьАссета.height != в)
                            hash = ЗаписатьИзменённыйРазмер(texture, record, отпечатокФайла);
                        else hash = ЗаписатьОбласти(texture, new List<Запись> { record }, отпечатокФайла);
                        ОтметитьСохранение("после-источника");
                    });
                }
                catch { областьАссета = oldArea; throw; }
                отпечатокФайла = hash; изменено = false; ЗапомнитьВерсииСохранения();
                return true;
            }
            string name = string.IsNullOrEmpty(путь) ? "Новая картинка" : Path.GetFileNameWithoutExtension(путь);
            string destination = EditorUtility.SaveFilePanelInProject("Сохранить изображение", name, "png", "Выберите новое имя PNG.");
            if (string.IsNullOrEmpty(destination)) return false;
            var previousArea = областьАссета; var previousHash = отпечатокФайла;
            try
            {
                ТранзакцияАссетов(Array.Empty<string>(), new[] { destination }, () =>
                {
                    ЗаписатьИзображение(destination, true); ОтметитьСохранение("после-источника");
                });
            }
            catch { областьАссета = previousArea; отпечатокФайла = previousHash; throw; }
            целевойАссет = AssetDatabase.LoadAssetAtPath<Texture2D>(destination);
            открытыйОбъект = целевойАссет; исходная = целевойАссет as Texture2D; путь = destination;
            выбранСпрайт = нативнаяТекстура = false;
            отпечатокФайла = Отпечаток(File.ReadAllBytes(destination)); путьПроекта = null;
            изменено = false; ЗапомнитьВерсииСохранения(); return true;
        }
        catch (OperationCanceledException) { return false; }
        catch (Exception e)
        {
            Debug.LogException(e);
            if (!Application.isBatchMode) EditorUtility.DisplayDialog("Редактор картинок", e.Message, "Закрыть");
            return false;
        }
    }

    // Подготавливает весь набор файлов до записи. Состояние окна меняется после успешной транзакции.
    bool СохранитьПодготовленные(string путьАтласа, string путьАнимации, bool копия = false)
    {
        var original = целевойАссет as КадроваяАнимация;
        if (original == null && !черноваяАнимация) throw new IOException("Откройте кадровую анимацию.");
        ПроверитьВерсииСохранения(original);
        bool migrate = original != null && original.данныеРедактирования != null && original.данныеРедактирования.Length > 0;
        if (migrate)
        {
            if (копия) throw new IOException("Сначала сохраните исходную анимацию для переноса старых слоёв.");
            ПроверитьСтаруюАнимациюПередПереносом(original);
            var old = Распаковать(original.данныеРедактирования).Single();
            var currentIds = new HashSet<string>(кадрыПроекта.Select(f => f.идентификатор));
            if (old.кадры.Any(f => !currentIds.Contains(f.идентификатор)))
                throw new IOException("В старых данных есть удалённые кадры. Перенос остановлен для сохранения их слоёв.");
        }
        bool create = original == null || копия;
        string animationPath = create ? ПутьФайла(путьАнимации) : AssetDatabase.GetAssetPath(original);
        if (!animationPath.EndsWith(".asset", StringComparison.OrdinalIgnoreCase)) throw new IOException("Выберите файл .asset для анимации.");
        if (!create && !string.IsNullOrEmpty(путьАнимации) && ПутьФайла(путьАнимации) != animationPath)
            throw new IOException("Для нового пути выберите сохранение копии.");
        if (кадрыПроекта.Any(ЭтоЧерновик) && string.IsNullOrEmpty(путьАтласа) && целевойЧерновойАтлас != null)
            путьАтласа = AssetDatabase.GetAssetPath(целевойЧерновойАтлас);
        var plan = ПодготовитьУпаковку(путьАтласа);
        var changes = ПодготовитьИзмененияИсточников()
            .Select(p => (source: СсылкаНаАссет(p.Key), records: p.Value)).ToList();
        var frames = кадрыПроекта.Select(f => (frame: f.Копия(), draft: ИдЧерновика(f),
            sprite: СсылкаНаАссет(f.спрайт), texture: СсылкаНаАссет(f.картинка))).ToList();
        var originalLink = original == null ? (null, 0L) : СсылкаНаАссет(original);
        var paths = changes.Select(c => c.source.path).ToList();
        if (!create) paths.Add(animationPath);
        if (plan != null && File.Exists(plan.путь)) paths.Add(plan.путь);
        var created = new List<string>();
        if (create) created.Add(animationPath);
        if (plan != null && !File.Exists(plan.путь)) created.Add(plan.путь);
        КадроваяАнимация result = null;
        try
        {
            ТранзакцияАссетов(paths, created, () =>
            {
                ПроверитьВерсииСохранения(original);
                var drafts = ПрименитьУпаковку(plan);
                if (plan != null)
                {
                    ОтметитьСохранение("после-атласа");
                    var atlasTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(plan.путь);
                    ПроверитьЗаписьСлоёв(atlasTexture, plan.записи);
                }
                ЗаписатьИзмененияИсточников(changes);
                result = create ? (original != null ? Instantiate(НайтиПоСсылке<КадроваяАнимация>(originalLink)) :
                    ScriptableObject.CreateInstance<КадроваяАнимация>()) : НайтиПоСсылке<КадроваяАнимация>(originalLink);
                if (create)
                {
                    result.name = Path.GetFileNameWithoutExtension(animationPath);
                    if (original == null) УстановитьПикселейНаЕдиницу(result, plan?.ppu ?? пикселейНаЕдиницуЧерновика);
                }
                else Undo.RecordObject(result, "Изменить кадровую анимацию");
                result.кадры.Clear();
                foreach (var item in frames)
                {
                    var frame = item.frame;
                    if (item.draft != null)
                    {
                        if (!drafts.TryGetValue(item.draft, out var sprite)) throw new IOException("Не найден спрайт черновика.");
                        frame.спрайт = sprite; frame.картинка = null;
                    }
                    else
                    {
                        frame.спрайт = НайтиПоСсылке<Sprite>(item.sprite);
                        frame.картинка = НайтиПоСсылке<Texture2D>(item.texture);
                    }
                    result.кадры.Add(frame);
                }
                result.кадровВСекунду = частотаПроекта; result.повторять = повторятьКадры;
                if (migrate) result.данныеРедактирования = null;
                if (create) ВыполнитьЗаписьТранзакции(animationPath, () => AssetDatabase.CreateAsset(result, animationPath), asset: true, meta: true);
                EditorUtility.SetDirty(result);
                ВыполнитьЗаписьТранзакции(animationPath, () => AssetDatabase.SaveAssetIfDirty(result), asset: true, meta: false);
                ОтметитьСохранение("после-анимации");
            });
        }
        catch
        {
            if (create && result != null && !AssetDatabase.Contains(result)) DestroyImmediate(result);
            throw;
        }
        СброситьПоискАнимаций(); изменено = false;
        ЗагрузитьАссет(result);
        return true;
    }

    bool СохранитьИмпортКадров()
    {
        string png = EditorUtility.SaveFilePanelInProject("Сохранить кадры в атлас", "Кадры", "png", "Выберите новое имя PNG.");
        if (string.IsNullOrEmpty(png)) return false;
        string asset = EditorUtility.SaveFilePanelInProject("Сохранить кадровую анимацию", "Новая анимация", "asset", "Выберите новое имя ассета.");
        if (string.IsNullOrEmpty(asset)) return false;
        КадроваяАнимация animation = null;
        var oldArea = областьАссета; var oldHash = отпечатокФайла;
        try
        {
            ТранзакцияАссетов(Array.Empty<string>(), new[] { png, asset }, () =>
            {
                ПроверитьВерсииСохранения();
                ЗаписатьИзображение(png, true); ОтметитьСохранение("после-атласа");
                var sprites = AssetDatabase.LoadAllAssetsAtPath(png).OfType<Sprite>().ToDictionary(s => s.name);
                animation = ScriptableObject.CreateInstance<КадроваяАнимация>();
                animation.кадры.Clear();
                for (int i = 0; i < кадрыПроекта.Count; i++)
                    animation.кадры.Add(new КадрАнимации(кадрыПроекта[i].идентификатор, кадрыПроекта[i].длительность, sprites[$"Кадр_{i + 1:D3}"]));
                animation.кадровВСекунду = частотаПроекта; animation.повторять = повторятьКадры;
                ВыполнитьЗаписьТранзакции(asset, () => AssetDatabase.CreateAsset(animation, asset), asset: true, meta: true);
                ВыполнитьЗаписьТранзакции(asset, () => AssetDatabase.SaveAssetIfDirty(animation), asset: true, meta: false);
                ОтметитьСохранение("после-анимации");
            });
        }
        catch
        {
            областьАссета = oldArea; отпечатокФайла = oldHash;
            if (animation != null && !AssetDatabase.Contains(animation)) DestroyImmediate(animation);
            throw;
        }
        областьАссета = oldArea; отпечатокФайла = oldHash;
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
        ЗаписатьФайлТранзакции(destination, png);
        ВыполнитьЗаписьТранзакции(destination, () => AssetDatabase.ImportAsset(destination, ImportAssetOptions.ForceSynchronousImport));
        var importer = (TextureImporter)AssetImporter.GetAtPath(destination);
        if (count > 1)
        {
            var cuts = Enumerable.Range(0, count).Select(k => ($"Кадр_{k + 1:D3}", new Rect(k * ш, 0, ш, в))).ToList();
            НарезкаАтласа.Импортировать(destination, cuts, width, height, a => ВыполнитьЗаписьТранзакции(destination, a));
            if (режимКартинки != РежимРедактораИзображений.Цвет)
            { importer = (TextureImporter)AssetImporter.GetAtPath(destination); importer.sRGBTexture = false; ВыполнитьЗаписьТранзакции(destination, () => importer.SaveAndReimport()); }
        }
        else
        {
            importer.textureType = режимКартинки == РежимРедактораИзображений.Нормали
                ? TextureImporterType.NormalMap : TextureImporterType.Sprite;
            if (importer.textureType == TextureImporterType.Sprite) importer.spriteImportMode = SpriteImportMode.Single;
            importer.maxTextureSize = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.Max(width, height)), 32, 8192);
            if (режимКартинки != РежимРедактораИзображений.Цвет) importer.sRGBTexture = false;
            ВыполнитьЗаписьТранзакции(destination, () => importer.SaveAndReimport());
        }
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(destination) == null) throw new IOException("Unity не импортировала PNG.");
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
        else
        {
            if (целевойАссет != animation) throw new IOException("Откройте анимацию перед сохранением.");
            СохранитьПодготовленные(null, null);
        }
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
        string source = путь;
        ТранзакцияАссетов(new[] { source }, () => ВыполнитьЗаписьТранзакции(source, () =>
        {
            Undo.RecordObject(importer, "Настроить импорт данных");
            if (режимКартинки == РежимРедактораИзображений.Нормали) importer.textureType = TextureImporterType.NormalMap;
            importer.sRGBTexture = false;
            importer.SaveAndReimport();
        }));
    }
}
#endif
