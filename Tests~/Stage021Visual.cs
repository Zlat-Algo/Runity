#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// Графический запуск Unity в отдельном проверочном проекте.
public sealed class Stage021Visual : EditorWindow
{
    static Stage021Visual host;
    static int page;
    static double deadline;
    static string folder;
    static readonly int[] widths = { 620, 1000, 1000 };
    РедакторКартинок image;
    RenderTexture targetTexture;
    bool captured, failed;
    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    static void Set(object o, string name, object value) => o.GetType().GetField(name, Hidden).SetValue(o, value);
    static T Get<T>(object o, string name) => (T)o.GetType().GetField(name, Hidden).GetValue(o);
    static void Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Hidden).Invoke(o, args);

    public static void Run()
    {
        folder = Environment.GetEnvironmentVariable("RUNITY_CHECK_OUTPUT");
        if (!Application.isBatchMode || string.IsNullOrEmpty(folder)) throw new InvalidOperationException("Укажите RUNITY_CHECK_OUTPUT.");
        Directory.CreateDirectory(folder);
        host = CreateInstance<Stage021Visual>();
        host.titleContent = new GUIContent("Проверка редактора");
        host.image = CreateInstance<РедакторКартинок>();
        host.image.Новая(32, 32);
        var pixels = Get<Color32[]>(host.image, "пиксели");
        for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
            if ((x - 16) * (x - 16) + (y - 16) * (y - 16) < 180)
                pixels[y * 32 + x] = new Color32((byte)(x * 7), (byte)(y * 7), 180, 255);
        Call(host.image, "ДобавитьСлой", false);
        pixels = Get<Color32[]>(host.image, "пиксели");
        for (int x = 5; x < 27; x++) pixels[16 * 32 + x] = new Color32(255, 220, 60, 255);
        Call(host.image, "ДобавитьКадр");
        page = 0; deadline = EditorApplication.timeSinceStartup + 60;
        host.Configure(); host.ShowUtility();
        EditorApplication.update += Tick;
    }

    void Configure()
    {
        int width = widths[page];
        position = new Rect(50, 50, width, 460);
        image.position = new Rect(50, 50, width, 460);
        Set(image, "областьХолста", new Rect());
        Set(image, "повторКартинки", page == 2 ? ПовторКартинки.ПоXY : ПовторКартинки.Нет);
        Set(image, "режимКартинки", page == 2 ? РежимРедактораИзображений.Нормали : РежимРедактораИзображений.Цвет);
        Set(image, "просмотрНормалейИзВысот", page == 2);
        Set(image, "показыватьПредпросмотр", page == 1);
        Call(image, "ВписатьВОкно");
        Set(image, "нужноОбновитьХолст", true);
        if (targetTexture != null) { targetTexture.Release(); DestroyImmediate(targetTexture); }
        targetTexture = new RenderTexture(width, 460, 24); targetTexture.Create();
    }

    static void Tick()
    {
        if (host == null || EditorApplication.timeSinceStartup > deadline)
        { Debug.LogError("Тайм-аут визуальной проверки."); Finish(1); return; }
        if (host.failed) { Finish(1); return; }
        if (host.captured)
        {
            host.captured = false;
            if (++page == widths.Length) { Debug.Log("RUNITY_STAGE021_VISUAL_CAPTURED"); Finish(0); return; }
            host.Configure();
        }
        host.Repaint();
    }

    static void Finish(int code)
    {
        EditorApplication.update -= Tick;
        if (host != null) host.Close();
        EditorApplication.Exit(code);
    }

    void OnGUI()
    {
        if (image == null || targetTexture == null) return;
        bool repaint = Event.current.type == EventType.Repaint;
        var previous = RenderTexture.active;
        try
        {
            if (repaint) { RenderTexture.active = targetTexture; GL.Clear(true, true, new Color(.22f, .22f, .22f)); }
            GUILayout.BeginArea(new Rect(0, 0, widths[page], 460));
            try { Call(image, "OnGUI"); }
            finally { GUILayout.EndArea(); }
            if (!repaint) return;
            var pixels = new Texture2D(widths[page], 460, TextureFormat.RGBA32, false);
            try
            {
                pixels.ReadPixels(new Rect(0, 0, widths[page], 460), 0, 0); pixels.Apply();
                File.WriteAllBytes(Path.Combine(folder, new[] { "narrow.png", "wide.png", "normal-tiles.png" }[page]), pixels.EncodeToPNG());
            }
            finally { DestroyImmediate(pixels); }
            captured = true;
        }
        catch (Exception e) { failed = true; Debug.LogException(e); }
        finally { RenderTexture.active = previous; }
    }

    void OnDestroy()
    {
        if (image != null) DestroyImmediate(image);
        if (targetTexture != null) { targetTexture.Release(); DestroyImmediate(targetTexture); }
    }
}
#endif
