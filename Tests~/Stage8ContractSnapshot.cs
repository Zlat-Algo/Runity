#if UNITY_EDITOR
// Copy to an Editor folder in a disposable Unity project with the package installed.
// Run with -executeMethod RunityStage8ContractSnapshot.Run.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;
using UnityEngine.Serialization;

public static class RunityStage8ContractSnapshot
{
    const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic |
                                  BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    static string TypeName(Type t)
    {
        if (t == null) return "-";
        if (t.IsByRef) return TypeName(t.GetElementType()) + "&";
        if (t.IsArray) return TypeName(t.GetElementType()) + "[" + new string(',', t.GetArrayRank()-1) + "]";
        if (t.IsPointer) return TypeName(t.GetElementType()) + "*";
        if (t.IsGenericParameter) return "!" + t.GenericParameterPosition + ":" + t.Name;
        if (!t.IsGenericType) return t.FullName ?? t.Name;
        return (t.GetGenericTypeDefinition().FullName ?? t.Name) + "<" +
            string.Join(",", t.GetGenericArguments().Select(TypeName)) + ">";
    }

    static bool Visible(MethodBase m) => m.IsPublic || m.IsFamily || m.IsFamilyOrAssembly;
    static bool Visible(FieldInfo f) => f.IsPublic || f.IsFamily || f.IsFamilyOrAssembly;
    static string Method(MethodBase m)
    {
        var info = m as MethodInfo;
        return m.Name + (m.IsGenericMethod ? "`" + m.GetGenericArguments().Length : "") +
            "(" + string.Join(",", m.GetParameters().Select(p => TypeName(p.ParameterType) +
                (p.IsOut ? ":out" : p.IsIn ? ":in" : ""))) + "):" +
            (info == null ? "ctor" : TypeName(info.ReturnType)) +
            (m.IsStatic ? ":static" : "");
    }

    public static IEnumerable<string> Capture(Assembly assembly)
    {
        var lines = new SortedSet<string>(StringComparer.Ordinal);
        // Fail on loader errors so an incomplete snapshot cannot silently pass.
        foreach (var t in assembly.GetTypes())
        {
            if (t.IsDefined(typeof(CompilerGeneratedAttribute), false) || t.Name.StartsWith("<", StringComparison.Ordinal)) continue;
            string owner = TypeName(t);
            if (t.IsVisible) lines.Add("type|" + owner + "|" + TypeName(t.BaseType));
            if (t.IsEnum)
            {
                foreach (var name in Enum.GetNames(t))
                    lines.Add("enum|" + owner + "|" + name + "=" +
                        Enum.Format(t, Enum.Parse(t, name), "D"));
                continue;
            }
            foreach (var f in t.GetFields(Declared))
            {
                if (f.IsDefined(typeof(CompilerGeneratedAttribute), false)) continue;
                if (t.IsVisible && Visible(f))
                    lines.Add("field|" + owner + "|" + f.Name + ":" + TypeName(f.FieldType) +
                        (f.IsStatic ? ":static" : "") + (f.IsInitOnly ? ":readonly" : ""));
                bool serialized = !f.IsStatic && !f.IsInitOnly && !f.IsLiteral &&
                    !f.IsNotSerialized && (f.IsPublic || f.IsDefined(typeof(SerializeField), false) ||
                    f.IsDefined(typeof(SerializeReference), false));
                if (serialized)
                {
                    string mode = f.IsDefined(typeof(SerializeReference), false) ? "reference" : "value";
                    lines.Add("serialized|" + owner + "|" + f.Name + ":" + TypeName(f.FieldType) + "|" + mode);
                    foreach (FormerlySerializedAsAttribute former in f.GetCustomAttributes(typeof(FormerlySerializedAsAttribute), false))
                        lines.Add("former|" + owner + "|" + f.Name + "|" + former.oldName);
                }
            }
            if (!t.IsVisible) continue;
            foreach (var m in t.GetMethods(Declared).Cast<MethodBase>().Concat(t.GetConstructors(Declared)))
                if (Visible(m)) lines.Add("method|" + owner + "|" + Method(m));
            foreach (var p in t.GetProperties(Declared))
                if (p.GetAccessors(true).Any(Visible))
                    lines.Add("property|" + owner + "|" + p.Name + ":" + TypeName(p.PropertyType));
            foreach (var e in t.GetEvents(Declared))
                if (e.GetAddMethod(true) != null && Visible(e.GetAddMethod(true)))
                    lines.Add("event|" + owner + "|" + e.Name + ":" + TypeName(e.EventHandlerType));
        }
        return lines;
    }

    public static void Run()
    {
        string output = Environment.GetEnvironmentVariable("RUNITY_CONTRACT_OUTPUT");
        if (string.IsNullOrEmpty(output)) throw new InvalidOperationException("Set RUNITY_CONTRACT_OUTPUT to an absolute file path.");
        var assembly = AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name == "com.zlatalgo.runity");
        File.WriteAllLines(output, Capture(assembly));
        Debug.Log("Runity contract snapshot: " + output);
    }

    [MenuItem("Runity/Development/Stage 8/Export contract snapshot")]
    static void Export()
    {
        string path = EditorUtility.SaveFilePanel("Runity contract snapshot", "", "runity-contracts", "txt");
        if (string.IsNullOrEmpty(path)) return;
        var assembly = AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name == "com.zlatalgo.runity");
        File.WriteAllLines(path, Capture(assembly));
    }
}
#endif
