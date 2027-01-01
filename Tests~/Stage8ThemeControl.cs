#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class Stage8ThemeControl
{
    static string Backup()
    {
        if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"))
            throw new InvalidOperationException("Use an isolated batch project.");
        return Path.Combine(Directory.GetParent(Application.dataPath).FullName, "stage8-theme-backup.txt");
    }

    public static void Light()
    {
        string path = Backup();
        if (File.Exists(path)) throw new InvalidOperationException("Restore previous theme first.");
        File.WriteAllText(path, (EditorPrefs.HasKey("UserSkin") ? "1" : "0") + ":" + EditorPrefs.GetInt("UserSkin", 0));
        EditorPrefs.SetInt("UserSkin", 0);
    }

    public static void Restore()
    {
        string path = Backup();
        string[] saved = File.ReadAllText(path).Split(':');
        if (saved.Length != 2 || !int.TryParse(saved[1], out int value)) throw new InvalidOperationException("Invalid backup.");
        if (saved[0] == "1") EditorPrefs.SetInt("UserSkin", value);
        else EditorPrefs.DeleteKey("UserSkin");
        File.Delete(path);
    }
}
#endif
