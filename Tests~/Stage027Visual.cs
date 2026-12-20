#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Запуск в отдельном проекте с графическим устройством.
public sealed class Stage027Visual : EditorWindow
{
    static Stage027Visual host;
    static int phase;
    static double deadline, ready;
    static string folder;
    static GameObject stage;
    static Ткань cloth;
    static Camera camera;
    static UniversalRenderPipelineAsset pipeline;
    static UniversalRendererData rendererData;
    static RenderPipelineAsset previousPipeline, previousQuality;
    static Editor inspector;
    static RenderTexture ui;
    static bool captured, failed;
    static Color32[] first;

    public static void Run()
    {
        folder = Environment.GetEnvironmentVariable("RUNITY_STAGE027_VISUAL");
        if (!Application.isBatchMode || !Application.dataPath.Contains("/RunityTemp/") || string.IsNullOrEmpty(folder))
            throw new Exception("Нужны проверочный проект и RUNITY_STAGE027_VISUAL.");
        Directory.CreateDirectory(folder);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        previousPipeline = GraphicsSettings.defaultRenderPipeline;
        previousQuality = QualitySettings.renderPipeline;
        rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
        pipeline = UniversalRenderPipelineAsset.Create(rendererData);
        GraphicsSettings.defaultRenderPipeline = pipeline; QualitySettings.renderPipeline = pipeline;
        stage = new GameObject("Проверка предпросмотра");
        var flag = new GameObject("Флаг"); flag.transform.SetParent(stage.transform); flag.transform.localPosition = Vector3.left * 2;
        cloth = flag.AddComponent<Ткань>();
        var sail = new GameObject("Парус"); sail.transform.SetParent(stage.transform); sail.transform.localPosition = Vector3.right * 2;
        sail.AddComponent<Ткань>().вид = ВидТкани.Парус;
        camera = new GameObject("Камера").AddComponent<Camera>();
        camera.transform.position = new Vector3(0, 1, -12); camera.transform.LookAt(Vector3.zero);
        camera.orthographic = true; camera.orthographicSize = 3.2f;
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.15f, .22f, .3f);
        var light = new GameObject("Свет").AddComponent<Light>(); light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(25, -30, 0); light.intensity = 1.1f;
        Type manager = typeof(Ткань).Assembly.GetType("ПредпросмотрТкани");
        manager.GetField("следующаяПроверка", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, 0d);
        manager.GetMethod("Обновить", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        inspector = Editor.CreateEditor(cloth);
        SessionState.SetBool("Runity.Прочее.Ткань", true);
        host = CreateInstance<Stage027Visual>();
        host.position = new Rect(50, 50, 700, 850);
        ui = new RenderTexture(700, 850, 24); ui.Create();
        host.ShowUtility();
        phase = 0; deadline = EditorApplication.timeSinceStartup + 90; ready = EditorApplication.timeSinceStartup + 2;
        EditorApplication.update += Tick;
    }

    static Color32[] Capture(string name)
    {
        var tex = new RenderTexture(1000, 560, 24); tex.Create();
        var pixels = new Texture2D(1000, 560, TextureFormat.RGBA32, false);
        var previous = RenderTexture.active;
        try
        {
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = tex };
            if (!RenderPipeline.SupportsRenderRequest(camera, request)) throw new Exception("URP не поддерживает рендер.");
            RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture.active = tex; pixels.ReadPixels(new Rect(0, 0, 1000, 560), 0, 0); pixels.Apply();
            Color32[] data = pixels.GetPixels32(); int changed = 0; Color32 first = data[0];
            foreach (Color32 c in data)
                if (Math.Abs(c.r - first.r) + Math.Abs(c.g - first.g) + Math.Abs(c.b - first.b) > 25) changed++;
            if (changed < 5000) throw new Exception("Пустой предпросмотр ткани.");
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), pixels.EncodeToPNG());
            return data;
        }
        finally { RenderTexture.active = previous; Object.DestroyImmediate(pixels); tex.Release(); Object.DestroyImmediate(tex); }
    }

    static void Tick()
    {
        if (failed || host == null || EditorApplication.timeSinceStartup > deadline) { Finish(1); return; }
        if (EditorApplication.timeSinceStartup < ready) return;
        try
        {
            if (phase == 0) { first = Capture("cloth-edit"); phase++; ready = EditorApplication.timeSinceStartup + .5; return; }
            if (phase == 1)
            {
                cloth.вид = ВидТкани.Парус;
                Type manager = typeof(Ткань).Assembly.GetType("ПредпросмотрТкани");
                manager.GetField("следующаяПроверка", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, 0d);
                manager.GetMethod("Обновить", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
                Color32[] second = Capture("cloth-edit-sail");
                int changed = 0;
                for (int i = 0; i < first.Length; i++)
                    if (Math.Abs(first[i].r - second[i].r) + Math.Abs(first[i].g - second[i].g) +
                        Math.Abs(first[i].b - second[i].b) > 25) changed++;
                if (changed < 500) throw new Exception("Форма предпросмотра не обновилась.");
                phase++; return;
            }
            if (captured) { Debug.Log("RUNITY_STAGE027_VISUAL_PASS"); Finish(0); return; }
            host.Repaint();
        }
        catch (Exception e) { Debug.LogException(e); Finish(1); }
    }

    void OnGUI()
    {
        if (phase != 2 || inspector == null) return;
        bool repaint = Event.current.type == EventType.Repaint;
        var previous = RenderTexture.active;
        try
        {
            if (repaint) { RenderTexture.active = ui; GL.Clear(true, true, new Color(.22f, .22f, .22f)); }
            inspector.OnInspectorGUI();
            if (!repaint) return;
            FieldInfo fields = null;
            for (Type t = inspector.GetType(); t != null && fields == null; t = t.BaseType)
                fields = t.GetField("отрисованныеПоля", BindingFlags.Instance | BindingFlags.NonPublic);
            var drawn = (System.Collections.Generic.HashSet<string>)fields.GetValue(inspector);
            foreach (string field in new[] { "_вид", "_гибкость", "_затухание", "_свобода", "_тяжесть", "_считатьВнеКадра", "_капсулы", "_сферы" })
                if (!drawn.Contains(field)) throw new Exception("Не показано поле " + field);
            var pixels = new Texture2D(700, 850, TextureFormat.RGBA32, false);
            try
            {
                pixels.ReadPixels(new Rect(0, 0, 700, 850), 0, 0); pixels.Apply();
                File.WriteAllBytes(Path.Combine(folder, "cloth-inspector.png"), pixels.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(pixels); }
            captured = true;
        }
        catch (Exception e) { failed = true; Debug.LogException(e); }
        finally { RenderTexture.active = previous; }
    }

    static void Finish(int code)
    {
        EditorApplication.update -= Tick;
        GraphicsSettings.defaultRenderPipeline = previousPipeline; QualitySettings.renderPipeline = previousQuality;
        Type manager = typeof(Ткань).Assembly.GetType("ПредпросмотрТкани");
        manager.GetMethod("Очистить", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        if (host != null) host.Close();
        if (inspector != null) Object.DestroyImmediate(inspector);
        if (stage != null) Object.DestroyImmediate(stage);
        if (camera != null) Object.DestroyImmediate(camera.gameObject);
        if (pipeline != null) Object.DestroyImmediate(pipeline);
        if (rendererData != null) Object.DestroyImmediate(rendererData);
        if (ui != null) { ui.Release(); Object.DestroyImmediate(ui); }
        EditorApplication.Exit(code);
    }
}
#endif
