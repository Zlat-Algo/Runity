using System;
using System.IO;
using UnityEngine;

public sealed class Stage052Player : MonoBehaviour
{
    public Stage052Actor actor;
    public События actions, dynamicActions;
    public ИсточникЗначения source, dynamicSource;

    void Start()
    {
        string result = Environment.GetEnvironmentVariable("RUNITY_PLAYER_RESULT");
        int exit = 1;
        try
        {
            if (string.IsNullOrEmpty(result)) throw new Exception("Missing result path");
            if (source.Прочитать(out object value) != СостояниеИсточника.Доступен || !(value is int n) || n != 33)
                throw new Exception("Serialized value source failed");
            if (dynamicSource.Прочитать(actor.gameObject, out object other) != СостояниеИсточника.Доступен
                || !(other is int m) || m != 33)
                throw new Exception("Dynamic value source failed");
            actions.Вызвать();
            if (actor.result != 12) throw new Exception("Serialized event failed: " + actor.result);
            dynamicActions.Вызвать(actor.gameObject);
            if (actor.result != 16) throw new Exception("Dynamic event failed: " + actor.result);
            File.WriteAllText(result, "PASS: serialized and dynamic events and sources");
            Debug.Log("RUNITY_IL2CPP_PLAYER_PASS");
            exit = 0;
        }
        catch (Exception e)
        {
            if (!string.IsNullOrEmpty(result)) File.WriteAllText(result, "FAIL: " + e);
            Debug.LogException(e);
        }
        Application.Quit(exit);
    }
}
