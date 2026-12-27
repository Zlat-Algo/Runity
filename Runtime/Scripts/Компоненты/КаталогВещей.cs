using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
#endif

internal sealed class КаталогВещей : ScriptableObject
{
    const string ИмяРесурса = "Runity/Каталог вещей";

    [Serializable]
    struct Запись
    {
        public string номер;
        public Вещь вещь;
    }

    [SerializeField] Запись[] _вещи = Array.Empty<Запись>();

    static КаталогВещей каталог;
    static bool загружен;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Сбросить()
    {
        каталог = null;
        загружен = false;
    }

    static КаталогВещей Получить()
    {
        if (!загружен)
        {
            каталог = Resources.Load<КаталогВещей>(ИмяРесурса);
            загружен = true;
        }

        return каталог;
    }

    internal static Вещь ПоИмени(string имя)
        => ПоИмени(имя, out _);

    // Название может совпадать у разных ассетов. В таком случае выбор по имени невозможен.
    internal static Вещь ПоИмени(string имя, out bool неоднозначно)
    {
        неоднозначно = false;
        if (string.IsNullOrEmpty(имя)) return null;
        Вещь найденная = null;
        bool Найти(Вещь вещь)
        {
            if (вещь == null || !вещь.учитывается || вещь.name != имя) return false;
            if (найденная != null && найденная != вещь) return true;
            найденная = вещь;
            return false;
        }

#if UNITY_EDITOR
        foreach (Вещь вещь in Вещь.ВсеВещиПроекта())
            if (Найти(вещь)) { неоднозначно = true; return null; }
#else
        КаталогВещей источник = Получить();
        if (источник != null)
            foreach (Запись запись in источник._вещи)
                if (Найти(запись.вещь)) { неоднозначно = true; return null; }
#endif
        foreach (Вещь вещь in Resources.FindObjectsOfTypeAll<Вещь>())
            if (Найти(вещь)) { неоднозначно = true; return null; }
        return найденная;
    }

    internal static string Номер(Вещь вещь)
    {
        if (вещь == null) return "";
#if UNITY_EDITOR
        return НомерАссета(вещь);
#else
        КаталогВещей источник = Получить();
        return источник == null ? "" : Array.Find(источник._вещи, запись => запись.вещь == вещь).номер ?? "";
#endif
    }

    internal static Вещь ПоНомеру(string номер)
    {
        if (string.IsNullOrEmpty(номер)) return null;
#if UNITY_EDITOR
        int разделитель = номер.IndexOf(':');
        if (разделитель < 0) return null;
        string путь = AssetDatabase.GUIDToAssetPath(номер.Substring(0, разделитель));
        return string.IsNullOrEmpty(путь) ? null : AssetDatabase.LoadAllAssetsAtPath(путь)
            .OfType<Вещь>().FirstOrDefault(вещь => НомерАссета(вещь) == номер);
#else
        КаталогВещей источник = Получить();
        return источник == null ? null : Array.Find(источник._вещи, запись => запись.номер == номер).вещь;
#endif
    }

#if UNITY_EDITOR
    static string НомерАссета(Вещь вещь) =>
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(вещь, out string guid, out long id) ? $"{guid}:{id}" : "";

    [MenuItem("Runity/Проект/Обновить каталог вещей", false, 303)]
    public static void Обновить()
    {
        const string папкаРесурсов = "Assets/Resources";
        const string папка = папкаРесурсов + "/Runity";
        const string путь = папкаРесурсов + "/" + ИмяРесурса + ".asset";

        List<Запись> вещи = new List<Запись>();
        foreach (string guid in AssetDatabase.FindAssets("t:Вещь"))
        {
            foreach (Вещь вещь in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(guid)).OfType<Вещь>())
            {
                string номер = НомерАссета(вещь);
                if (!string.IsNullOrEmpty(номер)) вещи.Add(new Запись { номер = номер, вещь = вещь });
            }
        }

        вещи.Sort((а, б) => StringComparer.Ordinal.Compare(а.номер, б.номер));
        КаталогВещей результат = AssetDatabase.LoadAssetAtPath<КаталогВещей>(путь);
        if (результат == null)
        {
            if (вещи.Count == 0) return;
            if (!AssetDatabase.IsValidFolder(папкаРесурсов)) AssetDatabase.CreateFolder("Assets", "Resources");
            if (!AssetDatabase.IsValidFolder(папка)) AssetDatabase.CreateFolder(папкаРесурсов, "Runity");
            результат = CreateInstance<КаталогВещей>();
            результат._вещи = вещи.ToArray();
            AssetDatabase.CreateAsset(результат, путь);
        }
        else if (!результат._вещи.SequenceEqual(вещи))
        {
            результат._вещи = вещи.ToArray();
            EditorUtility.SetDirty(результат);
        }

        AssetDatabase.SaveAssetIfDirty(результат);
    }
#endif
}

#if UNITY_EDITOR
internal sealed class КаталогВещейПередСборкой : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report) => КаталогВещей.Обновить();
}
#endif
