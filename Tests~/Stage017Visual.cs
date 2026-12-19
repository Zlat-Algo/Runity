#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Запускайте в отдельном проекте Unity с графическим устройством.
public sealed class Stage017Visual : EditorWindow
{
    static Stage017Visual host;
    static double deadline;
    static int page;
    static string folder;
    Editor inspectorWater, inspectorWind;
    РедакторКартинок image;
    RenderTexture targetTexture;
    GameObject water, wind;
    bool captured;

    public static void Run()
    {
        if (!Application.isBatchMode || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RUNITY_CHECK_OUTPUT")))
            throw new InvalidOperationException("Укажите папку результатов в RUNITY_CHECK_OUTPUT.");
        folder = Environment.GetEnvironmentVariable("RUNITY_CHECK_OUTPUT");
        Directory.CreateDirectory(folder);
        host = CreateInstance<Stage017Visual>();
        host.titleContent = new GUIContent("Проверка Runity");
        host.position = new Rect(100, 100, 620, 460);
        host.ShowUtility();
        host.water = new GameObject("Вода");
        host.water.AddComponent<BoxCollider>().isTrigger = true;
        var water = host.water.AddComponent<Вода>();
        water.режимПереноса = РежимПереносаВоды.НезависимоеНаправление;
        water.скоростьПереноса = 2;
        host.inspectorWater = Editor.CreateEditor(water);
        host.wind = new GameObject("Ветер");
        host.inspectorWind = Editor.CreateEditor(host.wind.AddComponent<Ветер>());
        host.image = CreateInstance<РедакторКартинок>();
        host.image.position = new Rect(100, 100, 620, 460);
        host.image.Новая(32, 32);
        host.targetTexture = new RenderTexture(620, 460, 24);
        host.targetTexture.Create();
        page = 0;
        deadline = EditorApplication.timeSinceStartup + 30;
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        if (host == null || EditorApplication.timeSinceStartup > deadline)
        {
            Debug.LogError("Не удалось получить графические кадры инспекторов.");
            Finish(2);
            return;
        }
        if (host.captured)
        {
            host.captured = false;
            if (++page == 3) { Debug.Log("RUNITY_STAGE017_VISUAL_CAPTURED"); Finish(0); return; }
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
        if (targetTexture == null || inspectorWater == null || inspectorWind == null || image == null) return;
        bool repaint = Event.current.type == EventType.Repaint;
        RenderTexture previous = RenderTexture.active;
        try
        {
            if (repaint)
            {
                RenderTexture.active = targetTexture;
                GL.Clear(true, true, new Color(.22f, .22f, .22f));
            }
            if (page == 0) inspectorWater.OnInspectorGUI();
            else if (page == 1) inspectorWind.OnInspectorGUI();
            else typeof(РедакторКартинок).GetMethod("OnGUI", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(image, null);
            if (!repaint) return;
            Texture2D pixels = new Texture2D(620, 460, TextureFormat.RGBA32, false);
            try
            {
                pixels.ReadPixels(new Rect(0, 0, 620, 460), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(Path.Combine(folder, new[] { "water.png", "wind.png", "image-editor.png" }[page]), pixels.EncodeToPNG());
            }
            finally { DestroyImmediate(pixels); }
            captured = true;
        }
        catch (Exception e) { Debug.LogException(e); }
        finally { RenderTexture.active = previous; }
    }

    void OnDestroy()
    {
        if (inspectorWater != null) DestroyImmediate(inspectorWater);
        if (inspectorWind != null) DestroyImmediate(inspectorWind);
        if (image != null) DestroyImmediate(image);
        if (water != null) DestroyImmediate(water);
        if (wind != null) DestroyImmediate(wind);
        if (targetTexture != null) { targetTexture.Release(); DestroyImmediate(targetTexture); }
    }
}
#endif
