#if UNITY_EDITOR
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

// Запускать только в отдельном проверочном проекте. Crash завершает процесс Unity.
// Для обеих фаз требуется RUNITY_IMAGE_CRASH_PROBE=1. Verify запускается после Crash
// отдельным процессом Unity в том же проекте и проверяет состояние файлов.
public static class ImageCrashProbe
{
    const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
    const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;

    static string Guard()
    {
        string data = Application.dataPath.Replace('\\', '/');
        if (!Application.isBatchMode || Environment.GetEnvironmentVariable("RUNITY_IMAGE_CRASH_PROBE") != "1" ||
            !data.StartsWith("D:/UnityProject/RunityTemp/", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Нужен изолированный проект в D:/UnityProject/RunityTemp и RUNITY_IMAGE_CRASH_PROBE=1.");
        return Directory.GetParent(Application.dataPath).FullName;
    }

    static object Call(РедакторКартинок window, string name, params object[] args) =>
        (typeof(РедакторКартинок).GetMethod(name, Instance) ?? throw new MissingMethodException(name)).Invoke(window, args);

    public static void Crash()
    {
        string root = Guard();
        string probe = Path.Combine(root, "Library", "RunityImageCrashProbe");
        const string folder = "Assets/__RunityImageCrashProbe";
        if (Directory.Exists(probe) || Directory.Exists(Path.Combine(root, folder)) ||
            File.Exists(Path.Combine(root, folder + ".meta")) || AssetDatabase.LoadMainAssetAtPath(folder) != null)
            throw new IOException("Каталог проверки уже существует. Проверьте его перед повторным запуском.");
        Directory.CreateDirectory(probe);
        string folderGuid = AssetDatabase.CreateFolder("Assets", "__RunityImageCrashProbe");
        if (string.IsNullOrEmpty(folderGuid)) throw new IOException("Не удалось создать каталог проверки.");
        File.WriteAllText(Path.Combine(probe, "folder-guid.txt"), folderGuid);
        string png = folder + "/Atlas.png", asset = folder + "/Walk.asset";
        var window = ScriptableObject.CreateInstance<РедакторКартинок>();
        Call(window, "НачатьЧерновуюАнимацию", 8, 8, null, 64f);
        if (!(bool)Call(window, "СохранитьПодготовленные", png, asset, false))
            throw new IOException("Не удалось создать исходные ассеты.");
        File.Copy(Path.Combine(root, png), Path.Combine(probe, "before.png"));
        File.Copy(Path.Combine(root, asset), Path.Combine(probe, "before.asset"));
        File.Copy(Path.Combine(root, png + ".meta"), Path.Combine(probe, "before.png.meta"));
        Call(window, "ДобавитьПустойЧерновик");
        var fault = typeof(РедакторКартинок).GetField("ТочкаОтказаСохранения", Static) ?? throw new MissingFieldException();
        fault.SetValue(null, (Action<string>)(stage =>
        {
            if (stage != "после-атласа") return;
            // Сигнал записывается только после реального изменения PNG, до записи анимации.
            if (File.ReadAllBytes(Path.Combine(root, png)).SequenceEqual(File.ReadAllBytes(Path.Combine(probe, "before.png"))) ||
                !File.ReadAllBytes(Path.Combine(root, asset)).SequenceEqual(File.ReadAllBytes(Path.Combine(probe, "before.asset"))))
                throw new IOException("Точка отказа не соответствует ожидаемому состоянию.");
            File.WriteAllText(Path.Combine(probe, "crash-point.txt"), stage);
            Process.GetCurrentProcess().Kill();
        }));
        Call(window, "СохранитьПодготовленные", png, null, false);
        throw new Exception("Процесс не был остановлен в точке отказа.");
    }

    public static void Verify()
    {
        string root = Guard();
        string probe = Path.Combine(root, "Library", "RunityImageCrashProbe");
        const string folder = "Assets/__RunityImageCrashProbe";
        string png = folder + "/Atlas.png", asset = folder + "/Walk.asset";
        if (!File.Exists(Path.Combine(probe, "crash-point.txt")) ||
            File.ReadAllText(Path.Combine(probe, "crash-point.txt")) != "после-атласа")
            throw new Exception("Аварийная точка не достигнута.");
        bool pngChanged = !File.ReadAllBytes(Path.Combine(root, png)).SequenceEqual(File.ReadAllBytes(Path.Combine(probe, "before.png")));
        bool assetUnchanged = File.ReadAllBytes(Path.Combine(root, asset)).SequenceEqual(File.ReadAllBytes(Path.Combine(probe, "before.asset")));
        bool metaChanged = !File.ReadAllBytes(Path.Combine(root, png + ".meta")).SequenceEqual(File.ReadAllBytes(Path.Combine(probe, "before.png.meta")));
        if (!pngChanged || !assetUnchanged || !metaChanged)
            throw new Exception("Ожидаемое промежуточное состояние файлов не обнаружено.");
        Debug.Log("RUNITY_IMAGE_CRASH_PARTIAL_SAVE_REPRODUCED: PNG и meta изменены, анимация осталась прежней.");
        string guid = File.ReadAllText(Path.Combine(probe, "folder-guid.txt"));
        if (AssetDatabase.GUIDToAssetPath(guid) != folder || !AssetDatabase.DeleteAsset(folder))
            throw new IOException("Не удалось удалить каталог проверки по сохранённому GUID.");
        Directory.Delete(probe, true);
    }
}
#endif
