#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class Stage6UiUndo
{
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"),
            "Use an isolated validation project.");
        var root = new GameObject("Stage 6 layout", typeof(RectTransform), typeof(VerticalLayoutGroup));
        Editor editor = null;
        try
        {
            var vertical = root.GetComponent<VerticalLayoutGroup>();
            vertical.padding = new RectOffset(3, 4, 5, 6);
            vertical.spacing = 12;
            var wrapper = root.AddComponent<ГруппаЭлементов>();
            editor = Editor.CreateEditor(wrapper);
            var change = editor.GetType().GetMethod("СменитьРежим", BindingFlags.Instance | BindingFlags.NonPublic);
            Check(change != null, "Layout editor command missing.");
            try { change.Invoke(editor, new object[] { РежимГруппы.Сеткой, false }); }
            catch (TargetInvocationException error) when (error.InnerException is ExitGUIException) { }
            Undo.FlushUndoRecordObjects();
            var grid = root.GetComponent<GridLayoutGroup>();
            Check(grid != null && grid.padding.left == 3 && grid.padding.bottom == 6 &&
                Mathf.Approximately(grid.spacing.x, 12), "Layout settings were lost.");
            Undo.PerformUndo();
            vertical = root.GetComponent<VerticalLayoutGroup>();
            Check(vertical != null && root.GetComponent<GridLayoutGroup>() == null &&
                Mathf.Approximately(vertical.spacing, 12), "Layout Undo.");
            Undo.PerformRedo();
            Check(root.GetComponent<GridLayoutGroup>() != null, "Layout Redo.");
            Debug.Log("RUNITY_STAGE6_UI_UNDO_PASS");
        }
        finally
        {
            if (editor != null) UnityEngine.Object.DestroyImmediate(editor);
            UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
#endif
