#if UNITY_EDITOR
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Открывает отдельную несохранённую сцену только в проверочном проекте.
public static class Stage071VisualEvents
{
    [MenuItem("Runity Validation/Close visual validation")]
    public static void Close()
    {
        if (Application.dataPath.Contains("/RunityTemp/")) EditorApplication.Exit(0);
    }

    public static void Open()
    {
        if (!Application.dataPath.Contains("/RunityTemp/")) throw new System.Exception("Use a validation project.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var player = new GameObject("Игрок");
        var probe = player.AddComponent<Stage060Probe>();
        var body = player.AddComponent<Rigidbody>();
        var source = new ИсточникЗначения();
        source.Назначить(body, "useGravity");
        var simple = new УсловиеСобытия {
            левый = new ОперандУсловияСобытия { вид = ВидОперандаУсловия.Источник, источник = source },
            правый = new ОперандУсловияСобытия { вид = ВидОперандаУсловия.Флажок, флажок = true } };
        var group = new УсловиеСобытия { вид = ВидУсловияСобытия.Или };
        for (int i = 0; i < 4; i++)
            group.условия.Add(new УсловиеСобытия { вид = ВидУсловияСобытия.Не,
                условия = new List<УсловиеСобытия> { simple } });
        var action = typeof(Stage060LogicPresentation).GetMethod("Action", BindingFlags.Static | BindingFlags.NonPublic);
        Событие Make(string name) => (Событие)action.Invoke(null, new object[] { probe, name });
        probe.события = new События { события = new List<Событие> {
            Make("Завершить"),
            new Событие { поИмени = true, имяОбъекта = "Игрок", логика = new ЛогикаСобытия {
                условие = simple, ветвление = true,
                далее = new События { события = new List<Событие> { Make("Записать") } },
                иначе = new События { события = new List<Событие> { Make("Завершить") } } } },
            new Событие { поИмени = true, имяОбъекта = "Не найден", логика = new ЛогикаСобытия {
                условие = group, ветвление = true, далее = new События(), иначе = new События() } },
            Make("ВыполнитьОченьДлинноеДействиеДляПроверкиОтображенияНазвания"),
            new Событие { объект = player }
        } };
        Selection.activeGameObject = player;
        EditorGUIUtility.PingObject(player);
    }
}

// Измеряет фактический проход Repaint тех же PropertyDrawer в графическом редакторе.
[CustomEditor(typeof(Stage060Probe))]
public sealed class Stage071MeasuredInspector : Editor
{
    int samples;
    long ticks, heap;
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        bool repaint = Event.current.type == EventType.Repaint;
        long start = repaint ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        long memory = repaint ? UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() : 0;
        EditorGUILayout.PropertyField(serializedObject.FindProperty("события"), true);
        if (repaint && samples < 30)
        {
            ticks += System.Diagnostics.Stopwatch.GetTimestamp() - start;
            heap += UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - memory;
            if (++samples == 30)
            {
                Debug.Log($"RUNITY_VISUAL_REPAINT samples={samples} ms={ticks * 1000.0 / System.Diagnostics.Stopwatch.Frequency:F3} monoDelta={heap}");
                var condition = serializedObject.FindProperty("события.события.Array.data[1].логика.условие");
                if (condition != null)
                {
                    var labels = typeof(Событие).Assembly.GetType("ПодписиЛогикиСобытия");
                    var width = labels.GetMethod("ДоступнаяШирина", BindingFlags.Static | BindingFlags.NonPublic);
                    Debug.Log($"RUNITY_VISUAL_LAYOUT width={width.Invoke(null, new object[] { condition })} height={EditorGUI.GetPropertyHeight(condition, true)} view={EditorGUIUtility.currentViewWidth}");
                }
            }
            else Repaint();
        }
        if (serializedObject.ApplyModifiedProperties()) { samples = 0; ticks = 0; heap = 0; }
    }
}
#endif
