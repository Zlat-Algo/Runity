#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class Stage077InspectorContext
{
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static MethodInfo Method(Type type, string name)
    {
        for (; type != null; type = type.BaseType)
        {
            var method = type.GetMethod(name, Flags | BindingFlags.DeclaredOnly);
            if (method != null) return method;
        }
        throw new Exception("Missing method " + name);
    }

    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public static void Run()
    {
        Check(Application.dataPath.Contains("/RunityTemp/"), "Use an isolated validation project");
        GameObject a = null, b = null, target = null;
        UnityEditor.Editor editor = null;
        string prefabPath = null;
        GameObject instance = null;
        try
        {
            a = new GameObject("Context A");
            b = new GameObject("Context B");
            target = new GameObject("Target");
            var first = a.AddComponent<Перемещение>();
            var second = b.AddComponent<Перемещение>();
            second.цель = target.transform;
            editor = UnityEditor.Editor.CreateEditor(new Object[] { first, second });
            var scope = Method(editor.GetType(), "ДляВыбранных");
            var change = Method(editor.GetType(), "ИзменитьИзИнспектора");
            Vector3 oldSecond = second.смещение;
            Vector3 oldFirst = first.смещение;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Action action = () => change.Invoke(editor, new object[] {
                "Context test", new Action<Перемещение>(x => x.смещение = new Vector3(3, 4, 5))
            });
            scope.Invoke(editor, new object[] { new Func<Перемещение, bool>(x => x.цель == null), action });
            Undo.FlushUndoRecordObjects();
            Check((Vector3)first.смещение == new Vector3(3, 4, 5), "Applicable object was not changed");
            Check((Vector3)second.смещение == oldSecond, "Inapplicable object was changed");
            Undo.PerformUndo();
            Check((Vector3)first.смещение == oldFirst, "Undo failed");
            Undo.PerformRedo();
            Check((Vector3)first.смещение == new Vector3(3, 4, 5), "Redo failed");
            Undo.CollapseUndoOperations(group);
            prefabPath = "Assets/RunityContextTest_" + Guid.NewGuid().ToString("N") + ".prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(a, prefabPath);
            Check(prefab != null, "Prefab creation failed");
            instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var prefabComponent = instance.GetComponent<Перемещение>();
            UnityEditor.Editor prefabEditor = UnityEditor.Editor.CreateEditor(prefabComponent);
            try
            {
                Method(prefabEditor.GetType(), "ИзменитьИзИнспектора").Invoke(prefabEditor, new object[] {
                    "Prefab context test", new Action<Перемещение>(x => x.смещение = new Vector3(7, 8, 9))
                });
                Check(PrefabUtility.HasPrefabInstanceAnyOverrides(instance, false), "Prefab override was not recorded");
            }
            finally { Object.DestroyImmediate(prefabEditor); }
            Debug.Log("RUNITY_077_CONTEXT_PASS");
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); return; }
        finally
        {
            if (instance != null) Object.DestroyImmediate(instance);
            if (prefabPath != null) AssetDatabase.DeleteAsset(prefabPath);
            if (editor != null) Object.DestroyImmediate(editor);
            if (a != null) Object.DestroyImmediate(a);
            if (b != null) Object.DestroyImmediate(b);
            if (target != null) Object.DestroyImmediate(target);
        }
        EditorApplication.Exit(0);
    }

    public static void Graphic()
    {
        Check(Application.dataPath.Contains("/RunityTemp/"), "Use an isolated validation project");
        var window = EditorWindow.CreateInstance<ContextWindow>();
        window.position = new Rect(50, 50, 950, 750);
        window.Show();
        EditorApplication.update += window.Tick;
    }

    public class ContextWindow : EditorWindow
    {
        readonly float[] widths = { 260, 400, 800 };
        GameObject a, b, imageA, imageB;
        UnityEditor.Editor[] editors;
        FieldInfo sampleField, neighborField, deferredField;
        int geometrySamples, geometryErrors, deferred;
        int step, samples, errors, previous;
        double elapsed, peak;
        double next;
        Vector2 scroll;

        void OnEnable()
        {
            a = new GameObject("Inspector A") { hideFlags = HideFlags.HideAndDontSave };
            b = new GameObject("Inspector B") { hideFlags = HideFlags.HideAndDontSave };
            var first = a.AddComponent<Перемещение>();
            var second = b.AddComponent<Перемещение>();
            second.цель = a.transform;
            var body = a.AddComponent<ФизическоеТело>();
            b.AddComponent<ФизическоеТело>();
            a.AddComponent<BoxCollider>();
            b.AddComponent<BoxCollider>();
            imageA = new GameObject("Image A", typeof(RectTransform), typeof(UnityEngine.UI.Image)) { hideFlags = HideFlags.HideAndDontSave };
            imageB = new GameObject("Image B", typeof(RectTransform), typeof(UnityEngine.UI.Image)) { hideFlags = HideFlags.HideAndDontSave };
            var fill = imageA.AddComponent<Картинка>();
            var plain = imageB.AddComponent<Картинка>();
            fill.режим = РежимКартинки.Заполнение;
            using (var data = new SerializedObject(fill))
            {
                data.FindProperty("_приИзменении").FindPropertyRelative("события").arraySize = 2;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            var geometry = typeof(Событие).Assembly.GetType("EventGeometryAudit");
            sampleField = geometry.GetField("Sample", BindingFlags.Static | BindingFlags.Public);
            deferredField = geometry.GetField("Deferred", BindingFlags.Static | BindingFlags.Public);
            neighborField = geometry.GetField("Neighbors", BindingFlags.Static | BindingFlags.Public);
            neighborField.SetValue(null, (Action<string, Rect, Rect>)((path, first, second) => {
                if (Event.current != null && Event.current.type == EventType.Repaint &&
                    first.yMax > second.yMin + 0.75f && first.xMin < second.xMax && second.xMin < first.xMax)
                    geometryErrors++;
            }));
            sampleField.SetValue(null, (Action<string, Rect, Rect>)((path, allocated, used) => {
                if (Event.current == null || Event.current.type != EventType.Repaint) return;
                geometrySamples++;
                if (used.yMin < allocated.yMin - 0.75f || used.yMax > allocated.yMax + 0.75f ||
                    used.xMin < allocated.xMin - 0.75f || used.xMax > allocated.xMax + 0.75f ||
                    allocated.height - used.height > 32f) geometryErrors++;
            }));
            deferredField.SetValue(null, (Action<string>)(path => deferred++));
            editors = new[] {
                UnityEditor.Editor.CreateEditor(new Object[] { first, second }),
                UnityEditor.Editor.CreateEditor(new Object[] { body, b.GetComponent<ФизическоеТело>() }),
                UnityEditor.Editor.CreateEditor(new Object[] { fill, plain })
            };
            Application.logMessageReceived += Log;
        }

        void Log(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors++;
        }

        void OnGUI()
        {
            if (editors == null) return;
            scroll = EditorGUILayout.BeginScrollView(scroll);
            GUILayout.BeginVertical(GUILayout.Width(widths[Math.Min(step / 3, 2)]));
            var watch = System.Diagnostics.Stopwatch.StartNew();
            editors[step % 3].OnInspectorGUI();
            watch.Stop();
            if (Event.current.type == EventType.Repaint)
            {
                elapsed += watch.Elapsed.TotalMilliseconds;
                peak = Math.Max(peak, watch.Elapsed.TotalMilliseconds);
            }
            GUILayout.EndVertical();
            EditorGUILayout.EndScrollView();
            if (Event.current.type == EventType.Repaint) samples++;
        }

        public void Tick()
        {
            if (EditorApplication.timeSinceStartup < next) return;
            next = EditorApplication.timeSinceStartup + 1;
            if (errors != 0 || geometryErrors != 0 || (step > 0 && samples <= previous))
            {
                Debug.LogError("RUNITY_077_GRAPH_FAIL step=" + step + " errors=" + errors);
                EditorApplication.Exit(1);
                return;
            }
            Debug.Log("RUNITY_077_GRAPH step=" + step + " samples=" + samples + " dark=" + EditorGUIUtility.isProSkin + " totalMs=" + elapsed.ToString("F2") + " peakMs=" + peak.ToString("F2") + " geometrySamples=" + geometrySamples + " deferred=" + deferred);
            previous = samples;
            if (step++ >= 8)
            {
                if (geometrySamples == 0) { Debug.LogError("RUNITY_077_NO_GEOMETRY_SAMPLES"); EditorApplication.Exit(1); return; }
                Debug.Log("RUNITY_077_GRAPH_PASS");
                EditorApplication.Exit(0);
                return;
            }
            Repaint();
        }

        void OnDisable()
        {
            Application.logMessageReceived -= Log;
            EditorApplication.update -= Tick;
            sampleField?.SetValue(null, null);
            neighborField?.SetValue(null, null);
            deferredField?.SetValue(null, null);
            if (imageA != null) Object.DestroyImmediate(imageA);
            if (imageB != null) Object.DestroyImmediate(imageB);
            if (editors != null) foreach (var e in editors) if (e != null) Object.DestroyImmediate(e);
            if (a != null) Object.DestroyImmediate(a);
            if (b != null) Object.DestroyImmediate(b);
        }
    }
}
#endif
