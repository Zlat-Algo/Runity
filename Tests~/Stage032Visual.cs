#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public sealed class Stage032Visual : EditorWindow
{
    static Stage032Visual host;
    static int page;
    static double deadline;
    static string folder;
    static readonly int[] widths = { 620, 1000, 1600 };
    static readonly int[] heights = { 520, 700, 780 };
    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    РедакторКартинок image;
    КадроваяАнимация animation;
    RenderTexture targetTexture;
    bool captured, failed;
    static T Get<T>(object o, string name) => (T)o.GetType().GetField(name, Hidden).GetValue(o);
    static void Set(object o, string name, object value) => o.GetType().GetField(name, Hidden).SetValue(o, value);
    static void Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Hidden).Invoke(o, args);

    public static void Run()
    {
        folder = Environment.GetEnvironmentVariable("RUNITY_CHECK_OUTPUT");
        if (!Application.isBatchMode || string.IsNullOrEmpty(folder)) throw new InvalidOperationException("Укажите RUNITY_CHECK_OUTPUT.");
        Directory.CreateDirectory(folder);
        host = CreateInstance<Stage032Visual>();
        host.titleContent = new GUIContent("Проверка редактора Runity");
        host.image = CreateInstance<РедакторКартинок>();
        host.image.Новая(32, 32);
        host.animation = CreateInstance<КадроваяАнимация>();
        Set(host.image, "целевойАссет", host.animation);
        var pixels = Get<Color32[]>(host.image, "пиксели");
        for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
        {
            Color32 c = new Color32(43, 69, 107, 255);
            if (y > 20) c = new Color32(61, 91, 136, 255);
            if ((x - 23) * (x - 23) + (y - 24) * (y - 24) < 21) c = new Color32(255, 199, 93, 255);
            if (y < 9 + Mathf.Abs(x - 10) / 2) c = new Color32(41, 93, 100, 255);
            if (y < 5 + (x % 8) / 3) c = new Color32(65, 133, 99, 255);
            pixels[y * 32 + x] = c;
        }
        Call(host.image, "ДобавитьСлой", false);
        pixels = Get<Color32[]>(host.image, "пиксели");
        for (int x = 3; x < 14; x++) pixels[8 * 32 + x] = new Color32(153, 196, 151, 255);
        Call(host.image, "ДобавитьКадр");
        Call(host.image, "ДобавитьКадр");
        Set(host.image, "основной", new Color(1, .72f, .30f));
        Set(host.image, "панельОткрыта", true);
        page = 0; deadline = EditorApplication.timeSinceStartup + 120;
        host.Configure(); host.ShowUtility();
        EditorApplication.update += Tick;
    }
    void Configure()
    {
        int width = widths[page], height = heights[page];
        minSize = new Vector2(width, height); maxSize = new Vector2(width, height);
        position = new Rect(30, 30, width, height);
        image.position = new Rect(30, 30, width, height);
        object settings = Get<object>(image, "рабочие");
        var type = settings.GetType();
        foreach (string flag in new[] { "подписи", "инструменты", "цвета", "просмотр", "шкала" }) type.GetField(flag).SetValue(settings, true);
        foreach (string flag in new[] { "свернутыЦвета", "свернутПросмотр", "свернутаШкала" }) type.GetField(flag).SetValue(settings, false);
        type.GetField("вкладка").SetValue(settings, 2);
        type.GetField("ширинаПанели").SetValue(settings, page == 2 ? 300f : 240f);
        type.GetField("высотаЦветов").SetValue(settings, page == 2 ? 370f : 270f);
        type.GetField("высотаШкалы").SetValue(settings, page == 2 ? 225f : 180f);
        Set(image, "показыватьПредпросмотр", true); Set(image, "панельОткрыта", true);
        Set(image, "повторПросмотра", page == 2);
        Set(image, "повторКартинки", page == 2 ? ПовторКартинки.ПоXY : ПовторКартинки.Нет);
        Call(image, "ВписатьВОкно"); Set(image, "нужноОбновитьХолст", true);
        if (targetTexture != null) { targetTexture.Release(); DestroyImmediate(targetTexture); }
        targetTexture = new RenderTexture(width, height, 24); targetTexture.Create();
    }
    static void Tick()
    {
        if (host == null || host.failed || EditorApplication.timeSinceStartup > deadline)
        { Debug.LogError("Stage032: визуальная проверка не завершена."); Finish(1); return; }
        if (host.captured)
        {
            host.captured = false;
            if (++page == widths.Length) { Debug.Log("RUNITY_STAGE032_VISUAL_CAPTURED"); Finish(0); return; }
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
            GUILayout.BeginArea(new Rect(0, 0, widths[page], heights[page]));
            try { Call(image, "OnGUI"); }
            finally { GUILayout.EndArea(); }
            if (!repaint) return;
            var pixels = new Texture2D(widths[page], heights[page], TextureFormat.RGBA32, false);
            try
            {
                pixels.ReadPixels(new Rect(0, 0, widths[page], heights[page]), 0, 0); pixels.Apply();
                File.WriteAllBytes(Path.Combine(folder, "width-" + widths[page] + ".png"), pixels.EncodeToPNG());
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
        if (animation != null) DestroyImmediate(animation);
        if (targetTexture != null) { targetTexture.Release(); DestroyImmediate(targetTexture); }
    }
}
#endif
