#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class Stage6Acceptance
{
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"),
            "Use an isolated validation project.");
        var root = new GameObject("Stage 6 fixture");
        try
        {
            var body = root.AddComponent<ФизическоеТело>();
            var rb = root.GetComponent<Rigidbody>();
            rb.mass = 3;
            var before = EditorJsonUtility.ToJson(rb);
            var inspector = Editor.CreateEditor(body);
            UnityEngine.Object.DestroyImmediate(inspector);
            Check(EditorJsonUtility.ToJson(rb) == before, "Creating the inspector changed mass.");

            var ui = new GameObject("UI", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            ui.transform.SetParent(root.transform, false);
            var dropdownObject = new GameObject("Dropdown", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Dropdown));
            dropdownObject.transform.SetParent(root.transform, false);
            var dropdown = dropdownObject.AddComponent<ВыпадающийСписок>();
            var native = dropdownObject.GetComponent<Dropdown>();
            native.ClearOptions();
            native.AddOptions(new System.Collections.Generic.List<string> { "Первый", "Повтор", "Повтор" });
            int calls = 0;
            native.onValueChanged.AddListener(_ => calls++);
            dropdown.УстановитьБезСобытия(2);
            Check(native.value == 2 && calls == 0, "Silent selection must preserve duplicate indices.");
            Undo.RecordObject(native, "Select option");
            dropdown.УстановитьБезСобытия(1);
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            Check(native.value == 2, "Dropdown Undo.");
            Undo.PerformRedo();
            Check(native.value == 1, "Dropdown Redo.");

            var machine = root.AddComponent<МашинаСостояний>();
            Check(machine.ДобавитьСостояние("A") && machine.ДобавитьСостояние("B"), "Create states.");
            Check(machine.ДобавитьПереход("A", "B", "Next"), "Create transition.");
            var validation = typeof(МашинаСостояний).GetMethod("ОшибкаКонфигурации", BindingFlags.Instance | BindingFlags.NonPublic);
            Check(validation != null && validation.Invoke(machine, null) == null, "State configuration.");
            Debug.Log("RUNITY_STAGE6_ACCEPTANCE_PASS");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }
}
#endif
