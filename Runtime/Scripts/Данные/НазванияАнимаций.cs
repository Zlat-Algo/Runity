using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Русские и исходные имена встроенных клипов Runity.</summary>
public static class НазванияАнимаций
{
    [Serializable] sealed class Запись { public string old; public string name; public string guid; }
    [Serializable] sealed class Каталог { public Запись[] entries; }
    static Dictionary<string, string> русские, исходные;

    static void Загрузить()
    {
        if (русские != null) return;
        русские = new Dictionary<string, string>(StringComparer.Ordinal);
        исходные = new Dictionary<string, string>(StringComparer.Ordinal);
        TextAsset asset = Resources.Load<TextAsset>("Runity/НазванияАнимаций");
        if (asset == null) return;
        Каталог каталог = JsonUtility.FromJson<Каталог>(asset.text);
        if (каталог?.entries == null) return;
        foreach (Запись запись in каталог.entries)
        {
            русские[запись.old] = запись.name;
            исходные[запись.name] = запись.old;
        }
    }

    /// <summary>Возвращает русское имя встроенного клипа или исходную строку для неизвестного имени.</summary>
    public static string РусскоеИмя(string имя)
    {
        if (string.IsNullOrEmpty(имя)) return имя;
        Загрузить();
        return русские.TryGetValue(имя, out string перевод) ? перевод : имя;
    }

    /// <summary>Возвращает прежнее имя встроенного клипа для совместимости со старым поиском.</summary>
    public static string ИсходноеИмя(string имя)
    {
        if (string.IsNullOrEmpty(имя)) return имя;
        Загрузить();
        return исходные.TryGetValue(имя, out string старое) ? старое : имя;
    }
}
