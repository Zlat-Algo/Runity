#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class Stage127ObjectMenus
{
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }

    static GameObject Create(string method, GameObject parent)
    {
        var target = typeof(RunityCustomObjects).GetMethod(method, Flags);
        Check(target != null, "Missing factory " + method);
        target.Invoke(null, new object[] { new MenuCommand(parent, 0) });
        var result = Selection.activeGameObject;
        Check(result != null && result != parent, "Factory did not select its result: " + method);
        return result;
    }

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Contains("/RunityTemp/"), "Use isolated validation project.");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        string path = AssetDatabase.GenerateUniqueAssetPath("Assets/Stage127ObjectMenuTest.prefab");
        try
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var panel = new GameObject("Panel", typeof(RectTransform));
            panel.transform.SetParent(canvas.transform, false);
            int canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include).Length;
            int systems = UnityEngine.Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsInactive.Include).Length;

            var background = Create("СоздатьФоновуюКартинку", panel);
            Check(background.transform.parent == panel.transform, "Background must retain selected parent.");
            var rect = (RectTransform)background.transform;
            Check(rect.anchorMin == Vector2.zero && rect.anchorMax == Vector2.one &&
                rect.offsetMin == Vector2.zero && rect.offsetMax == Vector2.zero, "Background must stretch.");
            ((RectTransform)panel.transform).sizeDelta = new Vector2(700, 300);
            Canvas.ForceUpdateCanvases();
            Check((rect.rect.size - ((RectTransform)panel.transform).rect.size).sqrMagnitude < 0.1f, "Background resize.");
            Check(!background.GetComponent<Image>().raycastTarget, "Background must not intercept input.");

            var selectedFill = Create("СоздатьПрогрессбар", panel);
            var bar = selectedFill.transform.parent.gameObject;
            var fill = selectedFill.GetComponent<Картинка>();
            Check(bar.transform.parent == panel.transform && fill != null, "Fill parent.");
            var image = fill.GetComponent<Image>();
            Check(fill.режим == РежимКартинки.Заполнение && image.sprite != null, "Fill configuration.");
            fill.значение = 0.25f;
            Check(Mathf.Abs(image.fillAmount - 0.25f) < 0.001f, "Fill value updates in editor.");
            Check(UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include).Length == canvases, "Extra Canvas.");
            Check(UnityEngine.Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsInactive.Include).Length == systems, "Extra EventSystem.");

            var source = new GameObject("Prefab parent");
            PrefabUtility.SaveAsPrefabAsset(source, path);
            UnityEngine.Object.DestroyImmediate(source);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            Undo.IncrementCurrentGroup();
            var child = Create("Пустой", instance);
            Check(child.transform.parent == instance.transform && PrefabUtility.IsAddedGameObjectOverride(child), "Prefab added override.");
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            Check(child == null, "Undo must remove created child.");
            Undo.PerformRedo();
            Check(instance.transform.childCount == 1, "Redo must restore child.");
            Debug.Log("RUNITY_127_OBJECT_MENUS_PASS");
        }
        finally
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.DeleteAsset(path);
        }
    }
}
#endif
