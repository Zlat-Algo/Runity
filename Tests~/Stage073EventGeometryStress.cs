#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Copy this file and Stage060Probe/Stage060LogicPresentation into an isolated
// validation project. Open the menu to exercise real drawers at several widths.
public static class Stage073EventGeometryStress
{
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static readonly float[] Widths = { 260, 340, 600, 1000 };
    static bool Outside(Rect allocated, Rect used)
    {
        const float tolerance = 0.75f;
        return used.yMin < allocated.yMin - tolerance || used.yMax > allocated.yMax + tolerance ||
            used.xMin < allocated.xMin - tolerance || used.xMax > allocated.xMax + tolerance;
    }
    static bool Excess(Rect allocated, Rect used) => allocated.height - used.height > 32f;
    static bool Overlap(Rect first, Rect second) =>
        first.yMax > second.yMin + 0.75f && first.xMin < second.xMax && second.xMin < first.xMax;

    [MenuItem("Runity Validation/Event geometry stress fixture")]
    public static void Open()
    {
        if (!Application.dataPath.Contains("/RunityTemp/")) throw new Exception("Use an isolated validation project.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("Event geometry stress");
        var body = go.AddComponent<ФизическоеТело2D>();
        go.AddComponent<Передвижение2D>();
        var probe = go.AddComponent<Stage060Probe>();
        var source = new ИсточникЗначения();
        var colliderObject = new GameObject("Collider source");
        colliderObject.transform.SetParent(go.transform, false);
        var collider = colliderObject.AddComponent<BoxCollider>();
        source.Назначить(collider, "enabled");
        var comparison = new УсловиеСобытия {
            левый = new ОперандУсловияСобытия { вид = ВидОперандаУсловия.Источник, источник = source },
            правый = new ОперандУсловияСобытия { вид = ВидОперандаУсловия.Флажок, флажок = true }
        };
        УсловиеСобытия Tree(int depth)
        {
            if (depth == 0) return new УсловиеСобытия {
                левый = new ОперандУсловияСобытия { вид = ВидОперандаУсловия.Число, число = 2 },
                правый = new ОперандУсловияСобытия { вид = ВидОперандаУсловия.Число, число = 3 } };
            return new УсловиеСобытия { вид = depth == 1 ? ВидУсловияСобытия.Не :
                depth == 2 ? ВидУсловияСобытия.Или : ВидУсловияСобытия.И,
                условия = depth == 1 ? new List<УсловиеСобытия> { Tree(depth - 1) } :
                    new List<УсловиеСобытия> { Tree(depth - 1), comparison } };
        }
        var action = typeof(Stage060LogicPresentation).GetMethod("Action", Flags);
        Событие Make(string name) => (Событие)action.Invoke(null, new object[] { probe, name });
        События Events() {
            var item = Make("Записать");
            item.аргументыИзИсточников = new List<ПривязкаАргументаСобытия> {
                new ПривязкаАргументаСобытия { режим = РежимАргументаСобытия.ИзКомпонента, источник = source } };
            item.логика = new ЛогикаСобытия { условие = Tree(3), ветвление = true,
                далее = new События { события = new List<Событие> { Make("Завершить") } },
                иначе = new События { события = new List<Событие> { Make("Записать") } } };
            return new События { события = new List<Событие> {
                Make("Завершить"), item, new Событие { поИмени = true, имяОбъекта = go.name } } };
        }
        probe.события = Events();
        foreach (string field in new[] { "_приНачалеСтолкновения", "_приПродолженииСтолкновения", "_приНачалеПересечения" })
            typeof(ФизическоеТело2D).GetField(field, Flags).SetValue(body, Events());
        typeof(ФизическоеТело2D).GetField("eventFoldout", Flags).SetValue(body, true);
        Reveal(body, "_приНачалеСтолкновения");
        Reveal(body, "_приПродолженииСтолкновения");
        Reveal(body, "_приНачалеПересечения");
        Reveal(probe, "события");
        Selection.activeGameObject = go;
        EditorGUIUtility.PingObject(go);
        StressWindow.ShowWindow();
    }

    static void Reveal(Component component, string root, int levels = 3)
    {
        var type = typeof(Событие).Assembly.GetType("ПодписиЛогикиСобытия");
        var reveal = type.GetMethod("Раскрыть", Flags);
        using var data = new SerializedObject(component);
        void Open(SerializedProperty p, bool value) => reveal.Invoke(null, new object[] { p, value });
        void Condition(SerializedProperty p, int depth)
        {
            if (p == null || depth > 8) return;
            Open(p, depth < levels);
            var children = p.FindPropertyRelative("условия");
            if (children == null) return;
            for (int i = 0; i < children.arraySize; i++) Condition(children.GetArrayElementAtIndex(i), depth + 1);
        }
        var list = data.FindProperty(root);
        if (list == null) return;
        Open(list, true);
        var events = list.FindPropertyRelative("события");
        for (int i = 0; i < events.arraySize; i++)
        {
            var item = events.GetArrayElementAtIndex(i);
            Open(item, i == 1 && levels > 0);
            if (i == 1) Condition(item.FindPropertyRelative("логика.условие"), 0);
        }
    }

    public sealed class StressWindow : EditorWindow
    {
        int widthIndex, samples, errors, depth = 3;
        float lastDrawWidth;
        int lastDrawWidthIndex = -1, lastDrawDepth = -1;
        bool expanded = true, fullInspectors = true;
        Vector2 scroll;
        FieldInfo sampleField, neighborField, deferredField;
        int deferred;
        string lastError = "";
        GameObject inspected;
        readonly List<UnityEditor.Editor> editors = new List<UnityEditor.Editor>();
        [MenuItem("Runity Validation/Event geometry monitor")]
        public static void ShowWindow() => GetWindow<StressWindow>("Event geometry");
        void OnEnable()
        {
            var type = typeof(Событие).Assembly.GetType("EventGeometryAudit");
            sampleField = type?.GetField("Sample", Flags);
            neighborField = type?.GetField("Neighbors", Flags);
            deferredField = type?.GetField("Deferred", Flags);
            Undo.undoRedoPerformed += ResetCounters;
        }
        void OnDisable()
        {
            Undo.undoRedoPerformed -= ResetCounters;
            Detach();
            ClearEditors();
        }
        void ClearEditors()
        {
            foreach (var editor in editors) if (editor != null) UnityEngine.Object.DestroyImmediate(editor);
            editors.Clear();
            inspected = null;
        }
        void EnsureEditors(GameObject go)
        {
            if (inspected == go) return;
            ClearEditors();
            inspected = go;
            foreach (var component in go.GetComponents<Component>())
                if (component is ФизическоеТело2D || component is Передвижение2D || component is Stage060Probe)
                    editors.Add(UnityEditor.Editor.CreateEditor(component));
        }
        void ResetCounters() { samples = errors = deferred = 0; lastError = ""; Repaint(); }
        void Sample(string path, Rect allocated, Rect used)
        {
            if (Event.current == null || Event.current.type != EventType.Repaint) return;
            samples++;
            if (Outside(allocated, used))
                Fail($"Outside allocation: {path} allocated={allocated} used={used}");
            if (Excess(allocated, used))
                Fail($"Excess height: {path} allocated={allocated} used={used}");
        }
        void Neighbors(string path, Rect first, Rect second)
        {
            if (Event.current == null || Event.current.type != EventType.Repaint) return;
            if (Overlap(first, second))
                Fail($"Overlapping neighbors: {path} first={first} second={second}");
        }
        void Fail(string message)
        {
            if (++errors <= 30) Debug.LogWarning("RUNITY_073 " + message);
            lastError = message;
        }
        void Deferred(string path)
        {
            if (Event.current != null && Event.current.type == EventType.Repaint) deferred++;
        }
        void Attach()
        {
            deferredField?.SetValue(null, (Action<string>)Deferred);
            sampleField?.SetValue(null, (Action<string, Rect, Rect>)Sample);
            neighborField?.SetValue(null, (Action<string, Rect, Rect>)Neighbors);
        }
        void Detach()
        {
            deferredField?.SetValue(null, null);
            sampleField?.SetValue(null, null);
            neighborField?.SetValue(null, null);
        }
        public void SetDepth(int value)
        {
            depth = Mathf.Clamp(value, 0, 3);
            var go = Selection.activeGameObject;
            if (go == null) return;
            var body = go.GetComponent<ФизическоеТело2D>();
            if (body != null)
                foreach (string field in new[] { "_приНачалеСтолкновения", "_приПродолженииСтолкновения", "_приНачалеПересечения" })
                    Reveal(body, field, depth);
            var probe = go.GetComponent<Stage060Probe>();
            if (probe != null) Reveal(probe, "события", depth);
            Repaint();
        }
        void OnGUI()
        {
            EditorGUILayout.LabelField($"Samples {samples}   Errors {errors}   Deferred {deferred}");
            if (sampleField == null || neighborField == null)
                EditorGUILayout.HelpBox("Geometry audit hooks are missing.", MessageType.Error);
            if (errors > 0) EditorGUILayout.HelpBox(lastError, MessageType.Error);
            widthIndex = GUILayout.Toolbar(widthIndex, new[] { "260", "340", "600", "1000" });
            int newDepth = GUILayout.Toolbar(depth, new[] { "Actions", "Event", "Groups", "Nested" });
            if (newDepth != depth) SetDepth(newDepth);
            fullInspectors = EditorGUILayout.Toggle("Full component inspectors", fullInspectors);
            if (!fullInspectors) expanded = EditorGUILayout.Toggle("Expand event groups", expanded);
            if (GUILayout.Button("Reset counters")) ResetCounters();
            var go = Selection.activeGameObject;
            if (go == null) return;
            scroll = EditorGUILayout.BeginScrollView(scroll);
            Attach();
            try
            {
                // Width is constrained at the actual GUI group, so GUILayout and
                // PropertyDrawer receive the same available space.
                Rect drawArea = EditorGUILayout.BeginVertical(GUILayout.Width(Widths[widthIndex]));
                if (fullInspectors)
                {
                    EnsureEditors(go);
                    foreach (var editor in editors)
                    {
                        if (editor == null) continue;
                        EditorGUILayout.LabelField(editor.target.GetType().Name, EditorStyles.boldLabel);
                        editor.OnInspectorGUI();
                    }
                }
                else foreach (var component in go.GetComponents<Component>())
                {
                    if (!(component is ФизическоеТело2D) && !(component is Stage060Probe)) continue;
                    using var data = new SerializedObject(component);
                    data.Update();
                    var iterator = data.GetIterator();
                    bool enter = true;
                    while (iterator.NextVisible(enter))
                    {
                        enter = false;
                        if (iterator.type != nameof(События)) continue;
                        iterator.isExpanded = expanded;
                        EditorGUILayout.PropertyField(iterator, true);
                    }
                    data.ApplyModifiedProperties();
                }
                EditorGUILayout.EndVertical();
                if (Event.current.type == EventType.Repaint)
                {
                    lastDrawWidth = drawArea.width;
                    lastDrawWidthIndex = widthIndex;
                    lastDrawDepth = depth;
                }
            }
            finally { Detach(); }
            EditorGUILayout.EndScrollView();
        }
    }

    public static void RunLifecycle()
    {
        if (!Application.isBatchMode || !Application.dataPath.Contains("/RunityTemp/"))
            throw new Exception("Use an isolated batch validation project.");
        var go = new GameObject("Event lifecycle stress");
        try
        {
            // Negative controls reproduce the two visible failure modes.
            var allocated = new Rect(0, 0, 300, 20);
            if (Outside(allocated, allocated) || !Outside(allocated, new Rect(0, 0, 300, 40)) ||
                !Excess(new Rect(0, 0, 300, 100), allocated) ||
                !Overlap(allocated, new Rect(0, 16, 300, 20)) ||
                Overlap(allocated, new Rect(0, 20, 300, 20)))
                throw new Exception("Geometry checker negative control failed.");
            var probe = go.AddComponent<Stage060Probe>();
            probe.события = new События { события = new List<Событие> { new Событие(), new Событие() } };
            using var data = new SerializedObject(probe);
            const string path = "события.события";
            void Edit(Action<SerializedProperty> operation)
            {
                Undo.IncrementCurrentGroup();
                data.Update();
                operation(data.FindProperty(path));
                data.ApplyModifiedProperties();
            }
            int Count() { data.Update(); return data.FindProperty(path).arraySize; }
            Edit(p => p.arraySize++);
            if (Count() != 3) throw new Exception("Add failed.");
            Edit(p => p.DeleteArrayElementAtIndex(1));
            if (Count() != 2) throw new Exception("Delete failed.");
            Edit(p => p.GetArrayElementAtIndex(0).FindPropertyRelative("логика").managedReferenceValue =
                new ЛогикаСобытия { условие = new УсловиеСобытия { вид = ВидУсловияСобытия.И } });
            Undo.PerformUndo();
            data.Update();
            Undo.PerformRedo();
            data.Update();
            var logic = data.FindProperty(path).GetArrayElementAtIndex(0).FindPropertyRelative("логика");
            if (!(logic.managedReferenceValue is ЛогикаСобытия)) throw new Exception("Redo lost replacement.");
            Edit(p => p.GetArrayElementAtIndex(0).FindPropertyRelative("логика").managedReferenceValue = null);
            data.Update();
            if (data.FindProperty(path).GetArrayElementAtIndex(0).FindPropertyRelative("логика").managedReferenceValue != null)
                throw new Exception("Removal failed.");
            Debug.Log("RUNITY_073_LIFECYCLE PASS");
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }
}
#endif
