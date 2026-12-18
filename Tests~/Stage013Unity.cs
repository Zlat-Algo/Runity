#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Stage013Unity
{
    static void Проверить(bool условие, string сообщение)
    {
        if (!условие) throw new InvalidOperationException(сообщение);
    }

    // Запускать в отдельном проекте с графикой и открытой Scene View.
    public static void Run()
    {
        if (!Application.isBatchMode || !(Application.dataPath.Contains("Runity-013-Verification") ||
            Application.dataPath.Contains("Runity-012-Verification")))
            throw new InvalidOperationException("Нужен отдельный проект проверки этапа 013.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Проверить(EditorApplication.ExecuteMenuItem("GameObject/Runity/3D/Камера 3D"), "Меню камеры");
        Проверить(Selection.activeGameObject.GetComponent<Камера>() != null, "Камера Runity");
        Проверить(EditorApplication.ExecuteMenuItem("GameObject/Runity/3D/Транспорт/Лодка"), "Меню лодки");
        var лодка = Selection.activeGameObject;
        Проверить(лодка.GetComponent<Лодка>() != null && лодка.GetComponent<ФизическоеТело>() != null &&
            лодка.GetComponent<КоллайдерКуб>() != null, "Физика и управление лодкой");
        var модель = лодка.GetComponentInChildren<Моделлер>();
        Проверить(модель != null && модель.модель != null && модель.материал != null &&
            модель.материал.shader.name == "Runity/Корпус лодки", "Модель и материал корпуса");
        Проверить(модель.материал.FindPass("ShadowCaster") >= 0 && модель.материал.FindPass("DepthOnly") >= 0,
            "Проходы теней и глубины корпуса");
        foreach (string имя in new[] { "Runity/Корпус лодки", "Runity/Вода" })
        {
            Shader shader = Shader.Find(имя);
            Проверить(shader != null && !Array.Exists(ShaderUtil.GetShaderMessages(shader),
                сообщение => сообщение.severity.ToString() == "Error"), "Шейдер " + имя);
        }

        var объект = GameObject.CreatePrimitive(PrimitiveType.Cube);
        объект.GetComponent<Collider>().isTrigger = true;
        объект.GetComponent<Renderer>().sharedMaterial = Resources.Load<Material>("Runity/Вода");
        var вода = объект.AddComponent<Вода>();
        var исходная = объект.GetComponent<MeshFilter>().sharedMesh;
        var смещение = typeof(Вода).GetMethod("СмещениеВолны", BindingFlags.Instance | BindingFlags.NonPublic);
        Vector3 точка = new Vector3(3, 0, 7);
        вода.течение = Vector3.zero;
        float исходнаяВысота = (float)смещение.Invoke(вода, new object[] { точка, 2f });
        вода.течение = new Vector3(1, 0, -2);
        float перенесённая = (float)смещение.Invoke(вода, new object[] { точка + new Vector3(2, 0, -4), 2f });
        Проверить(Mathf.Abs(исходнаяВысота - перенесённая) < 0.0001f, "Перенос волн течением");

        var предпросмотр = typeof(Вода).GetNestedType("ПредпросмотрВоды", BindingFlags.NonPublic);
        EditorWindow.GetWindow<SceneView>();
        предпросмотр.GetMethod("Обновить", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        Проверить(объект.GetComponent<MeshFilter>().sharedMesh == исходная, "Предпросмотр сохраняет исходную сетку");
        Проверить(объект.GetComponent<Renderer>().forceRenderingOff, "Временный рендерер включён");
        var сцена = объект.scene;
        string имяВоды = объект.name;
        const string путь = "Assets/Stage013PreviewTest.unity";
        Проверить(EditorSceneManager.SaveScene(сцена, путь), "Сохранение сцены с предпросмотром");
        Проверить(!объект.GetComponent<Renderer>().forceRenderingOff &&
            объект.GetComponent<MeshFilter>().sharedMesh == исходная, "Предпросмотр восстановлен перед сохранением");
        EditorSceneManager.OpenScene(путь);
        объект = GameObject.Find(имяВоды);
        Проверить(объект != null && объект.GetComponent<MeshFilter>().sharedMesh != null &&
            !объект.GetComponent<Renderer>().forceRenderingOff, "Повторная загрузка сцены");
        предпросмотр.GetMethod("Убрать", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { вода });
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        AssetDatabase.DeleteAsset(путь);
        СделатьСнимок();
        Debug.Log("PASS Runity 013: меню, лодка, шейдеры, течение, предпросмотр");
    }

    static void СделатьСнимок()
    {
        var камера = new GameObject("Камера").AddComponent<Camera>();
        камера.transform.position = new Vector3(8, 7, -9);
        камера.transform.LookAt(Vector3.zero);
        камера.clearFlags = CameraClearFlags.SolidColor;
        камера.backgroundColor = new Color(0.16f, 0.24f, 0.31f);
        var свет = new GameObject("Солнце").AddComponent<Light>();
        свет.type = LightType.Directional;
        свет.transform.rotation = Quaternion.Euler(45, -35, 0);
        свет.intensity = 1.4f;
        var вода = GameObject.CreatePrimitive(PrimitiveType.Cube);
        вода.transform.position = new Vector3(0, -1, 0);
        вода.transform.localScale = new Vector3(16, 2, 14);
        вода.GetComponent<Collider>().isTrigger = true;
        вода.GetComponent<Renderer>().sharedMaterial = Resources.Load<Material>("Runity/Вода");
        var компонент = вода.AddComponent<Вода>();
        float гладь = (float)typeof(Вода).GetProperty("Гладь", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(компонент);
        Проверить(Mathf.Abs(гладь) < 0.001f, "Высота поверхности соответствует Transform до синхронизации физики");
        typeof(Вода).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(компонент, null);
        Проверить(EditorApplication.ExecuteMenuItem("GameObject/Runity/3D/Транспорт/Лодка"), "Создание лодки для снимка");
        var лодка = Selection.activeGameObject.GetComponent<Лодка>();
        var свойства = new MaterialPropertyBlock();
        вода.GetComponent<Renderer>().GetPropertyBlock(свойства);
        var настроить = typeof(Вода).GetMethod("НастроитьМаскиЛодок", BindingFlags.Instance | BindingFlags.NonPublic);
        Проверить((int)настроить.Invoke(компонент, new object[] { свойства, new[] { лодка } }) == 1, "Маска корпуса");
        вода.GetComponent<Renderer>().SetPropertyBlock(свойства);
        var корпус = лодка.GetComponentInChildren<Моделлер>().оригиналОтрисовщик;
        Debug.Log($"Runity 013 границы корпуса {корпус.bounds}, воды {вода.GetComponent<Renderer>().bounds}");
        Снять(камера, "stage013-water-boat.png");
        вода.GetComponent<Renderer>().enabled = false;
        Снять(камера, "stage013-boat-only.png");
    }

    static void Снять(Camera камера, string имя)
    {
        var цель = new RenderTexture(1000, 700, 24);
        цель.Create();
        var запрос = new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = цель };
        Проверить(UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(камера, запрос), "Нужен URP");
        UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(камера, запрос);
        RenderTexture.active = цель;
        var кадр = new Texture2D(1000, 700, TextureFormat.RGB24, false);
        кадр.ReadPixels(new Rect(0, 0, 1000, 700), 0, 0);
        кадр.Apply();
        File.WriteAllBytes(Path.Combine(Application.dataPath, "..", имя), кадр.EncodeToPNG());
        RenderTexture.active = null;
        UnityEngine.Object.DestroyImmediate(кадр);
        цель.Release();
        UnityEngine.Object.DestroyImmediate(цель);
    }
}
#endif
