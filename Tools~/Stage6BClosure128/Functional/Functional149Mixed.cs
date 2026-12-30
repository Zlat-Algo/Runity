#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class Functional149Mixed
{
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static void Check(bool ok, string why) { if (!ok) throw new Exception(why); }
    public static void RunAndPlay()
    {
        try { Stage127ContextCopy.Run(); Run(); Functional149Runner.Play(); }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Replace('\\','/').Contains("/RunityTemp/"))
            throw new Exception("Isolated batch only");
        var src = new GameObject("Event source");
        var dst = new GameObject("Event destination");
        var target = new GameObject("Bound target");
        try
        {
            var a = src.AddComponent<Здоровье>();
            var b = dst.AddComponent<Здоровье>();
            var t = target.AddComponent<Здоровье>();
            t.максимальное = 23;
            var variants = (IEnumerable)typeof(Событие).GetMethod("Варианты", Flags).Invoke(null, new object[]{target});
            string signature = null;
            foreach (var v in variants)
            {
                var m = (MemberInfo)v.GetType().GetField("член", Flags | BindingFlags.Instance).GetValue(v);
                if (m.DeclaringType == typeof(Здоровье) && m.Name == "текущее")
                    signature = (string)typeof(Событие).GetMethod("Подпись", Flags).Invoke(null, new[]{v});
            }
            Check(signature != null, "Missing target signature");
            var source = new ИсточникЗначения(); source.Назначить(t, "максимальное");
            var ev = new Событие { объект = target, компонентЦели = t, сигнатура = signature,
                типЦели = (string)typeof(Событие).GetMethod("ИмяТипа", Flags).Invoke(null, new object[]{typeof(Здоровье)}),
                _int = 4, аргументыИзИсточников = new List<ПривязкаАргументаСобытия> {
                    new ПривязкаАргументаСобытия { режим = РежимАргументаСобытия.ИзКомпонента, источник = source } } };
            var field = typeof(Здоровье).GetField("_приУроне", BindingFlags.Instance | BindingFlags.NonPublic);
            field.SetValue(a, new События { события = new List<Событие>{ ev, new Событие { _string = "literal" } } });
            EditorUtility.CopySerialized(a, b);
            var copied = ((События)field.GetValue(b)).события;
            Check(copied.Count == 2 && copied[0].объект == target && copied[0].компонентЦели == t &&
                copied[0].аргументыИзИсточников[0].источник.компонент == t && copied[1]._string == "literal",
                "Event references or literal lost");
            Undo.IncrementCurrentGroup();
            var mixed = new SerializedObject(new UnityEngine.Object[]{a,b});
            var p = mixed.FindProperty("_максимальное");
            Check(p.hasMultipleDifferentValues == false, "Unexpected initial maximum");
            t.максимальное = 31;
            copied[0].Вызвать();
            Check(t.текущее == 31, "Copied source binding did not resolve");
            a.максимальное = 12; b.максимальное = 15;
            mixed.Update(); p = mixed.FindProperty("_максимальное");
            Check(p.hasMultipleDifferentValues, "Mixed selection not detected");
            p.intValue = 19; mixed.ApplyModifiedProperties(); Undo.FlushUndoRecordObjects();
            Check(a.максимальное == 19 && b.максимальное == 19, "Mixed edit failed");
            Undo.PerformUndo();
            Check(a.максимальное == 12 && b.максимальное == 15, "Mixed undo failed");
            Debug.Log("FUNCTIONAL149_MIXED_COPY_PASS");
        }
        finally { UnityEngine.Object.DestroyImmediate(src); UnityEngine.Object.DestroyImmediate(dst); UnityEngine.Object.DestroyImmediate(target); }
    }
}
#endif
