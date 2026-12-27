#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

public static class Stage127ContextCopy
{
    // Проверяет именно стандартное копирование Unity на двух независимых объектах.
    public static void Run()
    {
        GameObject источник = new GameObject("Источник");
        GameObject цель = new GameObject("Цель");
        try
        {
            var обёртка = источник.AddComponent<ФизическоеТело2D>();
            var приёмник = цель.AddComponent<ФизическоеТело2D>();
            источник.GetComponent<Rigidbody2D>().mass = 7;
            цель.GetComponent<Rigidbody2D>().mass = 2;
            if (!ComponentUtility.CopyComponent(обёртка) || !ComponentUtility.PasteComponentValues(приёмник))
                throw new InvalidOperationException("Unity не скопировала компонент.");
            float масса = цель.GetComponent<Rigidbody2D>().mass;
            Debug.Log($"Runity 1.27: масса Rigidbody2D после стандартного копирования обёртки = {масса}; ожидалась 7.");
            if (Mathf.Approximately(масса, 7))
                Debug.Log("Стандартное копирование переносит проверенную настройку.");
            else
                Debug.LogWarning("Стандартное копирование обёртки не переносит массу Rigidbody2D.");

            var flags = BindingFlags.Static | BindingFlags.NonPublic;
            object Call(string method, Component component) =>
                typeof(ДействияRunity).GetMethod(method, flags).Invoke(null, new object[] { new MenuCommand(component) });
            Call("КопироватьОригинал", обёртка);
            if (!(bool)Call("МожноВставитьОригинал", приёмник))
                throw new Exception("Native paste should be available.");
            Undo.IncrementCurrentGroup();
            Call("ВставитьОригинал", приёмник);
            Undo.FlushUndoRecordObjects();
            var body = цель.GetComponent<Rigidbody2D>();
            if (!Mathf.Approximately(body.mass, 7)) throw new Exception("Native paste did not transfer mass.");
            Undo.PerformUndo();
            if (!Mathf.Approximately(body.mass, 2)) throw new Exception("Native paste Undo failed.");
            Undo.PerformRedo();
            if (!Mathf.Approximately(body.mass, 7)) throw new Exception("Native paste Redo failed.");
            Debug.Log("RUNITY_127_CONTEXT_COPY_PASS");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(источник);
            UnityEngine.Object.DestroyImmediate(цель);
        }
    }
}
#endif
