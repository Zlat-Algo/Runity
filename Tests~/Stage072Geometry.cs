#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Stage072Geometry
{
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    public static void Open()
    {
        if (!Application.dataPath.Contains("/RunityTemp/")) throw new Exception("Use a validation project.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("Проверка геометрии событий");
        var body = go.AddComponent<ФизическоеТело2D>();
        go.AddComponent<Передвижение2D>();
        var probe = go.AddComponent<Stage060Probe>();
        var action = typeof(Stage060LogicPresentation).GetMethod("Action", Flags);
        Событие Make(string name) => (Событие)action.Invoke(null, new object[] { probe, name });
        var source = new ИсточникЗначения();
        source.Назначить(go.transform, "forward");
        var compare = new УсловиеСобытия {
            левый = new ОперандУсловияСобытия { вид = ВидОперандаУсловия.Направление3D, направление3D = Vector3.forward },
            правый = new ОперандУсловияСобытия { вид = ВидОперандаУсловия.Источник, источник = source } };
        var group = new УсловиеСобытия { вид = ВидУсловияСобытия.И, условия = new List<УсловиеСобытия> {
            new УсловиеСобытия { вид = ВидУсловияСобытия.Не, условия = new List<УсловиеСобытия> { compare } },
            new УсловиеСобытия { вид = ВидУсловияСобытия.Или, условия = new List<УсловиеСобытия> { compare } } } };
        using var data = new SerializedObject(body);
        var contact = data.FindProperty("_приПродолженииСтолкновения");
        var overlap = data.FindProperty("_приПродолженииПересечения");
        contact.FindPropertyRelative("события").arraySize = 3;
        var list = contact.FindPropertyRelative("события");
        // SerializedProperty has no boxed value for these classes. Set fields through JSON.
        var events = new События { события = new List<Событие> { Make("Завершить"), Make("Записать"),
            new Событие { поИмени = true, имяОбъекта = go.name, логика = new ЛогикаСобытия { условие = group } } } };
        Set(contact, events);
        Set(overlap, new События { события = new List<Событие> { Make("Завершить") } });
        data.ApplyModifiedProperties();
        typeof(ФизическоеТело2D).GetField("eventFoldout", Flags).SetValue(body, true);
        Selection.activeGameObject = go;
        data.Update();
        var labels = typeof(Событие).Assembly.GetType("ПодписиЛогикиСобытия");
        var reveal = labels.GetMethod("Раскрыть", Flags);
        var third = data.FindProperty("_приПродолженииСтолкновения.события.Array.data[2]");
        reveal.Invoke(null, new object[] { third, true });
        var condition = third.FindPropertyRelative("логика.условие");
        reveal.Invoke(null, new object[] { condition, true });
        Debug.Log("RUNITY_1261_GRAPHICAL_FIXTURE ready");
    }

    static void Set(SerializedProperty target, События value)
    {
        var field = typeof(ФизическоеТело2D).GetField(target.name, Flags);
        field.SetValue(target.serializedObject.targetObject, value);
        target.serializedObject.Update();
    }
}
#endif
#if UNITY_EDITOR
public static class Stage072HeightChecks
{
    [UnityEditor.MenuItem("Runity Validation/Check event heights")]
    static void Open() => UnityEditor.EditorWindow.GetWindow<HeightWindow>("Event heights");
    public sealed class HeightWindow : UnityEditor.EditorWindow
    {
        void OnGUI()
        {
            if (UnityEngine.GUILayout.Button("Check selected fixture")) Run();
        }
    }
    public static void Run()
    {
        var go = UnityEditor.Selection.activeGameObject;
        var body = go == null ? null : go.GetComponent<ФизическоеТело2D>();
        if (body == null) throw new System.Exception("Select the geometry fixture.");
        using var data = new UnityEditor.SerializedObject(body);
        var root = data.FindProperty("_приПродолженииСтолкновения");
        var items = root.FindPropertyRelative("события");
        var assembly = typeof(Событие).Assembly;
        var listDrawer = (UnityEditor.PropertyDrawer)System.Activator.CreateInstance(assembly.GetType("СобытияDrawer"), true);
        var eventDrawer = (UnityEditor.PropertyDrawer)System.Activator.CreateInstance(assembly.GetType("СобытиеDrawer"), true);
        var labels = assembly.GetType("ПодписиЛогикиСобытия");
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static |
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        var scope = labels.GetNestedType("ШиринаПоля", flags).GetConstructor(flags, null, new[] { typeof(float) }, null);
        var reveal = labels.GetMethod("Раскрыть", flags);
        var condition = items.GetArrayElementAtIndex(2).FindPropertyRelative("логика.условие");
        foreach (float width in new[] { 260f, 340f, 600f, 1200f })
        {
            using var widthScope = (System.IDisposable)scope.Invoke(new object[] { width });
            foreach (bool open in new[] { true, false, true, false })
            {
                reveal.Invoke(null, new object[] { condition, open });
                float expected = UnityEditor.EditorGUIUtility.singleLineHeight + 4;
                for (int i = 0; i < items.arraySize; i++)
                {
                    using var childWidth = (System.IDisposable)scope.Invoke(new object[] { width - 48 });
                    expected += eventDrawer.GetPropertyHeight(items.GetArrayElementAtIndex(i), UnityEngine.GUIContent.none) + 4;
                }
                float actual = listDrawer.GetPropertyHeight(root, UnityEngine.GUIContent.none);
                if (UnityEngine.Mathf.Abs(expected - actual) > .1f)
                    throw new System.Exception($"Width {width}: expected {expected}, got {actual}");
            }
        }
        UnityEngine.Debug.Log("RUNITY_072_HEIGHT_CHECKS PASS");
    }
}
#endif
