#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class Stage012Graphics
{
    static void Проверить(bool условие, string сообщение)
    {
        if (!условие) throw new Exception(сообщение);
    }

    public static void Prepare()
    {
        if (!Application.isBatchMode || !Application.dataPath.Contains("Runity-012-Verification"))
            throw new Exception("Запускайте только в отдельном проверочном проекте этапа 012.");
        const string папка = "Assets/Stage012Render";
        if (!AssetDatabase.IsValidFolder(папка)) AssetDatabase.CreateFolder("Assets", "Stage012Render");
        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(папка + "/Pipeline.asset");
        if (pipeline == null)
        {
            var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(renderer, папка + "/Renderer.asset");
            pipeline = UniversalRenderPipelineAsset.Create(renderer);
            AssetDatabase.CreateAsset(pipeline, папка + "/Pipeline.asset");
        }
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
        AssetDatabase.SaveAssets();
        Debug.Log("Runity 012 URP prepared");
    }

    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Contains("Runity-012-Verification"))
            throw new Exception("Запускайте только в отдельном проверочном проекте этапа 012.");
        Проверить(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null, "Нужен графический запуск Unity");
        Проверить(GraphicsSettings.currentRenderPipeline != null, "Сначала запустите Prepare и перезапустите Unity.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var камера = new GameObject("Камера").AddComponent<Camera>();
        камера.transform.position = new Vector3(9, 8, -11);
        камера.transform.LookAt(new Vector3(0, 0, 0));
        камера.clearFlags = CameraClearFlags.SolidColor;
        камера.backgroundColor = new Color(0.13f, 0.21f, 0.3f);
        var свет = new GameObject("Свет").AddComponent<Light>();
        свет.type = LightType.Directional;
        свет.transform.rotation = Quaternion.Euler(40, -30, 0);
        свет.intensity = 1.4f;
        var дно = GameObject.CreatePrimitive(PrimitiveType.Cube);
        дно.transform.position = new Vector3(0, -1.5f, 0);
        дно.transform.localScale = new Vector3(15, 1, 13);
        var песок = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        песок.SetColor("_BaseColor", new Color(0.53f, 0.39f, 0.22f));
        дно.GetComponent<Renderer>().sharedMaterial = песок;
        var поверхность = GameObject.CreatePrimitive(PrimitiveType.Cube);
        поверхность.transform.localScale = new Vector3(15, 0.2f, 13);
        поверхность.GetComponent<Collider>().isTrigger = true;
        поверхность.GetComponent<Renderer>().sharedMaterial = Resources.Load<Material>("Runity/Вода");
        var вода = поверхность.AddComponent<Вода>();
        вода.течение = new Vector3(1, 0, 0.3f);
        typeof(Вода).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(вода, null);
        var остров = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        остров.transform.position = new Vector3(-3, 0.05f, 2);
        остров.transform.localScale = new Vector3(2.2f, 1.1f, 2.2f);
        остров.GetComponent<Renderer>().sharedMaterial = песок;
        var цель = new RenderTexture(900, 600, 24);
        цель.Create();
        var запрос = new UniversalRenderPipeline.SingleCameraRequest { destination = цель };
        Проверить(RenderPipeline.SupportsRenderRequest(камера, запрос), "URP не поддерживает снимок");
        RenderPipeline.SubmitRenderRequest(камера, запрос);
        RenderTexture.active = цель;
        var кадр = new Texture2D(900, 600, TextureFormat.RGB24, false);
        кадр.ReadPixels(new Rect(0, 0, 900, 600), 0, 0);
        кадр.Apply();
        File.WriteAllBytes(Path.Combine(Application.dataPath, "../stage012-water.png"), кадр.EncodeToPNG());
        RenderTexture.active = null;
        UnityEngine.Object.DestroyImmediate(кадр);
        цель.Release();
        UnityEngine.Object.DestroyImmediate(цель);
        Проверить(!ShaderUtil.GetShaderMessages(поверхность.GetComponent<Renderer>().sharedMaterial.shader)
            .Any(m => m.severity.ToString() == "Error"), "Ошибки шейдера воды");

        foreach (var цвет in new[] { ("red", Color.red), ("blue", Color.blue) })
        {
            var текстура = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            текстура.SetPixels(Enumerable.Repeat(цвет.Item2, 256).ToArray());
            текстура.Apply();
            string путь = "Assets/Stage012-" + цвет.Item1 + ".png";
            File.WriteAllBytes(путь, текстура.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(текстура);
            AssetDatabase.ImportAsset(путь, ImportAssetOptions.ForceSynchronousImport);
        }
        Selection.objects = new UnityEngine.Object[] { AssetDatabase.LoadMainAssetAtPath("Assets/Stage012-red.png"),
            AssetDatabase.LoadMainAssetAtPath("Assets/Stage012-blue.png") };
        Type тип = Type.GetType("АтласКартинок, Runity.Editor", true);
        var окно = ScriptableObject.CreateInstance(тип);
        тип.GetMethod("ДобавитьВыделенное", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(окно, null);
        string путьАтласа = AssetDatabase.GenerateUniqueAssetPath("Assets/Stage012-atlas.png");
        тип.GetMethod("Записать", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(окно, new object[] { путьАтласа });
        Проверить(AssetDatabase.LoadAllAssetsAtPath(путьАтласа).OfType<Sprite>().Count() == 2,
            "Атлас должен содержать два спрайта");
        UnityEngine.Object.DestroyImmediate(окно);
        AssetDatabase.DeleteAsset(путьАтласа);
        Debug.Log("PASS Runity 012 graphics and atlas");
    }
}
#endif
