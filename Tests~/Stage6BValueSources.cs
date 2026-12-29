#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class Stage6BValueSources
{
    static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Contains("/RunityTemp/"),
            "Use an isolated validation project.");
        var owner = new GameObject("Value output");
        var first = new GameObject("First value");
        var second = new GameObject("Second value");
        try
        {
            var display = owner.AddComponent<ВыводЗначения>();
            var a = first.AddComponent<Rigidbody>();
            var b = second.AddComponent<Rigidbody>();
            a.mass = 25;
            b.mass = 50;
            display.НазначитьИсточник(a, "mass");
            display.формат = ФорматВыводаЗначения.Проценты;
            display.максимумПоУмолчанию = 100;
            var update = typeof(ВыводЗначения).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
            update.Invoke(display, null);
            Check((string)display.выведено == "25%", "Empty source must use the constant.");
            display.второйИсточник.Назначить(b, "mass");
            using (var data = new SerializedObject(display))
            {
                var source = data.FindProperty("_второйИсточник");
                Check(source.FindPropertyRelative("_объект").objectReferenceValue == second,
                    "Second source object must survive serialization.");
                Check(source.FindPropertyRelative("_компонент").objectReferenceValue == b,
                    "Second source component must survive serialization.");
            }
            update.Invoke(display, null);
            Check((string)display.выведено == "50%", "Percent must use the second source.");
            display.формат = ФорматВыводаЗначения.ДваЗначения;
            update.Invoke(display, null);
            Check((string)display.выведено == "25 / 50", "Pair must use the second source.");
            UnityEngine.Object.DestroyImmediate(b);
            update.Invoke(display, null);
            Check((string)display.выведено == "25 / н/д", "Broken binding must not use the constant.");
            display.второйИсточник.Очистить();
            update.Invoke(display, null);
            Check((string)display.выведено == "25 / 100", "Clearing the source must restore the constant.");
            Debug.Log("RUNITY_STAGE6B_VALUE_SOURCES_PASS");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(owner);
            UnityEngine.Object.DestroyImmediate(first);
            UnityEngine.Object.DestroyImmediate(second);
        }
    }
}
#endif
