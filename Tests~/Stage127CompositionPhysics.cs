#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class Stage127CompositionPhysics
{
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"),
            "Use an isolated validation project.");
        var режим = Physics.simulationMode;
        var режим2D = Physics2D.simulationMode;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics2D.simulationMode = SimulationMode2D.Script;
        try
        {
            var go = new GameObject("Body 3D");
            var body = go.AddComponent<ФизическоеТело>();
            var rb = go.GetComponent<Rigidbody>();
            rb.useGravity = false; rb.mass = 2; rb.linearDamping = 0;
            body.ПриложитьИмпульс(new Vector3(2, 0, 0));
            Physics.Simulate(0.02f);
            Check(Mathf.Abs(rb.linearVelocity.x - 1) < 0.02f, "3D impulse.");
            body.ПриложитьСилу(new Vector3(10, 0, 0));
            Physics.Simulate(0.02f);
            Check(Mathf.Abs(rb.linearVelocity.x - 1.1f) < 0.02f, "3D force.");
            body.УстановитьПозицию(new Vector3(4, 5, 6));
            Check((rb.position - new Vector3(4, 5, 6)).sqrMagnitude < 0.001f, "3D teleport.");
            body.угловаяСкорость = new Vector3(0, 90, 0);
            Check(Mathf.Abs(rb.angularVelocity.y - Mathf.PI / 2) < 0.01f, "3D angular units.");

            var go2 = new GameObject("Body 2D");
            var body2 = go2.AddComponent<ФизическоеТело2D>();
            var rb2 = go2.GetComponent<Rigidbody2D>();
            rb2.gravityScale = 0; rb2.mass = 2; rb2.linearDamping = 0;
            body2.ПриложитьИмпульс(new Vector2(2, 0));
            Physics2D.Simulate(0.02f);
            Check(Mathf.Abs(rb2.linearVelocity.x - 1) < 0.02f, "2D impulse.");
            body2.ПриложитьСилу(new Vector2(10, 0));
            Physics2D.Simulate(0.02f);
            Check(Mathf.Abs(rb2.linearVelocity.x - 1.1f) < 0.02f, "2D force.");
            body2.УстановитьПозицию(new Vector2(4, 5));
            Check((rb2.position - new Vector2(4, 5)).sqrMagnitude < 0.001f, "2D teleport.");
            body2.угловаяСкорость = 90f;
            Check(Mathf.Abs(rb2.angularVelocity - 90) < 0.01f, "2D angular units.");

            var material = ScriptableObject.CreateInstance<ФизическийМатериал>();
            try
            {
                material.упругость = 1.5f;
                var material3 = material.для3D;
                var material2 = material.для2D;
                Check(Mathf.Approximately(material3.bounciness, 1), "3D native bounce limit.");
                Check(Mathf.Approximately(УсилениеОтскока.Упругость(material3), 1.5f), "3D enhanced bounce.");
                Check(Mathf.Approximately(material2.bounciness, 1.5f), "2D bounce.");
            }
            finally { UnityEngine.Object.DestroyImmediate(material); }

            go.AddComponent<CharacterController>();
            Check(ДиагностикаRunity.Проверить(rb).Any(p =>
                p.взаимодействие == КатегорияВзаимодействия.ВозможныйКонфликт), "Potential solver conflict.");
            rb.isKinematic = true;
            Check(!ДиагностикаRunity.Проверить(rb).Any(p =>
                p.взаимодействие == КатегорияВзаимодействия.ВозможныйКонфликт), "Kinematic body should not be flagged.");
            Debug.Log("PASS Stage127CompositionPhysics");
        }
        finally
        {
            Physics.simulationMode = режим;
            Physics2D.simulationMode = режим2D;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
    }
}
#endif
