using System;
using System.IO;
using UnityEngine;

public sealed class Stage8PlayerProbe : MonoBehaviour
{
    public Stage8PlayerActor target;
    public Событие constant, dynamicValue;

    void Start()
    {
        string output = Environment.GetEnvironmentVariable("RUNITY_STAGE8_PLAYER_RESULT");
        int exit = 1;
        try
        {
            target.Value = 10;
            constant.Вызвать();
            if (target.Value != 12) throw new Exception("Constant operation failed: " + target.Value);
            dynamicValue.Вызвать();
            if (target.Value != 15) throw new Exception("Dynamic operation failed: " + target.Value);
            File.WriteAllText(output, Application.isEditor
                ? "PASS: Play Mode constant and dynamic arithmetic"
                : "PASS: IL2CPP constant and dynamic arithmetic");
            exit = 0;
        }
        catch (Exception e)
        {
            if (!string.IsNullOrEmpty(output)) File.WriteAllText(output, "FAIL: " + e);
            Debug.LogException(e);
        }
#if !UNITY_EDITOR
        Application.Quit(exit);
#endif
    }
}
