#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Графический запуск в отдельном проверочном проекте с URP.
public static class Stage025WaterVisual
{
    static Camera camera;
    static Вода water;
    static string folder;
    static int tick;
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

    public static void Run()
    {
        folder = Environment.GetEnvironmentVariable("RUNITY_STAGE025_VISUAL");
        if (!Application.isBatchMode || !Application.dataPath.Contains("/RunityTemp/") || string.IsNullOrEmpty(folder))
            throw new InvalidOperationException("Укажите папку результатов в отдельном проекте.");
        Directory.CreateDirectory(folder);
        var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
        var pipeline = UniversalRenderPipelineAsset.Create(renderer);
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
        var scene = GameObject.CreatePrimitive(PrimitiveType.Cube);
        scene.name = "Океан 200 км";
        scene.transform.position = new Vector3(0, -50, 0);
        scene.transform.localScale = new Vector3(200000, 100, 200000);
        scene.GetComponent<BoxCollider>().isTrigger = true;
        scene.GetComponent<MeshRenderer>().sharedMaterial = Resources.Load<Material>("Runity/Вода");
        water = scene.AddComponent<Вода>();
        var cam = new GameObject("Камера");
        cam.tag = "MainCamera";
        camera = cam.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.47f, .66f, .78f);
        camera.farClipPlane = 3000;
        var sun = new GameObject("Солнце").AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = 1.3f;
        sun.transform.rotation = Quaternion.Euler(35, -35, 0);
        RenderSettings.sun = sun;
        EditorApplication.update += Update;
    }

    static void Update()
    {
        if (++tick < 5) return;
        EditorApplication.update -= Update;
        try
        {
            Capture("near", new Vector3(0, 5, -12), new Vector3(0, 0, 18));
            Capture("far", new Vector3(80000, 110, -80000), new Vector3(80000, 0, -79500));
            // Смена материала во время работы восстанавливает сетку CPU и GPU.
            var renderer = water.GetComponent<MeshRenderer>();
            var original = renderer.sharedMaterial;
            var fallback = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            try
            {
                renderer.sharedMaterial = fallback;
                typeof(Вода).GetMethod("ОбновитьСетку", Flags).Invoke(water, new object[] { 1f });
                var mesh = water.GetComponent<MeshFilter>().sharedMesh;
                foreach (int i in mesh.triangles) if (i >= mesh.vertexCount) throw new Exception("Индексы сетки CPU");
                renderer.sharedMaterial = original;
                typeof(Вода).GetMethod("ОбновитьСетку", Flags).Invoke(water, new object[] { 1f });
                foreach (int i in mesh.triangles) if (i >= mesh.vertexCount) throw new Exception("Индексы сетки GPU");
            }
            finally { renderer.sharedMaterial = original; Object.DestroyImmediate(fallback); }
            MeasureRendering();
            var shader = water.GetComponent<MeshRenderer>().sharedMaterial.shader;
            if (!shader.isSupported) throw new Exception("Шейдер воды не поддерживается.");
            foreach (var m in ShaderUtil.GetShaderMessages(shader))
                if (m.severity.ToString() == "Error") throw new Exception(m.message);
            Debug.Log("RUNITY_STAGE025_VISUAL_PASS");
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    static void MeasureRendering()
    {
        var report = new System.Text.StringBuilder("Размер воды, вершины, мс на рендер с чтением пикселя (640x360)\n");
        var target = new RenderTexture(640, 360, 24);
        target.Create();
        var pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        var previous = RenderTexture.active;
        var originalScale = water.transform.localScale;
        try
        {
            camera.transform.position = new Vector3(0, 5, -5); camera.transform.LookAt(new Vector3(0, 0, 4));
            foreach (float size in new[] { 20f, 2000f, 200000f })
            {
                water.transform.localScale = new Vector3(size, 100, size);
                typeof(Вода).GetMethod("LateUpdate", Flags).Invoke(water, null);
                typeof(Вода).GetMethod("ОбновитьСетку", Flags).Invoke(water, new object[] { 0f });
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
                var timer = new System.Diagnostics.Stopwatch(); double total = 0;
                for (int i = 0; i < 7; i++)
                {
                    timer.Restart();
                    RenderPipeline.SubmitRenderRequest(camera, request);
                    RenderTexture.active = target;
                    pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); pixel.Apply();
                    timer.Stop(); if (i >= 2) total += timer.Elapsed.TotalMilliseconds;
                }
                int vertices = water.GetComponent<MeshFilter>().sharedMesh.vertexCount;
                report.AppendLine(size + ", " + vertices + ", " + (total / 5).ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
            }
            File.WriteAllText(Path.Combine(folder, "render-timing.txt"), report.ToString());
        }
        finally
        {
            water.transform.localScale = originalScale;
            RenderTexture.active = previous;
            Object.DestroyImmediate(pixel); target.Release(); Object.DestroyImmediate(target);
        }
    }

    static void Capture(string name, Vector3 position, Vector3 lookAt)
    {
        camera.transform.position = position; camera.transform.LookAt(lookAt);
        typeof(Вода).GetMethod("LateUpdate", Flags).Invoke(water, null);
        typeof(Вода).GetMethod("ОбновитьСетку", Flags).Invoke(water, new object[] { 0f });
        var texture = new RenderTexture(1000, 650, 24);
        texture.Create();
        var previous = RenderTexture.active;
        var pixels = new Texture2D(1000, 650, TextureFormat.RGBA32, false);
        try
        {
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = texture };
            if (!RenderPipeline.SupportsRenderRequest(camera, request)) throw new Exception("URP не принимает запрос рендера.");
            RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture.active = texture;
            pixels.ReadPixels(new Rect(0, 0, 1000, 650), 0, 0); pixels.Apply();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), pixels.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            Object.DestroyImmediate(pixels); texture.Release(); Object.DestroyImmediate(texture);
        }
    }
}
#endif
