#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

// Скопируйте этот файл и перечисленные тесты в Assets/Editor проверочного проекта.
public static class Stage033Runner
{
    public static void Run()
    {
        int failures = 0;
        foreach (var test in new (string, Action)[] {
            ("032 regression", Stage032Editor.Run), ("033 assets", Stage033Assets.Run),
            ("034 menus", Stage034Menus.Run), ("035 state", Stage035ImageState.Run),
            ("036 shared", Stage036SharedSprite.Run) })
        {
            try { test.Item2(); Debug.Log("PASS " + test.Item1); }
            catch (Exception e) { failures++; Debug.LogError("FAIL " + test.Item1); Debug.LogException(e); }
        }
        Debug.Log("STAGE033_SUITE_FAILURES " + failures);
        EditorApplication.Exit(failures == 0 ? 0 : 1);
    }
}
#endif
