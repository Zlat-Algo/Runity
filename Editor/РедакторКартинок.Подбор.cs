#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

public partial class РедакторКартинок
{
    static Sprite[] ВыделенныеСпрайты() => Selection.objects.OfType<Sprite>().Distinct()
        .OrderBy(s => AssetDatabase.GetAssetPath(s), StringComparer.Ordinal)
        .ThenByDescending(s => s.rect.y).ThenBy(s => s.rect.x)
        .ThenBy(s => s.name, StringComparer.Ordinal).ToArray();

    static bool СпрайтыВыделены() => ВыделенныеСпрайты().Length > 0;

    void ДобавитьВыделенныеСпрайты()
    {
        if (!(целевойАссет is КадроваяАнимация)) return;
        var sprites = ВыделенныеСпрайты();
        if (sprites.Length == 0) return;
        if (кадрыПроекта.Count + sprites.Length > 128)
        { ShowNotification(new GUIContent("В анимации может быть до 128 кадров")); return; }
        int before = кадрыПроекта.Count;
        Запомнить();
        НачатьКэшПодбора();
        try
        {
            foreach (var sprite in sprites)
            {
                int count = кадрыПроекта.Count;
                ДобавитьИсточникКадром(new КадрАнимации(НовыйId(), 0, sprite), false);
                if (кадрыПроекта.Count == count) break;
            }
        }
        finally { ЗавершитьКэшПодбора(); }
        if (кадрыПроекта.Count == before && отмена.Count > 0) отмена.RemoveAt(отмена.Count - 1);
        else if (кадрыПроекта.Count < before + sprites.Length)
            ShowNotification(new GUIContent("Добавлена часть спрайтов. Проверьте размер холста."));
        Repaint();
    }
}
#endif
