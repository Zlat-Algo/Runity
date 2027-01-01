#if UNITY_EDITOR
using System;
using UnityEngine;

public static class Stage8DirectionContracts
{
    static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }

    public static void Run()
    {
        var a = new Направление2D(new Vector2(-3, 4));
        var b = new Направление3D(new Vector3(-3, 0, 4));
        Check(Mathf.Approximately((float)a.длина, 5), "2D length");
        Check(Mathf.Approximately((float)b.длина, 5), "3D length");
        Check(((Vector2)a.единичное - new Vector2(-.6f, .8f)).sqrMagnitude < 0.00001f, "2D normalized");
        Check(((Vector3)b.единичное - new Vector3(-.6f, 0, .8f)).sqrMagnitude < 0.00001f, "3D normalized");
        Check((Vector2)Направление2D.ноль.единичное == Vector2.zero, "2D zero");
        Check((Vector3)Направление3D.ноль.единичное == Vector3.zero, "3D zero");
        Debug.Log("PASS Stage8DirectionContracts");
    }
}
#endif
