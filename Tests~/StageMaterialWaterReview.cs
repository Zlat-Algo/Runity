#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Запуск в отдельном проверочном проекте с URP, после установки пакета Runity.
public static class StageMaterialWaterReview
{
    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Contains("/RunityTemp/"))
            throw new InvalidOperationException("Нужен отдельный проверочный проект.");
        string folder = Path.Combine(Application.dataPath, "WaterReview");
        Directory.CreateDirectory(folder);
        AssetDatabase.Refresh();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var water = GameObject.CreatePrimitive(PrimitiveType.Cube);
        water.name = "Вода";
        water.transform.position = new Vector3(0, -1, 0);
        water.transform.localScale = new Vector3(30, 2, 30);
        water.GetComponent<Collider>().isTrigger = true;
        water.AddComponent<Вода>();
        water.GetComponent<Renderer>().sharedMaterial = Resources.Load<Material>("Runity/Вода");
        if (water.GetComponent<Renderer>().sharedMaterial == null) throw new Exception("Нет материала воды.");
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) throw new Exception("Нужен URP.");
        var opaque = new Material(lit) { color = Color.green };
        var transparent = new Material(lit) { color = new Color(1, .2f, .1f, .45f) };
        transparent.SetFloat("_Surface", 1);
        transparent.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        transparent.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        transparent.SetFloat("_ZWrite", 0);
        transparent.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        transparent.renderQueue = (int)RenderQueue.Transparent;
        AssetDatabase.CreateAsset(opaque, "Assets/WaterReview/Opaque.mat");
        AssetDatabase.CreateAsset(transparent, "Assets/WaterReview/Transparent.mat");
        for (int i = 0; i < 6; i++)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = (i < 3 ? "Непрозрачный" : "Прозрачный") + " " + (i % 3);
            obj.transform.position = new Vector3((i % 3 - 1) * 3, i < 3 ? (i % 3 - 1) * 1.5f : (i % 3 - 1) * 1.5f, i < 3 ? 3 : -3);
            obj.transform.localScale = Vector3.one * 2;
            obj.GetComponent<Renderer>().sharedMaterial = i < 3 ? opaque : transparent;
        }
        var cam = new GameObject("Камера").AddComponent<Camera>();
        cam.transform.position = new Vector3(0, 5, -12);
        cam.transform.LookAt(Vector3.zero);
        var sun = new GameObject("Солнце").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(45, 30, 0);
        EditorSceneManager.SaveScene(scene, "Assets/WaterReview/WaterReview.unity");
        var target = new RenderTexture(1000, 650, 24);
        var pixels = new Texture2D(1000, 650, TextureFormat.RGBA32, false);
        var previous = RenderTexture.active;
        try
        {
            foreach (var position in new[] { new Vector3(0, 5, -12), new Vector3(0, 5, 12), new Vector3(0, -3, -12) })
            {
                cam.transform.position = position;
                cam.transform.LookAt(Vector3.zero);
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
                if (!RenderPipeline.SupportsRenderRequest(cam, request)) throw new Exception("URP не поддерживает запрос рендера.");
                RenderPipeline.SubmitRenderRequest(cam, request);
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 1000, 650), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(Path.Combine(Application.dataPath, "WaterReview", "View-" + position.y + "-" + position.z + ".png"), pixels.EncodeToPNG());
            }
        }
        finally
        {
            RenderTexture.active = previous;
            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(pixels);
        }
        Debug.Log("RUNITY_WATER_REVIEW_RENDERED");
    }
}
#endif
