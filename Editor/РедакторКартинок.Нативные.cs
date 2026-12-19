#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public partial class РедакторКартинок
{
    static Color32[] ПрочитатьНативную(Texture2D texture)
    {
        if (texture.isReadable)
        {
            try { return texture.GetPixels32(); }
            catch (UnityException) { }
        }
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            throw new IOException("Для чтения этой текстуры требуется графическое устройство.");
        Texture2D copy = УдалениеФона.Прочитать(texture);
        try { return copy.GetPixels32(); }
        finally { DestroyImmediate(copy); }
    }

    static ДанныеИзображенияRunity ДанныеНативной(Texture2D texture, string path) =>
        AssetDatabase.LoadAllAssetsAtPath(path).OfType<ДанныеИзображенияRunity>()
            .FirstOrDefault(d => d.текстура == texture);

    void ЗагрузитьНативную(Texture2D texture, Sprite sprite, UnityEngine.Object selected, string path)
    {
        Color32[] pixels = ПрочитатьНативную(texture);
        int width = texture.width, height = texture.height;
        var area = sprite == null ? new RectInt(0, 0, width, height) :
            new RectInt(Mathf.RoundToInt(sprite.rect.x), Mathf.RoundToInt(sprite.rect.y),
                Mathf.RoundToInt(sprite.rect.width), Mathf.RoundToInt(sprite.rect.height));
        var data = ДанныеНативной(texture, path);
        var records = Распаковать(data == null ? null : data.данные);
        var record = records.FirstOrDefault(z => z.область == area);
        if (record != null && record.отпечаток != Отпечаток(БайтыПикселей(ВырезатьОбласть(pixels, width, area))))
        {
            if (!EditorUtility.DisplayDialog("Изображение изменено извне",
                "Восстановить сохранённые слои? Можно открыть текущие пиксели одним слоем.",
                "Восстановить слои", "Открыть пиксели")) record = null;
        }
        СброситьЦель();
        if (record != null) ПрименитьЗапись(record);
        else
        {
            Установить(area.width, area.height, ВырезатьОбласть(pixels, width, area));
            СброситьПроект(); областьАссета = area;
        }
        областьАссета = area; выбранСпрайт = sprite != null; нативнаяТекстура = true;
        целевойАссет = texture; открытыйОбъект = selected; исходная = texture; путь = path;
        отпечатокФайла = Отпечаток(БайтыПикселей(pixels));
        путьПроекта = null; ОчиститьИсторию(); изменено = false; ВписатьВОкно();
    }

    void ЗаписатьНативную(Texture2D texture)
    {
        if (!путь.StartsWith("Assets/", StringComparison.Ordinal) || !AssetDatabase.IsOpenForEdit(texture))
            throw new IOException("Ассет доступен только для чтения. Сохраните копию в Assets.");
        if (кадрыПроекта.Count != 1 || ш != областьАссета.width || в != областьАссета.height)
            throw new IOException("Размер и число кадров существующей текстуры должны сохраниться. Используйте «Как…» или создайте кадровую анимацию.");
        Color32[] pixels = ПрочитатьНативную(texture);
        if (Отпечаток(БайтыПикселей(pixels)) != отпечатокФайла)
            throw new IOException("Текстура изменилась извне. Используйте «Как…», чтобы сохранить обе версии.");
        var data = ДанныеНативной(texture, путь);
        var records = Распаковать(data == null ? null : data.данные);
        if (records.Any(z => z.область != областьАссета && z.область.Overlaps(областьАссета)))
            throw new IOException("Область перекрывает сохранённые слои. Откройте отдельный спрайт или сохраните копию.");
        records.RemoveAll(z => z.область == областьАссета);
        Вставить(pixels, texture.width, СобратьКадр(0, false), ш, в, областьАссета.x, областьАссета.y);
        var record = ТекущаяЗапись(областьАссета, false);
        record.отпечаток = Отпечаток(БайтыПикселей(ВырезатьОбласть(pixels, texture.width, областьАссета)));
        records.Add(record);
        byte[] packed = Упаковать(records);
        var replacement = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, texture.mipmapCount > 1, !texture.isDataSRGB)
        {
            name = texture.name, filterMode = texture.filterMode, wrapModeU = texture.wrapModeU,
            wrapModeV = texture.wrapModeV, anisoLevel = texture.anisoLevel, mipMapBias = texture.mipMapBias,
            hideFlags = texture.hideFlags
        };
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
            отпечатокФайла = Отпечаток(БайтыПикселей(ПрочитатьНативную(texture)));
        }
        finally { DestroyImmediate(replacement); }
    }
}
#endif
