#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEditor.PackageManager;

public static class Stage084InventoryCoverage
{
    [Serializable] class Inventory { public Entry[] components; }
    [Serializable] class Entry { public string name, fullName; }
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static MethodInfo Method(string name, params Type[] args) =>
        typeof(Событие).GetMethod(name, Flags, null, args, null) ?? throw new Exception("Missing " + name);
    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Contains("/RunityTemp/"))
            throw new Exception("Use an isolated validation project");
        var package = PackageInfo.FindForAssembly(typeof(RunityComponent).Assembly);
        string root = package != null ? package.resolvedPath : Path.Combine(Application.dataPath, "Runity");
        var inventory = JsonUtility.FromJson<Inventory>(File.ReadAllText(Path.Combine(root, "Tools~/Inventory127/components.json")));
        if (inventory.components.Length != 155) throw new Exception("Unexpected inventory version");
        var assemblies = AppDomain.CurrentDomain.GetAssemblies();
        var raw = Method("ВариантыТипа", typeof(string), typeof(object), typeof(Type), typeof(Component), typeof(Type));
        var expanded = Method("МожноВыбратьРасширенно", typeof(Событие).GetNestedType("Вариант", Flags));
        var visible = Method("ВидноВСписке", typeof(Событие).GetNestedType("Вариант", Flags));
        var supported = Method("ПолеДляТипа", typeof(Type));
        int types = 0, legacy = 0, primary = 0, advanced = 0, unsupported = 0;
        var missing = new List<string>();
        foreach (var entry in inventory.components)
        {
            Type type = null;
            foreach (var assembly in assemblies)
            {
                type = assembly.GetType(entry.fullName, false);
                if (type == null && entry.fullName.Contains("."))
                {
                    int split = entry.fullName.LastIndexOf('.');
                    type = assembly.GetType(entry.fullName.Substring(0, split) + "+" + entry.fullName.Substring(split + 1), false);
                }
                if (type != null) break;
            }
            if (type == null) { missing.Add(entry.fullName); continue; }
            types++;
            foreach (object variant in (IEnumerable)raw.Invoke(null, new object[] { entry.name, null, type, null, type }))
            {
                var member = (MemberInfo)variant.GetType().GetField("член").GetValue(variant);
                bool Supports(Type t) => t != null && !t.IsEnum && t != typeof(LayerMask) && (string)supported.Invoke(null, new object[] { t }).ToString() != "Нет";
                bool old = !member.IsDefined(typeof(ObsoleteAttribute), true) &&
                    (member is PropertyInfo p && p.GetSetMethod(false) != null && Supports(p.PropertyType) ||
                     member is MethodInfo m && m.IsPublic && m.GetParameters().Length <= 5 &&
                     m.GetParameters().All(a => Supports(a.ParameterType)));
                bool available = (bool)expanded.Invoke(null, new[] { variant });
                bool main = (bool)visible.Invoke(null, new[] { variant });
                if (old) { legacy++; if (!available) throw new Exception("Lost legacy selection: " + type + "." + member.Name); }
                if (main) primary++;
                else if (available) advanced++;
                else if (!member.IsDefined(typeof(ObsoleteAttribute), true) &&
                    (member is MethodInfo method && method.IsPublic
                    || member is PropertyInfo prop && prop.GetSetMethod(false) != null
                    || member is FieldInfo field && field.IsPublic && !field.IsInitOnly && !field.IsLiteral))
                {
                    unsupported++;
                    string reason = member is MethodInfo gapMethod
                        ? (gapMethod.GetParameters().Length > 5 ? "Больше пяти параметров" :
                            "Типы параметров: " + string.Join(", ", gapMethod.GetParameters().Select(a => a.ParameterType.Name)))
                        : member is PropertyInfo gapProperty ? "Тип: " + gapProperty.PropertyType.Name
                        : "Тип: " + ((FieldInfo)member).FieldType.Name;
                    string role = Method("РольЧленаКаталога", typeof(MemberInfo)).Invoke(null, new object[] { member }).ToString();
                    Debug.Log("RUNITY_084_GAP|" + entry.fullName + "|" + member.Name + "|" + role + "|" + reason);
                }
            }
        }
        if (missing.Count != 0) throw new Exception("Unresolved inventory types: " + string.Join(", ", missing));
        Debug.Log($"RUNITY_084_COVERAGE_PASS types={types} legacy={legacy} primary={primary} advanced={advanced} unsupported={unsupported}");
    }
}
#endif
