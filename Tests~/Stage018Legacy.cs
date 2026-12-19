#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Create запускается с Runity 1.13.2, Verify с проверяемой версией.
public static class Stage018Legacy
{
    const string Folder = "Assets/Legacy";
    static IEnumerator steps;
    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
    static void Guard() => Check(Application.isBatchMode && Application.dataPath.Contains("Runity-1134"),
        "Нужен отдельный проверочный проект.");

    public static void Create()
    {
        try
        {
            Guard();
            Check(typeof(Вода).GetProperty("режимПереноса") == null, "Нужна версия 1.13.2");
            Check(!AssetDatabase.IsValidFolder(Folder), "Образцы уже существуют");
            AssetDatabase.CreateFolder("Assets", "Legacy");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("Base");
            go.AddComponent<BoxCollider>().isTrigger = true;
            var water = go.AddComponent<Вода>();
            water.течение = new Vector3(2, 0, -1);
            water.рисоватьВолны = true;
            var basePrefab = PrefabUtility.SaveAsPrefabAsset(go, Folder + "/Base.prefab");
            Object.DestroyImmediate(go);
            go = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
            water = go.GetComponent<Вода>();
            water.течение = new Vector3(0, 0, 3);
            PrefabUtility.RecordPrefabInstancePropertyModifications(water);
            var variant = PrefabUtility.SaveAsPrefabAsset(go, Folder + "/Variant.prefab");
            Object.DestroyImmediate(go);
            go = (GameObject)PrefabUtility.InstantiatePrefab(variant);
            water = go.GetComponent<Вода>();
            water.течение = Vector3.zero;
            water.рисоватьВолны = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(water);
            var zero = PrefabUtility.SaveAsPrefabAsset(go, Folder + "/VariantZero.prefab");
            Object.DestroyImmediate(go);
            go = (GameObject)PrefabUtility.InstantiatePrefab(variant);
            go.name = "Override";
            water = go.GetComponent<Вода>();
            water.течение = new Vector3(-4, 0, 2);
            PrefabUtility.RecordPrefabInstancePropertyModifications(water);
            ((GameObject)PrefabUtility.InstantiatePrefab(zero)).name = "Zero";
            ((GameObject)PrefabUtility.InstantiatePrefab(basePrefab)).name = "Inherited";
            Check(EditorSceneManager.SaveScene(go.scene, Folder + "/Scene.unity"), "Сохранение сцены");
            AssetDatabase.SaveAssets();
            Debug.Log("RUNITY_STAGE018_LEGACY_CREATED");
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    static void CheckWater(Вода water, Vector3 expected, bool waves)
    {
        Check(water != null && ((Vector3)water.течение - expected).sqrMagnitude < .0001f,
            "Течение " + (water != null ? water.name : "null") + ", ожидалось " + expected +
            ", получено " + (water != null ? ((Vector3)water.течение).ToString() : "null"));
        Check((bool)water.рисоватьВолны == waves, "Переключатель волн");
        var referenceObject = new GameObject("Эталон");
        referenceObject.AddComponent<BoxCollider>().isTrigger = true;
        var reference = referenceObject.AddComponent<Вода>();
        try
        {
            reference.течение = expected;
            reference.рисоватьВолны = waves;
            var sample = typeof(Вода).GetMethod("СмещениеВолны", BindingFlags.Instance | BindingFlags.NonPublic);
            var speed = typeof(Вода).GetMethod("СкоростьВолны", BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (float t in new[] { 0f, .7f, 4f })
            {
                var p = new Vector3(1.3f, 0, -2.1f);
                float a = (float)sample.Invoke(water, new object[] { p, t });
                float b = (float)sample.Invoke(reference, new object[] { p, t });
                Vector3 va = (Vector3)speed.Invoke(water, new object[] { p, t, .2f });
                Vector3 vb = (Vector3)speed.Invoke(reference, new object[] { p, t, .2f });
                Check(Mathf.Abs(a - b) < .0001f && (va - vb).sqrMagnitude < .0001f, "Волны и перенос");
            }
        }
        finally { Object.DestroyImmediate(reference.gameObject); }
    }

    static IEnumerator VerifySteps()
    {
        foreach (var item in new[] {
            ("Base", new Vector3(2, 0, -1), true),
            ("Variant", new Vector3(0, 0, 3), true),
            ("VariantZero", Vector3.zero, false) })
        {
            string path = Folder + "/" + item.Item1 + ".prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            for (int i = 0; i < 5; i++) yield return null;
            try
            {
                CheckWater(root.GetComponent<Вода>(), item.Item2, item.Item3);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        EditorSceneManager.OpenScene(Folder + "/Scene.unity", OpenSceneMode.Single);
        for (int i = 0; i < 5; i++) yield return null;
        CheckWater(GameObject.Find("Override").GetComponent<Вода>(), new Vector3(-4, 0, 2), true);
        CheckWater(GameObject.Find("Zero").GetComponent<Вода>(), Vector3.zero, false);
        CheckWater(GameObject.Find("Inherited").GetComponent<Вода>(), new Vector3(2, 0, -1), true);
        EditorSceneManager.SaveOpenScenes();
        EditorSceneManager.OpenScene(Folder + "/Scene.unity", OpenSceneMode.Single);
        for (int i = 0; i < 5; i++) yield return null;
        CheckWater(GameObject.Find("Override").GetComponent<Вода>(), new Vector3(-4, 0, 2), true);
        CheckWater(GameObject.Find("Zero").GetComponent<Вода>(), Vector3.zero, false);
    }

    static void Tick()
    {
        try
        {
            if (steps.MoveNext()) return;
            EditorApplication.update -= Tick;
            Debug.Log("RUNITY_STAGE018_LEGACY_PASS");
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            EditorApplication.update -= Tick;
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }

    public static void Verify()
    {
        Guard();
        steps = VerifySteps();
        EditorApplication.update += Tick;
    }
}
#endif
