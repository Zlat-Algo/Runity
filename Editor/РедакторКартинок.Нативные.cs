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
        var record = СобратьЗаписьОбласти(ЗаписиОбластей(records, pixels, width), area, pixels, width);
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

}
#endif
