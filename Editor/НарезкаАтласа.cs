using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

/// <summary>Настраивает нарезку нового PNG на спрайты в Unity.</summary>
public static class НарезкаАтласа
{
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
        var спрайты = кадры.Select(к => new SpriteRect
        {
            name = к.имя, spriteID = GUID.Generate(), rect = к.область,
            alignment = SpriteAlignment.Center, pivot = new Vector2(.5f, .5f)
        }).ToArray();
        данные.SetSpriteRects(спрайты);
        var имена = данные.GetDataProvider<ISpriteNameFileIdDataProvider>();
        имена.SetNameFileIdPairs(спрайты.Select(с => new SpriteNameFileIdPair(с.name, с.spriteID)).ToList());
        данные.Apply();
        импортёр.SaveAndReimport();
    }
}
