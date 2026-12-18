#if UNITY_EDITOR
using System;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class Stage015Physics
{
    const string Key = "Runity015Physics";
    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    static Stage015Physics() => EditorApplication.playModeStateChanged += OnPlay;

    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Contains("Runity-1131-Verification-"))
            throw new InvalidOperationException("Нужен отдельный проверочный проект.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(Key, true);
        EditorApplication.isPlaying = true;
    }

    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    static void Call(object obj, string method, params object[] args) =>
        obj.GetType().GetMethod(method, Hidden).Invoke(obj, args);

    static Ветер Wind(string name, Vector3 dir)
    {
        var go = new GameObject(name);
        var wind = go.AddComponent<Ветер>();
        wind.направление = dir;
        wind.скорость = 10;
        wind.порывы = 0;
        wind.пределУскорения = 10000;
        return wind;
    }

    static void CheckWind()
    {
        var wall = new GameObject("Стена");
        var collider = wall.AddComponent<BoxCollider>();
        collider.size = new Vector3(2, 4, .2f);
        var wind = Wind("Ветер", Vector3.forward);
        Physics.SyncTransforms();
        Vector3 near = new(0, 0, .5f), far = new(0, 0, 5), outside = new(2, 0, 2);
        wind.качество = КачествоВетра.СвободныйПоток;
        Check(Mathf.Abs(wind.СкоростьВоздуха(near).magnitude - 10) < .001f, "Свободный поток");
        wind.качество = КачествоВетра.ВетроваяТень;
        float a = wind.СкоростьВоздуха(near).magnitude;
        float b = wind.СкоростьВоздуха(far).magnitude;
        Check(a < b && b < 10, "Восстановление за стеной");
        Check(Mathf.Abs(wind.СкоростьВоздуха(outside).magnitude - 10) < .001f, "Поток за краем стены");
        wind.качество = КачествоВетра.Обтекание;
        Vector3 edge = wind.СкоростьВоздуха(new Vector3(1.1f, 0, 1));
        Check(edge.x > .01f, "Обтекание отклоняет поток у края");
        wall.transform.position = Vector3.right * 10;
        Physics.SyncTransforms();
        Check(wind.СкоростьВоздуха(near).magnitude > 9.99f, "Подвижная стена");
        wall.transform.position = Vector3.zero;
        wind.направление = Vector3.back;
        Physics.SyncTransforms();
        Check(wind.СкоростьВоздуха(near).magnitude > 9.99f, "Изменение направления");
        Object.DestroyImmediate(wall);
        wind.качество = КачествоВетра.СвободныйПоток;
        wind.направление = Vector3.forward;
        var other = Wind("Встречный ветер", Vector3.back);
        other.качество = КачествоВетра.СвободныйПоток;
        var body = new GameObject("Тело");
        body.AddComponent<BoxCollider>();
        var rb = body.AddComponent<Rigidbody>();
        rb.useGravity = false;
        Physics.SyncTransforms();
        Call(wind, "FixedUpdate");
        Physics.Simulate(.02f);
        Check(rb.linearVelocity.magnitude < .0001f, "Встречные потоки компенсируются");
        other.enabled = false;
        rb.mass = 2;
        Call(wind, "FixedUpdate"); Physics.Simulate(.02f);
        float light = rb.linearVelocity.z;
        rb.linearVelocity = Vector3.zero;
        rb.mass = 20;
        Call(wind, "FixedUpdate"); Physics.Simulate(.02f);
        Check(light > rb.linearVelocity.z * 5 && rb.linearVelocity.z > 0, "Масса влияет на ускорение");
        // Широкое тело частично выходит из-за стены, даже когда его центр закрыт.
        var wall2 = new GameObject("Частичная преграда");
        var block = wall2.AddComponent<BoxCollider>();
        block.size = new Vector3(10, 10, .2f);
        body.GetComponent<BoxCollider>().size = new Vector3(4, 1, 1);
        rb.position = new Vector3(0, 0, 2);
        rb.linearVelocity = rb.angularVelocity = Vector3.zero;
        wind.качество = КачествоВетра.ВетроваяТень;
        Physics.SyncTransforms();
        Call(wind, "FixedUpdate"); Physics.Simulate(.02f);
        float закрыто = rb.linearVelocity.z;
        block.size = new Vector3(.7f, 10, .2f);
        rb.position = new Vector3(0, 0, 2);
        rb.linearVelocity = rb.angularVelocity = Vector3.zero;
        Physics.SyncTransforms();
        Call(wind, "FixedUpdate"); Physics.Simulate(.02f);
        Check(rb.linearVelocity.z > закрыто * 2, "Частичное перекрытие тела");

        // Преграды и источники из другой физической сцены не влияют друг на друга.
        var scene = SceneManager.CreateScene("Изолированный ветер", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
        var isolated = new GameObject("Изолированный источник");
        SceneManager.MoveGameObjectToScene(isolated, scene);
        var wind2 = isolated.AddComponent<Ветер>();
        wind2.направление = Vector3.forward; wind2.скорость = 10; wind2.порывы = 0;
        wind2.качество = КачествоВетра.ВетроваяТень;
        Physics.SyncTransforms();
        Check(wind2.СкоростьВоздуха(new Vector3(0, 0, .5f)).magnitude > 9.99f, "Раздельные физические сцены");
        SceneManager.MoveGameObjectToScene(wall2, scene);
        Physics.SyncTransforms();
        Check(wind2.СкоростьВоздуха(new Vector3(0, 0, .5f)).magnitude < 9.9f, "Преграда в своей сцене");
        Check(wind.СкоростьВоздуха(new Vector3(0, 0, .5f)).magnitude > 9.99f, "Чужая преграда не действует");
        Object.DestroyImmediate(wall2); Object.DestroyImmediate(isolated);
        SceneManager.UnloadSceneAsync(scene);
        Object.DestroyImmediate(body); Object.DestroyImmediate(other.gameObject); Object.DestroyImmediate(wind.gameObject);
    }

    static void CheckWater()
    {
        var go = new GameObject("Вода");
        go.transform.position = new Vector3(0, -5, 0);
        var volume = go.AddComponent<BoxCollider>();
        volume.size = new Vector3(100, 10, 100); volume.isTrigger = true;
        var water = go.AddComponent<Вода>();
        water.рисоватьВолны = false;
        water.плотность = 1000;
        water.затуханиеВертикали = 20; water.затуханиеВращения = 10;
        Vector3 gravity = Physics.gravity; Physics.gravity = Vector3.zero;
        float old = Time.fixedDeltaTime;
        foreach (float dt in new[] { .01f, .02f, .04f })
        {
            Time.fixedDeltaTime = dt;
            foreach (int shape in new[] { 0, 1, 2 })
            {
                var body = new GameObject("Форма");
                if (shape == 0) body.AddComponent<BoxCollider>();
                if (shape == 1) body.AddComponent<SphereCollider>();
                if (shape == 2) body.AddComponent<CapsuleCollider>();
                var rb = body.AddComponent<Rigidbody>();
                rb.mass = 500; rb.useGravity = false; rb.linearDamping = 0; rb.angularDamping = 0;
                rb.position = new Vector3(0, -5, 0);
                water.сопротивление = 20;
                rb.linearVelocity = Vector3.right;
                Physics.SyncTransforms();
                Call(water, "Толкать", rb, 0f, 0f); Physics.Simulate(dt);
                Check(rb.linearVelocity.x > 0 && rb.linearVelocity.x < 1, "Устойчивое сопротивление формы");
                rb.position = new Vector3(0, -5, 0);
                rb.linearVelocity = Vector3.up;
                Physics.SyncTransforms();
                Call(water, "Толкать", rb, 0f, 0f); Physics.Simulate(dt);
                Check(rb.linearVelocity.y < 1 && rb.linearVelocity.y > 0, "Вертикальное затухание");
                Object.DestroyImmediate(body);
            }
            var sample = new GameObject("Проверка сопротивления");
            sample.AddComponent<BoxCollider>();
            var sampleBody = sample.AddComponent<Rigidbody>();
            sampleBody.useGravity = false; sampleBody.mass = 500; sampleBody.linearDamping = 0;
            sampleBody.position = new Vector3(0, -5, 0);
            float скорость25 = 0;
            foreach (float сопротивление in new[] { 25f, 250f })
            {
                water.сопротивление = сопротивление;
                sampleBody.linearVelocity = Vector3.right;
                Physics.SyncTransforms();
                Call(water, "Толкать", sampleBody, 0f, 0f); Physics.Simulate(dt);
                if (сопротивление == 25) скорость25 = sampleBody.linearVelocity.x;
                else Check(sampleBody.linearVelocity.x > 0 && sampleBody.linearVelocity.x < скорость25,
                    "Высокое сопротивление действует сильнее");
            }
            Object.DestroyImmediate(sample);
        }
        Time.fixedDeltaTime = old; Physics.gravity = gravity;
        Object.DestroyImmediate(go);
    }

    static void Profile()
    {
        var report = new StringBuilder("Профилирование Unity Editor, мс на вызов FixedUpdate, 12 шагов после прогрева.\n");
        var waterGo = new GameObject("Вода профиля");
        waterGo.transform.position = new Vector3(0, -5, 0);
        var box = waterGo.AddComponent<BoxCollider>(); box.size = new Vector3(100, 10, 100); box.isTrigger = true;
        var water = waterGo.AddComponent<Вода>(); water.рисоватьВолны = false;
        var winds = new[] { Wind("Источник 1", Vector3.forward), Wind("Источник 2", Vector3.right), Wind("Источник 3", Vector3.forward) };
        foreach (var w in winds) { w.скорость = 3; w.ограничитьЗоной = false; }
        var bodies = new GameObject[256];
        var rigidbodies = new Rigidbody[bodies.Length];
        var positions = new Vector3[bodies.Length];
        for (int i = 0; i < bodies.Length; i++)
        {
            var obj = bodies[i] = new GameObject("Тело профиля");
            obj.transform.position = new Vector3((i % 16) * 2 - 15, -3, (i / 16) * 2 - 15);
            obj.AddComponent<BoxCollider>();
            var rb = rigidbodies[i] = obj.AddComponent<Rigidbody>(); rb.useGravity = false; rb.mass = 500;
            positions[i] = obj.transform.position;
        }
        void ResetBodies(int count)
        {
            for (int i = 0; i < count; i++)
            {
                rigidbodies[i].position = positions[i];
                rigidbodies[i].linearVelocity = Vector3.zero;
                rigidbodies[i].angularVelocity = Vector3.zero;
            }
            Physics.SyncTransforms();
        }
        Physics.SyncTransforms();
        foreach (int count in new[] { 8, 64, 256 })
        {
            for (int i = 0; i < bodies.Length; i++) bodies[i].SetActive(i < count);
            foreach (bool waves in new[] { false, true })
            {
                ResetBodies(count);
                water.рисоватьВолны = waves;
                for (int j = 0; j < 3; j++) { Call(water, "FixedUpdate"); Physics.Simulate(.02f); }
                var timer = new Stopwatch();
                double total = 0;
                for (int j = 0; j < 12; j++)
                {
                    timer.Restart(); Call(water, "FixedUpdate"); timer.Stop();
                    total += timer.Elapsed.TotalMilliseconds; Physics.Simulate(.02f);
                }
                report.AppendLine($"Тел={count}, вода, волны={waves}, мс={total / 12:F3}");
            }
            water.рисоватьВолны = false;
            foreach (int sources in new[] { 1, 3 })
            {
                for (int i = 0; i < winds.Length; i++) winds[i].enabled = i < sources;
                foreach (КачествоВетра mode in new[] { КачествоВетра.СвободныйПоток, КачествоВетра.ВетроваяТень, КачествоВетра.Обтекание })
                {
                    ResetBodies(count);
                    foreach (var w in winds) w.качество = mode;
                    for (int j = 0; j < 3; j++) { Call(water, "FixedUpdate"); Call(winds[0], "FixedUpdate"); Physics.Simulate(.02f); }
                    double wm = 0, am = 0;
                    var sw = new Stopwatch();
                    for (int j = 0; j < 12; j++)
                    {
                        sw.Restart(); Call(water, "FixedUpdate"); sw.Stop(); wm += sw.Elapsed.TotalMilliseconds;
                        sw.Restart(); Call(winds[0], "FixedUpdate"); sw.Stop(); am += sw.Elapsed.TotalMilliseconds;
                        Physics.Simulate(.02f);
                    }
                    report.AppendLine($"Тел={count}, источников={sources}, режим={mode}, вода={wm / 12:F3}, ветер={am / 12:F3}");
                }
            }
        }
        foreach (var b in bodies) Object.DestroyImmediate(b);
        foreach (var w in winds) Object.DestroyImmediate(w.gameObject);
        Object.DestroyImmediate(waterGo);
        Debug.Log(report.ToString());
    }

    static void OnPlay(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(Key, false)) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            var simulation = Physics.simulationMode;
            var gravity = Physics.gravity;
            float step = Time.fixedDeltaTime;
            try
            {
                Physics.simulationMode = SimulationMode.Script;
                CheckWind(); CheckWater(); Profile();
                Debug.Log("PASS Runity 015 Physics");
                SessionState.SetInt(Key + "Result", 0);
            }
            catch (Exception e) { Debug.LogException(e); SessionState.SetInt(Key + "Result", 1); }
            finally { Physics.simulationMode = simulation; Physics.gravity = gravity; Time.fixedDeltaTime = step; }
            EditorApplication.isPlaying = false;
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.EraseBool(Key);
            EditorApplication.Exit(SessionState.GetInt(Key + "Result", 1));
        }
    }
}
#endif
