#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class Stage013Physics
{
    const string Ключ = "Runity013Physics";
    static Stage013Physics() => EditorApplication.playModeStateChanged += ПриСменеРежима;

    public static void Run()
    {
        if (!Application.isBatchMode || !(Application.dataPath.Contains("Runity-013-Verification") ||
            Application.dataPath.Contains("Runity-012-Verification")))
            throw new InvalidOperationException("Нужен отдельный проверочный проект.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(Ключ, true);
        EditorApplication.isPlaying = true;
    }

    static void Проверить()
    {
        Physics.simulationMode = SimulationMode.Script;
        var объектВоды = new GameObject("Вода");
        объектВоды.transform.position = new Vector3(0, -2, 0);
        var объём = объектВоды.AddComponent<BoxCollider>();
        объём.size = new Vector3(30, 4, 30);
        объём.isTrigger = true;
        var отрисовщик = объектВоды.AddComponent<MeshRenderer>();
        отрисовщик.sharedMaterial = Resources.Load<Material>("Runity/Вода");
        var вода = объектВоды.AddComponent<Вода>();
        вода.высотаВолн = 0;
        вода.течение = Vector3.right * 1.5f;
        var объект = new GameObject("Корпус");
        var форма = объект.AddComponent<BoxCollider>();
        форма.size = new Vector3(2, 0.95f, 4.8f);
        var лодка = объект.AddComponent<Лодка>();
        var физика = объект.GetComponent<ФизическоеТело>();
        физика.масса = 2500;
        лодка.управляетИгрок = false;
        лодка.газ = 1;
        лодка.руль = 0.5f;
        var обновитьВоду = typeof(Вода).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
        var свойства = new MaterialPropertyBlock();
        обновитьВоду.Invoke(вода, null);
        отрисовщик.GetPropertyBlock(свойства);
        if (свойства.GetFloat("_BoatCount") != 1) throw new InvalidOperationException("Маска лодки не передана воде.");
        лодка.вырезатьВоду = false;
        обновитьВоду.Invoke(вода, null);
        отрисовщик.GetPropertyBlock(свойства);
        if (свойства.GetFloat("_BoatCount") != 0) throw new InvalidOperationException("Маска лодки не отключена.");
        лодка.вырезатьВоду = true;
        var шагВоды = typeof(Вода).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
        var шагЛодки = typeof(Лодка).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
        Physics.SyncTransforms();
        for (int i = 0; i < 120; i++)
        {
            шагВоды.Invoke(вода, null);
            шагЛодки.Invoke(лодка, null);
            Physics.Simulate(0.02f);
        }
        var тело = физика.оригинал;
        Debug.Log($"Runity 013 лодка: позиция {тело.position}, скорость {тело.linearVelocity}, вращение {тело.angularVelocity}");
        if (тело.position.y < -1 || тело.position.y > 1 || тело.linearVelocity.z < 0.2f ||
            тело.linearVelocity.x <= 0 || Mathf.Abs(тело.angularVelocity.y) < 0.01f)
            throw new InvalidOperationException("Плавучесть, течение или управление лодкой не работают.");
    }

    static void ПриСменеРежима(PlayModeStateChange состояние)
    {
        if (!SessionState.GetBool(Ключ, false)) return;
        if (состояние == PlayModeStateChange.EnteredPlayMode)
        {
            try
            {
                Проверить();
                Debug.Log("PASS Runity 013 play physics");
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
