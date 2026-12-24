#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class Stage066TexturePresentation
{
    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"))
            throw new Exception("Isolated validation project required.");
        var type = typeof(Материал).Assembly.GetType("НастройкиТекстурыМатериала");
        var label = type.GetMethod("НазваниеТипа", BindingFlags.Static | BindingFlags.NonPublic);
        foreach (var value in Enum.GetValues(typeof(TextureImporterType)))
        {
            string name = label.Invoke(null, new[] { value }) as string;
            if (string.IsNullOrWhiteSpace(name)) throw new Exception("Missing texture type label: " + value);
        }
        foreach (var value in new[] { TextureImporterType.Default, TextureImporterType.Sprite, TextureImporterType.NormalMap })
            if ((string)label.Invoke(null, new object[] { value }) == value.ToString())
                throw new Exception("Untranslated common type: " + value);
        Debug.Log("RUNITY_STAGE066_TEXTURE_PRESENTATION_PASS");
    }
}
#endif
