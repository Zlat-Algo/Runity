#if UNITY_EDITOR
using System;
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
public static class Stage025WaterEditor
{
    const string Key = "RunityStage025Water";
    const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static Stage025WaterEditor() => EditorApplication.playModeStateChanged += OnPlay;
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    static object Call(object target, string name, params object[] args) =>
        (target is Type t ? t : target.GetType()).GetMethod(name, Flags).Invoke(target is Type ? null : target, args);
    static void Set(object target, string name, object value) => target.GetType().GetField(name, Flags).SetValue(target, value);

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Contains("/RunityTemp/"), "Нужен отдельный проверочный проект.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(Key, true);
        EditorApplication.isPlaying = true;
    }

    static Вода Water(float size)
    {
        var go = new GameObject("Вода проверки");
        go.transform.position = new Vector3(0, -50, 0);
        go.transform.localScale = new Vector3(size, 100, size);
        var box = go.AddComponent<BoxCollider>(); box.isTrigger = true;
        var water = go.AddComponent<Вода>(); water.рисоватьВолны = false;
        Physics.SyncTransforms();
        return water;
    }

    static Rigidbody Body(Vector3 position, Vector3 size, float mass)
    {
        var go = new GameObject("Корпус проверки");
        go.transform.position = position;
        var box = go.AddComponent<BoxCollider>(); box.size = size;
        var rb = go.AddComponent<Rigidbody>();
        rb.mass = mass; rb.linearDamping = 0; rb.angularDamping = 0;
        rb.maxAngularVelocity = 1000;
        return rb;
    }

    static void ScaleAndWaves(StringBuilder report)
    {
        float height = 0; Vector3 velocity = Vector3.zero;
        foreach (float size in new[] { 20f, 2000f, 200000f })
        {
            var water = Water(size);
            water.рисоватьВолны = true;
            Vector3 p = new(1.25f, 0, -2.5f);
            float h = (float)Call(water, "СмещениеВолны", p, 3.25f);
            Vector3 v = (Vector3)Call(water, "СкоростьВолны", p, 3.25f, 2f);
            if (size == 20) { height = h; velocity = v; }
            else Check(Mathf.Abs(h - height) < 0.00001f && (v - velocity).magnitude < 0.00001f,
                "Масштаб воды изменил волну");
            float[] axis = (float[])Call(typeof(Вода), "ОсьСетки", -0.5f, 0.5f, 0f, size);
            Check(axis.Length <= 129 && Mathf.Abs(axis[0] + .5f) < .00001f && Mathf.Abs(axis[axis.Length - 1] - .5f) < .00001f,
                "Границы сетки");
            for (int i = 1; i < axis.Length; i++) Check(axis[i] > axis[i - 1], "Порядок вершин");
            int mid = axis.Length / 2;
            Check((axis[mid + 1] - axis[mid]) * size < .51f, "Шаг сетки у камеры");
            if (size == 200000)
            {
                Vector3 far = new(80000, 0, -80000);
                var reference = Water(20);
                reference.рисоватьВолны = true;
                reference.transform.position += new Vector3(far.x, 0, far.z);
                Physics.SyncTransforms();
                float hf = (float)Call(water, "СмещениеВолны", far, 0f);
                float hr = (float)Call(reference, "СмещениеВолны", far, 0f);
                Check(Mathf.Abs(hf - hr) < .00001f, "Волна далеко от начала координат");
                double expected = 0;
                double[] angles = { 0, 53, -38, 112, -73, 24, 147 };
                double[] frequencies = { .70, .91, 1.31, 1.87, 2.63, 3.71, 5.17 };
                double[] weights = { .33, .22, .16, .11, .08, .06, .04 };
                for (int i = 0; i < angles.Length; i++)
                {
                    double angle = angles[i] * Math.PI / 180;
                    double phase = (Math.Cos(angle) * far.x + Math.Sin(angle) * far.z) * frequencies[i] + i * 1.73;
                    expected += .1 * weights[i] * Math.Cos(phase);
                }
                Check(Math.Abs(hf - expected) < .004, "Точность волны относительно расчёта double");
                report.AppendLine("Ошибка высоты на 80 км=" + Math.Abs(hf - expected).ToString("G5", CultureInfo.InvariantCulture));
                Check((bool)Call(water, "ВнутриГраниц", new Vector3(99999, 0, 99999)) &&
                    !(bool)Call(water, "ВнутриГраниц", new Vector3(100010, 0, 0)), "Граница океана");
                Object.DestroyImmediate(reference.gameObject);
            }
            report.AppendLine("Размер=" + size + ", высота=" + h.ToString("R", CultureInfo.InvariantCulture) + ", скорость=" + v);
            Object.DestroyImmediate(water.gameObject);
        }
    }

    static void Buoyancy(StringBuilder report)
    {
        var water = Water(2000);
        foreach (float mass in new[] { 16000f, 32000f, 48000f })
        {
            var root = new GameObject("Полый корабль");
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = mass; rb.linearDamping = 0; rb.angularDamping = 0; rb.maxAngularVelocity = 20;
            var volume = new GameObject("Герметичный объём");
            volume.transform.SetParent(root.transform, false);
            var marker = volume.AddComponent<ОбъёмПлавучести>();
            marker.коробка.size = new Vector3(4, 2, 8); marker.коробка.isTrigger = true;
            var deck = new GameObject("Палуба");
            deck.transform.SetParent(root.transform, false);
            deck.transform.localPosition = new Vector3(0, 1.2f, 0);
            deck.AddComponent<BoxCollider>().size = new Vector3(4, .2f, 8);
            rb.centerOfMass = Vector3.zero;
            rb.position = new Vector3(0, .3f, 0);
            rb.rotation = Quaternion.Euler(4, 0, 6);
            Physics.SyncTransforms();
            for (int i = 0; i < 600; i++) { Call(water, "FixedUpdate"); Physics.Simulate(.02f); }
            float expected = 1 - 2 * mass / 64000f;
            float error = Mathf.Abs(rb.position.y - expected);
            float tilt = Vector3.Angle(rb.rotation * Vector3.up, Vector3.up);
            report.AppendLine("Масса=" + mass + ", высота=" + rb.position.y + ", расчёт=" + expected + ", крен=" + tilt);
            Check(error < .12f && tilt < 5 && rb.linearVelocity.magnitude < .15f, "Устойчивость полого корпуса");
            Object.DestroyImmediate(root);
        }
        var sinking = Body(new Vector3(0, -1, 0), Vector3.one, 1500);
        for (int i = 0; i < 100; i++) { Call(water, "FixedUpdate"); Physics.Simulate(.02f); }
        Check(sinking.position.y < -1.3f, "Тяжёлое тело тонет");
        Object.DestroyImmediate(sinking.gameObject); Object.DestroyImmediate(water.gameObject);
    }

    static void DistantPhysics(StringBuilder report)
    {
        float reference = 0;
        foreach (var sample in new[] {
            (20f, Vector3.zero), (2000f, Vector3.zero),
            (200000f, new Vector3(80000, 0, -80000)) })
        {
            var water = Water(sample.Item1);
            var rb = Body(sample.Item2 + Vector3.up * .25f, Vector3.one, 500);
            Physics.SyncTransforms();
            for (int i = 0; i < 150; i++) { Call(water, "FixedUpdate"); Physics.Simulate(.02f); }
            float y = rb.position.y;
            if (sample.Item1 == 20) reference = y;
            Check(Mathf.Abs(y - reference) < .02f && Mathf.Abs(y) < .03f, "Плавучесть далеко от начала координат");
            report.AppendLine("Размер=" + sample.Item1 + ", точка=" + sample.Item2 + ", высота тела=" + y);
            Object.DestroyImmediate(rb.gameObject); Object.DestroyImmediate(water.gameObject);
        }
    }

    static void WaveMotion(StringBuilder report)
    {
        var water = Water(2000); water.рисоватьВолны = true; water.высотаВолн = 1;
        Call(water, "ПодготовитьВолны");
        float previous = Time.fixedDeltaTime;
        try
        {
            foreach (float dt in new[] { .01f, .02f, .04f })
            {
                Time.fixedDeltaTime = dt;
                var rb = Body(Vector3.zero, Vector3.one, 500);
                float height = 0, tilt = 0;
                for (int i = 0; i < Mathf.RoundToInt(12 / dt); i++)
                {
                    Call(water, "Толкать", rb, 0f, i * dt); Physics.Simulate(dt);
                    height = Mathf.Max(height, Mathf.Abs(rb.position.y));
                    tilt = Mathf.Max(tilt, Vector3.Angle(rb.rotation * Vector3.up, Vector3.up));
                }
                Check(height > .005f && height < 1 && tilt < 45 && float.IsFinite(rb.position.y), "Раскачивание на волнах");
                report.AppendLine("Шаг=" + dt + ", максимальное отклонение=" + height + ", крен=" + tilt);
                Object.DestroyImmediate(rb.gameObject);
            }
        }
        finally { Time.fixedDeltaTime = previous; Object.DestroyImmediate(water.gameObject); }
    }

    static void BoatInWaves(StringBuilder report)
    {
        var water = Water(2000); water.рисоватьВолны = true; water.высотаВолн = 1;
        Call(water, "ПодготовитьВолны");
        foreach (float mass in new[] { 2500f, 6000f })
        foreach (float speed in new[] { 0f, 10f })
        {
            var rb = Body(Vector3.up * .15f, new Vector3(2, .95f, 4.8f), mass);
            rb.centerOfMass = new Vector3(0, -.25f, 0); rb.rotation = Quaternion.Euler(5, 0, 8);
            rb.linearVelocity = Vector3.forward * speed;
            var boat = rb.gameObject.AddComponent<Лодка>();
            boat.управляетИгрок = false; boat.газ = .2f; boat.руль = .4f;
            Physics.SyncTransforms();
            float tilt = 0, angular = 0;
            for (int i = 0; i < 500; i++)
            {
                Call(water, "Толкать", rb, 0f, i * .02f); Call(boat, "FixedUpdate"); Physics.Simulate(.02f);
                tilt = Mathf.Max(tilt, Vector3.Angle(rb.rotation * Vector3.up, Vector3.up));
                angular = Mathf.Max(angular, rb.angularVelocity.magnitude);
            }
            report.AppendLine("Лодка на волнах, масса=" + mass + ", ход=" + speed + ", крен=" + tilt + ", угловая скорость=" + angular);
            Check(tilt < 35 && angular < 10 && float.IsFinite(rb.position.y), "Устойчивость лодки на волнах");
            Object.DestroyImmediate(rb.gameObject);
        }
        Object.DestroyImmediate(water.gameObject);
    }

    static void Steering(StringBuilder report)
    {
        var water = Water(2000);
        foreach (float scale in new[] { .5f, 1f, 5f })
        foreach (float ratio in new[] { .3f, .8f })
        foreach (float speed in new[] { -20f, 0f, 2f, 20f, 50f })
        foreach (float setting in new[] { 2f, 1000f })
        {
            Vector3 size = new Vector3(2, .95f, 4.8f) * scale;
            float mass = 1000 * size.x * size.y * size.z * ratio;
            var rb = Body(new Vector3(0, (.5f - ratio) * size.y, 0), size, mass);
            var boat = rb.gameObject.AddComponent<Лодка>();
            boat.управляетИгрок = false; boat.эффективностьРуля = setting;
            boat.руль = 1; boat.газ = 0; rb.linearVelocity = Vector3.forward * speed;
            Physics.SyncTransforms();
            Check(Call(typeof(Вода), "НайтиДляКорпуса", rb.worldCenterOfMass, rb.position.y - size.y / 2,
                rb.position.y + size.y / 2, rb.gameObject.scene.GetPhysicsScene()) != null, "Автопоиск воды");
            float initialYaw = 0;
            for (int i = 0; i < 25; i++)
            {
                Call(water, "FixedUpdate"); Call(boat, "FixedUpdate"); Physics.Simulate(.02f);
                if (i == 0) initialYaw = rb.angularVelocity.y;
                Check(float.IsFinite(rb.position.x) && float.IsFinite(rb.linearVelocity.magnitude) &&
                    float.IsFinite(rb.angularVelocity.magnitude), "Численная устойчивость");
            }
            if (speed == 0) Check(Mathf.Abs(initialYaw) < .0001f, "Руль на месте");
            else Check(initialYaw * Mathf.Sign(speed) > 0, "Знак поворота");
            report.AppendLine("Масштаб=" + scale + ", доля массы=" + ratio + ", ход=" + speed + ", руль=" + setting +
                ", первый yaw=" + initialYaw + ", итог yaw=" + rb.angularVelocity.y + ", скорость=" + rb.linearVelocity.magnitude);
            Object.DestroyImmediate(rb.gameObject);
        }
        var sample = Body(Vector3.zero, new Vector3(2, 1, 5), 2500);
        sample.useGravity = false; sample.linearVelocity = Vector3.forward * 100;
        Vector3 stern = Vector3.back * 1.75f;
        Vector3 impulse = (Vector3)Call(typeof(Лодка), "ИмпульсРуля", sample, stern, Vector3.forward, Vector3.right,
            Vector3.zero, 1f, 1000f, 100000f, 1f, .02f);
        Vector3 normal = Vector3.right * Mathf.Cos(35 * Mathf.Deg2Rad) + Vector3.forward * Mathf.Sin(35 * Mathf.Deg2Rad);
        float before = Vector3.Dot(sample.GetPointVelocity(stern), normal);
        sample.AddForceAtPosition(impulse, stern, ForceMode.Impulse); Physics.Simulate(.02f);
        float after = Vector3.Dot(sample.GetPointVelocity(stern), normal);
        Check(after >= 0 && after < before, "Ограничение импульса руля: до=" + before + ", после=" + after);
        Object.DestroyImmediate(sample.gameObject); Object.DestroyImmediate(water.gameObject);
    }

    static void MigrationAndEngine()
    {
        var water = Water(2000);
        var rb = Body(Vector3.zero, new Vector3(2, 1, 5), 2500);
        rb.useGravity = false;
        var boat = rb.gameObject.AddComponent<Лодка>();
        Check((bool)boat.автоПоискВоды, "Новая лодка использует автопоиск");
        Set(boat, "_версияПоискаВоды", 0);
        boat.OnAfterDeserialize();
        Check(!(bool)boat.автоПоискВоды, "Старая лодка сохраняет ручной поиск");
        boat.запасДоВоды = 3;
        Check(!(bool)boat.автоПоискВоды && Mathf.Abs((float)boat.запасДоВоды - 3) < .001f, "Старый API");
        boat.автоПоискВоды = true; boat.управляетИгрок = false; boat.руль = 0;
        float forward = 0;
        foreach (float gas in new[] { 1f, 0f, -1f })
        {
            rb.linearVelocity = rb.angularVelocity = Vector3.zero;
            boat.газ = gas;
            Call(boat, "FixedUpdate"); Physics.Simulate(.02f);
            if (gas > 0) { forward = rb.linearVelocity.z; Check(forward > 0, "Газ вперёд"); }
            else if (gas == 0) Check(Mathf.Abs(rb.linearVelocity.z) < .0001f, "Нулевой газ");
            else Check(Mathf.Abs(rb.linearVelocity.z + forward * .4f) < .0001f, "Задний ход");
        }
        Object.DestroyImmediate(rb.gameObject); Object.DestroyImmediate(water.gameObject);
    }

    static void FloatingDeck()
    {
        var water = Water(2000);
        var ship = new GameObject("Плавающий корабль");
        var rb = ship.AddComponent<Rigidbody>();
        rb.mass = 96000; rb.linearDamping = 0; rb.angularDamping = 0;
        var volume = new GameObject("Объём корпуса");
        volume.transform.SetParent(ship.transform, false);
        var marker = volume.AddComponent<ОбъёмПлавучести>();
        Check(marker.коробка.isTrigger, "Объём создаётся как триггер");
        marker.коробка.size = new Vector3(8, 2, 12);
        var deck = new GameObject("Палуба");
        deck.transform.SetParent(ship.transform, false); deck.transform.localPosition = Vector3.up * 1.2f;
        deck.AddComponent<BoxCollider>().size = new Vector3(8, .2f, 12);
        rb.centerOfMass = Vector3.zero;
        var character = new GameObject("Персонаж на корабле");
        character.transform.position = new Vector3(0, 2.33f, 0);
        var person = character.AddComponent<Персонаж>();
        var controller = character.GetComponent<CharacterController>();
        Physics.SyncTransforms();
        controller.Move(Vector3.down * .2f); Call(person, "ЗапомнитьОпору");
        Check(person.наЧёмСтоит == deck.transform, "Опора на палубе плавающего судна");
        rb.linearVelocity = Vector3.forward; rb.angularVelocity = Vector3.up * .1f;
        for (int i = 0; i < 50; i++)
        {
            Call(water, "FixedUpdate"); Physics.Simulate(.02f);
            Call(person, "ЕхатьНаОпоре");
            controller.Move(ship.transform.forward * .02f + Vector3.down * .05f);
            Call(person, "ЗапомнитьОпору");
        }
        Vector3 relative = ship.transform.InverseTransformPoint(character.transform.position);
        Check(person.наЧёмСтоит == deck.transform && relative.z > .7f && Mathf.Abs(rb.position.y) < .25f,
            "Перемещение по плавающей палубе");
        Object.DestroyImmediate(character); Object.DestroyImmediate(ship); Object.DestroyImmediate(water.gameObject);
    }

    static void Deck()
    {
        var ship = new GameObject("Палуба");
        var rb = ship.AddComponent<Rigidbody>(); rb.isKinematic = true;
        ship.AddComponent<BoxCollider>().size = new Vector3(200, 1, 200);
        var character = new GameObject("Персонаж");
        character.transform.position = new Vector3(80, 1.55f, 0);
        var person = character.AddComponent<Персонаж>();
        var controller = character.GetComponent<CharacterController>();
        Physics.SyncTransforms();
        controller.Move(Vector3.down * .2f);
        Call(person, "ЗапомнитьОпору");
        Check(person.наЧёмСтоит == ship.transform, "Персонаж стоит на палубе");
        Vector3 local = ship.transform.InverseTransformPoint(character.transform.position);
        ship.transform.rotation = Quaternion.Euler(0, 2, 0);
        Physics.SyncTransforms();
        Vector3 expected = ship.transform.TransformPoint(local);
        Call(person, "ЕхатьНаОпоре");
        Check(Vector3.Distance(character.transform.position, expected) < .1f, "Перенос на длинной вращающейся палубе");
        Check(Mathf.Abs(Mathf.DeltaAngle(character.transform.eulerAngles.y, 2)) < .1f, "Поворот на палубе");
        Object.DestroyImmediate(character); Object.DestroyImmediate(ship);
    }

    static void Profile(StringBuilder report)
    {
        foreach (float size in new[] { 20f, 2000f, 200000f })
        {
            var water = Water(size);
            var bodies = new Rigidbody[128];
            for (int i = 0; i < bodies.Length; i++)
            {
                bodies[i] = Body(new Vector3((i % 16 - 8) * .8f, -2, (i / 16 - 4) * .8f), Vector3.one * .5f, 100);
                bodies[i].useGravity = false;
            }
            Physics.SyncTransforms();
            foreach (bool waves in new[] { false, true })
            {
                water.рисоватьВолны = waves;
                for (int j = 0; j < 3; j++) { Call(water, "FixedUpdate"); Physics.Simulate(.02f); }
                var sw = Stopwatch.StartNew(); double total = 0;
                for (int j = 0; j < 12; j++)
                {
                    sw.Restart(); Call(water, "FixedUpdate"); sw.Stop(); total += sw.Elapsed.TotalMilliseconds;
                    Physics.Simulate(.02f);
                }
                report.AppendLine("Профиль: размер=" + size + ", тел=128, волны=" + waves + ", мс/шаг=" + (total / 12).ToString("F3", CultureInfo.InvariantCulture));
            }
            foreach (var b in bodies) Object.DestroyImmediate(b.gameObject);
            Object.DestroyImmediate(water.gameObject);
        }
    }

    static void OnPlay(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(Key, false)) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            var mode = Physics.simulationMode; var gravity = Physics.gravity; float dt = Time.fixedDeltaTime;
            var report = new StringBuilder("Runity 1.13.13, Unity " + Application.unityVersion + ", dt=0.02\n");
            try
            {
                Physics.simulationMode = SimulationMode.Script; Physics.gravity = new Vector3(0, -9.81f, 0); Time.fixedDeltaTime = .02f;
                ScaleAndWaves(report); Buoyancy(report); DistantPhysics(report); WaveMotion(report); BoatInWaves(report); Steering(report); MigrationAndEngine(); Deck(); FloatingDeck(); Profile(report);
                string output = Environment.GetEnvironmentVariable("RUNITY_STAGE025_OUTPUT");
                if (!string.IsNullOrEmpty(output)) File.WriteAllText(output, report.ToString());
                Debug.Log("RUNITY_STAGE025_PASS\n" + report);
                SessionState.SetInt(Key + "Result", 0);
            }
            catch (Exception e) { Debug.LogException(e); SessionState.SetInt(Key + "Result", 1); }
            finally { Physics.simulationMode = mode; Physics.gravity = gravity; Time.fixedDeltaTime = dt; }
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
