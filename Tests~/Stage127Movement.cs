#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Stage127Movement
{
    const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    static void Set(object obj, string field, object value) => obj.GetType().GetField(field, Fields).SetValue(obj, value);
    static void Call(object obj, string method) => obj.GetType().GetMethod(method, Fields).Invoke(obj, null);

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"),
            "Use isolated validation project.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("Movement");
        var player = go.AddComponent<Персонаж>();
        var run = go.AddComponent<Бег>();
        Call(run, "НайтиДвижение");
        Check(run.оригинал == player, "Single movement auto binding.");
        var nav = go.AddComponent<НавигационныйАгент>();
        Call(run, "НайтиДвижение");
        Check(run.оригинал == null, "Multiple movement must require selection.");
        Set(run, "_движение", nav);
        Call(run, "НайтиДвижение");
        Check(run.оригинал == nav, "Explicit movement selection.");
        player.скорость = 5;
        player.УстановитьДобавку(run, 2);
        Check(Mathf.Approximately(player.целеваяСкорость, 7), "Run addition.");
        player.скорость = 9;
        Check(Mathf.Approximately(player.целеваяСкорость, 11), "Base speed changed during run.");
        player.УдалитьДобавку(run);
        Check(Mathf.Approximately(player.целеваяСкорость, 9), "Stopping run preserves base speed.");

        var jump = go.AddComponent<Прыжок>();
        Call(jump, "НайтиТело");
        Check(jump.оригинал == null, "Character and navigation do not imply a rigidbody jump.");
        var body3 = go.AddComponent<ФизическоеТело>();
        var body2 = go.AddComponent<ФизическоеТело2D>();
        Call(jump, "НайтиТело");
        Check(jump.оригинал == null, "Multiple rigidbodies require selection.");
        Set(jump, "_тело", body2);
        Call(jump, "НайтиТело");
        Check(jump.оригинал == body2, "Explicit 2D jump body.");

        var camera = new GameObject("Camera", typeof(Camera));
        camera.tag = "MainCamera";
        var orbit = camera.AddComponent<КамераВокругИгрока>();
        orbit.цель = go.transform;
        Set(orbit, "инициализирована", true);
        Set(orbit, "поворот", 45f);
        Vector3 direction = КамераВокругИгрока.НаправлениеДвижения(go.transform);
        go.transform.rotation = Quaternion.Euler(0, 120, 0);
        Check(Vector3.Angle(direction, КамераВокругИгрока.НаправлениеДвижения(go.transform)) < 0.01f,
            "Camera-relative input must not depend on model yaw.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Debug.Log("RUNITY_127_MOVEMENT_PASS");
    }
}
#endif
