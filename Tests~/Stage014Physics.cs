#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class Stage014Physics
{
    const string Ключ = "Runity014Physics";
    static Stage014Physics() => EditorApplication.playModeStateChanged += ПриСменеРежима;

    public static void Run()
    {
        string проект = System.IO.Directory.GetParent(Application.dataPath)?.Name;
        if (!Application.isBatchMode || (проект != "Runity-014-Verification" && проект != "Runity-012-Verification-20261218"))
            throw new InvalidOperationException("Нужен отдельный проверочный проект Runity.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(Ключ, true);
        EditorApplication.isPlaying = true;
    }

    static void Проверить(bool условие, string сообщение)
    {
        if (!условие) throw new InvalidOperationException(сообщение);
    }

    static void ПроверитьБлизость(float значение, float ожидается, float допуск, string сообщение)
    {
        Проверить(Mathf.Abs(значение - ожидается) <= допуск, $"{сообщение}: {значение}, ожидалось {ожидается}.");
    }

    static void ПроверитьВоду()
    {
        Physics.simulationMode = SimulationMode.Script;
        var объектВоды = new GameObject("Проверка воды");
        объектВоды.transform.position = new Vector3(0, -5, 0);
        var объём = объектВоды.AddComponent<BoxCollider>();
        объём.size = new Vector3(10, 10, 10);
        объём.isTrigger = true;
        var вода = объектВоды.AddComponent<Вода>();
        вода.высотаВолн = 1;
        вода.течение = Vector3.right;
        вода.рисоватьВолны = false;
        ПроверитьБлизость(вода.ВысотаПоверхности(new Vector3(2, 0, 1)), 0, 0.0001f, "Выключенные волны дают ровную поверхность");
        var скоростьВолны = typeof(Вода).GetMethod("СкоростьВолны", BindingFlags.Instance | BindingFlags.NonPublic);
        var скорость = (Vector3)скоростьВолны.Invoke(вода, new object[] { new Vector3(2, 0, 1), 0f, 1f });
        Проверить((скорость - Vector3.right).sqrMagnitude < 0.000001f, "Течение сохраняется при выключенных волнах.");
        вода.рисоватьВолны = true;
        float высота1 = вода.ВысотаПоверхности(Vector3.zero);
        float высота2 = вода.ВысотаПоверхности(new Vector3(2, 0, 1));
        Проверить(Mathf.Abs(высота1 - высота2) > 0.0001f, "После включения поверхность снова движется.");
        вода.высотаВолн = 0;
        вода.течение = Vector3.zero;
        var объект = new GameObject("Составное тело");
        объект.transform.position = new Vector3(0, -3, 0);
        var физика = объект.AddComponent<ФизическоеТело>();
        var тело = физика.оригинал;
        тело.useGravity = false;
        физика.масса = 1000;
        var первая = new GameObject("Первая часть");
        первая.transform.SetParent(объект.transform, false);
        первая.transform.localPosition = Vector3.left;
        var коллайдер1 = первая.AddComponent<BoxCollider>();
        var вторая = new GameObject("Вторая часть");
        вторая.transform.SetParent(объект.transform, false);
        вторая.transform.localPosition = Vector3.right;
        var коллайдер2 = вторая.AddComponent<BoxCollider>();
        var шаг = typeof(Вода).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);

        float СкоростьПослеШага()
        {
            тело.linearVelocity = Vector3.zero;
            тело.angularVelocity = Vector3.zero;
            тело.WakeUp();
            Physics.SyncTransforms();
            шаг.Invoke(вода, null);
            Physics.Simulate(0.02f);
            return тело.linearVelocity.y;
        }

        // Объект уже под водой до включения компонента, события входа не требуются.
        вода.enabled = false;
        вода.enabled = true;
        ПроверитьБлизость(СкоростьПослеШага(), -Physics.gravity.y * 2 * 0.02f, 0.01f, "Вытеснение двумя частями");
        Physics.IgnoreCollision(объём, коллайдер1, true);
        ПроверитьБлизость(СкоростьПослеШага(), -Physics.gravity.y * 0.02f, 0.01f, "Игнорируемая часть не создаёт плавучесть");
        коллайдер2.enabled = false;
        ПроверитьБлизость(СкоростьПослеШага(), 0, 0.01f, "Отключённая часть не создаёт плавучесть");
        Physics.IgnoreCollision(объём, коллайдер1, false);
        объём.size = new Vector3(10, 2, 10);
        ПроверитьБлизость(СкоростьПослеШага(), 0, 0.01f, "Тело вне изменённого объёма");
        объектВоды.transform.position = new Vector3(0, -3, 0);
        ПроверитьБлизость(СкоростьПослеШага(), -Physics.gravity.y * 0.02f, 0.01f, "Изменение объёма восстанавливает плавучесть");

        физика.плотность = 500;
        ПроверитьБлизость(тело.mass, 500, 0.1f, "Плотность учитывает активные части");
        коллайдер2.enabled = true;
        физика.ПересчитатьМассуПоПлотности();
        ПроверитьБлизость(тело.mass, 1000, 0.1f, "Плотность составного тела");
        объект.transform.rotation = Quaternion.Euler(23, 57, 18);
        физика.ПересчитатьМассуПоПлотности();
        ПроверитьБлизость(тело.mass, 1000, 0.1f, "Поворот не меняет массу");
        физика.центрТяжести = new Vector3(0, -0.2f, 0);
        физика.автоЦентрТяжести = true;
        Проверить(тело.automaticCenterOfMass, "Автоматический центр тяжести не восстановлен.");
    }

    static void ПроверитьТрение()
    {
        Physics.simulationMode = SimulationMode.Script;
        Physics2D.simulationMode = SimulationMode2D.Script;
        var пол = new GameObject("Пол 3D");
        пол.transform.position = new Vector3(0, -0.5f, 40);
        var поверхность = пол.AddComponent<КоллайдерКуб>();
        поверхность.размер = new Vector3(40, 1, 10);
        поверхность.трение = 0;
        Rigidbody СоздатьТело3D(float z, float трение)
        {
            var объект = new GameObject("Скользящее тело 3D");
            объект.transform.position = new Vector3(0, 0.51f, z);
            var форма = объект.AddComponent<КоллайдерКуб>();
            форма.трение = трение;
            var тело = объект.AddComponent<ФизическоеТело>().оригинал;
            тело.freezeRotation = true;
            тело.linearVelocity = Vector3.right * 3;
            return тело;
        }
        Rigidbody гладкое = СоздатьТело3D(38, 0), шершавое = СоздатьТело3D(42, 1);
        Physics.SyncTransforms();
        for (int i = 0; i < 30; i++) Physics.Simulate(0.02f);
        Проверить(гладкое.linearVelocity.x > шершавое.linearVelocity.x + 0.5f, "Трение 3D не влияет на скольжение.");

        var пол2D = new GameObject("Пол 2D");
        пол2D.transform.position = new Vector3(0, 49.5f, 0);
        var поверхность2D = пол2D.AddComponent<КоллайдерПрямоугольник2D>();
        поверхность2D.размер = new Vector2(40, 1);
        поверхность2D.трение = 0;
        Rigidbody2D СоздатьТело2D(float x, float трение)
        {
            var объект = new GameObject("Скользящее тело 2D");
            объект.transform.position = new Vector3(x, 50.51f, 0);
            var форма = объект.AddComponent<КоллайдерПрямоугольник2D>();
            форма.трение = трение;
            var тело = объект.AddComponent<ФизическоеТело2D>().оригинал;
            тело.freezeRotation = true;
            тело.linearVelocity = Vector2.right * 3;
            return тело;
        }
        Rigidbody2D гладкое2D = СоздатьТело2D(-4, 0), шершавое2D = СоздатьТело2D(4, 1);
        Physics2D.SyncTransforms();
        for (int i = 0; i < 30; i++) Physics2D.Simulate(0.02f);
        Проверить(гладкое2D.linearVelocity.x > шершавое2D.linearVelocity.x + 0.5f, "Трение 2D не влияет на скольжение.");
    }

    static void ПроверитьЛокальнуюСценуИСетку()
    {
        Scene сцена = SceneManager.CreateScene("Проверка локальной физики", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
        var водаОбъект = new GameObject("Вода без начального коллайдера");
        SceneManager.MoveGameObjectToScene(водаОбъект, сцена);
        водаОбъект.transform.position = new Vector3(100, -5, 0);
        var вода = водаОбъект.AddComponent<Вода>();
        вода.высотаВолн = 0;
        var объём = водаОбъект.AddComponent<BoxCollider>();
        объём.size = new Vector3(10, 10, 10);
        объём.isTrigger = true;

        var объект = new GameObject("Октаэдр");
        SceneManager.MoveGameObjectToScene(объект, сцена);
        объект.transform.position = new Vector3(100, -3, 0);
        var сетка = new Mesh();
        сетка.vertices = new[] { Vector3.up, Vector3.down, Vector3.right, Vector3.forward, Vector3.left, Vector3.back };
        сетка.triangles = new[] { 0,3,2, 0,4,3, 0,5,4, 0,2,5, 1,2,3, 1,3,4, 1,4,5, 1,5,2 };
        сетка.RecalculateBounds();
        var форма = объект.AddComponent<MeshCollider>();
        форма.convex = true;
        форма.sharedMesh = сетка;
        var физика = объект.AddComponent<ФизическоеТело>();
        var тело = физика.оригинал;
        тело.useGravity = false;
        Physics.SyncTransforms();
        физика.плотность = 100;
        ПроверитьБлизость(тело.mass, 400f / 3f, 5, "Объём выпуклой сетки");
        физика.масса = 1000;

        // Коллайдер в основной сцене не должен получать силы локальной воды.
        var чужой = new GameObject("Тело другой физической сцены");
        чужой.transform.position = объект.transform.position;
        чужой.AddComponent<BoxCollider>();
        var чужоеТело = чужой.AddComponent<Rigidbody>();
        чужоеТело.useGravity = false;
        Physics.SyncTransforms();
        typeof(Вода).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(вода, null);
        сцена.GetPhysicsScene().Simulate(0.02f);
        Physics.Simulate(0.02f);
        ПроверитьБлизость(тело.linearVelocity.y, -Physics.gravity.y * (4f / 3f) * 0.02f, 0.03f, "Плавучесть сетки в локальной сцене");
        Проверить(тело.angularVelocity.magnitude < 0.05f, "Симметричная сетка не должна вращаться.");
        Проверить(чужоеТело.linearVelocity.sqrMagnitude < 0.0001f, "Вода затронула другую физическую сцену.");
    }

    static void ПроверитьВетер()
    {
        Scene сцена = SceneManager.CreateScene("Проверка ветра", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
        GameObject Создать(string имя, Vector3 позиция)
        {
            var объект = new GameObject(имя);
            SceneManager.MoveGameObjectToScene(объект, сцена);
            объект.transform.position = позиция;
            return объект;
        }
        var объект = Создать("Тело на ветру", Vector3.zero);
        объект.AddComponent<BoxCollider>();
        var тело = объект.AddComponent<Rigidbody>();
        тело.useGravity = false;
        тело.mass = 10;
        тело.linearDamping = 0;
        тело.freezeRotation = true;
        var стена = Создать("Преграда", Vector3.left * 2).AddComponent<BoxCollider>();
        стена.size = new Vector3(1, 4, 4);
        var ветер = Создать("Ветер", Vector3.zero).AddComponent<Ветер>();
        ветер.направление = Vector3.right;
        ветер.скорость = 5;
        ветер.порывы = 0;
        ветер.качество = КачествоВетра.СвободныйПоток;
        var шаг = typeof(Ветер).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
        float СкоростьПослеШага()
        {
            тело.linearVelocity = Vector3.zero;
            тело.WakeUp();
            Physics.SyncTransforms();
            шаг.Invoke(ветер, null);
            сцена.GetPhysicsScene().Simulate(0.02f);
            return тело.linearVelocity.x;
        }
        float простой = СкоростьПослеШага();
        Проверить(простой > 0.01f, "Простой ветер не ускоряет тело.");
        ветер.качество = КачествоВетра.ВетроваяТень;
        float закрыто = СкоростьПослеШага();
        стена.enabled = false;
        float открыто = СкоростьПослеШага();
        Проверить(закрыто < открыто * 0.25f && открыто > 0.01f, "Преграда не ослабляет ветер.");
    }

    static void ПриСменеРежима(PlayModeStateChange состояние)
    {
        if (!SessionState.GetBool(Ключ, false)) return;
        if (состояние == PlayModeStateChange.EnteredPlayMode)
        {
            try
            {
                ПроверитьВоду();
                ПроверитьЛокальнуюСценуИСетку();
                ПроверитьВетер();
                ПроверитьТрение();
                Debug.Log("PASS Runity 014 physics");
                SessionState.SetInt(Ключ + "Result", 0);
            }
            catch (Exception ошибка)
            {
                Debug.LogException(ошибка);
                SessionState.SetInt(Ключ + "Result", 1);
            }
            EditorApplication.isPlaying = false;
        }
        else if (состояние == PlayModeStateChange.EnteredEditMode)
        {
            int результат = SessionState.GetInt(Ключ + "Result", 1);
            SessionState.EraseBool(Ключ);
            EditorApplication.Exit(результат);
        }
    }
}
#endif
