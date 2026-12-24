#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class Stage065CameraMovement
{
    const string PlayProbeKey = "Runity.Stage065.PlayProbe";
    static Stage065CameraMovement()
    {
        if (SessionState.GetBool(PlayProbeKey, false)) EditorApplication.update += WatchPlay;
    }

    public static void RunPlay()
    {
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"), "isolated project required");
        CreateScene();
        var probe = new GameObject("Camera play probe").AddComponent<Stage065CameraPlayProbe>();
        probe.player = GameObject.Find("Player").GetComponent<Персонаж>();
        probe.orbit = UnityEngine.Object.FindFirstObjectByType<КамераВокругИгрока>();
        EditorSceneManager.MarkSceneDirty(probe.gameObject.scene);
        EditorSceneManager.SaveScene(probe.gameObject.scene);
        SessionState.SetBool(PlayProbeKey, true);
        SessionState.SetString(PlayProbeKey + ".deadline", DateTime.UtcNow.AddMinutes(3).Ticks.ToString());
        EditorApplication.update += WatchPlay;
        EditorApplication.isPlaying = true;
    }

    static void WatchPlay()
    {
        if (!SessionState.GetBool(PlayProbeKey, false)) { EditorApplication.update -= WatchPlay; return; }
        long.TryParse(SessionState.GetString(PlayProbeKey + ".deadline", "0"), out long deadline);
        if (DateTime.UtcNow.Ticks > deadline)
        {
            SessionState.EraseBool(PlayProbeKey);
            Debug.LogError("STAGE065 PLAY timeout");
            EditorApplication.Exit(1);
            return;
        }
        if (!EditorApplication.isPlaying) return;
        var probe = UnityEngine.Object.FindFirstObjectByType<Stage065CameraPlayProbe>();
        if (probe == null || !probe.finished) return;
        string failure = probe.failure;
        SessionState.EraseBool(PlayProbeKey);
        if (!string.IsNullOrEmpty(failure)) Debug.LogError("STAGE065 PLAY " + failure);
        else Debug.Log("STAGE065 CAMERA PLAY PASS");
        EditorApplication.Exit(string.IsNullOrEmpty(failure) ? 0 : 1);
    }
    static void Check(bool value, string message)
    {
        if (!value) throw new Exception("Stage065: " + message);
    }

    public static void Run()
    {
        var method = typeof(КамераВокругИгрока).GetMethod("ПовернутьЗаДвижением", BindingFlags.Static | BindingFlags.NonPublic);
        var turn = (Func<float, Vector3, float, float>)Delegate.CreateDelegate(typeof(Func<float, Vector3, float, float>), method);
        foreach (int fps in new[] { 30, 60, 144 })
        {
            float dt = 1f / fps;
            foreach (Vector3 input in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right,
                     (Vector3.forward + Vector3.right).normalized })
            {
                float yaw = 0, accumulated = 0;
                for (int i = 0; i < fps * 5; i++)
                {
                    // Движение следующего кадра считается от текущего вида камеры.
                    Vector3 world = Quaternion.Euler(0, yaw, 0) * input;
                    float next = turn(yaw, world, dt);
                    accumulated += Mathf.DeltaAngle(yaw, next);
                    yaw = next;
                }
                if (input == Vector3.forward || input == Vector3.back)
                    Check(Mathf.Abs(accumulated) < 0.1f, "W/S must not spin at " + fps);
                else
                {
                    float sign = input.x > 0 ? 1 : -1;
                    Check(accumulated * sign > 360, "continuous steering at " + fps);
                }
                float stopped = turn(yaw, Vector3.zero, dt);
                Check(Mathf.Abs(Mathf.DeltaAngle(yaw, stopped)) < 0.01f, "stop");
            }
            float manual = 73;
            Vector3 forward = Quaternion.Euler(0, manual, 0) * Vector3.forward;
            Check(Mathf.Abs(Mathf.DeltaAngle(manual, turn(manual, forward, dt))) < 0.01f, "manual heading");
        }
        Debug.Log("STAGE065 CAMERA MOVEMENT PASS");
    }

    // Запускать в проверочном проекте. Сцена сохраняется отдельно для ручной проверки Play Mode.
    public static void CreateScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.localScale = Vector3.one * 10;
        var player = new GameObject("Player");
        player.tag = "Player";
        var character = player.AddComponent<Персонаж>();
        character.относительноЧего = ОтносительноЧегоДвижение.ОтносительноКамеры;
        character.поворачиватьПоДвижению = true;
        var model = GameObject.CreatePrimitive(PrimitiveType.Cube);
        model.name = "Direction";
        UnityEngine.Object.DestroyImmediate(model.GetComponent<Collider>());
        model.transform.SetParent(player.transform, false);
        model.transform.localPosition = new Vector3(0, 1, 0.3f);
        model.transform.localScale = new Vector3(0.7f, 1.7f, 1.1f);
        var camera = new GameObject("Main Camera");
        camera.tag = "MainCamera";
        camera.transform.position = new Vector3(0, 3, -5);
        camera.transform.rotation = Quaternion.Euler(15, 0, 0);
        camera.AddComponent<Camera>();
        var orbit = camera.AddComponent<КамераВокругИгрока>();
        orbit.цель = player.transform;
        orbit.следоватьЗаДвижением = true;
        var light = new GameObject("Light").AddComponent<Light>();
        light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(45, 30, 0);
        for (int i = 0; i < 16; i++)
        {
            var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.name = "Landmark " + i;
            float angle = i * Mathf.PI / 8;
            marker.transform.position = new Vector3(Mathf.Sin(angle) * 12, 0.5f, Mathf.Cos(angle) * 12);
        }
        EditorSceneManager.SaveScene(scene, "Assets/Stage065CameraMovement.unity");
    }
}
#endif
