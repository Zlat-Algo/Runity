#if UNITY_EDITOR
using System;
using System.Diagnostics;
using Debug = UnityEngine.Debug;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class Stage127NativeMenus
{
    // Unity may change its internal menu enumeration API between editor versions.
    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"))
            throw new InvalidOperationException("Use an isolated validation project.");
        const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        MethodInfo get = new[] { typeof(Menu), typeof(Unsupported), typeof(EditorApplication) }
            .SelectMany(t => t.GetMethods(flags))
            .FirstOrDefault(m => m.Name == "GetSubmenus" && m.ReturnType == typeof(string[]) &&
                m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(string));
        if (get == null)
        {
            Debug.LogWarning("Runity 1.27: Unity native submenu enumeration unavailable.");
            return;
        }
        foreach (string root in new[] { "GameObject/Runity", "Assets/Runity", "Runity", "Component/  Runity" })
        {
            var timer = Stopwatch.StartNew();
            var items = (string[])get.Invoke(null, new object[] { root });
            timer.Stop();
            UnityEngine.Debug.Log("Runity 1.27 native menu " + root + ": " + string.Join(" | ", items ?? Array.Empty<string>()));
            timer.Restart();
            for (int i = 0; i < 10; i++) get.Invoke(null, new object[] { root });
            timer.Stop();
            UnityEngine.Debug.Log($"Runity 1.27 enumeration {root}: warm mean {timer.Elapsed.TotalMilliseconds / 10:F2} ms.");
            if ((items == null || items.Length == 0) && root != "Component/  Runity")
                throw new Exception("Empty native menu: " + root);
        }
    }
}
#endif
