#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

public partial class РедакторКартинок
{
    const int пределСтороныАтласа = 8192;

    sealed class ПланУпаковки
    {
        public string путь, исходныйОтпечаток;
        public bool существующий;
        public int ширина, высота;
        public float ppu;
        public РежимРедактораИзображений режим;
        public Color32[] пиксели;
        public byte[] исходныйPNG;
        public List<Запись> записи;
        public List<SpriteRect> срезы;
        public List<SpriteNameFileIdPair> имена;
        public Dictionary<string, SpriteRect> черновики = new();
        public Dictionary<string, ГеометрияЧерновика> геометрия = new();
        public List<(string name, Rect rect, string guid, long id)> прежниеID = new();
        public IReadOnlyList<string> Пути => new[] { путь };
    }

    static string ОтпечатокФайловогоАтласа(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path) || !File.Exists(path + ".meta"))
            throw new IOException("PNG или его метаданные не найдены.");
        return RunityImageFileTransaction.HashFile(path) + ":" + RunityImageFileTransaction.HashFile(path + ".meta");
    }

    static ISpriteEditorDataProvider ДанныеСрезов(TextureImporter importer)
    {
        var factory = new SpriteDataProviderFactories(); factory.Init();
        var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
        if (provider == null) throw new IOException("Редактор спрайтов недоступен.");
        provider.InitSpriteEditorDataProvider();
        return provider;
    }

    // Используем только полностью нулевые пиксели вне всех срезов и записей слоёв.
    // Окно по строкам позволяет искать прямоугольники за один проход по изображению.
    static List<RectInt> РазместитьВСвободном(int atlasWidth, int atlasHeight, Color32[] pixels,
        List<SpriteRect> sprites, List<Запись> records, int width, int height, int count)
    {
        var result = new List<RectInt>();
        if (pixels == null || width > atlasWidth || height > atlasHeight || count == 0) return result;
        var occupied = new byte[checked(atlasWidth * atlasHeight)];
        for (int i = 0; i < pixels.Length; i++)
        {
            Color32 c = pixels[i];
            if (c.r != 0 || c.g != 0 || c.b != 0 || c.a != 0) occupied[i] = 1;
        }
        void Reserve(int x0, int y0, int x1, int y1)
        {
            x0 = Math.Max(0, x0); y0 = Math.Max(0, y0);
            x1 = Math.Min(atlasWidth, x1); y1 = Math.Min(atlasHeight, y1);
            if (x1 <= x0 || y1 <= y0) return;
            for (int y = y0; y < y1; y++) Array.Fill(occupied, (byte)1, y * atlasWidth + x0, x1 - x0);
        }
        foreach (var sprite in sprites)
        {
            Rect r = sprite.rect;
            Reserve(Mathf.FloorToInt(r.xMin), Mathf.FloorToInt(r.yMin), Mathf.CeilToInt(r.xMax), Mathf.CeilToInt(r.yMax));
        }
        foreach (var record in records)
            Reserve(record.область.xMin, record.область.yMin, record.область.xMax, record.область.yMax);

        var columns = new int[atlasWidth];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < atlasWidth; x++) columns[x] += occupied[y * atlasWidth + x];
        int Sum(int start)
        {
            int sum = 0;
            for (int x = start; x < start + width; x++) sum += columns[x];
            return sum;
        }
        for (int y = 0; y <= atlasHeight - height; y++)
        {
            int x = 0, sum = Sum(0);
            while (x <= atlasWidth - width)
            {
                if (sum == 0)
                {
                    result.Add(new RectInt(x, y, width, height));
                    if (result.Count == count) return result;
                    Reserve(x, y, x + width, y + height);
                    for (int dx = 0; dx < width; dx++) columns[x + dx] += height;
                    x += width;
                    if (x <= atlasWidth - width) sum = Sum(x);
                }
                else
                {
                    if (x == atlasWidth - width) break;
                    sum += columns[x + width] - columns[x];
                    x++;
                }
            }
            if (y < atlasHeight - height)
                for (int column = 0; column < atlasWidth; column++)
                    columns[column] += occupied[(y + height) * atlasWidth + column] - occupied[y * atlasWidth + column];
        }
        return result;
    }

    // Существующий прямоугольник целиком сохраняется. Новые срезы занимают полосу за его границами.
    static (int width, int height, int x, int y, int columns) РазместитьЧерновики(int oldWidth, int oldHeight, int width, int height, int count)
    {
        (int width, int height, int x, int y, int columns) best = default;
        long bestArea = long.MaxValue;
        int bestSide = int.MaxValue;
        void Consider(int w, int h, int x, int y, int columns)
        {
            long area = (long)w * h;
            if (w > пределСтороныАтласа || h > пределСтороныАтласа || area > пределПикселейПроекта * 4 ||
                area > bestArea || area == bestArea && Math.Max(w, h) >= bestSide) return;
            best = (w, h, x, y, columns); bestArea = area; bestSide = Math.Max(w, h);
        }
        for (int columns = 1; columns <= count; columns++)
        {
            int rows = (count + columns - 1) / columns;
            long bandW = (long)width * columns, bandH = (long)height * rows;
            if (bandW > пределСтороныАтласа || bandH > пределСтороныАтласа) continue;
            Consider(Math.Max(oldWidth, (int)bandW), oldHeight + (int)bandH, 0, oldHeight, columns);
            if (oldWidth > 0) Consider(oldWidth + (int)bandW, Math.Max(oldHeight, (int)bandH), oldWidth, 0, columns);
        }
        if (bestArea == long.MaxValue)
            throw new IOException("Новые кадры не помещаются без перемещения существующих спрайтов. Выберите новый атлас.");
        return best;
    }

    // Только вычисления и чтение. Запись выполняется вызывающим кодом внутри общей транзакции.
    ПланУпаковки ПодготовитьУпаковку(string путьАтласа)
    {
        СинхронизироватьБуфер();
        var frames = new Dictionary<string, int>();
        for (int i = 0; i < кадрыПроекта.Count; i++)
        {
            string id = ИдЧерновика(кадрыПроекта[i]);
            if (id != null && !frames.ContainsKey(id)) frames.Add(id, i);
        }
        if (frames.Count == 0) return null;
        if (string.IsNullOrEmpty(путьАтласа) || !путьАтласа.StartsWith("Assets/", StringComparison.Ordinal) ||
            !путьАтласа.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            throw new IOException("Выберите PNG в Assets.");

        string targetPath = целевойЧерновойАтлас == null ? null : AssetDatabase.GetAssetPath(целевойЧерновойАтлас);
        bool existing = !string.IsNullOrEmpty(targetPath) && путьАтласа == targetPath;
        var plan = new ПланУпаковки { путь = путьАтласа, существующий = existing, ppu = пикселейНаЕдиницуЧерновика,
            режим = режимКартинки, записи = new List<Запись>(), срезы = new List<SpriteRect>(), имена = new List<SpriteNameFileIdPair>() };
        bool заданоППЕ = existing;
        foreach (var id in frames.Keys)
        {
            if (!геометрияЧерновиков.TryGetValue(id, out var geometry)) continue;
            if (!string.IsNullOrEmpty(geometry.ошибка)) throw new IOException(geometry.ошибка);
            if (!КадрАнимации.ВернаяДлительность(geometry.ppu)) throw new IOException("Некорректный PPU спрайта.");
            if (заданоППЕ && !Mathf.Approximately(plan.ppu, geometry.ppu))
                throw new IOException("PPU исходного спрайта отличается от атласа. Выберите новый атлас с подходящим PPU.");
            plan.ppu = geometry.ppu; заданоППЕ = true;
        }
        int oldWidth = 0, oldHeight = 0;
        Color32[] oldPixels = null;
        if (existing)
        {
            plan.исходныйОтпечаток = ОтпечатокФайловогоАтласа(путьАтласа);
            if (plan.исходныйОтпечаток != отпечатокЧерновогоАтласа)
                throw new IOException("Атлас изменился извне. Откройте его заново.");
            var importer = AssetImporter.GetAtPath(путьАтласа) as TextureImporter;
            if (ПодходящийАтлас(целевойЧерновойАтлас) == null || importer == null)
                throw new IOException("Атлас недоступен для расширения.");
            plan.исходныйPNG = File.ReadAllBytes(путьАтласа);
            oldPixels = ПрочитатьPNG(plan.исходныйPNG, out oldWidth, out oldHeight);
            if (целевойЧерновойАтлас.width != oldWidth || целевойЧерновойАтлас.height != oldHeight)
                throw new IOException("Импортёр изменяет размер атласа. Увеличьте максимальный размер импорта перед расширением.");
            var provider = ДанныеСрезов(importer);
            plan.срезы.AddRange(provider.GetSpriteRects());
            plan.имена.AddRange(provider.GetDataProvider<ISpriteNameFileIdDataProvider>().GetNameFileIdPairs());
            foreach (var sprite in AssetDatabase.LoadAllAssetsAtPath(путьАтласа).OfType<Sprite>())
            {
                if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out string guid, out long id))
                    throw new IOException("Не удалось прочитать ID спрайта.");
                plan.прежниеID.Add((sprite.name, sprite.rect, guid, id));
            }
            plan.записи.AddRange(ЗаписиОбластей(Распаковать(ДанныеPNG.Прочитать(plan.исходныйPNG)), oldPixels, oldWidth));
        }
        else if (File.Exists(путьАтласа) || File.Exists(путьАтласа + ".meta") || AssetDatabase.LoadMainAssetAtPath(путьАтласа) != null)
            throw new IOException("Выберите новое имя атласа.");

        var positions = РазместитьВСвободном(oldWidth, oldHeight, oldPixels, plan.срезы, plan.записи, ш, в, frames.Count);
        plan.ширина = oldWidth; plan.высота = oldHeight;
        if (positions.Count < frames.Count)
        {
            int remaining = frames.Count - positions.Count;
            var layout = РазместитьЧерновики(oldWidth, oldHeight, ш, в, remaining);
            plan.ширина = layout.width; plan.высота = layout.height;
            for (int i = 0; i < remaining; i++)
                positions.Add(new RectInt(layout.x + i % layout.columns * ш, layout.y + i / layout.columns * в, ш, в));
        }
        plan.пиксели = new Color32[checked(plan.ширина * plan.высота)];
        if (oldPixels != null) Вставить(plan.пиксели, plan.ширина, oldPixels, oldWidth, oldHeight, 0, 0);
        var names = new HashSet<string>(plan.срезы.Select(s => s.name), StringComparer.Ordinal);
        int n = 0, suffix = 1;
        foreach (var pair in frames)
        {
            RectInt area = positions[n];
            int x = area.x, y = area.y;
            string name;
            do { name = "Кадр_" + (suffix++).ToString("D3"); } while (!names.Add(name));
            геометрияЧерновиков.TryGetValue(pair.Key, out var geometry);
            var sprite = СрезЧерновика(name, area, geometry);
            if (geometry != null) plan.геометрия.Add(pair.Key, geometry);
            plan.срезы.Add(sprite); plan.имена.Add(new SpriteNameFileIdPair(name, sprite.spriteID));
            plan.черновики.Add(pair.Key, sprite);
            var record = ПолнаяЗаписьКадра(pair.Value);
            record.область = area;
            var pixels = СобратьСлои(record.слои, 0, ш * в);
            record.отпечаток = Отпечаток(БайтыПикселей(pixels));
            Вставить(plan.пиксели, plan.ширина, pixels, ш, в, x, y);
            plan.записи.Add(record); n++;
        }
        return plan;
    }

    Dictionary<string, Sprite> ПрименитьУпаковку(ПланУпаковки plan)
    {
        if (plan == null) return new Dictionary<string, Sprite>();
        if (plan.существующий)
        {
            if (ОтпечатокФайловогоАтласа(plan.путь) != plan.исходныйОтпечаток)
                throw new IOException("Атлас изменился после подготовки сохранения.");
        }
        else if (File.Exists(plan.путь) || File.Exists(plan.путь + ".meta"))
            throw new IOException("Путь нового атласа занят.");
        byte[] png = ДанныеPNG.Записать(КодироватьPNG(plan.ширина, plan.высота, plan.пиксели),
            Упаковать(plan.записи), plan.исходныйPNG);
        var check = ПрочитатьPNG(png, out int width, out int height);
        if (width != plan.ширина || height != plan.высота || !check.SequenceEqual(plan.пиксели))
            throw new IOException("Не удалось проверить пиксели атласа.");
        ЗаписатьФайлТранзакции(plan.путь, png);
        ВыполнитьЗаписьТранзакции(plan.путь, () => AssetDatabase.ImportAsset(plan.путь, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate));
        var importer = AssetImporter.GetAtPath(plan.путь) as TextureImporter;
        if (importer == null) throw new IOException("Не удалось импортировать атлас.");
        if (!plan.существующий)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = plan.ppu;
            if (plan.режим != РежимРедактораИзображений.Цвет) importer.sRGBTexture = false;
        }
        importer.maxTextureSize = Mathf.Max(importer.maxTextureSize, Mathf.NextPowerOfTwo(Mathf.Max(width, height)));
        ВыполнитьЗаписьТранзакции(plan.путь, () => importer.SaveAndReimport());
        importer = (TextureImporter)AssetImporter.GetAtPath(plan.путь);
        var provider = ДанныеСрезов(importer);
        provider.SetSpriteRects(plan.срезы.ToArray());
        provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(plan.имена);
        foreach (var pair in plan.геометрия) ПеренестиКонтуры(provider, plan.черновики[pair.Key], pair.Value);
        ВыполнитьЗаписьТранзакции(plan.путь, () => { provider.Apply(); importer.SaveAndReimport(); });
        var sprites = AssetDatabase.LoadAllAssetsAtPath(plan.путь).OfType<Sprite>().ToList();
        foreach (var old in plan.прежниеID)
        {
            var sprite = sprites.FirstOrDefault(s => s.name == old.name && s.rect == old.rect);
            if (sprite == null || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out string guid, out long id) ||
                guid != old.guid || id != old.id)
                throw new IOException("Импорт изменил ID существующего спрайта. Сохранение отменено.");
        }
        var result = new Dictionary<string, Sprite>();
        foreach (var pair in plan.черновики)
        {
            var sprite = sprites.FirstOrDefault(s => s.name == pair.Value.name && s.rect == pair.Value.rect);
            if (sprite == null) throw new IOException("Не удалось импортировать новый спрайт.");
            result.Add(pair.Key, sprite);
        }
        return result;
    }
}
#endif
