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
    {
#if UNITY_EDITOR
        return Вещь.ВсеВещиПроекта().FirstOrDefault(вещь => вещь.name == имя);
#else
        КаталогВещей источник = Получить();
        return источник == null ? null : Array.Find(источник._вещи,
            запись => запись.вещь != null && запись.вещь.учитывается && запись.вещь.name == имя).вещь;
#endif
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

    [MenuItem("Runity/Обновить каталог вещей")]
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
