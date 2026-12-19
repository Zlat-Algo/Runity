#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Создайте образцы в отдельном проекте с 1.13.2, затем откройте их с новой версией.
public static class Stage017Legacy
{
    const string ScenePath = "Assets/LegacyWaterWind.unity";
    const string WaterPath = "Assets/LegacyWater.prefab";
    const string WindPath = "Assets/LegacyWind.prefab";

    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    static void Guard() => Check(Application.isBatchMode &&
        Application.dataPath.Contains("Runity-1133-QA"), "Нужен отдельный проверочный проект.");

    public static void Create()
    {
        try
        {
            Guard();
            Check(typeof(Вода).GetProperty("режимПереноса") == null, "Нужна версия Runity 1.13.2.");
            Check(!File.Exists(ScenePath) && !File.Exists(WaterPath) && !File.Exists(WindPath), "Образцы уже существуют.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var waterObject = new GameObject("Старая вода");
            waterObject.AddComponent<BoxCollider>().isTrigger = true;
            var water = waterObject.AddComponent<Вода>();
            water.течение = new Vector3(2, 0, -1);
            water.рисоватьВолны = false;
            var windObject = new GameObject("Старый ветер");
            var wind = windObject.AddComponent<Ветер>();
            wind.направление = new Vector3(1, .2f, 1);
            wind.скорость = 7;
            PrefabUtility.SaveAsPrefabAsset(waterObject, WaterPath);
            PrefabUtility.SaveAsPrefabAsset(windObject, WindPath);
            Check(EditorSceneManager.SaveScene(waterObject.scene, ScenePath), "Сохранение старой сцены");
            Debug.Log("RUNITY_LEGACY_FIXTURE_CREATED");
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    static void CheckWater(Вода water)
    {
        Check(water != null && ((Vector3)water.течение - new Vector3(2, 0, -1)).sqrMagnitude < .0001f, "Старый перенос");
        var mode = typeof(Вода).GetProperty("режимПереноса")?.GetValue(water);
        Check(mode != null && mode.ToString() == "НезависимоеНаправление", "Режим миграции");
    }

    static void CheckWind(Ветер wind) => Check(wind != null &&
        Mathf.Abs((float)wind.скорость - 7) < .001f && ((Vector3)wind.направление).y > 0, "Старый ветер");

    public static void Verify()
    {
        try
        {
            Guard();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            CheckWater(GameObject.Find("Старая вода").GetComponent<Вода>());
            CheckWind(GameObject.Find("Старый ветер").GetComponent<Ветер>());
            CheckWater(AssetDatabase.LoadAssetAtPath<GameObject>(WaterPath).GetComponent<Вода>());
            CheckWind(AssetDatabase.LoadAssetAtPath<GameObject>(WindPath).GetComponent<Ветер>());
            Debug.Log("RUNITY_LEGACY_1132_PASS");
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
}
#endif
