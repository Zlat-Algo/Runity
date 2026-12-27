#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// Copy Stage060Probe and Stage081CatalogProbe into a runtime fixture folder.
// Copy Stage060LogicPresentation and Stage073EventGeometryStress
// into an isolated validation project alongside this test.
public static class Stage083SemanticGraphic
{
    static EditorWindow window;
    static int step, previous;
    static double next;
    static readonly float[] widths = { 260, 340, 600, 1000 };
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    public static void Run()
    {
        if (!Application.dataPath.Contains("/RunityTemp/")) throw new Exception("Use isolated validation project");
        try
        {
            Stage073EventGeometryStress.Open();
            var go = Selection.activeGameObject;
            var probe = go.AddComponent<Stage081CatalogProbe>();
            var events = go.GetComponent<Stage060Probe>().события;
            var catalog = typeof(Событие);
            const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            var variants = (IEnumerable)catalog.GetMethod("Варианты", flags).Invoke(null, new object[] { go });
            foreach (object variant in variants)
            {
                var t = variant.GetType();
                var member = (MemberInfo)t.GetField("член", flags).GetValue(variant);
                if (member.DeclaringType != typeof(Stage081CatalogProbe) ||
                    member.Name != "УстановитьРежим" && member.Name != "УстановитьМетки") continue;
                var item = new Событие { объект = go, компонентЦели = probe,
                    типЦели = (string)catalog.GetMethod("ИмяТипа", flags).Invoke(null, new object[] { probe.GetType() }),
                    сигнатура = (string)catalog.GetMethod("Подпись", flags).Invoke(null, new[] { variant }),
                    _int = (int)РежимФизическогоТела.Динамичное };
                if (member.Name == "УстановитьМетки")
                {
                    probe.ИсточникТегов = new Теги("Player");
                    var source = new ИсточникЗначения();
                    source.Назначить(probe, "ИсточникТегов");
                    item.аргументыИзИсточников = new List<ПривязкаАргументаСобытия> {
                        new ПривязкаАргументаСобытия { режим = РежимАргументаСобытия.ИзКомпонента, источник = source } };
                }
                events.события.Add(item);
            }
            window = Resources.FindObjectsOfTypeAll<EditorWindow>().First(w => w.GetType().Name == "StressWindow");
            EditorApplication.update += Tick;
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup < next) return;
            next = EditorApplication.timeSinceStartup + 0.8;
            var t = window.GetType();
            int samples = (int)t.GetField("samples", Flags).GetValue(window);
            int errors = (int)t.GetField("errors", Flags).GetValue(window);
            if (errors != 0) throw new Exception("Geometry errors: " + errors);
            if (step > 0)
            {
                int index = step - 1;
                int widthIndex = (int)t.GetField("lastDrawWidthIndex", Flags).GetValue(window);
                int depth = (int)t.GetField("lastDrawDepth", Flags).GetValue(window);
                float width = (float)t.GetField("lastDrawWidth", Flags).GetValue(window);
                if (samples <= previous || widthIndex != index % 4 || depth != index / 4 ||
                    Mathf.Abs(width - widths[index % 4]) > 2)
                    throw new Exception("Missing repaint at " + index);
            }
            previous = samples;
            if (step >= 16) { Debug.Log("RUNITY_083_GRAPH_PASS dark=" + EditorGUIUtility.isProSkin + " samples=" + samples); EditorApplication.Exit(0); return; }
            t.GetField("widthIndex", Flags).SetValue(window, step % 4);
            t.GetMethod("SetDepth", Flags).Invoke(window, new object[] { step / 4 });
            window.Repaint();
            step++;
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
}
#endif
