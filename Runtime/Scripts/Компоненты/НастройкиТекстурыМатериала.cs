#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

internal static class НастройкиТекстурыМатериала
{
    internal static void Нарисовать(Texture2D texture, bool normal)
    {
        if (texture == null) return;
        string path = AssetDatabase.GetAssetPath(texture);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return;
        string key = "Runity.TextureSettings." + (normal ? "Normal" : "Color");
        bool open = SessionState.GetBool(key, false);
        open = EditorGUILayout.Foldout(open, normal ? "Настройки карты нормалей" : "Настройки импорта текстуры", true);
        SessionState.SetBool(key, open);
        if (!open) return;
        EditorGUI.indentLevel++;
        EditorGUILayout.HelpBox("Настройки относятся к исходному изображению и влияют на все материалы и спрайты, использующие его.", MessageType.Info);
        EditorGUI.BeginChangeCheck();
        var type = (TextureImporterType)EditorGUILayout.EnumPopup("Тип текстуры", importer.textureType);
        if (EditorGUI.EndChangeCheck())
            Изменить(importer, () => importer.textureType = type);
        EditorGUI.BeginChangeCheck();
        var wrap = (TextureWrapMode)EditorGUILayout.EnumPopup("Режим повторения", importer.wrapMode);
        if (EditorGUI.EndChangeCheck())
            Изменить(importer, () => importer.wrapMode = wrap);
        EditorGUI.BeginChangeCheck();
        var filter = (FilterMode)EditorGUILayout.EnumPopup("Фильтрация", importer.filterMode);
        if (EditorGUI.EndChangeCheck())
            Изменить(importer, () => importer.filterMode = filter);
        if (normal && importer.textureType != TextureImporterType.NormalMap)
            EditorGUILayout.HelpBox("Для корректного освещения импортируйте карту нормалей с типом Normal Map.", MessageType.Warning);
        if (!normal && importer.textureType == TextureImporterType.Sprite)
            EditorGUILayout.HelpBox("Спрайт можно использовать как текстуру 3D-материала. Материал отображает всю текстуру; для отдельного участка атласа нужны соответствующие UV.", MessageType.None);
        EditorGUI.indentLevel--;
    }

    static void Изменить(TextureImporter importer, System.Action change)
    {
        if (EditorUtility.DisplayDialog("Изменить импорт изображения?",
            "Изменение применяется ко всем объектам, использующим это изображение. Unity переимпортирует файл.",
            "Изменить", "Отмена"))
        {
            Undo.RegisterCompleteObjectUndo(importer, "Настройки импорта текстуры");
            change();
            importer.SaveAndReimport();
        }
        GUIUtility.ExitGUI();
    }
}
#endif
