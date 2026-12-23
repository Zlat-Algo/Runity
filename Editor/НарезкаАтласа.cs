using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

/// <summary>Настраивает нарезку нового PNG на спрайты в Unity.</summary>
public static class НарезкаАтласа
{
    public sealed class ПланПолосы
    {
        public SpriteRect[] спрайты;
        public int[] прежниеПлитки;
    }

    // Удалённые из анимации спрайты остаются в атласе и сохраняют свои ID.
    public static ПланПолосы ПодготовитьПолосу(string путь, int ширинаКадра, int высота,
        IReadOnlyList<string> раньше, IReadOnlyList<string> теперь)
    {
        var importer = AssetImporter.GetAtPath(путь) as TextureImporter;
        if (importer == null || importer.spriteImportMode != SpriteImportMode.Multiple)
            throw new InvalidOperationException("У полосы отсутствует нарезка.");
        var factory = new SpriteDataProviderFactories(); factory.Init();
        var provider = factory.GetSpriteEditorDataProviderFromObject(importer); provider.InitSpriteEditorDataProvider();
        var all = provider.GetSpriteRects();
        if (all.Length * (long)ширинаКадра > 8192) throw new InvalidOperationException("Слишком широкая полоса.");
        var tiles = new SpriteRect[all.Length];
        foreach (var s in all)
        {
            int i = Mathf.RoundToInt(s.rect.x / ширинаКадра);
            if (i < 0 || i >= tiles.Length || tiles[i] != null ||
                s.rect != new Rect(i * ширинаКадра, 0, ширинаКадра, высота))
                throw new InvalidOperationException("Атлас содержит произвольные срезы. Сохраните анимацию отдельно.");
            tiles[i] = s;
        }
        if (раньше.Count > tiles.Length || tiles.Any(t => t == null))
            throw new InvalidOperationException("Не удалось сопоставить срезы полосы.");
        var result = new List<SpriteRect>(); var sources = new List<int>();
        foreach (string id in теперь)
        {
            int old = -1;
            for (int i = 0; i < раньше.Count; i++) if (раньше[i] == id) { old = i; break; }
            result.Add(old >= 0 ? tiles[old] : new SpriteRect { name = "Runity_" + id,
                spriteID = GUID.Generate(), alignment = SpriteAlignment.Center, pivot = new Vector2(.5f, .5f) });
            sources.Add(old);
        }
        for (int i = 0; i < tiles.Length; i++)
            if (i >= раньше.Count || !теперь.Contains(раньше[i])) { result.Add(tiles[i]); sources.Add(i); }
        if ((long)result.Count * ширинаКадра > 8192) throw new InvalidOperationException("Слишком широкая полоса.");
        for (int i = 0; i < result.Count; i++) result[i].rect = new Rect(i * ширинаКадра, 0, ширинаКадра, высота);
        return new ПланПолосы { спрайты = result.ToArray(), прежниеПлитки = sources.ToArray() };
    }

    public static void ПрименитьПолосу(string путь, ПланПолосы план, int ширина, int высота)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(путь);
        importer.maxTextureSize = Mathf.Max(importer.maxTextureSize, Mathf.NextPowerOfTwo(Mathf.Max(ширина, высота)));
        importer.SaveAndReimport();
        var factory = new SpriteDataProviderFactories(); factory.Init();
        var provider = factory.GetSpriteEditorDataProviderFromObject(importer); provider.InitSpriteEditorDataProvider();
        provider.SetSpriteRects(план.спрайты);
        provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
            план.спрайты.Select(s => new SpriteNameFileIdPair(s.name, s.spriteID)).ToList());
        provider.Apply(); importer.SaveAndReimport();
    }

    // Переставляет области существующих спрайтов, сохраняя их идентификаторы.
    public static void ПереставитьКадры(string путь, RectInt область, int ширинаКадра,
        IReadOnlyList<string> раньше, IReadOnlyList<string> теперь)
    {
        var импортёр = AssetImporter.GetAtPath(путь) as TextureImporter;
        if (импортёр == null || импортёр.spriteImportMode != SpriteImportMode.Multiple)
            throw new InvalidOperationException("У атласа отсутствует нарезка спрайтов.");
        var фабрика = new SpriteDataProviderFactories();
        фабрика.Init();
        var данные = фабрика.GetSpriteEditorDataProviderFromObject(импортёр);
        данные.InitSpriteEditorDataProvider();
        var спрайты = данные.GetSpriteRects();
        for (int i = 0; i < раньше.Count; i++)
        {
            int новый = -1;
            for (int j = 0; j < теперь.Count; j++) if (раньше[i] == теперь[j]) { новый = j; break; }
            if (новый < 0) throw new InvalidOperationException("Изменился состав кадров.");
            Rect oldRect = new Rect(область.x + i * ширинаКадра, область.y, ширинаКадра, область.height);
            SpriteRect sprite = Array.Find(спрайты, s => s.rect == oldRect);
            if (sprite == null) throw new InvalidOperationException("Не найдена область кадра.");
        }
        // Сначала запоминаем старые области, затем меняем координаты.
        var byRect = спрайты.ToDictionary(s => s.rect, s => s);
        for (int i = 0; i < раньше.Count; i++)
        {
            int новый = 0;
            while (теперь[новый] != раньше[i]) новый++;
            var sprite = byRect[new Rect(область.x + i * ширинаКадра, область.y, ширинаКадра, область.height)];
            sprite.rect = new Rect(область.x + новый * ширинаКадра, область.y, ширинаКадра, область.height);
        }
        данные.SetSpriteRects(спрайты);
        данные.Apply();
        импортёр.SaveAndReimport();
    }

    public static void Импортировать(string путь, IReadOnlyList<(string имя, Rect область)> кадры, int ширина, int высота) =>
        Импортировать(путь, кадры, ширина, высота, null);

    internal static void Импортировать(string путь, IReadOnlyList<(string имя, Rect область)> кадры, int ширина, int высота, Action<Action> запись)
    {
        запись ??= действие => действие();
        if (кадры == null || кадры.Count == 0) throw new ArgumentException("Нет областей для нарезки.");
        запись(() => AssetDatabase.ImportAsset(путь, ImportAssetOptions.ForceSynchronousImport));
        var импортёр = AssetImporter.GetAtPath(путь) as TextureImporter;
        if (импортёр == null) throw new InvalidOperationException("Unity не создала импортёр картинки.");
        импортёр.textureType = TextureImporterType.Sprite;
        импортёр.spriteImportMode = SpriteImportMode.Multiple;
        импортёр.maxTextureSize = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.Max(ширина, высота)), 32, 8192);
        запись(() => импортёр.SaveAndReimport());
        импортёр = (TextureImporter)AssetImporter.GetAtPath(путь);
        var фабрика = new SpriteDataProviderFactories();
        фабрика.Init();
        var данные = фабрика.GetSpriteEditorDataProviderFromObject(импортёр);
        if (данные == null) throw new InvalidOperationException("Редактор спрайтов недоступен.");
        данные.InitSpriteEditorDataProvider();
        var прежние = данные.GetSpriteRects().GroupBy(s => s.name).ToDictionary(g => g.Key, g => g.First().spriteID);
        var спрайты = кадры.Select(к => new SpriteRect
        {
            name = к.имя, spriteID = прежние.TryGetValue(к.имя, out var id) ? id : GUID.Generate(), rect = к.область,
            alignment = SpriteAlignment.Center, pivot = new Vector2(.5f, .5f)
        }).ToArray();
        данные.SetSpriteRects(спрайты);
        var имена = данные.GetDataProvider<ISpriteNameFileIdDataProvider>();
        имена.SetNameFileIdPairs(спрайты.Select(с => new SpriteNameFileIdPair(с.name, с.spriteID)).ToList());
        запись(() => { данные.Apply(); импортёр.SaveAndReimport(); });
    }
}
