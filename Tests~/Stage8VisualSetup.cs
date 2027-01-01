#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Stage8VisualSetup
{
    static string Name(Type t) => t.Assembly.GetName().Name + ":" + t.FullName;

    [InitializeOnLoadMethod]
    static void OpenForReview()
    {
        if (Environment.GetEnvironmentVariable("RUNITY_STAGE8_VISUAL") != "1") return;
        EditorApplication.delayCall += () =>
        {
            if (!Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/")) return;
            EditorSceneManager.OpenScene("Assets/Stage8Visual.unity");
            Selection.activeGameObject = GameObject.Find("Stage 8 — событие");
        };
    }

    [MenuItem("Runity/Development/Stage 8/Prepare visual scene")]
    public static void Run()
    {
        if (!Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"))
            throw new InvalidOperationException("Use isolated project.");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var target = new GameObject("Счётчик").AddComponent<Счётчик>();
        var host = new GameObject("Stage 8 — событие").AddComponent<Stage8VisualHost>();
        var member = typeof(Счётчик).GetProperty(nameof(Счётчик.начальное));
        host.действие = new Событие
        {
            объект = target.gameObject, компонентЦели = target, компонент = "Счётчик/начальное",
            типЦели = Name(typeof(Счётчик)),
            сигнатура = Name(member.DeclaringType) + "|" + member.Name + "|P|" + Name(member.PropertyType),
            числоваяОперация = ЧисловаяОперацияСобытия.Прибавить, _int = 1
        };
        EditorUtility.SetDirty(host);
        EditorSceneManager.SaveScene(scene, "Assets/Stage8Visual.unity");
        Selection.activeGameObject = host.gameObject;
    }
}
#endif
