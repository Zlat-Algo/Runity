#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
public static class Stage076EventGraphic
{
    static EditorWindow window;
    static int step, total;
    static readonly float[] widths = { 260, 340, 600, 1000 };
    static double next;
    const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    public static void Run()
    {
        try {
            Stage073EventGeometryStress.RunLifecycle();
            Stage073EventGeometryStress.Open();
            window = Resources.FindObjectsOfTypeAll<EditorWindow>().First(w => w.GetType().Name == "StressWindow");
            EditorApplication.update += Tick;
        } catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
    static void Tick()
    {
        try {
            if (EditorApplication.timeSinceStartup < next) return;
            next = EditorApplication.timeSinceStartup + 0.8;
            var t = window.GetType();
            int samples = (int)t.GetField("samples", F).GetValue(window);
            int errors = (int)t.GetField("errors", F).GetValue(window);
            Debug.Log("RUNITY_076_GRAPH " + step + " samples=" + samples + " errors=" + errors);
            if (errors != 0) { EditorApplication.Exit(1); return; }
            if (step > 0)
            {
                int drawnWidth = (int)t.GetField("lastDrawWidthIndex", F).GetValue(window);
                int drawnDepth = (int)t.GetField("lastDrawDepth", F).GetValue(window);
                float width = (float)t.GetField("lastDrawWidth", F).GetValue(window);
                int expected = step - 1;
                if (samples <= total || drawnWidth != expected % 4 || drawnDepth != expected / 4
                    || Mathf.Abs(width - widths[expected % 4]) > 2)
                {
                    Debug.LogError("RUNITY_076_GRAPH_MISSING_REPAINT step=" + expected + " width=" + width
                        + " samples=" + samples + " previous=" + total);
                    EditorApplication.Exit(1);
                    return;
                }
            }
            total = samples;
            if (step >= 16) { Debug.Log("RUNITY_076_GRAPH_PASS"); EditorApplication.Exit(0); return; }
            t.GetField("widthIndex", F).SetValue(window, step % 4);
            t.GetMethod("SetDepth", F).Invoke(window, new object[] { step / 4 });
            window.Repaint();
            step++;
        } catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
}

#endif
