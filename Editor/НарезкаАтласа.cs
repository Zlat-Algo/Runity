using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

/// <summary>Настраивает нарезку нового PNG на спрайты в Unity.</summary>
public static class НарезкаАтласа
{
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

    public static void Импортировать(string путь, IReadOnlyList<(string имя, Rect область)> кадры, int ширина, int высота)
    {
        if (кадры == null || кадры.Count == 0) throw new ArgumentException("Нет областей для нарезки.");
        AssetDatabase.ImportAsset(путь, ImportAssetOptions.ForceSynchronousImport);
        var импортёр = AssetImporter.GetAtPath(путь) as TextureImporter;
        if (импортёр == null) throw new InvalidOperationException("Unity не создала импортёр картинки.");
        импортёр.textureType = TextureImporterType.Sprite;
        импортёр.spriteImportMode = SpriteImportMode.Multiple;
        импортёр.maxTextureSize = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.Max(ширина, высота)), 32, 8192);
        импортёр.SaveAndReimport();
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
        данные.Apply();
        импортёр.SaveAndReimport();
    }
}
