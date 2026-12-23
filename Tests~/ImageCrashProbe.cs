#if UNITY_EDITOR
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

// Только для специально созданного проекта с маркером .runity-image-test-project.
// Запустите Crash, InterruptRecoveryBefore, InterruptRecoveryAfter и Verify
// отдельными процессами Unity. Первые три процесса намеренно завершаются аварийно.
public static class ImageCrashProbe
{
    const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
    const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    const string Folder = "Assets/__RunityImageCrashProbe";
    const string Png = Folder + "/Atlas.png", Asset = Folder + "/Walk.asset", Prefab = Folder + "/Reference.prefab";
    static readonly string[] Files = { Png, Png + ".meta", Asset, Asset + ".meta", Prefab, Prefab + ".meta" };

    [Serializable] sealed class SpriteInfo
    {
        public string guid;
        public long id;
        public Rect rect;
        public Vector2 pivot;
        public Vector4 border;
    }

    static string Guard()
    {
        string root = Directory.GetParent(Application.dataPath).FullName;
        string marker = Path.Combine(root, ".runity-image-test-project");
        if (!Application.isBatchMode || Environment.GetEnvironmentVariable("RUNITY_IMAGE_CRASH_PROBE") != "1" ||
            !root.Replace('\\', '/').StartsWith("D:/UnityProject/RunityTemp/", StringComparison.OrdinalIgnoreCase) ||
            !File.Exists(marker) || File.ReadAllText(marker).Trim() != "Runity128ImageProbe")
            throw new InvalidOperationException("Нужен изолированный проект проверки с маркером и RUNITY_IMAGE_CRASH_PROBE=1.");
        return root;
    }

    static string Probe(string root) => Path.Combine(root, "Library", "RunityImageCrashProbe");
    static object Call(РедакторКартинок window, string name, params object[] args) =>
        (typeof(РедакторКартинок).GetMethod(name, Instance) ?? throw new MissingMethodException(name)).Invoke(window, args);

    static void DurableText(string path, string value)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(value);
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        stream.Write(bytes, 0, bytes.Length);
        stream.Flush(true);
    }

    static FieldInfo Fault() => typeof(РедакторКартинок).GetField("ТочкаОтказаСохранения", Static)
        ?? throw new MissingFieldException("ТочкаОтказаСохранения");

    static void KillAt(string root, string stage, string marker)
    {
        Fault().SetValue(null, (Action<string>)(point =>
        {
            if (point != stage) return;
            DurableText(Path.Combine(Probe(root), marker), point);
            Process.GetCurrentProcess().Kill();
        }));
    }

    static SpriteInfo Describe(Sprite sprite)
    {
        if (sprite == null || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out string guid, out long id))
            throw new IOException("Спрайт или его постоянный ID отсутствует.");
        return new SpriteInfo { guid = guid, id = id, rect = sprite.rect, pivot = sprite.pivot, border = sprite.border };
    }

    public static void Crash()
    {
        string root = Guard(), probe = Probe(root);
        if (Directory.Exists(probe) || Directory.Exists(Path.Combine(root, Folder)) ||
            File.Exists(Path.Combine(root, Folder + ".meta")) || AssetDatabase.LoadMainAssetAtPath(Folder) != null)
            throw new IOException("Каталог проверки уже существует. Проверьте его перед повторным запуском.");
        Directory.CreateDirectory(probe);
        string folderGuid = AssetDatabase.CreateFolder("Assets", "__RunityImageCrashProbe");
        if (string.IsNullOrEmpty(folderGuid)) throw new IOException("Не удалось создать каталог проверки.");
        DurableText(Path.Combine(probe, "folder-guid.txt"), folderGuid);
        var window = ScriptableObject.CreateInstance<РедакторКартинок>();
        Call(window, "НачатьЧерновуюАнимацию", 8, 8, null, 64f);
        if (!(bool)Call(window, "СохранитьПодготовленные", Png, Asset, false))
            throw new IOException("Не удалось создать исходные ассеты.");
        var animation = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(Asset);
        var sprite = animation.кадры[0].спрайт;
        var go = new GameObject("Reference");
        go.AddComponent<SpriteRenderer>().sprite = sprite;
        PrefabUtility.SaveAsPrefabAsset(go, Prefab);
        Object.DestroyImmediate(go);
        foreach (string file in Files)
            File.Copy(Path.Combine(root, file), Path.Combine(probe, Path.GetFileName(file) + ".before"));
        DurableText(Path.Combine(probe, "sprite.json"), JsonUtility.ToJson(Describe(sprite)));
        Call(window, "ДобавитьПустойЧерновик");
        Fault().SetValue(null, (Action<string>)(stage =>
        {
            if (stage != "после-атласа") return;
            if (File.ReadAllBytes(Path.Combine(root, Png)).SequenceEqual(File.ReadAllBytes(Path.Combine(probe, "Atlas.png.before"))) ||
                !File.ReadAllBytes(Path.Combine(root, Asset)).SequenceEqual(File.ReadAllBytes(Path.Combine(probe, "Walk.asset.before"))))
                throw new IOException("Точка отказа не соответствует ожидаемому состоянию.");
            DurableText(Path.Combine(probe, "crash-point.txt"), stage);
            Process.GetCurrentProcess().Kill();
        }));
        Call(window, "СохранитьПодготовленные", Png, null, false);
        throw new Exception("Процесс не был остановлен в точке отказа.");
    }

    static string Recover()
    {
        var method = typeof(РедакторКартинок).GetMethod("ВосстановитьТранзакцииИзображений", Static)
            ?? throw new MissingMethodException("ВосстановитьТранзакцииИзображений");
        return (string)method.Invoke(null, Array.Empty<object>());
    }

    static void Interrupt(string stage, string marker)
    {
        string root = Guard(), probe = Probe(root);
        if (!File.Exists(Path.Combine(probe, "crash-point.txt"))) throw new IOException("Аварийная точка отсутствует.");
        KillAt(root, stage, marker);
        try { Recover(); }
        finally { Fault().SetValue(null, null); }
        throw new Exception("Восстановление не достигло точки " + stage);
    }

    public static void InterruptRecoveryBefore() => Interrupt("перед-восстановлением", "recovery-before.txt");
    public static void InterruptRecoveryAfter() => Interrupt("после-восстановления", "recovery-after.txt");

    public static void Verify()
    {
        string root = Guard(), probe = Probe(root);
        if (!File.Exists(Path.Combine(probe, "crash-point.txt")) ||
            !File.Exists(Path.Combine(probe, "recovery-before.txt")) ||
            !File.Exists(Path.Combine(probe, "recovery-after.txt")))
            throw new IOException("Не все аварийные точки достигнуты.");
        string first = Recover(), second = Recover();
        if (!string.IsNullOrEmpty(first) || !string.IsNullOrEmpty(second))
            throw new IOException("Восстановление оставило конфликт: " + first + " " + second);
        foreach (string file in Files)
        {
            string before = Path.Combine(probe, Path.GetFileName(file) + ".before");
            if (!File.Exists(Path.Combine(root, file)) ||
                !File.ReadAllBytes(Path.Combine(root, file)).SequenceEqual(File.ReadAllBytes(before)))
                throw new IOException("Не восстановлен файл " + file);
        }
        var expected = JsonUtility.FromJson<SpriteInfo>(File.ReadAllText(Path.Combine(probe, "sprite.json")));
        var animation = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(Asset);
        var actual = Describe(animation.кадры[0].спрайт);
        var reference = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab).GetComponent<SpriteRenderer>().sprite;
        if (animation.кадры.Count != 1 || actual.guid != expected.guid || actual.id != expected.id ||
            actual.rect != expected.rect || actual.pivot != expected.pivot || actual.border != expected.border ||
            reference != animation.кадры[0].спрайт)
            throw new IOException("Нарушены геометрия, ID или ссылки.");
        Debug.Log("RUNITY_IMAGE_CRASH_RECOVERY_PASSED");
        string guid = File.ReadAllText(Path.Combine(probe, "folder-guid.txt"));
        if (AssetDatabase.GUIDToAssetPath(guid) != Folder || !AssetDatabase.DeleteAsset(Folder))
            throw new IOException("Не удалось удалить каталог проверки по сохранённому GUID.");
        Directory.Delete(probe, true);
        EditorApplication.Exit(0);
    }
}
#endif
