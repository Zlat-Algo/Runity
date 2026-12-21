#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Runity.GameData.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Проверка окна с 250 ассетами. Запускать без -quit в проверочном проекте.</summary>
public static class Stage042Window
{
    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    static GameDataWindow window;
    static string folder, folderGuid;
    static bool failed;
    static double finish;

    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    static T Field<T>(string name) => (T)typeof(GameDataWindow).GetField(name, Hidden).GetValue(window);
    static void Set(string name, object value) => typeof(GameDataWindow).GetField(name, Hidden).SetValue(window, value);
    static void Call(string name, params object[] args) => typeof(GameDataWindow).GetMethod(name, Hidden).Invoke(window, args);

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Contains("/RunityTemp/"), "Только проверочный проект.");
        folder = "Assets/Stage042Window-" + Guid.NewGuid().ToString("N");
        folderGuid = AssetDatabase.CreateFolder("Assets", folder.Substring("Assets/".Length));
        try
        {
            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < 250; i++)
                {
                    var asset = ScriptableObject.CreateInstance<Stage042Fixture>();
                    asset.name = "Entry " + i.ToString("000");
                    asset.price = i;
                    AssetDatabase.CreateAsset(asset, folder + "/" + asset.name + ".asset");
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            window = ScriptableObject.CreateInstance<GameDataWindow>();
            Set("folder", folder);
            Call("ChangeType", typeof(Stage042Fixture));
            var rows = Field<IList>("rows");
            Check(rows.Count == 250, "Окно пропустило записи.");
            var selection = Field<HashSet<string>>("selection");
            foreach (var row in rows) selection.Add((string)row.GetType().GetField("key").GetValue(row));
            Set("query", "Entry 00");
            Call("Filter");
            Check(Field<IList>("visible").Count == 10 && selection.Count == 10,
                "Фильтр оставил скрытые записи в массовой выборке.");
            Set("query", "");
            Call("Filter");
            var visible = Field<IList>("visible");
            Call("Select", visible[0], false, false);
            Call("Select", visible[1], false, true);
            Check(selection.Count == 2, "Выбор диапазона не сработал.");
            Call("Select", visible[0], false, false);
            Check(selection.Count == 1 && Field<UnityEditor.Editor>("inspector") != null, "Инспектор не создан.");
            Application.logMessageReceived += OnLog;
            window.ShowUtility();
            window.position = new Rect(50, 50, 900, 600);
            finish = EditorApplication.timeSinceStartup + 3;
            EditorApplication.update += Tick;
        }
        catch (Exception e) { Debug.LogException(e); Finish(false); }
    }

    static void OnLog(string message, string stack, LogType type)
    { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) failed = true; }

    static void Tick()
    {
        if (window != null) window.Repaint();
        if (failed || EditorApplication.timeSinceStartup >= finish) Finish(!failed && Stage042FixtureInspector.Frames > 0);
    }

    static void Finish(bool ok)
    {
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= OnLog;
        if (window != null) window.Close();
        if (!string.IsNullOrEmpty(folderGuid) && AssetDatabase.GUIDToAssetPath(folderGuid) == folder) AssetDatabase.DeleteAsset(folder);
        if (ok) Debug.Log("STAGE042 UI PASS"); else Debug.LogError("STAGE042 UI FAIL");
        EditorApplication.Exit(ok ? 0 : 1);
    }
}

[CustomEditor(typeof(Stage042Fixture))]
public sealed class Stage042FixtureInspector : UnityEditor.Editor
{
    public static int Frames;
    public override void OnInspectorGUI()
    {
        if (Event.current.type == EventType.Repaint) Frames++;
        serializedObject.Update();
        EditorGUILayout.PropertyField(serializedObject.FindProperty("price"));
        serializedObject.ApplyModifiedProperties();
    }
}
#endif
