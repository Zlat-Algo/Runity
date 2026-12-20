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

// Графический запуск в отдельном проверочном проекте. Выходной PNG задаётся RUNITY_STAGE028_IMAGE.
public sealed class Stage028Visual : РедакторАнимацийГуманоидов
{
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static Stage028Visual host;
    static GameObject model;
    static RenderTexture target;
    static string path;
    static double ready, deadline;
    static bool captured;
    static RenderPipelineAsset previousPipeline;
    static UniversalRenderPipelineAsset testPipeline;
    static bool urpRequested;
    static FieldInfo Field(string name) => typeof(РедакторАнимацийГуманоидов).GetField(name, Flags);
    static void Call(string name, params object[] args) => typeof(РедакторАнимацийГуманоидов).GetMethod(name, Flags).Invoke(host, args);

    public static void Run() => Start(false);
    public static void RunUrp() => Start(true);

    static void Start(bool useUrp)
    {
        path = Environment.GetEnvironmentVariable("RUNITY_STAGE028_IMAGE");
        if (!Application.isBatchMode || !Application.dataPath.Contains("/RunityTemp/") || string.IsNullOrEmpty(path) ||
            !Path.GetFullPath(path).Replace('\\','/').Contains("/RunityTemp/")) throw new Exception("Нужен проверочный проект и путь PNG");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        urpRequested = useUrp;
        if (urpRequested)
        {
            previousPipeline = QualitySettings.renderPipeline;
            testPipeline = UniversalRenderPipelineAsset.Create();
            testPipeline.hideFlags = HideFlags.HideAndDontSave;
            testPipeline.rendererDataList[0].hideFlags = HideFlags.HideAndDontSave;
            QualitySettings.renderPipeline = testPipeline;
        }
        var models = AssetDatabase.FindAssets("t:Model", new[] { "Packages/com.zlatalgo.runity/Runtime/Персонажи" });
        foreach (string guid in models)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (asset != null && asset.GetComponentInChildren<Animator>(true) != null)
            { model = Object.Instantiate(asset); break; }
        }
        if (model == null) throw new Exception("Нет модели");
        host = CreateInstance<Stage028Visual>();
        host.position = new Rect(50, 50, 720, 900);
        host.ShowUtility();
        Field("гуманоид").SetValue(host, model.GetComponentInChildren<Animator>(true));
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath("ffb733ec320a8454090c2ac67474b99c"));
        Call("ОткрытьКлип", clip); Call("Перейти", 15);
        Field("часть").SetValue(host, 4);
        target = new RenderTexture(720, 900, 24); target.Create();
        ready = EditorApplication.timeSinceStartup + 2; deadline = ready + 90;
        EditorApplication.update += Tick;
    }

    protected override void OnGUI()
    {
        bool capture = target != null && Event.current.type == EventType.Repaint &&
            EditorApplication.timeSinceStartup >= ready && !captured;
        var previous = RenderTexture.active;
        try
        {
            if (capture) { RenderTexture.active = target; GL.Clear(true, true, new Color(.22f,.22f,.22f)); }
            base.OnGUI();
            if (!capture) return;
            var tex = new Texture2D(720, 900, TextureFormat.RGBA32, false);
            try
            {
                tex.ReadPixels(new Rect(0,0,720,900),0,0); tex.Apply();
                var pixels = tex.GetPixels32(); int varied = 0;
                foreach (var c in pixels) if (Math.Abs(c.r-c.g)+Math.Abs(c.g-c.b) > 10 || c.r < 45 || c.r > 90) varied++;
                if (varied < 5000) throw new Exception("Пустой интерфейс");
                File.WriteAllBytes(path, tex.EncodeToPNG()); captured = true;
            }
            finally { Object.DestroyImmediate(tex); }
        }
        finally { RenderTexture.active = previous; }
    }
    static void Tick()
    {
        if (captured)
        {
            try { CaptureCharacter(); Debug.Log("RUNITY_STAGE028_VISUAL_PASS"); Finish(0); }
            catch (Exception e) { Debug.LogException(e); Finish(1); }
        }
        else if (EditorApplication.timeSinceStartup > deadline) { Debug.LogError("Таймаут интерфейса"); Finish(1); }
        else if (host != null) host.Repaint();
    }

    static void CaptureCharacter()
    {
        if (urpRequested && (testPipeline == null || GraphicsSettings.currentRenderPipeline != testPipeline))
            throw new Exception("URP не активирован");
        object preview = Field("preview").GetValue(host);
        Transform root = (Transform)preview.GetType().GetProperty("Корень").GetValue(preview);
        var renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) throw new Exception("Нет отображения копии");
        Bounds bounds = renderers[0].bounds;
        foreach (var r in renderers) bounds.Encapsulate(r.bounds);
        foreach (var r in model.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        var stage = new GameObject("Проверка отображения") { hideFlags = HideFlags.HideAndDontSave };
        var texture = new RenderTexture(480, 480, 24);
        var pixels = new Texture2D(480, 480, TextureFormat.RGBA32, false);
        var previous = RenderTexture.active;
        try
        {
            var camera = stage.AddComponent<Camera>();
            camera.enabled = false; camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.15f,.2f,.25f);
            camera.orthographic = true; camera.orthographicSize = Mathf.Max(bounds.extents.y, bounds.extents.x) * 1.3f;
            camera.transform.position = bounds.center + root.forward * Mathf.Max(5, bounds.size.magnitude * 2);
            camera.transform.LookAt(bounds.center, root.up);
            camera.targetTexture = texture;
            var lightObject = new GameObject("Свет проверки") { hideFlags = HideFlags.HideAndDontSave };
            lightObject.transform.SetParent(stage.transform);
            var light = lightObject.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.5f;
            light.transform.rotation = Quaternion.LookRotation(-root.forward + root.right - root.up);
            texture.Create();
            if (testPipeline != null)
            {
                var request = new RenderPipeline.StandardRequest { destination = texture };
                if (!RenderPipeline.SupportsRenderRequest(camera, request)) throw new Exception("URP не поддерживает запрос рендера");
                RenderPipeline.SubmitRenderRequest(camera, request);
            }
            else camera.Render();
            RenderTexture.active = texture;
            pixels.ReadPixels(new Rect(0,0,480,480),0,0); pixels.Apply();
            var data = pixels.GetPixels32(); var bg = data[0]; int count = 0, magenta = 0;
            foreach (var c in data)
            {
                if (Math.Abs(c.r-bg.r) + Math.Abs(c.g-bg.g) + Math.Abs(c.b-bg.b) > 25) count++;
                if (c.r > 240 && c.b > 240 && c.g < 30) magenta++;
            }
            if (count < 1000) throw new Exception("Копия персонажа не отрисована");
            if (magenta > count / 100) throw new Exception("Материал предпросмотра отображается розовым");
            File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(path), testPipeline != null ? "character-urp.png" : "character-final.png"), pixels.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous; texture.Release();
            Object.DestroyImmediate(texture); Object.DestroyImmediate(pixels); Object.DestroyImmediate(stage);
        }
    }
    static void Finish(int code)
    {
        EditorApplication.update -= Tick;
        if (host != null) host.Close();
        if (model != null) Object.DestroyImmediate(model);
        if (target != null) { target.Release(); Object.DestroyImmediate(target); target = null; }
        if (testPipeline != null)
        {
            QualitySettings.renderPipeline = previousPipeline;
            var renderer = testPipeline.rendererDataList[0];
            Object.DestroyImmediate(testPipeline); testPipeline = null;
            if (renderer != null) Object.DestroyImmediate(renderer);
        }
        EditorApplication.Exit(code);
    }
}
#endif
