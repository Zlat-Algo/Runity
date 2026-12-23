#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class Stage056ImageReload
{
    const string Key = "Runity.Stage056.ImageReload";
    static double deadline;
    static Stage056ImageReload()
    {
        if (SessionState.GetBool(Key, false))
        {
            deadline = EditorApplication.timeSinceStartup + 90;
            EditorApplication.update += Verify;
        }
    }
    static void Check(bool value, string message) { if (!value) throw new Exception("Stage056 reload: " + message); }
    public static void Run()
    {
        Stage037Workflow.Guard();
        Check(Application.isBatchMode, "нужен изолированный batch-проект");
        var window = EditorWindow.GetWindow<РедакторКартинок>();
        window.Новая(8, 8);
        Stage037Workflow.Call(window, "ДобавитьСлой", false);
        Stage037Workflow.Stroke(window, Color.magenta);
        var layers = Stage037Workflow.Field<System.Collections.IList>(window, "слои");
        var layer = layers[layers.Count - 1];
        layer.GetType().GetField("виден").SetValue(layer, false);
        var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("UnityEditorInternal.InternalEditorUtility"))
            .FirstOrDefault(t => t != null);
        var reload = type?.GetMethod("RequestScriptReload", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        Check(reload != null, "Unity не предоставляет RequestScriptReload");
        SessionState.SetBool(Key, true);
        reload.Invoke(null, null);
    }
    static void Verify()
    {
        if (EditorApplication.isCompiling && EditorApplication.timeSinceStartup < deadline) return;
        var window = Resources.FindObjectsOfTypeAll<РедакторКартинок>().FirstOrDefault();
        if ((window == null || Stage037Workflow.Field<object>(window, "состояниеПерезагрузки") != null) &&
            EditorApplication.timeSinceStartup < deadline) return;
        EditorApplication.update -= Verify;
        SessionState.EraseBool(Key);
        try
        {
            Check(window != null, "окно потеряно");
            var layers = Stage037Workflow.Field<System.Collections.IList>(window, "слои");
            Check(layers.Count == 2, "слои потеряны");
            var layer = layers[1];
            Check(!(bool)layer.GetType().GetField("виден").GetValue(layer), "видимость слоя потеряна");
            Check(Stage037Workflow.Field<Color32[]>(window, "пиксели").Any(p => p.r > 200 && p.b > 200), "пиксели потеряны");
            window.DiscardChanges(); window.Close();
            Debug.Log("STAGE056 IMAGE RELOAD PASS"); EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
}
#endif
