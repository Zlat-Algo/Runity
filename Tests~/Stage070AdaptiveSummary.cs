#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class Stage070AdaptiveSummary
{
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    static УсловиеСобытия Tree(int depth)
    {
        if (depth == 0) return new УсловиеСобытия();
        var result = new УсловиеСобытия { вид = ВидУсловияСобытия.Или };
        for (int i = 0; i < 3; i++) result.условия.Add(Tree(depth - 1));
        return result;
    }
    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Contains("/RunityTemp/"), "Use a validation project.");
        var go = new GameObject("Stage070");
        try
        {
            var probe = go.AddComponent<Stage060Probe>();
            var tree = Tree(4);
            tree.условия[0] = new УсловиеСобытия {
                левый = new ОперандУсловияСобытия { вид = ВидОперандаУсловия.Число },
                правый = new ОперандУсловияСобытия { вид = ВидОперандаУсловия.Направление2D } };
            tree.условия[1] = new УсловиеСобытия { вид = ВидУсловияСобытия.Не,
                условия = new List<УсловиеСобытия> { new УсловиеСобытия(), new УсловиеСобытия() } };
            probe.события = new События { события = new List<Событие> {
                new Событие { логика = new ЛогикаСобытия { условие = tree, ветвление = true } } } };
            using var data = new SerializedObject(probe);
            var item = data.FindProperty("события").FindPropertyRelative("события").GetArrayElementAtIndex(0);
            var method = typeof(Событие).Assembly.GetType("ПодписиЛогикиСобытия").GetMethod("СводкаСобытия",
                BindingFlags.Static | BindingFlags.NonPublic);
            string text = (string)method.Invoke(null, new object[] { item });
            Check(text.Length < 500 && text.Contains("Если — иначе"), "Summary expanded with tree size: " + text.Length);
            Check(text.Contains("несовместимы") && text.Contains("Для «Не»"), "Distinct errors lost: " + text);
            var condition = item.FindPropertyRelative("логика").FindPropertyRelative("условие");
            condition.FindPropertyRelative("условия").arraySize = 0;
            data.ApplyModifiedProperties();
            string changed = (string)method.Invoke(null, new object[] { item });
            Check(changed != text && !changed.Contains("несовместимы"), "Cached summary did not update.");
            Debug.Log("RUNITY_STAGE070_SUMMARY_PASS");
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }
}
#endif
