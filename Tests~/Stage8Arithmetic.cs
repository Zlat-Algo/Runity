#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEngine;

public static class Stage8Arithmetic
{
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    static object Calculate(Type type, object a, object b, int op)
    {
        var method = typeof(Событие).Assembly.GetType("ЧисловыеОперацииСобытия")
            .GetMethod("Рассчитать", BindingFlags.Static | BindingFlags.NonPublic);
        try { return method.Invoke(null, new object[] { type, a, b, (ЧисловаяОперацияСобытия)op }); }
        catch (TargetInvocationException e) { throw e.InnerException ?? e; }
    }
    static void Fails<T>(Action action) where T : Exception
    {
        try { action(); } catch (Exception e) when (e is T) { return; }
        throw new Exception("Expected " + typeof(T).Name);
    }
    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"), "Use isolated project");
        Check((int)Calculate(typeof(int), 8, 3, 0) == 3, "assign");
        Check((int)Calculate(typeof(int), 8, 3, 1) == 11, "add");
        Check((int)Calculate(typeof(int), 8, 3, 2) == 5, "subtract");
        Check((int)Calculate(typeof(int), 8, 3, 3) == 24, "multiply");
        Check((int)Calculate(typeof(int), -8, 3, 4) == -2, "integer division");
        Check((ulong)Calculate(typeof(ulong), ulong.MaxValue, 1UL, 2) == ulong.MaxValue - 1, "ulong precision");
        Check((int)Calculate(typeof(int), 0, 16777216f, 1) == 16777216, "float integer precision");
        Check((long)Calculate(typeof(long), 0L, 9007199254740991d, 1) == 9007199254740991L, "double integer precision");
        Check((double)Calculate(typeof(double), 1.5, 2.0, 3) == 3, "double");
        Check((decimal)Calculate(typeof(decimal), 1.5m, 2m, 4) == .75m, "decimal");
        Check((int)(Число)Calculate(typeof(Число), new Число(3), 2, 1) == 5, "wrapper");
        Fails<OverflowException>(() => Calculate(typeof(int), int.MaxValue, 1, 1));
        Fails<OverflowException>(() => Calculate(typeof(byte), (byte)0, 1, 2));
        Fails<OverflowException>(() => Calculate(typeof(float), float.MaxValue, 2f, 3));
        Fails<DivideByZeroException>(() => Calculate(typeof(int), 1, 0, 4));
        Fails<InvalidOperationException>(() => Calculate(typeof(int), 1, 1.5f, 1));
        Fails<InvalidOperationException>(() => Calculate(typeof(int), 1, "2", 1));
        var old = JsonUtility.FromJson<Событие>("{\"_int\":42,\"компонент\":\"old\"}");
        Check(old._int == 42 && old.числоваяОперация == 0, "legacy defaults");
        old.числоваяОперация = ЧисловаяОперацияСобытия.Разделить;
        var restored = JsonUtility.FromJson<Событие>(JsonUtility.ToJson(old));
        Check(restored._int == 42 && restored.числоваяОперация == ЧисловаяОперацияСобытия.Разделить, "round trip");
        Debug.Log("STAGE8_ARITHMETIC PASS");
    }
}
#endif
