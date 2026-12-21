#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Проверка реального прохода заголовка и инспектора в окне редактора.
public sealed class Stage041Inspector : EditorWindow
{
    static Stage041Inspector окно;
    static GameObject объект;
    static Stage041Fixture компонент;
    static Editor редактор;
    static int заголовки, кадры;
    static bool ошибка;
    static double срок;

    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Contains("/RunityTemp/")) throw new Exception("Только проверочный проект.");
        объект = new GameObject("Stage041 UI");
        компонент = объект.AddComponent<Stage041Fixture>();
        редактор = Editor.CreateEditor(компонент);
        Editor.finishedDefaultHeaderGUI += Заголовок;
        Application.logMessageReceived += Журнал;
        EditorApplication.update += Проверить;
        срок = EditorApplication.timeSinceStartup + 90;
        окно = CreateInstance<Stage041Inspector>();
        окно.ShowUtility();
        окно.position = new Rect(30, 30, 600, 500);
    }

    static void Заголовок(Editor e) { if (e != null && e.target == компонент) заголовки++; }
    static void Журнал(string message, string stack, LogType type)
    { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) ошибка = true; }
    void OnGUI()
    {
        if (редактор == null) return;
        редактор.DrawHeader();
        редактор.OnInspectorGUI();
        if (Event.current.type == EventType.Repaint) кадры++;
    }
    static void Проверить()
    {
        if (ошибка || EditorApplication.timeSinceStartup > срок) { Завершить(false); return; }
        if (кадры >= 2 && заголовки >= 2) { Завершить(true); return; }
        if (окно != null) окно.Repaint();
    }
    static void Завершить(bool успех)
    {
        EditorApplication.update -= Проверить;
        Editor.finishedDefaultHeaderGUI -= Заголовок;
        Application.logMessageReceived -= Журнал;
        if (окно != null) окно.Close();
        if (редактор != null) Object.DestroyImmediate(редактор);
        if (объект != null) Object.DestroyImmediate(объект);
        if (успех) Debug.Log("STAGE041 UI PASS"); else Debug.LogError("STAGE041 UI FAIL");
        EditorApplication.Exit(успех ? 0 : 1);
    }
}
#endif
