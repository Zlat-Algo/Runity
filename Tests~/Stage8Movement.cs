#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Stage8Movement
{
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"),
            "Use an isolated validation project.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("Character and 2D solver");
        var character = go.AddComponent<Персонаж>();
        var body = go.AddComponent<Rigidbody2D>();
        bool Conflict() => ДиагностикаRunity.Проверить(body).Any(p =>
            p.взаимодействие == КатегорияВзаимодействия.ВозможныйКонфликт);
        Check(Conflict(), "Dynamic 2D body and enabled character controller must warn.");
        body.simulated = false;
        Check(!Conflict(), "Disabled 2D solver must not warn.");
        body.simulated = true;
        body.bodyType = RigidbodyType2D.Kinematic;
        Check(!Conflict(), "Kinematic 2D solver must not warn.");
        body.bodyType = RigidbodyType2D.Dynamic;
        go.GetComponent<CharacterController>().enabled = false;
        Check(!Conflict(), "Disabled controller must not warn.");

        // Verify the stored character impulse without relying on frame timing in Edit Mode.
        character.Толкнуть(new Vector3(3, 4, 0));
        character.Толкнуть(new Vector3(-1, 2, 1));
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var horizontal = (Vector3)typeof(Персонаж).GetField("толчок", flags).GetValue(character);
        var vertical = (float)typeof(Персонаж).GetField("скоростьY", flags).GetValue(character);
        Check((horizontal - new Vector3(2, 0, 1)).sqrMagnitude < 0.0001f &&
            Mathf.Approximately(vertical, 6), "Character impulses accumulate independently.");
        var old3D = Physics.simulationMode;
        var old2D = Physics2D.simulationMode;
        try
        {
            Physics.simulationMode = SimulationMode.Script;
            Physics2D.simulationMode = SimulationMode2D.Script;
            var physical = new GameObject("Impulse 3D").AddComponent<ФизическоеТело>();
            var rb = physical.оригинал;
            rb.useGravity = false;
            rb.mass = 2;
            rb.linearDamping = 0;
            physical.ПриложитьИмпульс(new Vector3(6, 8, 0));
            Physics.Simulate(0.02f);
            Physics.Simulate(0.02f);
            Check((rb.linearVelocity - new Vector3(3, 4, 0)).sqrMagnitude < 0.001f,
                "One 3D impulse must not repeat on the next step.");
            var physical2 = new GameObject("Impulse 2D").AddComponent<ФизическоеТело2D>();
            var rb2 = physical2.оригинал;
            rb2.gravityScale = 0;
            rb2.mass = 2;
            rb2.linearDamping = 0;
            physical2.ПриложитьИмпульс(new Vector2(6, 8));
            Physics2D.Simulate(0.02f);
            Physics2D.Simulate(0.02f);
            Check((rb2.linearVelocity - new Vector2(3, 4)).sqrMagnitude < 0.001f,
                "One 2D impulse must not repeat on the next step.");
        }
        finally
        {
            Physics.simulationMode = old3D;
            Physics2D.simulationMode = old2D;
        }
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Debug.Log("PASS Stage8Movement");
    }
}
#endif
