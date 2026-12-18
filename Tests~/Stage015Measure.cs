
#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class Stage015Measure
{
    const string Key = "Runity015Measure";
    static Stage015Measure() => EditorApplication.playModeStateChanged += OnPlay;
    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Contains("Runity-1131-Verification-"))
            throw new InvalidOperationException("Нужен проверочный проект.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(Key, true);
        EditorApplication.isPlaying = true;
    }
    static void OnPlay(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(Key, false)) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            var simulation = Physics.simulationMode;
            float step = Time.fixedDeltaTime;
            try { Measure(); SessionState.SetInt(Key + "Result", 0); }
            catch (Exception e) { Debug.LogException(e); SessionState.SetInt(Key + "Result", 1); }
            finally { Physics.simulationMode = simulation; Time.fixedDeltaTime = step; }
            EditorApplication.isPlaying = false;
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.EraseBool(Key);
            EditorApplication.Exit(SessionState.GetInt(Key + "Result", 1));
        }
    }
    static void Measure()
    {
        var sb = new StringBuilder();
        var waterObj = new GameObject("Вода");
        waterObj.transform.position = new Vector3(0, -5, 0);
        var box = waterObj.AddComponent<BoxCollider>(); box.size = new Vector3(100, 10, 100); box.isTrigger = true;
        var water = waterObj.AddComponent<Вода>();
        var method = typeof(Вода).GetMethod("Толкать", BindingFlags.Instance | BindingFlags.NonPublic);
        if (method == null) throw new Exception("Нет метода расчёта воды.");
        var obj = new GameObject("Тело");
        obj.AddComponent<BoxCollider>();
        var rb = obj.AddComponent<Rigidbody>(); rb.mass = 500; rb.linearDamping = 0; rb.angularDamping = 0;
        Physics.simulationMode = SimulationMode.Script;
        float oldDt = Time.fixedDeltaTime;
        foreach (float dt in new[] { 0.01f, 0.02f, 0.04f })
        {
            Time.fixedDeltaTime = dt;
            foreach (float drag in new[] { 2f, 20f, 25f, 250f })
            {
                water.рисоватьВолны = false; water.плотность = 1000; water.сопротивление = drag;
                rb.position = new Vector3(0, -5, 0); rb.rotation = Quaternion.identity;
                rb.linearVelocity = Vector3.right; rb.angularVelocity = Vector3.zero;
                rb.useGravity = false; Physics.SyncTransforms();
                for (int i = 0; i < Mathf.RoundToInt(0.2f / dt); i++)
                { method.Invoke(water, new object[] { rb, 0f, i * dt }); Physics.Simulate(dt); }
                sb.AppendLine($"drag dt={dt:F2} R={drag:F0} vx={rb.linearVelocity.x:F6}");
            }
            foreach (float drag in new[] { 2f, 20f, 25f, 250f })
            {
                water.рисоватьВолны = false; water.плотность = 1000; water.сопротивление = drag;
                rb.useGravity = true; rb.position = new Vector3(0, 0.3f, 0); rb.rotation = Quaternion.identity;
                rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; Physics.SyncTransforms();
                float min = 100, max = -100, peak = 0;
                for (int i = 0; i < Mathf.RoundToInt(6 / dt); i++)
                {
                    method.Invoke(water, new object[] { rb, 0f, i * dt }); Physics.Simulate(dt);
                    if (i * dt > 4) { min = Mathf.Min(min, rb.position.y); max = Mathf.Max(max, rb.position.y); peak = Mathf.Max(peak, Mathf.Abs(rb.linearVelocity.y)); }
                }
                sb.AppendLine($"float dt={dt:F2} R={drag:F0} y={rb.position.y:F5} tailRange={max-min:F5} tailV={peak:F5}");
            }
        }
        Time.fixedDeltaTime = oldDt;
        UnityEngine.Object.DestroyImmediate(obj);
        var boat = new GameObject("Лодка"); var bcol = boat.AddComponent<BoxCollider>(); bcol.size = new Vector3(2, 0.95f, 4.8f);
        var b = boat.AddComponent<Лодка>(); var body = boat.GetComponent<Rigidbody>(); body.mass = 2500; body.linearDamping = 0; body.angularDamping = 0;
        body.centerOfMass = new Vector3(0, -0.25f, 0); b.управляетИгрок = false; b.газ = 1;
        var boatStep = typeof(Лодка).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
        water.плотность = 1000; water.сопротивление = 20;
        body.position = Vector3.zero; body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero;
        Physics.SyncTransforms();
        for (int i = 0; i < 400; i++)
        {
            b.руль = i >= 200 ? 0.5f : 0;
            Physics.SyncTransforms(); method.Invoke(water, new object[] { body, 0f, i * .02f }); boatStep.Invoke(b, null); Physics.Simulate(.02f);
            if (i == 199 || i == 399) sb.AppendLine($"boat t={(i+1)*.02f:F1} speed={body.linearVelocity.magnitude:F4} yaw={body.rotation.eulerAngles.y:F2} yawV={body.angularVelocity.y:F4}");
        }
        UnityEngine.Object.DestroyImmediate(boat); UnityEngine.Object.DestroyImmediate(waterObj);
        File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "../measure.txt")), sb.ToString());
        Debug.Log("PASS Runity physical measure\n" + sb);
    }
}
#endif
