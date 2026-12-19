#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class Stage020Editor
{
    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    static void Directions()
    {
        var go = new GameObject("Поворот");
        try
        {
            var water = go.AddComponent<Вода>();
            water.направлениеВолн = Vector3.forward;
            water.скоростьПереноса = 3;
            water.режимПереноса = РежимПереносаВоды.ПоНаправлениюВолн;
            water.ПовернутьПеренос(90);
            Check(((Vector3)water.течение - 3 * Vector3.right).sqrMagnitude < .0001f, "Поворот вместе с волнами");
            water.режимПереноса = РежимПереносаВоды.НезависимоеНаправление;
            water.направлениеПереноса = Vector3.forward;
            water.ПовернутьПеренос(-90);
            Check(((Vector3)water.течение - 3 * Vector3.left).sqrMagnitude < .0001f, "Самостоятельный поворот");
            Check(((Vector3)water.направлениеВолн - Vector3.right).sqrMagnitude < .0001f, "Волны не повёрнуты");
            var wind = go.AddComponent<Ветер>();
            go.transform.Rotate(0, 25, 0);
            wind.направление = Vector3.forward;
            wind.наклон = 30;
            wind.ПовернутьНаправление(90);
            Vector3 v = wind.направление;
            Check(Mathf.Abs(v.y - .5f) < .001f && v.x > .8f && Mathf.Abs(v.z) < .001f, "Наклон ветра сохранён");
        }
        finally { Object.DestroyImmediate(go); }
    }

    static void Mannequin()
    {
        const string folder = "Assets/__Runity020";
        Check(!AssetDatabase.IsValidFolder(folder), "Проверочная папка уже есть");
        AssetDatabase.CreateFolder("Assets", "__Runity020");
        try
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            int roots = scene.rootCount;
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<Object>(folder);
            typeof(МанекенRunity).GetMethod("СоздатьМанекенИзProject", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(folder + "/Манекен.prefab");
            Check(prefab != null && prefab.GetComponent<АниматорИгрока>() != null, "Префаб манекена");
            Check(scene.rootCount == roots, "Текущая сцена не изменилась");
        }
        finally { AssetDatabase.DeleteAsset(folder); }
    }

    public static void Run()
    {
        try
        {
            Check(Application.isBatchMode && Application.dataPath.Contains("Runity-1136"), "Нужен проверочный проект");
            Directions();
            Mannequin();
            Debug.Log("RUNITY_STAGE020_EDITOR_PASS");
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
}
#endif
