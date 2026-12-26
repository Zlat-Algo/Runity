#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Stage067EventPresentation
{
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }

    static void ПроверитьСохранение()
    {
        const string path = "Assets/Stage067Generated.unity";
        Check(!System.IO.File.Exists(path), "Validation scene already exists.");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        try
        {
            Stage060Probe first = null;
            foreach (var group in new[] { (name: "Начало движения", count: 1), (name: "Остановка", count: 0),
                (name: "Прыжок", count: 3), (name: "Приземление", count: 1) })
            {
                var probe = new GameObject(group.name).AddComponent<Stage060Probe>();
                if (first == null) first = probe;
                probe.события = new События { события = new System.Collections.Generic.List<Событие>() };
                for (int i = 0; i < group.count; i++)
                    probe.события.события.Add(new Событие { поИмени = true, имяОбъекта = group.name + i });
            }
            using (var data = new SerializedObject(first))
            {
                var list = data.FindProperty("события").FindPropertyRelative("события");
                Undo.IncrementCurrentGroup();
                list.arraySize++;
                data.ApplyModifiedProperties();
                Undo.PerformUndo();
                Check(first.события.события.Count == 1, "Undo add failed.");
                Undo.PerformRedo();
                Check(first.события.события.Count == 2, "Redo add failed.");
                data.Update();
                list = data.FindProperty("события").FindPropertyRelative("события");
                list.MoveArrayElement(1, 0);
                data.ApplyModifiedProperties();
                data.Update();
                list.DeleteArrayElementAtIndex(0);
                data.ApplyModifiedProperties();
                Check(first.события.события.Count == 1, "Delete failed.");
            }
            Check(EditorSceneManager.SaveScene(scene, path), "Scene save failed.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var groups = UnityEngine.Object.FindObjectsByType<Stage060Probe>(FindObjectsSortMode.None);
            int total = 0, empty = 0;
            foreach (var group in groups) { total += group.события.события.Count; if (group.события.события.Count == 0) empty++; }
            Check(groups.Length == 4 && total == 5 && empty == 1, "Reopened groups differ.");
        }
        finally
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (System.IO.File.Exists(path)) AssetDatabase.DeleteAsset(path);
        }
    }

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Contains("/RunityTemp/"), "Use a validation project.");
        var assembly = typeof(Событие).Assembly;
        var drawer = assembly.GetType("СобытиеDrawer");
        var heading = drawer.GetMethod("Заголовок", Flags);
        Check((string)heading.Invoke(null, new object[] { "Игрок → Прыгнуть" }) == "Игрок → Прыгнуть",
            "Simple actions must have a single meaningful heading.");
        Check((string)heading.Invoke(null, new object[] { "Если скорость > 0\nТогда Прыгнуть\nиначе Стоп" }) == "Если скорость > 0",
            "Conditional heading must preserve the first line.");
        var owner = new GameObject("Stage067 player");
        try
        {
            var probe = owner.AddComponent<Stage060Probe>();
            probe.события = new События { события = new System.Collections.Generic.List<Событие> {
                new Событие { объект = owner }, new Событие { поИмени = true, имяОбъекта = "Игрок" }, new Событие()
            } };
            using var data = new SerializedObject(probe);
            var list = data.FindProperty("события").FindPropertyRelative("события");
            var summary = assembly.GetType("ПодписиЛогикиСобытия").GetMethod("СводкаСобытия", Flags, null,
                new[] { typeof(SerializedProperty) }, null);
            string first = (string)summary.Invoke(null, new object[] { list.GetArrayElementAtIndex(0) });
            string second = (string)summary.Invoke(null, new object[] { list.GetArrayElementAtIndex(1) });
            Check(first.Contains("Stage067 player") && first.Contains("Выберите действие"), "Missing selected target: " + first);
            Check(second.Contains("Игрок") && second.Contains("Выберите действие"), "Missing named target: " + second);
            var warning = assembly.GetType("ПодписиЛогикиСобытия").GetMethod("ЕстьПредупреждение", Flags, null,
                new[] { typeof(SerializedProperty) }, null);
            Check(!(bool)warning.Invoke(null, new object[] { list.GetArrayElementAtIndex(2) }),
                "An empty action should not be marked as broken.");
        }
        finally { UnityEngine.Object.DestroyImmediate(owner); }
        ПроверитьСохранение();
        Debug.Log("RUNITY_STAGE067_EVENT_PRESENTATION_PASS");
    }
}
#endif
