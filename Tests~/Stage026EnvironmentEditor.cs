#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class Stage026EnvironmentEditor
{
    const string Key = "RunityStage026Environment";
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static readonly StringBuilder report = new StringBuilder();
    static Ткань flag, control, collisionCloth;
    static Ветер wind;
    static SphereCollider sphere;
    static Vector3[] initial;
    static Transform anchor;
    static float finish, moveAt;
    static bool movedAnchor;
    static bool waiting;

    static Stage026EnvironmentEditor() => EditorApplication.playModeStateChanged += OnPlay;
    static void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    static object Call(object obj, string method, params object[] args) =>
        (obj is Type t ? t : obj.GetType()).GetMethod(method, Flags).Invoke(obj is Type ? null : obj, args);
    static void Set(object obj, string field, object value) => obj.GetType().GetField(field, Flags).SetValue(obj, value);

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Contains("/RunityTemp/"), "Нужен отдельный проверочный проект.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(Key, true);
        EditorApplication.isPlaying = true;
    }

    static void Axes()
    {
        var random = new System.Random(131314);
        int cases = 0;
        foreach (float scale in new[] { 0.01f, 20f, 63.99f, 64f, 64.01f, 65f, 80f, 96f, 127f, 128f, 129f, 200f, 2000f, 200000f, 10000000f })
        for (int j = 0; j < 220; j++)
        {
            float min = j % 3 == 0 ? -0.5f : (float)(random.NextDouble() * 4 - 2);
            float max = min + 1;
            float fraction = j < 12 ? new[] { -2f, -.01f, 0f, .00001f, .001f, .01f, .5f, .99f, .999f, .99999f, 1f, 2f }[j]
                : (float)(random.NextDouble() * 1.4 - .2);
            float focus = Mathf.LerpUnclamped(min, max, fraction);
            float[] a = (float[])Call(typeof(Вода), "ОсьСетки", min, max, focus, scale);
            Check(a.Length >= 2 && a.Length <= 129 && a[0] == min && a[a.Length - 1] == max, "Границы оси");
            for (int i = 1; i < a.Length; i++)
                Check(a[i] > a[i - 1] && a[i] <= max && a[i - 1] >= min,
                    "Порядок оси: " + scale + ", фокус=" + focus + ", индекс=" + i);
            cases++;
        }
        float[] narrow = (float[])Call(typeof(Вода), "ОсьСетки", 1000000f, 1000000.25f, 1000000.1f, 1000f);
        for (int i = 1; i < narrow.Length; i++) Check(narrow[i] > narrow[i - 1], "Точность float");
        report.AppendLine("Оси воды, положительные масштабы и произвольные положения камеры: " + cases);
    }

    static void CameraMeshes()
    {
        var cam = new GameObject("Камера сетки"); cam.tag = "MainCamera"; cam.AddComponent<Camera>();
        var ocean = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ocean.GetComponent<BoxCollider>().isTrigger = true;
        ocean.GetComponent<Renderer>().sharedMaterial = Resources.Load<Material>("Runity/Вода");
        var water = ocean.AddComponent<Вода>();
        var random = new System.Random(26);
        int cases = 0;
        foreach (float size in new[] { 80f, 128f, 2000f, 200000f })
        foreach (float angle in new[] { 0f, 37f })
        {
            ocean.transform.position = new Vector3(35, -50, -25);
            ocean.transform.rotation = Quaternion.Euler(0, angle, 0);
            ocean.transform.localScale = new Vector3(size, 100, size);
            for (int sample = 0; sample < 12; sample++)
            {
                float x = sample < 2 ? (sample == 0 ? -.51f : .51f) : (float)random.NextDouble() * 1.2f - .6f;
                float z = (float)random.NextDouble() * 1.2f - .6f;
                cam.transform.position = ocean.transform.TransformPoint(new Vector3(x, .5f, z)) + Vector3.up * 5;
                Call(water, "LateUpdate"); Call(water, "ОбновитьСетку", 0f);
                Mesh mesh = ocean.GetComponent<MeshFilter>().sharedMesh;
                var vertices = mesh.vertices; var indices = mesh.triangles;
                int row = 1; while (row < vertices.Length && vertices[row].z == vertices[0].z) row++;
                Check(row > 1 && vertices.Length % row == 0, "Строки сетки воды");
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 p = vertices[i];
                    Check(p.x >= -.50001f && p.x <= .50001f && p.z >= -.50001f && p.z <= .50001f, "Вершина вне воды");
                    if (i % row != 0) Check(p.x > vertices[i - 1].x, "Порядок X");
                    if (i >= row) Check(p.z > vertices[i - row].z, "Порядок Z");
                }
                for (int i = 0; i < indices.Length; i += 3)
                {
                    Check(indices[i] < vertices.Length && indices[i + 1] < vertices.Length && indices[i + 2] < vertices.Length, "Индекс сетки");
                    Check(Vector3.Cross(vertices[indices[i + 1]] - vertices[indices[i]],
                        vertices[indices[i + 2]] - vertices[indices[i]]).y > 0, "Порядок треугольника");
                }
                cases++;
            }
        }
        Object.DestroyImmediate(ocean); Object.DestroyImmediate(cam);
        report.AppendLine("Сетка воды при перемещении камеры и повороте водоёма: " + cases);
    }

    static Ветер Wind(Vector3 direction)
    {
        var w = new GameObject("Проверка ветра").AddComponent<Ветер>();
        w.направление = direction; w.скорость = 10; w.порывы = 0;
        return w;
    }

    static void WindAndDirections()
    {
        var wall = new GameObject("Стена");
        var box = wall.AddComponent<BoxCollider>(); box.size = new Vector3(2, 4, .2f);
        var w = Wind(Vector3.forward);
        Physics.SyncTransforms();
        w.качество = КачествоВетра.СвободныйПоток;
        Check(Mathf.Abs(w.СкоростьВоздуха(new Vector3(0, 0, .5f)).magnitude - 10) < .001f, "Свободный поток");
        w.качество = КачествоВетра.ВетроваяТень;
        float near = w.СкоростьВоздуха(new Vector3(0, 0, .5f)).magnitude;
        float far = w.СкоростьВоздуха(new Vector3(0, 0, 5)).magnitude;
        Check(near < far && far < 10, "Восстановление за препятствием");
        Check(Mathf.Abs(w.СкоростьВоздуха(new Vector3(2, 0, 2)).magnitude - 10) < .001f, "За краем стены");
        w.качество = КачествоВетра.Обтекание;
        Check(w.СкоростьВоздуха(new Vector3(1.1f, 0, 1)).x > .01f, "Обтекание края");
        wall.transform.position = Vector3.right * 20; Physics.SyncTransforms();
        Check(w.СкоростьВоздуха(new Vector3(0, 0, .5f)).magnitude > 9.99f, "Движущееся препятствие");
        w.порывы = 1;
        Vector3 a = w.СкоростьВоздуха(new Vector3(0, 0, 0)), b = w.СкоростьВоздуха(new Vector3(21, 0, 13));
        Check((a - b).magnitude > .01f && a.magnitude <= 20.01f && b.magnitude <= 20.01f, "Пространственные порывы");
        w.порывы = 0; w.качество = КачествоВетра.СвободныйПоток;
        w.ПовернутьНаправление(90);
        Check(((Vector3)w.направление - Vector3.right).sqrMagnitude < .0001f && Mathf.Abs(w.скорость - 10) < .001f, "Поворот ветра");
        w.наклон = 30; w.ПовернутьНаправление(90);
        Check((((Vector3)w.направление) - new Vector3(0, .5f, -Mathf.Sqrt(.75f))).sqrMagnitude < .0001f, "Наклон при повороте");
        w.направление = Vector3.right;
        var other = Wind(Vector3.left);
        Check(Ветер.СуммарнаяСкоростьВоздуха(Vector3.zero, w.gameObject.scene.GetPhysicsScene()).sqrMagnitude < .0001f, "Встречные потоки");
        Object.DestroyImmediate(other.gameObject);

        var go = new GameObject("Вода"); go.AddComponent<BoxCollider>().isTrigger = true;
        var water = go.AddComponent<Вода>(); water.скоростьПереноса = 3; water.направлениеВолн = Vector3.forward;
        foreach (РежимПереносаВоды mode in Enum.GetValues(typeof(РежимПереносаВоды)))
        {
            water.режимПереноса = mode; water.направлениеВолн = Vector3.forward; water.направлениеПереноса = Vector3.forward;
            water.ПовернутьПеренос(90);
            Vector3 waves = water.направлениеВолн, current = water.направлениеПереноса;
            if (mode == РежимПереносаВоды.Отключён) Check((waves - Vector3.forward).sqrMagnitude < .0001f, "Отключённый перенос");
            else if (mode == РежимПереносаВоды.НезависимоеНаправление)
                Check((current - Vector3.right).sqrMagnitude < .0001f && (waves - Vector3.forward).sqrMagnitude < .0001f, "Независимый перенос");
            else Check((waves - Vector3.right).sqrMagnitude < .0001f, "Связанный перенос");
            water.ПовернутьВолны(-90);
            Vector3 expected = mode == РежимПереносаВоды.Отключён || mode == РежимПереносаВоды.НезависимоеНаправление
                ? Vector3.left : Vector3.forward;
            Check((((Vector3)water.направлениеВолн) - expected).sqrMagnitude < .0001f, "Поворот волн");
        }
        water.течение = new Vector3(2, 17, -3);
        Check((((Vector3)water.течение) - new Vector3(2, 0, -3)).sqrMagnitude < .0001f, "Совместимое течение");
        water.ПовернутьПеренос(90);
        Check((((Vector3)water.течение) - new Vector3(-3, 0, -2)).sqrMagnitude < .0001f, "Поворот старого течения");
        Object.DestroyImmediate(go); Object.DestroyImmediate(wall); Object.DestroyImmediate(w.gameObject);
        report.AppendLine("Ветер: свободный поток, тень, край, подвижная преграда, порывы, встречные потоки и поворот. Вода: все режимы переноса.");
    }

    static void WindProfile()
    {
        var mode = Physics.simulationMode;
        Physics.simulationMode = SimulationMode.Script;
        try
        {
            foreach (int count in new[] { 32, 128 })
            foreach (int sources in new[] { 1, 4 })
            foreach (КачествоВетра quality in new[] { КачествоВетра.СвободныйПоток, КачествоВетра.ВетроваяТень, КачествоВетра.Обтекание })
            {
                var wall = new GameObject("Преграда замера");
                wall.layer = 2;
                wall.AddComponent<BoxCollider>().size = new Vector3(4, 4, .2f);
                var winds = new Ветер[sources];
                for (int i = 0; i < sources; i++)
                { winds[i] = Wind(Vector3.forward); winds[i].качество = quality; winds[i].препятствия = 1 << 2; }
                var bodies = new Rigidbody[count];
                for (int i = 0; i < count; i++)
                {
                    var go = new GameObject("Тело замера");
                    go.transform.position = new Vector3((i % 16 - 7.5f) * .35f, (i / 16 - 3.5f) * .35f, 2);
                    go.AddComponent<BoxCollider>().size = Vector3.one * .2f;
                    bodies[i] = go.AddComponent<Rigidbody>(); bodies[i].useGravity = false;
                }
                Physics.SyncTransforms();
                Call(typeof(Ветер), "ОбновитьТела");
                for (int i = 0; i < 2; i++) { Call(winds[0], "FixedUpdate"); Physics.Simulate(.02f); }
                var timer = new Stopwatch(); double total = 0;
                for (int i = 0; i < 5; i++)
                {
                    timer.Restart(); Call(winds[0], "FixedUpdate"); timer.Stop(); total += timer.Elapsed.TotalMilliseconds;
                    Physics.Simulate(.02f);
                }
                report.AppendLine("Ветер: тел=" + count + ", источников=" + sources + ", режим=" + quality +
                    ", мс/шаг=" + (total / 5).ToString("F3", CultureInfo.InvariantCulture));
                foreach (var b in bodies) Object.DestroyImmediate(b.gameObject);
                foreach (var w in winds) Object.DestroyImmediate(w.gameObject);
                Object.DestroyImmediate(wall);
            }
        }
        finally { Physics.simulationMode = mode; }
    }

    static void WindForces()
    {
        var mode = Physics.simulationMode;
        var wall = new GameObject("Стена силы"); wall.layer = 2;
        var obstacle = wall.AddComponent<BoxCollider>(); obstacle.size = new Vector3(10, 10, .2f);
        var w = Wind(Vector3.forward); w.препятствия = 1 << 2; w.пределУскорения = 10000;
        var go = new GameObject("Тело силы");
        var box = go.AddComponent<BoxCollider>(); var body = go.AddComponent<Rigidbody>();
        body.useGravity = false; body.linearDamping = body.angularDamping = 0;
        Physics.simulationMode = SimulationMode.Script;
        try
        {
            w.качество = КачествоВетра.СвободныйПоток;
            float light = 0;
            foreach (float mass in new[] { 2f, 20f })
            {
                body.mass = mass; body.position = new Vector3(0, 0, 2);
                body.linearVelocity = body.angularVelocity = Vector3.zero;
                Physics.SyncTransforms(); Call(typeof(Ветер), "ОбновитьТела");
                Call(w, "FixedUpdate"); Physics.Simulate(.02f);
                if (mass == 2) light = body.linearVelocity.z;
                else Check(light > body.linearVelocity.z * 5 && body.linearVelocity.z > 0, "Сила и масса");
            }
            box.size = new Vector3(4, 1, 1); w.качество = КачествоВетра.ВетроваяТень;
            float blocked = 0;
            foreach (float width in new[] { 10f, .7f })
            {
                obstacle.size = new Vector3(width, 10, .2f);
                body.position = new Vector3(0, 0, 2); body.linearVelocity = body.angularVelocity = Vector3.zero;
                Physics.SyncTransforms(); Call(typeof(Ветер), "ОбновитьТела");
                Call(w, "FixedUpdate"); Physics.Simulate(.02f);
                if (width == 10) blocked = body.linearVelocity.z;
                else Check(body.linearVelocity.z > blocked * 2, "Частичное перекрытие");
            }
            wall.transform.position = Vector3.right * 1.4f;
            body.position = new Vector3(0, 0, 2); body.linearVelocity = body.angularVelocity = Vector3.zero;
            Physics.SyncTransforms(); Call(w, "FixedUpdate"); Physics.Simulate(.02f);
            Check(body.angularVelocity.sqrMagnitude > 0.00000001f, "Момент при несимметричной тени");
        }
        finally
        {
            Physics.simulationMode = mode;
            Object.DestroyImmediate(go); Object.DestroyImmediate(w.gameObject); Object.DestroyImmediate(wall);
        }
        report.AppendLine("Сила ветра: масса, частичная тень и вращающий момент проверены.");
    }

    static Ткань ClothAt(Vector3 position, Ветер source, Transform опора = null, SphereCollider преграда = null)
    {
        var go = new GameObject("Полотно проверки");
        go.SetActive(false); go.transform.position = position;
        var c = go.AddComponent<Ткань>();
        c.ветер = source; c.силаВетра = .3f;
        if (опора != null)
            c.крепления = new[] { new КреплениеТкани { центр = new Vector2(0, .5f), размер = new Vector2(.01f, 1.01f), опора = опора } };
        Set(c, "_тяжесть", false);
        Set(c, "_считатьВнеКадра", true);
        if (преграда != null) Set(c, "_сферы", new[] { преграда });
        go.SetActive(true);
        return c;
    }

    static void StartCloth()
    {
        wind = Wind(Vector3.forward); wind.скорость = 8; wind.качество = КачествоВетра.СвободныйПоток;
        var off = Wind(Vector3.forward); off.enabled = false;
        anchor = new GameObject("Подвижная опора").transform;
        anchor.position = new Vector3(-2, 0, 0);
        flag = ClothAt(anchor.position, wind, anchor);
        control = ClothAt(new Vector3(2, 0, 0), off);
        Object.DestroyImmediate(off.gameObject);
        Call(control, "FixedUpdate");
        Check(control.решатель.externalAcceleration == Vector3.zero, "Удалённый источник ветра");
        var obstacle = new GameObject("Сфера ткани"); obstacle.transform.position = new Vector3(8, 0, .7f);
        sphere = obstacle.AddComponent<SphereCollider>(); sphere.radius = .45f;
        collisionCloth = ClothAt(new Vector3(8, 0, 0), wind, null, sphere);
        // Явно выключенный источник даёт нулевой поток.
        Check(flag.решатель != null && control.решатель != null, "Решатели полотна");
        var co = flag.решатель.coefficients;
        Check(co.Length > 50, "Коэффициенты полотна");
        int pinned = 0, free = 0;
        foreach (var x in co) if (x.maxDistance == 0) pinned++; else free++;
        Check(pinned > 0 && free > pinned, "Крепления флага");
        initial = flag.решатель.vertices;
        Check(initial.Length == co.Length, "Вершины и коэффициенты");
        Check(Ткань.УскорениеОтВетра(Vector3.zero, Vector3.forward, 1) == Vector3.zero, "Нулевой ветер");
        Check(Ткань.УскорениеОтВетра(Vector3.forward * 2, Vector3.forward, 1).z == 4, "Квадрат скорости");
        Check(Ткань.УскорениеОтВетра(Vector3.back * 2, Vector3.forward, 1).z == -4, "Обратный ветер");
        Check(Ткань.УскорениеОтВетра(Vector3.right * 2, Vector3.forward, 1).magnitude < 1, "Касательный поток");
        var wall = new GameObject("Тень ткани"); wall.layer = 2;
        wall.transform.position = new Vector3(-2, 0, -1);
        wall.AddComponent<BoxCollider>().size = new Vector3(.5f, 5, .2f);
        wind.качество = КачествоВетра.ВетроваяТень; wind.препятствия = 1 << 2;
        Physics.SyncTransforms(); Call(flag, "FixedUpdate");
        float center = flag.решатель.externalAcceleration.z;
        Set(flag, "_учитыватьТеньПоШирине", true); Call(flag, "FixedUpdate");
        Check(flag.решатель.externalAcceleration.z > center * 2, "Тень по ширине ткани");
        Set(flag, "_учитыватьТеньПоШирине", false);
        wind.направление = Vector3.back; wind.качество = КачествоВетра.СвободныйПоток;
        Call(flag, "FixedUpdate");
        Check(flag.решатель.externalAcceleration.z < 0, "Обратный ветер ткани");
        wind.направление = Vector3.forward;
        Object.DestroyImmediate(wall);
        var scene = SceneManager.CreateScene("Ткань в отдельной сцене", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
        var separate = new GameObject("Отдельная ткань"); separate.SetActive(false);
        SceneManager.MoveGameObjectToScene(separate, scene);
        var isolated = separate.AddComponent<Ткань>(); separate.SetActive(true);
        Check(isolated.решатель.gameObject.scene == scene, "Сцена созданного полотна");
        Call(isolated, "FixedUpdate");
        Check(isolated.решатель.externalAcceleration == Vector3.zero, "Ветер другой сцены");
        Object.DestroyImmediate(separate); SceneManager.UnloadSceneAsync(scene);
        Clothing();
        moveAt = Time.time + .5f; finish = Time.time + 1.5f; movedAnchor = false; waiting = true;
        EditorApplication.update += Tick;
    }

    static void Clothing()
    {
        var go = new GameObject("Одежда с UV-швом");
        go.transform.position = new Vector3(20, 3, 7);
        go.transform.rotation = Quaternion.Euler(0, 25, 0);
        var renderer = go.AddComponent<SkinnedMeshRenderer>();
        var original = flag.решатель.GetComponent<SkinnedMeshRenderer>().sharedMesh;
        var mesh = Object.Instantiate(original);
        var v = new List<Vector3>(mesh.vertices); var uv = new List<Vector2>(mesh.uv);
        var weights = new List<BoneWeight>();
        for (int i = 0; i < v.Count; i++) weights.Add(new BoneWeight { boneIndex0 = 0, weight0 = 1 });
        int duplicate = v.Count;
        v.Add(v[0]); uv.Add(uv[0]); uv[0] = new Vector2(.5f, .5f); weights.Add(weights[0]);
        int[] triangles = mesh.triangles; triangles[0] = duplicate;
        mesh.Clear(); mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.triangles = triangles;
        mesh.boneWeights = weights.ToArray(); mesh.bindposes = new[] { Matrix4x4.identity }; mesh.RecalculateBounds();
        renderer.bones = new[] { go.transform }; renderer.rootBone = go.transform; renderer.sharedMesh = mesh;
        var native = go.AddComponent<Cloth>();
        var originalCoefficients = native.coefficients;
        for (int i = 0; i < originalCoefficients.Length; i++) originalCoefficients[i].maxDistance = 1;
        native.coefficients = originalCoefficients;
        var clothVertices = native.vertices;
        report.AppendLine("UV-шов одежды: вершин модели=" + mesh.vertexCount + ", коэффициентов=" + originalCoefficients.Length +
            ", вершин решателя=" + clothVertices.Length + ", первая вершина=" + clothVertices[0] + ", модель=" + v[0] +
            ", мир=" + go.transform.TransformPoint(v[0]));
        Debug.Log(report.ToString());
        var host = new GameObject("Настройка одежды"); host.SetActive(false);
        var cloth = host.AddComponent<Ткань>(); cloth.вид = ВидТкани.Одежда; cloth.модель = renderer;
        cloth.крепления = new[] { new КреплениеТкани { центр = new Vector2(0, .5f), размер = new Vector2(.01f, 1.01f) } };
        host.SetActive(true);
        int pins = Array.FindAll(native.coefficients, c => c.maxDistance == 0).Length;
        Check(pins > 0 && pins < originalCoefficients.Length, "Крепления одежды с UV-швом");
        var configured = native.coefficients;
        for (int i = 0; i < configured.Length; i++)
            Check((configured[i].maxDistance == 0) == (Mathf.Abs(clothVertices[i].x + 1.5f) < .001f),
                "Порядок частиц одежды");
        cloth.enabled = false;
        var restored = native.coefficients;
        Check(restored.Length == originalCoefficients.Length && Array.TrueForAll(restored, c => c.maxDistance == 1), "Восстановление Cloth одежды");
        var unreadable = Object.Instantiate(mesh);
        unreadable.UploadMeshData(true);
        var newModel = new GameObject("Одежда без читаемой сетки");
        var newRenderer = newModel.AddComponent<SkinnedMeshRenderer>();
        newRenderer.bones = new[] { newModel.transform }; newRenderer.rootBone = newModel.transform; newRenderer.sharedMesh = unreadable;
        var newHost = new GameObject("Новая одежда"); newHost.SetActive(false);
        var newCloth = newHost.AddComponent<Ткань>(); newCloth.вид = ВидТкани.Одежда; newCloth.модель = newRenderer;
        newHost.SetActive(true);
        Check(newCloth.решатель != null, "Новая одежда");
        var defaults = newCloth.решатель.coefficients;
        Check(Array.Exists(defaults, c => c.maxDistance == 0) && Array.Exists(defaults, c => c.maxDistance > 0),
            "Крепление верхней части нечитаемой одежды");
        Object.DestroyImmediate(newHost); Object.DestroyImmediate(newModel); Object.DestroyImmediate(unreadable);
        Object.DestroyImmediate(host); Object.DestroyImmediate(go); Object.DestroyImmediate(mesh);
    }

    static void Tick()
    {
        if (waiting && !movedAnchor && Time.time >= moveAt)
        { anchor.position += Vector3.up * .5f; movedAnchor = true; }
        if (!waiting || !Application.isPlaying || Time.time < finish) return;
        waiting = false; EditorApplication.update -= Tick;
        try
        {
            var after = flag.решатель.vertices; var still = control.решатель.vertices;
            Check(after.Length == initial.Length && still.Length == initial.Length, "Размеры решателя");
            float moved = 0;
            for (int i = 0; i < after.Length; i++) moved = Mathf.Max(moved, (after[i] - initial[i]).magnitude);
            Check(flag.решатель.externalAcceleration.z > 10 && control.решатель.externalAcceleration == Vector3.zero, "Подача ветра");
            Check(moved > .01f, "Полотно не движется под ветром");
            var co = flag.решатель.coefficients;
            float pinRise = 0; int pins = 0;
            for (int i = 0; i < co.Length; i++) if (co[i].maxDistance == 0)
            { pinRise += after[i].y - initial[i].y; pins++; }
            Check(pins > 0 && Mathf.Abs(pinRise / pins - .5f) < .08f, "Подвижная опора");
            anchor.position += Vector3.right * 20;
            var skinned = flag.решатель.GetComponent<SkinnedMeshRenderer>();
            skinned.updateWhenOffscreen = false;
            Call(flag, "FixedUpdate");
            Check(skinned.localBounds.Contains(skinned.transform.InverseTransformPoint(anchor.position)), "Границы подвижной опоры");
            var collisionVertices = collisionCloth.решатель.vertices;
            Transform collisionFrame = collisionCloth.решатель.transform;
            float nearest = float.PositiveInfinity;
            foreach (Vector3 p in collisionVertices)
                nearest = Mathf.Min(nearest, Vector3.Distance(collisionFrame.TransformPoint(p), sphere.transform.position));
            Check(nearest >= .34f && nearest < .55f, "Столкновение ткани со сферой");
            report.AppendLine("Ближайшая вершина к центру сферы: " + nearest.ToString("F3", CultureInfo.InvariantCulture) + " м.");
            report.AppendLine("Полотно: закреплено " + Array.FindAll(flag.решатель.coefficients, c => c.maxDistance == 0).Length +
                ", максимальное смещение " + moved.ToString("F3", CultureInfo.InvariantCulture) + " м.");
            string path = Environment.GetEnvironmentVariable("RUNITY_STAGE026_OUTPUT");
            if (!string.IsNullOrEmpty(path)) File.WriteAllText(path, report.ToString());
            Debug.Log("RUNITY_STAGE026_PASS\n" + report);
            SessionState.SetInt(Key + "Result", 0);
        }
        catch (Exception e) { Debug.LogException(e); SessionState.SetInt(Key + "Result", 1); }
        EditorApplication.isPlaying = false;
    }

    static void OnPlay(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(Key, false)) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            try
            {
                report.Clear(); Axes(); CameraMeshes(); WindAndDirections(); WindForces();
                if (Environment.GetEnvironmentVariable("RUNITY_STAGE026_SKIP_PROFILE") != "1") WindProfile();
                StartCloth();
            }
            catch (Exception e) { Debug.LogException(e); SessionState.SetInt(Key + "Result", 1); EditorApplication.isPlaying = false; }
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
            EditorApplication.update -= Tick; waiting = false;
            SessionState.EraseBool(Key);
            EditorApplication.Exit(SessionState.GetInt(Key + "Result", 1));
        }
    }
}
#endif
