#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class Stage012Physics
{
    const string Ключ = "Runity012Physics";
    static Stage012Physics() => EditorApplication.playModeStateChanged += ПриСменеРежима;

    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Contains("Runity-012-Verification"))
            throw new Exception("Запускайте только в отдельном проверочном проекте этапа 012.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(Ключ, true);
        EditorApplication.isPlaying = true;
    }

    static GameObject Создать(string имя, Vector3 позиция)
    {
        var объект = new GameObject(имя);
        объект.transform.position = позиция;
        return объект;
    }

    static void Проверить()
    {
        var тела = new Rigidbody[3, 3];
        for (int форма = 0; форма < 3; форма++)
        for (int трение = 0; трение < 3; трение++)
        {
            float x = форма * 30, z = трение * 4;
            var пол = Создать("Пол", new Vector3(x, -0.5f, z));
            var коробка = пол.AddComponent<КоллайдерКуб>();
            коробка.размер = new Vector3(20, 1, 3);
            коробка.трение = трение == 0 ? 0 : 1;
            коробка.упругость = 0;
            var объект = Создать("Тело", new Vector3(x, форма == 2 ? 1.01f : 0.51f, z));
            Коллайдер3D коллайдер = форма == 0 ? объект.AddComponent<КоллайдерКуб>() :
                форма == 1 ? объект.AddComponent<КоллайдерСфера>() : объект.AddComponent<КоллайдерКапсула>();
            коллайдер.трение = трение == 2 ? 1 : 0;
            коллайдер.упругость = 0;
            var тело = объект.AddComponent<Rigidbody>();
            тело.constraints = RigidbodyConstraints.FreezeRotation;
            тело.linearDamping = 0;
            тела[форма, трение] = тело;
        }
        Physics.SyncTransforms();
        for (int i = 0; i < 15; i++) Physics.Simulate(0.02f);
        foreach (Rigidbody тело in тела) тело.linearVelocity = Vector3.right * 4;
        for (int i = 0; i < 15; i++) Physics.Simulate(0.02f);
        for (int форма = 0; форма < 3; форма++)
        {
            float скользит = Mathf.Abs(тела[форма, 0].linearVelocity.x);
            float среднее = Mathf.Abs(тела[форма, 1].linearVelocity.x);
            float держит = Mathf.Abs(тела[форма, 2].linearVelocity.x);
            Debug.Log($"Runity 012 трение, форма {форма}, скорости {скользит:F2} / {среднее:F2} / {держит:F2}");
            if (!(скользит > среднее + 0.5f && среднее > держит + 0.5f))
                throw new Exception("Неожиданное сочетание трения, форма " + форма);
        }

        var ветер = Создать("Ветер", new Vector3(200, 1, 0)).AddComponent<Ветер>();
        ветер.направление = Vector3.right;
        ветер.порывы = 0;
        ветер.ограничитьЗоной = true;
        ветер.размерЗоны = Vector3.one * 8;
        ветер.качество = КачествоВетра.СвободныйПоток;
        var груз = GameObject.CreatePrimitive(PrimitiveType.Cube).AddComponent<Rigidbody>();
        груз.position = new Vector3(200, 1, 0);
        груз.useGravity = false;
        MethodInfo шагВетра = typeof(Ветер).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
        Physics.SyncTransforms();
        шагВетра.Invoke(ветер, null);
        Physics.Simulate(0.02f);
        if (груз.linearVelocity.x <= 0) throw new Exception("Ветер не толкает тело");
        груз.linearVelocity = Vector3.zero;
        var стена = GameObject.CreatePrimitive(PrimitiveType.Cube);
        стена.transform.position = new Vector3(197, 1, 0);
        стена.transform.localScale = new Vector3(0.2f, 4, 4);
        ветер.качество = КачествоВетра.ВетроваяТень;
        Physics.SyncTransforms();
        шагВетра.Invoke(ветер, null);
        Physics.Simulate(0.02f);
        if (Mathf.Abs(груз.linearVelocity.x) > 0.01f) throw new Exception("Стена не перекрыла ветер");

        var область = Создать("Вода", new Vector3(300, -2, 0));
        var объём = область.AddComponent<BoxCollider>();
        объём.size = new Vector3(20, 4, 20);
        объём.isTrigger = true;
        var вода = область.AddComponent<Вода>();
        вода.течение = Vector3.right * 2;
        вода.высотаВолн = 0;
        вода.плотность = 1;
        var поплавок = GameObject.CreatePrimitive(PrimitiveType.Cube).AddComponent<Rigidbody>();
        поплавок.position = new Vector3(300, -0.5f, 0);
        поплавок.useGravity = false;
        поплавок.mass = 10;
        Physics.SyncTransforms();
        typeof(Вода).GetMethod("Толкать", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(вода, new object[] { поплавок, 0f, 0f });
        Physics.Simulate(0.02f);
        if (поплавок.linearVelocity.x <= 0) throw new Exception("Течение не переносит тело");
    }

    static void ПриСменеРежима(PlayModeStateChange состояние)
    {
        if (!SessionState.GetBool(Ключ, false)) return;
        if (состояние == PlayModeStateChange.EnteredPlayMode)
        {
            try
            {
                Physics.simulationMode = SimulationMode.Script;
                Проверить();
                Debug.Log("PASS Runity 012 play physics");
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
