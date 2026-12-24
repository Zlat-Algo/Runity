#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

internal static class НастройкиТекстурыМатериала
{
    static readonly TextureImporterType[] ОсновныеТипы =
    {
        TextureImporterType.Default, TextureImporterType.Sprite, TextureImporterType.NormalMap
    };

    internal static string НазваниеТипа(TextureImporterType тип)
    {
        switch (тип)
        {
            case TextureImporterType.Default: return "Обычная текстура";
            case TextureImporterType.Sprite: return "Спрайт (2D)";
            case TextureImporterType.NormalMap: return "Карта неровностей";
            case TextureImporterType.GUI: return "Интерфейс (GUI)";
            case TextureImporterType.Cursor: return "Курсор";
            case TextureImporterType.Cookie: return "Маска света (Cookie)";
            case TextureImporterType.Lightmap: return "Карта освещения";
            case TextureImporterType.SingleChannel: return "Один канал";
            case TextureImporterType.Shadowmask: return "Маска теней";
            case TextureImporterType.DirectionalLightmap: return "Направление освещения";
            default: return тип.ToString();
        }
    }

    internal static void Нарисовать(Texture2D texture, bool normal)
    {
        if (texture == null) return;
        string path = AssetDatabase.GetAssetPath(texture);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return;
        string key = "Runity.TextureSettings." + (normal ? "Normal" : "Color");
        bool open = EditorGUILayout.Foldout(SessionState.GetBool(key, false),
            normal ? "Настройки карты неровностей" : "Настройки изображения", true);
        SessionState.SetBool(key, open);
        if (!open) return;
        EditorGUI.indentLevel++;
        var текущий = importer.textureType;
        var варианты = ОсновныеТипы.Contains(текущий) ? ОсновныеТипы : ОсновныеТипы.Concat(new[] { текущий }).ToArray();
        var подписи = варианты.Select(НазваниеТипа).Concat(new[] { "Другие типы…" }).ToArray();
        EditorGUI.BeginChangeCheck();
        int выбор = EditorGUILayout.Popup(new GUIContent("Тип", "Назначение изображения при импорте"), Array.IndexOf(варианты, текущий), подписи);
        if (EditorGUI.EndChangeCheck())
        {
            if (выбор < варианты.Length)
                Изменить(importer, () => importer.textureType = варианты[выбор]);
            else
            {
                var меню = new GenericMenu();
                foreach (TextureImporterType тип in Enum.GetValues(typeof(TextureImporterType)).Cast<TextureImporterType>().Distinct())
                {
                    var выбранный = тип;
                    меню.AddItem(new GUIContent(НазваниеТипа(тип) + " (" + тип + ")"), тип == текущий, () =>
                    {
                        var актуальный = AssetImporter.GetAtPath(path) as TextureImporter;
                        if (актуальный != null) Изменить(актуальный, () => актуальный.textureType = выбранный);
                    });
                }
                меню.ShowAsContext();
            }
        }
        var режимы = new[] { TextureWrapMode.Repeat, TextureWrapMode.Clamp, TextureWrapMode.Mirror, TextureWrapMode.MirrorOnce };
        var имена = new[] { "Повторять", "Продлевать край", "Отражать", "Отразить один раз" };
        bool разныеОси = importer.wrapModeU != importer.wrapModeV || importer.wrapModeU != importer.wrapModeW;
        int индекс = Array.IndexOf(режимы, importer.wrapModeU);
        if (разныеОси || индекс < 0)
        {
            имена = new[] { "Разные или особые настройки" }.Concat(имена).ToArray();
            индекс = -1;
        }
        int смещение = имена.Length - режимы.Length;
        EditorGUI.BeginChangeCheck();
        int новый = EditorGUILayout.Popup(new GUIContent("За краями", "Как читать текстуру за пределами координат 0–1"), индекс, имена);
        if (EditorGUI.EndChangeCheck() && новый >= смещение)
            Изменить(importer, () => importer.wrapMode = режимы[новый - смещение], " Режим изменится по всем осям.");
        var фильтры = new[] { FilterMode.Point, FilterMode.Bilinear, FilterMode.Trilinear };
        var фильтрация = new[] { "Без сглаживания", "Сглаживание", "Сглаживание с mip-уровнями" };
        EditorGUI.BeginChangeCheck();
        int фильтр = EditorGUILayout.Popup(new GUIContent("Фильтрация", "Как сглаживаются пиксели при масштабировании"),
            Math.Max(0, Array.IndexOf(фильтры, importer.filterMode)), фильтрация);
        if (EditorGUI.EndChangeCheck()) Изменить(importer, () => importer.filterMode = фильтры[фильтр]);
        if (normal && importer.textureType != TextureImporterType.NormalMap)
            EditorGUILayout.HelpBox("Для освещения выберите тип «Карта неровностей».", MessageType.Warning);
        if (!normal && importer.textureType == TextureImporterType.Sprite)
            EditorGUILayout.HelpBox("Материал использует всю текстуру. Для участка атласа нужны соответствующие UV.", MessageType.None);
        EditorGUI.indentLevel--;
    }

    static void Изменить(TextureImporter importer, Action change, string уточнение = "")
    {
        if (EditorUtility.DisplayDialog("Изменить импорт изображения?",
            "Настройки изменятся для всех материалов и спрайтов, использующих это изображение. Unity переимпортирует файл." + уточнение,
            "Изменить", "Отмена"))
        {
            Undo.RegisterCompleteObjectUndo(importer, "Настройки импорта текстуры");
            change();
            importer.SaveAndReimport();
            GUIUtility.ExitGUI();
        }
    }
}
#endif
