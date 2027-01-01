#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Stage8EventIntegration
{
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    static string Name(Type t) => t.Assembly.GetName().Name + ":" + t.FullName;

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"), "Use isolated project");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var target = new GameObject("Target").AddComponent<Счётчик>();
        var source = new GameObject("Source").AddComponent<Счётчик>();
        target.начальное = 10;
        source.начальное = 3;
        var member = typeof(Счётчик).GetProperty(nameof(Счётчик.начальное));
        var action = new Событие
        {
            объект = target.gameObject, компонентЦели = target, компонент = "Счётчик/начальное",
            типЦели = Name(typeof(Счётчик)),
            сигнатура = Name(member.DeclaringType) + "|" + member.Name + "|P|" + Name(member.PropertyType),
            числоваяОперация = ЧисловаяОперацияСобытия.Прибавить, _int = 2
        };
        action.Вызвать();
        Check((int)target.начальное == 12, "constant addition");
        var binding = new ПривязкаАргументаСобытия { режим = РежимАргументаСобытия.ИзКомпонента };
        binding.источник.Назначить(source, member);
        action.аргументыИзИсточников = new List<ПривязкаАргументаСобытия> { binding };
        action.Вызвать();
        Check((int)target.начальное == 15, "dynamic addition");
        action.числоваяОперация = ЧисловаяОперацияСобытия.Присвоить;
        action.аргументыИзИсточников = null;
        action._int = 7;
        action.Вызвать();
        Check((int)target.начальное == 7, "legacy assignment");

        const string path = "Assets/Stage8TestPrefab.prefab";
        var host = new GameObject("Event host").AddComponent<Stage8VisualHost>();
        host.действие = action;
        var prefab = PrefabUtility.SaveAsPrefabAsset(host.gameObject, path);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        var instanceHost = instance.GetComponent<Stage8VisualHost>();
        using (var serialized = new SerializedObject(instanceHost))
        {
            var value = serialized.FindProperty("действие.числоваяОперация");
            int before = value.enumValueIndex;
            value.enumValueIndex = 1;
            serialized.ApplyModifiedProperties();
            Check(PrefabUtility.HasPrefabInstanceAnyOverrides(instance, false), "prefab override");
            Undo.PerformUndo();
            serialized.Update();
            Check(value.enumValueIndex == before, "undo");
            Undo.PerformRedo();
            serialized.Update();
            Check(value.enumValueIndex == 1, "redo");
        }
        using (var multiple = new SerializedObject(new UnityEngine.Object[] { host, instanceHost }))
            Check(multiple.FindProperty("действие.числоваяОперация").hasMultipleDifferentValues,
                "multi-selection must expose mixed event values");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        AssetDatabase.DeleteAsset(path);
        Debug.Log("PASS Stage8EventIntegration");
    }
}
#endif
