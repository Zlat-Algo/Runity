#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class Stage026EnvironmentVisual
{
    const string Key = "RunityStage026Visual";
    static Camera camera;
    static Ветер wind;
    static Вода water;
    static GameObject stage;
    static float captureAt;
    static int phase;
    static string folder;
    static UniversalRenderPipelineAsset pipeline;
    static UniversalRendererData renderer;
    static Color32[] firstCloth;

    static Stage026EnvironmentVisual() => EditorApplication.playModeStateChanged += OnPlay;
    public static void Run()
    {
        folder = Environment.GetEnvironmentVariable("RUNITY_STAGE026_VISUAL");
        if (!Application.isBatchMode || !Application.dataPath.Contains("/RunityTemp/") || string.IsNullOrEmpty(folder))
            throw new InvalidOperationException("Нужен отдельный проект и папка результатов.");
        Directory.CreateDirectory(folder);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(Key, true);
        EditorApplication.isPlaying = true;
    }

    static void Setup()
    {
        folder = Environment.GetEnvironmentVariable("RUNITY_STAGE026_VISUAL");
        renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
        pipeline = UniversalRenderPipelineAsset.Create(renderer);
        GraphicsSettings.defaultRenderPipeline = pipeline; QualitySettings.renderPipeline = pipeline;
        var cam = new GameObject("Камера проверки"); cam.tag = "MainCamera";
        camera = cam.AddComponent<Camera>(); camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.24f, .33f, .42f);
        var light = new GameObject("Солнце").AddComponent<Light>();
        light.type = LightType.Directional; light.intensity = .9f;
        light.transform.rotation = Quaternion.Euler(30, -35, 0);
        RenderSettings.ambientLight = new Color(.45f, .45f, .45f); RenderSettings.sun = light;
        camera.orthographic = true; camera.orthographicSize = 3.4f;
        camera.transform.position = new Vector3(0, 2, -12); camera.transform.LookAt(Vector3.zero);
        stage = new GameObject("Полотна");
        wind = new GameObject("Ветер").AddComponent<Ветер>();
        wind.направление = new Vector3(.4f, 0, 1); wind.скорость = 8; wind.порывы = .35f;
        wind.качество = КачествоВетра.СвободныйПоток;
        foreach (var item in new[] { (ВидТкани.Флаг, -3.5f, new Color(.2f, .55f, .85f)),
            (ВидТкани.Занавеска, 0f, new Color(.8f, .32f, .22f)), (ВидТкани.Парус, 3.5f, new Color(.9f, .73f, .36f)) })
        {
            var go = new GameObject(item.Item1.ToString()); go.SetActive(false);
            go.transform.SetParent(stage.transform); go.transform.localPosition = new Vector3(item.Item2, 0, 0);
            var cloth = go.AddComponent<Ткань>(); cloth.вид = item.Item1; cloth.ветер = wind; cloth.силаВетра = .12f;
            var material = new Material(Resources.Load<Material>("Runity/Ткань"));
            material.SetColor("_BaseColor", item.Item3);
            typeof(Ткань).GetField("_материал", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(cloth, material);
            typeof(Ткань).GetField("_считатьВнеКадра", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(cloth, true);
            go.SetActive(true);
            if (item.Item1 != ВидТкани.Занавеска) Bar(new Vector3(item.Item2 - 1.5f, 0, 0), new Vector3(.07f, 2.8f, .07f));
            else Bar(new Vector3(item.Item2, 1, 0), new Vector3(3.2f, .07f, .07f));
        }
        Bar(new Vector3(0, -1.55f, 1), new Vector3(12, .08f, 5));
        var ocean = GameObject.CreatePrimitive(PrimitiveType.Cube); ocean.name = "Водоём";
        ocean.transform.position = new Vector3(0, -50, 0); ocean.transform.localScale = new Vector3(2000, 100, 2000);
        ocean.GetComponent<BoxCollider>().isTrigger = true;
        ocean.GetComponent<MeshRenderer>().sharedMaterial = Resources.Load<Material>("Runity/Вода");
        water = ocean.AddComponent<Вода>(); ocean.SetActive(false);
        phase = 0; captureAt = Time.time + 1;
        EditorApplication.update += Tick;
    }

    static void Bar(Vector3 position, Vector3 scale)
    {
        var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bar.transform.SetParent(stage.transform); bar.transform.position = position; bar.transform.localScale = scale;
        var material = new Material(Resources.Load<Material>("Runity/Ткань"));
        material.SetColor("_BaseColor", new Color(.18f, .22f, .25f));
        bar.GetComponent<Renderer>().sharedMaterial = material;
        Object.Destroy(bar.GetComponent<Collider>());
    }

    static Color32[] Capture(string name, Vector3 position, Vector3 target)
    {
        camera.transform.position = position; camera.transform.LookAt(target);
        var texture = new RenderTexture(1200, 650, 24); texture.Create();
        var pixels = new Texture2D(1200, 650, TextureFormat.RGBA32, false);
        var previous = RenderTexture.active;
        try
        {
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = texture };
            if (!RenderPipeline.SupportsRenderRequest(camera, request)) throw new Exception("URP не принимает запрос рендера.");
            RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture.active = texture;
            pixels.ReadPixels(new Rect(0, 0, 1200, 650), 0, 0); pixels.Apply();
            var colors = pixels.GetPixels32();
            int changed = 0; Color32 first = colors[0];
            foreach (Color32 c in colors) if (Math.Abs(c.r - first.r) + Math.Abs(c.g - first.g) + Math.Abs(c.b - first.b) > 20) changed++;
            if (changed < 1000) throw new Exception("Пустое изображение " + name);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), pixels.EncodeToPNG());
            return colors;
        }
        finally { RenderTexture.active = previous; Object.DestroyImmediate(pixels); texture.Release(); Object.DestroyImmediate(texture); }
    }

    static void Tick()
    {
        if (!Application.isPlaying || Time.time < captureAt) return;
        try
        {
            if (phase == 0)
            {
                firstCloth = Capture("cloth-wind", new Vector3(2, 2, -12), Vector3.zero);
                wind.направление = new Vector3(-.4f, 0, -1);
                phase++; captureAt = Time.time + 1; return;
            }
            if (phase == 1)
            {
                var reversed = Capture("cloth-reversed", new Vector3(2, 2, -12), Vector3.zero);
                int changed = 0;
                for (int i = 0; i < reversed.Length; i++)
                    if (Math.Abs(reversed[i].r - firstCloth[i].r) + Math.Abs(reversed[i].g - firstCloth[i].g) +
                        Math.Abs(reversed[i].b - firstCloth[i].b) > 20) changed++;
                if (changed < 1000) throw new Exception("Изображение ткани не изменилось после поворота ветра.");
                stage.SetActive(false); water.gameObject.SetActive(true); camera.orthographic = false;
                camera.backgroundColor = new Color(.35f, .48f, .59f);
                phase++; captureAt = Time.time + .5f; return;
            }
            Vector3 direction = phase == 2 ? Vector3.right : phase == 3 ? Vector3.left :
                phase == 4 ? Vector3.forward : Vector3.back;
            Vector3 edge = direction * 995;
            camera.transform.position = edge + Vector3.up * 5;
            camera.transform.LookAt(edge + direction * 3 + Vector3.up * .1f);
            // Обновляем адаптивную сетку после перемещения камеры.
            typeof(Вода).GetMethod("LateUpdate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(water, null);
            Capture("water-edge-" + (phase - 2), camera.transform.position, edge + direction * 3 + Vector3.up * .1f);
            if (++phase < 6) { captureAt = Time.time + .2f; return; }
            var material = water.GetComponent<MeshRenderer>().sharedMaterial;
            if (material == null || !material.shader.isSupported) throw new Exception("Шейдер воды недоступен.");
            Debug.Log("RUNITY_STAGE026_VISUAL_PASS");
            SessionState.SetInt(Key + "Result", 0);
        }
        catch (Exception e) { Debug.LogException(e); SessionState.SetInt(Key + "Result", 1); }
        EditorApplication.update -= Tick; EditorApplication.isPlaying = false;
    }

    static void OnPlay(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(Key, false)) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            try { Setup(); }
            catch (Exception e) { Debug.LogException(e); SessionState.SetInt(Key + "Result", 1); EditorApplication.isPlaying = false; }
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
            EditorApplication.update -= Tick; SessionState.EraseBool(Key);
            EditorApplication.Exit(SessionState.GetInt(Key + "Result", 1));
        }
    }
}
#endif
