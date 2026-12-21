#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Открывает настоящее окно инспектора и проверяет смену режима вложенных событий.
public sealed class Stage040Inspector : EditorWindow
{
    static Stage040Inspector окно;
    static GameObject root;
    static Stage040Fixture fixture;
    static int phase, drawn = -1;
    static bool failed;
    static double deadline;
    Vector2 scroll;

    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Contains("/RunityTemp/")) throw new Exception("Только проверочный проект.");
        root = new GameObject("Проверка инспектора");
        fixture = root.AddComponent<Stage040Fixture>();
        fixture.ключ = true;
        fixture.касание = new События { события = new List<Событие> { Stage040Editor.Действие(root, fixture, "Открыть") } };
        окно = CreateInstance<Stage040Inspector>();
        окно.ShowUtility(); окно.position = new Rect(30, 30, 720, 700);
        phase = 0; drawn = -1; failed = false; deadline = EditorApplication.timeSinceStartup + 120;
        Application.logMessageReceived += Log;
        EditorApplication.update += Tick;
    }

    static void Log(string message, string stack, LogType type)
    {
        if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) failed = true;
    }

    void OnGUI()
    {
        if (fixture == null) return;
        try
        {
            using var data = new SerializedObject(fixture);
            var property = data.FindProperty("касание");
            scroll = EditorGUILayout.BeginScrollView(scroll);
            float height = EditorGUI.GetPropertyHeight(property, true);
            var rect = GUILayoutUtility.GetRect(0, height, GUILayout.ExpandWidth(true));
            EditorGUI.PropertyField(rect, property, new GUIContent("При входе"), true);
            data.ApplyModifiedProperties();
            EditorGUILayout.EndScrollView();
            if (Event.current.type == EventType.Repaint) drawn = phase;
        }
        catch (Exception e) { failed = true; Debug.LogException(e); }
    }

    static ЛогикаСобытия Logic()
    {
        var condition = new УсловиеСобытия();
        condition.левый.вид = ВидОперандаУсловия.Источник;
        condition.левый.источник.НазначитьДругой(fixture, typeof(Stage040Fixture).GetField("ключ"));
        condition.правый.вид = ВидОперандаУсловия.Флажок; condition.правый.флажок = true;
        return new ЛогикаСобытия { ветвление = true, условие = new УсловиеСобытия {
            вид = ВидУсловияСобытия.И, условия = new List<УсловиеСобытия> { condition } },
            далее = new События { события = new List<Событие> { Stage040Editor.Действие(root, fixture, "Открыть") } },
            иначе = new События { события = new List<Событие> { Stage040Editor.Действие(root, fixture, "Получить", typeof(GameObject)) } } };
    }

    static void Tick()
    {
        if (failed || EditorApplication.timeSinceStartup > deadline) { Finish(false); return; }
        if (drawn != phase) { окно.Repaint(); return; }
        if (phase == 4) { Finish(true); return; }
        var events = fixture.касание;
        var item = events.события[0];
        if (phase == 0 || phase == 3) item.логика = Logic();
        if (phase == 1) item.логика.ветвление = false;
        if (phase == 2) item.логика = null;
        events.события[0] = item; fixture.касание = events;
        phase++; окно.Repaint();
    }

    static void Finish(bool ok)
    {
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= Log;
        if (окно != null) окно.Close();
        if (root != null) Object.DestroyImmediate(root);
        if (ok) Debug.Log("RUNITY_STAGE040_INSPECTOR_PASS");
        else Debug.LogError("RUNITY_STAGE040_INSPECTOR_FAIL");
        EditorApplication.Exit(ok ? 0 : 1);
    }
}
#endif
