#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class Stage014Graphics
{
    static void Проверить(bool условие, string сообщение)
    {
        if (!условие) throw new InvalidOperationException(сообщение);
    }

    public static void Run()
    {
        string проект = System.IO.Directory.GetParent(Application.dataPath)?.Name;
        if (!Application.isBatchMode || проект != "Runity-012-Verification-20261218")
            throw new InvalidOperationException("Нужен отдельный проверочный проект Runity.");
        Проверить(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null && GraphicsSettings.currentRenderPipeline != null,
            "Нужен графический запуск с URP.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var камера = new GameObject("Камера").AddComponent<Camera>();
        камера.transform.position = new Vector3(6, 5, -8);
        камера.transform.LookAt(Vector3.zero);
        камера.clearFlags = CameraClearFlags.SolidColor;
        камера.backgroundColor = new Color(0.16f, 0.24f, 0.31f);
        var свет = new GameObject("Солнце").AddComponent<Light>();
        свет.type = LightType.Directional;
        свет.transform.rotation = Quaternion.Euler(45, -35, 0);
        свет.intensity = 1.4f;
        var дно = GameObject.CreatePrimitive(PrimitiveType.Cube);
        дно.transform.position = new Vector3(0, -1.6f, 0);
        дно.transform.localScale = new Vector3(16, 0.5f, 14);
        var песок = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        песок.SetColor("_BaseColor", new Color(0.53f, 0.39f, 0.22f));
        дно.GetComponent<Renderer>().sharedMaterial = песок;
        var объём = GameObject.CreatePrimitive(PrimitiveType.Cube);
        объём.transform.position = new Vector3(0, -1, 0);
        объём.transform.localScale = new Vector3(16, 2, 14);
        объём.GetComponent<Collider>().isTrigger = true;
        объём.GetComponent<Renderer>().sharedMaterial = Resources.Load<Material>("Runity/Вода");
        var вода = объём.AddComponent<Вода>();
        var флаги = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(Вода).GetMethod("LateUpdate", флаги).Invoke(вода, null);
        var обновить = typeof(Вода).GetMethod("ОбновитьСетку", флаги);
        // В batch mode камера ещё не отмечена видимой. Проверяем сетку явно.
        обновить.Invoke(вода, new object[] { 0f });
        var сетка = объём.GetComponent<MeshFilter>().sharedMesh;
        var первые = сетка.vertices;
        обновить.Invoke(вода, new object[] { 2f });
        var вторые = сетка.vertices;
        float разница = 0;
        for (int i = 0; i < первые.Length; i++) разница = Mathf.Max(разница, (первые[i] - вторые[i]).magnitude);
        Проверить(разница > 0.001f, "Сетка воды не меняется со временем.");
        Selection.activeObject = null;
        Проверить(EditorApplication.ExecuteMenuItem("GameObject/Runity/3D/Транспорт/Лодка"), "Меню лодки");
        var свойства = new MaterialPropertyBlock();
        var маска = typeof(Вода).GetMethod("НастроитьМаскиЛодок", флаги);
        маска.Invoke(вода, new object[] { свойства, new[] { Selection.activeGameObject.GetComponent<Лодка>() } });
        объём.GetComponent<Renderer>().SetPropertyBlock(свойства);
        var цель = new RenderTexture(1000, 700, 24);
        цель.Create();
        var запрос = new UniversalRenderPipeline.SingleCameraRequest { destination = цель };
        Проверить(RenderPipeline.SupportsRenderRequest(камера, запрос), "URP не поддерживает снимок.");
        RenderPipeline.SubmitRenderRequest(камера, запрос);
        RenderTexture.active = цель;
        var кадр = new Texture2D(1000, 700, TextureFormat.RGB24, false);
        кадр.ReadPixels(new Rect(0, 0, 1000, 700), 0, 0);
        кадр.Apply();
        File.WriteAllBytes(Path.Combine(Application.dataPath, "../stage014-water-boat.png"), кадр.EncodeToPNG());
        RenderTexture.active = null;
        UnityEngine.Object.DestroyImmediate(кадр);
        цель.Release();
        UnityEngine.Object.DestroyImmediate(цель);
        UnityEngine.Object.DestroyImmediate(песок);
        Debug.Log("PASS Runity 014 graphics");
    }
}
#endif
