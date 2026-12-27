#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class Stage080CategoryGraphic
{
    public static void Run()
    {
        if (!Application.dataPath.Contains("/RunityTemp/")) throw new Exception("Use an isolated validation project");
        var window = ScriptableObject.CreateInstance<ReviewWindow>();
        window.position = new Rect(50, 50, 950, 750);
        window.Initialize();
        window.Show();
    }

    public class ReviewWindow : EditorWindow
    {
        readonly List<GameObject> objects = new();
        readonly List<UnityEditor.Editor> editors = new();
        readonly float[] widths = { 260, 400, 800 };
        int step, samples, previous, errors;
        double next, peak;
        Vector2 scroll;

        public void Initialize()
        {
            Application.logMessageReceived += Log;
            try
            {
                Type[] types = {
                    typeof(Свет), typeof(Свет2D), typeof(Видео), typeof(Спрайтер), typeof(СменаМатериала),
                    typeof(Вода), typeof(Вода2D), typeof(Ткань), typeof(Атакер), typeof(Снаряд), typeof(Луч),
                    typeof(Касание), typeof(ФизическоеТело), typeof(КоллайдерКапсула2D), typeof(Передвижение2D),
                    typeof(Интерфейс), typeof(ГруппаЭлементов), typeof(ЯчейкаИнвентаря), typeof(Таймер),
                    typeof(АниматорИгрока), typeof(ЭффектыЭкрана), typeof(ИсточникЗвука), typeof(СетевойОбъект)
                };
                foreach (Type type in types)
                {
                    var a = new GameObject(type.Name + " A", typeof(RectTransform)) { hideFlags = HideFlags.HideAndDontSave };
                    var b = new GameObject(type.Name + " B", typeof(RectTransform)) { hideFlags = HideFlags.HideAndDontSave };
                    objects.Add(a); objects.Add(b);
                    var first = a.AddComponent(type);
                    var second = b.AddComponent(type);
                    if (first is Свет свет) свет.тип = ТипСвета.Конус;
                    if (first is Видео video) { video.ссылка = "file:///example.mp4"; }
                    if (first is Снаряд projectile) projectile.действиеПриПрепятствии = ДействиеСнарядаПриПрепятствии.Отскочить;
                    editors.Add(UnityEditor.Editor.CreateEditor(new Object[] { first, second }));
                }
                EditorApplication.update += Tick;
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
        void Log(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors++;
        }
        void OnGUI()
        {
            if (editors.Count == 0) return;
            scroll = EditorGUILayout.BeginScrollView(scroll);
            GUILayout.BeginVertical(GUILayout.Width(widths[Math.Min(step / editors.Count, widths.Length - 1)]));
            var watch = System.Diagnostics.Stopwatch.StartNew();
            editors[step % editors.Count].OnInspectorGUI();
            watch.Stop();
            if (Event.current.type == EventType.Repaint)
            {
                samples++;
                peak = Math.Max(peak, watch.Elapsed.TotalMilliseconds);
            }
            GUILayout.EndVertical();
            EditorGUILayout.EndScrollView();
        }
        void Tick()
        {
            if (EditorApplication.timeSinceStartup < next) return;
            next = EditorApplication.timeSinceStartup + 0.6;
            if (errors > 0 || (step > 0 && samples <= previous))
            {
                Debug.LogError("RUNITY_080_GRAPH_FAIL step=" + step + " errors=" + errors);
                EditorApplication.Exit(1);
                return;
            }
            previous = samples;
            if (++step >= editors.Count * widths.Length)
            {
                Debug.Log("RUNITY_080_GRAPH_PASS editors=" + editors.Count + " samples=" + samples +
                    " dark=" + EditorGUIUtility.isProSkin + " peakMs=" + peak.ToString("F2"));
                EditorApplication.Exit(0);
                return;
            }
            scroll = Vector2.zero;
            Repaint();
        }
        void OnDisable()
        {
            Application.logMessageReceived -= Log;
            EditorApplication.update -= Tick;
            foreach (var editor in editors) if (editor != null) Object.DestroyImmediate(editor);
            foreach (var go in objects) if (go != null) Object.DestroyImmediate(go);
        }
    }
}
#endif
