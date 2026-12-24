#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class Stage064MaterialReview
{
    static void Check(bool value, string message) { if (!value) throw new Exception("Stage064: " + message); }
    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"), "isolated project required");
        string folder = "Assets/MaterialReview-" + Guid.NewGuid().ToString("N");
        string guid = AssetDatabase.CreateFolder("Assets", folder.Substring(7));
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var texture = new Texture2D(8, 8);
            AssetDatabase.CreateAsset(texture, folder + "/Source.asset");
            var asset = ScriptableObject.CreateInstance<Материал>();
            asset.текстура = texture;
            AssetDatabase.CreateAsset(asset, folder + "/Source material.asset");
            typeof(Материал).GetMethod("СоздатьВнутреннийМатериал", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(asset, null);
            AssetDatabase.SaveAssets();
            Check(asset.оригинал != null && AssetDatabase.IsSubAsset(asset.оригинал), "internal material");
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var renderer = cube.GetComponent<Renderer>();
            var initial = new UnityEngine.Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            AssetDatabase.CreateAsset(initial, folder + "/Initial.mat");
            renderer.sharedMaterials = new[] { initial, initial };
            var prefab = PrefabUtility.SaveAsPrefabAsset(cube, folder + "/Cube.prefab");
            Object.DestroyImmediate(cube);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            renderer = instance.GetComponent<Renderer>();
            var assign = typeof(РедакторКартинок).Assembly.GetType("НазначениеМатериаловВСцене")
                .GetMethod("Назначить", BindingFlags.Static | BindingFlags.NonPublic);
            assign.Invoke(null, new object[] { renderer, asset.оригинал, 1 });
            Check(renderer.sharedMaterials[0] == initial && renderer.sharedMaterials[1] == asset.оригинал, "slot selection");
            Check(PrefabUtility.HasPrefabInstanceAnyOverrides(instance, false), "prefab override");
            Undo.PerformUndo();
            Check(renderer.sharedMaterials[1] == initial, "undo");
            Undo.PerformRedo();
            Check(renderer.sharedMaterials[1] == asset.оригинал, "redo");
            EditorSceneManager.SaveScene(instance.scene, folder + "/Scene.unity");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.OpenScene(folder + "/Scene.unity");
            var reopened = AssetDatabase.LoadAssetAtPath<Материал>(folder + "/Source material.asset");
            Check(reopened != null && reopened.оригинал != null && reopened.текстура == texture, "reopened source and subasset");
            Debug.Log("RUNITY_STAGE064_MATERIAL_PASS");
        }
        finally
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (AssetDatabase.GUIDToAssetPath(guid) == folder) AssetDatabase.DeleteAsset(folder);
        }
    }
}
#endif
